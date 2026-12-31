#if LK_CAPTURE
// The infection in the test living room: Shots.exe -shots FOLDER -lang ru -living -sick [-seed N] [-plain]. One game, one camera, the level goes up and back to zero.
// The camera man sets the level and holds the creatures; everything that is drawn is the game itself. Only the capture build has it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Rift;
public partial class Arena {
    // Rules only, no pictures: the room grows for so many seconds with a level that is held.
    IEnumerator Wait(double level,float seconds,double speed=99){
        var f=mission.infection;double from=f.level;int n=(int)(seconds*60);
        for(int i=0;i<n;i++){
            f.level=Math.Abs(level-from)<speed*i/60?level:from+Math.Sign(level-from)*speed*i/60;f.stage=f.level<=0?0:Math.Min(5,(int)Math.Ceiling(f.level/20));
            solo.hp=100;mission.crisis=true;mission.Update(1/60.0);foreach(var u in solo.units.ToArray())if(u.kind<Mission.Nest)solo.units.Remove(u);
            if(i%30==0){DrawUnits();DrawInfection();yield return null;}
        }
        ClearUnits();for(int i=0;i<90;i++){DrawInfection();yield return null;}
    }
    IEnumerator Sick(){
        var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-seed");int seed=at<0?5:int.Parse(args[at+1]);bool plain=Array.IndexOf(args,"-plain")>=0;
        quest=modes.quests.First(q=>q.id=="infection");weapon=0;StartSolo(true);while(!rig.Shows(0))yield return null;
        solo=new Mission(quest,tuned,config.balance,null,seed,Hard,0);ClearUnits();
        var planes=Room4("living");Lamps();Physics.SyncTransforms();levelAt=-99;feed.stand=planes;feed.Relief=true;
        foreach(var l in lamps)l.GetComponent<Light>().intensity*=.62f;Paint.color=new Color(.74f,.75f,.74f);transform.position=new Vector3(.9f,.12f,-.9f);Turn(-18,8);mission.Stand(.9,.12,-.9,0);{var f=transform.forward;var r=transform.right;var u=transform.up;mission.Face(r.x,r.y,r.z,u.x,u.y,u.z,f.x,f.y,f.z);}mission.Refit(planes);page=Page.Game;for(int b=1;b<=12;b++)Forge.Warm(b);
        yield return new WaitForSeconds(2.5f);
        var floor=mission.room[0];Surface Wall(float z)=>mission.room.First(s=>s.place==Place.Wall&&Math.Abs(s.nz)>.9&&Math.Abs(s.z-z)<.2);
        string tale="";var steps=new[]{10,30,50,75,100};
        for(int i=0;i<5;i++){
            yield return Wait(steps[i],i==0?14:22);levelAt=-99;
            var cast=new List<Unit>();
            if(i==0)Hang(0,.10f,.15f,.60f,.4f,0,-.3f);
            if(i==1){cast.Add(Stand(Match.Roach,new Vector3(.35f,Lowest,1.00f),215,floor));cast.Add(Stand(Match.Worm,new Vector3(-.35f,Lowest,1.30f),160,floor));}
            if(i==2){cast.Add(Stand(Match.Spider,new Vector3(-.45f,Lowest,1.20f),190,floor));Hang(0,.75f,.25f,.75f,.3f,0,-.3f);cast.Add(Stand(Match.Wasp,new Vector3(.12f,.2f,0.80f),215));}
            if(i==3){cast.Add(Stand(Match.Scorpion,new Vector3(.05f,Lowest,1.20f),205,floor));cast.Add(Stand(Match.Wasp,new Vector3(-.15f,.25f,0.80f),200));cast.Add(Stand(Match.Beetle,new Vector3(-.95f,Lowest,1.40f),170,floor));}
            if(i==4){cast.Add(Stand(Match.Mother,new Vector3(-.75f,Lowest,1.45f),175,floor));cast.Add(Stand(Match.Parasite,new Vector3(.62f,-.32f,1.30f),205));}
            rig.Interrupt();solo.hp=hp=previousHp=100;foreach(var u in cast)StartCoroutine(Act(u,1.4f,false));if(cast.Count==0)yield return Keep(1.2f);else yield return new WaitForSeconds(1.2f);
            tale+="stage "+(i+1)+"\n"+growth.Tale();Time.timeScale=0;yield return Picture("stage-"+(i+1));
            if(plain){enabled=false;rig.gameObject.SetActive(false);yield return Picture("stage-"+(i+1)+"-room");rig.gameObject.SetActive(true);enabled=true;}
            Time.timeScale=1;yield return new WaitForSeconds(.4f);ClearUnits();
            // A group attacks: one is at the hand, one gives the sign, the others come round.
            if(i==3){
                solo.units.RemoveAll(u=>u.kind!=Mission.Nest);var pack=new[]{Stand(Match.Wasp,new Vector3(.18f,.10f,.10f),195),Stand(Match.Spider,new Vector3(-.10f,Lowest,.55f),190,floor),Stand(Match.Roach,new Vector3(.62f,Lowest,.60f),215,floor),Stand(Match.Centipede,new Vector3(-.55f,Lowest,1.15f),165,floor),Stand(Match.Wasp,new Vector3(-.55f,.30f,.75f),170)};
                pack[0].stage=Stage.Attack;pack[1].stage=Stage.Warn;pack[1].lift=1;foreach(var u in pack){u.since=u.age;StartCoroutine(Act(u,.8f,false));}yield return new WaitForSeconds(.6f);Time.timeScale=0;yield return Picture("group");Time.timeScale=1;yield return new WaitForSeconds(.4f);ClearUnits();
            }
solo.units.RemoveAll(u=>u.kind!=Mission.Nest);
        }
        // The heaviest picture there is: the whole room infected, its nests, a boss and up to thirty creatures.
        if(Array.IndexOf(args,"-load")>=0){
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            foreach(int many in new[]{0,5,10,20,30})yield return Measure("infection 100 %, "+growth.Count+" growths, "+many+" creatures",5,n=>{
                solo.hp=100;solo.webUntil=solo.dustUntil=solo.venomUntil=0;page=Page.Game;mission.infection.level=100;mission.infection.stage=5;
                for(int k=solo.units.Count(u=>u.kind!=Mission.Nest);k<many;k++){
                    int b=k==0?Match.Mother:k%10+1;var kin=solo.Kin(b);float side=(k*.618f%1-.5f)*2,far=k*.37f%1.6f;
                    var u=Stand(b,kin.fly?new Vector3(side,-.2f+k%3*.25f,far):new Vector3(side,Lowest,far),k*77,floor);u.gx=u.x;u.gy=u.y;u.gz=u.z;u.turnAt=0;u.next=int.MaxValue;
                }
            });
            yield return Picture("load");
        }
        // The way back.
        solo.units.Clear();ClearUnits();yield return Wait(45,4,40);yield return Picture("clean-1");yield return Wait(12,5,40);yield return Picture("clean-2");yield return Wait(0,6,40);yield return Picture("clean-3");
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"sick.txt"),tale+"seed "+seed+" places left "+mission.infection.blooms.Count+" drawn "+(growth?growth.Count:-1)+" made "+(growth?growth.Built:-1));
        Unbuild();ExitGame();transform.position=Vector3.zero;
    }
}
#endif
