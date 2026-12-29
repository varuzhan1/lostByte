using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Builds the flies from their files and starts the effects of shots and hits.
public static class Forge
{
    static readonly Color32 Ember = Glow(255,157,23), Acid = Glow(166,236,60);
    static Color32 Glow(byte r, byte g, byte b) => new Color32(r,g,b,255);
    static Material additive, veil;
    static Material GetMaterial(ref Material m,string name)
    {
        if (!m) m = new Material(Resources.Load<Shader>(name));
        return m;
    }

    // The flies: Resources/Insects/FLY-0n.fbx, made by assets-source/insects/insects.py. Three levels of detail, one picture for the body and one for the wings.
    static readonly string[] Models={ "FLY-01","FLY-02","FLY-03","FLY-04","FLY-05","FLY-07","FLY-06" };
    static readonly Material[] skins=new Material[7], films=new Material[7];
    static readonly float[] Detail={ .30f,.10f,.004f };      // the part of the screen height below which the next model is taken
    public static GameObject Insect(int kind)
    {
        var root=new GameObject("Fly "+kind);
        var fly=root.AddComponent<Fly>();
        fly.kind=kind;
        string path="Insects/"+Models[kind];
        var source=Resources.Load<GameObject>(path);
        if(!source) { Debug.LogError("Insect model is missing: "+Models[kind]); var empty=new GameObject("Body"); empty.transform.SetParent(root.transform,false); fly.Rig(empty.transform); return root; }
        if(!skins[kind])
        {
            var m=skins[kind]=new Material(Resources.Load<Shader>("OrbitInsect"));
            m.SetTexture("_MainTex",Resources.Load<Texture2D>(path+"_BaseColor"));
            m.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_Normal"));
            m.SetTexture("_Mask",Resources.Load<Texture2D>(path+"_Mask"));
            var f=films[kind]=new Material(Resources.Load<Shader>("OrbitWing"));
            f.SetTexture("_MainTex",Resources.Load<Texture2D>("Insects/Wing"+(kind==2||kind==4?"_Horsefly":kind==6?"_Queen":"")));
        }
        var model=Object.Instantiate(source,root.transform,false);
        fly.Rig(model.transform);
        var levels=new List<Renderer>[]{ new List<Renderer>(),new List<Renderer>(),new List<Renderer>() };
        foreach(var r in model.GetComponentsInChildren<Renderer>(true))
        {
            bool wing=r.name.StartsWith("Wing"), blur=r.name.StartsWith("Blur");
            r.sharedMaterial=wing||blur?films[kind]:skins[kind];
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            if(r is SkinnedMeshRenderer skin) { skin.updateWhenOffscreen=false; skin.quality=wing||blur?SkinQuality.Bone1:SkinQuality.Bone2; skin.localBounds=new Bounds(Vector3.zero,Vector3.one*2.6f); }
            if(blur) fly.blur=r.gameObject;
            if(wing) fly.still=r.gameObject;
            if(wing||blur) foreach(var l in levels) l.Add(r);
            else levels[r.name.EndsWith("2")?2:r.name.EndsWith("1")?1:0].Add(r);
        }
        var group=root.AddComponent<LODGroup>();
        var lods=new LOD[3];
        for(int i=0;i<3;i++) lods[i]=new LOD(Detail[i],levels[i].ToArray());
        group.SetLODs(lods); group.localReferencePoint=Vector3.zero; group.size=1;
        return root;
    }

    static Material lacquer;
    static readonly Mesh[] shapes=new Mesh[4];
    static GameObject Part(string name,int shape,Transform parent)
    {
        if(!shapes[shape]) shapes[shape]=shape==3?Medkit():Growth(shape);
        var o=new GameObject(name);
        o.transform.SetParent(parent,false);
        o.AddComponent<MeshFilter>().sharedMesh=shapes[shape];
        var r=o.AddComponent<MeshRenderer>();
        r.sharedMaterial=GetMaterial(ref lacquer,"OrbitAlloy");
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false;
        return o;
    }
    public static GameObject Sign(int mood,Transform body) => Part(mood==1?"Spines":"Sores",mood,body);
    public static GameObject Kit() => Part("Medkit",3,null);
    // Aggressive: a comb of long spines from the head to the belly. Infected: swollen pale bubbles all over the back.
    static Mesh Growth(int mood)
    {
        var v=new List<Vector3>(); var n=new List<Vector3>(); var c=new List<Color32>(); var t=new List<int>();
        void Ball(Vector3 at,float r,Color32 low,Color32 high)
        {
            const int A=8,B=5; int first=v.Count;
            for(int j=0;j<=B;j++) for(int i=0;i<=A;i++)
            {
                float p=PI*j/B, a=2*PI*i/A; var d=new Vector3(Sin(p)*Cos(a),Cos(p),Sin(p)*Sin(a));
                v.Add(at+d*r); n.Add(d); c.Add(Color.Lerp(low,high,Clamp01(d.y*.7f+.4f)));
            }
            for(int j=0;j<B;j++) for(int i=0;i<A;i++) { int k=first+j*(A+1)+i; t.AddRange(new[]{ k,k+1,k+A+1, k+1,k+A+2,k+A+1 }); }
        }
        void Spine(Vector3 at,Vector3 tip,float r)
        {
            const int A=6; var axis=(tip-at).normalized; var x=Vector3.Cross(axis,Vector3.forward).normalized; var y=Vector3.Cross(axis,x);
            for(int i=0;i<A;i++)
            {
                float a=2*PI*i/A, b=2*PI*(i+1)/A; var p=x*Cos(a)+y*Sin(a); var q=x*Cos(b)+y*Sin(b); int k=v.Count;
                v.Add(at+p*r); v.Add(at+q*r); v.Add(tip); var side=(p+q).normalized; n.Add(p); n.Add(q); n.Add(side);
                c.Add(new Color32(46,14,8,150)); c.Add(new Color32(46,14,8,150)); c.Add(new Color32(255,96,30,170)); t.AddRange(new[]{ k,k+2,k+1 });
            }
        }
        if(mood==1) for(int i=0;i<6;i++) { float z=.30f-i*.13f; Spine(new Vector3((i%2*2-1)*.03f,.10f,z),new Vector3((i%2*2-1)*.11f,.40f-.03f*i,z-.13f),.035f); }
        else
        {
            var at=new[]{ new Vector4(0,.17f,-.20f,.12f),new Vector4(.11f,.12f,-.34f,.09f),new Vector4(-.12f,.12f,-.30f,.10f),new Vector4(.10f,.16f,-.04f,.075f),new Vector4(-.09f,.18f,.02f,.085f),new Vector4(.02f,.15f,-.46f,.08f),new Vector4(.03f,.20f,.13f,.055f) };
            foreach(var b in at) Ball(new Vector3(b.x,b.y,b.z),b.w,new Color32(92,74,30,110),new Color32(226,226,120,150));
        }
        return Finish(v,n,c,t);
    }
    // A white case with a red cross on the lid and on the front.
    static Mesh Medkit()
    {
        var v=new List<Vector3>(); var n=new List<Vector3>(); var c=new List<Color32>(); var t=new List<int>();
        void Box(Vector3 at,Vector3 half,Color32 paint)
        {
            foreach(var d in new[]{ Vector3.right,Vector3.right*-1,Vector3.up,Vector3.down,Vector3.forward,Vector3.forward*-1 })
            {
                var a=Abs(d.y)>.5f?Vector3.forward:Vector3.up; var b=Vector3.Cross(d,a); int k=v.Count;
                foreach(var q in new[]{ d-a-b,d+a-b,d+a+b,d-a+b }) { v.Add(at+Vector3.Scale(q,half)); n.Add(d); c.Add(paint); }
                t.AddRange(new[]{ k,k+1,k+2,k,k+2,k+3 });
            }
        }
        var white=new Color32(236,232,222,120); var red=new Color32(206,34,30,110); var dark=new Color32(70,66,60,150);
        Box(new Vector3(0,.05f,0),new Vector3(.10f,.05f,.07f),white); Box(new Vector3(0,.052f,0),new Vector3(.101f,.004f,.071f),dark); Box(new Vector3(0,.112f,0),new Vector3(.035f,.006f,.010f),dark);
        Box(new Vector3(0,.1005f,0),new Vector3(.034f,.001f,.011f),red); Box(new Vector3(0,.1006f,0),new Vector3(.011f,.001f,.034f),red);
        Box(new Vector3(0,.050f,-.0705f),new Vector3(.034f,.011f,.0015f),red); Box(new Vector3(0,.050f,-.0706f),new Vector3(.011f,.034f,.0015f),red);
        return Finish(v,n,c,t);
    }
    static Mesh Finish(List<Vector3> v,List<Vector3> n,List<Color32> c,List<int> t)
    {
        // Every triangle looks along its normals, whatever order it was written in.
        for(int i=0;i<t.Count;i+=3) if(Vector3.Dot(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]),n[t[i]]+n[t[i+1]]+n[t[i+2]])<0) { int k=t[i+1]; t[i+1]=t[i+2]; t[i+2]=k; }
        var m=new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t,0); m.RecalculateBounds(); return m;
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
