using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Model space is millimetres. Each moving assembly uses one indexed mesh.
// Vertex alpha encodes the finish: fabric, coated alloy, polished metal, luminous.
public static class Forge
{
    static readonly Color32 Hair = new Color32(16,15,18,20), Eye = new Color32(150,22,18,128), Limb = new Color32(30,26,27,60);
    // Thorax and the second colour of the belly: house fly, green bottle, horsefly, bluebottle, the boss.
    static readonly Color32[] Coat = { new Color32(74,76,84,70), new Color32(28,150,72,182), new Color32(128,84,44,64), new Color32(34,78,186,186), new Color32(46,30,34,104), new Color32(126,92,58,20), new Color32(52,24,66,150) };
    static readonly Color32[] Band = { new Color32(150,136,108,60), new Color32(12,82,58,176), new Color32(36,24,20,70), new Color32(14,28,84,180), new Color32(206,84,22,110), new Color32(38,24,18,10), new Color32(255,128,26,90) };
    static readonly Color32 Ember = Glow(255,157,23), Acid = Glow(166,236,60);
    static Color32 Glow(byte r, byte g, byte b) => new Color32(r,g,b,255);
    static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
    static Quaternion Q(float x=0,float y=0,float z=0) => Quaternion.Euler(x,y,z);
    static Material surface, additive, veil;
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
        // An ellipsoid along z; the rings of the second colour make the striped belly.
        public void Ball(Color32 paint,Vector3 at,Vector3 radius,Quaternion rotation,int n=18,int rings=12,Color32? stripe=null)
        {
            int first=p.Count;
            for(int k=1;k<rings;k++)
            {
                float b=PI*k/rings, r=Sin(b);
                for(int i=0;i<n;i++)
                {
                    float a=2*PI*i/n;
                    p.Add(at+rotation*V(Cos(a)*r*radius.x,Sin(a)*r*radius.y,-Cos(b)*radius.z));
                    c.Add(stripe.HasValue&&k%3==0?stripe.Value:paint);
                    if(k==1) continue;
                    int j=first+(k-1)*n+i, next=first+(k-1)*n+(i+1)%n;
                    Quad(j-n,next-n,next,j);
                }
            }
            int front=p.Count;
            p.Add(at+rotation*V(0,0,-radius.z));c.Add(paint);
            p.Add(at+rotation*V(0,0,radius.z));c.Add(paint);
            int last=first+(rings-2)*n;
            for(int i=0;i<n;i++)
            {
                Triangle(front,first+(i+1)%n,first+i);
                Triangle(front+1,last+i,last+(i+1)%n);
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

    // Flies share immutable meshes. Do not destroy them with individual units.
    static readonly Mesh[] hulls = new Mesh[7];
    static Mesh wing;
    public static GameObject Insect(int kind)
    {
        var root=Group(null,"Fly "+kind);
        Transform mesh;
        if(hulls[kind]) mesh=Attach(root,hulls[kind]);
        else
        {
            mesh=kind==5?BuildNest(root):BuildFly(kind,root);
            hulls[kind]=mesh.GetComponent<MeshFilter>().sharedMesh;
        }
        mesh.localScale=Vector3.one*.001f;
        mesh.GetComponent<MeshRenderer>().sharedMaterial=GetMaterial(ref insect,"OrbitInsect");
        var fly=root.gameObject.AddComponent<Fly>();
        fly.kind=kind;fly.body=mesh;
        if(kind!=5){fly.left=Wing(mesh,-1);fly.right=Wing(mesh,1);}
        if(kind==6){fly.plateL=Plate(mesh,-1);fly.plateR=Plate(mesh,1);}
        return root.gameObject;
    }
    // A papery nest: layers, bumps and dark holes. It stands on its surface, y is up from it.
    static Transform BuildNest(Transform root)
    {
        var body=new Shell();
        Color32 paper=Coat[5],dark=Band[5],pale=new Color32(168,132,88,16);
        body.Ball(paper,V(0,60,0),V(330,250,330),Q(),24,14,pale);
        body.Ball(pale,V(0,-150,0),V(390,90,390),Q(),22,8);
        for(int i=0;i<14;i++)
        {
            float a=i*137.5f*Deg2Rad,h=-60+i*22,r=330*Sqrt(Max(.1f,1-(h-60)*(h-60)/62500));
            Vector3 at=V(Cos(a)*r,h,Sin(a)*r);
            body.Ball(i%3==0?pale:paper,at,V(92,78,92),Q(),12,8);
            body.Ball(dark,at+V(Cos(a)*52,8,Sin(a)*52),V(48,44,48),Q(),12,8);
        }
        body.Ball(dark,V(0,300,0),V(90,30,90),Q(),14,6);
        return body.Bake(root,"Nest");
    }
    static readonly Mesh[] plates=new Mesh[2];
    // One half of the shell of the Queen: it turns outwards and shows the bright belly.
    static Transform Plate(Transform body,int side)
    {
        var root=Group(body,side<0?"Left plate":"Right plate");root.localPosition=V(side*60,40,60);
        int k=side<0?0:1;
        if(plates[k])Attach(root,plates[k]);
        else
        {
            var s=new Shell();
            s.Ball(Coat[6],V(side*36,-60,215),V(150,176,262),Q(-7),20,14,new Color32(96,46,118,170));
            for(int i=0;i<4;i++)s.Link(new Color32(214,166,64,190),V(side*120,40,80+i*95),V(side*190,120,120+i*100),34,34,.15f,8);
            plates[k]=s.Bake(root,"Plate").GetComponent<MeshFilter>().sharedMesh;
        }
        foreach(Transform part in root)part.GetComponent<MeshRenderer>().sharedMaterial=GetMaterial(ref insect,"OrbitInsect");
        return root;
    }
    static Material insect;
    static Transform BuildFly(int kind,Transform root)
    {
        var body=new Shell();
        Color32 coat=Coat[kind], band=Band[kind];
        // The head is at -z, towards the player.
        body.Ball(band,V(0,-28,268),V(168,152,238),Q(-7),20,15,coat);
        body.Ball(coat,V(0,8,0),V(158,150,184),Q(),20,12);
        body.Ball(Limb,V(0,-8,-196),V(112,100,74),Q(),16,10);
        for(int s=-1;s<=1;s+=2)
        {
            body.Ball(Eye,V(s*77,20,-222),V(71,90,64),Q(0,s*24,s*-12),18,12);
            body.Link(Limb,V(s*22,34,-258),V(s*40,78,-312),13,13,.4f,6);
            body.Ball(Limb,V(s*98,58,118),V(20,20,28),Q(),8,6);
            for(int i=0;i<3;i++)
            {
                float z=-88+i*88, reach=i==1?1.1f:1;
                Vector3 hip=V(s*84,-104,z), knee=V(s*232*reach,-66,z+(i-1)*96), shin=V(s*286*reach,-236,z+(i-1)*150), foot=V(s*322*reach,-262,z+(i-1)*182);
                body.Link(Limb,hip,knee,34,34,.62f,8);
                body.Link(Limb,knee,shin,22,22,.55f,8);
                body.Link(Limb,shin,foot,13,13,.6f,6);
            }
        }
        body.Link(Limb,V(0,-70,-222),V(0,-154,-262),32,32,.7f,8);
        body.Ball(Limb,V(0,-160,-265),V(29,16,25),Q(),10,6);
        if(kind==6)for(int i=-2;i<=2;i++)body.Link(new Color32(224,176,70,200),V(i*36,70,-205),V(i*62,190-Abs(i)*26,-180),30,30,.12f,8);      // the crown
        // Bristles on the back and the belly
        for(int i=0;i<30;i++)
        {
            float a=(28+124*((i*.618f)%1))*Deg2Rad, z=i<16?-130+17*i:150+20*(i-16);
            float r=(i<16?152:142)*Sqrt(Max(.12f,1-(i<16?z*z/36000:(z-268)*(z-268)/60000)));
            Vector3 dir=V(Cos(a),Sin(a),.55f), from=V(Cos(a)*r,Sin(a)*r+(i<16?6:-24),z);
            body.Link(Hair,from,from+dir*(kind==4?86:60),7,7,.2f,5);
        }
        return body.Bake(root,"Body");
    }
    // One transparent wing with dark veins, 1 mm thick in spirit: a flat fan drawn from both sides.
    static readonly Vector2[] Outline = { new Vector2(0,-16),new Vector2(120,-62),new Vector2(270,-74),new Vector2(400,-38),new Vector2(468,34),new Vector2(452,112),new Vector2(366,172),new Vector2(236,184),new Vector2(112,138),new Vector2(30,62) };
    static Transform Wing(Transform body,int side)
    {
        if(!wing)
        {
            var p=new List<Vector3>();var c=new List<Color32>();var t=new List<int>();
            p.Add(V(230,0,50));c.Add(new Color32(206,220,226,92));
            foreach(var o in Outline) { p.Add(V(o.x,0,o.y));c.Add(p.Count%3==0?new Color32(176,214,232,112):new Color32(222,214,196,104)); }
            for(int i=1;i<=Outline.Length;i++) { t.Add(0);t.Add(i);t.Add(i%Outline.Length+1); }
            var vein=new Color32(46,34,30,210);
            void Line(Vector2 a,Vector2 b,float w)
            {
                Vector2 n=new Vector2(a.y-b.y,b.x-a.x);n*=w/n.magnitude;int k=p.Count;
                foreach(var q in new[]{a-n,a+n,b+n,b-n}) { p.Add(V(q.x,0,q.y));c.Add(vein); }
                t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+3);
            }
            for(int i=0;i<Outline.Length;i++) Line(Outline[i],Outline[(i+1)%Outline.Length],i<4?6:2.4f);
            foreach(int i in new[]{3,4,5,6,7}) Line(new Vector2(14,10),Outline[i],3);
            Line(new Vector2(250,-14),new Vector2(236,96),2.4f);Line(new Vector2(338,12),new Vector2(330,116),2.4f);
            wing=new Mesh { name="Wing" };
            wing.SetVertices(p);wing.SetColors(c);wing.uv=new Vector2[p.Count];wing.SetTriangles(t,0);wing.RecalculateBounds();
        }
        var root=Group(body,side<0?"Left wing":"Right wing");
        root.localPosition=V(side*78,112,-18);
        var o2=Group(root,"Membrane");
        o2.localScale=new Vector3(side,1,1);o2.localRotation=Q(0,side*24,0);
        o2.gameObject.AddComponent<MeshFilter>().sharedMesh=wing;
        var renderer=o2.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=GetMaterial(ref veil,"OrbitVeil");
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    static readonly Color32 Tracer=Glow(255,196,104);
    public static void Shot(Vector3 from,Vector3 to,bool enemy,float intensity,bool hit,bool insect=false)
    {
        if(intensity<=0) return;
        var fx=OrbitPulse.Take();
        fx.Launch(from,to,enemy,intensity,hit,insect?Acid:enemy?Ember:Tracer,GetMaterial(ref additive,"OrbitGlow"));
    }
    // Only flies bleed; a duel between people has no blood. The effects setting at zero turns it off.
    public static void Bleed(Vector3 at,Vector3 view,float size,bool kill,float intensity)
    {
        if(intensity<=0) return;
        Blood.Take().Launch(at,view.normalized,size,kill,intensity,GetMaterial(ref veil,"OrbitVeil"));
    }
}
