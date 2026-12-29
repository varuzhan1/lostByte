using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Traces of shots on surfaces that the phone has really found: a dark spot on the surface with a light rim, a puff of dust or a few sparks.
// One mesh for all of them. Nothing is painted into the room for ever: a trace fades in some seconds.
public sealed class Marks : MonoBehaviour
{
    public const int Most=20;
    const int Bits=9, Quads=Most*(2+Bits);
    const float Stay=9, Fade=3;
    struct Mark { public Vector3 at,up,side,front; public float since,size,turn; public bool hard; public uint seed; }
    readonly Mark[] marks=new Mark[Most];
    readonly Vector3[] vertices=new Vector3[4*Quads];
    readonly Color32[] colors=new Color32[4*Quads];
    Mesh mesh;
    MeshRenderer view;
    int next, used;
    float clock;
    public int Count { get { int n=0; for(int i=0;i<used;i++) if(clock-marks[i].since<Stay+Fade) n++; return n; } }
    public static Marks Make() => new GameObject("Traces").AddComponent<Marks>();
    void Awake()
    {
        mesh=new Mesh { name="Traces" };
        mesh.MarkDynamic();
        var indices=new int[6*Quads];
        var uv=new Vector2[vertices.Length];
        for(int k=0;k<Quads;k++)
        {
            int i=k*4, j=k*6;
            indices[j]=i; indices[j+1]=i+1; indices[j+2]=i+2; indices[j+3]=i; indices[j+4]=i+2; indices[j+5]=i+3;
            uv[i]=new Vector2(-1,-1); uv[i+1]=new Vector2(1,-1); uv[i+2]=new Vector2(1,1); uv[i+3]=new Vector2(-1,1);
        }
        mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=indices;
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        view=gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial=new Material(Resources.Load<Shader>("OrbitVeil"));
        view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows=false; view.enabled=false;
    }
    // along: the way of the shot. A shot that glances off gives sparks, a straight one gives dust.
    public void Add(Vector3 at,Vector3 up,Vector3 along,float power)
    {
        var side=Vector3.Cross(up,Abs(up.y)<.9f?Vector3.up:Vector3.right).normalized;
        marks[next]=new Mark { at=at+up*.004f, up=up, side=side, front=Vector3.Cross(up,side), since=clock, size=Lerp(.014f,.030f,power), turn=clock*7, hard=Vector3.Dot(along,up)>-.45f, seed=(uint)(next*7919+Time.frameCount*31+1) };
        next=(next+1)%Most; used=Min(Most,used+1); view.enabled=true;
        Draw();
    }
    // Bits of clay from a nest: no spot stays in the air.
    public void Crumbs(Vector3 at,Vector3 up)
    {
        Add(at,up,-up,0); int n=(next+Most-1)%Most; marks[n].size=0; marks[n].since-=.02f; Draw();
    }
    public void Clear() { used=next=0; clock=0; if(view) view.enabled=false; }
    static float Any(ref uint s) { s=s*1664525u+1013904223u; return (s>>8)/16777216f; }
    void Quad(int k,Vector3 at,Vector3 a,Vector3 b,Color32 c)
    {
        int i=k*4;
        vertices[i]=at-a-b; vertices[i+1]=at+a-b; vertices[i+2]=at+a+b; vertices[i+3]=at-a+b;
        for(int j=i;j<i+4;j++) colors[j]=c;
    }
    void Draw()
    {
        for(int n=0;n<Most;n++)
        {
            var m=marks[n]; float t=clock-m.since;
            float show=n<used?Clamp01((Stay+Fade-t)/Fade):0;
            int k=n*(2+Bits);
            Quad(k,m.at,m.side*m.size*1.55f,m.front*m.size*1.55f,new Color32(196,186,172,(byte)(70*show)));
            Quad(k+1,m.at+m.up*.001f,m.side*m.size*.72f,m.front*m.size*.72f,new Color32(24,21,19,(byte)(225*show)));
            uint s=m.seed; float life=m.hard?.28f:.75f;
            for(int i=0;i<Bits;i++)
            {
                float a=Any(ref s)*2*PI, far=Any(ref s), big=Any(ref s), left=n<used?Clamp01(1-t/life):0;
                if(left<=0) { Quad(k+2+i,m.at,Vector3.zero,Vector3.zero,new Color32(0,0,0,0)); continue; }
                var way=(m.side*Cos(a)+m.front*Sin(a))*(.25f+.75f*far)+m.up*(m.hard?.7f:1);
                if(m.hard)
                {
                    var v=way*2.1f; var p=m.at+v*t+Vector3.down*(4*t*t); var l=v.normalized*(.006f+.014f*left);
                    Quad(k+2+i,p,l,Vector3.Cross(l,m.up).normalized*.0018f,new Color32(255,214,132,(byte)(255*left)));
                }
                else
                {
                    float drag=(1-Exp(-5*t))/5, r=(.010f+.018f*big)*(1+2.6f*(1-left));
                    var p=m.at+way*(.42f*drag)+Vector3.down*(.10f*t*t);
                    Quad(k+2+i,p,m.side*r,(m.front+m.up*.7f).normalized*r,new Color32(188,178,165,(byte)(92*left)));
                }
            }
        }
        mesh.vertices=vertices; mesh.colors32=colors; mesh.RecalculateBounds();
    }
    void Update()
    {
        if(!view.enabled) return;
        clock+=Time.deltaTime;
        if(Count==0) { Clear(); return; }
        if(Time.deltaTime>0) Draw();
    }
    void OnDestroy() { if(mesh) Destroy(mesh); if(view) Destroy(view.sharedMaterial); }
}
