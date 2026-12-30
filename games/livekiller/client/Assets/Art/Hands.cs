#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

// The hands of the player: bare, in olive or in black gloves. One light mesh and an own skeleton for all the weapons.
// The clips of the weapons move the old bones; these joints turn with them from the grip that was fitted to every weapon,
// so a finger never comes apart. The pistol has its own shot and reload. Files: Resources/Weapons/Hands, axes: right, up, forward, metres.
public sealed class Hands : MonoBehaviour
{
    public const string Folder="Weapons/Hands/";
    const int Bones=17, Pistol=1;      // weapons have the numbers of their files: 0 is the swatter, 1 the pistol
    static readonly string[] Names={ "forearm","hand","thumb_1","thumb_2","thumb_3","index_1","index_2","index_3","middle_1","middle_2","middle_3","ring_1","ring_2","ring_3","pinky_1","pinky_2","pinky_3" };
    static readonly string[] Parts={ "weapon","mag","slide","trigger" };
    struct Joint { public Vector3 at; public Quaternion turn; }
    sealed class Clip { public int frames; public Vector3[] wrist, part; public Quaternion[] turn, partTurn; public float[] open; }

    // ---------- the files ----------
    static Joint[][][] grips;      // weapon, side, joint; no side: the weapon is held with one hand
    static Clip shot, change;
    static bool Read()
    {
        if(grips!=null) return grips.Length>0;
        grips=new Joint[0][][];
        var file=Resources.Load<TextAsset>(Folder+"Grips");
        if(!file) return false;
        var r=new Data(file.bytes);
        var all=new Joint[r.Int()][][];
        for(int w=0;w<all.Length;w++)
        {
            all[w]=new Joint[2][];
            for(int s=0;s<2;s++) if(r.Int()==1)
            {
                all[w][s]=new Joint[Bones];
                for(int i=0;i<Bones;i++) all[w][s][i]=new Joint { at=r.Point(), turn=r.Turn() };
            }
        }
        shot=ReadClip(r); change=ReadClip(r);
        Resources.UnloadAsset(file);
        grips=all;
        return true;
    }
    static Clip ReadClip(Data r)
    {
        int n=r.Int();
        var c=new Clip { frames=n, wrist=new Vector3[n*2], turn=new Quaternion[n*2*Bones], part=new Vector3[n*Parts.Length], partTurn=new Quaternion[n*Parts.Length], open=new float[n] };
        for(int f=0;f<n;f++)
        {
            for(int s=0;s<2;s++) { c.wrist[f*2+s]=r.Point(); for(int i=0;i<Bones;i++) c.turn[(f*2+s)*Bones+i]=r.Turn(); }
            for(int p=0;p<Parts.Length;p++) { c.part[f*Parts.Length+p]=r.Point(); c.partTurn[f*Parts.Length+p]=r.Turn(); }
            c.open[f]=r.Float();
        }
        return c;
    }
    sealed class Data
    {
        readonly byte[] b; int at;
        public Data(byte[] bytes) { b=bytes; }
        public int Int() { at+=4; return BitConverter.ToInt32(b,at-4); }
        public float Float() { at+=4; return BitConverter.ToSingle(b,at-4); }
        public Vector3 Point() => new Vector3(Float(),Float(),Float());
        public Quaternion Turn() => new Quaternion(Float(),Float(),Float(),Float());
        public float[] Floats(int n) { var a=new float[n]; Buffer.BlockCopy(b,at,a,0,n*4); at+=n*4; return a; }
        public byte[] Bytes(int n) { var a=new byte[n]; Buffer.BlockCopy(b,at,a,0,n); at+=n; return a; }
        public ushort[] Shorts(int n) { var a=new ushort[n]; Buffer.BlockCopy(b,at,a,0,n*2); at+=n*2; return a; }
    }

    // ---------- the look: one variant is in memory ----------
    static readonly string[] Variants={ "Bare","Olive","Black" };
    static int worn=-1, wanted;
    static readonly Mesh[] shapes=new Mesh[2];                 // both hands; the right one alone
    static readonly Material[][] looks=new Material[2][];
    static Material skin, cloth, sleeve, hair;
    static readonly List<Hands> all=new List<Hands>();
    static readonly string[] Maps={ "_BaseColor","_Normal","_Mask" }, Slots={ "_MainTex","_BumpMap","_Mask" };
    // 0 bare, 1 olive, 2 black. Everything that is shown changes at once.
    public static void Wear(int variant)
    {
        wanted=Mathf.Clamp(variant,0,Variants.Length-1);
        if(wanted==worn||worn<0) return;
        Drop();
        if(!Load()) return;
        foreach(var h in all) h.Dress();
    }
    public static int Worn => worn;
    static bool Load()
    {
        if(worn>=0) return true;
        var file=Resources.Load<TextAsset>(Folder+Variants[wanted]);
        if(!file||!Read()) return false;
        worn=wanted;
        Build(new Data(file.bytes));
        Resources.UnloadAsset(file);
        if(!skin)
        {
            skin=Paint(0,"Bare"); sleeve=new Material(Resources.Load<Shader>("HandSurface")) { name="Sleeve" }; sleeve.SetFloat("_Kind",2);
            hair=new Material(Resources.Load<Shader>("HandHair")) { name="Hair" };
        }
        if(worn>0) cloth=Paint(1,Variants[worn]);
        for(int one=0;one<2;one++) looks[one]=worn>0?new[]{ skin,cloth,sleeve,hair }:new[]{ skin,sleeve,hair };
        return true;
    }
    static Material Paint(int kind,string name)
    {
        var m=new Material(Resources.Load<Shader>("HandSurface")) { name=name };
        for(int i=0;i<Maps.Length;i++) m.SetTexture(Slots[i],Resources.Load<Texture2D>(Folder+name+Maps[i]));
        m.SetFloat("_Kind",kind);
        return m;
    }
    static void Drop()
    {
        for(int i=0;i<2;i++) { if(shapes[i]) Destroy(shapes[i]); shapes[i]=null; }
        if(cloth) { foreach(var slot in Slots) { var t=cloth.GetTexture(slot); if(t) Resources.UnloadAsset(t); } Destroy(cloth); cloth=null; }
        worn=-1;
    }
    static T[] Pack<T>(float[] a,int from,int count,Func<int,T> make) { var r=new T[count]; for(int i=0;i<count;i++) r[i]=make(from+i); return r; }
    static void Build(Data r)
    {
        int n=r.Int(), right=r.Int();
        float[] p=r.Floats(n*3), d=r.Floats(n*3), t=r.Floats(n*4), uv=r.Floats(n*2);
        byte[] c=r.Bytes(n*4), k=r.Bytes(n*4);
        float[] w=r.Floats(n*4), move=r.Floats(n*3), lean=r.Floats(n*3);
        var lists=new ushort[4,2][];
        for(int sub=0;sub<4;sub++) for(int s=0;s<2;s++) lists[sub,s]=r.Shorts(r.Int());
        for(int one=0;one<2;one++)
        {
            int count=one==1?right:n;
            var m=new Mesh { name="Hands "+Variants[worn] };
            m.vertices=Pack(p,0,count,i=>new Vector3(p[i*3],p[i*3+1],p[i*3+2]));
            m.normals=Pack(d,0,count,i=>new Vector3(d[i*3],d[i*3+1],d[i*3+2]));
            m.tangents=Pack(t,0,count,i=>new Vector4(t[i*4],t[i*4+1],t[i*4+2],t[i*4+3]));
            m.uv=Pack(uv,0,count,i=>new Vector2(uv[i*2],uv[i*2+1]));
            m.colors32=Pack(uv,0,count,i=>new Color32(c[i*4],c[i*4+1],c[i*4+2],(byte)(c[i*4+3]*255)));
            m.boneWeights=Pack(w,0,count,i=>new BoneWeight { boneIndex0=k[i*4],boneIndex1=k[i*4+1],boneIndex2=k[i*4+2],boneIndex3=k[i*4+3],weight0=w[i*4],weight1=w[i*4+1],weight2=w[i*4+2],weight3=w[i*4+3] });
            var bind=new Matrix4x4[(one==1?1:2)*Bones];
            for(int i=0;i<bind.Length;i++) { var j=grips[Pistol][i/Bones][i%Bones]; bind[i]=Matrix4x4.TRS(j.at,j.turn,Vector3.one).inverse; }
            m.bindposes=bind;
            var used=new List<int[]>();
            for(int sub=0;sub<4;sub++)
            {
                if(sub==1&&worn==0) continue;
                var list=new List<int>();
                for(int s=0;s<(one==1?1:2);s++) foreach(var i in lists[sub,s]) list.Add(i);
                used.Add(list.ToArray());
            }
            m.subMeshCount=used.Count;
            for(int i=0;i<used.Count;i++) m.SetTriangles(used[i],i,false);
            // A hand away from the pistol: without the dents of that grip. Shape 0 is the right hand, 1 the left.
            for(int side=0;side<(one==1?1:2);side++)
            {
                var dp=new Vector3[count]; var dn=new Vector3[count];
                for(int i=side==0?0:right;i<(side==0?right:n);i++) { dp[i]=new Vector3(move[i*3],move[i*3+1],move[i*3+2]); dn[i]=new Vector3(lean[i*3],lean[i*3+1],lean[i*3+2]); }
                m.AddBlendShapeFrame(side==0?"Open right":"Open left",100,dp,dn,null);
            }
            m.bounds=new Bounds(Vector3.zero,Vector3.one*2);
#if !UNITY_EDITOR
            m.UploadMeshData(true);
#endif
            shapes[one]=m;
        }
    }

    // ---------- one weapon ----------
    int weapon, sides;
    Transform home;                                            // the rig: right, up, forward
    Vector3 middle;                                            // the weapon of the grip in the rig
    readonly Transform[] old=new Transform[2*Bones], joint=new Transform[2*Bones], part=new Transform[Parts.Length];
    readonly Quaternion[] keep=new Quaternion[2*Bones];
    readonly Vector3[] hold=new Vector3[2];
    readonly Joint[] partRest=new Joint[Parts.Length], raw=new Joint[Parts.Length], written=new Joint[Parts.Length];
    SkinnedMeshRenderer face;
    Clip clip; float time, speed, fade, blend;                 // blend: how much of the clip is seen
    readonly Joint[] from=new Joint[2*Bones+Parts.Length], shown=new Joint[2*Bones+Parts.Length];

    // Called in the first pose of Idle. Null when the files are not there: the hands of the model stay.
    public static Hands Make(Transform rig,Transform body,int item,int layer)
    {
        int weapon=item==Rift.Emitter.Swatter?0:item+1;
        if(!Read()||weapon>=grips.Length||grips[weapon][0]==null||!Load()) return null;
        var bones=new Dictionary<string,Transform>();
        foreach(var t in body.GetComponentsInChildren<Transform>(true)) bones[t.name]=t;
        int sides=grips[weapon][1]!=null?2:1;
        if(!bones.ContainsKey("weapon")) return null;
        for(int s=0;s<sides;s++) foreach(var name in Names) if(!bones.ContainsKey(name+(s==0?"_R":"_L"))) return null;
        var o=new GameObject("LK_Hands") { layer=layer };
        o.transform.SetParent(body,false);
        var size=body.lossyScale; o.transform.localScale=new Vector3(1/size.x,1/size.y,1/size.z);
        var h=o.AddComponent<Hands>();
        h.weapon=weapon; h.sides=sides; h.home=rig; h.middle=rig.InverseTransformPoint(bones["weapon"].position);
        for(int s=0;s<sides;s++)
        {
            var grip=grips[weapon][s];
            for(int i=0;i<Bones;i++)
            {
                int n=s*Bones+i;
                h.old[n]=bones[Names[i]+(s==0?"_R":"_L")];
                var j=new GameObject(Names[i]+"_new"+(s==0?"_R":"_L")).transform;
                j.SetParent(i<2?o.transform:i%3==2?h.joint[s*Bones+1]:h.joint[n-1],false);
                j.SetPositionAndRotation(h.Place(grip[i].at),rig.rotation*grip[i].turn);
                h.joint[n]=j;
                h.keep[n]=Quaternion.Inverse(h.old[n].rotation)*j.rotation;
            }
            h.hold[s]=h.old[s*Bones+1].InverseTransformPoint(h.joint[s*Bones+1].position);
        }
        if(weapon==Pistol) for(int i=0;i<Parts.Length;i++) if(bones.TryGetValue(Parts[i],out var t))
        {
            h.part[i]=t; h.partRest[i]=new Joint { at=rig.InverseTransformPoint(t.position)-h.middle, turn=Quaternion.Inverse(rig.rotation)*t.rotation };
        }
        h.face=o.AddComponent<SkinnedMeshRenderer>();
        h.face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        h.face.receiveShadows=false;
        h.face.quality=SkinQuality.Bone4;
        h.face.updateWhenOffscreen=true;
        h.Dress();
        all.Add(h);
        return h;
    }
    Vector3 Place(Vector3 at) => home.TransformPoint(middle+at);
    void Dress()
    {
        var used=new Transform[sides*Bones]; Array.Copy(joint,used,used.Length);
        face.bones=used; face.rootBone=joint[1];
        face.sharedMesh=shapes[2-sides]; face.sharedMaterials=looks[2-sides];
        for(int s=0;s<sides;s++) face.SetBlendShapeWeight(s,weapon==Pistol?0:100);
    }
    void OnDestroy() { all.Remove(this); }
    // The last rig is gone: nothing stays behind.
    public static void Release()
    {
        Drop(); if(skin) Destroy(skin); if(sleeve) Destroy(sleeve); if(hair) Destroy(hair); skin=sleeve=hair=null;
    }

    // ---------- the own clips of the pistol ----------
    public bool Own => weapon==Pistol&&shot!=null;
    public bool Playing => clip!=null;
    void Play(Clip c,float seconds,float soft)
    {
        Array.Copy(shown,from,shown.Length);
        clip=c; time=0; speed=1/seconds; fade=soft; blend=1;
    }
    public void Fire() { if(Own) Play(shot,1,.03f); }
    public void Reload(float seconds) { if(Own) Play(change,seconds,.07f); }
    public void Stop() { if(clip==null) return; Array.Copy(shown,from,shown.Length); clip=null; }
    // The frames of the reload at the moments of its sounds: the latch, the magazine comes out, the new one is in, the end.
    static readonly Vector2[] Beat={ new Vector2(0,0), new Vector2(.235f,5), new Vector2(.30f,8), new Vector2(.63f,38), new Vector2(.70f,46), new Vector2(1,67) };
    static float Frame(float t)
    {
        for(int i=1;i<Beat.Length;i++) if(t<=Beat[i].x) return Mathf.Lerp(Beat[i-1].y,Beat[i].y,Mathf.InverseLerp(Beat[i-1].x,Beat[i].x,t));
        return Beat[Beat.Length-1].y;
    }
    static Joint Mix(Joint a,Joint b,float k) => new Joint { at=Vector3.Lerp(a.at,b.at,k), turn=Quaternion.Slerp(a.turn,b.turn,k) };
    Joint Seen(Transform t) => new Joint { at=home.InverseTransformPoint(t.position)-middle, turn=Quaternion.Inverse(home.rotation)*t.rotation };
    void Put(Transform t,Joint j) { t.SetPositionAndRotation(Place(j.at),home.rotation*j.turn); }

    // After the clips of the model and the corrections of the rig have been written.
    public void Follow(float dt)
    {
        int palms=sides*Bones; float open=weapon==Pistol?0:1;
        if(clip!=null)
        {
            time+=dt*speed; fade-=dt;
            if(time>=1) Stop();
        }
        blend=clip!=null?1:Mathf.MoveTowards(blend,0,dt/.12f);
        // The parts of the pistol first: the hands stand on the weapon.
        if(Own) for(int i=0;i<part.Length;i++) if(part[i])
        {
            // A clip that stands still does not write its bones again: what was written here is not taken for its pose.
            var now=new Joint { at=part[i].localPosition, turn=part[i].localRotation };
            if(now.at!=written[i].at||now.turn!=written[i].turn) raw[i]=now;
            part[i].localPosition=raw[i].at; part[i].localRotation=raw[i].turn;
        }
        for(int s=0;s<sides;s++)
        {
            int b=s*Bones; Transform palm=old[b+1];
            shownNow[b+1]=new Joint { at=home.InverseTransformPoint(palm.TransformPoint(hold[s]))-middle, turn=Quaternion.Inverse(home.rotation)*(palm.rotation*keep[b+1]) };
            for(int i=0;i<Bones;i++) if(i!=1) shownNow[b+i]=new Joint { at=shownNow[b+1].at, turn=Quaternion.Inverse(home.rotation)*(old[b+i].rotation*keep[b+i]) };
        }
        if(Own)
        {
            for(int i=0;i<part.Length;i++) if(part[i]) shownNow[palms+i]=Seen(part[i]);
            if(clip!=null) { Sample(); open=lastOpen; }
            else if(blend>0) for(int i=0;i<palms+part.Length;i++) shownNow[i]=Mix(shownNow[i],from[i],blend*blend*(3-2*blend));
            if(clip!=null&&fade>0) { float k=1-Mathf.Clamp01(fade/.07f); for(int i=0;i<palms+part.Length;i++) shownNow[i]=Mix(from[i],shownNow[i],k); }
            Array.Copy(shownNow,shown,shown.Length);
            if(clip==null) open=lastOpen=Mathf.Lerp(0,lastOpen,blend);
            for(int i=0;i<part.Length;i++) if(part[i])
            {
                if(clip!=null||blend>0) Put(part[i],shownNow[palms+i]);
                written[i]=new Joint { at=part[i].localPosition, turn=part[i].localRotation };
            }
            if(face.sharedMesh&&sides==2) face.SetBlendShapeWeight(1,open*100);
        }
        for(int s=0;s<sides;s++)
        {
            int b=s*Bones;
            for(int i=0;i<2;i++) Put(joint[b+i],shownNow[b+i]);
            for(int i=2;i<Bones;i++) joint[b+i].rotation=home.rotation*shownNow[b+i].turn;
        }
        // The shade of the grip belongs to the pistol; other weapons take the shade of a free hand.
        var free=new Vector4(weapon==Pistol?0:1,open);
        skin.SetVector("_Free",free); if(cloth) cloth.SetVector("_Free",free);
    }
    readonly Joint[] shownNow=new Joint[2*Bones+Parts.Length];
    float lastOpen;
    void Sample()
    {
        float at=clip==change?Frame(time):time*(clip.frames-1); int a=Mathf.Min((int)at,clip.frames-1), b=Mathf.Min(a+1,clip.frames-1); float k=at-a;
        for(int s=0;s<2;s++)
        {
            var wrist=Vector3.Lerp(clip.wrist[a*2+s],clip.wrist[b*2+s],k);
            for(int i=0;i<Bones;i++) shownNow[s*Bones+i]=new Joint { at=wrist, turn=Quaternion.Slerp(clip.turn[(a*2+s)*Bones+i],clip.turn[(b*2+s)*Bones+i],k) };
        }
        for(int i=0;i<Parts.Length;i++)
        {
            var move=Vector3.Lerp(clip.part[a*Parts.Length+i],clip.part[b*Parts.Length+i],k); var turn=Quaternion.Slerp(clip.partTurn[a*Parts.Length+i],clip.partTurn[b*Parts.Length+i],k);
            shownNow[2*Bones+i]=new Joint { at=move+turn*partRest[i].at, turn=turn*partRest[i].turn };
        }
        lastOpen=Mathf.Lerp(clip.open[a],clip.open[b],k);
    }
}
#else
// The check without the engine draws the gloves of the models.
public static class Hands { public static void Wear(int variant) { } }
#endif
