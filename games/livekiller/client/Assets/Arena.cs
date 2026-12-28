using System.Collections.Generic;
using UnityEngine;
using Rift;

[RequireComponent(typeof(Camera),typeof(AudioListener))]
public partial class Arena:MonoBehaviour {
    public GameConfig config;
    enum Page { Intro, Safety, Permissions, Calibration, CameraIssue, Home, Gear, Options, Controls, Privacy, Credits, Profile, Diagnostics, Network, Lobby, Game, Pause, Result }
    Page page;
    Camera view;
    Texture2D launchIcon;
    Feed feed;
    Rig rig;
    Link net;
    Foley sound;
    Light key;
    Match solo;
    Snapshot snap {get{return net.state;}}
    bool duel,aim,gyro,dragging,held,consent;
    float chargeAt=-1,readyAt,flashAt,hitAt,tilt,yaw,average,boot;
    int weapon,round=-1,previousHp,previousHits,lastSecond,bursts;
    Vector2 lastPointer,velocity;
    Quaternion neutral,prev;
    readonly Dictionary<Unit,GameObject> actors=new Dictionary<Unit,GameObject>();
    readonly List<Unit> removed=new List<Unit>();
    readonly Stack<GameObject>[] pool=new Stack<GameObject>[5];
    Vector3 endpoint;
    bool registered;
    int hp,score,shots,hits,result;
    float energy,seconds,dryAt,healAt;
    bool newBest;
    void Awake(){
        if(!config)config=ScriptableObject.CreateInstance<GameConfig>();
        launchIcon=Resources.Load<Texture2D>("LaunchIcon");
        view=GetComponent<Camera>();view.fieldOfView=60;view.nearClipPlane=.02f;
        view.clearFlags=CameraClearFlags.SolidColor;
        feed=gameObject.AddComponent<Feed>();net=gameObject.AddComponent<Link>();
        sound=gameObject.AddComponent<Foley>();
        key=new GameObject("Aurora").AddComponent<Light>();key.type=LightType.Directional;
        key.transform.rotation=Quaternion.Euler(48,-32,0);
        RenderSettings.ambientLight=new Color(.24f,.27f,.32f);
        rig=Rig.Make(transform);
        for(int i=0;i<5;i++)pool[i]=new Stack<GameObject>();
        LoadOptions();view.backgroundColor=colors[0];
        boot=Time.unscaledTime;Input.multiTouchEnabled=true;
        Application.lowMemory+=LowMemory;
    }
    Quaternion Sensor(){
        Quaternion q=Input.gyro.attitude;
        return Quaternion.Euler(90,0,0)*new Quaternion(q.x,q.y,-q.z,-q.w)*Quaternion.Euler(0,0,Screen.orientation==ScreenOrientation.LandscapeRight?-90:90);
    }
    void Center(){
        yaw=tilt=0;dragging=false;lookFinger=fireFinger=-1;
        gyro=SystemInfo.supportsGyroscope&&motion&&!duel&&!feed.Spatial;
        if(feed.Spatial)feed.Recenter();
        if(gyro){Input.gyro.enabled=true;neutral=Quaternion.Inverse(Sensor());}
        orientation=Screen.orientation;
        transform.rotation=prev=Quaternion.identity;velocity=Vector2.zero;
    }
    void Look(){
        if(gyro||!duel&&motion&&feed.Spatial&&feed.Tracking){
            var angles=(feed.Spatial?feed.Attitude:neutral*Sensor()).eulerAngles;
            yaw=Mathf.Clamp(Mathf.DeltaAngle(0,angles.y),-52,52);
            tilt=Mathf.Clamp(Mathf.DeltaAngle(0,angles.x),-34,34);
        }else if(!duel&&!Application.isMobilePlatform&&Input.touchCount==0){
            Vector2 p=Input.mousePosition;
            if(Input.GetMouseButtonDown(0)){dragging=Virtual(p).y>80&&Virtual(p).y<340;lastPointer=p;}
            if(!Input.GetMouseButton(0))dragging=false;
            if(dragging){
                Swipe((p-lastPointer)/scale);lastPointer=p;
            }
        }
        transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(tilt,yaw,0),1-Mathf.Exp(-25*Time.deltaTime));
        Vector3 v=(Quaternion.Inverse(prev)*transform.rotation).eulerAngles;
        velocity=new Vector2(Mathf.DeltaAngle(0,v.y),Mathf.DeltaAngle(0,v.x))/Mathf.Max(.001f,Time.deltaTime);
        prev=transform.rotation;
    }
    void ClearUnits(){
        foreach(var pair in actors){pair.Value.SetActive(false);pool[pair.Key.kind].Push(pair.Value);}
        actors.Clear();
    }
    void DrawUnits(){
        removed.Clear();
        foreach(var pair in actors)if(pair.Key.stage==Stage.Down){
            removed.Add(pair.Key);lastAttack.Remove(pair.Key);pair.Value.SetActive(false);pool[pair.Key.kind].Push(pair.Value);
        }
        foreach(var u in removed)actors.Remove(u);
        foreach(Unit u in solo.units){
            GameObject go;
            if(!actors.TryGetValue(u,out go)){
                go=pool[u.kind].Count>0?pool[u.kind].Pop():Forge.Drone(u.kind);
                go.SetActive(true);actors.Add(u,go);
            }
            Transform tr=go.transform;
            tr.position=new Vector3((float)u.x,(float)u.y,(float)u.z);
            tr.rotation=Quaternion.LookRotation(tr.position)*Quaternion.Euler(0,0,8*Mathf.Sin(u.age*.02f));
            tr.localScale=Vector3.one*(float)u.size*Mathf.Min(1,u.age/35f);
            if(u.stage==Stage.Warn)lastAttack[u]=u.next;
            if(lastAttack.TryGetValue(u,out int attack)&&u.age>=attack){
                lastAttack.Remove(u);Forge.Shot(tr.position,transform.forward*.48f,true,Effects,false);Sfx(7,tr.position.x/5);
            }
        }
    }
    readonly Dictionary<Unit,int> lastAttack=new Dictionary<Unit,int>();
    Unit Sight(){
        if(duel||solo==null)return null;
        // ARKit may supply an asymmetric projection. Use the exact HUD pixel ray.
        var ray=view.ViewportPointToRay(new Vector3(.5f,.5f,0));
        Unit nearest=null;float depth=100;
        foreach(var pair in actors){
            if(pair.Key.stage==Stage.Spawn||pair.Key.stage==Stage.Down)continue;
            Vector3 pos=pair.Value.transform.position-ray.origin;
            float z=Vector3.Dot(pos,ray.direction);
            if(z>0&&z<depth&&(pos-ray.direction*z).magnitude<pair.Key.size*.52){
                nearest=pair.Key;depth=z;
            }
        }
        return nearest;
    }
    void StartSolo(bool waves){
        duel=false;ClearUnits();lastAttack.Clear();
        solo=new Match(waves,config.weapons);solo.weapon=weapon;StartRound();
    }
    void StartRound(){
        previousHp=hp=100;energy=100;previousHits=shots=hits=score=result=0;
        aim=held=newBest=false;chargeAt=-1;readyAt=dryAt=healAt=0;lastSecond=-1;Center();page=Page.Game;Sfx(11);
        Screen.sleepTimeout=SleepTimeout.NeverSleep;
    }
    void ExitGame(){
        net.Leave();feed.Opponent=0;feed.StopFeed();duel=false;round=-1;
        ClearUnits();solo=null;Rest();page=Page.Home;result=0;held=aim=false;chargeAt=-1;
        transform.rotation=Quaternion.identity;velocity=Vector2.zero;
    }
    void Finish(int outcome){
        result=outcome;page=Page.Result;Sfx(result<0?9:8);Rest();
        if(!duel)feed.StopFeed();
        PlayerPrefs.SetInt("matches",PlayerPrefs.GetInt("matches")+1);
        PlayerPrefs.SetInt("points",PlayerPrefs.GetInt("points")+score);
        string best=duel?"best2":solo.survival?"best1":"best0";
        newBest=score>PlayerPrefs.GetInt(best);
        if(newBest)PlayerPrefs.SetInt(best,score);
        PlayerPrefs.SetInt("hits",PlayerPrefs.GetInt("hits")+hits);
        PlayerPrefs.SetInt("shots",PlayerPrefs.GetInt("shots")+shots);PlayerPrefs.Save();
    }
    void Sync(){
        if(snap==null||page==Page.CameraIssue||page==Page.Calibration)return;
        feed.Opponent=3-snap.me;
        if(page==Page.Network)page=Page.Lobby;
        if(snap.phase=="COUNTDOWN"||snap.phase=="LOBBY"){
            page=Page.Lobby;
            if(snap.phase=="COUNTDOWN"&&snap.ms/1000!=lastSecond){lastSecond=snap.ms/1000;Sfx(10);}
            return;
        }
        if(snap.round!=round){round=snap.round;StartRound();}
        hp=snap.hp;energy=snap.energy;shots=snap.shots;hits=snap.hits;score=snap.score;seconds=snap.ms*.001f;
        if(snap.phase=="END"&&page!=Page.Result)Finish(snap.winner==0?0:snap.winner==snap.me?1:-1);
    }
    void Trigger(){
        var gun=config.weapons[weapon];
        if(Time.time<readyAt||!duel&&solo.recharge>0)return;
        if(energy<gun.cost){dryAt=Time.time+.8f;readyAt=Time.time+.25f;Sfx(13);return;}
        if(gun.mode==FireMode.Hold&&(chargeAt<0||Time.time-chargeAt<.62f||Time.time-chargeAt>3.9f))return;
        Unit target=Sight();
        if(duel){
            if(!net.Online||!feed.Live||!feed.Calibrated)return;
            net.Send("fire",System.Array.IndexOf(Emitter.Duel,weapon),feed.Locked?feed.Opponent:0);
        }else if(!solo.Fire(target))return;
        readyAt=Time.time+gun.cooldown/120f;
        endpoint=target==null?view.ViewportPointToRay(new Vector3(.5f,.5f,0)).GetPoint(9):actors[target].transform.position;
        registered=duel?feed.Locked:solo.hits>previousHits;
        Pulse();
        if(gun.mode==FireMode.Burst){bursts=2;Invoke(nameof(Echo),.075f);}
    }
    void Echo(){if(page!=Page.Game||config.weapons[weapon].mode!=FireMode.Burst)return;Pulse();if(--bursts>0)Invoke(nameof(Echo),.075f);}
    void Pulse(){
        rig.Fire();sound.Gun(weapon,volume);Forge.Shot(rig.muzzle.position,endpoint,false,Effects,registered);
    }
    void Next(){
        weapon=duel?Emitter.Duel[(System.Array.IndexOf(Emitter.Duel,weapon)+1)%Emitter.Duel.Length]:(weapon+1)%config.weapons.Length;chargeAt=-1;held=false;
        if(solo!=null){solo.weapon=weapon;solo.charge=-1;}Sfx(11);
    }
    void Pause(){
        CaptureStats();page=Page.Pause;Rest();
        if(!duel)feed.StopFeed();
    }
    void OnApplicationFocus(bool focused){
        if(!focused&&page==Page.Game)Pause();
        if(focused&&settingsPending){settingsPending=false;Calibrate(waveChoice,resuming);}
    }
    void OnApplicationPause(bool paused){
        if(paused&&page==Page.Game)Pause();
        if(!paused&&duel&&snap!=null&&!net.Online)net.Reconnect();
    }
    void Update(){
        Layout();
        average=Mathf.Lerp(average,Time.unscaledDeltaTime,.06f);
        Adapt();
        if(page==Page.Calibration){
            if(consent&&(feed.Denied||!feed.Live&&Time.unscaledTime-calibrationStart>10))CameraProblem();
        }
        if(page==Page.Intro&&Time.unscaledTime-boot>1.25f){
            page=Page.Safety;
            if(launchIcon)Resources.UnloadAsset(launchIcon);
            launchIcon=null;
        }
        if(duel){if(System.Array.IndexOf(Emitter.Duel,weapon)<0)weapon=0;Sync();}
        if(duel&&page==Page.Game&&net.error!=null)Pause();
        if(page==Page.Game&&consent){
            if(feed.Live)lastLive=Time.unscaledTime;
            else if(Time.unscaledTime-lastLive>2){
                waveChoice=!duel&&solo.survival;resuming=true;
                Pause();CameraProblem();
            }
        }
        bool playing=page==Page.Game;
        if(playing&&Input.GetKeyDown(KeyCode.Escape)){Pause();playing=false;}
        bool fire=playing&&ControlsInput();
        playing=page==Page.Game;
        if(playing&&(!duel||net.Online&&feed.Live)){
            Look();
            var mode=config.weapons[weapon].mode;
            if(fire&&!held&&mode==FireMode.Hold&&energy>=config.weapons[weapon].cost&&Time.time>=readyAt){
                if(duel||solo.Begin()){chargeAt=Time.time;if(duel)net.Send("charge",1);}
            }
            if(mode==FireMode.Hold?held&&!fire:fire&&(!held||mode==FireMode.Auto))Trigger();
            if(!fire)chargeAt=-1;held=fire;
            if(!duel){
                solo.Update(Time.deltaTime);DrawUnits();
                hp=solo.hp;shots=solo.shots;hits=solo.hits;energy=(float)solo.energy;score=solo.score;
                seconds=solo.survival?solo.tick/120f:60-solo.tick/120f;
                if(solo.done)Finish(solo.outcome);
            }
            if(hp<previousHp){hitAt=Time.time+.25f;Sfx(6);Buzz(true);}
            if(hits>previousHits){flashAt=Time.time+.17f;Sfx(5);Buzz(false);}
            if(hp>previousHp)healAt=Time.time+1.6f;
            previousHp=hp;previousHits=hits;
        }
        bool stand=page==Page.Gear||page==Page.Home,show=page==Page.Game||page==Page.Result||stand;
        rig.gameObject.SetActive(show);
        if(show)rig.Pose(weapon,aim&&playing,chargeAt>=0,solo!=null&&solo.recharge>0,stand,fx,velocity,Mathf.Clamp01((hitAt-Time.time)*4),result);
        key.intensity=Mathf.Lerp(key.intensity,feed.Live ? .6f+feed.Light:1.1f,Time.deltaTime*3);
        sound.Bed(playing,volume*.55f);
        if(page==Page.Game&&config.diagnostics&&Time.unscaledTime>=sampleAt){CaptureStats();sampleAt=Time.unscaledTime+.75f;}
    }
    void Sfx(int index,float pan=0){sound.Play(index,index==0?uiVolume:volume,pan);}
}
