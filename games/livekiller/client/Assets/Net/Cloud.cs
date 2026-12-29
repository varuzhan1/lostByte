using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Rift {
// The same progress on a server (backend/Players.java). Off in this version: GameConfig.cloud is false and there is no address.
// Nothing waits for it: every failure only means that the next game tries again.
public sealed class Cloud {
    [Serializable] class Key { public string key; }
    [Serializable] class Saved { public int revision; public Progress body; }
    [Serializable] class Score { public string run,mode; public int grade,score,seconds,wave; }
    readonly string root;
    public string key="";
    public int revision;
    public bool busy;
    public long status;
    Cloud(string address){root=address+"/v1/";}
    // Only a server with a name and with TLS; a bare address is for checks on a computer.
    public static Cloud Open(string address,bool check=false){
        Uri uri;
        if(!Uri.TryCreate(address,UriKind.Absolute,out uri)||uri.AbsolutePath!="/"||uri.UserInfo!=""||uri.Query!="")return null;
        return check||uri.Scheme=="https"&&uri.HostNameType==UriHostNameType.Dns?new Cloud(uri.GetLeftPart(UriPartial.Authority)):null;
    }
    IEnumerator Ask(string method,string path,string body,Action<string> done){
        using(var req=new UnityWebRequest(root+path,method)){
            req.downloadHandler=new DownloadHandlerBuffer();
            req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.timeout=8;req.redirectLimit=0;
            req.SetRequestHeader("Content-Type","application/json");
            if(key!="")req.SetRequestHeader("Authorization","Key "+key);
            yield return req.SendWebRequest();
            status=req.responseCode;done(req.downloadHandler.text);
        }
    }
    // Sends the save. When another phone was faster both are joined, nothing gets lost, and the result is sent again.
    public IEnumerator Sync(Progress mine,Action<Progress> joined){
        if(busy||mine.frozen)yield break;
        busy=true;string text=null;
        if(key==""){yield return Ask("POST","player","",s=>text=s);if(status==200)key=JsonUtility.FromJson<Key>(text).key;}
        for(int i=0;key!=""&&i<3;i++){
            yield return Ask("PUT","save",JsonUtility.ToJson(new Saved{revision=revision,body=mine}),s=>text=s);
            if(status!=200&&status!=409)break;
            var held=JsonUtility.FromJson<Saved>(text);revision=held.revision;
            if(status==200)break;
            if(held.body==null||!held.body.Sound||held.body.version>Progress.Version)break;
            mine=Progress.Merge(mine,held.body);joined(mine);
        }
        busy=false;
    }
    public IEnumerator Send(Mission m,int grade){
        if(key==""||!m.quest.Extra||!m.done)yield break;
        yield return Ask("POST","scores",JsonUtility.ToJson(new Score{run=new Guid(m.run).ToString(),mode=m.quest.mode,grade=grade,score=m.score,seconds=Math.Max(1,m.tick/Match.Rate),wave=m.wave}),s=>{});
    }
}
}
