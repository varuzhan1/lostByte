using UnityEditor;
using UnityEngine;

// Import settings of the licensed weapons, so nobody has to set them by hand.
public class WeaponImport : AssetPostprocessor
{
    bool Ours => assetPath.Contains("/Resources/Weapons/");
    bool Insect => assetPath.Contains("/Resources/Insects/");
    bool Beast => assetPath.Contains("/Resources/Beasts/");
    public override uint GetVersion() => 10;
    // Flies: only a skeleton, Art/Fly.cs moves it.
    void OnPreprocessModel()
    {
        if(Insect)
        {
            var f=(ModelImporter)assetImporter;
            f.bakeAxisConversion=true;
            f.materialImportMode=ModelImporterMaterialImportMode.None;
            f.importLights=f.importCameras=f.importBlendShapes=f.importVisibility=f.importAnimation=false;
            f.animationType=ModelImporterAnimationType.Generic;
            f.importNormals=ModelImporterNormals.Import;
            f.importTangents=ModelImporterTangents.CalculateMikk;
            f.meshCompression=ModelImporterMeshCompression.Off;
            f.optimizeGameObjects=false;
            f.isReadable=false;
            return;
        }
        if(!Ours&&!Beast) return;
        var m=(ModelImporter)assetImporter;
        m.bakeAxisConversion=true;
        m.materialImportMode=ModelImporterMaterialImportMode.None;
        m.importLights=m.importCameras=m.importBlendShapes=m.importVisibility=false;
        m.animationType=ModelImporterAnimationType.Legacy;
        m.importNormals=ModelImporterNormals.Import;
        m.importTangents=ModelImporterTangents.CalculateMikk;
        m.meshCompression=ModelImporterMeshCompression.Off;
        m.isReadable=!Beast;      // Rig measures the model once
        if(Beast) { m.animationCompression=ModelImporterAnimationCompression.KeyframeReduction; m.animationRotationError=.25f; m.animationPositionError=.25f; m.optimizeGameObjects=false; }
    }
    void OnPreprocessAnimation()
    {
        if(!Ours&&!Beast) return;
        var m=(ModelImporter)assetImporter;
        var clips=m.defaultClipAnimations;
        foreach(var c in clips)
        {
            c.name=c.name.Substring(c.name.LastIndexOf('|')+1);
            c.wrapMode=c.name=="Idle"?WrapMode.Loop:WrapMode.Once;
            c.loopTime=c.name=="Idle";
        }
        m.clipAnimations=clips;
    }
    // Recorded shots: ready in memory before the first use, loaded in the background.
    void OnPreprocessAudio()
    {
        if(!assetPath.Contains("/Resources/Audio/LK-W")) return;
        var a=(AudioImporter)assetImporter;
        a.forceToMono=true;
        a.loadInBackground=true;
        var s=a.defaultSampleSettings;
        s.loadType=AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat=AudioCompressionFormat.Vorbis;
        s.quality=.7f;
        s.preloadAudioData=true;
        a.defaultSampleSettings=s;
    }
    // Buttons and frames of the screen: sharp, transparent, without blocks of compression.
    void Hud()
    {
        var t=(TextureImporter)assetImporter;
        t.textureType=TextureImporterType.Default;
        t.sRGBTexture=true;
        t.alphaIsTransparency=true;
        t.npotScale=TextureImporterNPOTScale.None;
        t.mipmapEnabled=true;
        t.filterMode=FilterMode.Trilinear;
        t.wrapMode=TextureWrapMode.Clamp;
        t.textureCompression=TextureImporterCompression.Uncompressed;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings {
            name="iPhone",overridden=true,maxTextureSize=2048,format=TextureImporterFormat.ASTC_4x4 });
    }
    void OnPreprocessTexture()
    {
        if(assetPath.Contains("/Resources/Hud/")||assetPath.Contains("/Resources/Menu/")) { Hud(); return; }
        if(assetPath.Contains("/Resources/Missions/"))
        {
            Hud(); var c=(TextureImporter)assetImporter; c.alphaSource=TextureImporterAlphaSource.None; c.alphaIsTransparency=false;
            c.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name="iPhone",overridden=true,maxTextureSize=1024,format=TextureImporterFormat.ASTC_5x5 });
            return;
        }
        if(Insect&&System.IO.Path.GetFileName(assetPath).StartsWith("Wing"))
        {
            var w=(TextureImporter)assetImporter;
            w.sRGBTexture=true; w.alphaSource=TextureImporterAlphaSource.FromInput; w.alphaIsTransparency=true; w.mipmapEnabled=true; w.anisoLevel=4;
            w.wrapMode=TextureWrapMode.Clamp;
            w.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name="iPhone",overridden=true,maxTextureSize=1024,format=TextureImporterFormat.ASTC_5x5 });
            return;
        }
        if(assetPath.Contains("/Resources/Infection/"))
        {
            // Not colours: four numbers in one picture.
            var i=(TextureImporter)assetImporter; i.sRGBTexture=false; i.alphaSource=TextureImporterAlphaSource.FromInput; i.alphaIsTransparency=false; i.mipmapEnabled=true; i.anisoLevel=4; i.wrapMode=TextureWrapMode.Clamp;
            i.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name="iPhone",overridden=true,maxTextureSize=1024,format=TextureImporterFormat.ASTC_4x4 }); return;
        }
        if(!Ours&&!Insect&&!Beast) return;
        var t=(TextureImporter)assetImporter;
        bool normal=assetPath.EndsWith("_Normal.png"), mask=assetPath.EndsWith("_Mask.png");
        t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        t.sRGBTexture=!normal&&!mask;
        t.alphaSource=mask||Beast&&!normal?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
        t.alphaIsTransparency=false;
        t.mipmapEnabled=true;
        t.anisoLevel=4;
        t.maxTextureSize=2048;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings {
            name="iPhone",overridden=true,maxTextureSize=Insect||mask?1024:2048,
            format=normal?TextureImporterFormat.ASTC_5x5:TextureImporterFormat.ASTC_6x6 });
    }
}
