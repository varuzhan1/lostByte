using System;
using UnityEngine;
using System.Collections.Generic;

// Moves the skeleton of one fly. Everything follows from what the fly really does: the body leans into the acceleration, the belly hangs
// behind, the legs are folded in flight and stand on a surface, the wings are a blur in the air and lie on the back at rest.
public sealed class Fly : MonoBehaviour
{
    // A joint and its three axes of the model (right, up, forward) in the space of its parent, so the import of the file does not matter.
    struct Joint
    {
        Transform bone; Quaternion rest; Vector3 x, y, z;
        public Joint(Transform t, Transform model)
        {
            bone=t; rest=t?t.localRotation:Quaternion.identity; x=y=z=Vector3.zero;
            if(!t) return;
            var back=Quaternion.Inverse(t.parent.rotation)*model.rotation;
            x=back*Vector3.right; y=back*Vector3.up; z=back*Vector3.forward;
        }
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
    GameObject patch; Vector4 cut=new Vector4(0,0,0,1); float harm;
    static readonly int Cut=Shader.PropertyToID("_Cut");
    // A nest is stuck to a surface: the part behind it is not drawn, clay and a shadow lie around, and every wound makes it darker.
    public void Grow(Vector3 up,Vector3 at,float wound)
    {
        if(!body) return;
        if(!patch) patch=Forge.Patch(transform);
        patch.SetActive(true);
        var c=new Vector4(up.x,up.y,up.z,.004f-Vector3.Dot(up,at));
        if(Vector4.Distance(c,cut)<3e-4f&&Mathf.Abs(wound-harm)<.01f) return;
        cut=c; harm=wound; tint=new Color(.34f,.17f,.11f,harm*.9f); Paint();
    }
    readonly GameObject[] signs=new GameObject[Mutant+1];
    public const int Mutant=8;
    Renderer[] skin; MaterialPropertyBlock paint; Color tint; float veil; int worn;
    static readonly Color[] tints={ default,default,default,new Color(1,.70f,.16f,.80f),new Color(.62f,.68f,.74f,.45f),new Color(.45f,.85f,.55f,.35f),new Color(.62f,.80f,1,.55f),new Color(.95f,.20f,.10f,.50f),new Color(.62f,.22f,.80f,.55f) };
    static readonly int Tint=Shader.PropertyToID("_Tint"), Veil=Shader.PropertyToID("_Veil");
    Rift.Body corpse;
    void Paint()
    {
        if(skin==null) { var all=new List<Renderer>(); foreach(var r in body.GetComponentsInChildren<Renderer>(true)) if(!r.name.StartsWith("Sign")) all.Add(r); skin=all.ToArray(); paint=new MaterialPropertyBlock(); }
        paint.SetColor(Tint,tint); paint.SetFloat(Veil,veil); paint.SetVector(Cut,cut);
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
        worn=mood; veil=0;
        if(skin!=null||mood>2) { tint=tints[mood]; Paint(); }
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
        hand=1;
        if(kind!=5) foreach(var t in joints) if(t.name=="wing_R")
            hand=(Quaternion.Inverse(model.rotation)*(t.position-model.position)).x<0?-1:1;
        for(int i=0;i<5;i++) foreach(var t in joints) if(t.name==Parts[i]) parts[i]=t;
        head=Find("head"); belly=Find("belly"); tail=Find("tail"); left=Find("wing_L"); right=Find("wing_R"); plateL=Find("plate_L"); plateR=Find("plate_R");
        for(int i=0;i<6;i++) { string n=(i%3+1)+(i<3?"_L":"_R"); hips[i]=Find("hip_"+n); knees[i]=Find("knee_"+n); feet[i]=Find("foot_"+n); }
    }
    public void Wake(float phase)
    {
        distant=false; landing=approach=0; wingPhase=phase; legTime=1;
        fall=-1; clock=phase; sitting=open=angry=false; spread=settle=hit=0; speed=last=push=Vector3.zero;
        if(body) { body.localRotation=Quaternion.identity; body.localPosition=Vector3.zero; }
        Pose(0);
    }
    public void Struck() { hit=1; }
    // The last hit: the wings stop, the body turns over and drops to the floor.
    public void Fall(Stack<GameObject> pool,Vector3 way,List<Rift.Surface> found)
    {
        home=pool; fall=0; room=found;
        if(patch) { patch.SetActive(false); cut=new Vector4(0,0,0,1); Paint(); }
        // It keeps a half of its speed, the blow adds a little. From here the rules of a body lead it (Core/Body.cs).
        var v=way*.45f+Vector3.up*.55f+new Vector3(Mathf.Sin(clock*7),0,Mathf.Cos(clock*5))*.45f; var p=transform.position;
        corpse=new Rift.Body { x=p.x,y=p.y,z=p.z,vx=v.x,vy=v.y,vz=v.z };
        spin=new Vector3(290+90*Mathf.Sin(clock*3),130*Mathf.Cos(clock*2),240);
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
        if(kind==5)
        {
            hit=Mathf.MoveTowards(hit,0,dt*3.2f);
            float squeeze=hit*hit*.16f*Mathf.Cos(t*52), side=hit*.05f*Mathf.Sin(t*67);
            body.localScale=new Vector3(1+squeeze*.5f,1-squeeze,1+squeeze*.5f); body.localPosition=new Vector3(side,0,side*.6f); Brood(t); return;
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
    // The v3 rig uses Blender XYZ (right, forward, up). Turn takes Unity XYZ.
    // The lateral sign is read once from the imported right wing.
    void FlyPose(float t,float dt,float pace,float air)
    {
        var m=manners[kind];
        landing=Mathf.MoveTowards(landing,sitting?1:approach,dt*6);
        float when=Mathf.Repeat(t+kind,7), focus=when<2.4f?air*Mathf.Pow(Mathf.Sin(when/2.4f*3.14159f),2):0;
        // At rest it cleans its front legs and shakes the wings now and then.
        float clean=settle>.9f&&Mathf.Repeat(t,4.2f)<1.3f?1:0, shake=settle>.9f&&Mathf.Repeat(t,5.3f)<.22f?10*Mathf.Sin(t*55):0;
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
            hips[i].Turn((10+pace*3)*tuck+10*reach+arm-rub*26,-side*(-sweep+sway+11*reach-rub*(16+7*Mathf.Sin(t*31))),-side*12*tuck);
            knees[i].Turn(27*tuck-sway+rub*10-(arm!=0?18*focus:0),side*12*tuck,-side*(31*tuck+6*Mathf.Abs(reach)));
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
        if(!Falling) { Pose(dt); return; }
        fall+=dt;
        corpse.Step(dt,transform.localScale.y*.12f,room);
        transform.position=new Vector3((float)corpse.x,(float)corpse.y,(float)corpse.z);
        if(corpse.rests) spin=Vector3.zero; else if(corpse.landed) spin*=1-Mathf.Min(.9f,dt*7);
        body.localRotation*=Quaternion.Euler(spin.x*dt,spin.y*dt,spin.z*dt);
        Pose(dt);
        float end=(float)corpse.End;
        if(fall>end-Fade) transform.localScale*=1-Mathf.Min(.9f,dt/(Mathf.Max(0,end-fall)+.02f));
        if(corpse.Over) Finish();
    }
}
