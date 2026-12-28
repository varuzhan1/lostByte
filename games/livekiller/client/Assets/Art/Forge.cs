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
