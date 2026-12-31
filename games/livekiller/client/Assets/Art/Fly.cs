using System;
using UnityEngine;
using System.Collections.Generic;

// Moves the skeleton of one fly. Everything follows from what the fly really does: the body leans into the acceleration, the belly hangs
// behind, the legs are folded in flight and stand on a surface, the wings are a blur in the air and lie on the back at rest.
public sealed class Fly : MonoBehaviour
{
    // A joint and its three axes of the model (right, up, forward) in the space of its parent, so the import of the file does not matter.
    internal struct Joint
    {
        Transform bone; Quaternion rest; Vector3 x, y, z;
        public Joint(Transform t, Transform model)
        {
            bone=t; rest=t?t.localRotation:Quaternion.identity; x=y=z=Vector3.zero;
            if(!t) return;
            var back=Quaternion.Inverse(t.parent.rotation)*model.rotation;
            x=back*Vector3.right; y=back*Vector3.up; z=back*Vector3.forward;
        }
        public bool At(out Vector3 p) { p=bone?bone.position:Vector3.zero; return bone; }
        public void Turn(float a,float b,float c)
        {
            if(bone) bone.localRotation=Quaternion.AngleAxis(b,y)*Quaternion.AngleAxis(a,x)*Quaternion.AngleAxis(c,z)*rest;
        }
    }
    public Transform body;
    public GameObject blur, still;      // the fan of a beating wing; the wing that is seen at rest
    public bool sitting, open, angry;
    public Vector3 speed;               // metres in a second, given by the game
    public int kind;
    public float approach;
    public bool distant;
    float landing, wingPhase, legTime, hand;
    const float Fade=.35f;
    // Seven flies and the first nest have the numbers of the kinds, the three nests of build 16 are 7, 8 and 9.
    public bool Nest => kind==5||Rotten;
    bool Rotten => kind>6&&kind<Forge.First;
    [System.NonSerialized] public Beast beast;      // one of the infected creatures: this shell keeps its place in the store, its paint and its fall
    public float length=.13f;           // metres, for the outline
    [System.NonSerialized] public int brood;
    // ---------- the place of the model ----------
    Vector3 held, rise, face; bool placed; float grown=1;
    public float Grown => grown;
    // A nest follows small corrections of the map without a jerk. When it has to go to another place, it sinks into the old one and grows out of the new one.
    public Vector3 Follow(Vector3 want,float dt)
    {
        if(!placed) { placed=true; held=want; grown=1; }
        if((want-held).magnitude>.3f) { grown=Mathf.MoveTowards(grown,0,dt*4); if(grown<=0) { held=want; face=Vector3.zero; } }
        else { held=Vector3.Lerp(held,want,1-Mathf.Exp(-5*dt)); grown=Mathf.MoveTowards(grown,1,dt*4); }
        return held;
    }
    // The way of a sitting body away from the surface; it does not jump when the fly takes off.
    public Vector3 Rise(Vector3 want,float dt) { rise=Vector3.Lerp(rise,want,1-Mathf.Exp(-12*dt)); return rise; }
    // The opening of a nest looks down on a wall and to the player on a floor or a table, and stays so.
    public Quaternion Stick(Vector3 up,Vector3 player)
    {
        var turn=Quaternion.FromToRotation(Vector3.up,up);
        if(face==Vector3.zero) face=Mathf.Abs(up.y)<.6f?Vector3.down:player;
        var f=Quaternion.Inverse(turn)*face;
        return turn*Quaternion.Euler(0,Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg,0);
    }
    GameObject patch; Vector4 cut=new Vector4(0,0,0,1); float harm;
    static readonly int Cut=Shader.PropertyToID("_Cut");
    // A nest is stuck to a surface: the part behind it is not drawn, clay and a shadow lie around, and every wound makes it darker.
    public void Grow(Vector3 up,Vector3 at,float wound)
    {
        if(!body) return;
        if(!patch) patch=Forge.Patch(transform,Rotten);
        patch.SetActive(true);
        var c=new Vector4(up.x,up.y,up.z,.004f-Vector3.Dot(up,at));
        if(Vector4.Distance(c,cut)<3e-4f&&Mathf.Abs(wound-harm)<.01f) return;
        cut=c; harm=wound; tint=Rotten?new Color(.20f,.13f,.09f,Stage(harm)*.55f):new Color(.34f,.17f,.11f,harm*.9f); Paint();
    }
    readonly GameObject[] signs=new GameObject[Mutant+1];
    public const int Mutant=8;
    Renderer[] skin; MaterialPropertyBlock paint; Color tint; float veil, dull; int worn;
    static readonly Color[] tints={ default,default,default,new Color(1,.70f,.16f,.80f),new Color(.62f,.68f,.74f,.45f),new Color(.45f,.85f,.55f,.35f),new Color(.62f,.80f,1,.55f),new Color(.95f,.20f,.10f,.50f),new Color(.62f,.22f,.80f,.55f) };
    static readonly int Tint=Shader.PropertyToID("_Tint"), Veil=Shader.PropertyToID("_Veil"), Size=Shader.PropertyToID("_Size"), Dull=Shader.PropertyToID("_Dull"), Flare=Shader.PropertyToID("_Flare");
    float flare=1; int odd; static readonly int Odd=Shader.PropertyToID("_Twist");
    // A rare mutation: another skin and another build, see OrbitInsect.
    public void Mutate(int twist)
    {
        if(!body||odd==twist) return; odd=twist; if(!Nest&&!beast) body.localScale=Vector3.Scale(builds[worn],shapes[twist]); Paint();
    }
    static readonly Vector3[] shapes={ Vector3.one,new Vector3(1.16f,1.18f,.96f),new Vector3(.78f,.80f,1.22f),new Vector3(1.10f,1.02f,1),new Vector3(1.05f,1.12f,1),Vector3.one };
    public void Shine(float power) { flare=power; if(body) Paint(); }
    // Rare kinds are built in another way: slim gold, a broad armoured one, a round medic, a long ghost, a narrow diver.
    static readonly Vector3[] builds={ Vector3.one,Vector3.one,Vector3.one,new Vector3(.88f,.92f,1.06f),new Vector3(1.13f,1.08f,1),new Vector3(1.10f,1.14f,.96f),new Vector3(.86f,.90f,1.12f),new Vector3(.88f,.88f,1.10f),Vector3.one };
    Rift.Body corpse;
    void Paint()
    {
        if(skin==null) { var all=new List<Renderer>(); foreach(var r in body.GetComponentsInChildren<Renderer>(true)) if(!r.name.StartsWith("Sign")) all.Add(r); skin=all.ToArray(); paint=new MaterialPropertyBlock(); }
        paint.SetColor(Tint,tint); paint.SetFloat(Veil,veil); paint.SetVector(Cut,cut); paint.SetFloat(Size,length); paint.SetFloat(Dull,dull); paint.SetFloat(Odd,odd); if(beast) paint.SetFloat(Flare,flare);
        foreach(var r in skin) if(r) r.SetPropertyBlock(paint);
    }
    // How much of a ghost is gone, 0 to 1. Its shadowy points stay: an attentive eye still finds it.
    public void Hide(float part)
    {
        if(!body||Mathf.Abs(part-veil)<.02f&&(part>0||veil==0)) return;
        veil=part; Paint(); if(signs[worn]) signs[worn].SetActive(veil<.5f);
    }
    // The shell of an armoured fly is broken off.
    public void Bare() { if(worn==0) return; if(signs[worn]) signs[worn].SetActive(false); worn=0; tint=default; Paint(); }
    // What every kind wears on the body: another outline, not only another colour.
    public void Dress(int mood)
    {
        if(!body) return;
        if(mood>0&&!signs[mood]) signs[mood]=Forge.Sign(mood,body);
        for(int i=1;i<signs.Length;i++) if(signs[i]) signs[i].SetActive(i==mood);
        worn=mood; veil=0; flare=1; odd=0; if(!Nest&&!beast) body.localScale=builds[mood];
        tint=tints[mood]; Paint();
    }
    Joint head, belly, tail, left, right, plateL, plateR;
    readonly Joint[] hips=new Joint[6], knees=new Joint[6], feet=new Joint[6];
    Stack<GameObject> home;
    Vector3 last, push, spin;
    float clock, fall=-1, settle, spread, hit;
    List<Rift.Surface> room;
    public bool Falling => fall>=0;

    public void Rig(Transform model)
    {
        body=model;
        var joints=model.GetComponentsInChildren<Transform>(true);
        Joint Find(string name) { foreach(var t in joints) if(t.name==name) return new Joint(t,model); return new Joint(null,model); }
        hand=1; if(beast) return;
        if(kind>6) { for(int i=0;i<heap.Length;i++) foreach(var t in joints) if(t.name==Heap[i]) heap[i]=new Lump(t,model); return; }
        if(kind!=5) foreach(var t in joints) if(t.name=="wing_R")
            hand=(Quaternion.Inverse(model.rotation)*(t.position-model.position)).x<0?-1:1;
        for(int i=0;i<5;i++) foreach(var t in joints) if(t.name==Parts[i]) parts[i]=t;
        head=Find("head"); belly=Find("belly"); tail=Find("tail"); left=Find("wing_L"); right=Find("wing_R"); plateL=Find("plate_L"); plateR=Find("plate_R");
        for(int i=0;i<6;i++) { string n=(i%3+1)+(i<3?"_L":"_R"); hips[i]=Find("hip_"+n); knees[i]=Find("knee_"+n); feet[i]=Find("foot_"+n); }
    }
    public void Wake(float phase)
    {
        distant=false; walk=pacing=0; landing=approach=0; wingPhase=phase; legTime=1; seed=phase*1.37f; placed=false; grown=1; rise=face=Vector3.zero; rot=leave=0;
        if(Nest&&(veil>0||harm>0)) { veil=harm=0; tint=default; Paint(); }
        fall=-1; clock=phase; sitting=open=angry=false; spread=settle=hit=0; speed=last=push=Vector3.zero;
        if(body) { body.localRotation=Quaternion.identity; body.localPosition=Vector3.zero; }
        if(beast) { beast.Wake(phase); return; }
        Pose(0);
    }
    public void Struck() { hit=1; if(beast) beast.Struck(); }
    // Where its feet are now, for the shadows under them.
    public int Soles(Vector3[] list)
    {
        if(beast) return beast.Soles(list); if(!body||Nest||settle<.6f) return 0;
        int n=0; for(int i=0;i<6;i++) if(feet[i].At(out var p)) list[n++]=p; return n;
    }
    // The last hit: the wings stop, the body turns over and drops to the floor.
    public void Fall(Stack<GameObject> pool,Vector3 way,List<Rift.Surface> found)
    {
        home=pool; fall=0; room=found; if(Rotten) return;
        if(patch) { patch.SetActive(false); cut=new Vector4(0,0,0,1); Paint(); }
        // It keeps a half of its speed, the blow adds a little. From here the rules of a body lead it (Core/Body.cs).
        var v=way*.45f+Vector3.up*.55f+new Vector3(Mathf.Sin(clock*7),0,Mathf.Cos(clock*5))*.45f; var p=transform.position; if(beast) v=beast.Drop(way);
        corpse=new Rift.Body { x=p.x,y=p.y,z=p.z,vx=v.x,vy=v.y,vz=v.z };
        spin=beast&&beast.Crawls?Vector3.zero:new Vector3(290+90*Mathf.Sin(clock*3),130*Mathf.Cos(clock*2),240);
    }
    public void Finish()
    {
        if(!Falling) return;
        fall=-1; gameObject.SetActive(false); home.Push(gameObject);
    }
    void Pose(float dt)
    {
        float t=clock;
        if(!body) return;
        if(Nest)
        {
            hit=Mathf.MoveTowards(hit,0,dt*3.2f);
            float squeeze=hit*hit*.16f*Mathf.Cos(t*52), side=hit*.05f*Mathf.Sin(t*67);
            body.localScale=new Vector3(1+squeeze*.5f,1-squeeze,1+squeeze*.5f); body.localPosition=new Vector3(side,kind>6?-.2f:0,side*.6f); if(kind>6) Heave(t,dt); else Brood(t); return;
        }
        bool dead=Falling;
        bool big=kind==4||kind==6;
        hit=Mathf.MoveTowards(hit,0,dt*4.5f);
        settle=Mathf.MoveTowards(settle,sitting?1:0,dt*6);
        spread=Mathf.MoveTowards(spread,open?1:0,dt*3.2f);
        float air=1-settle;
        // Acceleration in the frame of the body, smoothed: it leans the body as it leans a helicopter.
        var turn=Quaternion.Inverse(transform.rotation);
        if(dt>0) push=Vector3.Lerp(push,Vector3.ClampMagnitude(turn*(speed-last)/dt,14),1-Mathf.Exp(-9*dt));
        last=speed;
        var way=turn*speed;
        float pace=Mathf.Min(1.5f,way.magnitude);
        if(!dead)
        {
            // Small corrections never stop: a hovering fly is not a picture.
            float shiver=(big?.5f:1)*air;
            body.localRotation=Quaternion.Euler(
                (-9+Mathf.Clamp(push.z*2.6f,-26,26)+pace*4+3.2f*Mathf.Sin(t*5.1f)*shiver)*air,
                2.6f*Mathf.Sin(t*3.7f+1)*shiver,
                Mathf.Clamp(-push.x*3.4f,-38,38)*air+4*Mathf.Sin(t*4.3f)*shiver)*Quaternion.Euler(hit*22*Mathf.Sin(t*47),0,hit*28*Mathf.Sin(t*39));
            body.localPosition=new Vector3(.018f*Mathf.Sin(t*6.7f),.022f*Mathf.Sin(t*8.3f+2),0)*shiver;
        }
        if(!dead) { FlyPose(t,dt,pace,air); return; }
        head.Turn(settle*7*Mathf.Sin(t*1.9f),settle*16*Mathf.Sin(t*.8f)+air*5*Mathf.Sin(t*2.3f),settle*11*Mathf.Max(0,Mathf.Sin(t*1.1f))*Mathf.Sin(t*9));
        float hang=air*(7-pace*5-Mathf.Clamp(push.z,-6,6));
        belly.Turn(hang+settle*2*Mathf.Sin(t*2.6f),air*3*Mathf.Sin(t*2.9f),0);
        tail.Turn(hang*.8f+settle*3*Mathf.Sin(t*2.6f+.5f),air*2*Mathf.Sin(t*2.9f-.6f),0);
        for(int i=0;i<6;i++)
        {
            float side=i<3?1:-1, pair=i%3-1, own=Mathf.Sin(t*(3.1f+.37f*i)+i*1.7f);
            // In the air the legs hang folded and swing back with the speed; an attacking one stretches the front pair forward.
            float reach=angry&&pair<0?1:0, curl=dead?1.35f:1;
            float lift=0;
            // At rest a fly cleans its front legs now and then.
            if(settle>.9f&&pair<0&&Mathf.Repeat(t,4.2f)<1.3f) lift=1;
            hips[i].Turn(air*(12*pair+pace*12-34*reach+4*own)-lift*26,-side*(air*(8-10*reach)+lift*(16+7*Mathf.Sin(t*31))),side*(air*(20+3*own)*curl+(1-air)*0));
            knees[i].Turn(lift*10,0,-side*(air*(46-20*reach+4*own)*curl));
            feet[i].Turn(air*8*pair,0,side*air*(24-16*reach)*curl);
        }
        // About two hundred beats a second cannot be drawn. The eye sees a disc and a wing that seems to stand in different places of it.
        float beat=dead?0:Mathf.Sin(t*(big?83:97)*6.283f), fold=dead?.35f:settle;
        float up=air*(beat*(dead?0:46)+(dead?14:4)), back=fold*64+(open?-14:0);
        float clean=settle>.9f&&Mathf.Repeat(t,5.3f)<.22f?10*Mathf.Sin(t*55):0;
        left.Turn(fold*3,-back,-up*1f+fold*6+clean);
        right.Turn(fold*3,back,up*1f-fold*6-clean);
        bool fan=air>.5f&&!dead;
        if(blur&&blur.activeSelf!=fan) blur.SetActive(fan);
        if(still&&still.activeSelf==fan) still.SetActive(!fan);
        plateL.Turn(-10*spread,-38*spread,34*spread);
        plateR.Turn(-10*spread,38*spread,-34*spread);
    }
    // How each kind moves, from the motion of its model: beat and width of the wings, how far the belly hangs, and a gesture it makes now and then
    // in flight (nod and turn of the head, front legs).
    struct Manner { public float beat,stroke,hang,nod,look,arm; public Manner(float b,float s,float h,float n,float l,float a) { beat=b; stroke=s; hang=h; nod=n; look=l; arm=a; } }
    static readonly Manner[] manners={ new Manner(48,38,4,0,0,0),new Manner(56,38,6,0,0,0),new Manner(56,46,4,11,-8,15),new Manner(56,36,6,-12,9,-4),new Manner(50,50,9,20,-14,22),default,new Manner(44,41,11,-7,11,-7) };
    // The nest breathes in waves that go round its five parts; the base stays on the surface.
    static readonly string[] Parts={ "Crown","East","North","West","South" };
    readonly Transform[] parts=new Transform[5];
    void Brood(float t)
    {
        for(int i=0;i<5;i++)
        {
            if(!parts[i]) continue;
            float k=i+1, a=.010f*Mathf.Sin(3*t)+.019f*(.5f+.5f*Mathf.Sin(3*t-k*1.27f))+.042f*Mathf.Pow(.5f+.5f*Mathf.Cos(t-.9f*k),14);
            parts[i].localScale=new Vector3(1+a*.64f,1+a*.54f,1+a*1.15f);
        }
    }
    // ---------- the nests of build 16 ----------
    // A bone of a heap: all of them stand on the surface in the middle of the nest, so a height of 1 is the whole one and .2 a collapsed one.
    struct Lump
    {
        Transform bone; Vector3 at, size, x, y, z; Quaternion rest; int up;
        public Lump(Transform t,Transform model)
        {
            bone=t; at=t.localPosition; size=t.localScale; rest=t.localRotation;
            x=t.parent.InverseTransformVector(model.TransformVector(Vector3.right)); y=t.parent.InverseTransformVector(model.TransformVector(Vector3.up)); z=t.parent.InverseTransformVector(model.TransformVector(Vector3.forward));
            var u=Quaternion.Inverse(t.rotation)*(model.rotation*Vector3.up); up=Mathf.Abs(u.x)>.7f?0:Mathf.Abs(u.y)>.7f?1:2;
        }
        // Lengths of the nest: aside, up, forward; degrees around the same axes; the height.
        public void Set(float a,float b,float c,float pitch,float yaw,float roll,float tall)
        {
            if(!bone) return;
            bone.localPosition=at+x*a+y*b+z*c;
            bone.localRotation=Quaternion.AngleAxis(yaw,y.normalized)*Quaternion.AngleAxis(pitch,x.normalized)*Quaternion.AngleAxis(roll,z.normalized)*rest;
            bone.localScale=new Vector3(size.x*(up==0?tall:1),size.y*(up==1?tall:1),size.z*(up==2?tall:1));
        }
    }
    static readonly string[] Heap={ "Core","Left","Right","Cover","Eggs","Larva_A","Larva_B","Larva_C","Ground" };
    readonly Lump[] heap=new Lump[9];
    static readonly float[] Order={ 0,.12f,.20f,.30f,.40f,.44f,.48f,.52f };
    float rot, leave, seed;
    public float walk;      // m/s on its feet
    float pacing, step;
    public const float Collapse=1.5f, Stay=2.4f;
    // Whole, a little, badly and almost broken: 0, .3, .65, 1. The steps are seen from across a room.
    public static float Stage(float harm) => harm<.02f?0:harm<.36f?.3f:harm<.70f?.65f:1;
    public void Release() { leave=1; }      // a fly comes out
    void Heave(float t,float dt)
    {
        rot=Mathf.MoveTowards(rot,Falling?1:Stage(harm),dt*2.5f); leave=Mathf.MoveTowards(leave,0,dt/1.6f);
        float gap=Mathf.Sin(leave*3.14159f), k=rot, dry=Falling?Mathf.Clamp01(fall/.45f):0;
        if(Mathf.Abs(dry-dull)>.04f||dry!=dull&&(dry==0||dry==1)) { dull=dry; Paint(); }
        // The roots carry everything else and sag last.
        heap[8].Set(0,0,0,0,0,0,1-(Falling?.5f*Mathf.SmoothStep(0,1,(fall/Collapse-.4f)/.6f):0));
        for(int i=0;i<8;i++)
        {
            float gone=Falling?Mathf.SmoothStep(0,1,(fall/Collapse-Order[i])/.48f):0;
            float breath=1+.012f*Mathf.Sin(t*1.9f-i*.7f)+.007f*Mathf.Sin(t*3.3f+i), tall=breath*(1-.10f*k*(i==3?.6f:1))*(1-.8f*gone);
            // The model looks at the player along +z and its own left half lies at +x.
            if(i==1||i==2) { float side=i==1?1:-1; heap[i].Set(side*(.014f*gap+.040f*k+.10f*gone),0,0,0,side*(4*k+11*gone),0,tall); }
            else if(i==3) heap[i].Set(0,.004f*Mathf.Sin(t*1.3f)+.048f*gap+.018f*k*(1-gone),-.05f*k-.10f*gone,-9.5f*gap-9*k*(1-.85f*gone),0,7*k*(1-.85f*gone),tall);
            else if(i>4) { float own=t*(.55f+.13f*i)+i*2; heap[i].Set(.022f*Mathf.Sin(own),0,.026f*Mathf.Sin(own*.73f+1)+.05f*gap,0,8*Mathf.Sin(own*.9f),0,tall); }
            else heap[i].Set(0,i==4?.006f*gap:0,0,0,0,0,tall);
        }
    }
    // A gesture that comes at its own time: one in every piece of time, somewhere inside it. Two flies never do it together and no fly repeats a rhythm.
    float Now(float t,float every,float lasts)
    {
        float n=Mathf.Floor(t/every), r=Mathf.Repeat(Mathf.Sin(n*12.9898f+seed*78.233f+every)*43758.5453f,1), begin=n*every+r*(every-lasts);
        return t>=begin&&t<begin+lasts?(t-begin)/lasts:-1;
    }
    // The v3 rig uses Blender XYZ (right, forward, up). Turn takes Unity XYZ.
    // The lateral sign is read once from the imported right wing.
    void FlyPose(float t,float dt,float pace,float air)
    {
        var m=manners[kind];
        landing=Mathf.MoveTowards(landing,sitting?1:approach,dt*6);
        float when=Now(t,7,2.4f), focus=when>=0?air*Mathf.Pow(Mathf.Sin(when*3.14159f),2):0;
        // At rest it cleans its front legs and shakes the wings now and then, softly in and out.
        float rubbing=settle>.9f?Now(t,4.6f,1.4f):-1, clean=rubbing>=0?Mathf.Clamp01(Mathf.Sin(rubbing*3.14159f)*4):0, shake=settle>.9f&&Now(t,5.3f,.22f)>=0?10*Mathf.Sin(t*55):0;
        float fold=Mathf.SmoothStep(0,1,(settle-.32f)/.68f);
        float power=1-Mathf.SmoothStep(0,1,settle*1.65f);
        // Integrate a slower apparent beat for the visible membrane. Beyond ten
        // body lengths the existing fan alone represents the fast wing stroke.
        wingPhase=Mathf.Repeat(wingPhase+dt*(m.beat+pace*4),6.283185f);
        bool fan=distant && power>.5f;
        if(blur&&blur.activeSelf!=fan) blur.SetActive(fan);
        if(still&&still.activeSelf==fan) still.SetActive(!fan);
        if(!fan)
        {
            float stroke=Mathf.Sin(wingPhase)*power;
            float twist=-3-29*Mathf.Cos(wingPhase)*power;
            float sweep=hand*(71*fold-7-m.stroke*.74f*stroke-14*spread);
            float rise=hand*(13-19*fold+m.stroke*stroke)+shake;
            left.Turn(twist,-sweep,-rise);
            right.Turn(twist,sweep,rise);
        }
        // Three feet stand and three go, as all insects walk: the first and the last of one side with the middle one of the other.
        pacing=Mathf.MoveTowards(pacing,sitting&&walk>0?1:0,dt*7); step=Mathf.Repeat(step+dt*walk/(.42f*Mathf.Max(.05f,length))*6.283f,6.283f);
        legTime+=dt;
        if(distant && legTime<.05f && !angry && !sitting && landing==0) return;
        legTime=0;
        head.Turn(-2.4f*Mathf.Sin(t*4.9f)+air*Mathf.Clamp(push.z,-6,6)+focus*m.nod,-hand*(4.3f*Mathf.Sin(t*4.2f)+settle*12*Mathf.Sin(t*.8f))+hand*focus*m.look,settle*11*Mathf.Max(0,Mathf.Sin(t*1.1f))*Mathf.Sin(t*9));
        belly.Turn(-m.hang*air-1.3f*Mathf.Sin(t*4.9f),0,0);
        tail.Turn(-m.hang*.7f*air-Mathf.Sin(t*4.9f),0,0);
        for(int i=0;i<6;i++)
        {
            int pair=i%3;
            float side=(i<3?-1:1)*hand;
            float extend=Mathf.SmoothStep(0,1,(landing-pair*.17f)/.65f);
            float tuck=air*(1-extend);
            float reach=air*extend*(1-pair);
            if(angry&&pair==0) { tuck=0; reach=1; }
            float sway=3*Mathf.Sin(t*12+i*2)*tuck;
            float rub=pair==0?clean:0, arm=pair==0?focus*m.arm:0;
            float sweep=(pair==0?38:pair==1?31:13)*tuck;
            float foot=step+((pair+(i<3?0:1))%2==0?0:3.1416f), swing=pacing*15*Mathf.Sin(foot), raise=pacing*13*Mathf.Max(0,Mathf.Cos(foot));
            hips[i].Turn((10+pace*3)*tuck+10*reach+arm-rub*26,-side*(swing-sweep+sway+11*reach-rub*(16+7*Mathf.Sin(t*31))),-side*12*tuck);
            knees[i].Turn(27*tuck-sway+rub*10-(arm!=0?18*focus:0),side*12*tuck,-side*(31*tuck+raise+6*Mathf.Abs(reach)));
            feet[i].Turn(-24*tuck,-side*(11*tuck+sway),side*(25*tuck+6*Mathf.Abs(reach)));
        }
        // The plates of the Queen open with her weak place and breathe a little in the air.
        float flare=spread+.09f*air;
        plateR.Turn(6*flare,-hand*36*flare,-hand*27*flare);
        plateL.Turn(6*flare,hand*36*flare,hand*27*flare);
    }
    void Update()
    {
        float dt=Time.deltaTime;
        clock+=dt;
        if(!Falling) { if(!beast) Pose(dt); return; }
        fall+=dt;
        if(Rotten)      // a nest does not fly away: it falls in and dissolves where it was
        {
            Pose(dt); veil=Mathf.Clamp01((fall-Collapse-Stay+.8f)/.8f); Paint(); if(patch) patch.SetActive(veil<.6f);
            if(fall>Collapse+Stay) Finish();
            return;
        }
        corpse.Step(dt,beast?beast.Half(transform.localScale.y):transform.localScale.y*.12f,room);
        transform.position=new Vector3((float)corpse.x,(float)corpse.y,(float)corpse.z);
        if(corpse.rests) spin=Vector3.zero; else if(corpse.landed) spin*=1-Mathf.Min(.9f,dt*7);
        body.localRotation*=Quaternion.Euler(spin.x*dt,spin.y*dt,spin.z*dt);
        if(beast)
        {
            beast.Lie(dt); float left=(float)corpse.End-fall; if(left<.5f) { veil=Mathf.Clamp01(1-left/.5f); Paint(); }
            if(corpse.Over) Finish(); return;
        }
        Pose(dt);
        float end=(float)corpse.End;
        if(fall>end-Fade) transform.localScale*=1-Mathf.Min(.9f,dt/(Mathf.Max(0,end-fall)+.02f));
        if(corpse.Over) Finish();
    }
}
