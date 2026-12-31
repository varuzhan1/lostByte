#if LK_CAPTURE
// The infected creatures before the camera: Shots.exe -shots FOLDER -lang ru -beasts [-only 1,4] | -wild. Compiled only by BuildArena.Shots.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Rift;
public partial class Arena {
    // One creature that is held in its place. Those who walk stand on the surface, long ones lie in a soft curve.
    Unit Stand(int breed,Vector3 at,float yaw,Surface on=null){
        var u=new Unit(breed==10||breed==12?4:0,solo.rules);solo.Become(u,breed);u.size=u.kin.size;u.age=300;u.stage=Stage.Patrol;u.since=0;u.offset=.6;
        var up=on==null?Vector3.up:new Vector3((float)on.nx,(float)on.ny,(float)on.nz);if(on!=null&&Vector3.Dot(up,transform.position-at)<0)up*=-1;
        var head=Mathf.Abs(up.y)>.7f?Quaternion.Euler(0,yaw,0)*Vector3.forward:Quaternion.AngleAxis(yaw,up)*Vector3.up;
        if(u.Crawls)at+=up*(float)(u.kin.rise*u.size);
        u.x=at.x;u.y=at.y;u.z=at.z;u.hx=head.x;u.hy=head.y;u.hz=head.z;u.ux=up.x;u.uy=up.y;u.uz=up.z;u.on=on??mission.room[0];
        if(u.kin.fly){u.vx=head.x*.3;u.vz=head.z*.3;}
        if(u.kin.chain){
            u.trail=new Trail();var side=Vector3.Cross(up,head);u.trail.Lay(u.size*1.02,u.x,u.y,u.z,u.hx,u.hy,u.hz,up.x,up.y,up.z);
            Vector3 Way(float s)=>at-head*s+side*(Mathf.Sin(s/(float)u.size*(breed==8?11:5))*(float)u.size*(breed==8?.075f:.06f));
            for(int i=200;i>=0;i--){var p=Way(i/200f*1.3f*(float)u.size)-Way(0)+at;u.trail.Go(p.x,p.y,p.z,up.x,up.y,up.z);}
        }
        solo.units.Add(u);return u;
    }
    void Aim(float down,float turn=0){tilt=down;yaw=turn;transform.rotation=Quaternion.Euler(down,turn,0);}
    void Empty(){ClearUnits();solo.units.Clear();solo.blights.Clear();((Mission)solo).spits.Clear();DropSpits();}
    // Everything moves on in the picture but the rules stand still.
    IEnumerator Act(Unit u,float seconds,bool goes){
        for(float t=0;t<seconds;t+=Time.deltaTime){
            u.age+=Mathf.RoundToInt(Time.deltaTime*120);u.creep=goes?u.kin.speed:0;if(goes)u.gait+=u.creep*Time.deltaTime/Math.Max(.02,u.kin.stride*u.size);
            DrawUnits();DrawSpits();yield return null;
        }
    }
    IEnumerator Creatures(){
        var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-only");var only=at<0?Enumerable.Range(1,12).ToArray():args[at+1].Split(',').Select(int.Parse).ToArray();
        OwnAll();quest=story.quests.First(q=>q.id=="3-1");weapon=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(2.6f);levelAt=-99;var floor=mission.room[0];
        foreach(int b in only){
            var kin=solo.Kin(b);float s=(float)kin.size;string n=b.ToString("00");bool walks=!kin.fly;float wide=b==8?.62f:b==5||b==3||b==11?1.25f:1.15f,far=s*wide*1.9f;
            // Close: from the side of the head, from the side, from behind, from above.
            int k=0;foreach(float yaw in new[]{215f,270f,20f}){
                Empty();float down=walks?26:4;Aim(down);var look=transform.forward;var place=transform.position+look*far+(kin.chain?Quaternion.Euler(0,yaw,0)*Vector3.forward*s*.45f:Vector3.zero);
                var u=Stand(b,place,yaw);if(b==12||b==11&&k==0)u.stage=Stage.Patrol;yield return Act(u,.7f,true);yield return Picture(n+"-"+"abc"[k++]);
            }
            // One clean portrait: no hand and no signs.
            {
                Empty();Aim(walks?28:5);float yaw=b==8?235:215;
                var u=Stand(b,transform.position+transform.forward*far*(kin.chain?.95f:.92f)+(kin.chain?Quaternion.Euler(0,yaw,0)*Vector3.forward*s*.45f:Vector3.zero),yaw);yield return Act(u,.7f,true);
                enabled=false;rig.gameObject.SetActive(false);yield return Picture(n+"-portrait");      // the game stands still, so nothing is drawn over the picture
                enabled=true;rig.gameObject.SetActive(true);
            }
            // The threat, the blow, the hit and the end.
            {
                Empty();Aim(walks?24:4);var place=transform.position+transform.forward*far*1.15f;var u=Stand(b,place,180+(b==8||kin.chain?25:12));u.stage=Stage.Warn;u.since=u.age;u.lift=1;u.coil=b==8?1:0;float wait=(float)solo.Warning(u);u.lx=0;u.ly=0;u.lz=0;
                yield return Act(u,wait*.92f,false);yield return Picture(n+"-warn");
                u.stage=Stage.Attack;u.since=u.age;for(float t=0;t<.2f;t+=Time.deltaTime){u.stab=(kin.way=="strike"||kin.way=="claw"||kin.way=="grab"?1:0)*Mathf.Clamp01(t/.18f)*.45f;yield return Act(u,.001f,false);}
                yield return Picture(n+"-attack");u.stab=0;
                u.stage=Stage.Retreat;u.open=true;u.since=u.age;yield return Act(u,.9f,false);Wound(u,sightAt=new Vector3((float)u.x,(float)u.y,(float)u.z),10,false);yield return Act(u,.08f,false);yield return Picture(n+"-hit");
                u.stage=Stage.Down;solo.units.Remove(u);Aim(walks?46:38);yield return Hold(kin.chain?.75f:.62f);yield return Picture(n+"-dead");
            }
            // In the room: on its real surface, near and far.
            foreach(float d in new[]{1.2f,2.4f}){
                Empty();Aim(walks?Mathf.Atan2(1.5f,d)*Mathf.Rad2Deg*.92f:2);var u=Stand(b,walks?new Vector3(.1f,(float)floor.y,d):new Vector3(.1f,.05f,d),205,floor);yield return Act(u,.8f,true);yield return Picture(n+(d<2?"-near":"-far"));
            }
            if(kin.walls||kin.lands>0){Empty();Aim(0);var wall=mission.room[1];var u=Stand(b,new Vector3(.05f,.05f,(float)wall.z),35,wall);if(kin.lands>0){u.stage=Stage.Rest;}yield return Act(u,1.2f,kin.walls);yield return Picture(n+"-wall");}
        }
        Empty();bare=false;ExitGame();
    }
    // 5, 10, 20, 30 creatures of all kinds that live by their rules, all in front of the camera; the game itself never has more than 16 beside each other.
    IEnumerator Stress(){
        OwnAll();QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;progress.Settle(story,shop,life);
        quest=story.quests.First(q=>q.id=="3-1");weapon=2;StartSolo(true);yield return new WaitForSeconds(2.6f);levelAt=-99;var floor=mission.room[0];Aim(24);
        Note("before: "+Memory());
        foreach(int many in new[]{1,5,10,20,30}){
            Empty();
            yield return Measure(many+" creatures of all kinds",6,n=>{
                solo.hp=100;solo.webUntil=solo.dustUntil=solo.venomUntil=0;page=Page.Game;Aim(24);
                if(solo.units.Count>=many)return;
                for(int k=solo.units.Count;k<many;k++){
                    int b=many==1?4:k%12+1;var kin=solo.Kin(b);if(kin.danger==5&&k>=12)b=1+k%4;kin=solo.Kin(b);float side=(k*.618f%1-.5f)*2.4f,far=1.3f+k*.37f%1.6f;
                    var u=Stand(b,kin.fly?new Vector3(side,-.2f+k%3*.25f,far):new Vector3(side,(float)floor.y,far),k*77,floor);u.gx=u.x;u.gy=u.y;u.gz=u.z;u.turnAt=0;u.next=int.MaxValue;
                }
            });
            if(many==10||many==30)yield return Picture("stress"+many);
        }
        Empty();ExitGame();page=Page.Home;Application.Quit();
    }
    // The real game, played by the bot, one picture of every species that comes, with the screen of the player.
    IEnumerator Wild(){
        OwnAll();var seen=new System.Collections.Generic.HashSet<string>();
        foreach(string id in new[]{"2-3","3-1","3-2","3-4","survival","2-5"}){
            quest=story.quests.Concat(modes.quests).First(q=>q.id==id);weapon=id=="3-2"?Emitter.Swatter:id=="survival"?2:4;StartSolo(true);while(!rig.Shows(weapon))yield return null;float began=Time.time,shot=0;int last=0;
            while(page!=Page.Result&&Time.time-began<42){
                if(page==Page.Pause)page=Page.Game;solo.hp=Math.Max(solo.hp,70);if(mission.resting)mission.NextRoom(true);
                if(quest.champion>0&&mission.wave<mission.quest.waves.Length&&Time.time-began>12&&!mission.units.Any(q=>q.Chief))foreach(var q in solo.units.ToArray())if(q.kind<4&&q.stage!=Stage.Spawn)q.hp=1;
                var u=solo.units.Where(q=>q.stage!=Stage.Spawn&&q.kind!=Mission.Nest).OrderBy(q=>(q.breed>0?0:2)+(q.stage==Stage.Attack||q.stage==Stage.Warn?0:1)+(seen.Contains(id+q.breed)?3:0)).ThenBy(q=>q.offset).FirstOrDefault();
                if(u!=null){
                    float f=1-Mathf.Exp(-6*Time.deltaTime);var p=new Vector3((float)u.x,(float)u.y,(float)u.z)-transform.position;yaw=Mathf.LerpAngle(yaw,Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg,f);tilt=Mathf.Lerp(tilt,-Mathf.Atan2(p.y,new Vector2(p.x,p.z).magnitude)*Mathf.Rad2Deg,f);
                    if(ammo==0&&!Reloading&&!Melee)Recharge();else if(Time.time>shot&&Sight()!=null&&u.age>300){Trigger();shot=Time.time+.55f;}
                    if(u.breed>0&&u.age>200&&p.magnitude<3&&Vector3.Angle(p,transform.forward)<14&&(u.stage==Stage.Warn||u.stage==Stage.Patrol&&u.age>420)&&seen.Add(id+u.breed)){yield return Picture("w-"+id+"-"+u.breed.ToString("00"));last++;}
                }
                yield return null;
            }
            ExitGame();yield return new WaitForSeconds(.5f);
        }
    }
}
#endif
