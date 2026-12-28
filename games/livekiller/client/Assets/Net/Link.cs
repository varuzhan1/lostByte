using System;
using System.Collections;
using System.Collections.Concurrent;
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
}
[Serializable] public class Guest { public string token; }
[Serializable] public class EventData { public string action,name; public int round,seq,weapon,marker; }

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
    ConcurrentQueue<string> messages;
    readonly SemaphoreSlim gate=new SemaphoreSlim(1);
    static bool Local(string host){
        IPAddress ip;
        if(!IPAddress.TryParse(host,out ip)||ip.ToString()!=host)return false;
        byte[] b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==127||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    public void Join(string host,string code,bool series=false){
        if(busy||state!=null)return;
        Uri uri;
        bool secure=Uri.TryCreate(host,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.HostNameType==UriHostNameType.Dns
            && !uri.IsLoopback&&uri.AbsolutePath=="/"&&uri.UserInfo==""&&uri.Query==""&&uri.Fragment=="";
        bool local=Local(host);
#if UNITY_IOS && !UNITY_EDITOR && !DEVELOPMENT_BUILD
        local=false;
#endif
        if((!local&&!secure)||code!=""&&!System.Text.RegularExpressions.Regex.IsMatch(code,"^[0-9]{6}$")){
            error="IP / CODE";return;
        }
        root=secure?uri.GetLeftPart(UriPartial.Authority):"http://"+host+":8787";
        error=null;busy=true;Gone=false;
        StartCoroutine(Open(code,series));
    }
    IEnumerator Request(string path,Action<string> success){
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
    IEnumerator Open(string code,bool series){
        if(token==null)yield return Request("/guest",s=>token=JsonUtility.FromJson<Guest>(s).token);
        if(error==null)yield return Request(code==""?(series?"/create?duel=true":"/create"):"/join/"+code,s=>state=JsonUtility.FromJson<Snapshot>(s));
        busy=false;
        if(error==null&&state!=null){seq=state.seq;Reconnect();}
        else token=null;
    }
    public void Reconnect(){
        if(state==null||Gone)return;
        CloseSocket();
        error=null;messages=new ConcurrentQueue<string>();last=Time.realtimeSinceStartup;
        socket=new ClientWebSocket();
        Receive(socket,messages);
    }
    async void Receive(ClientWebSocket ws,ConcurrentQueue<string> queue){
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
                queue.Enqueue(Encoding.UTF8.GetString(data,0,n));
            }
        }catch(Exception){queue.Enqueue("");}
    }
    void Update(){
        if(socket==null)return;
        string json;
        while(messages.TryDequeue(out json)){
            try{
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
        if(Time.realtimeSinceStartup-last>5){error="TIMEOUT";CloseSocket();}
    }
    public async void Send(string action,int weapon=0,int marker=0,string name=""){
        if(!Online||bench)return;
        ClientWebSocket ws=socket;
        byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new EventData{action=action,name=name,seq=++seq,round=state.round,weapon=weapon,marker=marker}));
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
