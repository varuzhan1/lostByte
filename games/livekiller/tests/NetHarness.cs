// Console adapters for the unmodified Unity Link.cs. No Unity binaries needed.
using System;
using System.Collections;
using System.Net.Http;
using System.Diagnostics;
using System.Threading;
using System.Text.Json;
using Rift;

namespace UnityEngine {
    public static class Time {
        static Stopwatch t=Stopwatch.StartNew();
        public static float realtimeSinceStartup=>(float)t.Elapsed.TotalSeconds;
    }
    public static class JsonUtility {
        static JsonSerializerOptions options=new JsonSerializerOptions{IncludeFields=true};
        public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,options);
        public static string ToJson(object item)=>JsonSerializer.Serialize(item,options);
    }
    public class MonoBehaviour {
        protected void StartCoroutine(IEnumerator e){while(e.MoveNext())if(e.Current is IEnumerator child)StartCoroutine(child);}
        protected void StopAllCoroutines(){}
    }
}
namespace UnityEngine.Networking {
    public class UploadHandlerRaw {public byte[] data;public UploadHandlerRaw(byte[] body){data=body;}}
    public class DownloadHandlerBuffer {public string text;}
    public class UnityWebRequest:IDisposable {
        public enum Result {Success,Failure}
        public Result result;
        public int timeout,redirectLimit,responseCode;
        public UploadHandlerRaw uploadHandler;
        public DownloadHandlerBuffer downloadHandler;
        static HttpClient http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false});
        HttpRequestMessage request;
        public UnityWebRequest(string path,string method){request=new HttpRequestMessage(new HttpMethod(method),path);}
        public void SetRequestHeader(string key,string value){if(key!="Content-Type")request.Headers.Add(key,value);}
        public object SendWebRequest(){
            if(uploadHandler!=null&&uploadHandler.data.Length>0){request.Content=new ByteArrayContent(uploadHandler.data);request.Content.Headers.Add("Content-Type","application/json");}
            HttpResponseMessage res;try{res=http.Send(request);}catch(HttpRequestException){result=Result.Failure;responseCode=0;downloadHandler.text="";return null;}
            result=res.IsSuccessStatusCode?Result.Success:Result.Failure;
            responseCode=(int)res.StatusCode;
            downloadHandler.text=res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return null;
        }
        public void Dispose()=>request.Dispose();
    }
}
public static class NetHarness {
    static void Run(IEnumerator e){while(e.MoveNext())if(e.Current is IEnumerator child)Run(child);}
    static void Need(bool ok,string what){if(!ok)throw new Exception("cloud: "+what);}
    // Two phones of one player against the real server: saves, a conflict, a lost answer, no network.
    public static void Saves(string address){
        Need(Cloud.Open("http://example.com")==null&&Cloud.Open("https://10.0.0.1")==null&&Cloud.Open("")==null&&Cloud.Open("https://play.example.com")!=null,"addresses");
        Cloud a=Cloud.Open(address,true),b=Cloud.Open(address,true);
        var one=new Progress{version=Progress.Version,xp=100,kills=5};Progress two=new Progress{version=Progress.Version,xp=40,kills=9};two.guns.Add("LK-W07");
        Run(a.Sync(one,p=>one=p));Need(a.status==200&&a.revision==1&&a.key.Length==64,"first save "+a.status);
        b.key=a.key;Run(b.Sync(two,p=>two=p));Need(b.revision==2&&two.xp==100&&two.kills==9&&two.guns.Contains("LK-W07"),"joined "+b.revision+" "+two.xp);
        one.xp=130;Run(a.Sync(one,p=>one=p));Need(a.revision==3&&one.xp==130&&one.kills==9&&one.guns.Contains("LK-W07"),"joined back "+a.revision);
        a.revision=2;Run(a.Sync(one,p=>one=p));Need(a.status==200&&a.revision==3,"the same save after a lost answer "+a.revision);
        var off=Cloud.Open("http://127.0.0.1:9",true);off.key=a.key;Run(off.Sync(one,p=>throw new Exception("changed without a network")));Need(off.status==0&&!off.busy,"no network");
        var ice=new Progress{version=9,frozen=true};a.revision=3;Run(a.Sync(ice,p=>{}));Need(a.revision==3,"a save of a newer version was sent");
    }
    // A whole match "Fly Hunter" of two independent clients. Each one counts its own points; the server has to come to the same numbers,
    // also after a broken line and after packets sent twice.
    sealed class Hunter {
        public Link link=new Link();public Hunt plan;public int score,combo,shots,kills,ammo,refusedBefore;
        double next,reload=-1;int[] hp;int round;readonly int skill;public double silent=-1,back;
        static readonly Emitter gun=Emitter.Defaults()[0];
        public Hunter(int skill){this.skill=skill;}
        public void Start(){
            round=link.state.round;var b=UnityEngine.JsonUtility.FromJson<Balance>(System.IO.File.ReadAllText("client/Assets/Resources/Balance.json"));plan=new Hunt(Emitter.Defaults(),b,link.state.seed,link.state.length);
            hp=new int[plan.targets.Count];for(int i=0;i<hp.Length;i++)hp[i]=b.flyHealth[plan.targets[i].kind];
            score=combo=shots=kills=0;ammo=gun.magazine;next=0;reload=-1;
        }
        public void Play(){
            if(link.state==null||link.state.phase!="PLAY"||link.state.round!=round)return;
            double t=link.ServerNow-link.state.startMs;if(t<0||t>=plan.length||t<next)return;
            if(reload>=0){if(t<reload+1620)return;reload=-1;ammo=gun.magazine;}
            if(ammo==0){link.Send("reload",0,0,"",(long)t);reload=t;return;}
            int at=-1;for(int i=0;i<hp.Length&&plan.targets[i].at+300<=t;i++)if(hp[i]>0){at=i;break;}
            if(at<0)return;
            bool miss=shots%skill==skill-1;link.Send("fire",0,miss?0:at+1,"",(long)t);shots++;ammo--;next=t+gun.cooldown*1000.0/Match.Rate+15;
            if(miss){combo=0;return;}
            combo++;hp[at]-=gun.power;bool dead=hp[at]<=0;if(dead)kills++;
            score+=(10+(dead?50+(plan.targets[at].gold?Hunt.GoldPoints:0):0))*Math.Min(5,1+combo/3);
        }
    }
    public static void Hunting(){
        long sum=0;var vector=Hunt.Plan(12345,90000);foreach(var t in vector)sum=(sum*31+t.at*7L+t.kind*5L+(t.gold?3:0)+t.angle)&0xffffffffL;
        Need(vector.Count==92&&sum==3334127102L,"the flies differ from the server: "+vector.Count+" "+sum);      // the same numbers in HuntTest.java
        const System.Reflection.BindingFlags F=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var update=typeof(Link).GetMethod("Update",F);var cut=typeof(Link).GetMethod("CloseSocket",F);var post=typeof(Link).GetMethod("Post",F);
        Hunter a=new Hunter(6),b=new Hunter(4),c=new Hunter(9);
        void Step(){Thread.Sleep(8);update.Invoke(a.link,null);update.Invoke(b.link,null);}
        void Wait(string what,Func<bool> ok,double most=8){
            var t=Stopwatch.StartNew();while(!ok()){Step();if(t.Elapsed.TotalSeconds>most)throw new Exception("hunt: "+what+" | "+a.link.error+" "+b.link.error+" "+a.link.state?.phase+" "+a.link.state?.stage);}
        }
        try{
            a.link.Join("127.0.0.1","",false,60);Need(a.link.state!=null&&a.link.state.hunt&&a.link.state.stage=="WAITING_FOR_OPPONENT"&&a.link.state.kit.Length==4,"room "+a.link.error);
            string code=a.link.state.code;c.link.Join("127.0.0.1",code=="111111"?"222222":"111111");Need(c.link.error=="HTTP 404","a wrong code "+c.link.error);
            b.link.Join("127.0.0.1",code);c.link=new Link();c.link.Join("127.0.0.1",code);Need(c.link.error=="HTTP 409","the third player "+c.link.error);
            Wait("both here",()=>a.link.Online&&b.link.Online&&a.link.state.enemyOnline&&b.link.state.enemyOnline&&a.link.Ping>0&&b.link.Ping>0);
            a.link.Send("calibrate",0,0,"Anna");b.link.Send("calibrate",0,0,"Boris");Wait("names",()=>a.link.state.enemyName=="Boris"&&b.link.state.enemyName=="Anna"&&a.link.state.enemyCalibrated&&b.link.state.enemyCalibrated);
            a.link.Send("ready");Wait("ready",()=>b.link.state.enemyReady);a.link.Send("unready");Wait("not ready",()=>!b.link.state.enemyReady);
            a.link.Send("ready");b.link.Send("ready");Wait("countdown",()=>a.link.state.phase=="COUNTDOWN"&&b.link.state.phase=="COUNTDOWN");
            Need(a.link.state.seed==b.link.state.seed&&a.link.state.seed>0&&a.link.state.startMs==b.link.state.startMs,"the same flies and start");
            Need(Math.Abs(a.link.ServerNow-b.link.ServerNow)<60,"clocks "+(a.link.ServerNow-b.link.ServerNow));
            a.Start();b.Start();bool broken=false,returned=false;int twice=0,kept=0;Wait("start",()=>a.link.state.phase=="PLAY"&&b.link.state.phase=="PLAY");
            var box=(System.Collections.Generic.List<EventData>)typeof(Link).GetField("outbox",F).GetValue(a.link);
            var clock=Stopwatch.StartNew();
            while(a.link.state.phase=="PLAY"||b.link.state.phase=="PLAY"){
                a.Play();b.Play();double t=a.link.ServerNow-a.link.state.startMs;
                if(box.Count>0&&twice<40&&a.link.Online){post.Invoke(a.link,new object[]{box[0]});twice++;}
                if(!broken&&t>20000){broken=true;cut.Invoke(b.link,null);}
                if(broken&&!returned){kept=Math.Max(kept,b.link.Waiting);if(t>24000){returned=true;Need(!a.link.state.enemyOnline&&a.link.state.phase=="PLAY","the match goes on without the rival");b.link.Reconnect();}}
                if(t>a.link.state.length){a.link.Send("done");b.link.Send("done");Wait("end",()=>a.link.state.phase=="END"&&b.link.state.phase=="END",12);}
                Step();Need(clock.Elapsed.TotalSeconds<75,"no end");
            }
            Need(kept>=4,"shots kept without a line "+kept);
            Console.WriteLine("hunt: "+a.score+":"+b.score+", server "+a.link.state.score+":"+a.link.state.enemyScore+", kept "+kept+", sent twice "+twice+", ping "+a.link.Ping);
            Need(a.link.state.score==a.score&&b.link.state.score==b.score&&a.link.state.enemyScore==b.score&&b.link.state.enemyScore==a.score,"points");
            Need(a.link.state.kills==a.kills&&b.link.state.kills==b.kills&&a.link.state.shots==a.shots&&b.link.state.shots==b.shots,"statistics");
            Need(a.link.state.winner==b.link.state.winner&&a.link.state.winner==(a.score>b.score?1:2)&&a.link.state.reason=="time","winner");
            int seed=a.link.state.seed;a.link.Send("rematch");Wait("rematch asked",()=>b.link.state.enemyReady);b.link.Send("rematch");Wait("rematch",()=>a.link.state.phase=="COUNTDOWN"&&b.link.state.phase=="COUNTDOWN");
            Need(a.link.state.round==2&&a.link.state.seed!=seed&&a.link.state.score==0,"a new match");
            b.link.Leave();Wait("left",()=>a.link.state.phase=="END"||a.link.Gone);Need(a.link.state.winner==a.link.state.me&&a.link.state.reason=="left","the one who stays wins "+a.link.state.reason);
        }finally{a.link.Leave();b.link.Leave();c.link.Leave();}
    }
    public static void Test(){
        Link a=new Link(),b=new Link();
        var update=typeof(Link).GetMethod("Update",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        void Wait(Func<bool> ok){
            var t=Stopwatch.StartNew();
            do{
                Thread.Sleep(20);update.Invoke(a,null);update.Invoke(b,null);
                if(a.error!=null||b.error!=null||t.Elapsed.TotalSeconds>7)
                    throw new Exception("Network timeout "+a.error+" "+b.error+" "+a.state?.phase);
            }while(!ok());
        }
        try{
            a.Join("127.0.0.1","");
            b.Join("127.0.0.1",a.state.code);
            Wait(()=>a.Online&&b.Online&&a.state.enemyOnline&&b.state.enemyOnline);
            a.Send("ready");b.Send("ready");Wait(()=>a.state.phase=="PLAY"&&b.state.phase=="PLAY");
            a.Send("charge",1);Wait(()=>a.state.seq>=2);Thread.Sleep(690);
            a.Send("fire",1,b.state.me);Wait(()=>b.state.hp==55);
            b.Reconnect();Wait(()=>b.Online&&a.state.enemyOnline);
            Thread.Sleep(970);
            for(int i=0;i<3;i++){a.Send("fire",0,b.state.me);Thread.Sleep(385);}
            Wait(()=>a.state.winner==1&&b.state.phase=="END");
            a.Send("ready");b.Send("ready");Wait(()=>a.state.round==2&&b.state.round==2);
        }finally{a.Leave();b.Leave();}
        // Best of three: names, calibration, the common start, reload, the end when the rival leaves.
        try{
            a.Join("127.0.0.1","",true);b.Join("127.0.0.1",a.state.code,true);
            Wait(()=>a.Online&&b.Online&&a.state.enemyOnline&&b.state.enemyOnline);
            a.Send("calibrate",4,0,"Anna");b.Send("calibrate",9,0,"");
            Wait(()=>a.state.enemyCalibrated&&b.state.enemyCalibrated&&b.state.enemyName=="Anna"&&b.state.enemyWeapon==4);
            a.Send("ready");Wait(()=>b.state.enemyReady);a.Send("unready");Wait(()=>!b.state.enemyReady);
            a.Send("ready");b.Send("ready");Wait(()=>a.state.phase=="COUNTDOWN"&&b.state.phase=="COUNTDOWN");
            float at=UnityEngine.Time.realtimeSinceStartup;int hp=a.state.hp;b.Send("fire",9,a.state.me);
            float left(Link l)=>l.state.ms*.001f-l.Age;
            if(Math.Abs(left(a)-left(b))>.15f)throw new Exception("countdown differs "+left(a)+" "+left(b));
            Wait(()=>a.state.phase=="PLAY"&&b.state.phase=="PLAY");
            if(a.state.hp!=hp||a.state.maxHp!=100||a.state.targetWins!=2)throw new Exception("start state");
            a.Send("fire",4,b.state.me);Wait(()=>b.state.hp<100&&b.state.enemyShotId>0&&a.state.hits==1);
            if(a.state.ammo[4]!=29)throw new Exception("magazine");a.Send("reload",4);Wait(()=>a.state.reloadMs>0);Wait(()=>a.state.reloadMs==0&&a.state.ammo[4]==30);
            while(b.state.hp>0&&a.state.phase=="PLAY"){a.Send("fire",0,b.state.me);var t=Stopwatch.StartNew();Wait(()=>t.ElapsedMilliseconds>330);}
            Wait(()=>a.state.phase=="BREAK"&&b.state.phase=="BREAK");
            Console.WriteLine("break: roundWinner "+a.state.roundWinner+" wins "+a.state.wins+" history "+a.state.history);
            if(a.state.roundWinner!=a.state.me||b.state.enemyWins!=1)throw new Exception("round winner");
            b.Leave();Wait(()=>a.Gone);
            if(a.state.phase!="END"||a.state.winner!=a.state.me||a.error!=null)throw new Exception("leaving "+a.state.phase+" "+a.state.winner);
            Console.WriteLine("series over the network passed");
        }finally{a.Leave();b.Leave();}
    }
}
