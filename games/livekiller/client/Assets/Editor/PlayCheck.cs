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
        SessionState.SetString(Key,DateTime.UtcNow.AddMinutes(2).Ticks.ToString());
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
                for(int k=0;k<7;k++){
                    var one=Forge.Insect(k);
                    int bodies=0;foreach(var r in one.GetComponentsInChildren<Renderer>(true)){
                        if(!r.sharedMaterial||!r.sharedMaterial.mainTexture||!r.sharedMaterial.shader.isSupported)throw new Exception("Fly material "+k);
                        var shape=r is SkinnedMeshRenderer skinned?skinned.sharedMesh:r.GetComponent<MeshFilter>().sharedMesh;
                        if(!shape)throw new Exception("Fly geometry "+k);
                        if(r.name.StartsWith("Body")){bodies++;if(shape.bounds.size.magnitude<.5f||shape.bounds.size.magnitude>3)throw new Exception("Fly size "+k+" "+shape.bounds.size);}
                    }
                    if(bodies!=3||one.GetComponent<LODGroup>().lodCount!=3)throw new Exception("Fly levels "+k+": "+bodies);
                    if(k!=5)foreach(var name in new[]{"head","belly","tail","wing_L","wing_R","hip_1_L","knee_2_R","foot_3_L"}){
                        bool found=false;foreach(var t in one.GetComponentsInChildren<Transform>(true))found|=t.name==name;
                        if(!found)throw new Exception("Fly joint "+k+" "+name);
                    }
                    UnityEngine.Object.Destroy(one);
                }
                var skins=shown.GetComponentsInChildren<SkinnedMeshRenderer>();
                bool gloves=false,weapon=false;
                foreach(var skin in skins){
                    if(!skin.sharedMesh||skin.quality!=SkinQuality.Bone4)throw new Exception("Skin");
                    if(skin.name=="LK_Hands")gloves=true;else weapon=true;
                }
                if(!gloves||!weapon)throw new Exception("First person geometry");
                var barrel=UnityEngine.Object.FindFirstObjectByType<Rig>().muzzle;
                if(barrel.position.magnitude>1.5f)throw new Exception("Rig units");
                if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SZ_GRIP_CHECK"))){
                    if(!shown.Shows(6))return;
                    CaptureGrip(shown);
                }
                Exit(0);
            }
        }catch(Exception e){Debug.LogException(e);Exit(1);}
    }
    static void CaptureGrip(Rig rig){
        var pass=rig.GetComponentInParent<Camera>();
        var anim=rig.GetComponentInChildren<Animation>();
        var target=RenderTexture.GetTemporary(1170,540,24);
        var shot=new Texture2D(1170,540,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        try{
            pass.targetTexture=target;
            pass.clearFlags=CameraClearFlags.SolidColor;
            pass.backgroundColor=Color.gray;
            foreach(var name in new[]{"Idle","ResourceRestore","Inspect"}){
                anim.Play(name);
                anim[name].normalizedTime=.27f;
                anim.Sample();
                rig.SendMessage("LateUpdate");
                pass.Render();
                RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,1170,540),0,0);
                shot.Apply();
                System.IO.File.WriteAllBytes("../builds/Dune-"+name+".png",shot.EncodeToPNG());
            }
        }finally{
            pass.targetTexture=null;RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(shot);
        }
    }
    static void Exit(int code){
        SessionState.EraseString(Key);
        EditorApplication.Exit(code);
    }
}
