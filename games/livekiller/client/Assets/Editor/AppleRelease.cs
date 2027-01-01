using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_IOS
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;
using UnityEditor.iOS.Xcode;
#endif

[Serializable]
internal class AppleRelease {
    public string title,company,bundleId,version,minimumIOS,environment,endpoint;
    public bool duel,diagnostics,hunt,lan;
    public int build;
    internal static string Folder=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../release/ios"));
    internal static AppleRelease Read(){
        var c=JsonUtility.FromJson<AppleRelease>(File.ReadAllText(Path.Combine(Folder,"config.json")));
        string overrideNumber=Environment.GetEnvironmentVariable("LK_BUILD_NUMBER");
        if(!string.IsNullOrEmpty(overrideNumber))c.build=int.Parse(overrideNumber);
        if(c.build<1||string.IsNullOrWhiteSpace(c.bundleId)||string.IsNullOrWhiteSpace(c.version)
            ||(c.environment!="test"&&c.environment!="production"))throw new BuildFailedException("Invalid iOS configuration");
        if((c.duel||c.hunt&&!c.lan||!string.IsNullOrEmpty(c.endpoint))&&(!Uri.TryCreate(c.endpoint,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.IsLoopback
            ||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||uri.AbsolutePath!="/"||uri.HostNameType!=UriHostNameType.Dns))
            throw new BuildFailedException("Expected HTTPS origin");
        return c;
    }
    internal void Configure(GameConfig game){
        bool ios=EditorUserBuildSettings.activeBuildTarget==BuildTarget.iOS;
        game.title=title;game.environment=ios?environment:"local";
        game.duel=!ios||duel;game.hunt=!ios||hunt;game.lan=!ios||hunt&&lan;game.endpoint=ios?endpoint:"";
        game.diagnostics=!ios||(environment=="test"&&diagnostics);
        game.build=build.ToString();
        EditorUtility.SetDirty(game);
        PlayerSettings.companyName=company;
        PlayerSettings.productName=title;
        PlayerSettings.bundleVersion=version;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,bundleId);
        PlayerSettings.iOS.buildNumber=game.build;
        PlayerSettings.iOS.targetOSVersionString=minimumIOS;
        PlayerSettings.iOS.targetDevice=iOSTargetDevice.iPhoneOnly;
        PlayerSettings.iOS.cameraUsageDescription=title+" uses your camera to display augmented reality gameplay and interactive virtual objects.";
        PlayerSettings.iOS.microphoneUsageDescription="";
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,new[]{GraphicsDeviceType.Metal});
#if UNITY_IOS
        if(!ios)return;
        PlayerSettings.SetArchitecture(NamedBuildTarget.iOS,1);
        EditorUserBuildSettings.iOSXcodeBuildConfig=XcodeBuildConfig.Release;
        var logo=(TextureImporter)AssetImporter.GetAtPath("Assets/Resources/LaunchIcon.png");
        var texture=logo.GetPlatformTextureSettings("iPhone");
        if(!texture.overridden||texture.format!=TextureImporterFormat.ASTC_6x6){
            texture.overridden=true;texture.name="iPhone";texture.format=TextureImporterFormat.ASTC_6x6;
            logo.SetPlatformTextureSettings(texture);logo.SaveAndReimport();
        }

        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var input=settings.FindProperty("activeInputHandler");
        if(input==null)throw new BuildFailedException("Select Active Input Handling = Both");
        input.intValue=2;settings.ApplyModifiedPropertiesWithoutUndo();
        if(!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,out XRGeneralSettingsPerBuildTarget all)){
            all=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(all,"Assets/Generated/AppleXR.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey,all,true);
        }
        const BuildTargetGroup group=BuildTargetGroup.iOS;
        if(!all.SettingsForBuildTarget(group))all.CreateDefaultSettingsForBuildTarget(group);
        var general=all.SettingsForBuildTarget(group);
        if(!general.Manager)all.CreateDefaultManagerSettingsForBuildTarget(group);
        general.InitManagerOnStart=false;
        var manager=general.Manager;
        manager.automaticLoading=false;manager.automaticRunning=false;
        const string loader="UnityEngine.XR.ARKit.ARKitLoader";
        if(!System.Linq.Enumerable.Any(manager.activeLoaders,x=>x&&x.GetType().FullName==loader)&&!XRPackageMetadataStore.AssignLoader(manager,loader,group))
            throw new BuildFailedException("ARKit loader missing");
        EditorUtility.SetDirty(manager);EditorUtility.SetDirty(general);EditorUtility.SetDirty(all);
#endif
    }
#if UNITY_IOS
    [UnityEditor.Callbacks.PostProcessBuild(9999)]
    public static void Patch(BuildTarget target,string path){
        if(target!=BuildTarget.iOS)return;
        var c=Read();
        var project=new PBXProject();
        string pbx=PBXProject.GetPBXProjectPath(path);
        project.ReadFromFile(pbx);
        // Unity leaves ARKit out without a word when UNITY_XR_ARKIT_LOADER_ENABLED is missing in a command-line build.
        if(!File.ReadAllText(pbx).Contains("libUnityARKit.a"))throw new BuildFailedException("ARKit library is not in the Xcode project");
        string app=project.GetUnityMainTargetGuid();
        string framework=project.GetUnityFrameworkTargetGuid();
        foreach(string f in new[]{"CoreHaptics","Vision","CoreVideo","ARKit"})project.AddFrameworkToProject(framework,f+".framework",false);
        foreach(string t in new[]{app,framework}){
            project.SetBuildProperty(t,"IPHONEOS_DEPLOYMENT_TARGET",c.minimumIOS);
            project.SetBuildProperty(t,"TARGETED_DEVICE_FAMILY","1");
            project.SetBuildProperty(t,"DEBUG_INFORMATION_FORMAT","dwarf-with-dsym");
            project.SetBuildProperty(t,"ARCHS","arm64");
        }
        project.SetBuildProperty(app,"PRODUCT_BUNDLE_IDENTIFIER",c.bundleId);
        project.SetBuildProperty(app,"CURRENT_PROJECT_VERSION",c.build.ToString());
        project.SetBuildProperty(app,"MARKETING_VERSION",c.version);
        var file=Path.Combine(path,"Info.plist");
        var plist=new PlistDocument();plist.ReadFromFile(file);
        var p=plist.root;
        p.SetString("CFBundleIdentifier",c.bundleId);
        p.SetString("CFBundleDisplayName",c.title);
        p.SetString("CFBundleVersion",c.build.ToString());
        p.SetString("CFBundleShortVersionString",c.version);
        p.SetString("NSCameraUsageDescription",PlayerSettings.iOS.cameraUsageDescription);
        p.SetString("NSMotionUsageDescription","Device rotation controls the view during solo games.");
        foreach(var k in new[]{"NSMicrophoneUsageDescription","NSLocalNetworkUsageDescription","NSAppTransportSecurity","NSBonjourServices","UILaunchImages","UILaunchStoryboardName~iphone"})p.values.Remove(k);
        if(c.hunt&&c.lan)p.SetString("NSLocalNetworkUsageDescription","The duel connects to a test server on a computer in your Wi-Fi.");
        p.SetString("UILaunchStoryboardName","OrbitLaunch");
        var languages=p.CreateArray("CFBundleLocalizations");
        foreach(string lang in new[]{"en","ru"}){
            languages.AddString(lang);
            var sub=lang+".lproj";
            Directory.CreateDirectory(Path.Combine(path,sub));
            string words=File.ReadAllText(Path.Combine(Folder,sub,"InfoPlist.strings")).Replace("Shot Zone",c.title);
            // Only a build for a check in one Wi-Fi asks for the local network. It is reached over sockets, so the rules for web addresses stay as strict as they are.
            if(c.hunt&&c.lan)words+="\n\"NSLocalNetworkUsageDescription\" = \""+(lang=="ru"?"Дуэль подключается к тестовому серверу на компьютере в вашей Wi-Fi.":"The duel connects to a test server on a computer in your Wi-Fi.")+"\";\n";
            File.WriteAllText(Path.Combine(path,sub,"InfoPlist.strings"),words);
            project.AddFileToBuild(app,project.AddFolderReference(sub,sub,PBXSourceTree.Source));
        }
        plist.WriteToFile(file);
        void Resource(string name){
            File.Copy(Path.Combine(Folder,name),Path.Combine(path,name),true);
            project.AddFileToBuild(app,project.AddFile(name,name,PBXSourceTree.Source));
        }
        Resource("OrbitLaunch.storyboard");
        File.Copy(Path.Combine(Application.dataPath,"Resources/LaunchIcon.png"),Path.Combine(path,"OrbitMark.png"),true);
        project.AddFileToBuild(app,project.AddFile("OrbitMark.png","OrbitMark.png",PBXSourceTree.Source));
        var privacy=Path.Combine(path,"PrivacyInfo.xcprivacy");
        if(!File.Exists(privacy))Resource("PrivacyInfo.xcprivacy");
        else {
            var manifest=new PlistDocument();manifest.ReadFromFile(privacy);
            var entries=manifest.root.values.TryGetValue("NSPrivacyAccessedAPITypes",out var list)?list.AsArray():manifest.root.CreateArray("NSPrivacyAccessedAPITypes");
            var type="NSPrivacyAccessedAPICategoryUserDefaults";
            var row=entries.values.Find(x=>x.AsDict()["NSPrivacyAccessedAPIType"].AsString()==type)?.AsDict();
            if(row==null){row=entries.AddDict();row.SetString("NSPrivacyAccessedAPIType",type);}
            var reasons=row.values.TryGetValue("NSPrivacyAccessedAPITypeReasons",out var items)?items.AsArray():row.CreateArray("NSPrivacyAccessedAPITypeReasons");
            if(!reasons.values.Exists(x=>x.AsString()=="CA92.1"))reasons.AddString("CA92.1");
            manifest.WriteToFile(privacy);
        }
        var catalog=Path.Combine(path,"Unity-iPhone","Images.xcassets");
        if(!Directory.Exists(catalog))throw new BuildFailedException("Unity app catalog missing");
        var icon=Path.Combine(catalog,"Orbit.appiconset");
        Directory.CreateDirectory(icon);
        File.Copy(Path.Combine(Folder,"app-icon/AppIcon.png"),Path.Combine(icon,"AppIcon.png"),true);
        File.Copy(Path.Combine(Folder,"app-icon/AppIcon.appiconset/Contents.json"),Path.Combine(icon,"Contents.json"),true);
        project.SetBuildProperty(app,"ASSETCATALOG_COMPILER_APPICON_NAME","Orbit");
        project.WriteToFile(pbx);
    }
#endif
}
