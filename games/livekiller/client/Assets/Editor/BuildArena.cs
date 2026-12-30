using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
using UnityEditor.Callbacks;
#endif

public static class BuildArena {
    const string Folder="Assets/Generated";
    const string Scene=Folder+"/Arena.unity";
    const string Preset="Assets/Game.asset";
    [MenuItem("Arena/Prepare and open")]
    public static void Prepare(){
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets","Generated");
        var config=AssetDatabase.LoadAssetAtPath<GameConfig>(Preset);
        if(!config){
            config=ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(config,Preset);
        }
        AppleRelease.Read().Configure(config);
        PlayerSettings.productName=config.title;

        PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft=PlayerSettings.allowedAutorotateToLandscapeRight=true;
        PlayerSettings.allowedAutorotateToPortrait=PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
        PlayerSettings.insecureHttpOption=InsecureHttpOption.DevelopmentOnly;

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"am.lostbyte.arena");
        foreach(var target in new[]{NamedBuildTarget.Android,NamedBuildTarget.iOS}){
            PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.IL2CPP);
        }
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission=true;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("Arena Camera",typeof(Camera),typeof(AudioListener));
        root.tag="MainCamera";
        root.AddComponent<Arena>().config=config;
        foreach(string shader in new[]{"OrbitAlloy","OrbitGlow","OrbitVeil","ArenaBackdrop","WeaponSurface","HandSurface","HandHair","ArenaHall"}){
            Shader s=Resources.Load<Shader>(shader);
            if(!s||ShaderUtil.ShaderHasError(s)) throw new BuildFailedException(shader);
        }
        var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Player.prefab");
        if(!prefab)throw new BuildFailedException("Player prefab");
        UnityEngine.Object.DestroyImmediate(root);
        PrefabUtility.InstantiatePrefab(prefab);
        if(!EditorSceneManager.SaveScene(scene,Scene))throw new BuildFailedException(Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        AssetDatabase.SaveAssets();
    }
    public static void Smoke(){Prepare();PlayCheck.Begin();}
    public static void Android(){Build(BuildTarget.Android,"arena.apk");}
    public static void IOS(){Build(BuildTarget.iOS,"ios");}
    // Screenshots of the real game for the App Store, see Capture/Shots.cs. This player is never shipped.
    public static void Shots()=>Desktop("shots/Shots.exe",false,"LK_CAPTURE");
    // The owner's check on a computer: everything of the game plus diagnostics, a simulated tag and a bot for the duel, see Preview.cs.
    public static void Preview()=>Desktop((System.Environment.GetEnvironmentVariable("LK_PREVIEW_DIR")??"preview")+"/LiveKillerPreview.exe",true,"LK_CAPTURE","LK_PREVIEW");
    static void Desktop(string file,bool full,params string[] defines){
        Prepare();
        var config=AssetDatabase.LoadAssetAtPath<GameConfig>(Preset);
        config.duel=config.diagnostics=config.hunt=config.lan=full;config.environment=full?"local":"production";EditorUtility.SetDirty(config);
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        settings.FindProperty("activeInputHandler").intValue=2;settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.runInBackground=true;PlayerSettings.resizableWindow=full;
        PlayerSettings.defaultScreenWidth=1434;PlayerSettings.defaultScreenHeight=660;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            target=BuildTarget.StandaloneWindows64,scenes=new[]{Scene},locationPathName=Path.GetFullPath(Path.Combine(Application.dataPath,"../../builds",file)),
            extraScriptingDefines=defines,options=full?BuildOptions.Development:BuildOptions.None      // plain http to the local server is allowed only in development builds
        });
        if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException(report.summary.result.ToString());
    }
    static void Build(BuildTarget target,string name){
        if(EditorUserBuildSettings.activeBuildTarget!=target)throw new BuildFailedException("Pass -buildTarget "+target);
        Prepare();
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../builds"));
        Directory.CreateDirectory(folder);
        bool development=target==BuildTarget.Android;
        EditorUserBuildSettings.development=development;
        EditorUserBuildSettings.allowDebugging=false;
        EditorUserBuildSettings.connectProfiler=false;
        if(target==BuildTarget.Android)EditorUserBuildSettings.buildAppBundle=false;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            target=target,scenes=new[]{Scene},locationPathName=Path.Combine(folder,name),options=development?BuildOptions.Development:BuildOptions.None
        });
        if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException(report.summary.result.ToString());
    }
}
#if UNITY_ANDROID
public class ArenaManifest:UnityEditor.Android.IPostGenerateGradleAndroidProject {
    public int callbackOrder=>100;
    public void OnPostGenerateGradleAndroidProject(string path){
        const string ns="http://schemas.android.com/apk/res/android";
        var xml=new System.Xml.XmlDocument();
        var file=Path.Combine(path,"src/main/AndroidManifest.xml");
        xml.Load(file);
        var app=(System.Xml.XmlElement)xml.SelectSingleNode("/manifest/application");
        if(EditorUserBuildSettings.development)app.SetAttribute("usesCleartextTraffic",ns,"true");
        var skip=xml.CreateElement("meta-data");
        skip.SetAttribute("name",ns,"unityplayer.SkipPermissionsDialog");
        skip.SetAttribute("value",ns,"true");app.AppendChild(skip);
        xml.Save(file);
    }
}
#endif
