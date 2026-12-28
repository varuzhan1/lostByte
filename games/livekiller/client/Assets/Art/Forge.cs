using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Model space is millimetres. Each moving assembly uses one indexed mesh.
// Vertex alpha encodes the finish: fabric, coated alloy, polished metal, luminous.
public static class Forge
{
    static readonly Color32 Dark = new Color32(22,30,46,94), Steel = new Color32(81,99,120,153),
        Ivory = new Color32(207,221,226,88), Rubber = new Color32(28,36,50,12),
        Amber = new Color32(255,122,42,100), Black = new Color32(8,13,20,80);
    static readonly Color32[] Flux = { Glow(32,227,255), Glow(255,157,23), Glow(190,100,255) };
    static Color32 Glow(byte r, byte g, byte b) => new Color32(r,g,b,255);
    static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
    static Quaternion Q(float x=0,float y=0,float z=0) => Quaternion.Euler(x,y,z);
    static Material surface, additive;
    static Material GetMaterial(ref Material m,string name)
    {
        if (!m) m = new Material(Resources.Load<Shader>(name));
        return m;
    }

    sealed class Shell
    {
        readonly List<Vector3> p = new List<Vector3>();
        readonly List<int> t = new List<int>();
        readonly List<Color32> c = new List<Color32>();
        void Triangle(int a,int b,int d) { t.Add(a);t.Add(b);t.Add(d); }
        void Quad(int a,int b,int d,int e)
        {
            Triangle(a,b,d);
            Triangle(a,d,e);
        }
        public void Pod(Color32 paint,Vector3 at,float w,float h,float length,
            Quaternion rotation,int n=8,float tip=1,float bevel=.13f)
        {
            int first=p.Count;
            float chamfer=Min(Min(w,h),length)*bevel;
            for(int k=0;k<4;k++)
            {
                bool end=k>1;
                float size=end?tip:1;
                float z=(end?1:-1)*(length*.5f-(k==1||k==2?chamfer:0));
                float inset=k==0||k==3?chamfer:0;
                for(int i=0;i<n;i++)
                {
                    float a=(i+.5f)*2*PI/n;
                    float x=Cos(a)/Cos(PI/n), y=Sin(a)/Cos(PI/n);
                    p.Add(at+rotation*V(x*(w*.5f-inset)*size,y*(h*.5f-inset)*size,z));
                    c.Add(paint);
                    if(k==0) continue;
                    int j=first+k*n+i, next=first+k*n+(i+1)%n;
                    Quad(j-n,next-n,next,j);
                }
            }
            for(int i=2;i<n;i++)
            {
                Triangle(first,first+i,first+i-1);
                Triangle(first+3*n,first+3*n+i-1,first+3*n+i);
            }
        }
        public void Link(Color32 color, Vector3 a,Vector3 b,float w,float h,float taper=1,int sides=12)
        {
            Pod(color,(a+b)*.5f,w,h,(b-a).magnitude,Quaternion.FromToRotation(Vector3.forward,b-a),sides,taper);
        }
        public void Arc(Color32 paint,Vector3 at,float radius,float thick,float start=0,float span=360,Quaternion? axis=null)
        {
            Quaternion rot=axis??Quaternion.identity;
            int n=Max(6,CeilToInt(Abs(span)/8));
            int startIndex=p.Count;
            const int sides=8;
            for(int i=0;i<=n;i++)
            {
                float a=(start+span*i/n)*Deg2Rad;
                Vector3 radial=V(Cos(a),Sin(a),0);
                for(int j=0;j<sides;j++)
                {
                    float b=2*PI*j/sides;
                    p.Add(at+rot*(radial*(radius+thick*Cos(b))+Vector3.forward*thick*Sin(b)));
                    c.Add(paint);
                    if(i==0) continue;
                    int s=startIndex+i*sides+j,l=startIndex+i*sides+(j+1)%sides;
                    Quad(s-sides,s,l,l-sides);
                }
            }
        }
        readonly List<Vector3> normals=new List<Vector3>();
        // Machined look: faces that meet at more than about 37 degrees keep a sharp edge, rounder ones stay smooth.
        void Crease()
        {
            int faces=t.Count/3, count=p.Count;
            var face=new Vector3[faces];
            var first=new int[count+1];
            for(int f=0;f<faces;f++)
            {
                face[f]=Vector3.Cross(p[t[f*3+1]]-p[t[f*3]],p[t[f*3+2]]-p[t[f*3]]).normalized;
                for(int k=0;k<3;k++) first[t[f*3+k]+1]++;
            }
            for(int i=0;i<count;i++) first[i+1]+=first[i];
            var corners=new int[t.Count];
            var fill=new int[count];
            for(int k=0;k<t.Count;k++) corners[first[t[k]]+fill[t[k]]++]=k;
            var points=new List<Vector3>(); var paints=new List<Color32>();
            for(int i=0;i<count;i++)
            {
                int start=points.Count;
                for(int a=first[i];a<first[i+1];a++)
                {
                    int corner=corners[a];
                    var own=face[corner/3];
                    var sum=Vector3.zero;
                    for(int b=first[i];b<first[i+1];b++)
                        if(Vector3.Dot(own,face[corners[b]/3])>.8f) sum+=face[corners[b]/3];
                    sum=sum.normalized;
                    int same=start;
                    while(same<points.Count && Vector3.Dot(normals[same],sum)<.999f) same++;
                    if(same==points.Count) { points.Add(p[i]); paints.Add(c[i]); normals.Add(sum); }
                    t[corner]=same;
                }
            }
            p.Clear(); p.AddRange(points);
            c.Clear(); c.AddRange(paints);
        }
        public Transform Bake(Transform parent,string label)
        {
            var mesh=new Mesh { name=label };
            Crease();
            if(p.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p);
            mesh.SetNormals(normals);
            mesh.SetColors(c);
            mesh.SetTriangles(t,0);
            mesh.RecalculateBounds();
            return Attach(parent,mesh);
        }
    }
    static Transform Attach(Transform parent,Mesh mesh)
    {
        var o=Group(parent,mesh.name);
        o.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=o.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=GetMaterial(ref surface,"OrbitAlloy");
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return o;
    }
    static Transform Group(Transform parent,string name)
    {
        Transform tr=new GameObject(name).transform;
        tr.SetParent(parent,false);
        return tr;
    }

    // Drones share immutable meshes. Do not destroy them with individual units.
    static readonly Mesh[] hulls = new Mesh[5], fins = new Mesh[5];
    public static GameObject Drone(int kind)
    {
        var root=Group(null,"Orbit "+kind);
        Transform mesh,wheel;
        if(hulls[kind]&&fins[kind])
        {
            mesh=Attach(root,hulls[kind]);
            wheel=Attach(mesh,fins[kind]);
        }
        else
        {
            BuildDrone(kind,root,out mesh,out wheel);
            hulls[kind]=mesh.GetComponent<MeshFilter>().sharedMesh;
            fins[kind]=wheel.GetComponent<MeshFilter>().sharedMesh;
        }
        mesh.localScale=Vector3.one*.001f;
        wheel.gameObject.AddComponent<OrbitSpin>().speed=kind==0?35:-84;
        return root.gameObject;
    }
    static void BuildDrone(int kind,Transform root,out Transform mesh,out Transform wheel)
    {
        var body=new Shell();
        var vanes=new Shell();
        var light=kind==0?Flux[0]:kind==1?Flux[1]:kind==2?Glow(255,64,89):kind==3?Flux[2]:Glow(255,35,112);
        body.Pod(Dark,V(0,0,32),423,406,295,Q(),12,.77f);
        body.Pod(Steel,V(0,0,-96),360,360,96,Q(),16);
        body.Pod(Black,V(0,0,-147),299,299,88,Q(),24);
        body.Arc(light,V(0,0,-175),143,9);
        body.Pod(light,V(0,0,-190),133,115,60,Q(),16);
        if(kind==0)
        {
            body.Arc(Ivory,Vector3.zero,380,23);
            for(int i=0;i<4;i++)
                vanes.Arc(light,Vector3.zero,465,19,i*90,61);
        }
        else
        {
            int wings=kind==1?2:kind==2?3:kind==3?6:8;
            for(int i=0;i<wings;i++)
            {
                var rot=Q(0,0,360f*i/wings);
                body.Pod(kind==4?Amber:Ivory,rot*V(189,0,-43),97,142,215,rot,8,.72f);
                body.Link(Steel,rot*V(144,0,0),rot*V(379,0,38),82,61);
                body.Pod(Dark,rot*V(359,0,35),163,182,180,rot,12);
                body.Arc(light,rot*V(359,0,-54),62,12);
                body.Pod(Black,rot*V(359,0,-58),79,79,28,rot,12);
                vanes.Arc(kind==3?light:Steel,Vector3.forward*151,469,18,360f*i/wings,270f/wings);
                vanes.Arc(light,Vector3.forward*141,438,7,360f*i/wings,220f/wings);
            }
        }
        mesh=body.Bake(root,"Hull");
        wheel=vanes.Bake(mesh,"Stabilizer");
    }

    static readonly Color32 Tracer=Glow(255,196,104);
    public static void Shot(Vector3 from,Vector3 to,bool enemy,float intensity,bool hit)
    {
        if(intensity<=0) return;
        var fx=OrbitPulse.Take();
        fx.Launch(from,to,enemy,intensity,hit,enemy?Flux[1]:Tracer,GetMaterial(ref additive,"OrbitGlow"));
    }
}
