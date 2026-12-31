using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// The weapon and the gloves in the first person. Clips of the model move the parts; this class adds aim, sway and recoil,
// and shows the weapon alone in the menu. Models are read when they are needed; three of them stay in memory.
public sealed class Rig : MonoBehaviour
{
    const string Folder="Weapons/";
    const int Kept=3;
    static readonly string[] Maps={ "_BaseColor","_Normal","_Mask" }, Slots={ "_MainTex","_BumpMap","_Mask" };
    sealed class Arms
    {
        public GameObject body;
        public Animation clips;
        public Transform muzzle;
        public GameObject gloves;
#if UNITY_5_3_OR_NEWER
        public Hands fingers;      // the hands of the player; without their files the gloves of the model stay
#endif
        public Material skin;
#if UNITY_5_3_OR_NEWER
        public readonly List<(Transform joint, Quaternion pose, int hand)> grip=new List<(Transform,Quaternion,int)>();
        public Transform stock, shifted;
        public Vector3 shift, shiftedTo;
        public readonly Transform[] hands=new Transform[2];
        public readonly Vector3[] held=new Vector3[2];
#endif
        public Transform fore, palm;
        public Quaternion foreRest, palmRest;
        public Vector3 foreAt, palmAt;
        public Vector3 aim, middle, tip, hand;
        public float length, height, used;
        public string look;
        public readonly List<Object> assets=new List<Object>();
    }
    readonly Dictionary<int,Arms> ready=new Dictionary<int,Arms>();
    readonly List<ResourceRequest> pending=new List<ResourceRequest>();
    readonly HashSet<int> missing=new HashSet<int>();
    int loading=-1, equipped=-1;
    Material gloveSkin;
    Transform rest;
    bool first=true, reloading, stood;
    float quiet;
    bool inspecting;
    float draw, ADS, hurt, time, recoil, velocity, roundEnd, turn;
    Vector2 inertia;
    Vector3 springVelocity, settled;

    public Transform muzzle => equipped>=0?ready[equipped].muzzle:rest;
    public bool Shows(int weapon) => equipped==weapon&&draw>.98f;

#if UNITY_5_3_OR_NEWER
    // Built-in pipeline. ARKit owns the world projection and depth, never this pass.
    const int ArmsLayer=30;
    Camera overlay;
    public Vector3 ShotOrigin(Camera world)
    {
        var point=overlay.WorldToViewportPoint(muzzle.position);
        point.z=Max(world.nearClipPlane+.01f,point.z);
        return world.ViewportToWorldPoint(point);
    }
    public void ReleaseView(){if(overlay)Destroy(overlay.gameObject);}
    void OnEnable(){if(overlay)overlay.enabled=true;}
    void OnDisable(){if(overlay)overlay.enabled=false;}
#else
    public void ReleaseView(){}
    public Vector3 ShotOrigin(Camera world)=>muzzle.position;
#endif
    public static Rig Make(Transform camera)
    {
        var o=new GameObject("Arms");
#if UNITY_5_3_OR_NEWER
        var world=camera.GetComponent<Camera>();
        var pass=new GameObject("First person").AddComponent<Camera>();
        pass.clearFlags=CameraClearFlags.Depth;
        pass.depth=world.depth+1;
        pass.cullingMask=1<<ArmsLayer;
        world.cullingMask &= ~pass.cullingMask;
        pass.stereoTargetEye=StereoTargetEyeMask.None;
        pass.useOcclusionCulling=false;
        pass.nearClipPlane=.005f;
        pass.farClipPlane=5;
        pass.fieldOfView=60;
        pass.allowHDR=world.allowHDR;
        pass.allowMSAA=world.allowMSAA;
        o.transform.SetParent(pass.transform,false);
        var rig=o.AddComponent<Rig>();
        rig.overlay=pass;
        return rig;
#else
        o.transform.SetParent(camera,false);
        return o.AddComponent<Rig>();
#endif
    }
    static string Name(int weapon) => Rift.Story.Id(weapon);
    const int Swatter=Rift.Emitter.Swatter;

    void Awake()
    {
        rest=new GameObject("Muzzle").transform;
        rest.SetParent(transform,false);
        rest.localPosition=new Vector3(.09f,-.1f,.6f);
        RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture=Studio();
        RenderSettings.reflectionIntensity=1;
    }

    // Soft boxes above and beside the player. Each mip is drawn wider, which stands for a rougher surface.
    static Cubemap Studio()
    {
        const int size=64;
        var cube=new Cubemap(size,TextureFormat.RGBAHalf,true) { name="Studio" };
        var lamps=new[] { new Vector4(-.45f,.85f,-.30f,4.4f), new Vector4(.85f,.35f,-.35f,1.9f), new Vector4(0,.75f,.65f,2.0f) };
        for(int mip=0;(size>>mip)>0;mip++)
        {
            int n=size>>mip;
            float rough=Clamp01(mip/6f), sharp=Lerp(26,1.4f,Sqrt(rough)), power=sharp/26;
            var pixels=new Color[n*n];
            for(int face=0;face<6;face++)
            {
                for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                {
                    float u=2*(x+.5f)/n-1, v=2*(y+.5f)/n-1;
                    var d=(face==0?new Vector3(1,-v,-u):face==1?new Vector3(-1,-v,u):face==2?new Vector3(u,1,v):
                           face==3?new Vector3(u,-1,-v):face==4?new Vector3(u,-v,1):new Vector3(-u,-v,-1)).normalized;
                    float up=SmoothStep(0,1,(d.y+Lerp(.25f,1,rough))/Lerp(.5f,2,rough));
                    var c=Color.Lerp(new Color(.05f,.047f,.045f),new Color(.34f,.38f,.44f),up);
                    foreach(var lamp in lamps)
                    {
                        float k=power*lamp.w*Exp(sharp*(Vector3.Dot(d,new Vector3(lamp.x,lamp.y,lamp.z).normalized)-1));
                        c+=new Color(k,k*.98f,k*.94f,0);
                    }
                    c.a=1;
                    pixels[y*n+x]=c;
                }
                cube.SetPixels(pixels,(CubemapFace)face,mip);
            }
        }
        cube.Apply(false,true);
        return cube;
    }

    void Request(int weapon)
    {
        loading=weapon;
        string path=Folder+Name(weapon)+"/"+Name(weapon);
        pending.Add(Resources.LoadAsync<GameObject>(path));
        foreach(string map in Maps) pending.Add(Resources.LoadAsync<Texture2D>(path+map));
    }
    // Returns true when the models of the request are in the scene.
    void Receive()
    {
        if(loading<0) return;
        foreach(var r in pending) if(!r.isDone) return;
        var source=pending[0].asset as GameObject;
        if(source) Build(source);
        else if(missing.Add(loading)) Debug.LogError("Weapon model is missing: "+Name(loading));
        pending.Clear();
        loading=-1;
    }
    static Material Skin(System.Func<int,Texture> map)
    {
        var m=new Material(Resources.Load<Shader>("WeaponSurface"));
        for(int i=0;i<Maps.Length;i++) m.SetTexture(Slots[i],map(i));
        return m;
    }
    void Build(GameObject source)
    {
        var arms=new Arms { body=Instantiate(source,transform,false), used=Time.time };
        for(int i=1;i<pending.Count;i++) arms.assets.Add(pending[i].asset);
        arms.skin=Skin(i=>arms.assets[i] as Texture);
        Transform sight=null;
        arms.body.transform.localRotation=Quaternion.Euler(0,180,0)*arms.body.transform.localRotation;      // the files look towards the player
        arms.clips=arms.body.GetComponent<Animation>();
        arms.clips.playAutomatically=false;
        arms.clips.cullingType=AnimationCullingType.AlwaysAnimate;
        foreach(var t in arms.body.GetComponentsInChildren<Transform>(true))
        {
            if(t.name=="at_muzzle") arms.muzzle=t;
            if(t.name=="at_sight") sight=t;
            if(t.name=="forearm_R") arms.fore=t;
            if(t.name=="hand_R") arms.palm=t;
        }
        // The pose of rest gives the way to the eye and the size for the menu.
        arms.clips.Play("Idle");
        arms.clips.Sample();
#if UNITY_5_3_OR_NEWER
        arms.foreAt=arms.fore.localPosition;arms.foreRest=arms.fore.localRotation;arms.palmAt=arms.palm.localPosition;arms.palmRest=arms.palm.localRotation;
        arms.fingers=Hands.Make(transform,arms.body.transform,loading,ArmsLayer);
        if(!arms.fingers) FitGrip(arms,loading);
        if(!arms.fingers&&!gloveSkin)
#else
        if(!gloveSkin)
#endif
            gloveSkin=Skin(i=>Resources.Load<Texture2D>(Folder+"Hands/LK_Hands"+Maps[i]));
        foreach(var r in arms.body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            bool gloves=r.name=="LK_Hands";
#if UNITY_5_3_OR_NEWER
            if(arms.fingers&&gloves)
            {
                if(r.gameObject==arms.fingers.gameObject) arms.gloves=r.gameObject;
                else { arms.assets.Add(r.sharedMesh); r.name="Old hands"; r.gameObject.SetActive(false); }
                continue;
            }
#endif
            r.sharedMaterial=gloves?gloveSkin:arms.skin;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.updateWhenOffscreen=true;
#if UNITY_5_3_OR_NEWER
            r.gameObject.layer=ArmsLayer;
            r.quality=SkinQuality.Bone4;
#endif
            arms.assets.Add(r.sharedMesh);
            if(gloves) { arms.gloves=r.gameObject; continue; }
            var baked=new Mesh();
            r.BakeMesh(baked,true);
            var box=new Bounds();
            bool any=false;
            foreach(var p in baked.vertices)
            {
                var q=transform.InverseTransformPoint(r.transform.TransformPoint(p));
                if(any) box.Encapsulate(q); else { box=new Bounds(q,Vector3.zero); any=true; }
            }
            Destroy(baked);
            arms.middle=box.center;
            arms.length=box.size.z;
            arms.height=Max(box.size.x,box.size.y);
        }
        var eye=transform.InverseTransformPoint(sight.position);
        // The hand on the stock of Bulwark is as high as its bead: the weapon stays lower, or the sleeve covers the reticle.
        arms.aim=new Vector3(-eye.x,-eye.y-(loading==8?.062f:.008f),(arms.length<.35f?.50f:.34f)-eye.z);
        arms.tip=transform.InverseTransformPoint(arms.muzzle.position);
        arms.hand=eye;
        arms.body.SetActive(false);
        ready.Add(loading,arms);
    }
#if UNITY_5_3_OR_NEWER
    // Degrees of the three joints of a finger from Idle and its turn aside; "hand": millimetres to the right, up and forward. Found by Editor/PlayCheck.cs: a finger closes until it touches the item, then looked at one by one.
    static readonly Dictionary<int,(string finger,float a,float b,float c,float d)[]> Fits=new Dictionary<int,(string,float,float,float,float)[]>
    {
        { 2, new[]{ ("middle_R",14f,54f,34f,-10f),("ring_R",14f,14f,4f,-5f),("pinky_R",4f,0f,0f,0f),("thumb_L",35f,12f,0f,0f) } },
        { 4, new[]{ ("middle_R",30f,-50f,-38f,0f),("ring_R",28f,-66f,-40f,0f),("pinky_R",-10f,-40f,-25f,0f) } },
        { 5, new[]{ ("middle_R",10f,50f,30f,-12f),("ring_R",12f,10f,5f,-6f) } },
        { 6, new[]{ ("hand_R",0f,-6f,10f,0f),("middle_R",23f,-44f,-28f,-12f),("ring_R",-57f,-43f,-31f,-6f),("pinky_R",-58f,80f,55f,0f) } },
        { 9, new[]{ ("ring_R",8f,37f,30f,0f),("thumb_L",35f,12f,0f,0f) } }
    };
    // The axis about which the fingers of one hand bend; taken from the finger that is bent most, so it does not depend on the axes of the file.
    public static Vector3 Flexion(Transform body,string side)
    {
        var bones=body.GetComponentsInChildren<Transform>(true); var best=Vector3.zero;
        foreach(var finger in new[]{ "middle","ring","pinky","index" })
        {
            var j=new Vector3[3]; bool all=true;
            for(int i=0;i<3;i++) { var t=System.Array.Find(bones,x=>x.name==finger+"_"+(i+1)+side); if(t) j[i]=t.position; else all=false; }
            if(!all) continue;
            var axis=Vector3.Cross((j[1]-j[0]).normalized,(j[2]-j[1]).normalized); if(axis.sqrMagnitude>best.sqrMagnitude) best=axis;
        }
        return best.normalized;
    }
    void FitGrip(Arms arms,int model)
    {
        var bones=arms.body.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name)=>System.Array.Find(bones,t=>t.name==name);
        arms.stock=Bone("weapon");
        for(int i=0;i<2;i++) { arms.hands[i]=Bone(i==0?"hand_R":"hand_L"); if(arms.stock&&arms.hands[i]) arms.held[i]=arms.stock.InverseTransformPoint(arms.hands[i].position); }
        if(!Fits.TryGetValue(model,out var list)||!arms.stock) return;
        foreach(var f in list)
        {
            string side=f.finger.Substring(f.finger.Length-2), name=f.finger.Substring(0,f.finger.Length-2);
            if(name=="hand") { arms.shifted=Bone("forearm"+side); arms.shift=arms.stock.InverseTransformVector(transform.TransformVector(new Vector3(f.a,f.b,f.c)*.001f)); continue; }
            // A thumb leans forward along the item, the other fingers bend.
            var axis=name=="thumb"?transform.right:Flexion(arms.body.transform,side); if(axis==Vector3.zero) continue;
            for(int n=1;n<4;n++)
            {
                var joint=Bone(name+"_"+n+side); if(!joint) continue;
                var turn=Quaternion.AngleAxis(n==1?f.a:n==2?f.b:f.c,joint.parent.InverseTransformDirection(axis))*joint.localRotation;
                if(n==1&&f.d!=0) { var next=Bone(name+"_2"+side); turn=Quaternion.AngleAxis(f.d,joint.parent.InverseTransformDirection(Vector3.Cross(axis,(next.position-joint.position).normalized)))*turn; }
                arms.grip.Add((joint,turn,side=="_R"?0:1));
            }
        }
    }
    // Only a hand that is at its place on the item is corrected: with a magazine in it or in the air it moves as it was animated.
    void Hold(Arms arms)
    {
        if(arms.grip.Count==0) return;
        float unit=arms.stock.lossyScale.x, right=1, left=1;
        for(int i=0;i<2;i++) if(arms.hands[i])
        {
            float away=(arms.stock.InverseTransformPoint(arms.hands[i].position)-arms.held[i]).magnitude*unit, k=1-Mathf.SmoothStep(0,1,(away-.012f)/.05f);
            if(i==0) right=k; else left=k;
        }
        // A clip that stands still does not write its bones again: the same place is not moved twice.
        if(arms.shifted&&arms.shifted.localPosition!=arms.shiftedTo) { arms.shifted.position+=arms.stock.TransformVector(arms.shift*right); arms.shiftedTo=arms.shifted.localPosition; }
        foreach(var item in arms.grip) item.joint.localRotation=Quaternion.Slerp(item.joint.localRotation,item.pose,item.hand==0?right:left);
    }
    // The hand holds the swatter as it was modelled; the forearm turns about the wrist towards the shoulder, so the sleeve never ends in the picture.
    static readonly Vector3 Shoulder=new Vector3(.30f,-.34f,-.12f);
    void Reach(Arms arms)
    {
        var fore=arms.fore;var palm=arms.palm;
        fore.localPosition=arms.foreAt;fore.localRotation=arms.foreRest;palm.localPosition=arms.palmAt;palm.localRotation=arms.palmRest;
        Vector3 wrist=palm.position;var hold=palm.rotation;
        Vector3 now=(fore.position-wrist).normalized,wanted=(overlay.transform.TransformPoint(Shoulder)-wrist).normalized;
        var q=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(now,wanted),62);
        fore.SetPositionAndRotation(wrist+q*(fore.position-wrist),q*fore.rotation);
        palm.SetPositionAndRotation(wrist,hold);
    }
    Material glow;
    void Backlight()
    {
        if(!glow)
        {
            if(lit<=0) return;
            var card=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(card.GetComponent<Collider>());
            card.name="Studio light"; card.layer=ArmsLayer;
            card.transform.SetParent(overlay.transform,false);
            card.transform.localPosition=new Vector3(0,.10f,4); card.transform.localScale=new Vector3(6.4f,4.2f,1);
            glow=card.GetComponent<MeshRenderer>().sharedMaterial=new Material(Resources.Load<Shader>("OrbitSpot"));
            glow.mainTexture=Resources.Load<Texture2D>("Hud/Spot");
        }
        glow.color=new Color(.30f*lit,.80f*lit,.34f*lit);
    }
    void LateUpdate()
    {
        Backlight();
        Scenery();
        if(equipped<0||stood)return;
        var arms=ready[equipped];
        Hold(arms);
        if(equipped==Swatter)Reach(arms);
        if(arms.fingers)arms.fingers.Follow(Time.deltaTime);
    }
#endif
    void Trim(int wanted)
    {
        while(ready.Count>Kept)
        {
            int oldest=-1;
            foreach(var pair in ready)
                if(pair.Key!=equipped&&pair.Key!=wanted&&(oldest<0||pair.Value.used<ready[oldest].used)) oldest=pair.Key;
            if(oldest<0) return;
            var arms=ready[oldest];
            ready.Remove(oldest);
            Destroy(arms.body);
            Destroy(arms.skin);
            foreach(var asset in arms.assets) if(asset) Resources.UnloadAsset(asset);
        }
    }
    void Swap(int weapon)
    {
        Free();
        if(equipped>=0) ready[equipped].body.SetActive(false);
        equipped=weapon;
        var arms=ready[weapon];
        arms.used=Time.time;
        arms.body.SetActive(true);
        arms.clips.Stop();
        arms.clips.Play("Idle");
        velocity=recoil=quiet=aside=lean=0;
        reloading=inspecting=false;swing=-1;
        Trim(weapon);
    }

    public void Fire()
    {
        var nature=Rift.Hand.Of(Max(0,equipped));
        float stiff=nature.stiff/18;
        velocity=Min(28*stiff,velocity+16*kick*stiff);
        // To the sides in turn, a little less after a pause: the figure is the same as that of the shots.
        if(quiet>.45f) round=0;
        aside=Clamp(aside+(round%2==0?1:-1)*(round==0?.5f:1)*nature.side*kick*16*stiff,-28*stiff,28*stiff);round++;
        if(equipped<0) return;
        quiet=0;inspecting=false;
#if UNITY_5_3_OR_NEWER
        if(ready[equipped].fingers) ready[equipped].fingers.Fire();
#endif
        var clips=ready[equipped].clips;
        clips.Stop("GameAction");
        clips.CrossFade("GameAction",.02f);
        clips["GameAction"].time=0;
    }

    float aside,lean;      // the push to a side, by the same spring
    int round;
    // Set by the workshop: the strength of the kick and the way back of the hand after a blow.
    public float kick=1, recover=1;
    // The paint of every weapon; asked again when the answer may have changed.
    public System.Func<int,Rift.Skin> paint;
    void Wear(Arms arms,int weapon)
    {
        var s=paint?.Invoke(weapon);
        if(s==null||arms.look==s.id) return;
        arms.look=s.id;
        arms.skin.SetVector("_Paint",new Vector4(s.r,s.g,s.b,s.mix));
        arms.skin.SetFloat("_Gloss",s.shine);
        arms.skin.SetFloat("_Grain",s.scale);
    }
    // The fly swatter. The middle of the net goes exactly where Match.Net says, because there it hits.
    float swing=-1, jolt;
    public void Swing() { swing=0; jolt=0; quiet=0; inspecting=false; }
    public void Contact() { jolt=1; }
    static readonly Vector3 HoldAt=new Vector3(.225f,-.215f,.46f), HoldWay=new Vector3(-.02f,.84f,.44f).normalized,
        BackWay=new Vector3(.30f,.92f,-.18f).normalized, HitWay=new Vector3(-.10f,.50f,.86f).normalized, NetUp=new Vector3(0,.3f,-1);
    static Vector3 Net(float part) { Rift.Match.Net(part,out double x,out double y,out double z); return new Vector3((float)x,(float)y,(float)z); }
    void Wield(Arms arms,float dt,float breath,float force)
    {
        const float back=(float)Rift.Match.SwingBack, hit=(float)Rift.Match.SwingHit;
        float end=back+hit+((float)Rift.Match.SwingEnd-back-hit)*recover;
        float weight=0, part=0;
        if(swing>=0)
        {
            swing+=dt;
            if(swing<back) weight=SmoothStep(0,1,swing/back);
            else if(swing<back+hit) { weight=1; part=(swing-back)/hit; }
            else { part=1; weight=1-SmoothStep(0,1,(swing-back-hit)/(end-back-hit)); }
            if(swing>=end) swing=-1;
        }
        jolt*=Exp(-16*dt);
        float length=(arms.tip-arms.hand).magnitude;
        var rest=HoldAt+HoldWay*length+new Vector3(-inertia.x*.0022f*force,breath*.0035f*force+.03f*roundEnd-.02f*hurt,0);
        var way=Vector3.Lerp(HoldWay,Vector3.Lerp(BackWay,HitWay,part*part*(3-2*part)),weight).normalized;
        var net=Vector3.Lerp(rest,Net(part),weight)+new Vector3(0,.012f,-.03f)*jolt*Sin(jolt*9);
        var turn=Quaternion.LookRotation(way,NetUp)*Quaternion.Euler(jolt*7,0,0);
        transform.localRotation=turn;
        transform.localPosition=net-turn*arms.tip;
        settled=new Vector3(.02f,.012f,-.11f); springVelocity=Vector3.zero;
    }

    // The trigger of an empty weapon.
    public void Dry()
    {
        if(equipped<0) return;
        quiet=0;inspecting=false;
        var clips=ready[equipped].clips;
        clips.CrossFade("Empty",.03f);
        clips["Empty"].time=0;
    }
    public bool Inspect()
    {
        if(equipped<0||reloading||draw<1||ADS>.05f) return false;
        Free();
        ready[equipped].clips.CrossFade("Inspect",.2f);
        inspecting=true;quiet=0;
        return true;
    }
    // The own clip of the hands gives way to another action.
    void Free()
    {
#if UNITY_5_3_OR_NEWER
        if(equipped>=0&&ready[equipped].fingers) ready[equipped].fingers.Stop();
#endif
    }
    public bool Inspecting => inspecting;
    public float Quiet => quiet;
    // A pause, the end of a round or a lost connection: every action returns to rest without a jump.
    public void Interrupt()
    {
        quiet=0;inspecting=reloading=false;
        if(equipped<0) return;
        Free();
        ready[equipped].clips.CrossFade("Idle",.15f);
    }
    const float Out=.30f, In=.48f;      // seconds of putting away and taking out
    void Change(Animation clips,string name,float seconds)
    {
        var state=clips[name];
        if(clips.IsPlaying(name)) return;
        state.speed=state.length/seconds;
        clips.CrossFade(name,.06f);
    }

    public void Pose(int weapon,bool aim,bool charge,bool recharge,bool stand,
                     float intensity,Vector2 sway,float damage,int outcome)
    {
        float dt=Min(.05f,Time.deltaTime);
        if(dt<=0) return;
        time+=dt;
        Receive();
        if(loading<0&&!ready.ContainsKey(weapon)&&!missing.Contains(weapon)) Request(weapon);
        bool swapping=weapon!=equipped;
        if(swapping&&ready.ContainsKey(weapon)&&(draw<=.02f||equipped<0||stand)) { Swap(weapon); swapping=false; }
        draw=stand&&equipped>=0?1:MoveTowards(draw,swapping?0:1,dt/(swapping?Out:In));
        var arms=equipped<0?null:ready[equipped];
        if(arms!=null) Wear(arms,equipped);
        if(stand!=stood) { stood=stand; first=true; if(!stand) draw=0; }
        if(arms!=null&&arms.gloves.activeSelf==stand) { arms.gloves.SetActive(!stand); arms.skin.SetFloat("_Dim",1); arms.skin.SetFloat("_InRoom",stand?0:1); }
        if(stand) { if(arms!=null) Stand(arms,dt); return; }
        if(arms!=null)
        {
            if(swapping) { Free(); Change(arms.clips,"Unequip",Out); }
            else if(draw<1) { if(draw<=dt/In+.001f) Change(arms.clips,"Equip",In); }
            else Move(arms.clips,recharge);
            quiet+=dt;
            if(inspecting&&(recharge||aim||swapping||!arms.clips.IsPlaying("Inspect")))
            {
                if(arms.clips.IsPlaying("Inspect")&&!recharge&&!swapping) arms.clips.CrossFade("Idle",.15f);
                inspecting=false;
            }
        }
        reloading=recharge&&!swapping;

        float blend=1-Exp(-12*dt);
        ADS=Lerp(ADS,aim&&!recharge?1:0,blend);
        roundEnd=Lerp(roundEnd,Clamp(outcome,-1,1),blend*.5f);
        hurt=Max(Clamp01(damage),hurt*Exp(-7*dt));
        inertia=Vector2.Lerp(inertia,Vector2.ClampMagnitude(sway,130)*.036f,blend);
        // Analytic critical damping of a unit mass after each impulse. It is stable for any step, so a slow frame is not cut.
        float full=Min(.5f,Time.deltaTime);
        var nature=Rift.Hand.Of(Max(0,equipped));
        float w=nature.stiff;
        float u=velocity+w*recoil;
        float decay=Exp(-w*full);
        recoil=(recoil+u*full)*decay;
        velocity=(velocity-w*u*full)*decay;
        float v=aside+w*lean;
        lean=(lean+v*full)*decay;
        aside=(aside-w*v*full)*decay;
        float force=Clamp01(intensity);
        float kick=recoil*force*(1-ADS*.7f),roll=lean*force*(1-ADS*.7f);
        float idle=(1-ADS*.85f)*force;
        // The clips lower the arms; without a model yet nothing is shown.
        // Long weapons come closer: the stock belongs to the shoulder, not to the picture.
        var hip=arms==null||arms.length<.35f?new Vector3(.03f,.03f,.02f):new Vector3(.02f,.012f,-.11f);
        var pos=Vector3.Lerp(hip,arms==null?hip:arms.aim,ADS)+new Vector3(
            -inertia.x*idle*.002f,
            0,0);
        // Quiet breathing: the arms rise and turn slowly, the two periods never repeat together. Held breath through the sights.
        float breath=Sin(time*1.55f)+.25f*Sin(time*3.1f+.6f),drift=Sin(time*.71f);
        pos+=new Vector3(drift*idle*.0016f,breath*idle*.0024f+.024f*roundEnd-.008f*hurt,-breath*idle*.0010f);
        if(charge) pos+=new Vector3(0,0,-.012f);
        if(arms!=null&&equipped==Swatter) { Wield(arms,dt,breath,force); return; }
        // Only the pose is smoothed. Recoil is an exact spring, so it is equally strong at 30, 60 and 120 FPS.
        settled=first?pos:Vector3.SmoothDamp(settled,pos,ref springVelocity,.032f,3f,dt);
        first=false;
        // At the hip the barrel looks slightly inwards, as a shoulder holds it: both hands and the sleeves come into view.
        bool longArm=arms!=null&&arms.length>=.35f;
        var hold=Quaternion.Slerp(longArm?Quaternion.Euler(-1.5f,-9f,3f):Quaternion.Euler(-1,-6f,2f),Quaternion.identity,ADS);
        var grip=longArm?new Vector3(.10f,-.14f,.42f):new Vector3(.07f,-.13f,.46f);
        // A heavy thing follows the hands late: the turn leans it, the recoil also shakes it a little sideways.
        var turnBy=Quaternion.Euler(
            -5.2f*nature.up*kick+ADS*Min(2.2f,recoil*5)+hurt*3-inertia.y*idle-4*roundEnd+breath*idle*.35f,
            -inertia.x*idle+2.6f*roll+drift*idle*.30f,
            hurt*4-5*roundEnd-inertia.x*idle*.55f-3.4f*roll);
        transform.localRotation=turnBy*hold;
        transform.localPosition=settled+new Vector3(roll*.006f,kick*.005f*nature.up,-kick*.042f*nature.back)+turnBy*(grip-hold*grip);
    }

    static readonly string[] Busy={ "GameAction","ResourceRestore","Empty","Inspect","Equip" };
    void Move(Animation clips,bool recharge)
    {
        if(recharge&&!reloading)
        {
            clips["ResourceRestore"].speed=clips["ResourceRestore"].length/WeaponAudioController.ReloadTime;
            clips.CrossFade("ResourceRestore",.08f);
#if UNITY_5_3_OR_NEWER
            if(ready[equipped].fingers) ready[equipped].fingers.Reload(WeaponAudioController.ReloadTime);
#endif
        }
        else if(!recharge&&reloading) { Free(); clips.CrossFade("Idle",.12f); }
        foreach(string busy in Busy) if(clips.IsPlaying(busy)) return;
        clips.CrossFade("Idle",.12f);
    }

    public float lit;                // the light behind the reward
    public bool closed, middle;      // a weapon that is not opened yet is almost black; the reward stands in the middle and turns around
    // Menu: the weapon alone on the right side, turning slowly.
    void Stand(Arms arms,float dt)
    {
        turn+=dt;
        foreach(string busy in Busy) arms.clips.Stop(busy);
        arms.clips.Stop("Unequip");
        if(!arms.clips.IsPlaying("Idle")) arms.clips.Play("Idle");
        arms.skin.SetFloat("_Dim",closed?.10f:middle?1.35f:1);
        var look=middle?Quaternion.Euler(8,-68+38*turn,0):Quaternion.Euler(6,-68+16*Sin(turn*.55f),0);
        if(equipped==Swatter) look*=Quaternion.Euler(0,0,78);      // the net shows its face
        if(stage)
        {
            Show(arms);
            return;
        }
        float far=Max(.46f,arms.length)*1.16f;
        transform.localRotation=look;
        transform.localPosition=new Vector3(middle?0:.47f*far,(middle?.035f:-.02f)*far,middle?Max(.34f,arms.length)*1.12f:far)-look*arms.middle;
        velocity=recoil=ADS=0;
    }

    // The stage of the shop: the whole weapon inside a part of the screen, turned by the finger.
    public bool stage;
    public Vector2 around=new Vector2(-68,6);      // degrees: about the upright, up and down
    public Rect place=new Rect(.2f,.2f,.6f,.6f);   // 0..1 from the lower left corner
    public float zoom=1, bright=1;                 // bright: of the picture behind
    public bool bare;                              // nothing behind, for the small pictures
    // Half of the angle of the lens. The stage takes a long one: a weapon seen from its end is not blown up.
    float Lens => !stage?30:bare?9:15;
    void Show(Arms arms)
    {
        arms.skin.SetFloat("_Dim",1.12f);
        float tall=Tan(Lens*Deg2Rad)*2, wide=tall*(bare?2:Screen.width/Max(1f,Screen.height));
        var place=bare?new Rect(.03f,.05f,.94f,.90f):this.place;
        bool upright=equipped==Swatter;
        // The length decides, unless the weapon is too high for the place. A weapon that looks at the player is nearer by half of its length.
        float far=Max(arms.length*(upright?.98f:1)/(wide*place.width),arms.height*1.05f/(tall*place.height))/Clamp(zoom,.6f,1.6f);
        var look=Quaternion.Euler(around.y,around.x,0)*(upright?Quaternion.Euler(0,0,78):Quaternion.identity);
        transform.localRotation=look;
        transform.localPosition=new Vector3((place.center.x-.5f)*wide*far,(place.center.y-.5f)*tall*far,far)-look*arms.middle;
        velocity=recoil=ADS=0;
    }
    // The camera of the hands rests while a page covers everything.
    public void Look(bool on)
    {
#if UNITY_5_3_OR_NEWER
        if(overlay&&overlay.enabled!=on) overlay.enabled=on;
#endif
    }
#if UNITY_5_3_OR_NEWER
#if LK_CAPTURE
    // The weapon alone on a transparent ground: taken over black and over white, the difference gives the edge.
    public Texture2D Portrait(int w,int h)
    {
        var shots=new Texture2D[2];
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32) { antiAliasing=8 };
        var flags=overlay.clearFlags;
        overlay.targetTexture=rt; overlay.clearFlags=CameraClearFlags.SolidColor;
        for(int i=0;i<2;i++)
        {
            overlay.backgroundColor=i==0?new Color(0,0,0,0):new Color(1,1,1,0);
            overlay.Render();
            RenderTexture.active=rt;
            shots[i]=new Texture2D(w,h,TextureFormat.RGBA32,false); shots[i].ReadPixels(new Rect(0,0,w,h),0,0);
        }
        RenderTexture.active=null; overlay.targetTexture=null; overlay.clearFlags=flags; Destroy(rt);
        var a=shots[0].GetPixels(); var b=shots[1].GetPixels();
        for(int i=0;i<a.Length;i++)
        {
            float k=Clamp01(1-(b[i].r-a[i].r+b[i].g-a[i].g+b[i].b-a[i].b)/3);
            a[i]=k<.004f?Color.clear:new Color(a[i].r/k,a[i].g/k,a[i].b/k,k);
        }
        shots[0].SetPixels(a); shots[0].Apply(); Destroy(shots[1]);
        return shots[0];
    }
#endif
    GameObject back;
    Material scene;
    void Scenery()
    {
        if(overlay.fieldOfView!=Lens*2) overlay.fieldOfView=Lens*2;
        if(!stage||bare) { if(back&&back.activeSelf) { back.SetActive(false); Resources.UnloadAsset(scene.mainTexture); scene.mainTexture=null; } return; }
        if(!back)
        {
            back=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(back.GetComponent<Collider>());
            back.name="Laboratory"; back.layer=ArmsLayer;
            back.transform.SetParent(overlay.transform,false);
            scene=back.GetComponent<MeshRenderer>().sharedMaterial=new Material(Resources.Load<Shader>("OrbitStage"));
        }
        if(!scene.mainTexture) scene.mainTexture=Resources.Load<Texture2D>("Menu/Lab");
        back.SetActive(true);
        const float at=4.8f;      // behind every weapon
        float tall=Tan(Lens*Deg2Rad)*2*at, wide=tall*overlay.aspect, k=Max(tall*16/9,wide)*1.09f;      // the podium is a little above the line of things
        back.transform.localPosition=new Vector3(0,.04f*tall,at);
        back.transform.localScale=new Vector3(k,k*9/16,1);
        scene.color=new Color(bright,bright,bright);
    }
#endif

    void OnDestroy()
    {
        foreach(var arms in ready.Values) Destroy(arms.skin);
        if(gloveSkin) Destroy(gloveSkin);
#if UNITY_5_3_OR_NEWER
        Hands.Release();
#endif
#if UNITY_5_3_OR_NEWER
        if(glow) Destroy(glow);
        if(scene) Destroy(scene);
#endif
    }
}
