using UnityEngine;
using System.Collections.Generic;
using Rift;

// Moves the model of one of the twelve infected creatures. The motions are made by hand in Blender (assets-source/beasts); here they follow what the
// creature really does: the feet go as far as the body, the blow lands in the moment of the damage, a long body lies on its own way.
public sealed class Beast : MonoBehaviour
{
    public Transform model;
    public int breed;
    Fly fly;
    Animation anim;
    AnimationState move, idle, alert, attack, death;
    Transform core; Vector3 coreAt;
    Transform[] chain; float[] along; Quaternion[] turned; float fit=1;
    Fly.Joint[] wings; float[] sides; bool[] hind;
    float clock, seed, attackPart, alertPart, movePart, beat, hit, flare=1, stroke, settle, wingPhase, waited, daze;
    Vector3 lean, last;
    Unit owner; Vector3 fell; float dead=-1; Quaternion side=Quaternion.identity;
    GameObject thread;
    static readonly double[] at=new double[6], ahead=new double[6], behind=new double[6];
    // Frames of the Attack motion: where the preparation ends and where the blow lands. Thirty frames in a second.
    static readonly int[] Ready={ 0,12,9,12,11,12,13,9,13,13,12,12,12 }, Lands={ 0,24,13,18,21,20,18,15,22,23,24,18,21 };
    // Apparent beat of the wings and its width in degrees: a real one cannot be drawn sixty times in a second.
    static readonly float[] Beat={ 0,0,0,78,0,66,0,0,0,0,0,30,0 }, Wide={ 0,0,0,34,0,40,0,0,0,0,0,52,0 };
    public bool Long => chain!=null;
    public bool Crawls => breed!=3&&breed!=5&&breed<11;
    bool Dashes => breed==2||breed==9||breed==7;      // its legs run on during the blow

    public void Rig(Fly shell,Transform body,int species)
    {
        fly=shell; model=body; breed=species; anim=body.gameObject.GetComponentInChildren<Animation>();
        var bones=body.GetComponentsInChildren<Transform>(true);
        if(!anim) return;
        anim.playAutomatically=false; anim.Stop(); anim.cullingType=AnimationCullingType.AlwaysAnimate;
        move=anim["Move"]; idle=anim["Idle"]; attack=anim["Attack"]; alert=anim["Alert"]; death=anim["Death"];
        foreach(var s in new[]{ move,idle,attack,alert,death }) if(s!=null) { s.speed=0; s.wrapMode=WrapMode.ClampForever; s.layer=0; }
        foreach(var b in bones) if(b.name=="Core"||b.name=="Thorax"||b.name=="Flight"||b.name=="Mantle") { core=b; coreAt=b.localPosition; }
        if(Dashes&&attack!=null)
        {
            attack.layer=1;
            foreach(var b in bones) if(b!=body&&!b.GetComponent<Renderer>()&&!b.name.StartsWith("Femur")&&!b.name.StartsWith("Tibia")) attack.AddMixingTransform(b,false);
        }
        var found=new List<Transform>(); foreach(var b in bones) if(b.name.StartsWith("Wing")) found.Add(b);
        wings=new Fly.Joint[found.Count]; sides=new float[found.Count]; hind=new bool[found.Count];
        for(int i=0;i<found.Count;i++) { wings[i]=new Fly.Joint(found[i],body); sides[i]=(Quaternion.Inverse(body.rotation)*(found[i].position-body.position)).x<0?-1:1; hind[i]=found[i].name.EndsWith("_1"); }
        if(breed==1||breed==7||breed==8) Line(body);
        Shoe(body);
    }
    // The bones of a long body, from the head to the tail, in the straight pose in which the model was made.
    void Line(Transform body)
    {
        SkinnedMeshRenderer skin=null; foreach(var s in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if(s.name=="Body") skin=s;
        if(!skin||!skin.sharedMesh) return;
        var bones=skin.bones; var bind=skin.sharedMesh.bindposes; var home=body.worldToLocalMatrix*skin.transform.localToWorldMatrix;
        var list=new List<KeyValuePair<float,int>>(); var places=new Matrix4x4[bones.Length];
        for(int i=0;i<bones.Length;i++)
        {
            string n=bones[i].name; if(!n.StartsWith("Ring_")&&!n.StartsWith("Spine_")&&!n.StartsWith("Tergite_")&&n!="Core") continue;
            places[i]=home*bind[i].inverse; list.Add(new KeyValuePair<float,int>(-places[i].m23,i));
        }
        list.Sort((a,b)=>a.Key.CompareTo(b.Key)); int count=list.Count; if(count<2) return;
        float first=list[0].Key, span=list[count-1].Key-first; fit=span>1?1/span:1;
        chain=new Transform[count]; along=new float[count]; turned=new Quaternion[count];
        for(int k=0;k<count;k++) { int i=list[k].Value; chain[k]=bones[i]; along[k]=(list[k].Key-first)*fit; turned[k]=Quaternion.LookRotation(places[i].GetColumn(2),places[i].GetColumn(1)); }
    }
    // Where the legs touch the floor in the straight pose: the number of the leg, then the place in lengths of the body, on the side of the positive x.
    static readonly Dictionary<int,Vector4[]> Stands=new Dictionary<int,Vector4[]>
    {
        { 2, new[]{ new Vector4(0,0.313f,-0.166f,0.437f), new Vector4(1,0.386f,-0.166f,-0.013f), new Vector4(2,0.461f,-0.166f,-0.462f) } },
        { 3, new[]{ new Vector4(0,0.486f,-0.477f,0.538f), new Vector4(1,0.486f,-0.477f,-0.105f), new Vector4(2,0.486f,-0.477f,-0.748f) } },
        { 4, new[]{ new Vector4(1,0.262f,-0.355f,0.738f), new Vector4(2,0.633f,-0.355f,0.522f), new Vector4(3,0.717f,-0.355f,-0.175f), new Vector4(4,0.5f,-0.355f,-0.628f) } },
        { 5, new[]{ new Vector4(0,0.281f,-0.37f,0.375f), new Vector4(1,0.281f,-0.37f,-0.091f), new Vector4(2,0.281f,-0.37f,-0.558f) } },
        { 6, new[]{ new Vector4(0,0.424f,-0.143f,0.128f), new Vector4(1,0.424f,-0.143f,-0.044f), new Vector4(2,0.424f,-0.143f,-0.215f), new Vector4(3,0.424f,-0.143f,-0.386f) } },
        { 9, new[]{ new Vector4(0,0.439f,-0.205f,0.391f), new Vector4(1,0.439f,-0.205f,-0.04f), new Vector4(2,0.439f,-0.205f,-0.45f) } },
        { 10, new[]{ new Vector4(0,0.37f,-0.313f,0.633f), new Vector4(1,0.633f,-0.313f,0.305f), new Vector4(2,0.678f,-0.313f,-0.28f), new Vector4(3,0.512f,-0.313f,-0.617f) } },
        { 11, new[]{ new Vector4(0,0.281f,-0.369f,0.372f), new Vector4(1,0.281f,-0.369f,-0.092f), new Vector4(2,0.281f,-0.369f,-0.559f) } },
    };
    Transform[] legs; Vector3[] soles;
    void Shoe(Transform body)
    {
        if(!Stands.TryGetValue(breed,out var at)) return;
        SkinnedMeshRenderer skin=null; foreach(var s in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if(s.name=="Body") skin=s;
        if(!skin||!skin.sharedMesh) return;
        var bones=skin.bones; var bind=skin.sharedMesh.bindposes; var home=body.worldToLocalMatrix*skin.transform.localToWorldMatrix; var a=new List<Transform>(); var b=new List<Vector3>();
        for(int i=0;i<bones.Length&&i<bind.Length;i++) foreach(var p in at)
        {
            string n=bones[i].name, k=((int)p.x).ToString(); bool leg=breed==4?n=="Leg"+k+"_L_Lower"||n=="Leg"+k+"_R_Lower":(n.StartsWith("Tibia")||n.StartsWith("Shank"))&&n.EndsWith("_"+k); if(!leg) continue;
            var place=home*bind[i].inverse; a.Add(bones[i]); b.Add(place.inverse.MultiplyPoint(new Vector3(place.m03<0?-p.y:p.y,p.z,p.w)));
        }
        legs=a.ToArray(); soles=b.ToArray();
    }
    public int Soles(Vector3[] list)
    {
        if(legs==null) return 0; int n=0; for(int i=0;i<legs.Length&&n<list.Length;i++) list[n++]=legs[i].TransformPoint(soles[i]); return n;
    }
    public void Wake(float phase)
    {
        seed=phase; clock=phase*3.1f; dead=-1; owner=null; attackPart=alertPart=movePart=beat=hit=settle=waited=daze=0; flare=1; lean=last=Vector3.zero; side=Quaternion.identity; wingPhase=phase;
        model.localPosition=Vector3.zero; model.localRotation=Quaternion.identity; model.localScale=Vector3.one*fit; if(thread) thread.SetActive(false);
    }
    public void Struck() { hit=1; }
    static Vector3 V(double x,double y,double z) => new Vector3((float)x,(float)y,(float)z);

    // Every frame of a living one. `wait` is the length of its warning in seconds.
    public void Show(Unit u,Vector3 eye,float wait,float dt)
    {
        owner=u; clock+=dt; hit=Mathf.MoveTowards(hit,0,dt*4); daze=Mathf.MoveTowards(daze,u.stunned&&u.stage==Stage.Retreat?1:0,dt*(u.stunned?6:2));
        var place=V(u.x,u.y,u.z); var up=V(u.ux,u.uy,u.uz); var head=V(u.hx,u.hy,u.hz); float size=(float)u.size;
        bool sits=u.stage==Stage.Rest, warns=u.stage==Stage.Warn, strikes=u.stage==Stage.Attack;
        Quaternion want=transform.rotation; float quick=12;
        if(u.Crawls)
        {
            if(u.air==Unit.Thread) { up=warns?Vector3.up:head; head=warns?head:Vector3.down; quick=5; }
            else if(u.air==Unit.Leap) up=Vector3.up;
            if(head.sqrMagnitude>.01f&&Vector3.Cross(head,up).sqrMagnitude>1e-4f) want=Quaternion.LookRotation(head,up);
        }
        else if(sits)
        {
            var s=u.on; up=V(s.nx,s.ny,s.nz); if(!s.patch&&Vector3.Dot(up,place-eye)>0) up*=-1;
            // On a wall the head is up; a moth never sits with it down.
            var to=Vector3.ProjectOnPlane(Mathf.Abs(up.y)<.6f?Vector3.up:transform.forward,up); if(to.sqrMagnitude>1e-4f) want=Quaternion.LookRotation(to,up); quick=9;
        }
        else
        {
            var way=V(u.vx,u.vy,u.vz); bool looks=warns||strikes||breed==12; var to=looks?eye-place:way; to.y*=.35f;
            if(to.sqrMagnitude>.01f) want=Quaternion.LookRotation(to); quick=breed==11?6:10;
            // It leans into the turn and forward into the speed.
            var turn=Quaternion.Inverse(transform.rotation); if(dt>0) lean=Vector3.Lerp(lean,Vector3.ClampMagnitude(turn*(way-last)/dt,12),1-Mathf.Exp(-8*dt)); last=way;
            if(breed!=12) want*=Quaternion.Euler(Mathf.Clamp(lean.z*2,-18,18)+Mathf.Min(1.5f,way.magnitude)*5,0,Mathf.Clamp(-lean.x*3,-32,32));
        }
        settle=Mathf.MoveTowards(settle,sits?1:0,dt*5);
        transform.rotation=Quaternion.Slerp(transform.rotation,want,1-Mathf.Exp(-quick*dt));
        transform.position=place+(sits?up*(.28f*size*settle):Vector3.zero);
        if(!u.Crawls&&!sits) transform.position+=V(.012*System.Math.Sin(clock*6.1+seed),.02*System.Math.Sin(clock*4.7),0)*Mathf.Min(1,size*4);
        model.localRotation=Quaternion.Euler(hit*7*Mathf.Sin(clock*51),hit*5*Mathf.Sin(clock*43),hit*11*Mathf.Sin(clock*37));
        // Stunned it reels on its legs; pushed it leans away from the shoe.
        if(daze>0) model.localRotation*=Quaternion.Euler(daze*5*Mathf.Sin(clock*5.3f),daze*10*Mathf.Sin(clock*3.7f),daze*13*Mathf.Sin(clock*4.6f));
        if(u.shove>0) { var away=Quaternion.Inverse(transform.rotation)*V(u.shoveX,0,u.shoveZ); model.localRotation*=Quaternion.Euler(away.z*14,0,-away.x*14); }
        Blend(u,wait,dt);
        Beam(u,place);
        // The veins answer a hit, an open weak place and the call of a parasite.
        float glow=1+.18f*Mathf.Sin(clock*(u.hp*3<u.full?7:2.6f))+hit*1.6f+(u.open?.7f+.3f*Mathf.Sin(clock*9):0)+(warns?.35f:0);
        if(Mathf.Abs(glow-flare)>.06f) { flare=glow; fly.Shine(flare); }
    }
    void Blend(Unit u,float wait,float dt)
    {
        if(!anim||move==null) return;
        float t=(u.age-u.since)/120f, ready=Ready[breed]/30f, lands=Lands[breed]/30f;
        // A web, a call or a pulse has no blow: only the raised body shows it.
        bool blow=u.style==0||breed==6||breed==5;
        if(u.stage==Stage.Warn) { waited=wait; beat=blow?Mathf.Clamp(t-(wait-ready),0,ready):0; }
        else if(u.stage==Stage.Attack)
        {
            bool stays=breed==6||breed==8||breed==12; float quick=breed==8?.15f:breed==6?.20f:breed==12?.22f:.26f;
            beat=t<quick?Mathf.Lerp(ready,lands,t/quick):stays?Mathf.Min(attack.length,lands+(t-quick)):lands;
        }
        else beat=beat>0?beat+dt:0;
        if(beat>=attack.length-.02f&&u.stage!=Stage.Attack&&u.stage!=Stage.Warn) beat=0;
        bool runs=!u.Crawls||u.creep>.015||u.air!=Unit.Feet;
        attackPart=Mathf.MoveTowards(attackPart,beat>0?1:0,dt*9);
        alertPart=Mathf.MoveTowards(alertPart,alert!=null&&u.stage==Stage.Warn?1:0,dt*5);
        movePart=Mathf.MoveTowards(movePart,u.stage==Stage.Rest?0:runs?1:0,dt*7);
        float a=Dashes?0:attackPart, l=(1-a)*alertPart, m=(1-a-l)*movePart, i=1-a-l-m;
        Set(move,m,Mathf.Repeat(u.Crawls?u.air==Unit.Feet?(float)u.gait:clock*.9f:clock/move.length,1)*move.length);
        Set(idle,i,Mathf.Repeat(clock,idle.length)); if(alert!=null) Set(alert,l,Mathf.Repeat(clock,alert.length));
        Set(attack,attackPart,beat); if(death!=null) Set(death,0,0);
        anim.Sample(); Off();
        // The way of a dash belongs to the rules, not to the picture: otherwise the body would be shown before its real place.
        if(core&&chain==null&&breed!=6&&breed!=12) core.localPosition=Vector3.Lerp(core.localPosition,coreAt,attackPart*.9f);
        Flap(1-settle,dt);
        if(chain!=null) Lay(u,Vector3.zero,0);
    }
    static void Set(AnimationState s,float weight,float time) { s.enabled=weight>.001f; s.weight=weight; s.time=time; }
    void Off() { move.enabled=idle.enabled=attack.enabled=false; if(alert!=null) alert.enabled=false; if(death!=null) death.enabled=false; }
    void Flap(float air,float dt)
    {
        if(wings==null||wings.Length==0||Beat[breed]==0) return;
        wingPhase=Mathf.Repeat(wingPhase+dt*Beat[breed]*(.9f+.1f*Mathf.Sin(clock*3)),6.283185f);
        for(int i=0;i<wings.Length;i++)
        {
            float p=wingPhase-(hind[i]?.5f:0), s=Mathf.Sin(p)*Wide[breed]*air, fold=1-air, back=breed==11?26:58;
            wings[i].Turn(-14*Mathf.Cos(p)*air,sides[i]*(back*fold-6*air*Mathf.Cos(p)),sides[i]*(s+6*air-(breed==11?10:4)*fold+(fold>.9f?2.5f*Mathf.Sin(clock*1.7f):0)));
        }
    }
    // The bones of a long body on the way that its head has gone.
    void Lay(Unit u,Vector3 moved,float roll)
    {
        if(u.trail==null) return;
        for(int k=0;k<chain.Length;k++)
        {
            double s=along[k]; u.Spot(s,at); u.Spot(System.Math.Max(0,s-.03),ahead); u.Spot(System.Math.Min(1.02,s+.03),behind);
            var way=V(ahead[0]-behind[0],ahead[1]-behind[1],ahead[2]-behind[2]); var up=V(at[3],at[4],at[5]);
            if(way.sqrMagnitude<1e-10f) way=transform.forward; if(Vector3.Cross(way,up).sqrMagnitude<1e-12f) up=transform.up;
            var p=V(at[0],at[1],at[2]); if(hit>0) p+=Vector3.Cross(up,way).normalized*(hit*.02f*Mathf.Sin(clock*46-k*.7f)*(float)u.size);
            if(daze>0) p+=Vector3.Cross(up,way).normalized*(daze*.022f*Mathf.Sin(clock*7-k*.55f)*(float)u.size);
            // A worm draws itself together from ring to ring, a wave runs from the tail to the head.
            if(breed==1) p+=up*((float)u.size*.022f*Mathf.Max(0,Mathf.Sin((float)u.gait*6.283f+along[k]*9))*Mathf.Clamp01((float)u.creep*8));
            chain[k].SetPositionAndRotation(p+moved,Quaternion.LookRotation(way,up)*Quaternion.Euler(0,0,roll*(1-.35f*Mathf.Sin(along[k]*7)))*turned[k]);
        }
    }
    void Beam(Unit u,Vector3 place)
    {
        bool on=u.air==Unit.Thread&&dead<0; if(!thread&&!on) return;
        if(!thread) thread=Forge.Thread();
        if(thread.activeSelf!=on) thread.SetActive(on);
        if(on) { thread.transform.position=place; thread.transform.localScale=new Vector3(1,Mathf.Max(.01f,(float)u.anchor-place.y),1); }
    }
    // ---------- the end ----------
    public Vector3 Drop(Vector3 way)
    {
        dead=0; if(thread) thread.SetActive(false); fell=transform.position;
        if(!Crawls) return way*.4f+Vector3.up*.4f;
        var up=owner!=null?V(owner.ux,owner.uy,owner.uz):Vector3.up; return way*.25f+(up.y>.6f?Vector3.up*(Long||breed==6?.25f:.85f):up*.5f);
    }
    // How high its middle lies when it has come down.
    public float Half(float size) => size*(breed==1||breed==7?.085f:breed==8?.022f:breed==2?.13f:breed==6?.13f:breed==9?.18f:breed==12?.30f:breed==4||breed==10?.20f:.16f);
    public void Lie(float dt)
    {
        dead+=dt; clock+=dt; hit=Mathf.MoveTowards(hit,0,dt*3); float k=Mathf.SmoothStep(0,1,dead/.5f);
        if(anim&&move!=null)
        {
            if(death!=null) { Set(move,0,0); Set(idle,1-k,0); if(alert!=null) Set(alert,0,0); Set(attack,Dashes?0:0,0); Set(death,k,Mathf.Min(death.length,dead)); }
            else { Set(move,0,0); Set(idle,1,0); Set(attack,0,0); }
            anim.Sample(); Off(); Flap(0,dt);
        }
        if(chain!=null&&owner!=null) { owner.lift*=Mathf.Exp(-9*dt); owner.stab*=Mathf.Exp(-9*dt); Lay(owner,transform.position-fell,k*(breed==8?120:150)); }
        // Insects end on their backs; a scorpion breaks down on its belly.
        else if(breed==2||breed==4||breed==9||breed==10) { side=Quaternion.Euler(0,0,k*(seed%2<1?172:-168)); model.localRotation=side; }
        float glow=Mathf.Max(0,1.6f-dead*1.5f); if(Mathf.Abs(glow-flare)>.06f||glow==0&&flare!=0) { flare=glow; fly.Shine(flare); }
    }
    void OnDisable() { if(thread) thread.SetActive(false); }
    void OnDestroy() { if(thread) Destroy(thread); }
}

public static partial class Forge
{
    public const int First=10;      // from here on the creatures: the kind is 9 plus the number of the species
    // Parts of the screen height below which the next of the four models is taken.
    static readonly float[] Levels={ .36f,.14f,.045f,.003f };
    // The snake is made after a real one and has measured roughness: its skin has its own shader.
    static bool Lifelike(int kind) => kind==First+7;
    static string Beasts(int kind) => "Beasts/SP-"+(kind-9).ToString("00");
    static readonly List<ResourceRequest> asked=new List<ResourceRequest>();
    static readonly bool[] warm=new bool[Kinds];
    // Asked before the fight, loaded in the background: the first of a species does not stop the picture.
    public static void Warm(int breed)
    {
        int kind=9+breed; if(kind<First||kind>=Kinds||warm[kind]) return;
        warm[kind]=true; string p=Beasts(kind); asked.Add(Resources.LoadAsync<GameObject>(p)); foreach(string s in new[]{ "_BaseColor","_Normal","_Mask" }) asked.Add(Resources.LoadAsync<Texture2D>(p+s));
    }
    // Everything that was asked for is in the memory.
    public static bool Warmed { get { foreach(var r in asked) if(!r.isDone) return false; return true; } }
    // One species leaves the memory. Only when nobody of it exists any more.
    public static void Drop(int kind)
    {
        if(skins[kind]) Object.Destroy(skins[kind]); if(films[kind]) Object.Destroy(films[kind]); skins[kind]=films[kind]=null;
        warm[kind]=false; asked.Clear(); Resources.UnloadUnusedAssets();
    }
    public static void Cool() { asked.Clear(); System.Array.Clear(warm,0,warm.Length); }
    static GameObject Creature(int kind)
    {
        var root=new GameObject("Beast "+(kind-9)); var fly=root.AddComponent<Fly>(); fly.kind=kind; var beast=root.AddComponent<Beast>(); fly.beast=beast;
        string path=Beasts(kind); var source=Resources.Load<GameObject>(path);
        if(!source) { Debug.LogError("Creature model is missing: "+path); var empty=new GameObject("Body"); empty.transform.SetParent(root.transform,false); fly.Rig(empty.transform); beast.Rig(fly,empty.transform,kind-9); return root; }
        if(!skins[kind])
        {
            var m=skins[kind]=new Material(Resources.Load<Shader>(Lifelike(kind)?"OrbitBeast":"OrbitInsect")); var f=films[kind]=new Material(Resources.Load<Shader>("OrbitFilm"));
            m.SetFloat("_Edge",.35f); m.SetFloat("_Cull",0); m.SetFloat("_Alive",1);
            foreach(var x in new[]{ m,f }) { x.SetTexture("_MainTex",Resources.Load<Texture2D>(path+"_BaseColor")); x.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_Normal")); x.SetTexture("_Mask",Resources.Load<Texture2D>(path+"_Mask")); }
        }
        var model=Object.Instantiate(source,root.transform,false); model.name="Model"; fly.Rig(model.transform); beast.Rig(fly,model.transform,kind-9);
        var levels=new List<Renderer>[4]; for(int i=0;i<4;i++) levels[i]=new List<Renderer>();
        foreach(var r in model.GetComponentsInChildren<Renderer>(true))
        {
            bool film=r.name.StartsWith("Film"); r.sharedMaterial=film?films[kind]:skins[kind];
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false;
            // The box goes with the whole creature: a long body reaches far behind its head.
            if(r is SkinnedMeshRenderer skin) { skin.updateWhenOffscreen=false; skin.quality=SkinQuality.Bone2; skin.rootBone=root.transform; skin.localBounds=new Bounds(Vector3.zero,Vector3.one*(beast.Long?3.2f:2.6f)); }
            int n=r.name.Length; if(film) foreach(var l in levels) l.Add(r); else levels[r.name.EndsWith("3")?3:r.name.EndsWith("2")?2:r.name.EndsWith("1")?1:0].Add(r);
        }
        var group=root.AddComponent<LODGroup>(); group.fadeMode=LODFadeMode.CrossFade; group.animateCrossFading=true;
        var lods=new LOD[4]; for(int i=0;i<4;i++) lods[i]=new LOD(Levels[i],levels[i].ToArray());
        group.SetLODs(lods); group.localReferencePoint=Vector3.zero; group.size=1; return root;
    }
    // One metre of a thread, upwards.
    static Mesh yarn, net, stain;
    static Material silk;
    static GameObject Plain(string name,Mesh mesh,Material skin)
    {
        var o=new GameObject(name); o.AddComponent<MeshFilter>().sharedMesh=mesh; var r=o.AddComponent<MeshRenderer>(); r.sharedMaterial=skin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false; return o;
    }
    static Material Silk() { if(!silk) { silk=new Material(Resources.Load<Shader>("OrbitVeil")); silk.SetFloat("_Wet",0); } return silk; }
    sealed class Sheet
    {
        readonly List<Vector3> v=new List<Vector3>(); readonly List<Vector2> uv=new List<Vector2>(); readonly List<Color32> c=new List<Color32>(); readonly List<int> t=new List<int>();
        public void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Color32 color,bool round=false)
        {
            int k=v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for(int i=0;i<4;i++) { c.Add(color); uv.Add(round?new Vector2(i==0||i==3?-1:1,i<2?-1:1):Vector2.zero); } t.AddRange(new[]{ k,k+1,k+2,k,k+2,k+3 });
        }
        public void Line(Vector3 a,Vector3 b,float wide,Color32 color) { var s=Vector3.Cross(b-a,Vector3.forward).normalized*wide; Quad(a-s,a+s,b+s,b-s,color); }
        public Mesh Done(string name) { var m=new Mesh{ name=name }; m.SetVertices(v); m.SetUVs(0,uv); m.SetColors(c); m.SetTriangles(t,0); m.RecalculateBounds(); return m; }
    }
    public static GameObject Thread()
    {
        if(!yarn) { var s=new Sheet(); var c=new Color32(226,232,226,190); float w=.0011f; s.Quad(new Vector3(-w,0,0),new Vector3(w,0,0),new Vector3(w,1,0),new Vector3(-w,1,0),c); s.Quad(new Vector3(0,0,-w),new Vector3(0,0,w),new Vector3(0,1,w),new Vector3(0,1,-w),c); yarn=s.Done("Thread"); }
        return Plain("Thread",yarn,Silk());
    }
    // A thrown web: nine rays and a spiral that is torn here and there.
    public static GameObject Web()
    {
        if(!net)
        {
            var s=new Sheet(); var c=new Color32(232,238,232,215); const int A=9;
            Vector3 On(float ray,float r) { float a=ray*2*Mathf.PI/A+.12f*Mathf.Sin(ray*5.1f); return new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,.16f*r*r); }
            for(int i=0;i<A;i++) s.Line(Vector3.zero,On(i,1),.009f,c);
            for(int k=0;k<A*5;k++) { if(k%11==7) continue; float r0=.16f+.17f*(k/(float)A),r1=.16f+.17f*((k+1)/(float)A); var a=On(k%A,r0); var b=On(k%A+1,r1); var m=(a+b)*.5f*.93f; s.Line(a,m,.006f,c); s.Line(m,b,.006f,c); }
            net=s.Done("Web");
        }
        return Plain("Web",net,Silk());
    }
    // An infected place on the floor: dark damp with green spots.
    public static GameObject Stain()
    {
        if(!stain)
        {
            var s=new Sheet(); void Spot(float x,float z,float r,float y,Color32 c) => s.Quad(new Vector3(x-r,y,z-r),new Vector3(x+r,y,z-r),new Vector3(x+r,y,z+r),new Vector3(x-r,y,z+r),c,true);
            Spot(0,0,1,.003f,new Color32(14,26,10,150)); for(int i=0;i<16;i++) { float a=i*2.4f,r=.13f+.052f*i; Spot(Mathf.Cos(a)*r,Mathf.Sin(a)*r,.10f+.05f*(i*7%4),.0036f+i*.0003f,i%3==0?new Color32(120,214,44,150):new Color32(40,84,22,150)); }
            stain=s.Done("Stain");
        }
        return Plain("Stain",stain,Shade());
    }
}
