#if LK_PREVIEW
// The version for the owner's check on a computer: the same game, a real duel server, but the printed tag is simulated in the hall.
// Never part of a release: compiled only by BuildArena.Preview.
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Rift;
public partial class Arena {
    Texture2D tagPicture;
    Rival rival;
    float seenSince=-1;
    void Preview(){
        Application.runInBackground=true;
        feed.Simulated=true;host="127.0.0.1";
        PlayerPrefs.SetInt("camera",1);consent=true;
        var o=GameObject.CreatePrimitive(PrimitiveType.Quad);o.name="Simulated tag";Destroy(o.GetComponent<Collider>());
        stand=o.transform;stand.localScale=Vector3.one*.62f;
        var material=new Material(Resources.Load<Shader>("ArenaBackdrop"));material.SetVector("_Crop",new Vector4(1,1,1,0));material.SetFloat("_Flip",1);material.renderQueue=2001;
        o.GetComponent<MeshRenderer>().sharedMaterial=material;o.SetActive(false);
        gameObject.AddComponent<PreviewStand>().arena=this;
        var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-duelshots");
        if(at>=0)StartCoroutine(Tour(args[at+1]));
        at=Array.IndexOf(args,"-check");if(at>=0)StartCoroutine(Check(args[at+1],float.Parse(args[at+2])));
    }
    static Texture2D Tag(int id){
        // The same 7 x 7 cells as markers/1.svg and 2.svg with a white margin.
        const int n=144,cell=16;var t=new Texture2D(n,n,TextureFormat.RGB24,true);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int u=x/cell-1,v=y/cell-1;
            bool inside=u>=0&&v>=0&&u<7&&v<7,frame=u==0||v==0||u==6||v==6,glyph=id==1?u==v||u+v==6:u==3||v==3;
            t.SetPixel(x,y,inside&&(frame||glyph)?Color.black:Color.white);
        }
        t.Apply();return t;
    }
    internal void MoveStand(){
        bool on=duel&&snap!=null&&(page==Page.Game||page==Page.Lobby||page==Page.Pause);
        if(stand.gameObject.activeSelf!=on)stand.gameObject.SetActive(on);
        if(!on){feed.StandVisible=feed.StandLocked=false;seenSince=-1;return;}
        if(!tagPicture){tagPicture=Tag(feed.Opponent);stand.GetComponent<MeshRenderer>().sharedMaterial.mainTexture=tagPicture;}
        float t=Time.time*.35f;
        stand.position=new Vector3(Mathf.Sin(t)*1.7f,.15f+.22f*Mathf.Sin(t*1.7f),6.2f+Mathf.Cos(t*.8f)*.8f);
        stand.rotation=Quaternion.LookRotation(stand.position);
        var p=view.WorldToViewportPoint(stand.position);
        feed.StandVisible=p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1;
        var ray=view.ViewportPointToRay(new Vector3(.5f,.5f,0));var d=stand.position-ray.origin;
        bool inside=(d-ray.direction*Vector3.Dot(d,ray.direction)).magnitude<.36f;
        if(!inside)seenSince=-1;else if(seenSince<0)seenSince=Time.time;
        feed.StandLocked=inside&&Time.time-seenSince>.1f;
    }
    void ForgetTag(){if(tagPicture)Destroy(tagPicture);tagPicture=null;}
    // A second client of the same server that plays by itself.
    void AddRival(){
        if(rival)Destroy(rival.gameObject);
        rival=new GameObject("Rival").AddComponent<Rival>();rival.room=snap.code;rival.host=host.Trim();rival.title=ru?"Бот":"Bot";
    }
    void PreviewLobby(){
        if(snap!=null&&snap.players<2&&!rival&&Btn(new Rect(505,398,225,49),T("Play with a bot","Играть с ботом"),true))AddRival();
    }
    // Walks through a whole duel and saves pictures and measurements.
    IEnumerator Tour(string folder){
        Directory.CreateDirectory(folder);Application.targetFrameRate=60;SoundSettings.mute=true;
        IEnumerator Shoot(string name){yield return new WaitForEndOfFrame();var im=ScreenCapture.CaptureScreenshotAsTexture(1);File.WriteAllBytes(Path.Combine(folder,name+".png"),im.EncodeToPNG());Destroy(im);}
        IEnumerator Until(Func<bool> ok,float limit){float end=Time.unscaledTime+limit;while(!ok()&&Time.unscaledTime<end)yield return null;if(!ok())Debug.LogError("TOUR stuck on "+page+" "+snap?.stage+" "+net.error);}
        yield return new WaitForSeconds(2);ru=true;nick="Командир";PlayerPrefs.SetString("nick",nick);weapon=5;
        page=Page.Home;OpenDuel();yield return new WaitForSeconds(.5f);StartCalibrated();yield return new WaitForSeconds(.4f);yield return Shoot("01-network");
        JoinDuel();yield return Until(()=>page==Page.Lobby&&net.Online,9);yield return new WaitForSeconds(1);yield return Shoot("02-lobby-wait");
        AddRival();rival.skill=.25f;yield return Until(()=>snap.enemyCalibrated&&snap.calibrated,9);yield return new WaitForSeconds(.4f);yield return Shoot("03-lobby-ready");
        for(int match=0;match<2;match++){
            net.Send(match==0?"ready":"rematch");yield return Until(()=>snap.phase=="COUNTDOWN",9);
            int photo=0,round0=-1;bool play=false,over=false;
            while(snap.phase!="END"){
                if(snap.round!=round0){round0=snap.round;play=over=false;photo=0;}
                float left=startAt-Time.unscaledTime;
                if(match==0&&page==Page.Game&&Counting&&startAt<Time.unscaledTime+9&&left<2.75f-photo&&photo<3){photo++;yield return Shoot("04-round"+snap.roundNumber+"-count"+Mathf.CeilToInt(left));}
                if(match==0&&started&&Time.unscaledTime-goAt>.12f&&Time.unscaledTime-goAt<.4f&&photo==3){photo++;yield return Shoot("05-round"+snap.roundNumber+"-go");}
                if(Fighting&&snap.phase=="PLAY"){
                    var d=stand.position;float k=1-Mathf.Exp(-7*Time.deltaTime);
                    yaw=Mathf.Lerp(yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,k);tilt=Mathf.Lerp(tilt,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg,k);
                    if(energy<config.weapons[weapon].cost+2)Recharge();else if(feed.Locked&&rig.Shows(weapon)&&UnityEngine.Random.value<.05f)Trigger();
                    if(match==0&&!play&&snap.shots>1&&Time.time<flashAt){play=true;yield return Shoot("06-round"+snap.roundNumber+"-play");}
                    if(match==0&&Reloading&&reloadUntil-Time.time<.6f&&photo<6){photo=6;yield return Shoot("06-round"+snap.roundNumber+"-reload");}
                }
                if(match==0&&snap.phase=="BREAK"&&shownRound==round&&!over&&Time.unscaledTime-overAt>.5f){over=true;yield return Shoot("07-round"+snap.roundNumber+"-over");}
                yield return null;
            }
            yield return new WaitForSeconds(.8f);yield return Shoot(match==0?"08-result":"09-rematch-result");
            Debug.Log("TOUR match "+(match+1)+": history "+snap.history+" wins "+snap.wins+":"+snap.enemyWins+" hits "+hits+"/"+shots+" winner "+snap.winner);
            weapon=match==0?0:weapon;yield return new WaitForSeconds(1);
        }
        rival.Quit();yield return Until(()=>net.Gone,6);yield return new WaitForSeconds(.3f);yield return Shoot("10-rival-left");
        ExitGame();yield return new WaitForSeconds(.3f);
        SoundSettings.mute=false;page=Page.Sound;yield return new WaitForSeconds(.3f);yield return Shoot("11-sound");
        tried=4;compared=8;sound.Prepare(4);page=Page.Audition;yield return new WaitForSeconds(.5f);yield return Shoot("12-audition");
        int recorded=0;for(int i=0;i<10;i++){sound.Prepare(i);if(sound.Recorded(i))recorded++;}
        Debug.Log("TOUR DONE recorded profiles "+recorded+"/10");Application.Quit();
    }
}
public sealed class PreviewStand:MonoBehaviour {
    internal Arena arena;
    void LateUpdate()=>arena.MoveStand();
}
public sealed class Rival:MonoBehaviour {
    internal string room,host,title;
    internal float skill=.45f;
    Link link;
    float next;
    int weapon,round=-1;
    void Start(){link=gameObject.AddComponent<Link>();weapon=UnityEngine.Random.Range(0,9);link.Join(host,room,true);next=Time.time+1;}
    internal void Quit(){link.Leave();}
    void Update(){
        var s=link.state;
        if(s==null||!link.Online||link.Gone||Time.time<next)return;
        if(!s.calibrated){link.Send("calibrate",weapon,0,title);next=Time.time+.6f;return;}
        if(s.phase=="LOBBY"||s.phase=="END"){if(!s.ready&&s.enemyReady)link.Send(s.phase=="END"?"rematch":"ready");next=Time.time+.8f;return;}
        if(s.phase!="PLAY")return;
        if(round!=s.round){round=s.round;next=Time.time+1.2f;return;}
        var gun=Emitter.Defaults()[weapon];
        if(s.energy<gun.cost){link.Send("reload");next=Time.time+1.3f;return;}
        link.Send("fire",weapon,UnityEngine.Random.value<skill?3-s.me:0);
        next=Time.time+gun.cooldown/120f+UnityEngine.Random.Range(.5f,1.5f);
    }
}
#endif
