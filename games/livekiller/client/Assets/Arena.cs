using System.Collections.Generic;
using UnityEngine;
using Rift;

[RequireComponent(typeof(Camera),typeof(AudioListener))]
public partial class Arena:MonoBehaviour {
    public GameConfig config;
    enum Page { Intro, Safety, Permissions, Calibration, CameraIssue, Home, Story, Gear, Options, Controls, Privacy, Credits, Profile, Diagnostics, Sound, Audition, Network, Lobby, Game, Pause, Result }
    Page page;
    Camera view;
    Texture2D launchIcon;
    Feed feed;
    Rig rig;
    Link net;
    GameAudioManager sound;
    Hall hall;
    Light key;
    Match solo;
    Snapshot snap {get{return net.state;}}
    bool duel,aim,gyro,dragging,held,consent;
    float chargeAt=-1,readyAt,flashAt,hitAt,average,boot;
    // The player's own aim: joystick or swipe. The turn of the phone is added to it. Nothing else moves the reticle.
    float tilt,yaw;
    Vector2 stick;
    int weapon,round=-1,previousHp,previousHits,lastSecond,bursts;
    Vector2 lastPointer,velocity;
    Quaternion neutral,prev;
    readonly Dictionary<Unit,GameObject> actors=new Dictionary<Unit,GameObject>();
    readonly List<Unit> removed=new List<Unit>();
    readonly List<Fly> falling=new List<Fly>();
    readonly Stack<GameObject>[] pool=new Stack<GameObject>[7];
    Vector3 endpoint;
    bool registered;
    int hp,score,shots,hits,result;
    int ammo;
    float seconds,dryAt,levelAt,alarmAt;
    int shownLevel;
    bool newBest;
    // Points that fly up from the place of a hit.
    struct Pop {public Vector3 at;public int points,many;public float since;public bool kill;}
    readonly Pop[] pops=new Pop[8];
    int nextPop;
    void Awake(){
        if(!config)config=ScriptableObject.CreateInstance<GameConfig>();
        launchIcon=Resources.Load<Texture2D>("LaunchIcon");
        view=GetComponent<Camera>();view.fieldOfView=60;view.nearClipPlane=.02f;
        view.clearFlags=CameraClearFlags.SolidColor;
        feed=gameObject.AddComponent<Feed>();net=gameObject.AddComponent<Link>();
        sound=gameObject.AddComponent<GameAudioManager>();
        key=new GameObject("Aurora").AddComponent<Light>();key.type=LightType.Directional;
        key.transform.rotation=Quaternion.Euler(48,-32,0);
        RenderSettings.ambientLight=new Color(.24f,.27f,.32f);
        WeaponAudioController.ReloadTime=(float)config.balance.reloadSeconds;
        mount=new GameObject("Mount").transform;mount.SetParent(transform,false);rig=Rig.Make(mount);hall=Hall.Make();
        for(int i=0;i<7;i++)pool[i]=new Stack<GameObject>();
        LoadStory();LoadOptions();view.backgroundColor=new Color(.42f,.45f,.48f);
#if LK_PREVIEW
        Preview();
#endif
        useGUILayout=false;      // only fixed rectangles: no layout pass and no garbage from it
        boot=Time.unscaledTime;Input.multiTouchEnabled=true;
        Application.lowMemory+=LowMemory;
    }
    Quaternion Sensor(){
        Quaternion q=Input.gyro.attitude;
        return Quaternion.Euler(90,0,0)*new Quaternion(q.x,q.y,-q.z,-q.w)*Quaternion.Euler(0,0,Screen.orientation==ScreenOrientation.LandscapeRight?-90:90);
    }
    void Center(){
        yaw=tilt=0;stick=Vector2.zero;dragging=false;lookFinger=fireFinger=stickFinger=-1;
        gyro=SystemInfo.supportsGyroscope&&motion&&!duel&&!feed.Spatial;
        if(feed.Spatial)feed.Recenter();
        if(gyro){Input.gyro.enabled=true;neutral=Quaternion.Inverse(Sensor());}
        orientation=Screen.orientation;
        transform.rotation=prev=Quaternion.identity;velocity=Vector2.zero;
    }
    void Look(){
        float turned=0,raised=0;
        if(!duel&&stick.magnitude>0){
            // Fine near the middle, quick at the edge; slower through the sights.
            float rate=(aim?46:92)*sensitivity*stick.magnitude*Time.deltaTime;
            yaw+=stick.x*rate;tilt+=stick.y*rate*.75f;
        }
        if(gyro||!duel&&motion&&feed.Spatial&&feed.Tracking){
            var angles=(feed.Spatial?feed.Attitude:neutral*Sensor()).eulerAngles;
            turned=Mathf.DeltaAngle(0,angles.y);raised=Mathf.DeltaAngle(0,angles.x);
        }else if((!duel||feed.Simulated)&&!Application.isMobilePlatform&&Input.touchCount==0){
            Vector2 p=Input.mousePosition;
            if(Input.GetMouseButtonDown(0)){dragging=Virtual(p).y>80&&Virtual(p).y<340;lastPointer=p;}
            if(!Input.GetMouseButton(0))dragging=false;
            if(dragging){
                Swipe((p-lastPointer)/scale);lastPointer=p;
            }
        }
        // At the border the joystick stops, so it answers at once when it is pulled back.
        yaw=Mathf.Clamp(turned+yaw,-52,52)-turned;tilt=Mathf.Clamp(raised+tilt,-34,34)-raised;
        transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(raised+tilt,turned+yaw,0),1-Mathf.Exp(-25*Time.deltaTime));
        Vector3 v=(Quaternion.Inverse(prev)*transform.rotation).eulerAngles;
        velocity=new Vector2(Mathf.DeltaAngle(0,v.y),Mathf.DeltaAngle(0,v.x))/Mathf.Max(.001f,Time.deltaTime);
        prev=transform.rotation;
    }
    void ClearUnits(){
        foreach(var pair in actors){pair.Value.SetActive(false);pool[pair.Key.kind].Push(pair.Value);}
        actors.Clear();
        foreach(var fly in falling)fly.Finish();
        falling.Clear();
    }
    void DrawUnits(){
        removed.Clear();
        foreach(var pair in actors)if(pair.Key.stage==Stage.Down){
            removed.Add(pair.Key);diving.Remove(pair.Key);
            var fly=pair.Value.GetComponent<Fly>();fly.Fall(pool[pair.Key.kind]);falling.Add(fly);
        }
        foreach(var u in removed)actors.Remove(u);
        for(int i=falling.Count-1;i>=0;i--)if(!falling[i].Falling)falling.RemoveAt(i);
        foreach(Unit u in solo.units){
            GameObject go;
            if(!actors.TryGetValue(u,out go)){
                go=pool[u.kind].Count>0?pool[u.kind].Pop():Forge.Insect(u.kind);
                go.SetActive(true);go.GetComponent<Fly>().Wake((float)(u.offset*1.7+u.kind));actors.Add(u,go);
            }
            Transform tr=go.transform;
            tr.position=new Vector3((float)u.x,(float)u.y,(float)u.z);
            var fly=go.GetComponent<Fly>();fly.open=u.open;fly.sitting=u.stage==Stage.Rest;
            if(fly.sitting){
                // Feet on the surface, the back away from it.
                var s=mission.room[Mathf.Clamp(u.place,0,mission.room.Count-1)];
                var up=Vector3.Cross(new Vector3((float)s.ax,(float)s.ay,(float)s.az),new Vector3((float)s.bx,(float)s.by,(float)s.bz)).normalized;
                if(Vector3.Dot(up,tr.position-transform.position)>0)up*=-1;
                var turn=Quaternion.FromToRotation(Vector3.up,up);
                if(u.kind==Mission.Nest){tr.rotation=turn;tr.position+=up*.2f*(float)u.size;}
                else{tr.rotation=Quaternion.Slerp(tr.rotation,turn*Quaternion.Euler(0,(float)u.offset*60,0),1-Mathf.Exp(-9*Time.deltaTime));tr.position+=up*.25f*(float)u.size*Mathf.Min(1,(u.age-u.since)/40f);}
            }else tr.rotation=Quaternion.LookRotation(tr.position)*Quaternion.Euler(0,0,8*Mathf.Sin(u.age*.02f));
            tr.localScale=Vector3.one*(float)u.size*Mathf.Min(1,u.age/35f);
            if(u.stage!=Stage.Attack)diving.Remove(u);
            else if(diving.Add(u))sound.Play(Fx.Fly,tr.position);
        }
    }
    readonly HashSet<Unit> diving=new HashSet<Unit>();
    // What lies exactly on the line of the shot. It is asked only at the moment of a shot: the aim is never helped or corrected.
    const float BodySize=.42f;      // the visible body of a fly without its wings
    Unit Sight(){
        if(duel||solo==null)return null;
        // ARKit may supply an asymmetric projection. Use the exact HUD pixel ray.
        var ray=view.ViewportPointToRay(new Vector3(.5f,.5f,0));
        Unit nearest=null;float depth=100;
        foreach(var pair in actors){
            if(pair.Key.stage==Stage.Spawn||pair.Key.stage==Stage.Down)continue;
            Vector3 pos=pair.Value.transform.position-ray.origin;
            float z=Vector3.Dot(pos,ray.direction);
            if(z>0&&z<depth&&(pos-ray.direction*z).magnitude<pair.Key.size*BodySize){
                nearest=pair.Key;depth=z;
            }
        }
        return nearest;
    }
    void StartSolo(bool waves){
        duel=false;ClearUnits();diving.Clear();
        if(quest!=null)StartMission();
        else{solo=new Match(waves,config.weapons,config.balance,++games*7919+System.Environment.TickCount);solo.weapon=weapon;}
        StartRound();
    }
    int games;
    void StartRound(){
        previousHp=hp=duel?100:solo.hp;ammo=config.weapons[weapon].magazine;System.Array.Clear(pops,0,pops.Length);shownLevel=0;alarmAt=0;previousHits=shots=hits=score=result=0;
        HapticFeedbackController.Prepare();aim=held=newBest=false;chargeAt=-1;readyAt=dryAt=0;lastSecond=-1;Center();page=Page.Game;
        if(!duel){Sfx(Fx.Go);Feel(Haptic.Round);}
        Screen.sleepTimeout=SleepTimeout.NeverSleep;
    }
    void ExitGame(){
        sound.player.Stop();sound.opponent.Stop();rig.Interrupt();
        net.Leave();feed.Opponent=0;
#if LK_PREVIEW
        ForgetTag();if(rival)Destroy(rival.gameObject);
#endif
        feed.StopFeed();duel=false;round=-1;
        ClearUnits();solo=null;Rest();page=quest!=null?Page.Story:Page.Home;quest=null;transform.position=Vector3.zero;result=0;held=aim=false;chargeAt=-1;
        transform.rotation=Quaternion.identity;velocity=Vector2.zero;
    }
    int record;
    void Finish(int outcome){
        result=outcome;page=Page.Result;Sfx(result>0?Fx.Victory:result<0?Fx.Defeat:Fx.Draw);Feel(result>0?Haptic.Victory:Haptic.Event);Rest();
        if(!duel)feed.StopFeed();
        PlayerPrefs.SetInt("matches",PlayerPrefs.GetInt("matches")+1);
        PlayerPrefs.SetInt("points",PlayerPrefs.GetInt("points")+score);
        if(!duel&&mission!=null)EndMission();else{
        string best=duel?"best2":solo.campaign?"record1":"record0";      // new names: the points are counted in another way now
        newBest=score>PlayerPrefs.GetInt(best);
        if(newBest)PlayerPrefs.SetInt(best,score);
        record=PlayerPrefs.GetInt(best);
        if(!duel&&solo.campaign)PlayerPrefs.SetInt("level",Mathf.Max(solo.level,PlayerPrefs.GetInt("level")));
        }
        PlayerPrefs.SetInt("hits",PlayerPrefs.GetInt("hits")+hits);
        PlayerPrefs.SetInt("shots",PlayerPrefs.GetInt("shots")+shots);PlayerPrefs.Save();
    }
    void Trigger(){
        var gun=config.weapons[weapon];
        if(Time.time<readyAt||Reloading||duel&&!Fighting)return;
        if(ammo<=0){if(held)return;dryAt=Time.time+.8f;readyAt=Time.time+.25f;rig.Dry();sound.player.Play(weapon,EquipmentSound.Cue.Empty);Feel(Haptic.Switch);return;}
        if(gun.mode==FireMode.Hold&&(chargeAt<0||Time.time-chargeAt<.62f||Time.time-chargeAt>3.9f))return;
        Unit target=Sight();
        if(duel){
            if(!net.Online||!feed.Live||!feed.Calibrated)return;
            net.Send("fire",weapon,feed.Locked?feed.Opponent:0);
        }else if(!solo.Fire(target))return;
        readyAt=Time.time+gun.cooldown/120f+(duel?Slack:0);
        endpoint=duel&&feed.Visible?RivalPlace(true):target==null?view.ViewportPointToRay(new Vector3(.5f,.5f,0)).GetPoint(9):actors[target].transform.position;
        registered=duel?feed.Locked:solo.points>0;
        if(!duel&&registered){pops[nextPop]=new Pop{at=endpoint,points=solo.points,many=solo.Multiplier,since=Time.time,kill=target.stage==Stage.Down};nextPop=(nextPop+1)%pops.Length;}
        if(!duel&&registered)Forge.Bleed(endpoint,endpoint-transform.position,(float)target.size,target.stage==Stage.Down,Effects);
        Pulse();
        if(gun.mode==FireMode.Burst){bursts=2;Invoke(nameof(Echo),.075f);}
    }
    void Echo(){if(page!=Page.Game||config.weapons[weapon].mode!=FireMode.Burst)return;Pulse();if(--bursts>0)Invoke(nameof(Echo),.075f);}
    void Pulse(){
        rig.Fire();sound.player.Fire(weapon);Feel(weapon==1||weapon>=6?Haptic.Heavy:Haptic.Light);Forge.Shot(rig.muzzle.position,endpoint,false,Effects,duel&&registered);
    }
    void Next(){
        if(Reloading&&duel)return;
        weapon=(weapon+1)%config.weapons.Length;chargeAt=-1;held=false;CancelInvoke(nameof(Echo));
        solo?.Choose(weapon);
        sound.Prepare(weapon);sound.player.Switch(weapon);Feel(Haptic.Switch);
    }
    void Pause(){
        CaptureStats();page=Page.Pause;Rest();sound.player.Stop();rig.Interrupt();
        if(!duel)feed.StopFeed();
    }
    void OnApplicationFocus(bool focused){
        if(!focused&&page==Page.Game&&!feed.Simulated)Pause();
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
        if(duel){Mend();Sync();}
        if(duel&&page==Page.Game&&Lost)Pause();
        Audition();
        if(page==Page.Game&&consent){
            if(feed.Live)lastLive=Time.unscaledTime;
            else if(Time.unscaledTime-lastLive>2){
                waveChoice=!duel&&solo.campaign;resuming=true;
                Pause();CameraProblem();
            }
        }
        bool playing=page==Page.Game;
        if(playing&&Input.GetKeyDown(KeyCode.Escape)){Pause();playing=false;}
        bool fire=playing&&ControlsInput();
        playing=page==Page.Game;
#if LK_CAPTURE
        if(bare)playing=false;
#endif
        if(playing&&(!duel||net.Online&&feed.Live)){
            Look();
            var mode=config.weapons[weapon].mode;
            if(fire&&!held&&mode==FireMode.Hold&&!Reloading&&(!duel||Fighting)&&Time.time>=readyAt){
                if(ammo<=0)Trigger();
                else if(duel||solo.Begin()){chargeAt=Time.time;if(duel)net.Send("charge",weapon);}
            }
            if(mode==FireMode.Hold?held&&!fire:fire&&(!held||mode==FireMode.Auto))Trigger();
            if(!fire)chargeAt=-1;held=fire;
            if(!duel){
                Lead();solo.Update(Time.deltaTime);DrawUnits();
                hp=solo.hp;shots=solo.shots;hits=solo.hits;ammo=solo.Ammo;score=solo.score;
                seconds=solo.campaign?solo.tick/120f:config.balance.trainingSeconds-solo.tick/120f;
                if(solo.Passage>=0&&shownLevel==solo.level){shownLevel=-1;levelAt=Time.time;Sfx(Fx.Level);Feel(Haptic.Victory);}
                else if(solo.Passage<0&&shownLevel!=solo.level){if(shownLevel==0)levelAt=Time.time;shownLevel=solo.level;}
                if(solo.Low&&Time.time>alarmAt){alarmAt=Time.time+1.6f;Sfx(Fx.Warn);Feel(Haptic.Light);}
                if(solo.done)Finish(solo.outcome);
            }
            if(hp<previousHp){hitAt=Time.time+.35f;Sfx(duel?Fx.Hurt:Fx.Bite);Feel(duel?Haptic.Heavy:Haptic.Bite);}
            if(hits>previousHits){flashAt=Time.time+.17f;Sfx(Fx.Hit);Feel(Haptic.Event);}
            if(wasReloading&&!Reloading)Feel(Haptic.Reload);
            wasReloading=Reloading;
            // Hands do not freeze: a quiet player looks at the weapon.
            if(!duel&&rig.Quiet>14&&rig.Inspect())sound.player.Play(weapon,EquipmentSound.Cue.Inspect);
            previousHp=hp;previousHits=hits;
        }
        bool stand=page==Page.Gear||page==Page.Home,show=page==Page.Game||page==Page.Result||stand;
        rig.gameObject.SetActive(show);
        Steady();
        if(show)rig.Pose(weapon,aim&&playing,chargeAt>=0,Reloading,stand,fx,velocity,Mathf.Clamp01((hitAt-Time.time)*4),result);
        key.intensity=Mathf.Lerp(key.intensity,feed.Live ? .6f+feed.Light:1.1f,Time.deltaTime*3);
        sound.Bed(playing);
        // The real picture of the camera is never covered: the hall exists only without it.
        hall.Show((!feed.Live||feed.Simulated)&&!Photo,page==Page.Game||page==Page.Result?1:.62f);
        if(page==Page.Game&&config.diagnostics&&Time.unscaledTime>=sampleAt){CaptureStats();sampleAt=Time.unscaledTime+.75f;}
    }
    Transform mount;
    // ARKit brings the lens of the phone: about 35 degrees of height instead of the 60 the weapon is placed for, so the barrel
    // and the right hand would leave the screen. The mount squeezes the picture back: the same place and size with any lens.
    void Steady(){
        float high=view.projectionMatrix.m11,k=high>.01f?Mathf.Clamp(1/(high*Mathf.Tan(30*Mathf.Deg2Rad)),.3f,1.6f):1;
        if(Loose)k=1;
        mount.localScale=new Vector3(k,k,1);
    }
#if LK_CAPTURE
    bool Loose;
    bool Photo;          // a picture of a real room instead of the hall, see Capture/Shots.cs
#else
    bool Loose=>false;
    bool Photo=>false;
#endif
    bool wasReloading;
    void Sfx(Fx fx)=>sound.Play(fx);
}
