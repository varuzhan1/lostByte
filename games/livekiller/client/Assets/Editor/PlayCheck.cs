using System;
using UnityEditor;
using UnityEngine;
[InitializeOnLoad]
public static class PlayCheck {
    const string Key="Arena.Smoke";
    static int frames;
    static bool failed;
    static PlayCheck(){
        EditorApplication.update+=Watch;
        Application.logMessageReceived+=(message,stack,type)=>{
            // The editor's own search index may throw on a fresh Library. Nothing of the game is in that stack.
            if(type==LogType.Exception&&stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")&&!stack.Contains("Assets/"))return;
            if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception)failed=true;
        };
    }
    public static void Begin(){
        SessionState.SetString(Key,DateTime.UtcNow.AddMinutes(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SZ_GRIP_CHECK"))?2:9).Ticks.ToString());
        EditorApplication.EnterPlaymode();
    }
    static void Watch(){
        string deadline=SessionState.GetString(Key,"");
        if(deadline=="")return;
        if(failed||DateTime.UtcNow.Ticks>long.Parse(deadline)){Exit(1);return;}
        if(!EditorApplication.isPlaying||Time.frameCount<5)return;
        try{
            if(++frames==1){
                var arena=UnityEngine.Object.FindFirstObjectByType<Arena>();
                if(!arena||!arena.GetComponent<Feed>())throw new Exception("Boot");
                var rig=UnityEngine.Object.FindFirstObjectByType<Rig>(FindObjectsInactive.Include);
                if(!rig)throw new Exception("Rig");
                arena.GetComponent<Feed>().Stand=true;      // the editor has no ARKit
                arena.SendMessage("StartSolo",true);
                // Dune was the reported regression. Select it in memory only.
                if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SZ_GRIP_CHECK"))){
                    var field=typeof(Arena).GetField("weapon",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                    field.SetValue(arena,6);
                }
            }
            if(frames>=45){
                // Models load in the background; a missing one runs into the deadline and fails
                var shown=UnityEngine.Object.FindFirstObjectByType<Rig>();
                bool ready=false;for(int i=0;shown&&i<Rift.Emitter.Arsenal().Length;i++)ready|=shown.Shows(i);
                if(!ready)return;
                // The first wave spawns on game time, not after a fixed number of editor frames.
                var fly=UnityEngine.Object.FindFirstObjectByType<Fly>();
                if(!fly)return;
                // Every kind: three levels of detail, pictures, and all joints that Fly.cs moves.
                for(int k=0;k<Forge.Kinds&&gripAt==0&&!looked;k++){
                    var one=Forge.Insect(k);
                    if(k>=Forge.First){CheckBeast(one,k);UnityEngine.Object.Destroy(one);continue;}
                    if(k>6)CheckNest(one.GetComponent<Fly>());
                    else if(k!=5)CheckHouseFly(one.GetComponent<Fly>());
                    int bodies=0;foreach(var r in one.GetComponentsInChildren<Renderer>(true)){
                        if(!r.sharedMaterial||!r.sharedMaterial.shader.isSupported||r.name!="Sign patch"&&!r.sharedMaterial.mainTexture)throw new Exception("Fly material "+k);
                        var shape=r is SkinnedMeshRenderer skinned?skinned.sharedMesh:r.GetComponent<MeshFilter>().sharedMesh;
                        if(!shape)throw new Exception("Fly geometry "+k);
                        if(r.name.StartsWith("Body")){bodies++;if(shape.bounds.size.magnitude<.5f||shape.bounds.size.magnitude>3)throw new Exception("Fly size "+k+" "+shape.bounds.size);}
                    }
                    if(bodies!=3||one.GetComponent<LODGroup>().lodCount!=3)throw new Exception("Fly levels "+k+": "+bodies);
                    if(k<7&&k!=5)foreach(var name in new[]{"head","belly","tail","wing_L","wing_R","hip_1_L","knee_2_R","foot_3_L"}){
                        bool found=false;foreach(var t in one.GetComponentsInChildren<Transform>(true))found|=t.name==name;
                        if(!found)throw new Exception("Fly joint "+k+" "+name);
                    }
                    UnityEngine.Object.Destroy(one);
                }
                looked=true;var skins=shown.GetComponentsInChildren<SkinnedMeshRenderer>();
                bool gloves=false,weapon=false;
                foreach(var skin in skins){
                    if(!skin.sharedMesh||skin.quality!=SkinQuality.Bone4)throw new Exception("Skin");
                    if(skin.name=="LK_Hands")gloves=true;else weapon=true;
                }
                if(!gloves||!weapon)throw new Exception("First person geometry");
                var barrel=UnityEngine.Object.FindFirstObjectByType<Rig>().muzzle;
                if(barrel.position.magnitude>1.5f)throw new Exception("Rig units");
                if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SZ_GRIP_CHECK"))){
                    // Every item in its turn: pictures of the real game view and the distances between the fingers and the grip.
                    typeof(Arena).GetField("weapon",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(UnityEngine.Object.FindFirstObjectByType<Arena>(),gripAt);
                    if(!shown.Shows(gripAt))return;
                    if(Asked(gripAt)){if(Environment.GetEnvironmentVariable("SZ_GRIP_CHECK")=="fit"&&gripAt<10)Close(shown,gripAt);else CaptureGrip(shown,gripAt);}
                    do gripAt++;while(gripAt<Rift.Emitter.Arsenal().Length&&!Asked(gripAt));if(gripAt<Rift.Emitter.Arsenal().Length)return;
                }
                Exit(0);
            }
        }catch(Exception e){Debug.LogException(e);Exit(1);}
    }
    // The twelve creatures: four models, pictures with their glow, all motions, and the bones that are led by the rules.
    static void CheckBeast(GameObject one,int kind){
        string name="Creature "+(kind-9);var beast=one.GetComponent<Beast>();int bodies=0,before=int.MaxValue;
        foreach(string level in new[]{"Body","Body1","Body2","Body3"})foreach(var r in one.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(r.name==level){
            bodies++;int count=0;for(int i=0;i<r.sharedMesh.subMeshCount;i++)count+=(int)r.sharedMesh.GetIndexCount(i)/3;
            if(count>=before||count>40000)throw new Exception(name+" "+level+" has "+count+" triangles");before=count;
            foreach(var b in r.bones)if(!b)throw new Exception(name+" has lost a bone");
        }
        if(bodies!=4||one.GetComponent<LODGroup>().lodCount!=4)throw new Exception(name+" levels "+bodies);
        foreach(var r in one.GetComponentsInChildren<Renderer>(true)){
            if(!r.sharedMaterial||!r.sharedMaterial.shader||!r.sharedMaterial.shader.isSupported||!r.sharedMaterial.mainTexture||!r.sharedMaterial.GetTexture("_Mask"))throw new Exception(name+" material of "+r.name);
        }
        var anim=one.GetComponentInChildren<Animation>();if(!anim)throw new Exception(name+" has no motions");
        foreach(string clip in kind==10||kind==17?new[]{"Move","Attack","Idle"}:new[]{"Move","Attack","Idle","Alert","Death"})if(anim[clip]==null||anim[clip].length<.3f)throw new Exception(name+" has no "+clip);
        if(beast.Long!=(kind==10||kind==16||kind==17))throw new Exception(name+" is not laid on its way");
    }
    // SZ_GRIP_WEAPONS="2,6" limits the work to these items.
    static bool Asked(int weapon){var only=Environment.GetEnvironmentVariable("SZ_GRIP_WEAPONS");return string.IsNullOrEmpty(only)||Array.IndexOf(only.Split(','),weapon.ToString())>=0;}
    static int gripAt;static bool looked;
    static readonly string[] Fingers={"thumb","index","middle","ring","pinky"};
    // For every finger: how deep its skin goes into the weapon and how far the nearest skin is from it, in millimetres.
    static string Touch(Rig rig){
        var hands=Array.Find(rig.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name=="LK_Hands");
        var solid=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};var parts=new System.Collections.Generic.List<CombineInstance>();var waste=new System.Collections.Generic.List<Mesh>{solid};
        foreach(var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>()){if(r==hands)continue;var m=new Mesh();r.BakeMesh(m,true);waste.Add(m);for(int s=0;s<m.subMeshCount;s++)parts.Add(new CombineInstance{mesh=m,subMeshIndex=s,transform=r.transform.localToWorldMatrix});}
        solid.CombineMeshes(parts.ToArray(),true,true);
        var body=new GameObject("Grip body"){layer=28};body.AddComponent<MeshCollider>().sharedMesh=solid;
        bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;Physics.SyncTransforms();
        var skin=new Mesh();waste.Add(skin);hands.BakeMesh(skin,true);var v=skin.vertices;var w=hands.sharedMesh.boneWeights;var names=Array.ConvertAll(hands.bones,b=>b.name);
        var ways=new System.Collections.Generic.List<Vector3>();for(int x=-1;x<2;x++)for(int y=-1;y<2;y++)for(int z=-1;z<2;z++)if(x!=0||y!=0||z!=0)ways.Add(new Vector3(x,y,z).normalized);
        var text="";
        foreach(string side in new[]{"R","L"})foreach(string finger in Fingers){
            float deep=0,gap=1;int all=0,inside=0;
            for(int i=0;i<v.Length;i+=3){
                string n=names[w[i].boneIndex0];if(!n.StartsWith(finger)||!n.EndsWith("_"+side))continue;all++;
                var p=hands.transform.TransformPoint(v[i]);float near=1;foreach(var d in ways)if(Physics.Raycast(p,d,out var hit,.08f,1<<28))near=Mathf.Min(near,hit.distance);
                int odd=0;foreach(var d in new[]{new Vector3(.31f,.90f,.21f),new Vector3(-.83f,.27f,.44f),new Vector3(.2f,-.35f,-.9f)})if(Physics.RaycastAll(p,d,3,1<<28).Length%2==1)odd++;
                if(odd>=2){inside++;deep=Mathf.Max(deep,near);}else gap=Mathf.Min(gap,near);
            }
            text+=$" {finger}_{side} {(inside>0?"-"+(deep*1000).ToString("F0"):"+"+(gap*1000).ToString("F0"))}/{(all==0?0:100*inside/all)}%";
        }
        Physics.queriesHitBackfaces=old;UnityEngine.Object.DestroyImmediate(body);foreach(var m in waste)UnityEngine.Object.Destroy(m);return text;
    }
    // Finds how far a finger closes: it begins stretched and free and bends step by step only through free places until it touches the item.
    // The body of the item is a hollow net, so a place inside it looks free too; the way from outside is what keeps a finger out of it.
    static void Close(Rig rig,int weapon){
        var anim=rig.GetComponentInChildren<Animation>();anim.Stop();anim.Play("Idle");anim["Idle"].time=0;anim.Sample();
        // "weapon fit hand_R x y z 0" in builds/fits.txt: the hand is moved first, millimetres to the right, up and forward.
        if(System.IO.File.Exists("../builds/fits.txt"))foreach(var l in System.IO.File.ReadAllLines("../builds/fits.txt"))if(l.StartsWith(weapon.ToString("00")+" fit hand_")){
            var f=l.Split(' ');Array.Find(anim.GetComponentsInChildren<Transform>(),t=>t.name=="forearm"+f[2].Substring(4)).position+=rig.transform.TransformVector(new Vector3(float.Parse(f[3]),float.Parse(f[4]),float.Parse(f[5]))*.001f);}
        var hands=Array.Find(rig.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name=="LK_Hands");
        var parts=new System.Collections.Generic.List<CombineInstance>();
        foreach(var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>()){if(r==hands)continue;var m=new Mesh();r.BakeMesh(m,true);for(int s=0;s<m.subMeshCount;s++)parts.Add(new CombineInstance{mesh=m,subMeshIndex=s,transform=r.transform.localToWorldMatrix});}
        var solid=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};solid.CombineMeshes(parts.ToArray(),true,true);
        var body=new GameObject("Grip body"){layer=28};body.AddComponent<MeshCollider>().sharedMesh=solid;Physics.SyncTransforms();
        var skin=new Mesh();hands.BakeMesh(skin,true);var v=skin.vertices;var w=hands.sharedMesh.boneWeights;var names=Array.ConvertAll(hands.bones,b=>b.name);
        foreach(string side in new[]{"_R","_L"}){
            var axis=Rig.Flexion(anim.transform,side);
            foreach(string finger in new[]{"middle","ring","pinky","index"}){
                if(side=="_R"&&finger=="index")continue;      // it lies at the trigger as it was animated
                var j=new Transform[3];var rest=new Quaternion[3];for(int i=0;i<3;i++){j[i]=hands.bones[Array.IndexOf(names,finger+"_"+(i+1)+side)];rest[i]=j[i].localRotation;}
                var line=(j[2].position-j[1].position).normalized;var far=j[2].position;float reach=0;
                for(int i=0;i<v.Length;i++)if(names[w[i].boneIndex0]==finger+"_3"+side){var p=hands.transform.TransformPoint(v[i]);float d=(p-j[2].position).magnitude;if(d>reach){reach=d;far=p;}}
                var tip=j[2].InverseTransformPoint(j[2].position+(far-j[2].position)*Mathf.Max(0,1-.007f/reach));
                float two=Vector3.SignedAngle(j[1].position-j[0].position,j[2].position-j[1].position,axis),three=Vector3.SignedAngle(line,far-j[2].position,axis);
                const int A=28,B=17,C=13,Step=6;var free=new sbyte[A,B,C];
                Vector3[] Pose(int a,int b,int c){
                    float[] turn={-72+a*Step,-two+b*Step,-three+c*Step};
                    for(int i=0;i<3;i++)j[i].localRotation=rest[i];
                    for(int i=0;i<3;i++)j[i].rotation=Quaternion.AngleAxis(turn[i],axis)*j[i].rotation;
                    return new[]{j[0].position,j[1].position,j[2].position,j[2].TransformPoint(tip)};
                }
                bool Free(int a,int b,int c){
                    if(free[a,b,c]==0){var p=Pose(a,b,c);const float R=.0055f;bool hit=Physics.CheckCapsule(Vector3.Lerp(p[0],p[1],.45f),p[1],R,1<<28)||Physics.CheckCapsule(p[1],p[2],R,1<<28)||Physics.CheckCapsule(p[2],p[3],R,1<<28);free[a,b,c]=(sbyte)(hit?1:2);}
                    return free[a,b,c]==2;
                }
                var seen=new bool[A,B,C];var queue=new System.Collections.Generic.Queue<(int,int,int)>();
                if(Free(0,0,0)){queue.Enqueue((0,0,0));seen[0,0,0]=true;}
                float best=-99;(int a,int b,int c) at=(0,0,0);int touching=0,visited=0;
                while(queue.Count>0){
                    var (a,b,c)=queue.Dequeue();visited++;var p=Pose(a,b,c);int n=0;
                    foreach(var q in new[]{Vector3.Lerp(p[0],p[1],.7f),p[1],Vector3.Lerp(p[1],p[2],.5f),p[2],Vector3.Lerp(p[2],p[3],.5f),p[3]})if(Physics.CheckSphere(q,.0105f,1<<28))n++;
                    float score=n-.02f*Mathf.Abs(c*Step-.6f*b*Step)+.004f*(a+b+c)*Step-.01f*Mathf.Abs(b*Step-48);
                    if(score>best){best=score;at=(a,b,c);touching=n;}
                    foreach(var (x,y,z) in new[]{(1,0,0),(0,1,0),(0,0,1),(-1,0,0),(0,-1,0),(0,0,-1)}){
                        int i=a+x,k=b+y,l=c+z;if(i<0||k<0||l<0||i>=A||k>=B||l>=C||seen[i,k,l]||!Free(i,k,l))continue;seen[i,k,l]=true;queue.Enqueue((i,k,l));
                    }
                }
                for(int i=0;i<3;i++)j[i].localRotation=rest[i];
                Debug.Log($"CLOSE {weapon} (\"{finger}{side}\",{-72+at.a*Step},{-two+at.b*Step:F0},{-three+at.c*Step:F0}), touches {touching}/6 visited {visited} bend {at.b*Step} {at.c*Step} rest {two:F0} {three:F0} root {Vector3.SignedAngle(j[0].position-j[0].parent.position,j[1].position-j[0].position,axis):F0} aside {Vector3.SignedAngle(j[0].position-j[0].parent.position,j[1].position-j[0].position,Vector3.Cross(axis,j[0].position-j[0].parent.position)):F0} hand {rig.transform.InverseTransformDirection(j[0].position-j[0].parent.position).normalized}");
            }
        }
        UnityEngine.Object.DestroyImmediate(body);
    }
    // Four views of one moment: the player's own, the right hand from both sides, the left hand from its side. The skin is baked first:
    // inside one frame Unity would draw the old pose again and again.
    static void CaptureGrip(Rig rig,int weapon){
        const int W=720,H=480;
        var pass=rig.GetComponentInParent<Camera>();var anim=rig.GetComponentInChildren<Animation>();var target=RenderTexture.GetTemporary(W,H,24);
        var shot=new Texture2D(W*2,H*2,TextureFormat.RGB24,false);var previous=RenderTexture.active;var eye=new GameObject("Grip eye").AddComponent<Camera>();eye.enabled=false;
        Transform Bone(string n)=>Array.Find(rig.GetComponentsInChildren<Transform>(),t=>t.name==n);
        void Draw(string moment){
            var still=new System.Collections.Generic.List<UnityEngine.Object>();var hidden=new System.Collections.Generic.List<Renderer>();
            foreach(var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>())if(r.enabled){
                var m=new Mesh();r.BakeMesh(m,true);var o=new GameObject("Baked"){layer=r.gameObject.layer};o.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);o.transform.localScale=r.transform.lossyScale;
                o.AddComponent<MeshFilter>().sharedMesh=m;o.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;r.enabled=false;hidden.Add(r);still.Add(o);still.Add(m);
            }
            Vector3 right=(Bone("middle_1_R")??rig.transform).position,left=(Bone("middle_1_L")??rig.transform).position;
            for(int k=0;k<4;k++){
                eye.CopyFrom(pass);eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color(.55f,.6f,.66f);eye.targetTexture=target;
                if(k>0){
                    var frame=pass.transform;var at=k==3?left:right;var way=frame.TransformDirection(k==1?new Vector3(1,.15f,.25f):k==2?new Vector3(-1,-.1f,.1f):new Vector3(-1,.25f,-.2f)).normalized;
                    eye.ResetProjectionMatrix();eye.fieldOfView=34;eye.nearClipPlane=.01f;eye.aspect=(float)W/H;eye.transform.SetPositionAndRotation(at+way*.34f,Quaternion.LookRotation(way*-1,frame.up));
                }
                eye.Render();RenderTexture.active=target;shot.ReadPixels(new Rect(0,0,W,H),k%2*W,(1-k/2)*H);
            }
            shot.Apply();foreach(var o in still)UnityEngine.Object.DestroyImmediate(o);foreach(var r in hidden)r.enabled=true;
            System.IO.File.WriteAllBytes("../builds/grips/"+moment+".jpg",shot.EncodeToJPG(88));
        }
        try{
            System.IO.Directory.CreateDirectory("../builds/grips");
            // builds/fits.txt, "weapon variant finger a b c spread" in every line: only these variants are drawn.
            var tries=System.IO.File.Exists("../builds/fits.txt")?Array.FindAll(System.IO.File.ReadAllLines("../builds/fits.txt"),l=>l.StartsWith(weapon.ToString("00")+" ")):null;
            if(tries!=null){
                foreach(var group in System.Linq.Enumerable.GroupBy(tries,l=>l.Split(' ')[1])){
                    anim.Stop();anim.Play("Idle");anim["Idle"].time=0;anim.Sample();
                    foreach(var l in group){
                        var f=l.Split(' ');string finger=f[2].Substring(0,f[2].Length-2),side=f[2].Substring(f[2].Length-2);float N(int i)=>float.Parse(f[i],System.Globalization.CultureInfo.InvariantCulture);
                        if(finger=="hand"){Bone("forearm"+side).position+=rig.transform.TransformVector(new Vector3(N(3),N(4),N(5))*.001f);continue;}
                        var one=Bone(finger+"_1"+side);var bend=finger=="thumb"?rig.transform.right:Rig.Flexion(anim.transform,side);var aside=Vector3.Cross(bend,(Bone(finger+"_2"+side).position-one.position).normalized);
                        for(int i=0;i<3;i++){var t=Bone(finger+"_"+(i+1)+side);t.rotation=Quaternion.AngleAxis(N(3+i),bend)*t.rotation;}
                        one.rotation=Quaternion.AngleAxis(N(6),aside)*one.rotation;
                    }
                    Draw(weapon.ToString("00")+"-try-"+group.Key);
                }
                return;
            }
            foreach(var (name,part) in new[]{("Idle",.27f),("GameAction",.12f),("GameAction",.5f),("ResourceRestore",.2f),("ResourceRestore",.5f),("ResourceRestore",.8f),("Inspect",.3f),("Inspect",.6f),("Empty",.3f),("Equip",.7f)}){
                if(anim[name]==null)continue;
                anim.Stop();anim.Play(name);anim[name].normalizedTime=part;anim.Sample();rig.SendMessage("LateUpdate");
                string moment=weapon.ToString("00")+"-"+name+"-"+Mathf.RoundToInt(part*100);Draw(moment);
                Debug.Log("GRIP "+moment+Touch(rig));
            }
        }finally{
            RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(eye.gameObject);
            RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(shot);
        }
    }
    // A nest: it stands on its surface, its wounds and its end change the shape, a pooled one is whole again.
    static void CheckNest(Fly f){
        var pose=typeof(Fly).GetMethod("Pose",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        void Run(float time){for(float t=0;t<time;t+=.05f)pose.Invoke(f,new object[]{.05f});}
        var body=Array.Find(f.GetComponentsInChildren<SkinnedMeshRenderer>(true),r=>r.name=="Body0");
        if(!body||body.bones.Length<8)throw new Exception("Nest rig "+f.kind);
        Vector3[] Points(){var m=new Mesh();try{body.BakeMesh(m,true);var v=m.vertices;for(int i=0;i<v.Length;i++)v[i]=f.transform.InverseTransformPoint(body.transform.TransformPoint(v[i]));return v;}finally{UnityEngine.Object.Destroy(m);}}
        (float low,float high,float wide) Box(){float a=9,b=-9,w=0;foreach(var p in Points()){a=Mathf.Min(a,p.y);b=Mathf.Max(b,p.y);w=Mathf.Max(w,Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)));}return (a,b,w);}
        f.Wake(.5f);Run(.2f);var whole=Box();var first=Points();
        if(Mathf.Abs(whole.low+.2f)>.03f||whole.high<.08f||whole.high>.35f||whole.wide>.68f)throw new Exception("Nest place "+f.kind+" "+whole);
        f.Grow(Vector3.up,Vector3.zero,.9f);Run(1);var hurt=Box();
        int moved=0;{var now=Points();for(int i=0;i<now.Length;i++)if((now[i]-first[i]).magnitude>.02f)moved++;if(moved<first.Length/5)moved=-1;}
        if(moved<0)throw new Exception("Nest wounds "+f.kind+" "+whole+" "+hurt);
        var home=new System.Collections.Generic.Stack<GameObject>();f.Fall(home,Vector3.zero,null);
        typeof(Fly).GetField("fall",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(f,Fly.Collapse);Run(.1f);var end=Box();
        if(end.high+.2f>(whole.high+.2f)*.45f)throw new Exception("Nest collapse "+f.kind+" "+whole+" "+end);
        f.Finish();f.gameObject.SetActive(true);f.Wake(.5f);Run(.2f);var again=Box();
        if(home.Count!=1||Mathf.Abs(again.high-whole.high)>.02f||Mathf.Abs(again.wide-whole.wide)>.02f)throw new Exception("Nest reuse "+f.kind+" "+again);
        Debug.Log("Nest "+f.kind+": whole "+whole+" hurt "+hurt+" moved "+moved+"/"+first.Length+" end "+end);
    }
    // Exercise the imported rig in Unity, including switches used when a pooled fly returns.
    static void CheckHouseFly(Fly f){
        var pose=typeof(Fly).GetMethod("Pose",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        void Step(float dt)=>pose.Invoke(f,new object[]{dt});
        f.Wake(.5f);
        var wing=f.still.GetComponent<SkinnedMeshRenderer>();
        if(wing.sharedMaterial.mainTexture.name!="Wing_"+(f.kind==0?"House":"0"+(f.kind==6?6:f.kind+1)))throw new Exception("House wing atlas");
        if(!f.still.activeSelf||f.blur.activeSelf)throw new Exception("Near wing");
        var body=Array.Find(f.body.GetComponentsInChildren<SkinnedMeshRenderer>(true),r=>r.name=="Body0");
        if(!body)throw new Exception("House body rig");
        Vector3[] Snapshot(SkinnedMeshRenderer renderer){
            var baked=new Mesh();
            try{renderer.BakeMesh(baked);return baked.vertices;}
            finally{UnityEngine.Object.Destroy(baked);}
        }
        var flight=Snapshot(body);
        var extended=Snapshot(wing);
        f.distant=true;Step(.1f);
        if(f.still.activeSelf||!f.blur.activeSelf)throw new Exception("Distant wing");
        f.sitting=true;Step(.3f);
        var rest=Snapshot(body);
        int moved=0;
        for(int i=0;i<rest.Length;i++)
            if(rest[i].y<-.14f && (rest[i]-flight[i]).sqrMagnitude>.001f)moved++;
        if(moved<20)throw new Exception("Legs did not extend at rest");
        if(!f.still.activeSelf||f.blur.activeSelf)throw new Exception("Rest wing");
        var mesh=new Mesh();
        try{
            wing.BakeMesh(mesh);
            var folded=mesh.vertices;
            int tips=0;for(int i=0;i<folded.Length;i++)if((folded[i]-extended[i]).sqrMagnitude>.04f)tips++;
            if(tips<20)throw new Exception("Wing stroke missing");
            var centre=f.body.InverseTransformPoint(wing.transform.TransformPoint(mesh.bounds.center));
            if(centre.z>=0)throw new Exception("Folded wings should point towards tail: "+centre);
            Debug.Log("Fly "+f.kind+": near, far, rest; folded centre "+centre+" moved "+moved+" / "+tips);
        }finally{UnityEngine.Object.Destroy(mesh);}
        f.Wake(.1f);
        if(f.sitting||f.distant||!f.still.activeSelf)throw new Exception("House fly reuse");
    }

    static void Exit(int code){
        SessionState.EraseString(Key);
        EditorApplication.Exit(code);
    }
}
