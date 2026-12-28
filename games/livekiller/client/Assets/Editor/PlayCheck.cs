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
                arena.SendMessage("StartSolo",true);
            }
            if(frames>=45){
                // Models load in the background; a missing one runs into the deadline and fails
                var shown=UnityEngine.Object.FindFirstObjectByType<Rig>();
                bool ready=false;for(int i=0;shown&&i<10;i++)ready|=shown.Shows(i);
                if(!ready)return;
                if(!UnityEngine.Object.FindFirstObjectByType<Rig>()||UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Length<4)
                    throw new Exception("Geometry");
                var barrel=UnityEngine.Object.FindFirstObjectByType<Rig>().muzzle;
                if(barrel.position.magnitude>1.5f)throw new Exception("Rig units");
                Exit(0);
            }
        }catch(Exception e){Debug.LogException(e);Exit(1);}
    }
    static void Exit(int code){
        SessionState.EraseString(Key);
        EditorApplication.Exit(code);
    }
}
