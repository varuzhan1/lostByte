using UnityEngine;
using static UnityEngine.Mathf;

public sealed class Rig : MonoBehaviour
{
    public Transform muzzle;
    internal Transform support,trigger;
    internal Transform[] frames = new Transform[3], rotors = new Transform[3];
    int equipped;
    float draw=1, ADS, load, inspectPose, hurt, time, recoil, velocity, rpm, roundEnd;
    Vector2 inertia;
    bool swapping;
    Vector3 springVelocity,settled;
    bool first=true;

    public void Fire()
    {
        velocity=Min(28,velocity+16);
        rpm=equipped==2?1250:780;
    }

    public void Pose(int weapon,bool aim,bool charge,bool recharge,bool inspect,
                     float intensity,Vector2 sway,float damage,int outcome)
    {
        float dt=Min(.05f,Time.deltaTime);
        if(dt<=0) return;
        time+=dt;
        float blend=1-Exp(-12*dt);
        if(weapon!=equipped) swapping=true;
        if(swapping && draw>=.98f)
        {
            frames[equipped].gameObject.SetActive(false);
            equipped=weapon;
            frames[equipped].gameObject.SetActive(true);
            swapping=false;
            muzzle.localPosition=new Vector3(0,0,equipped==1?324:300);
            velocity=recoil=0;
        }
        draw=MoveTowards(draw,swapping?1:0,dt*(swapping?7:4));
        ADS=Lerp(ADS,aim&&!inspect&&!recharge?1:0,blend);
        load=Lerp(load,recharge?1:0,blend);
        inspectPose=Lerp(inspectPose,inspect?1:0,blend);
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
        float kick=recoil*force;
        float idle=(1-ADS*.85f)*force;
        float lift=Sin(time*2.5f)*idle;
        float lower=SmoothStep(0,1,draw);
        var pos=new Vector3(
            118*(1-ADS)+lift*2-inertia.x*idle*2-96*inspectPose,
            -104+30*ADS+lift*2-104*lower-26*load+24*roundEnd+16*inspectPose-8*hurt,
            400+12*inspectPose+19*lower)*.001f;
        // Only the pose is smoothed. Recoil is an exact spring, so it is equally strong at 30, 60 and 120 FPS.
        settled=first?pos:Vector3.SmoothDamp(settled,pos,ref springVelocity,.032f,2f,dt);
        transform.localPosition=settled+new Vector3(0,kick*.006f,-kick*.045f);
        first=false;
        transform.localRotation=Quaternion.Euler(
            -5+5*ADS-10*kick+23*lower+hurt*6-inertia.y*idle-8*roundEnd,
            -6+6*ADS-inertia.x*idle+inspectPose*51,
            -7*lower-32*load+inspectPose*21+lift+hurt*8-10*roundEnd);
        support.localPosition=new Vector3(-30,-20,22)*load;
        support.localRotation=Quaternion.Euler(7*load,0,6*load);
        trigger.localRotation=Quaternion.Euler(0,charge?-9:-24*recoil,0);
        rpm=Lerp(rpm,charge?500:recharge?355:22,1-Exp(-6*dt));
        rotors[equipped].Rotate(Vector3.forward,rpm*dt);
    }

    void OnDestroy()
    {
        foreach(var part in GetComponentsInChildren<MeshFilter>(true))
            if(part.sharedMesh) Destroy(part.sharedMesh);
    }
}
