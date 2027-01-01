using UnityEngine;
using System.Runtime.InteropServices;

// Where the feet of the player are. The phone looks at them only while the game asks for it: down at the floor, with an enemy near.
public sealed partial class Feed {
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int LKFootAsk(System.IntPtr session,int quick);
    [DllImport("__Internal")] static extern int LKFootTake(double[] head,byte[] mask,float[] depth);
    readonly Rift.Sole sole=new Rift.Sole();
    readonly double[] head=new double[17];
    readonly double[][] axes={new double[3],new double[3],new double[3],new double[3]};      // right, up, back, place
    byte[] legs;float[] ranges;float stepAt;
    public bool Feet=>Spatial;
    public bool StepDeep {get;private set;}
    // floor: its height in the room of the game. True: `to` holds a new picture, also when no foot is in it.
    public bool Step(double floor,bool slow,Rift.Sight to){
        if(!Spatial||!Tracking||!session||!space)return false;
        if(legs==null){legs=new byte[Rift.Sole.W*Rift.Sole.H];ranges=new float[legs.Length];}
        int got=LKFootTake(head,legs,ranges);
        if(Time.realtimeSinceStartup>=stepAt){
            var sub=session.subsystem;
            if(sub!=null&&sub.nativePtr!=System.IntPtr.Zero&&LKFootAsk(sub.nativePtr,slow?1:0)!=0)stepAt=Time.realtimeSinceStartup+(slow?.10f:.055f);
        }
        if(got==0)return false;
        // ARKit counts the third axis the other way. The picture brings its own place of the camera, so a late answer is still right.
        var turn=space.transform;
        for(int i=0;i<4;i++){
            var v=new Vector3((float)head[i*3],(float)head[i*3+1],-(float)head[i*3+2]);v=i<3?turn.rotation*v:turn.TransformPoint(v);
            axes[i][0]=v.x;axes[i][1]=v.y;axes[i][2]=v.z;
        }
        StepDeep=got==2;
        sole.Find(legs,StepDeep?ranges:null,head[12],head[13],head[14],head[15],axes[3],axes[0],axes[1],axes[2],floor,to);
        to.time=head[16];System.Array.Clear(legs,0,legs.Length);return true;
    }
#else
    // Without a phone only the tests walk.
    public System.Func<Rift.Sight,bool> Walker;
    public bool Feet=>Walker!=null;
    public bool StepDeep=>false;
    public bool Step(double floor,bool slow,Rift.Sight to)=>Walker!=null&&Walker(to);
#endif
}
