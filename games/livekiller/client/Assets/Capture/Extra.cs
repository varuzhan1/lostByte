#if LK_CAPTURE
// Pictures of the bestiary, the tasks, the honours and the rare mutations: Shots.exe -shots FOLDER -lang ru -extra
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using Rift;
public partial class Arena {
    IEnumerator Extra(){
        var args=Environment.GetCommandLineArgs();bool full=Array.IndexOf(args,"-all")>=0;
        clock=new DateTime(2027,1,6,12,0,0);progress=new Progress{version=Progress.Version,frozen=true,xp=1150,kills=612};OwnAll();progress.Settle(story,shop,life);foreach(var q in story.quests.Take(10))if(progress.Of(q.id)==null)progress.medals.Add(new Medal{id=q.id,stars=2});
        void Has(string id,int n)=>progress.tally.Add(new Tally{id=id,n=n});
        zoo=JsonUtility.FromJson<Bestiary>(Resources.Load<TextAsset>("Bestiary").text);
        foreach(var c in zoo.cards)if(c.id!="parasite"&&c.id!="mutant"){Has("met:"+c.id,1);Has("foe:"+c.id,c.id=="snake"?4:c.id=="wasp"?9:c.learn[1]+3);}
        Has("mut:spider:armoured",2);Has("mut:spider:toxic",1);Has("nests",21);Has("cured",2);Has("clean",3);Has("sharp",4);
        progress.Settle(story,shop,life);progress.Dawn(Now);if(progress.duties.Count>1){progress.duties[0].paid=true;progress.duties[0].have=life.Find(progress.duties[0].id).need;}page=Page.Home;yield return new WaitForSeconds(.5f);
        foreach(var p in new[]{Page.Day,Page.Honours,Page.Profile,Page.Modes}){page=p;yield return new WaitForSeconds(.5f);yield return Picture("x-"+p);}
        for(int i=0;i<zoo.cards.Length;i++){
            var c=zoo.cards[i];if(!full&&Array.IndexOf(new[]{"fly","worm","spider","wasp","snake","beetle","parasite","mother"},c.id)<0)continue;
            card=i;OpenZoo(Page.Profile);zooRoll.at=Mathf.Clamp(i*48-96,0,zooRoll.most);yield return new WaitForSeconds(1.1f);zooTurn=new Vector2(150,14);yield return new WaitForSeconds(.1f);yield return Picture("z-"+c.id);
            if(progress.Studied(c)>0){fights=true;fightAt=0;float warn=pose.kin==null?.9f:(float)pose.kin.attack.warn;while(fightAt<.25f+warn+.2f)yield return null;yield return Picture("z-"+c.id+"-attack");}
        }
        Uncage();page=Page.Home;yield return null;
        // The same species plain and with all five mutations.
        quest=story.quests.First(q=>q.id=="3-1");weapon=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(2.6f);levelAt=-99;
        foreach(int b in full?Enumerable.Range(0,13).ToArray():new[]{0,2,4,5,7,9}){
            Empty();bool walks=b>0&&!solo.Kin(b).fly;Aim(walks?24:3);
            for(int t=0;t<6;t++){
                Unit u;var at=transform.position+transform.rotation*new Vector3((t%3-1)*1.05f,t<3?.42f:-.42f,2.1f);
                if(b==0)u=Hang(t%4,at.x,at.y,at.z,.2f,0,-.4f);else{u=Stand(b,at,215);if(solo.Kin(b).fly){u.vx=-.2;u.vz=-.3;}}
                u.size=.62f*(b==0?.8f:1);if(t>0){solo.Alter(u,t);u.size=.62f*(b==0?.8f:1);}
                if(u.trail!=null){solo.units.Remove(u);double keep=u.kin.size;u.kin.size=.62;u=Stand(b,at+Quaternion.Euler(0,215,0)*Vector3.forward*.25f,215);u.kin.size=keep;if(t>0)u.twist=t;}
            }
            for(float t=0;t<.8f;t+=Time.deltaTime){foreach(var u in solo.units){u.age+=Mathf.RoundToInt(Time.deltaTime*120);if(u.breed>0)u.creep=.05;}DrawUnits();yield return null;}
            enabled=false;rig.gameObject.SetActive(false);yield return Picture("m-"+b.ToString("00"));enabled=true;rig.gameObject.SetActive(true);
        }
        Empty();bare=false;ExitGame();
    }
}
#endif
