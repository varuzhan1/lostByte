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
        public Material skin;
        public Vector3 aim, middle;
        public float length, used;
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

    public static Rig Make(Transform camera)
    {
        var o=new GameObject("Arms");
        o.transform.SetParent(camera,false);
        return o.AddComponent<Rig>();
    }
    static string Name(int weapon) => "LK-W"+(weapon+1).ToString("00");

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
        if(!gloveSkin) gloveSkin=Skin(i=>Resources.Load<Texture2D>(Folder+"Hands/LK_Hands"+Maps[i]));
        arms.body.transform.localRotation=Quaternion.Euler(0,180,0)*arms.body.transform.localRotation;      // the files look towards the player
        arms.clips=arms.body.GetComponent<Animation>();
        arms.clips.playAutomatically=false;
        arms.clips.cullingType=AnimationCullingType.AlwaysAnimate;
        Transform sight=null;
        foreach(var t in arms.body.GetComponentsInChildren<Transform>(true))
        {
            if(t.name=="at_muzzle") arms.muzzle=t;
            if(t.name=="at_sight") sight=t;
        }
        // The pose of rest gives the way to the eye and the size for the menu.
        arms.clips.Play("Idle");
        arms.clips.Sample();
        foreach(var r in arms.body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            bool gloves=r.name=="LK_Hands";
            r.sharedMaterial=gloves?gloveSkin:arms.skin;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.updateWhenOffscreen=true;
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
        }
        var eye=transform.InverseTransformPoint(sight.position);
        // The hand on the stock of Bulwark is as high as its bead: the weapon stays lower, or the sleeve covers the reticle.
        arms.aim=new Vector3(-eye.x,-eye.y-(loading==8?.062f:.008f),(arms.length<.35f?.50f:.34f)-eye.z);
        arms.body.SetActive(false);
        ready.Add(loading,arms);
    }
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
        if(equipped>=0) ready[equipped].body.SetActive(false);
        equipped=weapon;
        var arms=ready[weapon];
        arms.used=Time.time;
        arms.body.SetActive(true);
        arms.clips.Stop();
        arms.clips.Play("Idle");
        velocity=recoil=quiet=0;
        reloading=inspecting=false;
        Trim(weapon);
    }

    public void Fire()
    {
        velocity=Min(28,velocity+16);
        if(equipped<0) return;
        quiet=0;inspecting=false;
        var clips=ready[equipped].clips;
        clips.Stop("GameAction");
        clips.CrossFade("GameAction",.02f);
        clips["GameAction"].time=0;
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
        ready[equipped].clips.CrossFade("Inspect",.2f);
        inspecting=true;quiet=0;
        return true;
    }
    public bool Inspecting => inspecting;
    public float Quiet => quiet;
    // A pause, the end of a round or a lost connection: every action returns to rest without a jump.
    public void Interrupt()
    {
        quiet=0;inspecting=reloading=false;
        if(equipped<0) return;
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
        if(stand!=stood) { stood=stand; first=true; if(!stand) draw=0; }
        if(arms!=null&&arms.gloves.activeSelf==stand) arms.gloves.SetActive(!stand);
        if(stand) { if(arms!=null) Stand(arms,dt); return; }
        if(arms!=null)
        {
            if(swapping) Change(arms.clips,"Unequip",Out);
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
        const float w=18;
        float u=velocity+w*recoil;
        float decay=Exp(-w*full);
        recoil=(recoil+u*full)*decay;
        velocity=(velocity-w*u*full)*decay;
        float force=Clamp01(intensity);
        float kick=recoil*force*(1-ADS*.7f);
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
        // Only the pose is smoothed. Recoil is an exact spring, so it is equally strong at 30, 60 and 120 FPS.
        settled=first?pos:Vector3.SmoothDamp(settled,pos,ref springVelocity,.032f,3f,dt);
        first=false;
        // At the hip the barrel looks slightly inwards, as a shoulder holds it: both hands and the sleeves come into view.
        bool longArm=arms!=null&&arms.length>=.35f;
        var hold=Quaternion.Slerp(longArm?Quaternion.Euler(-1.5f,-9f,3f):Quaternion.Euler(-1,-6f,2f),Quaternion.identity,ADS);
        var grip=longArm?new Vector3(.10f,-.14f,.42f):new Vector3(.07f,-.13f,.46f);
        // A heavy thing follows the hands late: the turn leans it, the recoil also shakes it a little sideways.
        var turnBy=Quaternion.Euler(
            -4*kick+ADS*Min(2.2f,recoil*5)+hurt*3-inertia.y*idle-4*roundEnd+breath*idle*.35f,
            -inertia.x*idle+kick*.9f*Sin(time*37)+drift*idle*.30f,
            hurt*4-5*roundEnd-inertia.x*idle*.55f);
        transform.localRotation=turnBy*hold;
        transform.localPosition=settled+new Vector3(0,kick*.004f,-kick*.035f)+turnBy*(grip-hold*grip);
    }

    static readonly string[] Busy={ "GameAction","ResourceRestore","Empty","Inspect","Equip" };
    void Move(Animation clips,bool recharge)
    {
        if(recharge&&!reloading)
        {
            clips["ResourceRestore"].speed=clips["ResourceRestore"].length/WeaponAudioController.ReloadTime;
            clips.CrossFade("ResourceRestore",.08f);
        }
        else if(!recharge&&reloading) clips.CrossFade("Idle",.12f);
        foreach(string busy in Busy) if(clips.IsPlaying(busy)) return;
        clips.CrossFade("Idle",.12f);
    }

    // Menu: the weapon alone on the right side, turning slowly.
    void Stand(Arms arms,float dt)
    {
        turn+=dt;
        foreach(string busy in Busy) arms.clips.Stop(busy);
        arms.clips.Stop("Unequip");
        if(!arms.clips.IsPlaying("Idle")) arms.clips.Play("Idle");
        var look=Quaternion.Euler(6,-68+16*Sin(turn*.55f),0);
        float far=Max(.46f,arms.length)*1.16f;
        transform.localRotation=look;
        transform.localPosition=new Vector3(.47f*far,-.02f*far,far)-look*arms.middle;
        velocity=recoil=ADS=0;
    }

    void OnDestroy()
    {
        foreach(var arms in ready.Values) Destroy(arms.skin);
        if(gloveSkin) Destroy(gloveSkin);
    }
}
