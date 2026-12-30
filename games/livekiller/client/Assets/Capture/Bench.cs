#if LK_CAPTURE
// Measuring on a computer: Shots.exe -shots FOLDER -lang ru -bench | -long MINUTES [-game SECONDS]. Writes bench.txt. Never a part of the game for players.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;
using Rift;
public partial class Arena {
    void Note(string text){File.AppendAllText(Path.Combine(folder,"bench.txt"),text+"\n");}
    static string Memory()=>$"managed {Profiler.GetMonoUsedSizeLong()/1048576f:F1} MB, all {Profiler.GetTotalAllocatedMemoryLong()/1048576f:F1} MB, objects {Resources.FindObjectsOfTypeAll<GameObject>().Length}, meshes {Resources.FindObjectsOfTypeAll<Mesh>().Length}, materials {Resources.FindObjectsOfTypeAll<Material>().Length}, textures {Resources.FindObjectsOfTypeAll<Texture>().Length}";
    IEnumerator Measure(string name,float seconds,Action<int> each){
        for(float t=0;t<1.5f;t+=Time.unscaledDeltaTime){each(0);yield return null;}
        GC.Collect();var times=new List<float>(60000);int garbage=GC.CollectionCount(0),n=1;float began=Time.realtimeSinceStartup;
        while(Time.realtimeSinceStartup-began<seconds){each(n++);yield return null;times.Add(Time.unscaledDeltaTime*1000);}
        times.Sort();float At(float p)=>times[Mathf.Min(times.Count-1,(int)(times.Count*p))];
        Note($"{name}: fps {times.Count/seconds:F0}, median {At(.5f):F2} ms, p95 {At(.95f):F2}, p99 {At(.99f):F2}, worst {times[times.Count-1]:F1}, collections {GC.CollectionCount(0)-garbage}; {Memory()}");
    }
    void Crowd(bool rare){
        solo.hp=100;page=Page.Game;if(solo.units.Count>=14)return;
        ClearUnits();solo.units.Clear();
        for(int k=0;k<11;k++){var f=Hang(k%5,-1.2f+k*.24f,-.2f+k%3*.25f,1.1f+k%4*.3f,.4f,0,-.3f);if(rare&&f.kind<2)f.mood=Unit.Gold+k%5;}
        var skin=typeof(Unit).GetField("skin");
        for(int k=0;k<3;k++){var n=new Unit(Mission.Nest,solo.rules){x=-1+k,y=.3,z=Surface.Half,age=300,stage=Stage.Rest,on=mission.room[1],brood=99,full=5000,hp=5000};if(typeof(Mission).GetField("NestWet")!=null)skin.SetValue(n,7+k);solo.units.Add(n);}
    }
    IEnumerator Bench(){
        OwnAll();QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;progress.Settle(story,shop,life);
        quest=story.quests[2];weapon=2;StartSolo(true);yield return new WaitForSeconds(3);levelAt=-99;
        yield return Measure("crowd of 14, three nests",7,n=>Crowd(false));
        yield return Measure("rare kinds, fire and reload",7,n=>{Crowd(true);if(ammo==0&&!Reloading)Recharge();else if(rig.Shows(weapon))Trigger();});
        yield return Measure("weapon changes",7,n=>{Crowd(false);if(n%90==89){weapon=(weapon+1)%config.weapons.Length;solo.Choose(weapon);}});
        ExitGame();quest=story.quests.First(q=>q.id=="3-5");weapon=4;StartSolo(true);yield return new WaitForSeconds(3);
        yield return Measure("fight with the mutant",7,n=>{solo.hp=100;page=Page.Game;if(ammo==0&&!Reloading)Recharge();else if(rig.Shows(weapon))Trigger();});
        ExitGame();page=Page.Gear;
        yield return Measure("arsenal",7,n=>{if(n%60==59)viewing=(viewing+1)%config.weapons.Length;});
        page=Page.Home;Application.Quit();
    }
    // Survival played by a bot again and again; memory once a minute. Short games go through all weapons quickly: after the eleventh nothing new is loaded.
    IEnumerator Long(float minutes){
        var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-game");float length=at<0?150:float.Parse(args[at+1]);
        OwnAll();progress.Settle(story,shop,life);float end=Time.realtimeSinceStartup+minutes*60,next=0,worst=0;int games=0,frames=0,slow=0;
        while(Time.realtimeSinceStartup<end){
            quest=modes.quests.First(q=>q.id=="survival");weapon=games%config.weapons.Length;StartSolo(true);games++;float began=Time.realtimeSinceStartup;
            while(page!=Page.Result&&Time.realtimeSinceStartup-began<length&&Time.realtimeSinceStartup<end){
                if(page==Page.Pause)page=Page.Game;
                solo.hp=Math.Max(solo.hp,60);
                var u=solo.units.Where(q=>q.stage!=Stage.Spawn&&q.stage!=Stage.Down).OrderBy(q=>q.stage==Stage.Attack?0:1).FirstOrDefault();
                if(u!=null){float s=1-Mathf.Exp(-9*Time.deltaTime);yaw=Mathf.LerpAngle(yaw,Mathf.Atan2((float)u.x,(float)u.z)*Mathf.Rad2Deg,s);tilt=Mathf.Lerp(tilt,-Mathf.Atan2((float)u.y,new Vector2((float)u.x,(float)u.z).magnitude)*Mathf.Rad2Deg,s);
                    if(ammo==0&&!Reloading&&weapon!=Emitter.Swatter)Recharge();else if(rig.Shows(weapon)&&(weapon==Emitter.Swatter||Sight()!=null))Trigger();}
                yield return null;frames++;float ms=Time.unscaledDeltaTime*1000;worst=Mathf.Max(worst,ms);if(ms>33.4f)slow++;
                if(Time.realtimeSinceStartup>=next){next=Time.realtimeSinceStartup+60;Note($"{Time.realtimeSinceStartup/60:F0} min, game {games}, frames {frames}, slower than 33 ms {slow}, worst {worst:F0} ms; {Memory()}");frames=slow=0;worst=0;}
            }
            ExitGame();yield return new WaitForSeconds(1);
        }
        Note($"DONE games {games}; {Memory()}");Application.Quit();
    }
}
#endif
