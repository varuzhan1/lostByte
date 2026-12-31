using System;
using System.Collections.Generic;
using UnityEngine;
using Rift;
using static UnityEngine.Mathf;

// Draws the grown places of an infection (Core/Outbreak.cs). A place is one flat mesh with veins, webs and mist and one solid mesh with growths, eggs and
// drips, both made once and grown by the shaders: no object for a single vein. With LiDAR the flat mesh lies on the measured relief, otherwise on the plane.
public sealed class Growth : MonoBehaviour
{
    public const int Most=34, Cells=9;
    sealed class Spot { public GameObject root; public Mesh flat, solid; public MeshRenderer veins, lumps; public Bloom of; public int version; public float grow, beat, bornAt; public bool seen, bare; }
    readonly List<Spot> spots=new List<Spot>(); readonly Stack<Spot> pool=new Stack<Spot>();
    MaterialPropertyBlock block; Material veins, lumps; float sick;
    static readonly int Grow=Shader.PropertyToID("_Grow"), Sick=Shader.PropertyToID("_Sick"), Beat=Shader.PropertyToID("_Beat");
    public int Count => spots.Count;
    public int Built { get; private set; }
    public int Faces { get { int n=0; foreach(var s in spots) n+=s.lumps.enabled?faces:0; return n; } }
    int faces;
    public static Growth Make() => new GameObject("Infection").AddComponent<Growth>();
    void Awake()
    {
        block=new MaterialPropertyBlock();
        veins=new Material(Resources.Load<Shader>("OrbitVeins")); veins.SetTexture("_MainTex",Resources.Load<Texture2D>("Infection/Veins"));
        lumps=new Material(Resources.Load<Shader>("OrbitGrowth"));
    }
    public void Clear() { for(int i=spots.Count-1;i>=0;i--) Free(i); sick=0; }
    void Free(int i) { var s=spots[i]; s.root.SetActive(false); s.of=null; spots.RemoveAt(i); pool.Push(s); }
    // level: per cent. low: a slow or hot phone draws the solid parts only near the player. eye: where the player is.
    public void Show(List<Bloom> all,float level,Vector3 eye,Probe probe,bool low,float dt)
    {
        sick=Lerp(sick,level/100,1-Exp(-1.5f*dt));
        foreach(var s in spots) s.seen=false;
        int made=0;
        foreach(var b in all)
        {
            Spot s=null; foreach(var x in spots) if(x.of==b) { s=x; break; }
            if(s==null)
            {
                // One new place in a frame is enough: nobody sees the difference, and the frame stays short.
                if(b.grow<=0||made>0||spots.Count>=Most) continue;
                s=pool.Count>0?pool.Pop():Fresh(); s.of=b; s.version=-1; s.grow=0; s.beat=Repeat(b.seed*.137f,1); s.bornAt=Time.time; spots.Add(s); s.root.SetActive(true);
            }
            s.seen=true;
            if(s.version!=b.version&&made==0) { made++; s.version=b.version; Build(s,b,probe,eye); }
        }
        for(int i=spots.Count-1;i>=0;i--)
        {
            var s=spots[i]; float want=s.seen?(float)s.of.grow:0; s.grow=Lerp(s.grow,want,1-Exp(-3.5f*dt));
            if(!s.seen&&s.grow<.02f) { Free(i); continue; }
            block.SetFloat(Grow,s.grow); block.SetFloat(Sick,sick); block.SetFloat(Beat,s.beat);
            s.veins.SetPropertyBlock(block); s.lumps.SetPropertyBlock(block);
            s.lumps.enabled=!s.bare&&(!low||(s.root.transform.position-eye).sqrMagnitude<5.8f);
        }
    }
    Spot Fresh()
    {
        var s=new Spot { root=new GameObject("Place"),flat=new Mesh { name="Veins" },solid=new Mesh { name="Growths" } }; s.root.transform.SetParent(transform,false); Built++;
        s.veins=Part(s.root.transform,s.flat,veins); s.lumps=Part(s.root.transform,s.solid,lumps); return s;
    }
    static MeshRenderer Part(Transform root,Mesh mesh,Material skin)
    {
        var o=new GameObject(mesh.name); o.transform.SetParent(root,false); o.AddComponent<MeshFilter>().sharedMesh=mesh; var r=o.AddComponent<MeshRenderer>(); r.sharedMaterial=skin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false; return r;
    }
#if LK_CAPTURE
    public string Tale() { string t=""; foreach(var s in spots) t+=$"  {s.of?.on?.place} at {s.root.transform.position:F2} size {(s.of==null?0:s.of.size):F2} grow {s.grow:F2} of {(s.of==null?0:s.of.grow):F2} faces {s.flat.vertexCount}/{s.flat.GetIndexCount(0)/3} {s.solid.vertexCount}\n"; return t; }
#endif
    // ---------- one place ----------
    readonly List<Vector3> at=new List<Vector3>(), up=new List<Vector3>(); readonly List<Vector4> side=new List<Vector4>(), root=new List<Vector4>(); readonly List<Vector2> uv=new List<Vector2>(), kind=new List<Vector2>();
    readonly List<Color32> paint=new List<Color32>(); readonly List<int> tri=new List<int>(); readonly double[] felt=new double[3];
    uint dice;
    float Any() { dice=dice*1664525u+1013904223u; return (dice>>8)/16777216f; }
    float Any(float a,float b) => a+(b-a)*Any();
    static Vector3 V(double x,double y,double z) => new Vector3((float)x,(float)y,(float)z);
    Vector3 c, n, right, front; Surface on; Probe relief; bool lost;
    // A point of the place: on the surface, inside its outline; on the relief where the phone has measured one. False when nothing is there.
    bool Lay(float u,float v,out Vector3 p,out Vector3 normal)
    {
        p=c+right*u+front*v; normal=n; lost=false;
        double x=p.x,y=p.y,z=p.z,d=on.Side(x,y,z); x-=on.nx*d; y-=on.ny*d; z-=on.nz*d;
        bool inside=on.Holds(x,y,z); if(!inside&&!on.Pull(ref x,ref y,ref z,.32)) return false; lost=!inside;
        p=V(x,y,z);
        if(relief==null) return true;
        double t=relief(x+n.x*.16,y+n.y*.16,z+n.z*.16,-n.x,-n.y,-n.z,.30,0,felt); if(t<0) return false;
        p+=n*(.16f-(float)t); normal=V(felt[0],felt[1],felt[2]); if(Vector3.Dot(normal,n)<.25f) { normal=n; lost=true; } return true;
    }
    void Build(Spot s,Bloom b,Probe probe,Vector3 eye)
    {
        dice=(uint)(b.seed*2654435761L+77); on=b.on; relief=probe; c=V(b.x,b.y,b.z); n=V(b.nx,b.ny,b.nz);
        s.root.transform.position=c; float size=(float)b.size;
        bool wall=Abs(n.y)<.6f, roof=n.y<-.6f;
        // The strongest vein looks to the place it has come from.
        var way=V(b.lx,b.ly,b.lz); way-=n*Vector3.Dot(way,n); if(way.sqrMagnitude<.02f) { way=wall?Vector3.up:Vector3.forward; way=Quaternion.AngleAxis(Any(-180,180),n)*Vector3.ProjectOnPlane(way,n); }
        front=way.normalized; right=Vector3.Cross(front,n).normalized;
        Begin();
        int look=b.seed%4; float u0=look%2*.5f,v0=look/2*.5f;
        for(int i=0;i<=Cells;i++) for(int j=0;j<=Cells;j++)
        {
            float u=i*2f/Cells-1,v=j*2f/Cells-1; bool ok=Lay(u*size,v*size,out var p,out var normal); if(!ok) p=c+right*u*size+front*v*size;
            // Where the surface ends, the piece ends too: the place in the picture follows the point.
            var d=p-c; float U=Vector3.Dot(d,right)/size,W=Vector3.Dot(d,front)/size;
            Vertex(p+normal*.004f,normal,right,new Vector2(u0+.5f*Clamp01(U*.5f+.5f),v0+.5f*Clamp01(.5f-W*.5f)),Vector2.zero,new Color32(255,255,255,(byte)(ok&&!lost?255:0)));
        }
        for(int i=0;i<Cells;i++) for(int j=0;j<Cells;j++)
        {
            int k=i*(Cells+1)+j; if(paint[k].a==0&&paint[k+1].a==0&&paint[k+Cells+1].a==0&&paint[k+Cells+2].a==0) continue;
            tri.Add(k); tri.Add(k+1); tri.Add(k+Cells+2); tri.Add(k); tri.Add(k+Cells+2); tri.Add(k+Cells+1);
        }
        bool nest=b.root!=null&&!b.root.focus;
        if(!b.trace&&(nest||b.seed%3==0)) Webs(size*.62f);
        if(!b.trace&&!roof) for(int i=0;i<2;i++) Mist(Any(-.3f,.3f)*size,Any(-.3f,.3f)*size);
        End(s.flat);
        Begin(); s.bare=b.trace;
        if(!b.trace) Lumps(b,size,wall,roof,nest);
        End(s.solid); faces=tri.Count/3;
    }
    void Begin() { at.Clear(); up.Clear(); side.Clear(); root.Clear(); uv.Clear(); kind.Clear(); paint.Clear(); tri.Clear(); }
    void Vertex(Vector3 p,Vector3 normal,Vector3 along,Vector2 t,Vector2 k,Color32 color) { at.Add(p-c); up.Add(normal); side.Add(new Vector4(along.x,along.y,along.z,1)); uv.Add(t); kind.Add(k); paint.Add(color); }
    void End(Mesh m)
    {
        m.Clear(); if(tri.Count==0) return;
        m.SetVertices(at); m.SetNormals(up); m.SetUVs(0,uv); m.SetColors(paint);
        if(root.Count>0) m.SetUVs(1,root); else { m.SetTangents(side); m.SetUVs(1,kind); }
        m.SetTriangles(tri,0); m.bounds=new Bounds(Vector3.zero,Vector3.one*2.6f);
    }
    void Strand(Vector3 a,Vector3 b,float wide,float when,byte alpha)
    {
        var s=Vector3.Cross(b-a,n).normalized*wide; int k=at.Count; var q=new Vector2(1,when); var col=new Color32(255,255,255,alpha);
        Vertex(a-s,n,right,Vector2.zero,q,col); Vertex(a+s,n,right,Vector2.zero,q,col); Vertex(b+s,n,right,Vector2.zero,q,col); Vertex(b-s,n,right,Vector2.zero,q,col);
        tri.Add(k); tri.Add(k+1); tri.Add(k+2); tri.Add(k); tri.Add(k+2); tri.Add(k+3);
    }
    // A web over the place: rays that hang between points of the surface, and a torn spiral.
    void Webs(float r)
    {
        const int rays=9; var tip=new Vector3[rays]; var ok=new bool[rays]; var mid=c+n*(.07f+.05f*Any())+right*Any(-.1f,.1f)*r+front*Any(-.1f,.1f)*r;
        for(int i=0;i<rays;i++) { float a=(i+Any(-.25f,.25f))*2*PI/rays,far=r*Any(.75f,1.15f); ok[i]=Lay(Cos(a)*far,Sin(a)*far,out var p,out var q)&&!lost; tip[i]=p+q*.006f; if(ok[i]) Strand(mid,tip[i],.0016f,.62f,235); }
        for(int ring=1;ring<7;ring++) for(int i=0;i<rays;i++)
        {
            int j=(i+1)%rays; if(!ok[i]||!ok[j]||Any()<.16f) continue; float k=ring/7f;
            var a=Vector3.Lerp(mid,tip[i],k); var b=Vector3.Lerp(mid,tip[j],k+.02f); var m=Vector3.Lerp((a+b)*.5f,mid,.10f)-Vector3.up*.006f; Strand(a,m,.0011f,.64f+.03f*ring,190); Strand(m,b,.0011f,.64f+.03f*ring,190);
        }
    }
    void Mist(float u,float v)
    {
        if(!Lay(u,v,out var p,out var q)) return; int k=at.Count; var col=new Color32((byte)(255*Any()),(byte)(255*Any()),0,150);
        foreach(var t in new[]{ new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1) }) Vertex(p+q*.05f,q,right,t,new Vector2(2,.55f),col);
        tri.Add(k); tri.Add(k+1); tri.Add(k+2); tri.Add(k); tri.Add(k+2); tri.Add(k+3);
    }
    static readonly Color32 Flesh=new Color32(74,104,38,0), Moss=new Color32(104,140,44,14), Capsule=new Color32(176,226,64,235), Egg=new Color32(158,206,78,170), Slime=new Color32(128,196,44,90);
    void Lumps(Bloom b,float size,bool wall,bool roof,bool nest)
    {
        // Growths gather around the middle; every third one carries a glowing capsule.
        int many=nest?10:b.root!=null?8:13;
        for(int i=0;i<many;i++)
        {
            float a=Any(0,2*PI),far=(b.root!=null?.28f:.03f)*1+size*.40f*Sqrt(Any())*(.35f+.65f*Any()),r=Lerp(.050f,.016f,Clamp01(far/size*1.7f))*Any(.7f,1.35f)*(roof?.8f:1);
            if(!Lay(Cos(a)*far,Sin(a)*far,out var p,out var q)||lost) continue;
            float when=.34f+.52f*Clamp01(far/size*1.6f)+Any(0,.08f); bool lit=i%3==1;
            Lump(p,q,r,.72f,when,lit?Moss:i%2==0?Flesh:Moss,.22f);
            if(lit) Lump(p+q*r*.42f,q,r*.62f,1,when+.05f,Capsule,.05f);
        }
        // Eggs lie around a nest.
        if(nest) for(int i=0;i<15;i++)
        {
            float a=Any(0,2*PI),far=.19f+.15f*Any(); if(!Lay(Cos(a)*far,Sin(a)*far,out var p,out var q)||lost) continue;
            Lump(p+q*.012f,(q+new Vector3(Any(-.35f,.35f),Any(-.35f,.35f),Any(-.35f,.35f))).normalized,Any(.017f,.028f),1.35f,.30f+.02f*i,Egg,.03f);
        }
        // Slime runs down a wall and hangs from a ceiling.
        if(wall||roof) for(int i=0;i<(roof?9:7);i++)
        {
            float a=Any(0,2*PI),far=size*.5f*Sqrt(Any()); if(!Lay(Cos(a)*far,Sin(a)*far,out var p,out var q)||lost) continue;
            Drip(p+q*.004f,Any(.05f,roof?.24f:.17f),Any(.0028f,.0055f),.42f+.4f*Any());
        }
    }
    // Half a ball on the surface, uneven; high: its height in radii.
    void Lump(Vector3 p,Vector3 normal,float r,float high,float when,Color32 color,float rough)
    {
        const int rings=5,parts=9; var x=Vector3.Cross(normal,Abs(normal.y)<.9f?Vector3.up:Vector3.right).normalized; var z=Vector3.Cross(x,normal); int first=at.Count; float phase=Any(),s1=Any(0,6),s2=Any(0,6); var q=(Vector4)(p-c);
        for(int i=0;i<=rings;i++) for(int j=0;j<=parts;j++)
        {
            float e=i/(float)rings*1.75f,a=j%parts*2*PI/parts,k=1+rough*(.6f*Sin(a*2+s1)*Sin(e*2)+.4f*Sin(a*3+s2+e*3)*Sin(e)); var d=(x*Cos(a)+z*Sin(a))*Sin(e)+normal*Cos(e)*high; var o=((x*Cos(a)+z*Sin(a))*Sin(e)*high+normal*Cos(e)).normalized;
            at.Add(q.xyz()+d*r*k); up.Add(o); uv.Add(new Vector2(when,phase)); root.Add(q); float low=Clamp01(1.25f-e*.5f); paint.Add(new Color32((byte)(color.r*low),(byte)(color.g*low),(byte)(color.b*low),color.a));
        }
        for(int i=0;i<rings;i++) for(int j=0;j<parts;j++) { int k=first+i*(parts+1)+j; tri.Add(k); tri.Add(k+1); tri.Add(k+parts+2); tri.Add(k); tri.Add(k+parts+2); tri.Add(k+parts+1); }
    }
    void Drip(Vector3 p,float far,float r,float when)
    {
        const int rings=7,parts=6; int first=at.Count; float phase=Any(); var q=(Vector4)(p-c); q.w=1;
        for(int i=0;i<=rings;i++) for(int j=0;j<=parts;j++)
        {
            // A thin thread with a heavy drop at its end.
            float t=i/(float)rings,a=j%parts*2*PI/parts,w=r*(i==rings?.05f:t>.7f?Lerp(.8f,1.9f,Sin((t-.7f)/.3f*PI)):Lerp(1.7f,.55f,t/.7f)); var d=new Vector3(Cos(a),0,Sin(a));
            at.Add(q.xyz()+d*w+Vector3.down*(far*t)); up.Add(d); uv.Add(new Vector2(when,phase)); root.Add(q); paint.Add(Slime);
        }
        for(int i=0;i<rings;i++) for(int j=0;j<parts;j++) { int k=first+i*(parts+1)+j; tri.Add(k); tri.Add(k+1); tri.Add(k+parts+2); tri.Add(k); tri.Add(k+parts+2); tri.Add(k+parts+1); }
    }
    void OnDestroy()
    {
        foreach(var s in spots) { if(s.flat) Destroy(s.flat); if(s.solid) Destroy(s.solid); } foreach(var s in pool) { if(s.flat) Destroy(s.flat); if(s.solid) Destroy(s.solid); }
        if(veins) Destroy(veins); if(lumps) Destroy(lumps);
    }
}
static class Four { public static Vector3 xyz(this Vector4 v) => new Vector3(v.x,v.y,v.z); }
