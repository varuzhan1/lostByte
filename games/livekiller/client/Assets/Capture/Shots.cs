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
            ru=russian;lang=ru?"ru":"en-US";taken.Clear();feed.Stand=true;weapon=0;Directory.CreateDirectory(Path.Combine(folder,lang));
            if(Array.IndexOf(args,"-bench")>=0){yield return Bench();yield break;}
            if(Array.IndexOf(args,"-long")>=0){yield return Long(float.Parse(args[Array.IndexOf(args,"-long")+1]));yield break;}
            if(Array.IndexOf(args,"-rooms")>=0){OwnAll();yield return Rooms(args[Array.IndexOf(args,"-rooms")+1]);continue;}
            if(Array.IndexOf(args,"-story")>=0){yield return Chapter();continue;}
            if(Array.IndexOf(args,"-moods")>=0){quest=story.quests[0];weapon=viewing=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(3);levelAt=-99;yield return Moods();bare=false;ExitGame();continue;}
            if(Array.IndexOf(args,"-room")>=0){yield return Furnished();continue;}
            if(Array.IndexOf(args,"-detail")>=0){yield return Detail();continue;}
            if(Array.IndexOf(args,"-new")>=0){yield return Fresh();continue;}
            if(Array.IndexOf(args,"-boss")>=0){yield return Bosses();continue;}
            if(Array.IndexOf(args,"-touch")>=0){yield return Clay();continue;}
            if(Array.IndexOf(args,"-full")>=0){yield return Kinds();continue;}
            OwnAll();
            weapon=4;page=Page.Home;while(!rig.Shows(4))yield return null;yield return new WaitForSeconds(1);yield return Snap("home");
            for(int i=0;i<config.weapons.Length;i++){weapon=viewing=i;page=Page.Gear;while(!rig.Shows(i))yield return null;yield return new WaitForSeconds(1.2f);yield return Snap("gear");}
            // For checking the layout, not for the store
            foreach(var p in new[]{Page.Options,Page.Credits}){page=p;yield return new WaitForSeconds(.6f);yield return Snap("page");}
            weapon=5;yield return Play(false);
            weapon=4;yield return Play(true);
            page=Page.Home;
        }
        Debug.Log("SHOTS DONE");Application.Quit();
    }
    // In memory only: the file of the player is never written by the camera man.
    void OwnAll(){progress.frozen=true;foreach(var g in shop.gates)if(!progress.guns.Contains(g.gun))progress.guns.Add(g.gun);foreach(var q in story.quests)if(progress.Stars(q.id)==0)progress.medals.Add(new Medal{id=q.id,stars=1});}
    IEnumerator Picture(string name){yield return new WaitForEndOfFrame();yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture(2);File.WriteAllBytes(Path.Combine(folder,lang,name+".png"),image.EncodeToPNG());Destroy(image);}
    // A fly that is held in its place by the camera man.
    Unit Hang(int kind,float x,float y,float z,float vx=0,float vy=0,float vz=0,Stage stage=Stage.Patrol){
        var u=new Unit(kind,solo.rules){x=x,y=y,z=z,vx=vx,vy=vy,vz=vz,age=200,stage=stage};solo.units.Add(u);return u;
    }
    IEnumerator Hold(float seconds){for(float t=0;t<seconds;t+=Time.deltaTime){DrawUnits();bloodClock+=Time.deltaTime;yield return null;}}
    // Flies over pictures of real rooms: the picture is drawn before everything else, exactly as the camera does it on a phone.
    IEnumerator Rooms(string from){
        OwnAll();quest=null;weapon=Emitter.Swatter;StartSolo(true);bare=Photo=true;levelAt=-99;yield return new WaitForSeconds(.5f);
        foreach(string file in Directory.GetFiles(from,"*.png")){
            var t=new Texture2D(2,2);t.LoadImage(File.ReadAllBytes(file));
            var buffer=new UnityEngine.Rendering.CommandBuffer();buffer.Blit(t,UnityEngine.Rendering.BuiltinRenderTextureType.CameraTarget);
            view.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);
            ClearUnits();solo.units.Clear();
            Hang(0,-.45f,.10f,.95f,.9f,0,-.2f);Hang(1,-.30f,.42f,1.4f,-.8f,.1f,-.6f);Hang(2,.10f,.18f,1.1f,-.5f,0,-.9f);Hang(3,.55f,.30f,1.3f,.3f,.2f,-.8f);Hang(1,.55f,.65f,2.4f,-1,0,0);Hang(3,-.95f,.30f,2.5f,.6f,0,.4f);
            yield return Hold(.8f);yield return Picture("room-"+Path.GetFileNameWithoutExtension(file));
            view.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);
        }
        ClearUnits();solo.units.Clear();Photo=bare=false;
    }
    // Who attacks and how: calm, aggressive, infected, side by side: in the air, from the front before the dive, and from behind.
    IEnumerator Moods(){
        void Clear(){ClearUnits();solo.units.Clear();}
        for(int n=0;n<3;n++){
            Clear();for(int k=0;k<3;k++){var f=Hang(k==2?1:0,-.62f+k*.31f,.08f,.80f,.4f,0,n==2?.9f:-.5f,n==1?Stage.Warn:Stage.Patrol);f.mood=k;f.since=f.age-60;}
            yield return Hold(1);yield return Picture(new[]{"moods","moods-attack","moods-back"}[n]);
        }
    }
    // The same flies with the detail that iPhone had in build 15 (thresholds .30/.10 at a bias of .7 equal .13/.045 at .305) and with the detail of now.
    IEnumerator Detail(){
        quest=story.quests[0];weapon=viewing=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(3);levelAt=-99;
        float now=QualitySettings.lodBias;Debug.Log("DETAIL bias "+now+", level "+effective);
        foreach(float far in new[]{.6f,.8f,1.2f,1.8f,2.4f})foreach(bool old in new[]{true,false}){
            ClearUnits();solo.units.Clear();QualitySettings.lodBias=old?.305f:now;
            for(int k=0;k<7;k++)Hang(k,(k-3)*.26f*far,k>3?.05f:.12f*far,far,.4f,0,-.5f);
            yield return Hold(1.3f);yield return Picture("d"+Mathf.RoundToInt(far*100).ToString("000")+(old?"-15":"-now"));
        }
        QualitySettings.lodBias=now;bare=false;ExitGame();
    }
    // Every kind in the air, landing, sitting and killed, the nest, a dark and a bright room, the attacks of the bosses, the first page.
    IEnumerator Bosses(){
        OwnAll();weapon=viewing=4;page=Page.Home;while(!rig.Shows(4))yield return null;yield return new WaitForSeconds(1);yield return Picture("b0-home");
        void Clear(){ClearUnits();solo.units.Clear();}
        quest=story.quests[2];weapon=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(3);levelAt=-99;
        Unit Sit(int k,double x,double y,double z,int wall){var u=new Unit(k,solo.rules){x=x,y=y,z=z,age=300,stage=Stage.Rest,on=mission.room[wall]};solo.units.Add(u);return u;}
        for(int k=0;k<7;k++){
            float s=(float)new Unit(k,solo.rules).size;
            if(k!=5){Clear();Hang(k,-s*.8f,.02f,s*2.4f,.55f,.05f,-.5f);var o=Hang(k,s*.8f,.02f,s*2.4f,-.6f,0,.1f);o.open=k==6;yield return Hold(1.2f);yield return Picture("b1-air"+k);}
            else{Clear();var n=new Unit(k,solo.rules){x=0,y=0,z=Surface.Half,age=300,stage=Stage.Rest,on=mission.room[1],brood=9,skin=Mission.NestWet};solo.units.Add(n);yield return Hold(1);yield return Picture("b1-nest");}
        }
        Clear();for(int k=0;k<5;k++)Sit(k,-.6+.3*k,-.05,Surface.Half,1);yield return Hold(1.5f);yield return Picture("b2-wall");
        Clear();tilt=55;transform.rotation=Quaternion.Euler(55,0,0);for(int k=0;k<5;k++)Sit(k,-.4+.2*k,Surface.Floor,.95,0);yield return Hold(1.5f);yield return Picture("b2-floor");tilt=0;transform.rotation=Quaternion.identity;
        foreach(float d in new[]{0f,.5f,1f}){dim=d;Clear();for(int k=0;k<5;k++)Hang(k,-.6f+.3f*k,.05f,1.1f,.4f,0,-.5f);yield return Hold(1.6f);yield return Picture("b3-light"+(int)(d*10));}dim=-1;
        yield return Hold(1);bare=false;ExitGame();
        foreach(string id in new[]{"1-5","2-5","3-5"}){
            quest=story.quests.First(q=>q.id==id);weapon=0;StartSolo(true);float began=Time.time,turn=0;int seen=0;bool air=false;
            while(page!=Page.Result&&Time.time-began<45&&seen<3){
                if(page==Page.Pause)page=Page.Game;
                solo.hp=100;foreach(var u in solo.units.ToArray())if(u.kind<Mission.Nest)solo.units.Remove(u);
                var b=mission.boss;if(b!=null){
                    bool own=mission.act!=Mission.Plain||mission.spits.Count>0;
                    if(!own||id!="2-5"){yaw=Mathf.Atan2((float)b.x,(float)b.z)*Mathf.Rad2Deg;tilt=-Mathf.Atan2((float)b.y,new Vector2((float)b.x,(float)b.z).magnitude)*Mathf.Rad2Deg;}
                    turn=own?turn+Time.deltaTime:0;
                    if(turn>.7f&&!air){air=true;yield return Picture("b4-"+id+"-"+seen++);}
                    if(mission.spits.Count>0&&mission.spits[0].age>45&&seen<3){yield return Picture("b4-"+id+"-spit");seen=3;}
                    if(!own)air=false;
                }
                yield return null;
            }
            Debug.Log("SHOTS boss "+id+" own attacks seen "+seen+" fps "+(1/Time.smoothDeltaTime).ToString("F0"));ExitGame();quest=null;
        }
    }
    // The arsenal with its button, nests on a wall, on the floor and close to the eye, their wounds, the fight without signs, the update.
    IEnumerator Clay(){
        progress=new Progress{version=Progress.Version,frozen=true,xp=700};OwnAll();progress.Settle(story,shop,life);progress.Dawn(Now);
        foreach(int g in new[]{4,Emitter.Swatter}){viewing=g;page=Page.Gear;while(!rig.Shows(g))yield return null;yield return new WaitForSeconds(.6f);yield return Picture("t1-gear"+g);}
        weapon=viewing=2;ownBuild=1;newBuild=2;page=Page.Home;yield return new WaitForSeconds(.3f);yield return Picture("t2-update");ownBuild=0;yield return new WaitForSeconds(.2f);
        page=Page.Controls;yield return new WaitForSeconds(.3f);yield return Picture("t3-controls");if(!ru)yield break;
        quest=story.quests[2];weapon=2;StartSolo(true);yield return new WaitForSeconds(3);levelAt=-99;bare=true;
        void Clear(){ClearUnits();solo.units.Clear();}
        Unit Nest(int wall,double x,double y,double z,int hp,int skin=Mission.NestWet){var n=new Unit(Mission.Nest,solo.rules){x=x,y=y,z=z,age=300,stage=Stage.Rest,on=mission.room[wall],brood=9,skin=skin};n.full=100;n.hp=hp;solo.units.Add(n);return n;}
        Clear();yaw=0;tilt=0;Nest(1,-1.0,.25,Surface.Half,100);Nest(1,0,.25,Surface.Half,100,Mission.NestPear);Nest(1,1.0,.25,Surface.Half,100,Mission.NestLeaf);yield return Hold(.8f);yield return Picture("t4-wall");
        Clear();yaw=62;Nest(1,2.2,.1,Surface.Half,100);yield return Hold(.8f);yield return Picture("t5-side");
        // Near the wall: every model whole, lightly, badly and almost broken, and the end.
        yaw=0;tilt=0;transform.rotation=Quaternion.identity;double close=1.05;var wallAt=mission.room[1].z;mission.room[1].z=close;
        for(int k=Mission.NestWet;k<=Mission.NestLeaf;k++){
            Clear();var four=new[]{Nest(1,-.54,.12,close,100,k),Nest(1,-.18,.12,close,75,k),Nest(1,.18,.12,close,45,k),Nest(1,.54,.12,close,12,k)};yield return Hold(1.4f);yield return Picture("t5-stages"+(k-6));
            four[3].stage=four[2].stage=Stage.Down;solo.units.Remove(four[3]);solo.units.Remove(four[2]);yield return Hold(.7f);yield return Picture("t5-break"+(k-6));yield return Hold(1.2f);yield return Picture("t5-broken"+(k-6));
        }
        mission.room[1].z=wallAt;
        Clear();yaw=0;tilt=48;transform.rotation=Quaternion.Euler(48,0,0);Nest(0,-.35,Surface.Floor,1.5,100);Nest(0,.35,Surface.Floor,1.4,30,Mission.NestLeaf);yield return Hold(.8f);yield return Picture("t6-floor");tilt=0;transform.rotation=Quaternion.identity;
        Clear();tilt=0;var hurt=Nest(1,0,.05,Surface.Half,100);yield return Hold(.6f);hurt.hp=60;Wound(hurt,new Vector3(0,.05f,(float)Surface.Half),20,false);yield return Hold(.12f);yield return Picture("t7-hit");
        Clear();Hang(0,-.4f,.1f,1.1f,.4f,0,-.5f,Stage.Warn).hp=8;Hang(1,.1f,.2f,1.2f,-.4f,0,-.5f);yield return Hold(.6f);yield return Picture("t8-clean");
        bare=false;ExitGame();quest=null;
    }
    // The rare kinds, the mutant, the cake, and the pages of the day, the modes and the career.
    IEnumerator Kinds(){
        clock=new DateTime(2026,12,30,12,0,0);progress=new Progress{version=Progress.Version,frozen=true,xp=1150,kills=212};OwnAll();progress.Settle(story,shop,life);progress.Dawn(Now);
        weapon=viewing=4;page=Page.Home;while(!rig.Shows(4))yield return null;yield return new WaitForSeconds(1);yield return Picture("p1-home");
        foreach(var p in new[]{Page.Day,Page.Modes,Page.Honours,Page.Profile,Page.Data,Page.Story}){page=p;yield return new WaitForSeconds(.3f);yield return Picture("p2-"+p);}
        viewing=0;OpenShop(Page.Workshop);yield return new WaitForSeconds(.5f);yield return Picture("p3-workshop");CloseShop();viewing=0;OpenShop(Page.Paint);
        for(int i=6;i<shop.skins.Length;i++){look=i;while(!rig.Shows(0))yield return null;yield return new WaitForSeconds(.5f);yield return Picture("p4-paint-"+shop.skins[i].id);}CloseShop();
        if(!ru)yield break;
        void Clear(){ClearUnits();solo.units.Clear();}
        quest=story.quests[0];weapon=Emitter.Swatter;StartSolo(true);bare=true;yield return new WaitForSeconds(2);levelAt=-99;
        for(int n=0;n<3;n++){
            Clear();for(int k=0;k<5;k++){var f=Hang(k%2,-.70f+k*.32f,k%2*.16f,.95f,.4f,0,n==2?.9f:-.5f,n==1?Stage.Warn:Stage.Patrol);f.mood=Unit.Gold+k;f.shell=k==1;f.since=f.age-60;f.offset=-9;}
            yield return Hold(1);yield return Picture("k"+n+"-kinds");
        }
        Clear();for(int k=0;k<4;k++){var f=Hang(1,-.55f+k*.36f,.08f,.80f,.4f,0,-.5f);f.mood=Unit.Ghost;f.offset=-9;f.age=360+k*16;}yield return Hold(.6f);yield return Picture("k3-ghosts");
        Clear();{var f=Hang(0,-.2f,.08f,.7f,.4f,0,-.5f);f.mood=Unit.Armour;f.shell=true;var g=Hang(0,.2f,.08f,.7f,.4f,0,-.5f);g.mood=Unit.Armour;g.shell=true;yield return Hold(.5f);g.shell=false;yield return Hold(.3f);yield return Picture("k4-shell");}
        bare=false;ExitGame();
        foreach(string id in new[]{"3-5","bosshunt","defend","survival"}){
            quest=story.quests.Concat(modes.quests).First(q=>q.id==id);weapon=0;StartSolo(true);yield return new WaitForSeconds(3.2f);
            if(id=="3-5"){for(int i=0;i<2;i++){var b=mission.boss;yaw=Mathf.Atan2((float)b.x,(float)b.z)*Mathf.Rad2Deg;tilt=-Mathf.Atan2((float)b.y,new Vector2((float)b.x,(float)b.z).magnitude)*Mathf.Rad2Deg;b.open=i==1;yield return new WaitForSeconds(.35f);yield return Picture("m-mutant"+i);}}
            else if(id=="defend"){
                yaw=Mathf.Atan2((float)mission.cake.x,(float)mission.cake.z)*Mathf.Rad2Deg;tilt=38;
                float began=Time.time;while(Time.time-began<25&&!mission.units.Any(u=>u.eats&&u.stage==Stage.Rest)){solo.hp=100;yield return null;}yield return Picture("m-cake");
                began=Time.time;while(Time.time-began<14){solo.hp=100;yield return null;}yield return Picture("m-cake-eaten");
            }else yield return Picture("m-"+id);
            yield return new WaitForSeconds(id=="survival"?6:0);if(id=="survival"){solo.hp=1;solo.kits=0;float began=Time.time;while(page==Page.Game&&Time.time-began<40)yield return null;yield return new WaitForSeconds(.5f);yield return Picture("m-result");}
            ExitGame();quest=null;
        }
    }
    // What is new for the player: the first level with the swatter, distances, a hit, the closed arsenal, the reward.
    IEnumerator Fresh(){
        progress=new Progress{version=Progress.Version,frozen=true};weapon=viewing=Emitter.Swatter;chosen=0;
        page=Page.Home;while(!rig.Shows(weapon))yield return null;yield return new WaitForSeconds(1);yield return Picture("01-home");
        page=Page.Story;yield return new WaitForSeconds(.4f);yield return Picture("02-campaign");
        page=Page.Gear;yield return new WaitForSeconds(1);yield return Picture("03-arsenal-swatter");
        viewing=8;while(!rig.Shows(8))yield return null;yield return new WaitForSeconds(1);yield return Picture("04-arsenal-locked");
        quest=story.quests[0];weapon=viewing=Emitter.Swatter;StartSolo(true);yield return new WaitForSeconds(1);yield return Picture("05-level1-title");
        bare=true;levelAt=-99;
        void Clear(){ClearUnits();solo.units.Clear();}
        Clear();Hang(0,.15f,.25f,3,.8f,0,-.3f);yield return Hold(.9f);yield return Picture("06-far");
        Clear();Hang(0,.10f,.12f,1.4f,.7f,.1f,-.5f);yield return Hold(.9f);yield return Picture("07-middle");
        Clear();Hang(0,.02f,.06f,.55f,.3f,.1f,-.4f);yield return Hold(.9f);yield return Picture("08-near");
        Clear();Hang(0,-.05f,.08f,.42f,0,-.2f,-2.4f,Stage.Attack);yield return Hold(.6f);yield return Picture("09-attack");
        Clear();Hang(0,-.5f,.2f,1.2f,.8f,0,-.2f);Hang(1,.3f,.35f,1.5f,-.7f,.1f,-.2f);Hang(0,.75f,.1f,1.9f,-.9f,0,0);Hang(3,-.2f,.5f,2.2f,.3f,.1f,-.9f);Hang(2,.05f,.05f,1.7f,.3f,0,-1);yield return Hold(.9f);yield return Picture("10-several");
        // One real blow: the net comes down on the fly.
        Clear();Match.Net(.8,out double x,out double y,out double z);var u=Hang(0,(float)x,(float)y,(float)z,.4f,0,-.6f);yield return Hold(.5f);
        rig.Swing();yield return Hold(.05f);yield return Picture("11-swing");yield return Hold(.7f);rig.Swing();Time.captureFramerate=60;for(int i=0;i<13;i++){DrawUnits();yield return null;}
        u.stage=Stage.Down;Wound(u,new Vector3((float)u.x,(float)u.y,(float)u.z),10,true);rig.Contact();solo.units.Remove(u);yield return null;DrawUnits();yield return Picture("12-hit");
        yield return Hold(.12f);yield return Picture("13-blood");yield return Hold(.55f);yield return Picture("14-blood-fades");Time.captureFramerate=0;yield return Hold(2);
        yield return Moods();
        // Traces on a wall, near and far.
        Clear();if(!traces)traces=Marks.Make();for(int i=0;i<6;i++){traces.Add(new Vector3(-.5f+.2f*i,.15f*(i%2),2.2f),Vector3.back,i%2==0?Vector3.forward:new Vector3(.95f,0,.3f),i/5f);yield return Hold(.12f);}
        yield return Picture("traces-new");yield return Hold(1.2f);yield return Picture("traces");traces.Clear();
        // The medkit of a cleared room.
        {var kit=Forge.Kit();kit.transform.position=new Vector3(.1f,-.35f,1.1f);kit.transform.rotation=Quaternion.LookRotation(new Vector3(.1f,0,1));yield return Hold(.2f);yield return Picture("medkit");Destroy(kit);}
        // Every kind near the eye, with the shader of the game.
        OwnAll();
        for(int k=0;k<7;k++){Clear();float s=(float)new Unit(k,solo.rules).size;Hang(k,-s*.25f,k==5?-.1f:.02f,s*2.1f,k==6?.3f:.55f,.05f,-.8f);yield return Hold(1.1f);yield return Picture("kind-"+k);}
        Clear();bare=false;
        quest=story.quests[0];hits=6;shots=8;hp=90;solo.outcome=1;score=70;Finish(1);yield return new WaitForSeconds(.4f);yield return Picture("15-result");
        reward=0;rewardAt=Time.unscaledTime+99;while(!rig.Shows(0)){page=Page.Reward;rewardFrom=Time.unscaledTime;opened=false;yield return null;}
        ShowReward();yield return new WaitForSeconds(.8f);yield return Picture("16-reward-closed");yield return new WaitForSeconds(.55f);yield return Picture("17-reward-opens");yield return new WaitForSeconds(1);yield return Picture("18-reward");
        // The workshop, the paints, the choice after a room.
        prizes.Clear();reward=-1;progress.xp=1500;progress.kills=80;progress.sick=30;progress.hard=3;
        foreach(int g in new[]{10,4}){
            viewing=g;page=Page.Gear;while(!rig.Shows(g))yield return null;yield return new WaitForSeconds(.8f);yield return Picture("shop-arsenal-"+g);
            OpenShop(Page.Workshop);yield return new WaitForSeconds(.3f);yield return Picture("shop-improve-"+g);CloseShop();
            OpenShop(Page.Paint);for(int i=0;i<shop.skins.Length;i++){look=i;yield return new WaitForSeconds(.5f);yield return Picture("shop-paint-"+g+"-"+shop.skins[i].id);}CloseShop();
        }
        quest=System.Array.Find(story.quests,q=>q.id=="1-3");weapon=viewing=0;StartSolo(true);yield return new WaitForSeconds(1);foreach(var one in solo.units)one.mood=0;solo.hp=55;hp=previousHp=55;yield return new WaitForSeconds(2);yield return Picture("room-hud");
        while(!mission.resting&&!solo.done){solo.hp=Mathf.Max(solo.hp,60);solo.rounds[weapon]=9;var aimed=solo.units.FirstOrDefault(q=>q.stage!=Stage.Spawn);if(aimed!=null&&solo.cooldown==0)solo.Fire(aimed);yield return null;}
        yield return new WaitForSeconds(.5f);yield return Picture("room-cleared");solo.hp=55;Between(Walk.Rest);yield return new WaitForSeconds(.3f);yield return Picture("room-choice");
        Between(Walk.Move);yield return new WaitForSeconds(.3f);yield return Picture("room-walk");Between(Walk.Scan);yield return new WaitForSeconds(.3f);yield return Picture("room-scan");
        ExitGame();quest=null;page=Page.Home;
        weapon=0;reward=-1;chosen=1;quest=story.quests[1];StartSolo(true);yield return new WaitForSeconds(1);yield return Picture("19-level2-title");
        ExitGame();quest=null;
    }
    // The story: the page of the chapter, then every mission; the bot waits a little so that the flies can sit down.
    IEnumerator Chapter(){
        page=Page.Home;yield return new WaitForSeconds(1.2f);yield return Snap("home");
        page=Page.Story;yield return new WaitForSeconds(.6f);yield return Snap("story");
        foreach(var q in story.quests){
            quest=q;weapon=q.number<4?q.number*2-1:4;StartSolo(true);float began=Time.time,last=0;int n=0;yield return new WaitForSeconds(.9f);yield return Snap(q.id+"-title");
            while(page!=Page.Result&&Time.time-began<75){
                if(page==Page.Pause)page=Page.Game;
                if(page==Page.Zone){yield return Snap(q.id+"-room");Stay(mission);}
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
        taken.TryGetValue(name,out int n);if(n>=(name=="gear"?11:6))yield break;taken[name]=n+1;
        yield return new WaitForEndOfFrame();
        var image=ScreenCapture.CaptureScreenshotAsTexture(2);File.WriteAllBytes(Path.Combine(folder,lang,name+n+".png"),image.EncodeToPNG());Destroy(image);
    }
}
#endif
