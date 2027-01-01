using System.Collections.Generic;
using UnityEngine;
using Rift;

[RequireComponent(typeof(Camera),typeof(AudioListener))]
public partial class Arena:MonoBehaviour {
    public GameConfig config;
    enum Page { Intro, Safety, Permissions, Calibration, CameraIssue, Home, Story, Zone, Reward, Gear, Store, History, Gloves, Options, Controls, Privacy, Credits, Profile, Modes, Day, Honours, Zoo, Alert, Found, Data, Foot, Renewal, Diagnostics, Sound, Audition, Network, Lobby, Game, Pause, Result }
    Page page;
    Camera view;
    Texture2D launchIcon;
    Feed feed;
    Rig rig;
    Link net;
    GameAudioManager sound;
#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
    Hall hall;      // only for pictures and checks on a computer
    bool Photo;     // a picture of a real room instead of the hall, see Capture/Shots.cs
#endif
    Light key;
    Match solo;
    Snapshot snap {get{return net.state;}}
    bool duel,aim,gyro,dragging,held;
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
    readonly Stack<GameObject>[] pool=new Stack<GameObject>[Forge.Kinds];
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
        feed.relief=config.relief;buzz.screened=feed.Screened;
        sound=gameObject.AddComponent<GameAudioManager>();
        key=new GameObject("Aurora").AddComponent<Light>();key.type=LightType.Directional;
        key.transform.rotation=Quaternion.Euler(48,-32,0);
        RenderSettings.ambientLight=new Color(.24f,.27f,.32f);
        WeaponAudioController.ReloadTime=(float)config.balance.reloadSeconds;
        rig=Rig.Make(transform);
#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
        hall=Hall.Make();
#endif
       
        for(int i=0;i<pool.Length;i++)pool[i]=new Stack<GameObject>();
        LoadStory();LoadOptions();view.backgroundColor=new Color(.10f,.09f,.075f);everything=view.cullingMask;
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
        yaw=tilt=0;stick=Vector2.zero;dragging=false;lookFinger=fireFinger=stickFinger=aimFinger=-1;
        gyro=SystemInfo.supportsGyroscope&&motion&&!duel&&!feed.Spatial;
        if(gyro){Input.gyro.enabled=true;neutral=Quaternion.Inverse(Sensor());}
        orientation=Screen.orientation;
        if(!feed.Spatial){transform.position=Vector3.zero;transform.rotation=Quaternion.identity;}
        prev=transform.rotation;velocity=Vector2.zero;
    }
    void Look(){
        // With ARKit the phone itself is the head of the player: its real place and turn, nothing added and nothing limited.
        if(feed.Spatial){yaw=tilt=0;stick=velocity=Vector2.zero;return;}
        float turned=0,raised=0;
        if(!duel&&stick.magnitude>0){
            // Fine near the middle, quick at the edge; slower through the sights.
            float rate=(aim?46:92)*sensitivity*stick.magnitude*Time.deltaTime;
            yaw+=stick.x*rate;tilt+=stick.y*rate*.75f;
        }
        if(gyro){
            var angles=(neutral*Sensor()).eulerAngles;
            turned=Mathf.DeltaAngle(0,angles.y);raised=Mathf.DeltaAngle(0,angles.x);
        }else if((!duel||feed.Simulated)&&!Application.isMobilePlatform&&Input.touchCount==0){
            Vector2 p=Input.mousePosition;
            if(Input.GetMouseButtonDown(0)){dragging=Virtual(p).y>80&&Virtual(p).y<340;lastPointer=p;}
            if(!Input.GetMouseButton(0))dragging=false;
            if(dragging){
                Swipe((p-lastPointer)/scale);lastPointer=p;
            }
        }
        // Without the camera the player also looks all around. Only up and down there is a border.
        yaw=duel?Mathf.Clamp(turned+yaw,-52,52)-turned:Mathf.DeltaAngle(0,yaw);tilt=Mathf.Clamp(raised+tilt,-62,62)-raised;
        transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(raised+tilt,turned+yaw,0),1-Mathf.Exp(-25*Time.deltaTime));
        Vector3 v=(Quaternion.Inverse(prev)*transform.rotation).eulerAngles;
        velocity=new Vector2(Mathf.DeltaAngle(0,v.y),Mathf.DeltaAngle(0,v.x))/Mathf.Max(.001f,Time.deltaTime);
        prev=transform.rotation;
    }
    void ClearUnits(){
        foreach(var pair in actors){pair.Value.SetActive(false);pool[pair.Key.skin].Push(pair.Value);}
        actors.Clear();
        foreach(var fly in falling)fly.Finish();
        falling.Clear();DropBeasts();splats=0;buzz.Silence();if(traces)traces.Clear();if(covers)covers.Clear();if(shades){shades.Begin();shades.End();}DropSpits();
    }
    void DrawUnits(){
        removed.Clear();
        foreach(var pair in actors)if(pair.Key.stage==Stage.Down){
            removed.Add(pair.Key);diving.Remove(pair.Key);
            var fly=pair.Value.GetComponent<Fly>();fly.Fall(pool[pair.Key.skin],Way(pair.Key),Solid());falling.Add(fly);
        }
        foreach(var u in removed)actors.Remove(u);
        for(int i=falling.Count-1;i>=0;i--)if(!falling[i].Falling)falling.RemoveAt(i);
        foreach(Unit u in solo.units){
            GameObject go;
            if(!actors.TryGetValue(u,out go)){
                go=pool[u.skin].Count>0?pool[u.skin].Pop():Forge.Insect(u.skin);
                go.SetActive(true);{var f=go.GetComponent<Fly>();f.length=(float)u.size;f.brood=u.brood;f.Wake((float)(u.offset*1.7+u.kind));f.Dress(u.kind<Mission.Nest?u.mood:u.kind==Mission.Queen&&mission!=null&&mission.quest.mutant?Fly.Mutant:0);f.Mutate(u.twist);}go.transform.rotation=Quaternion.LookRotation(Flat(-go.transform.position));actors.Add(u,go);
            }
            Transform tr=go.transform;
            tr.position=new Vector3((float)u.x,(float)u.y,(float)u.z);
            var fly=go.GetComponent<Fly>();fly.open=u.open;fly.sitting=u.stage==Stage.Rest;fly.speed=Way(u);fly.angry=u.stage==Stage.Warn||u.stage==Stage.Attack;fly.Hide((float)u.Veil);if(u.mood==Unit.Armour&&!u.shell)fly.Bare();
            float dt=Time.deltaTime;var lift=Vector3.zero;
            if(fly.beast){
                fly.beast.Show(u,transform.position,(float)solo.Warning(u),dt);tr.localScale=Vector3.one*(float)u.size*Mathf.Min(1,u.age/35f);
                if(u.stage!=Stage.Attack)diving.Remove(u);else if(diving.Add(u))Feel(Haptic.Warn);
                continue;
            }
            if(!fly.Nest){
                // Visual only. Leave the simulation, surface selection and the hit centre alone.
                double dx=u.gx-u.x,dy=u.gy-u.y,dz=u.gz-u.z;
                fly.approach=u.stage==Stage.Patrol&&u.Lands
                    ? Mathf.Clamp01((.25f-(float)(dx*dx+dy*dy+dz*dz))/.24f):0;
                fly.distant=(tr.position-transform.position).sqrMagnitude>100*u.size*u.size;
            }
            if(fly.sitting){
                // Feet on the surface, the back away from it.
                var s=u.on;
                var up=Vector3.Cross(new Vector3((float)s.ax,(float)s.ay,(float)s.az),new Vector3((float)s.bx,(float)s.by,(float)s.bz)).normalized;
                if(!s.patch&&Vector3.Dot(up,tr.position-transform.position)>0)up*=-1;
                var turn=Quaternion.FromToRotation(Vector3.up,up);
                if(u.kind==Mission.Nest){
                    if(u.brood<fly.brood)fly.Release();fly.brood=u.brood;
                    var at=fly.Follow(tr.position,dt);fly.Grow(up,at,1-(float)u.hp/u.full);tr.rotation=fly.Stick(up,transform.position-at);tr.position=at+up*.2f*(float)u.size;
                }
                else{
                    // It sits as it came and turns only when it walks.
                    var head=new Vector3((float)u.hx,(float)u.hy,(float)u.hz);fly.walk=(float)u.creep;
                    tr.rotation=Quaternion.Slerp(tr.rotation,head.sqrMagnitude>.5f?Quaternion.LookRotation(head,up):turn*Quaternion.Euler(0,(float)u.offset*60,0),1-Mathf.Exp(-9*dt));lift=up*.25f*(float)u.size*Mathf.Min(1,(u.age-u.since)/40f);}
            }else{
                // The head looks where the fly flies; before an attack and during it at the player. The turn is quick, as saccades are.
                var ahead=fly.angry?transform.position-tr.position:Way(u);
                if(fly.angry||ahead.magnitude>.12f)tr.rotation=Quaternion.Slerp(tr.rotation,Quaternion.LookRotation(Flat(ahead)),1-Mathf.Exp(-14*Time.deltaTime));
                // The last hand's breadth: the body turns its feet to the surface before they touch it.
                if(u.to!=null&&fly.approach>0){
                    var s=u.to;var up=new Vector3((float)s.nx,(float)s.ny,(float)s.nz);if(!s.patch&&Vector3.Dot(up,tr.position-transform.position)>0)up*=-1;
                    var along=Vector3.ProjectOnPlane(Way(u),up);if(along.sqrMagnitude<1e-4f)along=Vector3.ProjectOnPlane(tr.forward,up);
                    if(along.sqrMagnitude>1e-6f)tr.rotation=Quaternion.Slerp(tr.rotation,Quaternion.LookRotation(along,up),1-Mathf.Exp(-16*fly.approach*dt));
                }
            }
            if(!fly.Nest)tr.position+=fly.Rise(lift,dt);
            tr.localScale=Vector3.one*(float)u.size*fly.Grown*(u.kind==Mission.Nest&&mission!=null&&mission.bare?.001f:Mathf.Min(1,u.age/35f));
            if(u.stage!=Stage.Attack)diving.Remove(u);
            else if(diving.Add(u))Feel(Haptic.Warn);
        }
        CastShades();
    }
    // Only on surfaces that are really there, only near them, never over their edge: a fly in the middle of the room has no shadow.
    Shades shades;
    const float ShadeReach=.45f;
    void CastShades(){
        if(!shades)shades=Shades.Make();
        var found=mission!=null?mission.room:solo.walls;shades.Begin();
        foreach(var pair in actors){Unit u=pair.Key;if(u.breed>0){Belly(found,u);Feet(found,pair.Value,u);continue;}Feet(found,pair.Value,u);if(u.kind!=Mission.Nest&&u.Veil<.5)Cast(found,pair.Value.transform.position,(float)u.size*Mathf.Min(1,u.age/35f),u.stage==Stage.Rest?u.on:u.to);}
        foreach(var fly in falling)if(!fly.Nest&&(!fly.beast||!fly.beast.Long))Cast(found,fly.transform.position,fly.transform.localScale.x*(fly.beast?.7f:1));
        shades.End();
    }
    // Every foot that touches something has its own small dark place: this is what holds a body on the floor. Only near ones, not on a slow phone.
    static readonly Vector3[] soles=new Vector3[32];
    void Feet(List<Surface> found,GameObject go,Unit u){
        bool stands=u.breed>0&&u.Crawls?u.air==Unit.Feet&&u.lift<.35:u.stage==Stage.Rest;
        if(effective==0||!stands||u.Veil>.5||(go.transform.position-transform.position).sqrMagnitude>7)return;
        int n=go.GetComponent<Fly>().Soles(soles);float size=(float)u.size;
        bool many=u.kin!=null&&u.kin.chain;
        for(int i=0;i<n;i++)Cast(found,soles[i],size*(many?.06f:.085f),u.on,.15f*size+.015f,.55f);
        // Where a leg goes up from its foot its own shadow begins, sharp at the foot, and runs under the body, away from the light.
        if(effective<2||many||n==0||u.on==null||u.on.guess&&feed.Spatial)return;
        var p=go.transform.position;double high=u.on.Side(p.x,p.y,p.z);var up=new Vector3((float)u.on.nx,(float)u.on.ny,(float)u.on.nz);if(high<0){up*=-1;}
        float far=Mathf.Abs((float)high);if(far>size)return;var under=p-up*far+Aside(up,far);
        for(int i=0;i<n;i++){
            double off=u.on.Side(soles[i].x,soles[i].y,soles[i].z);if(System.Math.Abs(off)>.12f*size+.01f)continue;
            var foot=soles[i]-new Vector3((float)u.on.nx,(float)u.on.ny,(float)u.on.nz)*(float)off;var end=Vector3.Lerp(foot,under,.62f);
            if(!u.on.patch&&(!u.on.Holds(foot.x,foot.y,foot.z)||!u.on.Holds(end.x,end.y,end.z)))continue;
            float dark=Mathf.Clamp(lamp.g,.45f,1)*(.8f+.4f*RoomLight.Sure);
            shades.Line(foot,Vector3.Lerp(foot,end,.45f),up,size*.022f,.46f*dark);shades.Line(foot,end,up,size*.045f,.30f*dark);
        }
    }
    // How far a shadow goes to the side of the thing that is `high` over the surface: far from a lamp that is surely there, little in a light from everywhere.
    static Vector3 Aside(Vector3 up,float high){float over=Vector3.Dot(RoomLight.Key,up);return over>.25f?(RoomLight.Key-up*over)*(-Mathf.Min(1.2f,1/over)*high*(.4f+.35f*RoomLight.Sure)):Vector3.zero;}
    readonly double[] spot=new double[6];
    // A long body has a row of small shadows, a broad one a single shadow under the belly.
    void Belly(List<Surface> found,Unit u){
        float size=(float)u.size*Mathf.Min(1,u.age/35f);
        if(u.trail!=null&&u.air==Unit.Feet)for(int i=0,many=u.breed==Match.Snake&&effective>0?10:5;i<many;i++){u.Spot(.05+.88*i/(many-1),spot);Cast(found,new Vector3((float)spot[0],(float)spot[1],(float)spot[2]),size*(u.breed==Match.Snake?.11f:.26f),u.on);}
        else Cast(found,new Vector3((float)u.x,(float)u.y,(float)u.z),size*(u.breed==Match.Mosquito||u.breed==Match.Wasp?.6f:.95f),u.Crawls&&u.air==Unit.Feet||u.stage==Stage.Rest?u.on:null,ShadeReach,u.Crawls&&u.air==Unit.Feet?.86f:.62f);
    }
    void Cast(List<Surface> found,Vector3 p,float size,Surface own=null,float reach=ShadeReach,float dark=.62f){
        Surface best=null;double near=reach,side=0;
        // A place on the relief is in no list of the room: only its own fly knows it.
        bool patch=own!=null&&own.patch;
        if(patch){side=own.Side(p.x,p.y,p.z);near=System.Math.Abs(side);if(near<reach)best=own;}
        else foreach(var s in found){
            if(s.guess&&feed.Spatial)continue;
            double d=s.Side(p.x,p.y,p.z),a=System.Math.Abs(d);if(a>=near||!s.Holds(p.x-s.nx*d,p.y-s.ny*d,p.z-s.nz*d))continue;
            near=a;best=s;side=d;
        }
        if(best==null)return;
        var n=new Vector3((float)best.nx,(float)best.ny,(float)best.nz);var at=p-n*(float)side;float part=(float)near/reach,r=(size*.60f+(float)near*.22f)*(1.10f-.20f*RoomLight.Sure);
        // The shadow goes away from the lamp or the window of the room, and more so the higher the body is.
        var up=side<0?n*-1:n;if(near>.01){var moved=at+Aside(up,(float)near);if(patch||best.Holds(moved.x,moved.y,moved.z,r*.5f))at=moved;}
        // At the edge of a table the shadow gets smaller instead of hanging in the air.
        for(int i=0;i<3&&!patch&&!best.Holds(at.x,at.y,at.z,r);i++)r*=.7f;
        if(!patch&&!best.Holds(at.x,at.y,at.z,r))return;
        float deep=dark*(1-part)*(1-part)*Mathf.Clamp(lamp.g,.45f,1)*(.92f+.20f*RoomLight.Sure);shades.Add(at,up,r,deep);
        // Close to the surface the middle is darker: there no light gets in at all.
        if(reach==ShadeReach&&part<.35f&&size>.03f)shades.Add(p-n*(float)side,up,r*.55f,deep*.45f*(1-part/.35f));
    }
    static Vector3 Way(Unit u)=>new Vector3((float)u.vx,(float)u.vy,(float)u.vz);
    static Vector3 Flat(Vector3 v){v.y*=.35f;return v.sqrMagnitude>1e-6f?v:Vector3.forward;}
    readonly HashSet<Unit> diving=new HashSet<Unit>();
    // What lies exactly on the line of the shot. It is asked only at the moment of a shot: the aim is never helped or corrected.
    const float BodySize=.60f;      // the radius of the target in lengths of the body: the body, the legs and the base of the wings
    Vector3 sightAt;      // where the shot meets it: a long body is hit at the place that was aimed at
    // ARKit may supply an asymmetric projection. Use the exact HUD pixel ray.
    Ray Centre=>view.ViewportPointToRay(new Vector3(.5f,.5f,0));
    Unit Sight()=>OnLine(Centre);
    // The behaviour of the weapon in the hand. The duel keeps the exact middle: there the server decides.
    readonly Hand hand=new Hand();Quaternion handWas;
    Ray Barrel(){
        var way=Centre;if(duel)return way;
        hand.Shot(weapon,aim,Gun.kick,out double right,out double up);var t=view.transform;
        way.direction=Quaternion.AngleAxis((float)right,t.up)*Quaternion.AngleAxis(-(float)up,t.right)*way.direction;return way;
    }
    Unit OnLine(Ray ray){
        if(duel||solo==null)return null;
        Unit nearest=null;float depth=100;sightAt=ray.GetPoint(6);
        foreach(var pair in actors){
            if(pair.Key.stage==Stage.Spawn||pair.Key.stage==Stage.Down)continue;
            if(pair.Key.breed>0){
                float to=(float)solo.Meet(pair.Key,ray.origin.x,ray.origin.y,ray.origin.z,ray.direction.x,ray.direction.y,ray.direction.z);
                if(to<0||to>=depth||solo.Shut(ray.origin.x,ray.origin.y,ray.origin.z,ray.direction.x,ray.direction.y,ray.direction.z,to-pair.Key.size*pair.Key.kin.thick-.04))continue;
                nearest=pair.Key;depth=to;sightAt=ray.GetPoint(to);continue;
            }
            Vector3 pos=pair.Value.transform.position-ray.origin;
            // Also right at the lens: a fly that is around the start of the ray is hit.
            float z=Mathf.Max(0,Vector3.Dot(pos,ray.direction));
            if(z<depth&&(pos-ray.direction*z).magnitude<pair.Key.size*BodySize){
                // Not through a table or a wall: the shot stays in them.
                if(solo.Shut(ray.origin.x,ray.origin.y,ray.origin.z,ray.direction.x,ray.direction.y,ray.direction.z,z-pair.Key.size*.5-.04))continue;
                nearest=pair.Key;depth=z;sightAt=pair.Value.transform.position;
            }
        }
        return nearest;
    }
    void StartSolo(bool waves){
        duel=false;ClearUnits();diving.Clear();Tune();MenuArt.Leave();owed=0;
        if(quest!=null)StartMission();
        else{solo=new Match(waves,tuned,config.balance,++games*7919+System.Environment.TickCount,Hard);solo.weapon=weapon;solo.walls=feed.Spatial?new List<Surface>():Surface.Plain();}
        if(feed.Spatial)feed.Recenter();
        slapped=0;spitsSeen=callsSeen=0;feltBites=0;biteAt=-9;restAt=-1;blind=false;lostAt=seenAt=-1;income=null;
        Celebrate();StartRound();learnAt=0;
    }
    int games,slapped;
    void StartRound(){
        previousHp=hp=duel?100:solo.hp;ammo=Gun.magazine;System.Array.Clear(pops,0,pops.Length);shownLevel=0;alarmAt=0;previousHits=shots=hits=score=result=0;
        HapticFeedbackController.Prepare();aim=held=newBest=false;hand.Rest();chargeAt=-1;readyAt=dryAt=0;lastSecond=-1;Center();page=Page.Game;
        if(!duel&&!hunting){Sfx(Fx.Go);Feel(Haptic.Round);}
        Screen.sleepTimeout=SleepTimeout.NeverSleep;
    }
    void ExitGame(){
        Settled();      // what has been earned in an unfinished game stays
        sound.player.Stop();sound.opponent.Stop();rig.Interrupt();
        net.Leave();feed.Opponent=0;
#if LK_PREVIEW
        ForgetTag();if(rival)Destroy(rival.gameObject);
#endif
        feed.StopFeed();duel=false;round=-1;
        bool hunted=hunting;if(hunted){hunting=false;weapon=homeGun;}
        ClearUnits();solo=null;Rest();if(Recorder.On)ClipStop();page=hunted?Page.Modes:quest==null?Page.Home:quest.Extra?Page.Modes:Page.Story;quest=null;if(!feed.Spatial)transform.position=Vector3.zero;feed.driven=false;result=0;held=aim=false;chargeAt=-1;
        transform.rotation=Quaternion.identity;velocity=Vector2.zero;
    }
    int record;
    // Damage comes first: before the ordinary taps of the same frame and before the last page.
    void DamageFeedback(){
        if(hp>=previousHp)return;
        hitAt=Time.time+.35f;Sfx(duel?Fx.Hurt:Fx.Bite);haptics.Damage(previousHp,hp);previousHp=hp;
    }
    void Finish(int outcome){
        result=outcome;page=Page.Result;Sfx(result>0?Fx.Victory:result<0?Fx.Defeat:Fx.Draw);Feel(result>0?Haptic.Victory:Haptic.Event);Rest();
        buzz.Silence();splats=0;DropSpits();
        if(!duel)feed.StopFeed();ClipStop();
        AudioListener.pause=false;
        PlayerPrefs.SetInt("matches",PlayerPrefs.GetInt("matches")+1);
        PlayerPrefs.SetInt("points",PlayerPrefs.GetInt("points")+score);
        if(!duel)EndGame();if(duel||mission==null){
        string best=duel?"best2":solo.campaign?"record1":"record0";      // new names: the points are counted in another way now
        newBest=score>PlayerPrefs.GetInt(best);
        if(newBest)PlayerPrefs.SetInt(best,score);
        record=PlayerPrefs.GetInt(best);
        if(!duel&&solo.campaign)PlayerPrefs.SetInt("level",Mathf.Max(solo.level,PlayerPrefs.GetInt("level")));
        }
        PlayerPrefs.SetInt("hits",PlayerPrefs.GetInt("hits")+hits);
        PlayerPrefs.SetInt("shots",PlayerPrefs.GetInt("shots")+shots);PlayerPrefs.Save();Aftermath();
    }
    void Trigger(){
        var gun=Gun;
        if(Time.time<readyAt||Reloading||duel&&!Fighting||Early)return;
        if(ammo<=0){if(held)return;dryAt=Time.time+.8f;readyAt=Time.time+.25f;rig.Dry();sound.player.Play(weapon,EquipmentSound.Cue.Empty);Feel(Haptic.Switch);return;}
        if(gun.mode==FireMode.Swing){Strike(gun);return;}
        if(gun.mode==FireMode.Hold&&(chargeAt<0||Time.time-chargeAt<.62f||Time.time-chargeAt>3.9f))return;
        var way=duel?Centre:Barrel();Unit target=OnLine(way);bool stopped=false;
        if(duel){
            if(!net.Online||!feed.Live||!feed.Calibrated)return;
            net.Send("fire",weapon,feed.Locked?feed.Opponent:0);
        }else{
            int parried=solo.parries;solo.Point(way.origin.x,way.origin.y,way.origin.z,way.direction.x,way.direction.y,way.direction.z);
            if(!solo.Fire(target))return;
            solo.Flash();if(hunting)Tell("fire",hunt.Name(target));
            if(solo.parries>parried){target=null;stopped=true;}
            solo.Alarm(way.origin.x,way.origin.y,way.origin.z,way.direction.x,way.direction.y,way.direction.z);
        }
        readyAt=Time.time+gun.cooldown/120f+(duel?Slack:0);
        endpoint=stopped?new Vector3((float)solo.parryX,(float)solo.parryY,(float)solo.parryZ):duel&&feed.Visible?RivalPlace(true):target==null?way.GetPoint(6):sightAt;
        registered=duel?feed.Locked:solo.points>0;
        if(stopped)Splat();else if(!duel&&target==null)Graze(way,Mathf.Clamp01(gun.power/60f));
        if(!duel&&registered&&target!=null)Wound(target,endpoint,solo.points,target.stage==Stage.Down);
        Pulse();
        if(gun.mode==FireMode.Burst){bursts=2;Invoke(nameof(Echo),.075f);}
    }
    // What a hit leaves: the points, the blood in the air and, after the last hit, drops on the screen.
    void Wound(Unit u,Vector3 at,int points,bool dead){
        pops[nextPop]=new Pop{at=at,points=points,many=solo.Multiplier,since=Time.time,kill=dead};nextPop=(nextPop+1)%pops.Length;
        // A nest is of clay: crumbs, a shake and a dull blow instead of blood.
        if(u.kind==Mission.Nest){
            if(!traces)traces=Marks.Make();
            var back=(transform.position-at).normalized;for(int i=0;i<(dead?4:2);i++)traces.Crumbs(at+back*(float)u.size*.5f+new Vector3(Any(-1,1),Any(-1,1),Any(-1,1))*(float)u.size*.2f,back);
            if(!Melee)sound.Play(Fx.Thud,at);Feel(Haptic.Light);
            if(!dead&&actors.TryGetValue(u,out var clay))clay.GetComponent<Fly>().Struck();
            return;
        }
        // The body itself is heard from where it is; the net of the swatter has its own slap.
        if(dead)sound.Play(Fx.Burst,at);else if(u.breed>0&&!u.open&&u.kin.armour<.7)sound.Play(Fx.Shell,at);else if(!Melee)sound.Play(Fx.Husk,at);
        // A long body bleeds as much as it is thick.
        float wound=u.breed==0?(float)u.size:Mathf.Clamp((float)(u.size*System.Math.Max(u.kin.thick,u.kin.chain?0:.5)*1.6),.10f,.34f);
        Forge.Bleed(at,at-transform.position,wound,dead,Effects,u.breed>0);
        if(dead)Splash(at,wound,u.breed>0);else if(actors.TryGetValue(u,out var go))go.GetComponent<Fly>().Struck();
    }
    // The fly swatter: the hand goes, and the way of the net decides what is hit (Core/Match.cs).
    void Strike(Emitter gun){
        if(!solo.Fire(null))return;
        Tell("fire");
        readyAt=Time.time+gun.cooldown/120f;if(Beyond())farAt=Time.time;rig.Swing();sound.player.Fire(weapon);
    }
    // Something is in the middle of the screen, but the hand does not reach it.
    float farAt=-9;
    bool Beyond(){var u=Sight();if(u!=null&&u.breed>0)return (sightAt-transform.position).magnitude*(u.Crawls&&u.y<transform.position.y-.7?.70f:1)>1.30f+Match.Paddle;return u!=null&&(new Vector3((float)u.x,(float)u.y,(float)u.z)-transform.position).magnitude>1.30f+Match.Paddle+u.size*.6f;}
    void Blows(){
        foreach(var b in solo.blows){
            if(hunting)Tell("slap",hunt.Name(b.unit));
            var at=new Vector3((float)b.unit.x,(float)b.unit.y,(float)b.unit.z);
            Wound(b.unit,at,b.points,b.dead);sound.Play(Fx.Slap,at);Feel(Haptic.Slap);rig.Contact();
        }
        solo.blows.Clear();
    }
    void Echo(){if(page!=Page.Game||blind||config.weapons[weapon].mode!=FireMode.Burst)return;Pulse();if(--bursts>0)Invoke(nameof(Echo),.075f);}
    void Pulse(){
        rig.Fire();sound.player.Fire(weapon);shotFrame=Time.frameCount;Forge.Shot(rig.ShotOrigin(view),endpoint,false,Effects,duel&&registered);
    }
    void Next(){
        if(Reloading&&duel)return;
        int next=Following(weapon);if(next==weapon)return;
        changedAt=Time.unscaledTime;
        weapon=next;hand.Rest();chargeAt=-1;held=false;CancelInvoke(nameof(Echo));
        solo?.Choose(weapon);Tell("swap");
        sound.Prepare(weapon);sound.player.Switch(weapon);Feel(Haptic.Switch);
    }
    void Pause(){
        // The camera goes on for a minute: the phone keeps its place in the room and the flies wait where they were.
        CaptureStats();page=Page.Pause;pausedAt=Time.unscaledTime;blind=false;lostAt=seenAt=-1;Rest();sound.player.Stop();rig.Interrupt();buzz.Silence();
    }
    void OnApplicationFocus(bool focused){
#if !LK_CAPTURE      // the camera man works while other windows are in front
        if(!focused&&page==Page.Game&&!feed.Simulated)Pause();
#endif
        if(focused)AskVersion();
        if(focused&&settingsPending){settingsPending=false;Calibrate(waveChoice,resuming);}
    }
    void OnApplicationPause(bool paused){
        if(paused&&page==Page.Game)Pause();
        if(!paused&&(duel||hunting)&&snap!=null&&!net.Online)net.Reconnect();
    }
    void Update(){
        Layout();Finger();Count();
        Renew();
        if(page==Page.Home&&Recorder.On)ClipStop();      // the consent may come after the player has left
        average=Mathf.Lerp(average,Time.unscaledDeltaTime,.06f);
        Adapt();
        if(page==Page.Calibration){
            if(feed.Asking)calibrationStart=Time.unscaledTime;
            if(!feed.Stand&&(feed.Denied||feed.Failed||!feed.Live&&Time.unscaledTime-calibrationStart>10))CameraProblem();
            else if(!duel)Look360();
        }
        if(page==Page.Intro&&Time.unscaledTime-boot>1.25f){
            page=Page.Safety;
            if(launchIcon)Resources.UnloadAsset(launchIcon);
            launchIcon=null;
        }
        if(page==Page.Pause&&!duel&&pausedAt>0&&Time.unscaledTime-pausedAt>60){pausedAt=0;feed.StopFeed();}
        feed.driven=feed.Spatial&&!duel&&(solo!=null||page==Page.Calibration);
        bool placed=!feed.Spatial||feed.Drive();
        if(page==Page.Zone){lastLive=Time.unscaledTime;Look360();}
        Cleared();Fit();
        Rewards();
        if(duel){Mend();Sync();}
        if(hunting){Mend();HuntSync();}
        if((duel||hunting)&&page==Page.Game&&Lost)Pause();
        Audition();
        if(page==Page.Game&&!feed.Stand){
            if(feed.Live)lastLive=Time.unscaledTime;
            else if(Time.unscaledTime-lastLive>2){
                waveChoice=!duel&&solo.campaign;resuming=true;AudioListener.pause=false;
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
        bool runs=playing&&(duel?net.Online&&feed.Live:Watch()&&placed);
        if(playing&&!runs&&!duel){fire=held=false;chargeAt=-1;buzz.Silence();if(feed.Stand)Look();}
        if(runs){
            Look();
            var mode=Gun.mode;
            if(fire&&!held&&mode==FireMode.Hold&&!Reloading&&(!duel||Fighting)&&Time.time>=readyAt){
                if(ammo<=0)Trigger();
                else if(duel||solo.Begin()){chargeAt=Time.time;if(duel)net.Send("charge",weapon);}
            }
            if(mode==FireMode.Hold?held&&!fire:fire&&(!held||mode==FireMode.Auto))Trigger();
            if(!fire)chargeAt=-1;held=fire;
            if(!duel){
                Lead();Stance();solo.Update(Time.deltaTime);Kicks();bloodClock+=Time.deltaTime;if(solo.parries>slapped&&Melee){Splat();sound.Play(Fx.Slap);Feel(Haptic.Slap);rig.Contact();}slapped=solo.parries;Blows();DrawUnits();DrawSpits();DrawBeasts();DrawInfection();BiteSide();
                buzz.Hear(solo,transform,(float)config.balance.lungeSpeed);
                hp=solo.hp;shots=solo.shots;hits=solo.hits;ammo=solo.Ammo;score=solo.score;
                seconds=solo.campaign?solo.tick/120f:config.balance.trainingSeconds-solo.tick/120f;
                if(solo.Passage>=0&&shownLevel==solo.level){shownLevel=-1;levelAt=Time.time;Sfx(Fx.Level);Feel(Haptic.Victory);}
                else if(!hunting&&solo.Passage<0&&shownLevel!=solo.level){if(shownLevel==0)levelAt=Time.time;shownLevel=solo.level;}
                if(solo.Low&&Time.time>alarmAt){alarmAt=Time.time+1.6f;Sfx(Fx.Warn);}
                DamageFeedback();
                if(solo.done&&!hunting)Finish(solo.outcome);
            }
            if(duel)DamageFeedback();
            if(page==Page.Game&&shotFrame==Time.frameCount)Feel(weapon==1||weapon>=6?Haptic.Heavy:Haptic.Light);
            if(hits>previousHits){flashAt=Time.time+.17f;if(!Melee){if(duel)Sfx(Fx.Hit);Feel(Haptic.Event);}}
            if(wasReloading&&!Reloading)Feel(Haptic.Reload);
            wasReloading=Reloading;
            // Hands do not freeze: a quiet player looks at the weapon.
            if(!duel&&rig.Quiet>14&&rig.Inspect())sound.player.Play(weapon,EquipmentSound.Cue.Inspect);
            previousHp=hp;previousHits=hits;
        }
        bool stand=rig.stage||page==Page.Reward||page==Page.Home,show=page==Page.Game&&!Hidden||page==Page.Result||page==Page.Gloves||stand;
        rig.gameObject.SetActive(show);if(show)rig.Look(page!=Page.Home);      // on the first page the weapon is only made ready
        if(show)rig.Pose(rig.stage?viewing:page==Page.Reward?reward:weapon,aim&&playing&&!Melee,chargeAt>=0,Reloading&&!Melee,stand,fx,feed.Live?Vector2.zero:velocity,Mathf.Clamp01((hitAt-Time.time)*4),result);
        key.intensity=Mathf.Lerp(key.intensity,feed.Live ? .6f+feed.Light:1.1f,Time.deltaTime*3);
        Lit();sound.Bed(playing);HearInfection(playing);
        Gift();Extras();Dawn();Curtain();ShowZoo();
#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
        // The real picture of the camera is never covered: the hall exists only without it.
        hall.Show((!feed.Live||feed.Simulated)&&!Photo,page==Page.Game||page==Page.Result?1:.62f);
#endif
        if(page==Page.Game&&config.diagnostics&&Time.unscaledTime>=sampleAt){CaptureStats();sampleAt=Time.unscaledTime+.75f;}
    }
    float pausedAt;
    int shotFrame=-1;
    readonly Buzz buzz=new Buzz();
    bool Melee=>config.weapons[weapon].mode==FireMode.Swing;
    // Where the player is and how the hand is turned, for the simulation.
    void Stance(){
        var p=transform.position;solo.Stand(p.x,p.y,p.z,Time.deltaTime);
        // The hand is drawn around the middle of the screen; the lens of ARKit may look a little aside of the camera.
        Vector3 f=view.ViewportPointToRay(new Vector3(.5f,.5f,0)).direction,r=Vector3.Cross(transform.up,f).normalized,u=Vector3.Cross(f,r);
        solo.Face(r.x,r.y,r.z,u.x,u.y,u.z,f.x,f.y,f.z);
        hand.Cool(weapon,Time.deltaTime,Quaternion.Angle(handWas,transform.rotation));handWas=transform.rotation;
        // What the player can see: the rule of harm asks for it, see Core/Fair.cs.
        solo.wide=1/view.projectionMatrix.m00;solo.tall=1/view.projectionMatrix.m11;solo.steady=feed.Simulated||feed.Stand||!feed.Spatial||feed.Live&&feed.Tracking;solo.masked=veil??=(x,y,z)=>feed.Masked(new Vector3((float)x,(float)y,(float)z));
        solo.lens=1/(view.projectionMatrix.m11*Mathf.Tan(30*Mathf.Deg2Rad));
    }
    System.Func<double,double,double,bool> veil;
    bool wasReloading;
    void Sfx(Fx fx)=>sound.Play(fx);
}
