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
    public class UploadHandlerRaw {public UploadHandlerRaw(byte[] body){}}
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
        public void SetRequestHeader(string key,string value)=>request.Headers.Add(key,value);
        public object SendWebRequest(){
            using var res=http.Send(request);
            result=res.IsSuccessStatusCode?Result.Success:Result.Failure;
            responseCode=(int)res.StatusCode;
            downloadHandler.text=res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return null;
        }
        public void Dispose()=>request.Dispose();
    }
}
public static class NetHarness {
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
    }
}
