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
    readonly Dictionary<string,int> taken=new Dictionary<string,int>();
    IEnumerator Shoot(){
        var args=Environment.GetCommandLineArgs();folder=args[Array.IndexOf(args,"-shots")+1];
        Application.runInBackground=true;Application.targetFrameRate=60;
        yield return new WaitForSeconds(2);
        int only=Array.IndexOf(args,"-lang");
        foreach(bool russian in new[]{true,false}){
            if(only>=0&&args[only+1]!=(russian?"ru":"en-US"))continue;
            ru=russian;lang=ru?"ru":"en-US";taken.Clear();consent=false;weapon=0;Directory.CreateDirectory(Path.Combine(folder,lang));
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
