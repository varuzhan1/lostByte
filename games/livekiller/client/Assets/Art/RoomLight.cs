using UnityEngine;

// The light of the real room on the creatures: its picture for reflections, its colour from every side, and the way to its lamp or window.
// The picture stays in the memory of the phone while the game runs; it is never saved or sent. Without one everything looks as before.
public static class RoomLight
{
    // The way to the light, for the shadows on the floor. Up a little to the side is the usual one.
    public static readonly Vector3 Usual=new Vector3(-.31f,.90f,-.30f).normalized;
    public static Vector3 Key { get; private set; }=Usual;
    public static float Sure { get; private set; }
    // From 27 colours, x fastest, then y, then z: the middle brightness and the way to the brightest side. A lamp lies on the floor in no room: the way always goes up.
    public static float Judge(Color[] seen,out Vector3 way,out float sure)
    {
        float sum=0; int n=0; for(int i=0;i<seen.Length&&i<27;i++) if(i!=13) { sum+=Bright(seen[i]); n++; }
        float middle=n>0?sum/n:0, all=0; way=Vector3.zero;
        if(!(middle>1e-5f)||float.IsInfinity(middle)) { way=Usual; sure=0; return 0; }
        for(int i=0;i<27&&i<seen.Length;i++)
        {
            if(i==13) continue; float over=Mathf.Max(0,Bright(seen[i])/middle-1); if(over<=0) continue; over=Mathf.Min(over,6);
            way+=new Vector3(i%3-1,i/3%3-1,i/9-1).normalized*over; all+=over;
        }
        // The same light from everywhere has no direction.
        sure=all<.6f?0:Mathf.Clamp01((way.magnitude/all-.25f)*2.2f)*Mathf.Clamp01(all/4);
        if(way.sqrMagnitude<1e-6f) { way=Usual; sure=0; return middle; }
        way.Normalize(); way.y=Mathf.Max(way.y,.35f); way.Normalize(); return middle;
    }
    static float Bright(Color c) => Mathf.Max(0,c.r*.3f+c.g*.59f+c.b*.11f);
#if UNITY_5_3_OR_NEWER
    static readonly int Cube=Shader.PropertyToID("_RoomCube"), Lift=Shader.PropertyToID("_RoomLift"), KeyId=Shader.PropertyToID("_RoomKey"), Turn=Shader.PropertyToID("_RoomTurn");
    const float Middle=.42f;      // the brightness of the usual room in the shaders
    static Texture picture; static bool plain, busy; static int asked; static float show, lift, askAt, turn; static Vector3 want=Usual; static float wantSure; static Material ask; static RenderTexture row;
    // Every frame. around: a cube map or nothing; bytes: it has eight bits a colour; angle: degrees between the game and the map of the phone.
    public static void Step(Texture around,bool bytes,float angle,float dt)
    {
        bool good=around&&around.mipmapCount>=5&&SystemInfo.supportsAsyncGPUReadback;
        if(good&&around!=picture&&show<.02f) { picture=around; plain=bytes; lift=0; askAt=0; Shader.SetGlobalTexture(Cube,around); }
        // Another picture of the room: the old one goes out first, nothing jumps.
        bool on=good&&around==picture&&lift>0; show=Mathf.MoveTowards(show,on?1:0,dt*(good?1.2f:4)); if(!good&&show<=0) { picture=null; lift=0; }
        turn=angle*Mathf.Deg2Rad;
        if(good&&around==picture&&Time.unscaledTime>=askAt&&!busy) Ask();
        float ease=1-Mathf.Exp(-2*dt); Sure=Mathf.Lerp(Sure,on?wantSure:0,ease);
        var to=Quaternion.Euler(0,angle,0)*want; Key=Vector3.Slerp(Key,Sure>.02f?to:Usual,ease).normalized;
        Shader.SetGlobalVector(Lift,new Vector4(lift,picture?Mathf.Max(0,picture.mipmapCount-2):0,plain?1:0,show*.85f));
        Shader.SetGlobalVector(Turn,new Vector4(Mathf.Cos(turn),Mathf.Sin(turn),0,0));
        Shader.SetGlobalVector(KeyId,new Vector4(Key.x,Key.y,Key.z,Sure*.9f));
    }
    static void Ask()
    {
        askAt=Time.unscaledTime+2; if(!ask) ask=new Material(Resources.Load<Shader>("RoomSense"));
        if(!row) row=new RenderTexture(27,1,0,RenderTextureFormat.ARGBHalf) { filterMode=FilterMode.Point };
        ask.SetTexture("_Around",picture); ask.SetFloat("_Level",Mathf.Max(0,picture.mipmapCount-3)); var was=RenderTexture.active; Graphics.Blit(null,row,ask); RenderTexture.active=was; busy=true; int id=++asked; var of=picture;
        UnityEngine.Rendering.AsyncGPUReadback.Request(row,0,TextureFormat.RGBAFloat,r=>
        {
            busy=false; if(id!=asked||r.hasError||of!=picture) return;
            var data=r.GetData<Color>(); var seen=new Color[27]; for(int i=0;i<27&&i<data.Length;i++) { seen[i]=data[i]; if(plain) seen[i]*=seen[i]; }
            float middle=Judge(seen,out want,out wantSure); if(middle<=0) return;
            float to=Middle/middle; lift=lift<=0?to:Mathf.Lerp(lift,to,.5f);
        });
    }
    public static float Shown => show;
#else
    public static void Step(Texture around,bool bytes,float angle,float dt) { }
    public static float Shown => 0;
#endif
}
