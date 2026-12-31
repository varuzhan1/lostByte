using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Builds the flies from their files and starts the effects of shots and hits.
public static partial class Forge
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
    // From 7 on: the three nests, one picture for all of them. FLY-07 is the nest of the builds before 16 and stays for a way back.
    static readonly string[] Models={ "FLY-01","FLY-02","FLY-03","FLY-04","FLY-05","FLY-07","FLY-06","N01","N02","N03" };
    public const int Kinds=22;
    static readonly Material[] skins=new Material[Kinds], films=new Material[Kinds];
    static readonly float[] Detail={ .13f,.045f,.004f };      // the part of the screen height below which the next model is taken; the scale of a device is set in Handset.cs
    public static GameObject Insect(int kind)
    {
        if(kind>=First) return Creature(kind);
        var root=new GameObject("Fly "+kind);
        var fly=root.AddComponent<Fly>();
        fly.kind=kind;
        string path="Insects/"+Models[kind];
        var source=Resources.Load<GameObject>(path);
        if(!source) { Debug.LogError("Insect model is missing: "+Models[kind]); var empty=new GameObject("Body"); empty.transform.SetParent(root.transform,false); fly.Rig(empty.transform); return root; }
        if(!skins[kind])
        {
            string art=path; if(kind>6) art="Insects/Brood";
            var m=skins[kind]=new Material(Resources.Load<Shader>("OrbitInsect"));
            if(kind>6) { m.SetFloat("_Cull",0); m.SetFloat("_Edge",.45f); }      // leaves are thin and seen from both sides
            path=art;
            m.SetTexture("_MainTex",Resources.Load<Texture2D>(path+"_BaseColor"));
            m.SetTexture("_BumpMap",Resources.Load<Texture2D>(path+"_Normal"));
            m.SetTexture("_Mask",Resources.Load<Texture2D>(path+"_Mask"));
            var f=films[kind]=new Material(Resources.Load<Shader>("OrbitWing"));
            if(kind!=5&&kind<7) f.SetTexture("_MainTex",Resources.Load<Texture2D>("Insects/Wing_"+(kind==0?"House":Models[kind].Substring(4))));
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
        group.fadeMode=LODFadeMode.CrossFade; group.animateCrossFading=true;      // a change of the model is spread over half a second
        var lods=new LOD[3];
        for(int i=0;i<3;i++) lods[i]=new LOD(Detail[i],levels[i].ToArray());
        group.SetLODs(lods); group.localReferencePoint=Vector3.zero; group.size=1;
        return root;
    }

    static Material lacquer;
    static readonly Mesh[] shapes=new Mesh[Boxed+3];
    const int Boxed=9;      // from here on: the medkit, the cake, its stand
    static GameObject Part(string name,int shape,Transform parent)
    {
        if(!shapes[shape]) shapes[shape]=shape==Boxed?Medkit():shape>Boxed?Table(shape-Boxed-1):Growth(shape);
        var o=new GameObject(name);
        o.transform.SetParent(parent,false);
        o.AddComponent<MeshFilter>().sharedMesh=shapes[shape];
        var r=o.AddComponent<MeshRenderer>();
        r.sharedMaterial=GetMaterial(ref lacquer,"OrbitAlloy");
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false;
        return o;
    }
    public static GameObject Sign(int mood,Transform body) => Part("Sign "+mood,mood,body);
    // Clay and a soft shadow on the surface around a nest, in lengths of the nest; the surface lies .2 below its middle.
    static readonly Mesh[] clays=new Mesh[2];
    static Material shade;
    public static Material Shade()
    {
        if(!shade) { GetMaterial(ref shade,"OrbitVeil"); shade.SetFloat("_Wet",0); shade.SetFloat("_Core",.30f); }
        return shade;
    }
    public static GameObject Patch(Transform nest,bool damp)
    {
        var clay=clays[damp?1:0];
        if(!clay)
        {
            var v=new List<Vector3>(); var uv=new List<Vector2>(); var c=new List<Color32>(); var t=new List<int>();
            void Spot(float x,float z,float r,float y,Color32 color)
            {
                int k=v.Count; for(int i=0;i<4;i++) { float a=i==0||i==3?-1:1,b=i<2?-1:1; v.Add(new Vector3(x+a*r,y,z+b*r)); uv.Add(new Vector2(a,b)); c.Add(color); }
                t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            Spot(.03f,-.06f,damp?.92f:.80f,-.196f,new Color32(20,16,12,(byte)(damp?170:96)));
            // The damp of a rotten heap has gone into the surface: dark soft stains without a hard border.
            if(damp) for(int i=0;i<9;i++) { float a=i*2.4f,r=.44f+.09f*(i%3); Spot(Cos(a)*r,Sin(a)*r,.22f+.05f*(i*7%4),-.195f+i*.0003f,new Color32(52,38,22,120)); }
            else for(int i=0;i<11;i++) { float a=i*2.4f,r=.46f+.06f*(i%3); Spot(Cos(a)*r,Sin(a)*r,.19f+.04f*(i*7%4),-.192f+i*.0004f,new Color32((byte)(142+i*3),(byte)(116+i*2),88,235)); }
            clay=clays[damp?1:0]=new Mesh { name="Patch" }; clay.SetVertices(v); clay.SetUVs(0,uv); clay.SetColors(c); clay.SetTriangles(t,0); clay.RecalculateBounds();
        }
        var o=new GameObject("Sign patch"); o.transform.SetParent(nest,false);
        o.AddComponent<MeshFilter>().sharedMesh=clay; var view=o.AddComponent<MeshRenderer>(); view.sharedMaterial=damp?Shade():GetMaterial(ref veil,"OrbitVeil");
        view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; view.receiveShadows=false; return o;
    }
    public static GameObject Spit() => Part("Spit",0,null);
    public static GameObject Kit() => Part("Medkit",Boxed,null);
    public static GameObject Cake() { var o=Part("Cake",Boxed+1,null); Part("Stand",Boxed+2,o.transform); return o; }
    // A cake of two layers with cream and berries, 13 cm high; a round table under it, one metre high here and as high as needed in the game.
    static Mesh Table(int what)
    {
        var v=new List<Vector3>(); var n=new List<Vector3>(); var c=new List<Color32>(); var t=new List<int>();
        void Drum(float x,float z,float low,float high,float r,Color32 side,Color32 top)
        {
            const int A=20;
            for(int i=0;i<A;i++)
            {
                float a=2*PI*i/A,b=2*PI*(i+1)/A; var p=new Vector3(Cos(a),0,Sin(a)); var q=new Vector3(Cos(b),0,Sin(b)); var at=new Vector3(x,0,z); int k=v.Count;
                foreach(var w in new[]{ p,q }) foreach(float y in new[]{ low,high }) { v.Add(at+w*r+Vector3.up*y); n.Add(w); c.Add(side); }
                t.AddRange(new[]{ k,k+1,k+2,k+1,k+3,k+2 }); k=v.Count;
                v.Add(at+Vector3.up*high); v.Add(at+p*r+Vector3.up*high); v.Add(at+q*r+Vector3.up*high); for(int j=0;j<3;j++) { n.Add(Vector3.up); c.Add(top); } t.AddRange(new[]{ k,k+1,k+2 });
            }
        }
        var cream=new Color32(246,232,206,110); var sponge=new Color32(150,88,44,60); var berry=new Color32(176,24,40,170); var plate=new Color32(226,226,222,190); var wood=new Color32(98,62,36,120);
        if(what==0)
        {
            Drum(0,0,0,.008f,.15f,plate,plate); Drum(0,0,.008f,.040f,.12f,sponge,cream); Drum(0,0,.040f,.050f,.123f,cream,cream); Drum(0,0,.050f,.082f,.118f,sponge,cream); Drum(0,0,.082f,.100f,.123f,cream,cream);
            for(int i=0;i<9;i++) { float a=2*PI*i/9; Drum(Cos(a)*.092f,Sin(a)*.092f,.100f,.122f,.016f,berry,berry); } Drum(0,0,.100f,.130f,.022f,berry,berry);
        }
        else { Drum(0,0,-.03f,0,.20f,wood,wood); Drum(0,0,-.98f,-.03f,.022f,wood,wood); Drum(0,0,-1f,-.975f,.13f,wood,wood); }
        return Finish(v,n,c,t);
    }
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
        void Spine(Vector3 at,Vector3 tip,float r,Color32 root,Color32 end)
        {
            const int A=6; var axis=(tip-at).normalized; var x=Vector3.Cross(axis,Abs(axis.z)>.9f?Vector3.up:Vector3.forward).normalized; var y=Vector3.Cross(axis,x);
            for(int i=0;i<A;i++)
            {
                float a=2*PI*i/A, b=2*PI*(i+1)/A; var p=x*Cos(a)+y*Sin(a); var q=x*Cos(b)+y*Sin(b); int k=v.Count;
                v.Add(at+p*r); v.Add(at+q*r); v.Add(tip); var side=(p+q).normalized; n.Add(p); n.Add(q); n.Add(side);
                c.Add(root); c.Add(root); c.Add(end); t.AddRange(new[]{ k,k+2,k+1 });
            }
        }
        // A plate of a shell: the upper half of a flattened ball, open below.
        void Shield(Vector3 at,Vector3 half,Color32 low,Color32 high)
        {
            const int A=12,B=4; int first=v.Count;
            for(int j=0;j<=B;j++) for(int i=0;i<=A;i++)
            {
                float p=PI*.5f*j/B, a=2*PI*i/A; var d=new Vector3(Sin(p)*Cos(a),Cos(p),Sin(p)*Sin(a));
                v.Add(at+Vector3.Scale(d,half)); n.Add(new Vector3(d.x/half.x,d.y/half.y,d.z/half.z).normalized); c.Add(Color.Lerp(low,high,d.y));
            }
            for(int j=0;j<B;j++) for(int i=0;i<A;i++) { int k=first+j*(A+1)+i; t.AddRange(new[]{ k,k+1,k+A+1, k+1,k+A+2,k+A+1 }); }
        }
        var steel=new Color32(120,130,142,230); var edge=new Color32(48,54,62,200);
        if(mood==0)      // a spit: a drop with a tail of smaller ones, its front is at z>0
        {
            var low=new Color32(60,96,10,200); var high=new Color32(196,240,70,235);
            Ball(new Vector3(0,0,.12f),.5f,low,high); Ball(new Vector3(.10f,.08f,-.42f),.27f,low,high); Ball(new Vector3(-.09f,-.05f,-.74f),.16f,low,high);
        }
        else if(mood==3) // golden: two feathered antennae like those of a moth and a low gilded crest along the chest
        {
            var root=new Color32(150,92,10,220); var gold=new Color32(255,214,90,240);
            foreach(float x in new[]{ -1f,1f })
            {
                Vector3 On(float k) => new Vector3((.05f+.26f*k)*x,.10f+.30f*k-.12f*k*k,.40f+.20f*k);
                for(int i=0;i<6;i++)
                {
                    var at=On(i/6f); Spine(at,On((i+1.3f)/6f),.016f,root,gold); if(i==0) continue;
                    float l=.105f*Sin((i+.6f)/6.6f*PI); Spine(at,at+new Vector3(.35f*x,.75f,-.55f).normalized*l,.009f,root,gold); Spine(at,at+new Vector3(.55f*x,-.70f,.45f).normalized*l,.009f,root,gold);
                }
            }
            for(int i=0;i<5;i++) { float z=.26f-i*.09f; Spine(new Vector3(0,.13f,z),new Vector3(0,.235f-.012f*i,z-.09f),.030f,root,gold); }
        }
        else if(mood==4) // armoured: three overlapping plates
        { Shield(new Vector3(0,.05f,.17f),new Vector3(.21f,.20f,.17f),edge,steel); Shield(new Vector3(0,.04f,-.08f),new Vector3(.23f,.22f,.20f),edge,steel); Shield(new Vector3(0,.02f,-.34f),new Vector3(.19f,.18f,.20f),edge,steel); }
        else if(mood==5) // medic: two rows of shining sacs with healing honey along the back and a long bent proboscis
        {
            var deep=new Color32(16,92,60,170); var honey=new Color32(150,255,190,235);
            for(int i=0;i<4;i++) foreach(float x in new[]{ -1f,1f }) Ball(new Vector3((.075f+.012f*Sin(i*1.4f))*x,.155f-.018f*i,.10f-i*.135f),.074f-.006f*i,deep,honey);
            Spine(new Vector3(0,-.05f,.42f),new Vector3(0,-.17f,.58f),.022f,deep,honey); Spine(new Vector3(0,-.145f,.55f),new Vector3(0,-.38f,.60f),.015f,deep,honey);
        }
        else if(mood==6) // ghost: long pale threads behind the body
            for(int i=0;i<7;i++) { float x=(i-3)*.05f; Spine(new Vector3(x,.06f-.02f*(i%2),-.32f),new Vector3(x*2.6f,.12f*Sin(i*1.9f),-.92f-.10f*(i%3)),.022f,new Color32(120,160,200,90),new Color32(226,242,255,60)); }
        else if(mood==7) // diver: a lance in front, two fins behind
        {
            Spine(new Vector3(0,0,.34f),new Vector3(0,-.03f,1.02f),.055f,new Color32(70,10,8,200),new Color32(255,70,30,230));
            foreach(float x in new[]{ -1f,1f }) { Spine(new Vector3(.08f*x,.10f,-.20f),new Vector3(.36f*x,.30f,-.62f),.05f,new Color32(70,10,8,170),new Color32(230,60,30,190)); Spine(new Vector3(.08f*x,0,-.25f),new Vector3(.30f*x,-.16f,-.66f),.045f,new Color32(70,10,8,170),new Color32(230,60,30,190)); }
        }
        else if(mood==1||mood==8) for(int i=0;i<6;i++) { float z=.30f-i*.13f; Spine(new Vector3((i%2*2-1)*.03f,.10f,z),new Vector3((i%2*2-1)*.11f,.40f-.03f*i,z-.13f),.035f,new Color32(46,14,8,150),mood==8?new Color32(190,90,255,190):new Color32(255,96,30,170)); }
        if(mood==2||mood==8)
        {
            var at=new[]{ new Vector4(0,.17f,-.20f,.12f),new Vector4(.11f,.12f,-.34f,.09f),new Vector4(-.12f,.12f,-.30f,.10f),new Vector4(.10f,.16f,-.04f,.075f),new Vector4(-.09f,.18f,.02f,.085f),new Vector4(.02f,.15f,-.46f,.08f),new Vector4(.03f,.20f,.13f,.055f) };
            foreach(var b in at) Ball(new Vector3(b.x,b.y,b.z),b.w,mood==8?new Color32(50,20,70,120):new Color32(92,74,30,110),mood==8?new Color32(150,240,90,190):new Color32(226,226,120,150));
        }
        if(mood==8) foreach(float x in new[]{ -1f,1f }) for(int i=0;i<3;i++) Spine(new Vector3(.10f*x,.06f,.26f-.22f*i),new Vector3((.44f-.04f*i)*x,.26f,.44f-.34f*i),.045f,new Color32(40,14,52,170),new Color32(190,90,255,200));
        return Finish(v,n,c,t);
    }
    // A white case with a green cross (the red one is a protected emblem) on the lid and on the front.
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
        var white=new Color32(236,232,222,120); var red=new Color32(24,140,74,110); var dark=new Color32(70,66,60,150);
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
    public static void Bleed(Vector3 at,Vector3 view,float size,bool kill,float intensity,bool sick=false)
    {
        if(intensity<=0) return;
        Blood.Take().Launch(at,view.normalized,size,kill,intensity,GetMaterial(ref veil,"OrbitVeil"),sick);
    }
}
