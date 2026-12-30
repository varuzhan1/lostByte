using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace Rift {
[Serializable] public class Snapshot {
    public string code,phase,stage,history,name,enemyName;
    public int wins,enemyWins,roundWinner,elapsedMs,roundNumber,maxHp,targetWins,weapon,enemyWeapon,reloadMs;
    public long serverMs,enemyShotId;
    public bool duel,calibrated,enemyCalibrated,overtime;
    public int me,players,hp,enemyHp,energy,score,enemyScore,winner,ms,round,seq,shots,hits;
    public bool ready,enemyReady,enemyOnline;
    public int[] ammo;      // cartridges in every weapon of this player
    // The hunt, see Core/Hunt.cs. What is missing in the answer of the server is 0 or false.
    public bool hunt;
    public int kills,enemyKills,enemyShots,enemyHits,best,enemyBest,length,seed,enemyPing;
    public long startMs;
    public string reason;
    public int[] kit;
}
[Serializable] public class Guest { public string token; }
[Serializable] public class EventData { public string action,name; public int round,seq,weapon,marker; public long at; }
[Serializable] public class Echo { public long pong,serverMs; }

public class Link:MonoBehaviour {
    public Snapshot state;
    public string error;
    public bool busy;
    public bool Gone {get;private set;}      // the room is closed, its last state stays readable
    public float Age {get{return Time.realtimeSinceStartup-last;}}
    public int Received {get;private set;}
    internal bool bench;      // checks without a network
    public bool Online {get{return bench||socket!=null&&socket.State==WebSocketState.Open&&Time.realtimeSinceStartup-last<3;}}
    string root,token;
    float last;
    int seq;
    ClientWebSocket socket;
    ConcurrentQueue<KeyValuePair<string,double>> messages;
    static readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
    static double Now {get{return watch.Elapsed.TotalMilliseconds;}}
    // ---------- the hunt: one clock, and nothing that has been done gets lost ----------
    public static bool Lan;                                  // a build for a check in one Wi-Fi may use a server of the own network
    public int Ping {get;private set;}
    public int Waiting {get{return outbox.Count;}}
    public double ServerNow {get{return Now+shift;}}         // ms of the server
    double shift,quick=1e9,pingAt,pumpAt;
    int pumped,given;
    readonly List<EventData> outbox=new List<EventData>();   // sent or not, until the server has named its number
    void Clock(double server,double way,double at){
        // The quickest answers know the time best. The bound slowly forgets, because a phone may change its network.
        quick=Math.Min(quick*1.05+1,1e9);
        if(way<=quick){double s=server+way/2-at;shift=quick>1e8||Math.Abs(s-shift)>400?s:shift+(s-shift)*.6;quick=way;}
    }
    void Pump(){
        if(state==null||!state.hunt||!Online||bench)return;
        double t=Now;
        if(t>=pingAt){pingAt=t+(Ping==0?400:2000);Post(new EventData{action="ping",name="",round=state.round,marker=Ping,at=(long)t});}
        while(outbox.Count>0&&(outbox[0].seq<=state.seq||outbox[0].round!=state.round)){outbox.RemoveAt(0);given=Math.Max(0,given-1);}
        if(t-pumpAt>=1000){pumpAt=t;pumped=0;}
        while(given<outbox.Count&&pumped<22){Post(outbox[given++]);pumped++;}
    }
    readonly SemaphoreSlim gate=new SemaphoreSlim(1);
    static bool Local(string host){
        IPAddress ip;
        if(!IPAddress.TryParse(host,out ip)||ip.ToString()!=host)return false;
        byte[] b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==127||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    public void Join(string host,string code,bool series=false,int hunt=0){
        if(busy||state!=null)return;
        Uri uri;
        bool secure=Uri.TryCreate(host,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.HostNameType==UriHostNameType.Dns
            && !uri.IsLoopback&&uri.AbsolutePath=="/"&&uri.UserInfo==""&&uri.Query==""&&uri.Fragment=="";
        bool local=Local(host);
#if UNITY_IOS && !UNITY_EDITOR && !DEVELOPMENT_BUILD
        local&=Lan;
#endif
        if((!local&&!secure)||code!=""&&!System.Text.RegularExpressions.Regex.IsMatch(code,"^[0-9]{6}$")){
            error="IP / CODE";return;
        }
        root=secure?uri.GetLeftPart(UriPartial.Authority):"http://"+host+":8787";
        error=null;busy=true;Gone=false;
        StartCoroutine(Open(code,hunt>0?"/create?hunt=true&seconds="+hunt:series?"/create?duel=true":"/create"));
    }
    // The rules of iOS for web addresses do not let a plain request into the own network, and they stay as strict as they are:
    // a check in one Wi-Fi asks its server over a simple socket instead. Outside only HTTPS is used.
    static string Near(string address,string path,string token){
        var uri=new Uri(address);
        using(var line=new System.Net.Sockets.TcpClient()){
            line.SendTimeout=line.ReceiveTimeout=5000;
            if(!line.ConnectAsync(uri.Host,uri.Port).Wait(5000))throw new Exception();
            var stream=line.GetStream();
            var ask=Encoding.ASCII.GetBytes("POST "+path+" HTTP/1.0\r\nHost: "+uri.Host+"\r\nContent-Length: 0\r\n"+(token!=null?"Authorization: Bearer "+token+"\r\n":"")+"Connection: close\r\n\r\n");
            stream.Write(ask,0,ask.Length);
            var all=new System.IO.MemoryStream();var part=new byte[4096];int n;while((n=stream.Read(part,0,part.Length))>0&&all.Length<65536)all.Write(part,0,n);
            return Encoding.UTF8.GetString(all.ToArray());
        }
    }
    IEnumerator Request(string path,Action<string> success){
        if(root.StartsWith("http:")){
            string address=root,key=token;var task=System.Threading.Tasks.Task.Run(()=>Near(address,path,key));
            while(!task.IsCompleted)yield return null;
            if(success==null)yield break;
            string answer=task.IsFaulted?"":task.Result;int head=answer.IndexOf("\r\n\r\n");var words=answer.Split(' ');
            if(head<0||words.Length<2||words[1]!="200")error="HTTP "+(words.Length>1?words[1]:"0");
            else try{success(answer.Substring(head+4));}catch(Exception){error="FORMAT";}
            yield break;
        }
        using(var req=new UnityWebRequest(root+path,"POST")){
            req.downloadHandler=new DownloadHandlerBuffer();
            req.uploadHandler=new UploadHandlerRaw(new byte[0]);
            req.timeout=6;req.redirectLimit=0;
            if(token!=null) req.SetRequestHeader("Authorization","Bearer "+token);
            yield return req.SendWebRequest();
            if(success==null)yield break;
            if(req.result!=UnityWebRequest.Result.Success) error="HTTP "+req.responseCode;
            else {
                try {success(req.downloadHandler.text);}
                catch(Exception){error="FORMAT";}
            }
        }
    }
    IEnumerator Open(string code,string create){
        if(token==null)yield return Request("/guest",s=>token=JsonUtility.FromJson<Guest>(s).token);
        if(error==null)yield return Request(code==""?create:"/join/"+code,s=>state=JsonUtility.FromJson<Snapshot>(s));
        busy=false;
        if(error==null&&state!=null){seq=state.seq;quick=1e9;Ping=0;outbox.Clear();given=0;Clock(state.serverMs,300,Now);Reconnect();}
        else token=null;
    }
    public void Reconnect(){
        if(state==null||Gone)return;
        CloseSocket();
        error=null;messages=new ConcurrentQueue<KeyValuePair<string,double>>();given=0;pingAt=0;last=Time.realtimeSinceStartup;
        socket=new ClientWebSocket();
        Receive(socket,messages);
    }
    async void Receive(ClientWebSocket ws,ConcurrentQueue<KeyValuePair<string,double>> queue){
        try {
            ws.Options.SetRequestHeader("Authorization","Bearer "+token);
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                await ws.ConnectAsync(new Uri(root.Replace("https:","wss:").Replace("http:","ws:")+"/play"),timeout.Token);
            byte[] data=new byte[8192];
            while(ws.State==WebSocketState.Open){
                int n=0;
                WebSocketReceiveResult part;
                do {
                    part=await ws.ReceiveAsync(new ArraySegment<byte>(data,n,data.Length-n),CancellationToken.None);
                    if(part.MessageType!=WebSocketMessageType.Text)throw new Exception();
                    n+=part.Count;
                }while(!part.EndOfMessage&&n<data.Length);
                if(!part.EndOfMessage||queue.Count>30)throw new Exception();
                queue.Enqueue(new KeyValuePair<string,double>(Encoding.UTF8.GetString(data,0,n),Now));
            }
        }catch(Exception){queue.Enqueue(new KeyValuePair<string,double>("",Now));}
    }
    void Update(){
        if(socket==null)return;
        KeyValuePair<string,double> got;
        while(messages.TryDequeue(out got)){
            string json=got.Key;
            try{
                if(json.StartsWith("{\"pong\"")){
                    var echo=JsonUtility.FromJson<Echo>(json);double way=Math.Max(0,got.Value-echo.pong);
                    Ping=Math.Max(1,Ping==0?(int)way:(int)(Ping*.6+way*.4));Clock(echo.serverMs,way,got.Value);last=Time.realtimeSinceStartup;continue;
                }
                Snapshot next=JsonUtility.FromJson<Snapshot>(json);
                if(next==null||next.code!=state.code)throw new Exception();
                if(next.serverMs>0&&state.serverMs>next.serverMs)continue;
                bool closed=next.phase=="CLOSED";
                if(closed&&next.winner==0&&state.phase!="END"){error="CLOSED";CloseSocket();return;}
                if(closed)next.phase="END";
                state=next;seq=Math.Max(seq,state.seq);last=Time.realtimeSinceStartup;Received++;
                if(closed){Gone=true;CloseSocket();return;}
            }catch(Exception){error="WS";CloseSocket();return;}
        }
        if(Time.realtimeSinceStartup-last>(state.hunt?3.5f:5)){error="TIMEOUT";CloseSocket();return;}
        Pump();
    }
    public void Send(string action,int weapon=0,int marker=0,string name="",long at=0){
        if(state==null||!state.hunt&&(bench||!Online))return;
        var item=new EventData{action=action,name=name,seq=++seq,round=state.round,weapon=weapon,marker=marker,at=at};
        // During a hunt a broken line loses nothing: the shots wait and are sent after the return with their true time.
        if(state.hunt){if(outbox.Count<400)outbox.Add(item);return;}
        Post(item);
    }
    async void Post(EventData item){
        ClientWebSocket ws=socket;if(ws==null)return;
        byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(item));
        await gate.WaitAsync();
        try{
            if(ws==socket)await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,CancellationToken.None);
        }catch(Exception){if(ws==socket)error="SEND";}
        finally{gate.Release();}
    }
    void CloseSocket(){
        var ws=socket;socket=null;
        if(ws!=null){ws.Abort();ws.Dispose();}
    }
    public void Leave(){
        StopAllCoroutines();CloseSocket();
        if(token!=null)StartCoroutine(Request("/leave",null));
        token=null;state=null;busy=Gone=false;error=null;
    }
    void OnDestroy(){CloseSocket();}
}
}
