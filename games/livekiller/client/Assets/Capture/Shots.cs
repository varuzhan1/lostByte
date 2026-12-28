#if LK_CAPTURE
// App Store screenshots: a Windows build of the same game, played by a simple bot. Compiled only by BuildArena.Shots.
// Shots.exe -shots FOLDER [-lang ru|en-US]; the window is half of 2868x1320 and every frame is rendered at double size.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Rift;
public partial class Arena {
    // Safe area of a 6.9" iPhone in landscape: 62 pt at the sides, 21 pt below.
    static Rect SafeArea=>new Rect(Screen.width*186f/2868,Screen.height*63f/1320,Screen.width*2496f/2868,Screen.height*1257f/1320);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Shots(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shots")<0)return;var a=FindFirstObjectByType<Arena>();a.StartCoroutine(a.Shoot());}
    string folder,lang;
    bool bare;
    readonly Dictionary<string,int> taken=new Dictionary<string,int>();
    IEnumerator Shoot(){
        var args=Environment.GetCommandLineArgs();folder=args[Array.IndexOf(args,"-shots")+1];
        Application.runInBackground=true;Application.targetFrameRate=60;
        yield return new WaitForSeconds(2);
        int only=Array.IndexOf(args,"-lang");
        foreach(bool russian in new[]{true,false}){
            if(only>=0&&args[only+1]!=(russian?"ru":"en-US"))continue;
            ru=russian;lang=ru?"ru":"en-US";taken.Clear();consent=false;weapon=0;Directory.CreateDirectory(Path.Combine(folder,lang));
            if(Array.IndexOf(args,"-rooms")>=0){yield return Rooms(args[Array.IndexOf(args,"-rooms")+1]);continue;}
            if(Array.IndexOf(args,"-story")>=0){yield return Chapter();continue;}
            weapon=4;page=Page.Home;while(!rig.Shows(4))yield return null;yield return new WaitForSeconds(1);yield return Snap("home");
            for(int i=0;i<config.weapons.Length;i++){weapon=i;page=Page.Gear;while(!rig.Shows(i))yield return null;yield return new WaitForSeconds(1.2f);yield return Snap("gear");}
            // For checking the layout, not for the store
            foreach(var p in new[]{Page.Options,Page.Credits}){page=p;yield return new WaitForSeconds(.6f);yield return Snap("page");}
            weapon=5;yield return Play(false);
            weapon=4;yield return Play(true);
            page=Page.Home;
        }
        Debug.Log("SHOTS DONE");Application.Quit();
    }
    // Flies over pictures of real rooms: the picture is drawn before everything else, exactly as the camera does it on a phone.
    IEnumerator Rooms(string from){
        quest=null;weapon=8;StartSolo(true);bare=true;Photo=true;levelAt=-99;
        var plain=new Material(Resources.Load<Shader>("OrbitAlloy"));
        yield return new WaitForSeconds(.5f);
        foreach(string file in Directory.GetFiles(from,"*.png")){
            var t=new Texture2D(2,2);t.LoadImage(File.ReadAllBytes(file));
            var buffer=new UnityEngine.Rendering.CommandBuffer();buffer.Blit(t,UnityEngine.Rendering.BuiltinRenderTextureType.CameraTarget);
            view.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);
            string name=Path.GetFileNameWithoutExtension(file);
            foreach(string mode in new[]{"none","old","new"}){
                ClearUnits();solo.units.Clear();
                if(mode!="none")for(int i=0;i<6;i++){
                    float z=new[]{2.6f,4,5.8f,8,4.2f,5.4f}[i];
                    solo.units.Add(new Unit(new[]{1,2,3,1,2,3}[i],solo.rules){x=new[]{-.42f,-.17f,.02f,.17f,.36f,.55f}[i]*z*1.1f,y=new[]{.1f,.26f,.12f,.27f,.12f,.27f}[i]*z,z=z,age=200,stage=Stage.Patrol});
                }
                DrawUnits();
                if(mode=="old")foreach(var pair in actors)foreach(var r in pair.Value.GetComponentsInChildren<MeshRenderer>())if(r.sharedMaterial.shader.name=="Orbit/Insect")r.sharedMaterial=plain;
                yield return new WaitForEndOfFrame();yield return new WaitForEndOfFrame();
                var image=ScreenCapture.CaptureScreenshotAsTexture(1);File.WriteAllBytes(Path.Combine(folder,lang,name+"-"+mode+".png"),image.EncodeToPNG());Destroy(image);
                if(mode=="old"){ClearUnits();foreach(var stack in pool)while(stack.Count>0)Destroy(stack.Pop());}
            }
            view.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);
        }
        // The lens of a phone: the weapon must stand exactly as with the lens of the computer.
        ClearUnits();solo.units.Clear();
        for(int w=0;w<config.weapons.Length;w++){
            weapon=w;solo.weapon=w;while(!rig.Shows(w))yield return null;yield return new WaitForSeconds(1);
            foreach(string mode in new[]{"wide","loose","phone"}){
                if(mode=="wide")view.ResetProjectionMatrix();else view.projectionMatrix=Matrix4x4.Perspective(35,view.aspect,.02f,100);
                Loose=mode=="loose";yield return null;yield return new WaitForEndOfFrame();
                var image=ScreenCapture.CaptureScreenshotAsTexture(1);File.WriteAllBytes(Path.Combine(folder,lang,"lens"+w+"-"+mode+".png"),image.EncodeToPNG());Destroy(image);
            }
        }
        view.ResetProjectionMatrix();Loose=Photo=bare=false;
    }
    // The story: the page of the chapter, then every mission; the bot waits a little so that the flies can sit down.
    IEnumerator Chapter(){
        page=Page.Home;yield return new WaitForSeconds(1.2f);yield return Snap("home");
        page=Page.Story;yield return new WaitForSeconds(.6f);yield return Snap("story");
        foreach(var q in story.quests){
            quest=q;weapon=q.number<4?q.number*2-1:4;StartSolo(true);float began=Time.time,last=0;int n=0;yield return new WaitForSeconds(.9f);yield return Snap(q.id+"-title");
            while(page!=Page.Result&&Time.time-began<75){
                if(page==Page.Pause)page=Page.Game;
                hp=solo.hp=Mathf.Max(solo.hp,60);float t=Time.time-began;
                var target=solo.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.kind>=Mission.Nest?1:u.stage==Stage.Rest?2:3).FirstOrDefault();
                if(target!=null){
                    var at=actors.TryGetValue(target,out var go)?go.transform.position:Vector3.forward;float k=1-Mathf.Exp(-7*Time.deltaTime);
                    yaw=Mathf.Lerp(yaw,Mathf.Atan2(at.x,at.z)*Mathf.Rad2Deg,k);tilt=Mathf.Lerp(tilt,-Mathf.Atan2(at.y,new Vector2(at.x,at.z).magnitude)*Mathf.Rad2Deg,k);
                    if(ammo==0&&!Reloading)Recharge();else if(t>9&&rig.Shows(weapon)&&Sight()!=null&&Mathf.Repeat(t,1)<.4f)Trigger();
                    if(t-last>2.5f&&n<6&&(target.stage==Stage.Rest||target.open||t>12)){last=t;yield return Snap(q.id+"-"+(target.kind==Mission.Queen?target.open?"open":"queen":target.kind==Mission.Nest?"nest":target.stage==Stage.Rest?"sits":"fly"));n++;}
                }
                yield return null;
            }
            Debug.Log($"SHOTS mission {q.id}: {page} {mission.Progress}/{mission.Total} hits {hits}/{shots}");
            yield return new WaitForSeconds(1);yield return Snap(q.id+"-result");
            if(page!=Page.Result){ClearUnits();}
        }
        quest=null;
    }
    static readonly int[] Hands={4,2,8,6,7,3,5,0,9,4};
    int name0;float reloadShot;
    IEnumerator Play(bool waves){
        name0=0;reloadShot=0;StartSolo(waves);float last=-9,began=Time.time;Unit target=null;float smooth=0;int frames=0;
        while(page!=Page.Result&&Time.time-began<240){
            if(page==Page.Pause)page=Page.Game;      // the window may lose focus
            frames++;
            // Another weapon in every level, every third one through the sights
            if(waves&&weapon!=Hands[solo.level-1]){weapon=Hands[solo.level-1];solo.Choose(weapon);aim=solo.level%3==0;}
            if(target==null||target.stage==Stage.Down||!solo.units.Contains(target))
                target=solo.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:2).FirstOrDefault();
            if(target!=null){
                float y=Mathf.Atan2((float)target.x,(float)target.z)*Mathf.Rad2Deg,t=-Mathf.Atan2((float)target.y,new Vector2((float)target.x,(float)target.z).magnitude)*Mathf.Rad2Deg;
                smooth=1-Mathf.Exp(-9*Time.deltaTime);yaw=Mathf.Lerp(yaw,y,smooth);tilt=Mathf.Lerp(tilt,t,smooth);
                if(ammo==0&&!Reloading){Recharge();if(name0<2){name0++;reloadShot=Time.time+.62f;}}
                else if(Sight()!=null&&rig.Shows(weapon))Trigger();
            }
            bool flash=Time.time<flashAt;string name=null;bool ready=rig.Shows(weapon);
            if(!waves&&flash&&solo.tick>1200)name="training";
            if(waves&&solo.level>=2&&solo.units.Count(u=>u.stage!=Stage.Spawn)>=3)name=flash?"hit":"flies";
            if(waves&&solo.Passage>.2&&solo.Passage<.4)name="cleared";
            if(waves&&solo.Passage>.65&&solo.Passage<.85)name="next";
            if(waves&&hitAt>Time.time+.15f)name="bite";
            if(reloadShot>0&&Time.time>=reloadShot){reloadShot=0;yield return Snap("reload");}
            if(waves&&solo.units.Any(u=>u.kind==4&&u.stage!=Stage.Spawn))name="boss";
            if(ready&&name!=null&&Time.time-last>(name=="boss"?1.5f:name=="cleared"||name=="next"||name=="bite"?.3f:3)){last=Time.time;yield return Snap(name);}
            yield return null;
        }
        Debug.Log($"SHOTS {lang} {(waves?"levels":"training")}: {page} level {solo.level} hp {hp} result {result} score {score} hits {hits}/{shots} fps {frames/(Time.time-began):F0}");
        yield return new WaitForSeconds(1.2f);yield return Snap("result");
    }
    IEnumerator Snap(string name){
        taken.TryGetValue(name,out int n);if(n>=(name=="gear"?10:6))yield break;taken[name]=n+1;
        yield return new WaitForEndOfFrame();
        var image=ScreenCapture.CaptureScreenshotAsTexture(2);File.WriteAllBytes(Path.Combine(folder,lang,name+n+".png"),image.EncodeToPNG());Destroy(image);
    }
}
#endif
