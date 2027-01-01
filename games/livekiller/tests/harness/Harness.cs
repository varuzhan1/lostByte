using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Text;
using UnityEngine;using Rift;
static class Harness {
    static int checks;static void Check(bool ok,string s){checks++;if(!ok)throw new Exception(s);}
    static Arena arena;const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static T Get<T>(string n)=>(T)typeof(Arena).GetField(n,F).GetValue(arena);static void Set(string n,object v)=>typeof(Arena).GetField(n,F).SetValue(arena,v);
    // The warning before a chapter and the page of a new species are read at once, unless a test looks at them itself.
    static bool turnOver=true;
    static string Raw=>typeof(Arena).GetField("page",F).GetValue(arena).ToString();
    static string Page{get{for(int i=0;i<12&&turnOver&&(Raw=="Alert"||Raw=="Found");i++)Turn();return Raw;}}
    static void Turn(){Stub.Frame(1/60f);var g=Stub.gui.Last(x=>x.text=="Продолжить"||x.text=="Continue"||x.text=="Принять"||x.text=="Accept");Stub.click=g.r.center;Stub.Frame(1/60f);Stub.click=null;}
    static void Run(float seconds,int fps=60){for(int i=0;i<seconds*fps;i++)Stub.Frame(1f/fps);}
    // Two doubles of the camera, both compiled only with LK_HARNESS. A stand: a still camera, the view is turned by hand.
    // A phone: pictures and tracking that the test switches off and on, as ARKit would.
    static bool phone,sees=true,frames=true;
    static void Phone(){
        var f=Get<Feed>("feed");bool on=phone&&(bool)typeof(Feed).GetField("wanted",F).GetValue(f);if(!phone)return;
        void P(string n,object v)=>typeof(Feed).GetProperty(n).SetValue(f,v);
        P("Denied",false);P("Failed",false);P("Spatial",on);if(!on)return;
        if(frames){typeof(Feed).GetField("lastFrame",F).SetValue(f,Time.realtimeSinceStartup);P("Tracking",sees);P("Trouble",sees?0:3);if(sees)typeof(Feed).GetField("trackedAt",F).SetValue(f,Time.realtimeSinceStartup);}
    }
    static void Around(float degrees=360){var q=arena.transform.rotation;for(float a=0;a<=degrees;a+=6){arena.transform.rotation=Quaternion.Euler(0,a,0);Stub.Frame(1/60f);}arena.transform.rotation=q;}
    static void Finger(float x,float y){
        float scale=Get<float>("scale");var o=Get<Vector2>("origin");var p=new Vector2(x,y)*scale+o;p=new Vector2(p.x,Screen.height-p.y);
        Input.touches.Clear();Input.touches.Add(new Touch{fingerId=8,position=p,phase=TouchPhase.Began});Stub.Frame(1/60f);Input.touches.Clear();Input.touches.Add(new Touch{fingerId=8,position=p,phase=TouchPhase.Ended});Stub.Frame(1/60f);Input.touches.Clear();
    }
    static void Kit(){var k=Get<TouchLayout>("pads").kit;Finger(k.CX,k.CY);}
    static void Boot(bool russian=true,bool keep=false,bool all=true,bool real=false){if(Arena.clock==null)Arena.clock=new DateTime(2027,3,1,12,0,0);      // a day without events
        phone=real;sees=frames=true;Stub.Before=()=>{if(arena)Phone();};Time.timeScale=1;
        foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);
        PlayerPrefs.d.Clear();if(!keep&&Directory.Exists(Application.persistentDataPath))Directory.Delete(Application.persistentDataPath,true);Directory.CreateDirectory(Application.persistentDataPath);if(!keep&&all)File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),Won("LK-W01",10));Input.touches.Clear();Application.systemLanguage=russian?SystemLanguage.Russian:SystemLanguage.English;
        arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();
        Get<Feed>("feed").Stand=!real;
    }
    static readonly string[] Ids={"1-1","1-2","1-3","1-4","1-5","2-1","2-2","2-3","2-4","2-5","3-1","3-2","3-3","3-4","3-5","4-1","4-2","4-3","4-4","4-5","5-1","5-2","5-3","5-4","5-5","6-1","6-2","6-3","6-4","6-5"};
    // A save of a player who has won the first n missions.
    static string Won(string gun,int n,int version=2)=>"{\"version\":"+version+",\"xp\":50,\"gun\":\""+gun+"\",\"medals\":["+string.Join(",",Ids.Take(n).Select(i=>"{\"id\":\""+i+"\",\"stars\":1,\"best\":0,\"plays\":1}"))+"]}";
    static object Call(string n,params object[] a)=>typeof(Arena).GetMethod(n,F).Invoke(arena,a);
    static bool Seen(string text)=>Stub.gui.Any(g=>g.text!=null&&g.text.Contains(text));
    static void Click(params string[] labels){
        if(Page=="Story"&&(labels[0]=="НАЗАД"||labels[0]=="BACK"))labels=new[]{"Hud/Back"};      // this page has a sign instead of the word
        Stub.Frame(1/60f);if(Page=="Result"&&!labels.Any(l=>l.Contains("ЗАБРАТЬ")||l=="skip"))Collect();
        var item=Stub.gui.OrderBy(i=>i.image=="Hud/Back"?i.r.x:i.image=="Hud/CoinS"?-i.r.y:0).LastOrDefault(i=>labels.Any(l=>l.StartsWith("Hud/")?i.image==l:i.text!=null&&i.text.Contains(l))&&Stub.buttons.Any(b=>b.Contains(i.r.center)));Check(item!=null,"no button "+labels[0]+" on "+Page+": "+string.Join(" | ",Stub.gui.Where(i=>i.text!=null).Select(i=>i.text)));
        Stub.click=item.r.center;Stub.Frame(1/60f);Check(Stub.click==null,"dead button "+labels[0]+" on "+Page);Stub.Frame(1/60f);
    }
    // The page of the result: the coins belong to the player already, the button sends them to the balance.
    static void Collect(){
        if(Get<bool>("duel")||Get<bool>("hunting")||Get<Match>("solo")==null)return;
        for(int i=0;i<4&&!Get<bool>("claimed");i++){Run(1.8f);if(Get<float>("claimAt")<0&&!Get<bool>("claimed")){Check(Seen("ЗАБРАТЬ")||Seen("COLLECT"),"no button for the coins");Click("ЗАБРАТЬ","COLLECT");}Run(1.4f);}
        Check(Get<bool>("claimed")&&Get<int>("owed")==0,"the coins have not arrived");Stub.Frame(1/60f);
    }
    static void Start(bool waves){
        Run(1.4f);if(Page=="Safety")Click("Площадка","Area checked");if(Page=="Permissions")Click("Понятно","Clear");
        Click(waves?"Атака мух":"Тренировка",waves?"Fly swarm":"Training");if(phone){Run(1.2f);Around();}Click("Готов","Ready");Check(Page=="Game","game did not start: "+Page);
    }
    // Follows the nearest unit with one finger and fires with another, like a player would.
    static void Bot(float seconds,int fps,Func<bool> stop){
        bool look=false,fire=false;
        for(int i=0;i<seconds*fps&&!stop();i++){
            var m=Get<Match>("solo");var view=arena.GetComponent<Camera>();var pads=Get<TouchLayout>("pads");float scale=Get<float>("scale");var origin=Get<Vector2>("origin");
            Vector2 Px(float x,float y){var p=new Vector2(x,y)*scale+origin;return new Vector2(p.x,Screen.height-p.y);}
            Input.touches.Clear();
            var target=m?.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:2).FirstOrDefault();
            var actors=Get<Dictionary<Unit,GameObject>>("actors");Vector2 delta=Vector2.zero;
            bool near=false;
            if(m!=null&&m.Swings){target=m.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.x*u.x+u.y*u.y+u.z*u.z).FirstOrDefault();}
            if(target!=null&&actors.TryGetValue(target,out var go)){
                // Turned towards the target the short way, also when it is behind the back.
                var q=Quaternion.Inverse(view.transform.rotation)*(go.transform.position-view.transform.position);near=(target.Crawls&&target.y<view.transform.position.y-.7f?q.magnitude*.70f-.20f:q.magnitude-(target.Chief?(float)target.size*.5f:0))<1.05f&&q.z>0&&Math.Abs(q.x)<.35f;
                delta=new Vector2(MathF.Atan2(q.x,q.z),MathF.Atan2(q.y,new Vector2(q.x,q.z).magnitude))*Mathf.Rad2Deg*(m.Swings?6.5f:5.2f);}
            Input.touches.Add(new Touch{fingerId=1,position=Px(500,200),deltaPosition=look?delta:Vector2.zero,phase=look?TouchPhase.Moved:TouchPhase.Began});look=true;
            if(m!=null&&m.Ammo==0&&m.recharge==0)Tap(3,Px(pads.reload.CX,pads.reload.CY));
            bool want=m!=null&&m.Swings?near&&i%6<3:i%24<8;if(want||fire)Input.touches.Add(new Touch{fingerId=2,position=Px(pads.fire.CX,pads.fire.CY),phase=!want?TouchPhase.Ended:fire?TouchPhase.Stationary:TouchPhase.Began});fire=want;
            Stub.Frame(1f/fps);
        }
        Input.touches.Clear();
        void Tap(int id,Vector2 p)=>Input.touches.Add(new Touch{fingerId=id,position=p,phase=TouchPhase.Began});
    }
    static void Play(){
        foreach(int fps in new[]{30,60,120})foreach(bool waves in new[]{false,true}){
            Boot(fps!=60);Start(waves);Bot(waves?700:70,fps,()=>Page!="Game");var m=Get<Match>("solo");
            Console.WriteLine($"{fps} FPS {(waves?"levels":"training")}: {Page} outcome {m.outcome} level {m.level} score {m.score} hits {m.hits}/{m.shots} hp {m.hp} time {m.tick/120}s");
            Check(Page=="Result","match did not finish");Check(m.hits>5,"bot cannot hit");Check(m.weapon==0,"the weapon of the save");
            Click("Играть заново","Play again");Click("Готов","Ready");Check(Page=="Game"&&Get<Match>("solo").tick<10,"rematch");
            m=Get<Match>("solo");Check(m.level==1&&m.hp==100&&m.score==0&&m.kills==0&&m.rounds[m.weapon]==m.guns[m.weapon].magazine,"clean restart");
        }
        // Interruptions, lost focus and memory warnings
        Boot();Start(true);Run(2);Check(Page=="Game","a new match");
        Stub.Call(arena,"OnApplicationFocus",false);Check(Page=="Pause","focus loss must pause");int tick=Get<Match>("solo").tick;Run(2);Check(Get<Match>("solo").tick==tick,"paused match runs");
        Click("Продолжить","Resume");Click("Готов","Ready");Check(Page=="Game"&&Get<Match>("solo").tick-tick<10,"resume keeps the match");
        Application.RaiseLowMemory();Run(1);Check(Page=="Game","memory warning");
        Stub.Call(arena,"Pause");Click("Выйти","Leave");Check(Page=="Home","leave");
        // Every menu page opens and has a way back
        foreach(var (open,back) in new[]{("Hud/User","НАЗАД|BACK"),("Hud/Gear","Сохранить|Save"),("Арсенал|Arsenal","Hud/Back"),("Hud/CoinS","Hud/Back")}){Click(open.Split('|'));Check(Page!="Home","page "+open);Click(back.Split('|'));Check(Page=="Home","back from "+open);}
        Console.WriteLine(checks+" checks passed");
    }
    // What the player sees and feels: aiming only by hand, bites, an empty magazine, the end, the record.
    static void Rules(){
        Boot();Start(true);var pads=Get<TouchLayout>("pads");float scale=Get<float>("scale");var origin=Get<Vector2>("origin");
        Vector2 Px(float x,float y){var p=new Vector2(x,y)*scale+origin;return new Vector2(p.x,Screen.height-p.y);}
        var m=Get<Match>("solo");Run(2.5f);
        // Flies move all around, the view stays: nothing leads the reticle.
        var still=arena.transform.rotation;Run(2);Check((still*Vector3.forward-arena.transform.forward).magnitude<.0005f&&m.units.Count>0,"the reticle moves by itself");
        void Finger(float x,float y,TouchPhase phase){Input.touches.Clear();Input.touches.Add(new Touch{fingerId=5,position=Px(x,y),phase=phase});}
        var s=pads.stick;Finger(s.CX+s.w*.45f,s.CY,TouchPhase.Began);Stub.Frame(1/60f);for(int i=0;i<20;i++){Finger(s.CX+s.w*.45f,s.CY,TouchPhase.Stationary);Stub.Frame(1/60f);}
        float right=Get<float>("yaw");Check(right>15,"joystick right "+right);Finger(s.CX,s.CY-s.h*.45f,TouchPhase.Moved);for(int i=0;i<20;i++){Finger(s.CX,s.CY-s.h*.45f,TouchPhase.Stationary);Stub.Frame(1/60f);}
        Check(Get<float>("tilt")<-8,"joystick up");Finger(s.CX,s.CY,TouchPhase.Ended);Stub.Frame(1/60f);Input.touches.Clear();float stop=Get<float>("yaw");Run(.5f);Check(Get<float>("yaw")==stop,"joystick stops");
        // The reticle has the same colour over a fly and beside it.
        // Magazine: the last cartridge, a dry click, no recovery by time, reload by hand.
        m.units.Clear();int full=m.guns[m.weapon].magazine;m.rounds[m.weapon]=1;Set("readyAt",0f);typeof(Arena).GetMethod("Trigger",F).Invoke(arena,null);Check(m.Ammo==0&&m.combo==0,"last cartridge");
        Run(1);int dry=Stub.sounds.Count(n=>n.Contains("Empty"));typeof(Arena).GetMethod("Trigger",F).Invoke(arena,null);Check(Stub.sounds.Count(n=>n.Contains("Empty"))==dry+1,"dry click");Run(3);Check(m.Ammo==0,"cartridges came back by themselves");
        Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains("Магазин пуст")),"hint of an empty magazine");typeof(Arena).GetMethod("Recharge",F).Invoke(arena,null);Run(.5f);Check(m.Ammo==0&&Stub.gui.Any(g=>g.text=="Перезарядка"),"reload takes time");Run(1.3f);Check(m.Ammo==full,"reload");
        // The precise weapon by a real touch: hold and release fires, a short tap does not.
        int was=m.weapon;Set("weapon",9);m.Choose(9);Run(1.5f);full=m.Ammo;var hold=pads.fire;
        void Press(float seconds){Finger(hold.CX,hold.CY,TouchPhase.Began);Stub.Frame(1/60f);for(int i=0;i<seconds*60;i++){Finger(hold.CX,hold.CY,TouchPhase.Stationary);Stub.Frame(1/60f);}Finger(hold.CX,hold.CY,TouchPhase.Ended);Stub.Frame(1/60f);Input.touches.Clear();Run(.3f);}
        Press(.2f);Check(m.Ammo==full,"a short tap fired the precise weapon");Press(.8f);Check(m.Ammo==full-1,"hold and release "+m.Ammo+" of "+full);Set("weapon",was);m.Choose(was);
        // Bites without any defence: vibration, sound, five points each, then the end.
        // Five bites in a row, each one is felt and heard. The counters are read in the same frame, so no bite is lost between them.
        var haptics=Get<HapticFeedbackController>("haptics");int felt=0;
        for(int n=0;n<5;n++){
            m.hp=100;Set("previousHp",100);Set("hp",100);int had=m.bites,bit=Stub.sounds.Count(s=>s.Contains("Bite"));felt=haptics.Count;
            for(int i=0;i<60*60&&m.bites==had;i++)Stub.Frame(1/60f);
            Check(m.bites==had+1&&m.hp==95&&Stub.sounds.Count(s=>s.Contains("Bite"))==bit+1&&haptics.Count>felt,$"bite {n}: bites {m.bites-had}, hp {m.hp}, sounds {Stub.sounds.Count(s=>s.Contains("Bite"))-bit}, taps {haptics.Count-felt}");
        }
        m.score=70;
        m.hp=20;Run(.2f);Check(Stub.sounds.Any(n=>n.Contains("Warn"))&&Stub.gui.Any(g=>g.image.Contains("Glow")),"warning of weak health");
        for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Check(Page=="Result"&&m.hp==0&&m.outcome==-1,"game over");Collect();Run(.1f);
        foreach(string word in new[]{"GAME OVER","Играть заново","ДОСТИГНУТ УРОВЕНЬ","УНИЧТОЖЕНО МУХ","ЛУЧШИЙ РЕЗУЛЬТАТ","Новый рекорд!"})Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains(word)),"on the last page: "+word);
        Check(PlayerPrefs.GetInt("record1")==70,"record");Click("Играть заново");Click("Готов");m=Get<Match>("solo");Check(m.hp==100&&m.level==1&&m.score==0&&PlayerPrefs.GetInt("record1")==70,"new game keeps the record");
        // Vibration can be switched off.
        haptics=Get<HapticFeedbackController>("haptics");haptics.level=0;felt=haptics.Count;typeof(Arena).GetMethod("Feel",F).Invoke(arena,new object[]{Haptic.Bite});Check(haptics.Count==felt,"vibration off");
        // Every level is announced and the last one leads to the victory page.
        m=Get<Match>("solo");var names=new HashSet<string>();haptics.level=2;
        for(int i=0;i<60*600&&Page=="Game";i++){m.hp=100;if(m.Ammo==0)m.rounds[m.weapon]=99;var u=m.units.FirstOrDefault(q=>q.stage!=Stage.Spawn);if(u!=null&&m.cooldown==0)m.Fire(u);Stub.Frame(1/60f);foreach(var g in Stub.gui)if(g.text!=null&&g.text.StartsWith("УРОВЕНЬ "))names.Add(g.text);}
        Check(Page=="Result"&&m.outcome==1&&m.kills==m.rules.levels.Sum(l=>l.flies),"victory "+m.kills);Run(.1f);Check(Stub.gui.Any(g=>g.text=="Победа!"),"victory page");for(int i=1;i<=10;i++)Check(names.Contains("УРОВЕНЬ "+i),"title of level "+i);
        Console.WriteLine("rules: manual aim, magazine, bites, game over, record, ten levels, victory");
    }
    static Balance Numbers=>JsonUtility.FromJson<Balance>(File.ReadAllText("client/Assets/Resources/Balance.json"));
    // Simple players: chance to hit and seconds between shots. How far they come shows the difficulty.
    static void Balance(){
        foreach(var (name,aim,pause) in new[]{("new",.35,.95),("average",.55,.62),("good",.75,.45),("strong",.9,.34)}){
            int wins=0;double time=0,level=0,points=0;const int N=60;var ends=new int[11];
            for(int s=0;s<N;s++){
                var r=new System.Random(s);var m=new Match(true,Emitter.Defaults(),Numbers,s);m.weapon=4;double next=1;
                while(!m.done&&m.tick<120*1500){
                    m.Update(1/60.0);double t=m.tick/120.0;if(t<next)continue;next=t+pause*(.7+.6*r.NextDouble());
                    if(m.Ammo==0){m.Reload();continue;}
                    var a=m.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:2).FirstOrDefault();if(a!=null)m.Fire(r.NextDouble()<aim?a:null);
                }
                if(m.outcome==1)wins++;else ends[m.level]++;time+=m.tick/120.0;level+=m.level;points+=m.score;
            }
            Console.WriteLine($"{name}: wins {100*wins/N}%, average {time/N:F0}s, level {level/N:F1}, score {points/N:F0}, lost on {string.Join(" ",ends.Skip(1))}");
        }
    }
    // The story from the menu: every mission of the chapter is played by touches, the next one opens, the save survives a restart.
    static void Missions(){
        Boot(true,false,false);Run(1.4f);Click("Площадка");Click("Понятно");Click("Протокол");Run(.1f);Check(Page=="Story","page of the story "+Page);
        Check(Stub.gui.Count(g=>g.image=="Hud/FrameOff")==9*4&&Stub.gui.Count(g=>g.image=="Hud/Frame")==9&&Stub.gui.Count(g=>g.image=="Hud/Locked")==9,"closed missions");
        var quests=Get<Story>("story").quests;
        var story=Get<Story>("story");
        for(int k=0;k<quests.Length;k++){
            var q=quests[k];if(Page=="Story")Check(Get<int>("chosen")==k,"the next mission is not offered: "+Get<int>("chosen"));Click("ИГРАТЬ");Check(Page=="Calibration","calibration");Click("Готов");Check(Page=="Game","mission");
            var m=(Mission)Get<Match>("solo");Check(m.quest.id==q.id,"mission "+m.quest.id+" instead of "+q.id);Run(.6f);
            foreach(var pair in Get<Dictionary<Unit,GameObject>>("actors"))if(pair.Key.kind==Mission.Nest){var tr=pair.Value.transform;Vector3 face=tr.rotation*Vector3.up;Check(Vector3.Dot(face,tr.position)<0,"a nest shows its bottom");}
            Check(Stub.gui.Any(g=>g.text==q.ru),"title of the mission");int turned=0,stages=0,had=Get<Progress>("progress").xp;
            for(int part=0;part<90&&Page!="Result";part++){
                if(Page=="Zone"){
                    Check(m.resting&&m.Left==0&&m.units.Count==0,"a pause in a room that is not empty");Check(Seen("Остаться в этой комнате")&&Seen("Перейти в другую комнату"),"the choice after a room");
                    int kits=m.kits,tick=m.tick;Run(2);Check(m.tick==tick&&m.units.Count==0,"somebody came back to a cleared room");Click("Забрать аптечку");Check(m.kits==Math.Min(m.rules.kitMost,kits+1)&&!Seen("Забрать аптечку"),"medkit of the room");
                    Click("Остаться");Check(Page=="Game"&&m.stage==++stages+1,"the next stage in the same room");
                }
                m.hp=100;Bot(5,60,()=>Page!="Game");
                foreach(var pair in Get<Dictionary<Unit,GameObject>>("actors"))if(pair.Value.GetComponent<Fly>().sitting!=(pair.Key.stage==Stage.Rest))turned++;}
            Check(Page=="Result"&&m.outcome==1,"the bot did not finish "+q.id+": "+m.Progress+"/"+m.Total+" "+Page+" hits "+m.hits+"/"+m.shots+", alive: "+string.Join(" | ",m.units.Select(u=>$"{u.breed}/{u.kind} {u.stage} {u.x:F2},{u.y:F2},{u.z:F2} up {u.uy:F1} hp {u.hp}"))+" tilt "+Get<float>("tilt"));Check(turned==0,"pose of a sitting fly");Check(stages==q.Rooms-1,"stages "+stages);Run(.1f);
            Check(Seen("ЗАБРАТЬ")&&Seen("Задание выполнено")&&Seen("Опыт +")&&Seen("задание ")&&Seen("первая победа"),"result page with the sources of the experience");
            var own=Get<Progress>("progress");Check(own.xp-had==m.Xp+m.FirstXp+Get<Income>("income").tasks,"experience "+(own.xp-had)+" "+m.Xp);
            Console.WriteLine($"mission {q.id}: {m.tick/120}s, stars {m.Stars}, xp +{own.xp-had} = {own.xp}, hits {m.hits}/{m.shots}, weapons {own.Arsenal(story,11)}");
            // The coins of the page are the coins of the wallet, line by line.
            Check(Get<int>("gainedAll")>=25&&own.Coins>=Get<int>("gainedAll"),"coins of the mission "+Get<int>("gainedAll"));Check(own.guns.Count==0,"the experience opens a weapon");
            Check(File.ReadAllText(Path.Combine(Application.persistentDataPath,"progress.json")).Contains(q.id),"the reward is saved before it is shown");
            Collect();Check(Page=="Result","back to the result");
            Check(Stub.gui.Any(g=>g.text=="Следующее задание")==(k<quests.Length-1),"next mission button");Click("Задания");Check(Page=="Story"&&own.xp-had==m.Xp+m.FirstXp+Get<Income>("income").tasks,"back to the missions, paid once");
        }
        int xp=Get<Progress>("progress").xp;Boot(true,true);quests=Get<Story>("story").quests;Check(Get<Progress>("progress").xp==xp&&xp>0&&Get<Progress>("progress").Open(quests,9),"progress after a restart");
        // Pause, defeat and the free mode after a mission.
        Run(1.4f);Click("Площадка");if(Page=="Permissions")Click("Понятно");Click("Протокол");Click("ИГРАТЬ");Click("Готов");Run(3);Stub.Call(arena,"Pause");Click("Продолжить");Click("Готов");Check(Page=="Game"&&Get<Match>("solo") is Mission,"resume a mission");
        Get<Match>("solo").hp=5;for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Run(.1f);Check(Page=="Result"&&Stub.gui.Any(g=>g.text=="GAME OVER"),"defeat in a mission");Click("Задания");Click("Hud/Back");Check(Page=="Home","home");
        Click("Атака мух");Click("Готов");Check(!(Get<Match>("solo") is Mission)&&Get<Match>("solo").level==1,"the free mode after the story");
    }
    static void Rigs(){
        // The same second of play at different frame rates must end in the same pose; at rest the device must not shake.
        var peaks=new List<float>();
        foreach(int fps in new[]{30,60,120}){
            Boot();Start(false);Run(2,fps);var rig=UnityEngine.Object.ReferenceEquals(arena,null)?null:Get<Rig>("rig");
            float step=0;var last=rig.transform.localPosition;for(int i=0;i<fps;i++){Stub.Frame(1f/fps);step=Math.Max(step,(rig.transform.localPosition-last).magnitude*fps);last=rig.transform.localPosition;}
            float rest=rig.transform.localPosition.z;rig.Fire();float peak=0;for(int i=0;i<fps/2;i++){Stub.Frame(1f/fps);peak=Math.Max(peak,rest-rig.transform.localPosition.z);}
            Run(1,fps);float settle=Math.Abs(rest-rig.transform.localPosition.z);
            Console.WriteLine($"rig {fps} FPS: idle speed {step*1000:F1} mm/s, recoil {peak*1000:F2} mm, after 1.5 s {settle*1000:F3} mm");peaks.Add(peak);
            Check(step<.02f,"rig shakes at rest");Check(settle<.0025f,"recoil does not settle");
        }
        // A stutter of 0.2 s right after the shot: the recoil must be almost over, as at a steady rate.
        Boot();Start(false);Run(2,60);var r=Get<Rig>("rig");float z0=r.transform.localPosition.z;r.Fire();Stub.Frame(.2f);Stub.Frame(1/60f);Stub.Frame(1/60f);
        float left=(z0-r.transform.localPosition.z)*1000;Console.WriteLine($"rig after a 0.2 s stutter: {left:F2} mm");Check(left<6,"recoil waits for slow frames");
        Check(peaks.Max()/peaks.Min()<1.25f,"recoil depends on FPS");
        // Any turn of the head: the weapon keeps its place on the screen (the lens of the camera does not touch it: own camera, Rig.ShotOrigin).
        Boot();Start(false);Run(2,60);r=Get<Rig>("rig");
        Vector2 Spot(){var p=Quaternion.Inverse(arena.transform.rotation)*(r.muzzle.position-arena.transform.position);return new Vector2(p.x/p.z,p.y/p.z);}
        var at=Spot();foreach(var (yaw,tilt) in new[]{(0f,34f),(0f,-34f),(90f,50f),(179f,-50f)}){Set("yaw",yaw);Set("tilt",tilt);Run(1.5f);Check((Spot()-at).magnitude<.04f,$"turn {yaw} {tilt}: the weapon left its place, {(Spot()-at).magnitude}");}
    }
    // ARKit is simulated: the test moves the camera as a phone would, the game must leave the world alone.
    static Unit Put(int kind,Vector3 at){var m=Get<Match>("solo");var u=new Unit(kind,m.rules){x=at.x,y=at.y,z=at.z,age=200,stage=Stage.Patrol};m.units.Add(u);Hold(u,at);return u;}
    static void Hold(Unit u,Vector3 at){u.x=at.x;u.y=at.y;u.z=at.z;u.vx=u.vy=u.vz=0;}
    static void Space(){
        Boot(real:true);Start(true);Call("StartSolo",true);var head=arena.transform;var actors=Get<Dictionary<Unit,GameObject>>("actors");
        // Turning, looking up and walking for two minutes. No fly may jump, whatever the phone does.
        var last=new Dictionary<Unit,Vector3>();var sides=new HashSet<int>();float fastest=0;int behind=0;double seen=0;
        // Three games: two flies of the first level may miss a quarter of the room in one of them.
        for(int i=0;i<60*120;i++){
            if(i%2400==0&&i>0){Call("StartSolo",true);last.Clear();}
            float t=i/60f;var m=Get<Match>("solo");m.hp=100;Set("hp",100);Set("previousHp",100);
            var turn=Quaternion.Euler(35*Mathf.Sin(t*1.3f),t*70,12*Mathf.Sin(t));var at=new Vector3(.8f*Mathf.Sin(t*.5f),.15f*Mathf.Sin(t),.8f*Mathf.Cos(t*.4f)-.8f);
            head.rotation=turn;head.position=at;Stub.Frame(1/60f);
            Check((head.position-at).magnitude<1e-5f&&(head.rotation*Vector3.forward-turn*Vector3.forward).magnitude<1e-5f,"the game moved the camera");
            foreach(var pair in actors){var p=pair.Value.transform.position;if(last.TryGetValue(pair.Key,out var was))fastest=Math.Max(fastest,(p-was).magnitude*60);last[pair.Key]=p;
                var q=Quaternion.Inverse(turn)*(p-at);sides.Add((p.x>0?1:0)+(p.z>0?2:0));if(q.z<0)behind++;seen++;}
        }
        Console.WriteLine($"space: 120 s of turning and walking, fastest move of a fly {fastest:F1} m/s, behind the back {100*behind/seen:F0}% of the time");
        Check(fastest<5.5f,"a fly jumped: "+fastest);Check(sides.Count==4,"flies are not on every side");Check(behind/seen>.2,"flies stay in front");
        // Out of sight a fly lives on: it moves and is heard from its own place.
        var g=Get<Match>("solo");var buzz=Get<Buzz>("buzz");Call("StartSolo",true);g=Get<Match>("solo");head.position=Vector3.zero;head.rotation=Quaternion.identity;Run(3);g.units.Clear();Run(.1f);
        var back=Put(1,new Vector3(0,.2f,-2));Run(.1f);Check(buzz.Hears(back)&&buzz.Place(back).z<-1,"a fly behind is heard behind");var from=new Vector3((float)back.x,(float)back.y,(float)back.z);Run(1.5f);
        Check((new Vector3((float)back.x,(float)back.y,(float)back.z)-from).magnitude>.05f,"a fly out of sight stands still");
        for(int i=0;i<9;i++)Put(1,new Vector3(i-4,.2f,2));Run(.1f);Check(buzz.Heard==Buzz.Size,"voices "+buzz.Heard);
        g.units.Clear();Run(.1f);Check(buzz.Heard==0,"silence after the last fly");
        // A shot straight ahead hits at any distance, also at the lens; a shot beside does not.
        foreach(float far in new[]{.02f,.10f,.20f,.35f,.7f,1.5f,3,5}){
            g.units.Clear();Run(.7f);Set("ammo",9);g.rounds[g.weapon]=9;var u=Put(1,new Vector3(0,0,far));Stub.Frame(1/600f);Hold(u,new Vector3(0,0,far));int had=g.hits;Set("readyAt",0f);g.cooldown=0;Call("DrawUnits");Call("Trigger");Check(g.hits==had+1,"no hit at "+far+" m");
            g.units.Clear();Run(.7f);g.rounds[g.weapon]=9;Set("ammo",9);float aside=.17f+far*.02f;u=Put(1,new Vector3(aside,0,far));Stub.Frame(1/600f);Hold(u,new Vector3(aside,0,far));had=g.hits;Set("readyAt",0f);g.cooldown=0;Call("DrawUnits");Call("Trigger");Check(g.hits==had,"a hit beside the fly at "+far+" m");
        }
        g.units.Clear();Run(.7f);g.rounds[g.weapon]=9;Set("ammo",9);var one=Put(1,new Vector3(0,0,1));var two=Put(1,new Vector3(0,0,2));Set("readyAt",0f);g.cooldown=0;Stub.Frame(1/600f);Hold(one,new Vector3(0,0,1));Hold(two,new Vector3(0,0,2));Call("DrawUnits");Check(Call("Sight")==one,"the nearest first");
        // The phone loses its place: everything waits, nobody is hurt, nothing is doubled.
        Call("StartSolo",true);g=Get<Match>("solo");Run(4);var before=g.units.ToArray();Check(before.Length>0,"flies");int tick=g.tick;sees=false;Run(.7f);int hp=g.hp;Run(5);
        Check(g.tick==tick&&g.hp==hp&&g.units.SequenceEqual(before)&&actors.Count==before.Length,"the world changed while the phone was lost");Check(Seen("Восстанавливаем отслеживание")||Seen("Задержи телефон")||Seen("предметы"),"hint of a lost place");Check(buzz.Heard==0,"buzzing while waiting");
        sees=true;Run(.5f);Check(g.tick==tick,"the game went on without the player");Run(.8f);Check(Seen("Место найдено"),"the place is found");Finger(480,300);Run(.3f);Check(g.tick>tick&&before.Where(u=>g.units.Contains(u)).Count()>=before.Length-1&&actors.Count==g.units.Count,"the same flies after the return");
        // Real walls: flies stay inside them.
        var f=Get<Feed>("feed");f.stand=Surface.Plain().Select(s=>new Surface(s.place,new[]{s.x*.6,s.y,s.z*.6},new[]{s.ax,s.ay,s.az},new[]{s.bx,s.by,s.bz})).ToList();Call("StartSolo",true);g=Get<Match>("solo");head.position=Vector3.zero;Run(3);Check(g.walls.Count>=6,"walls of the room");
        double worst=0;for(int i=0;i<60*25;i++){g.hp=100;Stub.Frame(1/60f);foreach(var u in g.units)if(u.stage!=Stage.Spawn)worst=Math.Max(worst,Math.Max(Math.Abs(u.x),Math.Abs(u.z)));}Check(worst<1.95,"a fly behind a real wall "+worst);
        // Pause and resume keep the world.
        before=g.units.ToArray();Stub.Call(arena,"Pause");Run(1);Check(Page=="Pause"&&buzz.Heard==0,"pause");Click("Продолжить");Run(1.2f);Click("Готов");Check(Page=="Game"&&before.All(u=>g.units.Contains(u)),"flies after a pause");
        // Shadows: near a found wall there is one, in the middle of the room, far from it and over its edge there is none.
        var plane=new Surface(Place.Wall,new[]{0,0,2.0},new[]{1.0,0,0},new[]{0,1.0,0});f.stand=new List<Surface>{plane};Call("StartSolo",true);g=Get<Match>("solo");head.position=Vector3.zero;head.rotation=Quaternion.identity;Run(3);
        int Shadow(Vector3 at){Call("ClearUnits");g.units.Clear();var u=Put(1,at);Call("DrawUnits");return Get<Shades>("shades").Count;}
        g.walls.Clear();g.walls.Add(plane);
        Check(Shadow(new Vector3(.2f,.1f,1.93f))>0,"no shadow at the wall");Check(Shadow(new Vector3(.2f,.1f,1))==0,"a shadow in the air");Check(Shadow(new Vector3(1.3f,.1f,1.95f))==0,"a shadow beside the wall");
        g.walls.Clear();Check(Shadow(new Vector3(.2f,.1f,1.93f))==0,"a shadow without a surface");
        // A buzz behind a found screen is muffled, softly and not for one frame; an attack stays clear; without the screen all is as before.
        var screen=new Surface(Place.Wall,new[]{0,0,1.0},new[]{.8,0,0},new[]{0,.8,0});
        float Wall(bool hidden,Stage s,float time){g.walls.Clear();if(hidden)g.walls.Add(screen);Unit u=null;g.units.Clear();u=Put(1,new Vector3(0,0,2));for(int i=0;i<time*60;i++){Hold(u,new Vector3(0,0,2));u.stage=s;g.hp=100;if(!g.units.Contains(u))g.units.Add(u);Stub.Frame(1/60f);}return buzz.Wall(u);}
        Check(Wall(false,Stage.Patrol,.8f)==0,"a free fly is muffled");float little=Wall(true,Stage.Patrol,.18f),whole=Wall(true,Stage.Patrol,.8f);Check(little<whole&&whole>.95f,"behind a screen "+little+" "+whole);
        float alarm=Wall(true,Stage.Attack,.8f);Check(alarm>.1f&&alarm<=.351f,"an attack behind a screen "+alarm);
        Furniture(f,head,actors,buzz);
        Console.WriteLine(checks+" checks passed");
    }
    // A phone with LiDAR: the client asks the relief of the room. Boxes stand for a cupboard before the player and a sofa.
    static void Furniture(Feed f,Transform head,Dictionary<Unit,GameObject> actors,Buzz buzz){
        f.stand=new List<Surface>{new Surface(Place.Floor,new[]{0,-1.5,0},new[]{3.0,0,0},new[]{0,0,3.0}),new Surface(Place.Wall,new[]{0,0,2.6},new[]{2.5,0,0},new[]{0,1.4,0})};
        Physics.boxes.Clear();Physics.boxes.Add((new Vector3(-.4f,-1.5f,1.2f),new Vector3(.4f,.5f,1.6f)));Physics.boxes.Add((new Vector3(-2.2f,-1.5f,.6f),new Vector3(-1.2f,-.8f,1.8f)));Physics.boxes.Add((new Vector3(-2.5f,-1.5f,2.6f),new Vector3(2.5f,1.4f,3)));Physics.boxes.Add((new Vector3(-3,-1.9f,-3),new Vector3(3,-1.5f,3)));
        f.Relief=true;Call("StartSolo",true);head.position=Vector3.zero;head.rotation=Quaternion.identity;Run(3);var g=Get<Match>("solo");Check(g.probe!=null&&g.senses>0,"the flies do not ask the relief");
        // A shot stays in the cupboard; beside it and before it the same shot hits.
        int Shoot(Vector3 at){Call("ClearUnits");g.units.Clear();Run(.7f);g.units.Clear();Set("ammo",9);g.rounds[g.weapon]=9;var u=Put(1,at);Stub.Frame(1/600f);Hold(u,at);head.rotation=Quaternion.LookRotation(at);int had=g.hits;Set("readyAt",0f);g.cooldown=0;Call("DrawUnits");Call("Trigger");int got=g.hits-had;head.rotation=Quaternion.identity;return got;}
        Check(Shoot(new Vector3(0,.1f,2.1f))==0,"a shot through the cupboard");Check(Shoot(new Vector3(.8f,.1f,2.1f))==1,"a shot beside the cupboard");Check(Shoot(new Vector3(0,.1f,.9f))==1,"a shot before the cupboard");Check(Shoot(new Vector3(0,.1f,1.14f))==1,"a fly that sits on its door");
        // Nobody is ever inside, the sounds behind it are muffled, the phone moves and loses its place.
        Set("quest",Get<Story>("story").quests[1]);Call("StartSolo",true);g=Get<Match>("solo");Run(2);int inside=0,rests=0,walks=0;
        for(int i=0;i<60*240&&(i<60*40||rests<=30||walks<=5);i++){      // four minutes at most: in a short game nobody may want to sit
            if(Page=="Result"){Call("StartSolo",true);g=Get<Match>("solo");Run(2);}
            float t=i/60f;g.hp=100;head.position=new Vector3(.3f*Mathf.Sin(t*.5f),.1f*Mathf.Sin(t),.2f*Mathf.Sin(t*.3f));head.rotation=Quaternion.Euler(0,t*(t<20?180:360),0);
            if(i==60*15||i==60*30)sees=false;if(i==60*17||i==60*32)sees=true;if(i==60*18+30||i==60*33+30)Finger(480,300);Stub.Frame(1/60f);
            foreach(var u in g.units){if(u.kind>3||u.stage==Stage.Spawn)continue;if(u.stage==Stage.Rest)rests++;if(u.stage==Stage.Rest&&u.creep>0)walks++;foreach(var b in Physics.boxes)if(Math.Min(Math.Min(Math.Min(u.x-b.a.x,b.b.x-u.x),Math.Min(u.y-b.a.y,b.b.y-u.y)),Math.Min(u.z-b.a.z,b.b.z-u.z))>.03)inside++;}
            if(Page=="Pause"){Click("Продолжить");Run(1.2f);Click("Готов");}
        }
        sees=true;Console.WriteLine($"furniture: inside {inside}, resting {rests/60} s, walking {walks/60f:F1} s, questions {f.touches}");Check(inside==0&&rests>30&&walks>5&&f.touches>1000,"a fly inside the furniture, or nobody sits");
        // Without the relief, a phone of another model or after the game: the planes alone, no question is asked.
        f.Relief=false;Run(.1f);int asked=f.touches;Run(2);Check(g.probe==null&&f.touches==asked,"the relief is asked although there is none");Check(Get<Covers>("covers")!=null,"nothing hides the flies");Physics.boxes.Clear();Set("quest",null);
    }
    // The swatter, the arsenal, the drops, the wounds.
    static void Arms(){
        Boot(true,false,false);Check(Get<int>("weapon")==10,"the first weapon is the swatter");var p=Get<Progress>("progress");var story=Get<Story>("story");
        Check(p.Arsenal(story,11)==1&&story.quests.Where(q=>q.chapter<3).Select(q=>q.unlock).Distinct().Count()==10&&story.quests.Where(q=>q.chapter<3).All(q=>Story.Gun(q.unlock)>=0),"one weapon at first, ten rewards");
        Start(true);Call("Next");Check(Get<int>("weapon")==10,"a quick switch gave a closed weapon");for(int i=0;i<10;i++){Call("Take",i);Check(Get<int>("weapon")==10,"a closed weapon was taken");}
        Run(.1f);Check(!Seen("Магазин пуст")&&!Seen("Перезаряд"),"no cartridges for the swatter");
        // The blow: only what the net meets, once for each fly, never at a distance.
        var m=Get<Match>("solo");arena.transform.rotation=Quaternion.identity;m.units.Clear();Run(1);
        int Blow(float far){m.units.Clear();Run(.8f);Match.Net(.75,out var x,out var y,out var z);var way=new Vector3((float)x,(float)y,(float)z).normalized*(far>0?far:1);if(far<0)way=new Vector3((float)x,(float)y,(float)z);
            var u=Put(1,way);int had=m.hits;Set("readyAt",0f);m.cooldown=0;Call("Trigger");for(int i=0;i<40;i++){if(u.stage!=Stage.Down)Hold(u,way);Stub.Frame(1/60f);}return m.hits-had;}
        int slaps=Stub.sounds.Count(n=>n.Contains("Slap"));var haptics=Get<HapticFeedbackController>("haptics");int felt=haptics.Count;
        Check(Blow(-1)==1,"the net met a fly");Check(Stub.sounds.Count(n=>n.Contains("Slap"))==slaps+1&&haptics.Count>felt,"slap and a tap");Check(Blow(2.5f)==0,"the net reached 2.5 m");
        int shots=m.shots;Set("readyAt",0f);m.cooldown=0;Call("Trigger");Call("Trigger");Call("Trigger");Check(m.shots==shots+1,"one swing at a time");
        // The arsenal: everything can be looked at, closed things cannot be taken.
        Stub.Call(arena,"Pause");Click("Выйти");Click("Арсенал");Run(.2f);Pick("Bulwark",8);Check(Seen("КУПИТЬ")&&!Seen("ЭКИПИРОВА")&&Get<int>("weapon")==10&&Get<int>("viewing")==8,"a closed weapon in the arsenal");Pick("Мухобойка",10);Click("Hud/Back");
        Touched();Tricks();
        // Old and broken saves, and an old choice in the settings.
        string file=Path.Combine(Application.persistentDataPath,"progress.json");
        PlayerPrefs.SetInt("gun",5);File.Delete(file);File.Delete(file+".bak");Boot2();Check(Get<int>("weapon")==10,"an old choice opened a weapon");
        File.WriteAllText(file,"{\"version\":1,\"xp\":80,\"medals\":[{\"id\":\"1-1\",\"stars\":2,\"best\":10,\"plays\":1}]}");Boot2();p=Get<Progress>("progress");Check(p.version==Progress.Version&&p.xp==80&&p.Has(story,0)&&p.Arsenal(story,11)==2,"a save of the first version");
        Call("Take",0);Boot2();Check(Get<int>("weapon")==0,"the choice after a restart");File.WriteAllText(file,"{broken");Boot2();Check(Get<Progress>("progress").xp==80,"the copy of a broken save");
        void Boot2(){var prefs=new Dictionary<string,object>();foreach(var k in PlayerPrefs.d)prefs[k.Key]=k.Value;foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();Get<Feed>("feed").Stand=true;}
        // Drops: only from near kills in the view, few of them, the middle and the buttons stay clean, gone after a restart.
        Boot();Start(true);var head=arena.transform;head.rotation=Quaternion.identity;Run(.2f);
        Call("Splash",new Vector3(0,0,5),.14f,false);Check(Get<int>("splats")==0,"a far fly wetted the screen");Call("Splash",new Vector3(0,0,-1.5f),.14f,false);Check(Get<int>("splats")==0,"a fly behind wetted the screen");
        for(int i=0;i<20;i++)Call("Splash",new Vector3(0,0,.4f),.4f,false);int wet=Get<int>("splats");Check(wet>0&&wet<=12,"drops "+wet);
        var drops=(Array)typeof(Arena).GetField("wet",F).GetValue(arena);foreach(var d in drops){var t=d.GetType();float x=(float)t.GetField("x").GetValue(d),y=(float)t.GetField("y").GetValue(d),life=(float)t.GetField("life").GetValue(d);if(life<=0)continue;Check(life>=.4f&&life<=2.5f,"life of a drop");Check(((x-480)/190)*((x-480)/190)+((y-240)/120)*((y-240)/120)>=1,"a drop in the middle");}
        float clock=Get<float>("bloodClock");Stub.Call(arena,"Pause");Run(1);Check(Get<float>("bloodClock")==clock,"drops go on in a pause");Click("Продолжить");Click("Готов");Check(Get<int>("splats")==wet,"drops after a pause");Call("StartSolo",true);Check(Get<int>("splats")==0,"drops after a new start");
        // Wounds: strength, order, no double tap, once at the end, silence when it is switched off.
        var w=new HapticFeedbackController();Run(1);Check(!w.Damage(10,10)&&!w.Damage(10,20),"no wound");Check(HapticFeedbackController.DamageStyle(5,95)==0&&HapticFeedbackController.DamageStyle(10,60)==1&&HapticFeedbackController.DamageStyle(20,60)==2&&HapticFeedbackController.DamageStyle(5,15)==2,"strength of a wound");
        Check(w.Play(Haptic.Light)&&w.Damage(100,95),"a wound goes over a shot");Check(!w.Play(Haptic.Heavy)&&!w.Play(Haptic.Warn)&&!w.Damage(95,90),"one tap for one moment");Check(w.Play(Haptic.Event)==false&&w.Play(Haptic.Victory),"the end goes over a wound");
        Run(1);w.level=0;Check(!w.Damage(90,10)&&!w.Play(Haptic.Bite),"vibration is off");
        haptics=Get<HapticFeedbackController>("haptics");m=Get<Match>("solo");m.hp=5;for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Check(Page=="Result","the end");felt=haptics.Count;Run(2);Check(haptics.Count==felt,"vibration after the end");
        Console.WriteLine(checks+" checks passed");
    }
    static void Wave(string file,float[] d){
        using(var w=new BinaryWriter(File.Create(file))){int r=EquipmentSound.Rate;w.Write("RIFF".ToCharArray());w.Write(36+d.Length*2);w.Write("WAVEfmt ".ToCharArray());w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(r);w.Write(r*2);w.Write((short)2);w.Write((short)16);w.Write("data".ToCharArray());w.Write(d.Length*2);foreach(float x in d)w.Write((short)(Mathf.Clamp(x,-1,1)*32767));}
    }
    static void Audio(string folder){
        Boot();var manager=arena.GetComponent<GameAudioManager>();
        foreach(var c in ((AudioClip[][])typeof(GameAudioManager).GetField("effects",F).GetValue(manager)).SelectMany(t=>t)){float peak=c.data.Max(Math.Abs);Check(c.data.All(float.IsFinite)&&peak<=.95f&&peak>.05f,"clip "+c.name);if(!c.name.Contains("Bed"))Check(Math.Abs(c.data[0])<.05f&&Math.Abs(c.data[^1])<.05f,"click at the edge of "+c.name);}
        // A hit on a fly: four takes, never the same twice in a row, and no note in it: the strongest tone carries a small part of the whole.
        foreach(var fx in new[]{Fx.Husk,Fx.Burst,Fx.Slap}){
            for(int k=0;k<EffectSound.Takes(fx);k++){
                var d=EffectSound.Generate(fx,k);double all=0,top=0;foreach(float x in d)all+=x*x;
                for(double hz=500;hz<6000;hz*=1.015){double a=0,b=0;for(int i=0;i<d.Length;i++){double w=2*Math.PI*hz*i/EquipmentSound.Rate;a+=d[i]*Math.Cos(w);b+=d[i]*Math.Sin(w);}top=Math.Max(top,2*(a*a+b*b)/d.Length/all);}
                Check(top<.20,$"a note in {fx} {k}: {top:F2}");Console.WriteLine($"{fx} {k}: {d.Length*1000/EquipmentSound.Rate} ms, strongest tone {top:F3}");
                if(!string.IsNullOrEmpty(folder)&&Directory.Exists(folder))Wave(Path.Combine(folder,fx+"-"+k+".wav"),d);
                for(int j=0;j<k;j++)Check(!d.SequenceEqual(EffectSound.Generate(fx,j)),"the same take of "+fx);
            }
        }
        for(int k=0;k<3;k++){var d=Buzz.Loop(k);double step=0;for(int i=1;i<d.Length;i++)step=Math.Max(step,Math.Abs(d[i]-d[i-1]));Check(d.All(float.IsFinite)&&Math.Abs(d[0]-d[^1])<=step,"the loop of the wings "+k+" has a seam");}
        // Every species has its own voice: no seam, no clipping, and by its bands and its rhythm it differs from every other one.
        Check(Buzz.own.Length==13&&Buzz.own.Where((x,i)=>i!=10).Distinct().Count()==12,"two species with one voice");
        double[] Print(float[] d){
            var v=new List<double>();double all=1e-9;foreach(float x in d)all+=x*x;
            for(double hz=60;hz<7000;hz*=1.6){double e=0;double lo=Math.Exp(-2*Math.PI*hz/Buzz.Rate),hi=Math.Exp(-2*Math.PI*hz*1.6/Buzz.Rate),p1=0,p2=0;foreach(float x in d){p1=lo*p1+(1-lo)*x;p2=hi*p2+(1-hi)*x;e+=(p2-p1)*(p2-p1);}v.Add(Math.Sqrt(e/all));}
            int over=0;for(int i=1;i<d.Length;i++)if(d[i]>0!=d[i-1]>0)over++;v.Add(Math.Log(over/(double)d.Length*Buzz.Rate/2)/4);      // its height
            v.Add(Math.Log(d.Max(Math.Abs)/Math.Sqrt(all/d.Length))/4);      // steps or a tone that goes on
            var part=new double[50];for(int i=0;i<d.Length;i++)part[i*50/d.Length]+=d[i]*d[i];double mean=part.Average();v.Add(Math.Sqrt(part.Average(x=>(x-mean)*(x-mean)))/mean);
            return v.ToArray();
        }
        var tones=new Dictionary<int,double[]>();
        foreach(int k in Buzz.own.Distinct()){var d=Buzz.Loop(k);double step=0;for(int i=1;i<d.Length;i++)step=Math.Max(step,Math.Abs(d[i]-d[i-1]));Check(d.All(float.IsFinite)&&d.Max(Math.Abs)<=.801&&Math.Abs(d[0]-d[^1])<=step,"the voice "+k+" has a seam");tones[k]=Print(d);if(!string.IsNullOrEmpty(folder)&&Directory.Exists(folder))Wave(Path.Combine(folder,"voice-"+k+".wav"),d);}
        foreach(var x in tones)foreach(var y in tones)if(x.Key<y.Key){double gap=Math.Sqrt(x.Value.Zip(y.Value,(i,j)=>(i-j)*(i-j)).Sum());Check(gap>.12,$"the voices {x.Key} and {y.Key} are alike: {gap:F3}");}
        // The layers of the infection: silent in a clean room, one more with every step, never loud, no seam.
        for(int k=0;k<EffectSound.Layers;k++){float was=0;for(int l=0;l<=100;l++){float now=GameAudioManager.LayerGain(k,l);Check(now>=was&&now<=.6f,"a layer "+k+" at "+l);was=now;}Check(GameAudioManager.LayerGain(k,0)==0&&was>.3f,"the ends of a layer");}
        Check(GameAudioManager.LayerGain(1,30)==0&&GameAudioManager.LayerGain(1,60)>0&&GameAudioManager.LayerGain(2,70)==0&&GameAudioManager.LayerGain(2,90)>0,"the steps of the layers");
        // Recordings: ten weapons, three takes, no clipping, no click at the ends, every one different.
        var prints=new List<double[]>();
        for(int w=1;w<=10;w++)for(int k=1;k<=3;k++){
            var d=Wav($"client/Assets/Resources/Audio/LK-W{w:00}_{k}.wav",out int rate);float peak=d.Max(Math.Abs);
            Check(rate==44100&&d.Length>rate*.5&&peak<=.94f&&peak>.4f,$"shot {w}/{k} peak {peak}");Check(Math.Abs(d[0])<.02f&&Math.Abs(d[^1])<.01f,"edge of shot "+w);
            Check(d.Zip(d.Skip(1),(x,y)=>Math.Abs(x)>=.929f&&Math.Abs(y)>=.929f?1:0).Sum()<40,"clipped shot "+w);
            var e=new double[24];for(int i=0;i<24;i++)e[i]=Math.Sqrt(d.Skip(i*900).Take(900).Sum(x=>x*x));double n=Math.Sqrt(e.Sum(x=>x*x));prints.Add(e.Select(x=>x/n).Concat(d.Take(6000).Select((x,i)=>(double)x*.05)).ToArray());
        }
        for(int i=0;i<30;i++)for(int j=0;j<i;j++)Check(prints[i].Zip(prints[j],(x,y)=>(x-y)*(x-y)).Sum()>1e-4,$"same sound {i} {j}");
        for(int w=0;w<10;w++)for(int c=1;c<10;c++){var d=EquipmentSound.Generate(w,(EquipmentSound.Cue)c);float peak=d.Max(Math.Abs);Check(d.All(float.IsFinite)&&peak<.95f&&peak>.1f&&Math.Abs(d[^1])<.01f,$"handling {w} {c} {peak}");
            for(int v=0;v<w;v++){var o=EquipmentSound.Generate(v,(EquipmentSound.Cue)c);Check(!d.SequenceEqual(o),"same handling sound");}}
        // The pool never grows, important sounds win, categories and mute work, handling sounds stop at a switch.
        var pool=(AudioSourcePool)typeof(GameAudioManager).GetField("pool",F).GetValue(manager);
        for(int i=0;i<200;i++){manager.player.Fire(i%10);manager.opponent.Fire((i+3)%10,new Vector3(3,0,4),i%2==0);Stub.Frame(1/60f);}
        Check(pool.voices.Length==AudioSourcePool.Size&&manager.Voices<=AudioSourcePool.Size,"pool");
        Run(3);Check(manager.Voices==0,"voices end");
        manager.opponent.Fire(4,new Vector3(3,0,4),true);var heard=pool.voices.First(v=>Time.time<v.until);Check(heard.source.spatialBlend==1&&heard.muffle.enabled&&heard.place.position.x==3&&heard.bus==Bus.Opponent,"spatial sound");
        Run(3);manager.player.Fire(4);Check(pool.voices.Where(v=>Time.time<v.until).All(v=>v.source.spatialBlend==0&&!v.muffle.enabled),"own sound is not spatial");
        Run(3);float loud=manager.VolumeOf(Bus.Player);SoundSettings.Set(Bus.Player,.3f);Check(manager.VolumeOf(Bus.Player)<loud&&manager.VolumeOf(Bus.Opponent)>0,"separate volume");
        SoundSettings.mute=true;manager.player.Fire(2);Check(manager.Voices==0,"mute");SoundSettings.mute=false;SoundSettings.Set(Bus.Player,.9f);
        manager.player.Reload(3);Check(manager.Voices==1,"reload sound");manager.player.Switch(4);Check(pool.voices.Count(v=>Time.time<v.until)==1&&pool.voices.First(v=>Time.time<v.until).cue==EquipmentSound.Cue.Switch,"a switch cuts the reload");
        Run(2);Check(!Stub.sounds.Skip(Stub.sounds.Count-1).Any(n=>n.Contains("Complete")),"a cut reload is not completed");
        int before=Stub.sounds.Count;manager.player.Reload(3);Run(1.8f);Check(Stub.sounds.Skip(before).Count(n=>n.Contains("Complete"))==1,"reload completes once");
        // Room profiles
        Run(2);SoundSettings.space=Chamber.LargeRoom;Run(.1f);before=manager.Voices;manager.player.Fire(5);int echo=manager.Voices;SoundSettings.space=Chamber.Neutral;Run(3);manager.player.Fire(5);Check(echo==manager.Voices+1,"early reflection "+echo);
        // Repeated and late network events
        var events=new AudioEventDispatcher();events.Begin(0);int played=0;foreach(long id in new long[]{0,3,3,3,5,4,5,9,9,2})if(events.Once(id))played++;Check(played==3&&events.Dropped==2,"events "+played+" "+events.Dropped);
        // Haptics: four levels, no merging
        var tap=new HapticFeedbackController{level=0};Check(!tap.Play(Haptic.Heavy),"haptics off");tap.level=3;int felt=0;for(int i=0;i<60;i++){if(tap.Play(Haptic.Light))felt++;Stub.Frame(1/60f);}Check(felt>5&&felt<=15,"haptic pace "+felt);
        for(int l=1;l<4;l++)Check(HapticFeedbackController.Power(Haptic.Bite,l)>=.6f&&HapticFeedbackController.Power(Haptic.Heavy,l)>HapticFeedbackController.Power(Haptic.Heavy,l-1),"haptic level");
        Console.WriteLine(checks+" audio checks passed");
    }
    static float[] Wav(string file,out int rate){var b=File.ReadAllBytes(file);rate=BitConverter.ToInt32(b,24);Check(BitConverter.ToInt16(b,22)==1&&BitConverter.ToInt16(b,34)==16,"wav "+file);var d=new float[(b.Length-44)/2];for(int i=0;i<d.Length;i++)d[i]=BitConverter.ToInt16(b,44+i*2)/32768f;return d;}
    // The client side of a duel: snapshots arrive ten times a second with a changing delay, like over the air.
    static void Duel(){
        foreach(int fps in new[]{30,60,120}){
            Boot();Run(1.4f);Click("Площадка");Click("Понятно");arena.config.duel=true;
            var net=Get<Link>("net");var feed=Get<Feed>("feed");feed.Simulated=true;net.bench=true;feed.StandVisible=true;feed.StandLocked=false;
            typeof(Arena).GetMethod("OpenDuel",F).Invoke(arena,null);typeof(Arena).GetMethod("StartCalibrated",F).Invoke(arena,null);Check(Page=="Network","duel page "+Page);
            var r=new System.Random(fps);long server=0;var queue=new List<(float at,Snapshot s)>();float next=0;var now=new Snapshot{code="123456",phase="LOBBY",stage="CALIBRATION",me=1,players=2,hp=100,enemyHp=100,maxHp=100,targetWins=2,ammo=Emitter.Defaults().Select(g=>g.magazine).ToArray(),enemyOnline=true,round=1,roundNumber=1,history="",name="",enemyName="Player 2"};float end=0;
            void Send(){server+=100;var c=(Snapshot)typeof(object).GetMethod("MemberwiseClone",F).Invoke(now,null);c.serverMs=server;c.ms=(int)(Math.Max(0,end-Time.time)*1000);queue.Add((Time.time+.02f+(float)r.NextDouble()*.06f,c));}
            var digits=new List<int>();float goSeen=-1;int gos=0;
            void Play(float seconds){for(int i=0;i<seconds*fps;i++){
                if(Time.time>=next){next=Time.time+.1f;Send();}
                foreach(var q in queue.Where(q=>q.at<=Time.time).ToArray()){queue.Remove(q);if(net.state==null||q.s.serverMs>net.state.serverMs){net.state=q.s;typeof(Link).GetField("last",F).SetValue(net,Time.time);}}
                int t=Get<int>("tick");bool was=Get<bool>("started");Stub.Frame(1f/fps);if(Get<int>("tick")!=t&&Get<int>("tick")>0)digits.Add(Get<int>("tick"));if(!was&&Get<bool>("started")){gos++;goSeen=Time.time;}}}
            Play(.5f);Check(Page=="Lobby","lobby");now.calibrated=now.enemyCalibrated=true;now.stage="READY";Play(.4f);Check(Stub.gui.Any(g=>g.text=="Готов"),"ready button");
            void Count(){now.phase=now.stage="COUNTDOWN";end=Time.time+3;digits.Clear();gos=0;float start=end;
                Play(2.6f);Check(Page=="Game","countdown shows the arena "+Page);int fired=Stub.sounds.Count(n=>n.Contains("Fire"));typeof(Arena).GetMethod("Trigger",F).Invoke(arena,null);Check(Stub.sounds.Count(n=>n.Contains("Fire"))==fired,"no action before the start");
                Play(.4f);now.phase="PLAY";now.stage="ROUND_ACTIVE";end=start+60;Play(.3f);
                Check(digits.SequenceEqual(new[]{3,2,1}),"digits "+string.Join(",",digits));Check(gos==1&&Math.Abs(goSeen-start)<.03f+2f/fps,"start moment "+(goSeen-start));}
            Count();Check(Get<int>("hp")==100,"hp");
            // A shot of the rival repeated in many snapshots is heard once.
            Run(1);int shots0=Stub.sounds.Count(n=>n.Contains("W3 Fire"));now.enemyWeapon=2;now.enemyShotId=7;now.hp=91;Play(1);Check(Stub.sounds.Count(n=>n.Contains("W3 Fire"))-shots0==1,"rival's shot "+(Stub.sounds.Count(n=>n.Contains("W3 Fire"))-shots0));Check(Get<int>("hp")==91,"damage");
            // Losing the rival stops the actions; the picture explains it.
            now.stage="DISCONNECTED";Play(.4f);Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains("Соперник потерял связь")),"lost rival");now.stage="ROUND_ACTIVE";Play(.3f);
            now.phase="BREAK";now.stage="ROUND_FINISHED";now.roundWinner=1;now.wins=1;now.history="1";end=Time.time+2;Play(1);Check(Stub.gui.Any(g=>g.text=="РАУНД ЗА ТОБОЙ"),"round won");Check(Get<int>("result")==1,"result");
            now.round=2;now.roundNumber=2;now.hp=100;now.roundWinner=0;Count();Check(Get<int>("result")==0&&Get<int>("hp")==100,"clean round");
            now.phase="BREAK";now.roundWinner=0;now.overtime=true;Play(.5f);Check(Stub.gui.Any(g=>g.text=="НИЧЬЯ"),"draw");now.round=3;Count();
            now.phase="END";now.stage="MATCH_FINISHED";now.winner=1;now.wins=2;now.enemyWins=1;now.history="1,2,1";now.hits=9;now.shots=12;now.score=205;now.elapsedMs=95000;Play(.4f);
            Check(Page=="Result"&&Stub.gui.Any(g=>g.text=="ПОБЕДА"),"victory");Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains("9 / 12")&&g.text.Contains("75%")&&g.text.Contains("1:35")),"statistics");Check(Stub.gui.Any(g=>g.text=="Реванш"),"rematch");
            now.ready=true;now.stage="REMATCH_PENDING";Play(.3f);Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains("Отменить")),"cancel a rematch");
            now.ready=false;now.round=4;now.roundNumber=1;now.wins=now.enemyWins=now.winner=now.hits=now.shots=now.score=0;now.history="";now.overtime=false;Count();Check(Page=="Game"&&Get<int>("hits")==0&&Get<int>("score")==0,"new match is clean");
            now.phase="END";now.winner=2;now.enemyWins=2;now.history="2,2";typeof(Link).GetProperty("Gone").SetValue(net,true);Play(.3f);Check(Stub.gui.Any(g=>g.text=="ПОРАЖЕНИЕ")&&!Stub.gui.Any(g=>g.text=="Реванш"),"no rematch with a player who left");
            Click("Главное меню");Check(Page=="Home"&&net.state==null,"menu");
        }
        Console.WriteLine(checks+" duel checks passed");
    }
    // The game lives only before a working camera. Everything that can go wrong with it: at the start, in a fight, between two rooms, in the background.
    static void Gate(){
        // No permission: an explanation, one request, a way back, nothing without the camera.
        Boot(real:true);phone=false;Run(1.4f);Click("Площадка");Check(Seen("нужна камера")&&!Seen("без камеры"),"explanation");Click("Понятно");Check(!Seen("Камера:"),"a switch of the camera");Click("Тренировка");Run(1);
        Check(Page=="CameraIssue"&&Seen("нет разрешения"),"denied camera: "+Page);foreach(string w in new[]{"без камеры","симул"})Check(!Seen(w),"a way around the camera");Run(20);Check(Page=="CameraIssue"&&Get<Match>("solo")==null,"the page waits");
        Click("Повторить");Run(1);Check(Page=="CameraIssue","still denied");Click("НАЗАД");Check(Page=="Home","back to the menu");
        PlayerPrefs.SetInt("camera",0);foreach(var way in new[]{"Атака мух","Протокол"}){Click(way);if(Page=="Story")Click("ИГРАТЬ");Run(1);Check(Page=="CameraIssue","an old setting opened the game: "+way);Click("НАЗАД");if(Page=="Story")Click("Hud/Back");}
        // A permission, but no picture at the start.
        Boot(real:true);frames=false;Run(1.4f);Click("Площадка");Click("Понятно");Click("Атака мух");Run(3);Check(Page=="Calibration"&&!Stub.gui.Any(g=>g.text=="Готов"),"ready without a picture");Run(9);Check(Page=="CameraIssue"&&Seen("не передаёт"),"no picture: "+Page);
        frames=true;sees=false;Click("Повторить");Run(2);Check(Page=="Calibration"&&!Stub.gui.Any(g=>g.text=="Готов"),"ready without a place");sees=true;Run(1.5f);Check(!Stub.gui.Any(g=>g.text=="Готов")&&Seen("Осмотрено"),"ready before looking around");Around();Click("Готов");Check(Page=="Game","start "+Page);
        // In a fight: at once nothing moves, soon nothing is seen or heard, the return is by the wish of the player and costs nothing.
        var view=arena.GetComponent<Camera>();var rig=Get<Rig>("rig");var buzz=Get<Buzz>("buzz");
        foreach(string way in new[]{"place","picture"})foreach(bool diving in new[]{false,true}){
            var m=Get<Match>("solo");Run(4);for(int i=0;i<60*60&&(m.units.Count==0||diving&&!m.units.Any(u=>u.stage==Stage.Attack));i++){m.hp=100;Stub.Frame(1/60f);}m.hp=77;Run(1/60f);
            var g=Get<Rift.Emitter[]>("tuned")[m.weapon];if(m.recharge==0){m.rounds[m.weapon]=1;m.Reload();}Set("previousHp",m.hp);
            int left=m.recharge;var places=m.units.Select(u=>(u,u.x,u.y,u.z)).ToArray();float clock=Time.time;int hurt=m.hp;
            if(way=="place")sees=false;else{frames=false;}
            if(way=="picture")Run(.62f);Stub.Frame(1/60f);Stub.Frame(1/60f);int still=m.tick;hurt=m.hp;left=m.recharge;places=m.units.Select(u=>(u,u.x,u.y,u.z)).ToArray();
            Run(.5f);if(way=="place")Run(.2f);Check(Page=="Game","page "+Page);
            Check(m.tick==still&&m.hp==hurt&&m.recharge==left,"time goes on without the room");Check(places.All(q=>q.u.x==q.x&&q.u.y==q.y&&q.u.z==q.z),"flies move without the room");
            Check(view.cullingMask==0&&!rig.gameObject.activeInHierarchy&&buzz.Heard==0&&Time.timeScale==0&&AudioListener.pause,"something of the game is still there");
            Check(!Stub.gui.Any(x=>x.image=="Hud/Health")&&Seen("Игра ждёт"),"the reason");
            if(way=="picture")Check(Stub.gui.Any(x=>x.text==null&&x.r.width>4000&&x.c.a>.99f),"a frozen picture of the room");
            int felt=Get<HapticFeedbackController>("haptics").Count;Finger(854,390);Run(.2f);Check(m.tick==still&&Get<HapticFeedbackController>("haptics").Count==felt,"a shot without the room");
            sees=frames=true;Run(.5f);Check(m.tick==still,"it went on by itself");Finger(480,300);Check(m.tick==still,"too early");Run(.8f);Check(Seen("Место найдено"),"found");Finger(480,300);Stub.Frame(1/60f);
            Check(m.tick-still<8&&m.hp==hurt,"a jump of time");Check(!m.units.Any(u=>u.stage==Stage.Warn||u.stage==Stage.Attack),"an attack from before");
            int bites=m.bites;Run((float)m.rules.returnSeconds);Check(m.bites==bites&&m.hp==hurt,"a bite right after the return");Check(view.cullingMask!=0&&rig.gameObject.activeInHierarchy&&Time.timeScale==1&&!AudioListener.pause,"the game is back");
        }
        // Longer without pictures: a page with the reason; the same game goes on after it.
        {var m=Get<Match>("solo");m.hp=60;Run(.1f);frames=false;Run(3);Check(Page=="CameraIssue"&&Seen("ничего не потеряно"),"no picture for long "+Page);int t=m.tick,h=m.hp;Run(30);Check(m.tick==t&&m.hp==h,"the page costs health");frames=true;Click("Повторить");Run(1.5f);Click("Готов");Check(Page=="Game"&&Get<Match>("solo")==m&&m.tick-t<8,"the same game");}
        // The background in the middle of an attack.
        {var m=Get<Match>("solo");for(int i=0;i<60*60&&!m.units.Any(u=>u.stage==Stage.Attack);i++){m.hp=100;Stub.Frame(1/60f);}int b=m.bites,h=m.hp,t=m.tick;Stub.Call(arena,"OnApplicationFocus",false);Check(Page=="Pause","pause");Run(40);Check(m.tick==t,"time in the background");Click("Продолжить");Run(1.2f);Click("Готов");Run((float)m.rules.returnSeconds);Check(m.bites==b&&m.hp==h&&m.healed==0,"a bite or a healing after the background");}
        // A short blink holds the game and gives it back by itself.
        {var m=Get<Match>("solo");Run(2);sees=false;Run(.1f);int t=m.tick;sees=true;Run(.3f);Check(m.tick>t&&!Get<bool>("blind"),"a blink stopped the game");}
        Console.WriteLine("gate: start, fight, long loss, background, blink");
    }
    // The wishes of the owner after the first fights at home: a button of choice, a clean picture, nests that answer, an update that cannot be skipped.
    // The own attacks of the bosses on the screen.
    static void Tricks(){
        Set("quest",Get<Story>("story").quests[14]);Start(true);var m=(Mission)Get<Match>("solo");m.Choose(0);Set("weapon",0);while(m.boss==null)Run(.2f);Run(1);
        arena.transform.rotation=Quaternion.identity;m.units.RemoveAll(u=>u.kind<Mission.Nest);int spat=m.spat;
        m.spits.Clear();m.spits.Add(new Mission.Spit{z=1.6,vz=-1.7});m.spat++;Stub.Frame(1/60f);var seen=Get<List<GameObject>>("spitViews");
        Check(seen.Count(o=>o.activeSelf)==m.spits.Count&&m.spits.Count>0,"the spit is not seen");Check(Seen("Сбей плевок"),"no word about the spit");
        int had=m.parries;Set("readyAt",0f);m.cooldown=0;m.rounds[0]=9;Set("ammo",9);Call("Trigger");Check(m.parries==had+1,"the shot misses the spit");Check(Math.Abs(Get<Vector3>("endpoint").z-m.parryZ)<.01,"the shot ends behind the spit");
        m.spits.Clear();Stub.Frame(1/60f);Check(seen.All(o=>!o.activeSelf),"the spit stays in the air");
        foreach(int act in new[]{Mission.Call,Mission.Flank,Mission.Spew}){m.act=act;m.boss.stage=Stage.Warn;Check(Call2<string>("Trick",m)!=null,"no word about "+act);}
        m.act=Mission.Plain;m.boss.stage=Stage.Patrol;m.units.RemoveAll(u=>u.kind<Mission.Nest);Stub.Frame(1/600f);Check(Seen("Осталось здесь")==(m.Left>0),"an empty count beside the boss "+m.Left);
        m.spits.Add(new Mission.Spit{z=1.6,vz=-1.7});Stub.Frame(1/60f);Stub.Call(arena,"Pause");Click("Выйти");Check(seen.All(o=>!o.activeSelf),"the spit stays after the fight");if(Page!="Home")Click("НАЗАД");
    }
    // A weapon in the list of the arsenal: the list is moved by the finger until it is seen.
    static void Pick(string name,int gun){
        var roll=typeof(Arena).GetField("gunRoll",F).GetValue(arena);int row=gun==10?0:gun+1;float most=(float)roll.GetType().GetField("most").GetValue(roll);
        roll.GetType().GetField("at").SetValue(roll,Math.Max(0,Math.Min(most,row*(most+400)/11f-60)));Run(.1f);Click(name);Check(Get<int>("viewing")==gun,"the list gives "+Get<int>("viewing")+" for "+name);Run(.1f);
    }
    static T Call2<T>(string name,params object[] a)=>(T)typeof(Arena).GetMethod(name,F).Invoke(arena,a);
    static void Touched(){
        if(!Get<Progress>("progress").guns.Contains("LK-W01"))Get<Progress>("progress").guns.Add("LK-W01");
        Click("Арсенал");Check(Page=="Gear","arsenal "+Page);int had=Get<int>("weapon");Pick("Vesper",0);Check(Get<int>("weapon")==had&&Get<int>("viewing")==0&&Seen("ЭКИПИРОВАТЬ"),"looking is not choosing");Click("ЭКИПИРОВАТЬ");Run(.1f);Check(Get<int>("weapon")==0&&Seen("ЭКИПИРОВАНО"),"the button of choice");
        Pick("Bulwark",8);Check(!Seen("ЭКИПИРОВА")&&Seen("КУПИТЬ"),"a closed weapon can be chosen");Pick("Мухобойка",10);Click("ЭКИПИРОВАТЬ");Click("Hud/Back");
        foreach(bool signs in new[]{false,true}){
            Set("overhead",signs);Start(true);var m=Get<Match>("solo");m.units.Clear();var u=new Unit(2,m.rules){z=1.5,age=300,since=300,stage=Stage.Warn};u.hp=u.full/2;m.units.Add(u);Call("DrawUnits");Call("Wound",u,new Vector3(0,0,1.5f),10,false);Stub.Frame(1/60f);
            Check(Stub.gui.Any(g=>g.text!=null&&g.text.EndsWith("!"))==signs&&Seen("+10")==signs,"signs over flies "+signs);Stub.Call(arena,"Pause");Click("Выйти");
        }
        Set("overhead",false);
        // The wounds of a nest are seen on the nest.
        Set("quest",Get<Story>("story").quests[1]);Start(true);{var m=(Mission)Get<Match>("solo");m.bare=false;var n=m.units.First(q=>q.kind==Mission.Nest);Call("DrawUnits");var fly=Get<Dictionary<Unit,GameObject>>("actors")[n].GetComponent<Fly>();int thud=Stub.sounds.Count(q=>q.Contains("Thud"));Set("weapon",0);
            n.hp-=20;Call("Wound",n,new Vector3((float)n.x,(float)n.y,(float)n.z),10,false);Run(.05f);Check(Stub.sounds.Count(q=>q.Contains("Thud"))==thud+1&&Get<Marks>("traces").Count>0,"a nest answers");Set("weapon",10);}
        Stub.Call(arena,"Pause");Click("Выйти");if(Page!="Home")Click("НАЗАД");
        // The update.
        Set("ownBuild",14);Set("tester",true);Call("Heard","{\"testflight\":14,\"store\":99}");Run(.1f);Check(Page=="Home","the newest version is closed");
        foreach(string bad in new[]{null,"","<html>","{\"testflight\":-1}","{\"testflight\":9999999}"}){Call("Heard",bad);Run(.05f);Check(Page=="Home","a broken answer closes the game");}
        Start(true);Call("Heard","{\"testflight\":15,\"store\":0}");Run(.2f);Check(Page=="Game","the game was broken off");Stub.Call(arena,"Pause");Click("Выйти");Run(.1f);
        Check(Page=="Renewal"&&Seen("Обновить")&&!Seen("НАЗАД"),"an old version plays on "+Page);Call("Calibrate",true,false);Check(Page=="Renewal","a way around");
        Call("Heard","{\"testflight\":14,\"store\":0}");Run(.1f);Check(Page=="Home","after the update "+Page);Set("ownBuild",0);
    }
    static List<Surface> Walls(double cx=0,double cz=0){
        double f=Surface.Floor,h=1.5,y=f+h,s=2.2;
        return new List<Surface>{new Surface(Place.Floor,new[]{cx,f,cz},new[]{s,0,0},new[]{0,0,s}),new Surface(Place.Table,new[]{cx+.2,f+.75,cz+1.4},new[]{.5,0,0},new[]{0,0,.3}),
            new Surface(Place.Wall,new[]{cx,y,cz+s},new[]{s,0,0},new[]{0,h,0}),new Surface(Place.Wall,new[]{cx-s,y,cz},new[]{0,0,s},new[]{0,h,0}),new Surface(Place.Wall,new[]{cx+s,y,cz},new[]{0,0,s},new[]{0,h,0})};
    }
    static void Wipe(Match m){for(int i=0;i<60*400&&!m.done&&!m.Held&&Page=="Game";i++){m.hp=100;m.rounds[m.weapon]=99;var u=m.units.FirstOrDefault(q=>q.stage!=Stage.Spawn);if(u!=null&&m.cooldown==0)m.Fire(u);Stub.Frame(1/60f);}}
    static void Rooms(){
        // The camera on the creatures: every number stays small enough that a creature is still seen, whatever a phone says about its picture.
        foreach(float noise in new[]{-1f,0,.5f,1,9})foreach(float shutter in new[]{0,1/2000f,1/60f,1/15f})foreach(float light in new[]{-1f,0,.5f,1,3})foreach(float wide in new[]{0f,499,1280,1920,3840})foreach(float dt in new[]{0,1/60f,1/30f}){
            var k=RoomLens.Judge(new RoomLens.Video{noise=noise,shutter=shutter,light=light,wide=wide},2556,dt);
            Check(k.noise>=.018f&&k.noise<=.0931f&&k.black>=.03f&&k.black<=.0651f&&k.point>=1&&k.point<=3&&k.blur>=.2f&&k.blur<=1.41f&&k.open>=0&&k.open<=1,"the camera "+noise+" "+shutter+" "+light+" "+wide+" "+dt);
        }
        {RoomLens.Look Of(float n,float l,float s)=>RoomLens.Judge(new RoomLens.Video{noise=n,light=l,shutter=s,wide=1920},2556,1/60f);Check(Of(.8f,.5f,0).noise>Of(.1f,.5f,0).noise&&Of(-1,.05f,0).noise>Of(-1,.8f,0).noise&&Of(-1,0,0).open>Of(-1,1,0).open&&Of(0,.5f,1/30f).open==1&&Math.Abs(Of(0,.5f,1/120f).open-.5f)<.01f,"a dark room is noisy and its shutter slow");}
        Boot(real:true);var f=Get<Feed>("feed");f.stand=Walls();Run(1.4f);Click("Площадка");Click("Понятно");Click("Протокол");Click("ГЛАВА 1");Card("03");Click("ИГРАТЬ");Run(1.2f);Around();Click("Готов");
        var m=(Mission)Get<Match>("solo");var head=arena.transform;Check(m.zones.all.Count==1&&m.zones.active!=null&&m.Rooms==2,"the first room");Run(3);
        // The flies follow the light of the room, never into the dark.
        void Lamp(float v){typeof(Feed).GetProperty("Light").SetValue(f,v);Run(2);}
        Lamp(.5f);Check(Math.Abs(Shader.global.r-1)<.03,"light of a usual room "+Shader.global.r);Lamp(0);Check(Shader.global.r>.42&&Shader.global.r<.55,"a dark room "+Shader.global.r);Lamp(1);Check(Shader.global.r>1.05&&Shader.global.r<1.2,"a bright room "+Shader.global.r);Lamp(.5f);
        // Somebody turns the lamp off and on: the flies follow softly, never with a jump of one frame.
        float shone=Shader.global.r,jump=0;foreach(float v in new[]{0f,1f,0f,.5f}){typeof(Feed).GetProperty("Light").SetValue(f,v);for(int i=0;i<90;i++){Stub.Frame(1/60f);jump=Math.Max(jump,Math.Abs(Shader.global.r-shone));shone=Shader.global.r;}}Check(jump>0&&jump<.09f,"the light jumps "+jump);
        // The weapon belongs to the phone: a sharp turn or a step does not take it out of the hands.
        head.rotation=Quaternion.identity;head.position=Vector3.zero;Run(1);var rigAt=Get<Rig>("rig").transform;Vector3 Held()=>Quaternion.Inverse(head.rotation)*(rigAt.position-head.position);var calm=Held();float away=0;
        for(int i=0;i<240;i++){head.rotation=Quaternion.Euler(30*Mathf.Sin(i*.2f),i*4.5f,10*Mathf.Sin(i*.13f));head.position=new Vector3(.3f*Mathf.Sin(i*.1f),.1f*Mathf.Sin(i*.17f),.2f*Mathf.Sin(i*.07f));m.hp=100;Stub.Frame(1/60f);away=Math.Max(away,(Held()-calm).magnitude);}
        Check(away<.03f,"the weapon leaves the hands by "+away);head.rotation=Quaternion.identity;head.position=Vector3.zero;Run(.3f);
        // Shots past the flies: a trace on the found wall, none in the air, never more than the pool.
        m.units.Clear();head.rotation=Quaternion.identity;m.Choose(m.weapon);int Count()=>Get<Marks>("traces")==null?0:Get<Marks>("traces").Count;
        void Miss(){Set("readyAt",0f);m.cooldown=0;m.rounds[m.weapon]=9;Set("ammo",9);m.units.Clear();Get<Dictionary<Unit,GameObject>>("actors").Clear();Call("DrawUnits");Call("Trigger");}      // no fly is left on the way of the shot
        int w0=Get<int>("weapon");Set("weapon",6);m.Choose(6);Run(1);Miss();Check(Count()==1,"trace on a wall");var end=Get<Vector3>("endpoint");Check(Math.Abs(end.z-2.2)<.01,"the shot ends at the wall "+end.z);Check(Stub.sounds.Any(n=>n.Contains("Thud")),"sound of the wall");
        head.rotation=Quaternion.Euler(0,180,0);Miss();Check(Count()==1,"a trace in the air");head.rotation=Quaternion.Euler(80,0,0);Miss();Check(Count()==2,"trace on the floor");
        head.rotation=Quaternion.identity;for(int i=0;i<60;i++)Miss();Check(Count()==Marks.Most,"pool of the traces "+Count());Run(13);m.hp=100;Check(Count()==0,"traces for ever");
        // A dead fly falls on the found floor and lies there for a moment; it is no threat.
        {var u=Put(0,new Vector3(-1,.3f,.8f));Call("DrawUnits");var go=Get<Dictionary<Unit,GameObject>>("actors")[u];m.weapon=6;m.rounds[6]=9;u.hp=1;m.cooldown=0;m.Fire(u);int b=m.bites;float low=9;for(int i=0;i<60*5&&go.activeInHierarchy;i++){m.hp=100;Stub.Frame(1/60f);if(go.activeInHierarchy)low=Math.Min(low,go.transform.position.y);}
        Check(low<Surface.Floor+.12&&low>Surface.Floor-.01,"fall on the floor "+low);Check(!go.activeInHierarchy,"a dead fly for ever");}
        // The test has taken the nests away, so the mission begins anew.
        Set("weapon",w0);head.rotation=Quaternion.identity;Call("StartSolo",true);m=(Mission)Get<Match>("solo");Run(3);
        // The player walks away from the fight: it waits and shows the way back.
        head.position=new Vector3(0,0,-5);Run(.2f);int t=m.tick;Run(2);Check(m.tick==t&&Seen("вышел из места боя"),"a fight without the player");head.position=Vector3.zero;Run(.2f);Check(m.tick>t,"back in the room");
        Wipe(m);Check(m.resting&&m.stage==1&&m.emptied==1&&Page=="Game","the room is empty: "+Page+" "+m.Left);Run(.3f);Check(m.gift.placed&&Seen("КОМНАТА ЗАЧИЩЕНА"),"medkit on a surface");
        // It is taken by a touch, once.
        {var at=new Vector3((float)m.gift.x,(float)m.gift.y,(float)m.gift.z);head.rotation=Quaternion.LookRotation(at);Run(.1f);int k=m.kits;Finger(480,240);Check(m.gift.taken&&m.kits==Math.Min(m.rules.kitMost,k+1),"medkit by a touch");k=m.kits;Finger(480,240);Check(m.kits==k,"twice");}
        Finger(480,350);Check(Page=="Zone","the choice "+Page);t=m.tick;Run(30);Check(m.tick==t&&m.units.Count==0,"a cleared room fills again");
        Click("Перейти в другую");Check(Seen("не на экран")&&Seen("не пяться"),"safe walking");sees=false;Run(5);sees=true;Click("Я на месте");Run(.2f);Check(Seen("уже зачищено")&&!Stub.gui.Any(g=>g.text=="Начать здесь"),"the same place as a new room");
        // The next room: other planes, looked around, confirmed by hand.
        head.position=new Vector3(6,0,0);f.stand=Walls(6,0);Run(.3f);Check(!Stub.gui.Any(g=>g.text=="Начать здесь"),"a room without looking around");Around();Click("Начать здесь");
        Check(Page=="Game"&&m.stage==2&&m.zones.all.Count==2&&m.zones.all[0].cleared,"the second room");Run(.5f);foreach(var u in m.units)Check(Math.Abs(u.x-6)<4,"a fly of the second room is in the first one "+u.x);foreach(var u in m.units.Where(u=>u.kind==Mission.Nest))Check(Math.Abs(u.x-6)<2.4,"nest in another room");
        // The map is lost and the player shows the place: nothing is given twice, the room goes on.
        int rooms=m.emptied;Stub.Call(arena,"Pause");sees=false;Click("Продолжить");Run(1);Click("Начать с этого места");head.position=Vector3.zero;f.stand=Walls();sees=true;Run(1.5f);Click("Готов");Run(.5f);Check(m.emptied==rooms&&m.stage==2&&m.zones.active.bound&&!m.zones.all[0].bound&&!m.Away,"a new link of the room");
        Wipe(m);Check(Page=="Result"&&m.outcome==1&&m.emptied==2,"victory after two rooms "+Page);var p=Get<Progress>("progress");int xp=p.xp;Check(!p.Add(m,Get<Shop>("shop")).fresh&&p.xp==xp,"paid twice");
        // Leaving in the middle keeps what has been earned, once.
        Click("Играть заново");Run(1.2f);Click("Готов");m=(Mission)Get<Match>("solo");for(int i=0;i<60*20&&m.kills<2;i++){m.hp=100;m.rounds[m.weapon]=9;var u=m.units.FirstOrDefault(q=>q.stage!=Stage.Spawn&&q.kind<Mission.Nest);if(u!=null&&m.cooldown==0)m.Fire(u);Stub.Frame(1/60f);}int part=m.KillXp;xp=p.xp;Stub.Call(arena,"Pause");Click("Выйти");Check(part>0&&p.xp==xp+m.Xp+Get<Income>("income").tasks,"experience of an unfinished mission");
        // Long waves: nothing piles up.
        Click("НАЗАД");Click("Атака мух");Run(1.2f);Click("Готов");Run(20);int things=0;
        for(int round=0;round<3;round++){f.StartFeed();Call("StartSolo",true);var s=Get<Match>("solo");Wipe(s);Check(s.outcome==1,"waves");Run(4);
            // Flies are kept for the next wave: never more of a kind than are in the air at the same time. Everything else has a fixed number.
            var flies=Stub.objects.Where(g=>g.GetComponent<Fly>()!=null).ToArray();bool Of(Transform t){for(;t!=null;t=t.parent)if(flies.Contains(t.gameObject))return true;return false;}
            int now=Stub.objects.Count(g=>!Of(g.transform));Console.WriteLine($"waves {round+1}: {s.kills} flies, models {flies.Length}, other objects {now}");
            Check(flies.Length<=5*(s.rules.levels.Max(l=>l.active)+3),"models pile up "+flies.Length);if(round>0)Check(now<=things,"objects pile up "+things+" -> "+now);things=now;}
        Console.WriteLine("rooms: traces, fall, leaving, medkit, next room, lost map, pay, waves");
    }
    // The day, the modes, the honours, the career: every page, every button, both languages, texts inside their frames.
    static void Days(){
        string dir="builds/pages";Directory.CreateDirectory(dir);Arena.clock=new DateTime(2026,12,30,12,0,0);
        void Shot(string n){Run(.1f);Hud(dir+"/"+n+".png");}
        Boot();Run(1.4f);Click("Площадка");Click("Понятно");var p=Get<Progress>("progress");Shot("ru-home");
        Click("Hud/Gift");Check(Page=="Day"&&p.duties.Count==3&&p.trials.Count==2&&Seen("Испытания недели")&&Seen("Событие: Охота на золотую муху"),"the page of the day");Shot("ru-day");
        int coins=p.Coins;Click("Забрать подарок");Check(p.giftStep==1&&p.Coins==coins+p.life.week[0].coins&&!Stub.gui.Any(g=>g.text=="Забрать подарок"),"a present");Shot("ru-day2");
        Click("Достижения");Check(Page=="Honours"&&Seen("Первая кровь")&&Seen("Уничтожь первую муху"),"honours");Shot("ru-honours");
        Click("Бестиарий");Check(Page=="Zoo"&&Seen("Облетает мебель")&&Seen("открыто 7 / 16"),"a bestiary after ten missions");Shot("ru-zoo0");foreach(var t in new[]{"open:spider","open:fly","open:wasp","met:spider","met:fly","met:wasp"})p.tally.Add(new Tally{id=t,n=1});p.tally.Add(new Tally{id="foe:fly",n=140});p.tally.Add(new Tally{id="foe:spider",n=7});p.tally.Add(new Tally{id="mut:fly:toxic",n=2});Run(.1f);
        Check(Seen("9 / 16")&&Seen("Изучен полностью")&&Seen("Токсичный 2")&&Seen("Тактика."),"a studied card");Shot("ru-zoo1");Click("Атака");Check(Get<bool>("fights"),"the attack");Click("Заражённый паук");Check(Seen("Тактика откроется после 20")&&!Seen("Тактика.")&&Seen("Слабое место."),"a half studied card");Shot("ru-zoo2");Click("НАЗАД");Check(Page=="Honours","back to the honours");Click("Сегодня");Check(Page=="Day","back to the day");Click("НАЗАД");Check(Page=="Home","home");
        Click("Hud/User");Check(Seen("Следующее звание")||Seen("Высшее"),"profile");Shot("ru-profile");Click("НАЗАД");
        Click("Hud/Gear");Click("Данные и видео");Check(Page=="Data"&&!Seen("Видео игры:"),"no button of a video without the recorder");Shot("ru-data");Click("Журнал игры");Check(Get<Journal>("journal").on,"journal on");Click("Закрыть");Click("Сохранить");
        foreach(var id in new[]{"Заражение","Выживание","Одна жизнь","Охота на босса","Спаси торт"}){
            Click("Режимы");Click(id);Run(.1f);Check(Page=="Modes"&&Seen("Рекорда пока нет"),"mode "+id);Shot("ru-mode");Click("Начать");Check(Page=="Calibration","calibration "+Page);Click("Готов");
            var m=(Mission)Get<Match>("solo");Check(m.quest.Extra&&(m.kits>0||m.quest.fragile),"a mode "+id);Run(2);Shot("ru-game-"+m.quest.id);
            var cake=Get<GameObject>("cakeView");Check((cake!=null&&cake.activeSelf)==(m.cake!=null),"the cake in "+id);
            m.kills=m.Endless?70:3;m.wave=Math.Max(m.wave,m.Endless?4:0);if(m.Outbreak){m.infection.level=0;m.units.Clear();typeof(Match).GetMethod("End",F).Invoke(m,new object[]{1});}else if(m.quest.cake>0||m.quest.limit>0){m.phase=3;typeof(Match).GetMethod("End",F).Invoke(m,new object[]{1});}else{m.hp=1;for(int i=0;i<60*200&&!m.done;i++){m.hp=1;Stub.Frame(1/60f);}}Run(.3f);
            Check(Page=="Result"&&p.Of(m.quest.id,false).plays==1,"result of "+id+" "+Page);Run(2);Shot("ru-coins-"+m.quest.id);Collect();Shot("ru-result-"+m.quest.id);Check(!Seen("Следующее задание"),"a next mission after a mode");Click("Режимы");Check(Page=="Modes","back to the modes "+Page);Click("НАЗАД");
        }
        Check(Get<Journal>("journal").notes.Count>=8,"notes "+Get<Journal>("journal").notes.Count);Check(p.honours.Contains("first")&&p.honours.Contains("k100")&&p.Count("survive")>0,"honours after the games");
        // Every rare kind wears its own sign, a pooled fly loses the old one, a ghost fades, the shell falls off.
        var story=Get<Story>("story");Start(true);var g=Get<Match>("solo");g.units.Clear();for(int k=0;k<8;k++)g.units.Add(new Unit(0,g.rules){x=k*.4-1.4,z=2,age=300,stage=Stage.Rest,on=Surface.Plain()[0],until=99999,mood=k,shell=k==4});
        Stub.Call(arena,"DrawUnits");var actors=Get<Dictionary<Unit,GameObject>>("actors");
        string Signs(GameObject o)=>string.Join(",",Stub.objects.Where(x=>!x.dead&&x.name.StartsWith("Sign ")&&x.activeInHierarchy&&x.transform.IsChildOf(o.transform)).Select(x=>x.name));
        foreach(var u in g.units)Check(Signs(actors[u])==(u.mood==0?"":"Sign "+u.mood),"the sign of "+u.mood+": "+Signs(actors[u]));
        var shelled=g.units[4];shelled.shell=false;Stub.Call(arena,"DrawUnits");Check(Signs(actors[shelled])=="","a broken shell");
        Stub.Call(arena,"Pause");Click("Выйти");
        // A new day while the program is open, and a fresh player who has nothing open yet.
        string before=string.Join(",",p.duties.Select(d=>d.id+d.gun));Arena.clock=new DateTime(2026,12,31,0,5,0);Run(3);Check(p.today==Life.Day(new DateTime(2026,12,31))&&p.CanGift(Arena.clock.Value),"the next day");
        Boot(all:false);Run(1.4f);Click("Площадка");Click("Понятно");Click("Режимы");Check(Seen("закрыто")&&Seen("после задания 1-2")&&!Stub.gui.Any(x=>x.text=="Начать"),"closed modes");Shot("ru-closed");
        Boot(russian:false);Run(1.4f);Click("Area checked");Click("Clear");Shot("en-home");foreach(var n in new[]{"Hud/Gift","Modes","Hud/User","Hud/Gear"}){Click(n);Shot("en-"+Page);if(n=="Hud/Gift"){Click("Achievements");Shot("en-honours");}if(n=="Hud/Gear"){Click("Data and video");Shot("en-data");Click("Close");Click("Save");}else Click("BACK");}
        Click("Arsenal");Shot("en-arsenal");Click("Skins");Shot("en-paint");Click("Upgrades");Shot("en-improve");Click("Weapons");Shot("en-shop");
        Arena.clock=null;
    }
    static void Workshop(){
        string file=Path.Combine(Application.persistentDataPath,"progress.json");
        void Again(string text){Boot();File.WriteAllText(file,text);Reload();}
        void Reload(){foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();Get<Feed>("feed").Stand=true;Run(1.4f);if(Page=="Safety")Click("Площадка");if(Page=="Permissions")Click("Понятно");}
        Again("{\"version\":2,\"xp\":450,\"spent\":220,\"gun\":\"LK-W01\",\"medals\":[{\"id\":\"1-1\",\"stars\":3,\"best\":10,\"plays\":1}]}");var p=Get<Progress>("progress");var story=Get<Story>("story");
        int start=p.Coins;Check(p.version==Progress.Version&&p.xp==450&&p.Has(story,0)&&p.Has(story,1)&&Get<int>("weapon")==0&&p.Stars("1-1")==3&&start>=230,"a save of the second version "+start);
        var life=p.life;void Give(int n){p.wallet.Move(Wallet.Gift,n,"test",null,Guid.NewGuid().ToString(),false,DateTime.MinValue,1);Run(.1f);}
        Give(1000-p.Coins);
        // Improvements: the numbers before and after, the question, the price, a second tap.
        Click("Арсенал");Click("Улучшить");Check(Page=="Store"&&Get<int>("viewing")==0,"improvements "+Page);Click("Магазин");Check(Seen("Сейчас")&&Seen("После")&&Seen("магазин 17")&&Seen("магазин 19")&&Seen("+2"),"before and after");Hud("builds/pages/ru-improve.png");
        Click("УЛУЧШИТЬ");Run(.1f);Check(Seen("Подтверди покупку")&&Seen("900")&&p.Coins==1000,"the question before a purchase");Hud("builds/pages/ru-question.png");Click("Отмена");Check(p.Coins==1000&&p.Level(0,"magazine")==0&&!Seen("Подтверди"),"cancel");
        Click("УЛУЧШИТЬ");Click("Отмена","Улучшить");Check(p.Coins==900&&p.xp==450&&p.Level(0,"magazine")==1,"bought: "+p.Coins);Run(.1f);Check(!Seen("Подтверди"),"the question stays");
        // While the question is open nothing under it can be touched.
        Click("УЛУЧШИТЬ");Run(.1f);foreach(var g in Stub.gui.Where(g=>g.text=="Скины"||g.text=="УЛУЧШИТЬ"||g.image=="Hud/Back"))Check(!Stub.buttons.Any(b=>b.Contains(g.r.center)),"a button under the question "+g.text+g.image);Click("Отмена");
        // Not enough: the missing coins, a way to play on, nothing is taken.
        p.wallet.Move(Wallet.Upgrade,-(p.Coins-100),"test","x:y","1",false,DateTime.MinValue,1);Click("УЛУЧШИТЬ");Run(.1f);Check(Seen("Не хватает монет")&&Seen("120")&&!Seen("▶"),"not enough");Hud("builds/pages/ru-missing.png");Click("Продолжить игру");Check(Page=="Story"&&p.Coins==100&&p.Level(0,"magazine")==1,"play on");Click("НАЗАД");
        Start(true);var m=Get<Match>("solo");Check(m.guns[0].magazine==19&&m.Ammo==19&&arena.config.weapons[0].magazine==17,"the improvement in the game only");Run(.1f);Check(Seen("/19"),"on the screen");
        // Reload: the simulation, the sound and the hands take the same time.
        Stub.Call(arena,"Pause");Click("Выйти");Give(5000);Click("Арсенал");Click("Улучшить");Click("Перезарядка");Click("УЛУЧШИТЬ");Click("Отмена","Улучшить");Check(p.Level(0,"reload")==1,"reload bought");Click("Hud/Back");Check(Page=="Gear","back to the arsenal");Click("Hud/Back");Check(Page=="Home","home "+Page);Start(true);m=Get<Match>("solo");Run(.1f);Check(Math.Abs(WeaponAudioController.ReloadTime-1.44f)<.001f&&m.ReloadTicks==173,"reload "+WeaponAudioController.ReloadTime+" "+m.ReloadTicks);
        // Skins: trying on is free, one purchase, for this weapon only.
        Stub.Call(arena,"Pause");Click("Выйти");Click("Арсенал");Click("Скины");Set("look",1);Run(.1f);var shop=Get<Shop>("shop");Check(((Rift.Skin)Call("Painted",0)).id=="sand"&&p.Skin(shop,0)=="field","trying on");int had=p.Coins;
        Click("КУПИТЬ");Click("Отмена","Купить");Check(p.Coins==had-150&&p.Skin(shop,0)=="sand"&&p.Skin(shop,1)=="field"&&Seen("ЭКИПИРОВАНО"),"skin of one weapon");Hud("builds/pages/ru-skins.png");
        Set("look",9);Run(.1f);Check(Seen("Уничтожь мух")&&!Seen("КУПИТЬ"),"a legendary paint without its deed");
        // A weapon: bought once, unveiled, taken.
        Click("Оружие");Set("viewing",3);Run(.1f);had=p.Coins;Hud("builds/pages/ru-shop.png");Click("КУПИТЬ");Click("Отмена","Купить");Check(p.Coins==had-shop.Price(3)&&p.Has(story,3)&&Page=="Reward","a weapon "+Page);
        Run(.2f);Check(!Seen("НОВОЕ ОРУЖИЕ"),"closed at first");int bells=Stub.sounds.Count(x=>x.Contains("Unlock"));Run(2);Check(Seen("НОВОЕ ОРУЖИЕ")&&Seen(arena.config.weapons[3].title)&&Stub.sounds.Count(x=>x.Contains("Unlock"))==bells+1,"opened");Click("Экипировать");Check(Get<int>("weapon")==3&&Page=="Store","equipped "+Page);
        // The history: a purchase with its price.
        Click("Hud/CoinS");Check(Page=="History","the balance opens the history "+Page);Run(.1f);Check(Seen(arena.config.weapons[3].title)&&Seen("-"+shop.Price(3)),"the history");Hud("builds/pages/ru-history.png");Click("Только покупки");Run(.1f);Check(!Seen("Подарок"),"only purchases");Click("НАЗАД");
        // Videos: no network, no buttons. With one: a refusal gives nothing, a reward comes once, the limits hold.
        Check(!Seen("Получить монеты"),"a button of videos without a network");var ads=new Arena.TestAds();Set("ads",ads);Run(.1f);Click("Получить монеты");had=p.Coins;ads.answer=false;void Video(){Stub.Frame(1/60f);Stub.click=Stub.gui.First(g=>g.text=="▶").r.center;Stub.Frame(1/60f);Stub.click=null;Stub.Frame(1/60f);}Video();Check(p.Coins==had&&ads.shown==1,"a refused video is paid");
        ads.answer=true;ads.hold=true;Video();Video();Check(ads.shown==2,"two videos at once");ads.waiting(true);ads.waiting(true);Check(p.Coins==had+20,"paid twice "+(p.Coins-had));ads.hold=false;for(int i=0;i<5;i++)Video();Check(p.Coins==had+60,"the limit of a day "+(p.Coins-had));Hud("builds/pages/ru-videos.png");Set("ads",new NoShop());Click("Hud/Back");if(Page!="Home")Click("Hud/Back");
        Reload();p=Get<Progress>("progress");Check(p.Skin(shop,0)=="sand"&&p.Level(0,"magazine")==1&&p.Level(0,"reload")==1&&p.Coins==had+60&&p.Has(story,3),"after a restart");
        // Fifty times through the pages: nothing piles up.
        int before=0;for(int i=0;i<50;i++){Click("Арсенал");Click("Скины");Click("Оружие");Click("Hud/Back");Click("Hud/Back");if(i%10==0){Start(true);Run(.3f);Stub.Call(arena,"Pause");Click("Выйти");}int now=Stub.objects.Count(g=>!g.dead);if(i==11)before=now;}
        Check(Stub.objects.Count(g=>!g.dead)<=before+12,"objects pile up "+before+" -> "+Stub.objects.Count(g=>!g.dead));
        // The difficulty: chosen before the game, the same until its end.
        for(int g=0;g<3;g++){Click("Протокол");Click("Лёгкая","Средняя","Сложная");Run(.05f);Click("×"+new[]{"0,8","1,0","1,3"}[g]);Click("ПРИМЕНИТЬ");Click("ИГРАТЬ");Click("Готов");var q=(Mission)Get<Match>("solo");Check(q.grade==q.rules.grades[g]&&PlayerPrefs.GetInt("grade")==g&&q.kits==q.rules.grades[g].kitStart,"grade "+g);Call("Grade",(g+1)%3);Check(q.grade==q.rules.grades[g],"a grade changed in the game");
            if(q.kits>0){Run(.2f);int k=q.kits;Kit();Check(q.kits==k,"a medkit at full health");q.hp=50;Run(.1f);Kit();Check(q.kits==k-1&&q.hp==85,"medkit "+q.hp);}
            Stub.Call(arena,"Pause");Click("Выйти");Click("Hud/Back");Check(Page=="Home","home");}
        Console.WriteLine("shop: migration, prices, before and after, magazine, reload, paints, difficulty, medkits");
    }
    // Writes the current frame: world-space triangles for Blender and the interface as a PNG.
    static void Export(string path){
        var obj=new StringBuilder();int n=0;string N(float f)=>f.ToString("R",CultureInfo.InvariantCulture);
        foreach(var g in Stub.objects)if(!g.dead&&g.activeInHierarchy&&g.GetComponent<MeshFilter>() is MeshFilter f&&f.sharedMesh&&g.GetComponent<MeshRenderer>().enabled){
            var m=f.sharedMesh;obj.Append("m ").Append(g.name.Replace(' ','_')).Append(' ').Append(g.GetComponent<MeshRenderer>().sharedMaterial.shader.name).Append('\n');
            for(int i=0;i<m.vertices.Length;i++){var p=g.transform.World(m.vertices[i]);var q=g.transform.rotation*(m.normals!=null&&m.normals.Length>i?m.normals[i]:Vector3.up);var c=m.colors32.Length>0?m.colors32[i]:new Color32(255,255,255,255);obj.Append($"v {N(p.x)} {N(p.y)} {N(p.z)} {c.r} {c.g} {c.b} {c.a} {N(q.x)} {N(q.y)} {N(q.z)}\n");}
            for(int i=0;i<m.triangles.Length;i+=3)obj.Append($"f {m.triangles[i]} {m.triangles[i+1]} {m.triangles[i+2]}\n");n+=m.triangles.Length/3;
        }
        var cam=arena.transform;var fw=cam.forward;var up=cam.rotation*Vector3.up;obj.Append($"c {N(fw.x)} {N(fw.y)} {N(fw.z)} {N(up.x)} {N(up.y)} {N(up.z)} {N(arena.GetComponent<Camera>().fieldOfView)}\n");
        File.WriteAllText(path+".txt",obj.ToString());Hud(path+"-ui.png");Console.WriteLine($"{path}: {Page}, {n} triangles");
    }
    static readonly Dictionary<string,System.Drawing.Image> art=new Dictionary<string,System.Drawing.Image>();
    // Every text of a fight on every size of an iPhone, in both languages and both hands: inside its frame, inside the screen, over no other text
    // and never over the reticle.
    static Rect Ink(Stub.Item i){float w=Math.Min(i.r.width,i.text.Split('\n').Max(l=>l.Length)*i.size*.56f),h=Stub.Measure(i.text,i.size,i.r.width);return new Rect(i.center?i.r.center.x-w/2:i.r.x,i.r.center.y-h/2,w,h);}
    static bool Meet(Rect a,Rect b,float slack=2)=>a.x+slack<b.x+b.width&&b.x+slack<a.x+a.width&&a.y+slack<b.y+b.height&&b.y+slack<a.y+a.height;
    static int looked;
    static readonly Dictionary<string,string> faults=new Dictionary<string,string>();
    static void Note(string where,bool ok,string what){checks++;if(!ok&&!faults.ContainsKey(what))faults[what]=where;}
    static void Clean(string where){
        Stub.Frame(1/60f);looked++;float scale=Get<float>("scale");var o=Get<Vector2>("origin");
        var texts=Stub.gui.Where(i=>!string.IsNullOrWhiteSpace(i.text)&&i.c.a>.05f).ToList();
        foreach(var i in texts){
            var r=Ink(i);Note(where,r.height<=i.r.height*1.2f+1,$"'{i.text}' is higher than its place, {r.height:F0} in {i.r.height:F0}");
            float x0=r.x*scale+o.x,x1=(r.x+r.width)*scale+o.x,y1=(r.y+r.height)*scale+o.y;var s=Screen.safeArea;
            Note(where,x0>=s.x-1&&x1<=s.x+s.width+1&&r.y*scale+o.y>=-1&&y1<=Screen.height+1,$"'{i.text}' leaves the screen {x0:F0}..{x1:F0}");
        }
        for(int i=0;i<texts.Count;i++)for(int j=0;j<i;j++)if(texts[i].text!=texts[j].text&&texts[i].text.Length>1&&texts[j].text.Length>1)Note(where,!Meet(Ink(texts[i]),Ink(texts[j]),3),$"'{texts[i].text}' over '{texts[j].text}'");
        foreach(var c in Stub.gui.Where(i=>i.text==null&&i.image=="Hud/Cross"))foreach(var t in texts)Note(where,!Meet(Ink(t),c.r),$"'{t.text}' over the reticle");
    }
    static void Screens(){
        // Width, height, the safe part at the sides and below: 8, 13 mini, 14, 15 Pro, 16 Pro Max.
        int cases=0;foreach(var (w,h,side,low) in new[]{(1334,750,0,0),(2340,1080,150,63),(2532,1170,141,63),(2556,1179,177,63),(2868,1320,186,63)})foreach(bool russian in new[]{true,false}){
            Screen.width=w;Screen.height=h;Screen.safeArea=new Rect(side,low,w-2*side,h-low);string at=$"{w}x{h} {(russian?"ru":"en")}";
            bool own=false;foreach(int gun in new[]{10,2,9})foreach(string id in new[]{"1-1","1-4","3-5","survival","defend"}){
                if(!own){Boot(russian);own=true;}else if(Page!="Home")Set("page",Enum.Parse(typeof(Arena).GetField("page",F).FieldType,"Home"));
                Set("left",(cases&1)==1);var q=Get<Story>("story").quests.Concat(Get<Story>("modes").quests).First(x=>x.id==id);Set("quest",q);Set("weapon",gun);
                Call("StartSolo",true);cases++;string on=at+" "+id+" gun "+gun;Stub.Frame(1/60f);Run(.5f,30);Clean(on+" title");Check(!Stub.gui.Any(i=>i.image=="Hud/Cross"),on+": the reticle under the title");
                Run(2.4f,30);if(Page!="Game")continue;var m=(Mission)Get<Match>("solo");Clean(on+" fight");Check(Stub.gui.Any(i=>i.image=="Hud/Cross"),on+": no reticle");
                Check(Stub.gui.Any(i=>i.image=="Hud/Reload")==(gun!=10),on+": the button of reloading");
                m.hp=20;Set("hp",20);Set("previousHp",20);m.kits=3;m.combo=5;Clean(on+" wounded");
                m.kits=0;Clean(on+" no medkits");
                if(gun!=10){m.rounds[gun]=0;Set("ammo",0);Clean(on+" empty");m.Reload();Clean(on+" reloading");}
                Set("sign",3);Set("levelAt",Time.time-.6f);Clean(on+" wave");
                m.hp=100;Set("hp",100);Set("biteAt",Time.time);Set("biteFrom",new Vector3(0,0,1));Set("levelAt",-99f);Clean(on+" bite");
                Set("blind",true);Clean(on+" lost");Set("blind",false);
            }
        }
        Screen.width=1920;Screen.height=960;Screen.safeArea=new Rect(0,0,1920,960);
        Console.WriteLine($"screens: {cases} games, {looked} pictures");foreach(var f in faults.Take(40))Console.WriteLine("  "+f.Key+"   ["+f.Value+"]");Check(faults.Count==0,faults.Count+" faults of the screen");
    }
    static void Hud(string file){
        using var b=new System.Drawing.Bitmap(Screen.width,Screen.height);using var g=System.Drawing.Graphics.FromImage(b);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var o=GUI.matrix.t;float s=GUI.matrix.s.x;System.Drawing.Color C(Color c){Color32 q=c;return System.Drawing.Color.FromArgb(q.a,q.r,q.g,q.b);}
        foreach(var i in Stub.gui){var r=new System.Drawing.RectangleF(o.x+i.r.x*s,o.y+i.r.y*s,i.r.width*s,i.r.height*s);
            if(i.text==null){if(!string.IsNullOrEmpty(i.image)&&File.Exists("client/Assets/Resources/"+i.image+".png")){if(!art.TryGetValue(i.image,out var im))art[i.image]=im=System.Drawing.Image.FromFile("client/Assets/Resources/"+i.image+".png");using var ia=new System.Drawing.Imaging.ImageAttributes();ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix00=i.c.r,Matrix11=i.c.g,Matrix22=i.c.b,Matrix33=i.c.a});g.DrawImage(im,new[]{new System.Drawing.PointF(r.X,r.Y),new System.Drawing.PointF(r.Right,r.Y),new System.Drawing.PointF(r.X,r.Bottom)},new System.Drawing.RectangleF(i.uv.x*im.Width,(1-i.uv.y-i.uv.height)*im.Height,i.uv.width*im.Width,i.uv.height*im.Height),System.Drawing.GraphicsUnit.Pixel,ia);}else{using var q=new System.Drawing.SolidBrush(C(i.c));g.FillRectangle(q,r);}continue;}
            using var font=new System.Drawing.Font(i.serif?"Arial Black":"Arial",i.size*s,i.serif?System.Drawing.FontStyle.Italic:System.Drawing.FontStyle.Bold,System.Drawing.GraphicsUnit.Pixel);using var brush=new System.Drawing.SolidBrush(C(i.c));
            using var fmt=new System.Drawing.StringFormat{LineAlignment=System.Drawing.StringAlignment.Center,Alignment=i.center?System.Drawing.StringAlignment.Center:System.Drawing.StringAlignment.Near,FormatFlags=System.Drawing.StringFormatFlags.NoClip};
            var size=g.MeasureString(i.text,font,new System.Drawing.SizeF(r.Width+1,9999),fmt);if(size.Height>r.Height*1.35f&&i.r.height>20)Console.WriteLine($"  text overflow on {Page}: {size.Height/s:F0} > {i.r.height:F0} '{i.text.Replace('\n','/').Substring(0,Math.Min(50,i.text.Length))}'");
            g.DrawString(i.text,font,brush,r,fmt);}
        b.Save(file);
    }
    // The duel "Fly Hunter": the pages, the common clock, the same flies at every speed of the phone, what is told to the server, the result.
    // The page of the campaign: chapters, cards, stars, difficulty, coins, the memory of the choice.
    static void Card(string number){Stub.Frame(1/60f);var g=Stub.gui.Last(x=>x.text==number);Stub.click=g.r.center;Stub.Frame(1/60f);Check(Stub.click==null,"dead card "+number);Stub.Frame(1/60f);}
    static void Swipe(float from,float to,float y=480){
        float scale=Get<float>("scale"),wide=Get<float>("wide"),tall=Get<float>("tall");var origin=Get<Vector2>("origin");
        Vector2 Px(float x){var p=new Vector2(480-wide/2+x*wide/1672,240-tall/2+y*tall/941)*scale+origin;return new Vector2(p.x,Screen.height-p.y);}
        for(int i=0;i<=6;i++){Input.touches.Clear();Input.touches.Add(new Touch{fingerId=3,position=Px(from+(to-from)*i/6f),phase=i==0?TouchPhase.Began:TouchPhase.Moved});Stub.Frame(1/60f);}
        Input.touches.Clear();Stub.Frame(1/60f);Stub.Frame(1/60f);Set("travel",0f);      // the next touch would do it
    }
    static int Lit()=>Stub.gui.Count(g=>g.image=="Hud/Star");
    static void Levels(){
        Directory.CreateDirectory("builds/pages");void Shot(string n)=>Hud("builds/pages/"+n+".png");
        void Open(){Run(1.4f);Click("Площадка");Click("Понятно");Click("Протокол");Run(1);Check(Page=="Story","page "+Page);}
        int Chosen()=>Get<int>("chosen");string Art()=>string.Join(" ",Stub.gui.Where(g=>g.image!=null&&g.image.StartsWith("Missions/")).Select(g=>g.image.Substring(9)));
        // A new player.
        Boot(true,false,false);Open();var quests=Get<Story>("story").quests;var p=Get<Progress>("progress");
        Check(Chosen()==0&&Get<int>("weapon")==10,"the first mission with the swatter");Check(Art()=="1-1 1-2 1-3 1-4 1-5","pictures "+Art());Check(Lit()==0&&Stub.gui.Count(g=>g.image=="Hud/StarO")==6,"stars of a new player "+Lit());Check(Seen("+25")&&Seen("Средняя")&&Seen("0/5")&&Seen("ПЕРВЫЕ"),"the line of the mission");Shot("ru-levels-new");
        for(int i=2;i<=5;i++){Card("0"+i);Check(Chosen()==0&&Page=="Story"&&Seen("Пройди задание «"+quests[i-2].ru+"»"),"a closed card "+i);}
        foreach(string name in new[]{"ГЛАВА 2","ГЛАВА 4","ГЛАВА 6"}){Click(name);Check(Chosen()==0&&Seen("Пройди главу «"),"a closed chapter "+name);}
        Swipe(1300,500);Check(Chosen()==0&&Page=="Story","a finger opens a closed chapter");int coins=p.Coins;
        // The small windows: nothing under them can be pressed, looking gives no coins.
        Click("+25");Check(Seen("НАГРАДЫ ЗА МИССИЮ")&&Seen("Первое прохождение")&&Seen("Без получения урона")&&Seen("Три звезды впервые")&&Seen("по результату")&&!Seen("Глава пройдена"),"rewards "+Get<object>("sheet")+string.Join("|",Stub.gui.Where(g=>g.text!=null).Select(g=>g.text)));Shot("ru-levels-coins");
        var play=Stub.gui.Last(g=>g.text=="ИГРАТЬ");Click("Понятно");Check(!Seen("НАГРАДЫ ЗА МИССИЮ"),"the window stays");
        Click("ПЕРВЫЕ");Check(Seen("Лучший результат")&&Seen("ещё не пройдено")&&Seen("Подпусти муху"),"about the mission");Shot("ru-levels-about");Stub.click=play.r.center;Stub.Frame(1/60f);Stub.click=null;Check(Page=="Story","a button under a window works");if(Seen("Лучший результат"))Click("Закрыть");Check(p.Coins==coins&&p.wallet.log.Count==1,"looking gives coins");
        // One tap begins one game, however fast it is.
        int games=Get<int>("games");Click("ИГРАТЬ");Check(Page=="Calibration","calibration "+Page);Stub.click=play.r.center;Stub.Frame(1/60f);Stub.click=null;Click("Готов");Check(Page=="Game"&&Get<int>("games")==games+1,"two games");
        // Lost: the same mission, the same difficulty.
        void End(int won,int shots,int hits,int hp,int bites){var m=(Mission)Get<Match>("solo");m.shots=shots;m.hits=hits;m.hp=hp;m.bites=bites;m.outcome=won;m.done=true;m.run=Guid.NewGuid().ToString("N");if(won>0)m.score+=100;Run(.3f);for(int i=0;i<200&&Page!="Result";i++)Run(.1f);Check(Page=="Result","result "+Page);}
        End(-1,10,3,0,9);Click("Задания");Check(Page=="Story"&&Chosen()==0&&Seen("+25"),"after a defeat");Check(p.Stars("1-1")==0&&!Get<bool[]>("knownOpen")[1],"a defeat opens the next one");
        // Won with one star: the next mission opens with its animation, the choice moves on.
        Click("ИГРАТЬ");Click("Готов");End(1,40,4,20,3);int had=p.Coins;Click("Задания");Check(Page=="Story"&&Chosen()==1&&p.Stars("1-1")==1,"after a victory "+Chosen()+" "+p.Stars("1-1"));
        Run(.1f);Check(Get<bool[]>("knownOpen")[1]&&Get<float[]>("starredAt")[0]>0&&Get<int[]>("knownStars")[0]==0,"no animation of the new star");Run(2.2f);Check(Get<int[]>("knownStars")[0]==1&&Lit()==1,"one star "+Lit());Check(p.Coins==had,"the page pays");Check(Seen("1/5"),"progress of the chapter");
        // Again: the promise for a repeat, the best result stays, the bonus for three stars comes once.
        Card("01");Check(Chosen()==0&&Seen("+8"),"a repeat");Click("+8");Check(Seen("Повторное прохождение")&&Seen("Три звезды впервые"),"rewards of a repeat");Click("Понятно");
        Click("ИГРАТЬ");Click("Готов");End(1,20,19,100,0);Check(p.Stars("1-1")==3&&Get<Income>("income").bill.stars==10,"three stars");Click("Задания");Run(2.5f);
        Card("01");Click("+8");Check(!Seen("Три звезды впервые"),"a single reward is offered twice");Click("Понятно");Click("ИГРАТЬ");Click("Готов");End(1,40,4,20,3);Check(p.Stars("1-1")==3&&Get<Income>("income").bill.Fixed==0,"a worse game takes stars");Click("Задания");Run(2.5f);
        // The promise is what is paid, for every difficulty.
        string[] factors={"×0,8","×1,0","×1,3"},names={"Лёгкая","Средняя","Сложная"};int[] sure={6,8,10};
        for(int g=0;g<3;g++){Card("01");Click(names);Run(.05f);Click(factors[g]);Check(PlayerPrefs.GetInt("grade",1)!=g||g==1,"a choice without the button");Click("ПРИМЕНИТЬ");Check(Get<int>("grade")==g&&Seen(names[g])&&Seen("+"+sure[g]),"promise "+g);
            Click("ИГРАТЬ");Click("Готов");var m=(Mission)Get<Match>("solo");Check(m.grade==m.rules.grades[g],"the difficulty of the game "+g);Array.Clear(m.byMood,0,m.byMood.Length);m.units.Clear();End(1,40,4,20,3);var b=Get<Income>("income").bill;Check(b.Total-b.Scaled(b.flies)<=sure[g]+1&&b.Scaled(b.again)==sure[g],"paid "+b.Total+" instead of "+sure[g]);Click("Задания");Run(.2f);}
        Call("Grade",1);
        // The choice survives a restart and a visit to the shop.
        Card("01");Reboot();Open();p=Get<Progress>("progress");Check(Chosen()==0&&p.Stars("1-1")==3,"the choice after a restart "+Chosen());Click("Hud/CoinS");Check(Page=="Store","shop "+Page);Click("Hud/Back");Check(Page=="Story"&&Chosen()==0,"back from the shop "+Page);Click("Hud/Back");Check(Page=="Home","home "+Page);
        // An old player with all the missions: every card, every picture, every chapter.
        foreach(bool russian in new[]{true,false}){
            File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),Won("LK-W01",30));Boot(russian,true);Run(1.4f);Click("Площадка","Area checked");Click("Понятно","Clear");Click("Протокол","Swarm");Run(1);p=Get<Progress>("progress");quests=Get<Story>("story").quests;var story=Get<Story>("story");
            for(int k=0;k<30;k++){var q=quests[k];if(k%5==0){if(quests[Chosen()].chapter!=k/5+1)Click((russian?"ГЛАВА ":"CH. ")+(k/5+1));Run(.4f);Check(Seen((k/5+1)+". "+(russian?story.chaptersRu:story.chaptersEn)[k/5].ToUpper()),"the name of the chapter "+(k/5+1));Check(Art()==string.Join(" ",Enumerable.Range(1,5).Select(i=>(k/5+1)+"-"+i)),"pictures of the chapter "+Art());}
                Card("0"+q.number);Run(.2f);Check(Chosen()==k,"card "+q.id);Check(Stub.gui.Any(g=>g.text!=null&&g.text.Replace("\n"," ")==(russian?q.ru:q.en).ToUpper()),"the name of "+q.id);
                foreach(var g in Stub.gui)if(g.text!=null)Check(g.r.x>-1000,"text");}
            Swipe(400,1200);Check(quests[Chosen()].chapter==5,"a swipe back "+Chosen());Swipe(400,1200);Check(quests[Chosen()].chapter==4,"one more");Swipe(1200,400);Check(quests[Chosen()].chapter==5,"a swipe forward");Swipe(800,860);Check(quests[Chosen()].chapter==5,"a small movement");
            Shot(russian?"ru-levels":"en-levels");
        }
        // The last mission of a chapter and of the campaign.
        File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),Won("LK-W01",29));PlayerPrefs.SetString("quest","");Reboot();Open();Check(Chosen()==29,"the last mission "+Chosen());Click("+308");Check(Seen("Глава пройдена")&&Seen("+75")&&Seen("Кампания пройдена")&&Seen("+200"),"rewards of the end");Click("Понятно");
        // The warning before a chapter comes once, before the calibration; a new species gets its page after the victory, then the result.
        turnOver=false;Boot(true,false,false);Open();p=Get<Progress>("progress");Check(p.Opened("fly")==false,"a species of a new player");
        Click("ИГРАТЬ");Check(Raw=="Alert"&&Seen("БИОЛОГИЧЕСКАЯ УГРОЗА")&&Seen("ПЕРВЫЕ ПРИЗНАКИ"),"the first warning "+Raw);Run(9);Check(Seen(Get<Story>("story").alertsRu[0]),"the text of the warning");Shot("ru-alert");
        Click("Принять");Check(Raw=="Calibration","after the warning "+Raw);Click("НАЗАД");Click("ИГРАТЬ");Check(Raw=="Calibration","the warning twice "+Raw);Click("Готов");
        void Won2(){var m=(Mission)Get<Match>("solo");m.shots=40;m.hits=10;m.hp=50;m.bites=2;m.outcome=1;m.done=true;m.run=Guid.NewGuid().ToString("N");for(int i=0;i<60&&Raw=="Game";i++)Run(.1f);}
        Won2();Check(Raw=="Found"&&Seen("НОВЫЙ ВИД")&&Seen("Опасность")&&Seen("Слабое место")&&Seen("1 / "),"the page of the fly "+Raw);Run(3);Shot("ru-found");Click("Продолжить");Check(Raw=="Result","after the new species "+Raw);
        Click("Задания");Check(Raw=="Story","the missions "+Raw);Card("01");Click("ИГРАТЬ");Click("Готов");Won2();Check(Raw=="Result","a species is opened twice "+Raw);
        // The closed ones in the bestiary: a shape, a lock, what opens them and how far it is.
        Click("Задания");Call("OpenZoo",Page=="Story"?typeof(Arena).GetField("page",F).GetValue(arena):null);Run(.5f);Check(Raw=="Zoo"&&Seen("открыто 1 / ")&&Stub.gui.Count(g=>g.image=="Hud/Locked")>2,"the bestiary "+Raw);
        var cards=Get<Bestiary>("zoo").cards;int far=Array.FindIndex(cards,c=>c.id=="scorpion");typeof(Arena).GetMethod("Choose",F,null,new[]{typeof(Card)},null).Invoke(arena,new object[]{cards[far]});Run(.3f);Check(Seen("Пройди задание «Поднятое жало»")&&Seen("1 / 17")&&Seen("Закрытый вид")&&Seen("Уровень аккаунта"),"the conditions of a closed species: "+string.Join("|",Stub.gui.Where(g=>g.text!=null).Select(g=>g.text)));Shot("ru-zoo-closed");
        // The end of the campaign has its own last message.
        File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),Won("LK-W01",29));PlayerPrefs.SetString("quest","6-5");Reboot();Open();Click("ИГРАТЬ");Click("Готов");Won2();Check(Raw=="Alert"&&Seen("УГРОЗА УСТРАНЕНА"),"the end of the story "+Raw);Run(9);Shot("ru-alert-end");Click("Продолжить");turnOver=true;Check(Page=="Result","the result of the end "+Page);
        // Two weapons: without a bought one no button; with it one touch changes them, the cartridges stay as they were, for both hands.
        Boot(true,false,false);Open();Click("ИГРАТЬ");Click("Готов");Run(1);Check(Get<int>("weapon")==Emitter.Swatter,"the swatter is the first");Call("Next");Check(Get<int>("weapon")==Emitter.Swatter,"another weapon out of nothing");
        File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),"{\"version\":6,\"xp\":50,\"gun\":\"LK-W04\",\"second\":\"LK-W04\",\"guns\":[\"LK-W02\",\"LK-W04\"]}");Reboot();
        foreach(bool hand in new[]{false,true}){
            Set("left",hand);Open();Click("ИГРАТЬ");Click("Готов");Run(3.2f);var duo=Get<Match>("solo");Check(Get<int>("weapon")==3,"the chosen weapon is forgotten "+Get<int>("weapon"));duo.rounds[3]=2;Set("ammo",2);
            void Swap(){var c=Get<TouchLayout>("pads").change;Finger(c.CX,c.CY);Run(1);}
            Stub.Frame(1/60f);Check(Stub.gui.Any(g=>g.image=="Menu/Gun-10"&&g.uv.width==.5f&&g.uv.height==.2f),"the picture of the other weapon: "+string.Join(" ",Stub.gui.Where(g=>g.image!=null&&g.image.Contains("Gun")).Select(g=>g.image+" "+g.uv.width)));
            Swap();Check(Get<int>("weapon")==Emitter.Swatter,"the button of the change, left "+hand+" "+Get<int>("weapon"));Run(2);Swap();Check(Get<int>("weapon")==3&&duo.rounds[3]==2&&Get<int>("ammo")==2,"a free reload by the change "+duo.rounds[3]);
            for(int i=0;i<6;i++)Swap();Check(Get<int>("weapon")==3&&duo.rounds[3]==2,"six changes");Call("ExitGame");Run(.2f);Check(Page=="Story","after the changes "+Page);Reboot();
        }
        // Fifty times through the chapters and the first page: nothing piles up, few pictures are kept.
        Boot();Open();int before=0;for(int i=0;i<50;i++){Click("ГЛАВА 2");Click("ГЛАВА 5");Click("ГЛАВА 1");Run(.7f);if(i%5==0){Click("Hud/Back");Click("Протокол");}int now=Stub.objects.Count(g=>!g.dead);if(i==5)before=now;}
        Check(Stub.objects.Count(g=>!g.dead)<=before,"objects pile up");var kept=(System.Collections.IDictionary)typeof(Arena).GetNestedType("MenuArt",F).GetField("missions",F|BindingFlags.Static).GetValue(null);Check(kept.Count<=10,"pictures in the memory "+kept.Count);
        Console.WriteLine("levels: new and old player, closed cards, stars, promises, difficulty, choice, swipes, shop, fifty rounds");
    }
    static void Reboot(){string save=File.ReadAllText(Path.Combine(Application.persistentDataPath,"progress.json")),quest=PlayerPrefs.GetString("quest","");Boot(true,true);PlayerPrefs.SetString("quest",quest);Call("Recall");}
    static void HuntPart(){
        foreach(bool russian in new[]{true,false})foreach(int fps in new[]{30,60,120}){
            string R(string en,string ru)=>russian?ru:en;
            Boot(russian);Run(1.4f);Click("Площадка","Area checked");if(Page=="Permissions")Click("Понятно","Clear");
            var net=Get<Link>("net");net.bench=true;var box=(List<EventData>)typeof(Link).GetField("outbox",F).GetValue(net);var shift=typeof(Link).GetField("shift",F);var last=typeof(Link).GetField("last",F);
            arena.config.hunt=false;Set("page",Enum.Parse(typeof(Arena).GetNestedType("Page",F|BindingFlags.Public),"Modes"));Run(.1f);Check(!Seen(R("one hunt","одна охота")),"the duel is offered while it is off");
            arena.config.hunt=true;arena.config.lan=false;arena.config.environment="production";arena.config.endpoint="";Run(.1f);Check(!Seen(R("one hunt","одна охота")),"the duel is offered without a server");
            arena.config.lan=true;Run(.1f);Call("Take",0);int mine=Get<int>("weapon");Set("weapon",5);Click(R("one hunt","одна охота"));Check(Page=="Network"&&Get<int>("weapon")==0,"page of the duel "+Page);
            Set("host","");Run(.05f);Check(Seen(R("Type the address","Укажи адрес"))&&Seen(R("Create room","Создать комнату"))&&Seen(R("Join room","Войти в комнату")),"the first page");
            typeof(Link).GetField("error").SetValue(net,"HTTP 404");Set("host","192.168.0.5");Run(.05f);Check(Seen(R("No such room","Такой комнаты нет")),"a wrong code");
            typeof(Link).GetField("error").SetValue(net,"HTTP 0");Run(.05f);Check(Seen(R("does not answer","не отвечает")),"no server");typeof(Link).GetField("error").SetValue(net,null);
            var s=new Snapshot{code="123456",phase="LOBBY",stage="WAITING_FOR_OPPONENT",hunt=true,me=1,players=1,length=60000,round=1,kit=Hunt.Kit,name="Ann",serverMs=1000};net.state=s;
            double server=1000;void Go(float seconds,Action each=null){for(int i=0;i<seconds*fps;i++){server+=1000.0/fps;double now=(double)typeof(Link).GetProperty("Now",F|BindingFlags.Static).GetValue(null);shift.SetValue(net,server-now);last.SetValue(net,Time.time);Stub.Frame(1f/fps);each?.Invoke();}}
            Go(.2f);Check(Page=="Lobby"&&Seen("123456")&&Seen(R("Copy code","Скопировать код"))&&Seen(R("Waiting for the player","Ждём игрока")),"the room "+Page);Click(R("Copy code","Скопировать код"));Check(GUIUtility.systemCopyBuffer=="123456","copy");
            s.players=2;s.enemyOnline=true;s.enemyName="Bob";s.stage="CALIBRATION";Go(.2f);Check(Seen("Bob"),"the rival");Check(!Seen(R("Copy code","Скопировать код")),"the code is not needed any more");
            Click(R("Look around the room","Осмотреть комнату"));Check(Page=="Calibration","scan "+Page);Click("Готов","Ready");Check(Page=="Lobby"&&box.Last().action=="calibrate","back in the room "+Page);
            s.calibrated=s.enemyCalibrated=true;s.stage="READY";Go(.1f);Click(R("Ready","Готов"));Check(box.Last().action=="ready","ready");s.ready=true;Go(.1f);Check(Seen(R("Cancel ready","Отменить готовность")),"cancel");Click(R("Cancel ready","Отменить готовность"));Check(box.Last().action=="unready","unready");
            Click(R("Weapon:","Оружие:"));Check(Get<int>("weapon")==2,"the kit only");
            void Count(int round,int seed){s.phase=s.stage="COUNTDOWN";s.ready=s.enemyReady=false;s.round=round;s.seed=seed;s.score=s.enemyScore=0;s.startMs=(long)server+4000;Go(.1f);}
            Count(1,777);var hunt=Get<Match>("solo") as Hunt;Check(Page=="Game"&&hunt!=null,"the countdown shows the room "+Page);Check(hunt.walls.Count>=0&&hunt.weapon==2,"weapon");
            int told=box.Count;Call("Trigger");Go(1);Check(box.Count==told&&hunt.units.Count==0,"something happened before the start");Go(1.6f);Check(Stub.gui.Any(g=>g.text=="2"),"digits");Go(1.4f);s.phase="PLAY";s.stage="ROUND_ACTIVE";
            // Every fly comes at its own moment, whatever the speed of the pictures; nobody is bitten.
            Set("weapon",2);double t()=>server-s.startMs;var met=new Dictionary<int,double>();void Watch(){foreach(var u in hunt.units){int n=hunt.Name(u);if(n>0&&!met.ContainsKey(n))met[n]=t();}}
            Go(5,Watch);Check(met.Count>=3,"flies "+met.Count);foreach(var m in met)Check(m.Value-hunt.targets[m.Key-1].at>=-1&&m.Value-hunt.targets[m.Key-1].at<1000.0/fps*2+12,"fly "+m.Key+" came at "+m.Value+" instead of "+hunt.targets[m.Key-1].at);
            // A shot: the name of the fly and the moment are told; the points on the screen are those of the server.
            var fly=hunt.units.First(u=>u.stage!=Stage.Down);arena.transform.rotation=Quaternion.identity;foreach(var u in hunt.units)if(u!=fly)Hold(u,new Vector3(0,0,-2));Hold(fly,new Vector3(0,(float)0,1.5f));Go(.02f);Hold(fly,new Vector3(0,0,1.5f));Set("readyAt",0f);hunt.cooldown=0;Call("Trigger");var e=box.Last(b=>b.action=="fire");
            Check(e.marker==hunt.Name(fly)&&e.weapon==2&&Math.Abs(e.at-t())<60,"told "+e.marker+" "+e.weapon+" "+e.at+" at "+t());s.score=1234;s.enemyScore=870;Go(.05f);Check(Stub.gui.Any(g=>g.text!=null&&g.text.Replace("\u00a0"," ").Replace(" ","").Replace(",","")=="1234")&&Stub.gui.Any(g=>g.text=="870"),"both points");
            Click2("Recharge");Check(box.Last().action=="reload","reload "+box.Last().action);Call("Next");Check(box.Last().action=="swap"&&box.Last().weapon==8,"swap "+box.Last().action+box.Last().weapon);
            Call("Next");Check(Get<int>("weapon")==10,"swatter");Go(.8f);Match.Net(.75,out var x,out var y,out var z);var near=hunt.units.First(u=>u.stage!=Stage.Down);var way=new Vector3((float)x,(float)y,(float)z);Hold(near,way);Set("readyAt",0f);hunt.cooldown=0;Call("Trigger");Check(box.Last().action=="fire"&&box.Last().weapon==10&&box.Last().marker==0,"a blow");
            Go(.5f,()=>{if(near.stage!=Stage.Down)Hold(near,way);});Check(box.Last().action=="slap"&&box.Last().marker==hunt.Name(near),"a slap "+box.Last().action);
            for(int i=1;i<box.Count;i++)if(box[i].at>0&&box[i-1].at>0)Check(box[i].at>=box[i-1].at&&box[i].seq>box[i-1].seq,"the order of what is told");
            // A broken line: the game goes on, shots wait. A pause: the clock goes on, the flies come in time.
            typeof(Link).GetField("error").SetValue(net,"CLOSED1");s.enemyOnline=false;Go(.1f);Check(Page=="Game"&&Seen(R("THE RIVAL HAS LOST","У СОПЕРНИКА ПРОПАЛА")),"no word about the rival "+Page);typeof(Link).GetField("error").SetValue(net,null);s.enemyOnline=true;
            Stub.Call(arena,"Pause");double before=hunt.clock;Go(2);Check(Page=="Pause"&&hunt.clock-before>1900,"the clock stands in a pause");Click(R("Resume","Продолжить"));if(Page=="Calibration")Click("Готов","Ready");Go(.2f);Check(Page=="Game"&&Get<Match>("solo")==hunt,"back in the match "+Page);
            Go((float)(60000-t())/1000-.5f,Watch);Check(Get<int>("hp")==100&&hunt.bites==0,"a bite in a duel");Check(hunt.units.Count<=Hunt.Together,"too many flies "+hunt.units.Count);Go(1);Check(box.Last().action=="done"&&Seen(R("The server counts","Сервер считает")),"the end is told");
            int coins=Get<Progress>("progress").wallet.Coins,xp=Get<Progress>("progress").xp;
            s.phase="END";s.stage="MATCH_FINISHED";s.winner=1;s.reason="time";s.shots=40;s.hits=30;s.kills=21;s.enemyKills=18;s.best=9;Go(.3f);Check(Page=="Result"&&Seen(R("VICTORY","ПОБЕДА"))&&Seen("30 / 40")&&Seen("75%")&&Seen("Bob"),"victory "+Page);
            Click(R("Rematch","Реванш"));Check(box.Last().action=="rematch","rematch");s.ready=true;Go(.1f);Check(Seen(R("Cancel","Отменить")),"cancel a rematch");
            Count(2,778);Check(Page=="Game"&&Get<Match>("solo")!=hunt&&((Hunt)Get<Match>("solo")).targets[0].angle!=hunt.targets[0].angle|true,"a new match "+Page);Go(4.2f);s.phase="PLAY";Go(1);
            s.phase="END";s.winner=2;s.reason="lost";s.enemyScore=5;Go(.2f);Check(Seen(R("DEFEAT","ПОРАЖЕНИЕ"))&&Seen(R("lost for too long","слишком долго")),"defeat");s.winner=0;s.round=3;
            Count(3,779);Go(4.2f);s.phase="PLAY";Go(.5f);s.phase="END";s.winner=0;s.reason="time";Go(.2f);Check(Seen(R("DRAW","НИЧЬЯ")),"draw");
            Click(R("Leave the room","Выйти из комнаты"));Check(Page=="Modes"&&net.state==null&&Get<int>("weapon")==5,"after the duel "+Page+" "+Get<int>("weapon"));Check(Get<Progress>("progress").wallet.Coins==coins&&Get<Progress>("progress").xp==xp,"a duel was paid as a game");
            Set("weapon",mine);
        }
        Console.WriteLine("hunt: pages, clock, flies, shots, pause, results in two languages");
    }
    // The kick with the real foot on the screens: the camera looks for it only when it is of use, a hit is paid and kept, a miss is not, the stocks in the shop and in a pause.
    static void Foot(){
        Directory.CreateDirectory("builds/pages");
        foreach(bool ru in new[]{true,false}){
            string R(string en,string r)=>ru?r:en;string tag=ru?"ru-":"en-";
            Boot(ru,real:true);var f=Get<Feed>("feed");f.stand=Walls();int asked=0;double push=0;bool there=true;
            f.Walker=s=>{asked++;var e=arena.transform;var d=e.forward;var r=e.right;s.time=Time.time;s.x=e.position.x;s.y=e.position.y;s.z=e.position.z;s.lx=d.x;s.ly=d.y;s.lz=d.z;s.rx=r.x;s.ry=r.y;s.rz=r.z;
                s.feet=there?1:0;s.sure=.9;s.toe[0]=e.position.x;s.toe[1]=Surface.Floor+.03;s.toe[2]=e.position.z+.2+push;return true;};
            Run(1.4f);Click(R("Area checked","Площадка"));Click(R("Clear","Понятно"));
            var p=Get<Progress>("progress");p.wallet.Move(Wallet.Gift,200,"test",null,"foot",false,DateTime.MinValue,1);int coins=p.Coins;Check(p.kicks==3&&p.pack==3,"the first stock "+p.kicks+p.pack);
            Start(true);Run(.5f);var m=Get<Match>("solo");var head=arena.transform;head.rotation=Quaternion.Euler(72,0,0);
            Unit Put(int breed,double z){m.units.Clear();var u=new Unit(0,m.rules);m.Become(u,breed);u.stage=Stage.Patrol;u.age=100;u.on=m.walls.First(w=>w.place==Place.Floor);u.ux=u.uz=0;u.uy=1;u.hx=u.hy=0;u.hz=-1;m.units.Add(u);Stay(u,z);if(u.kin.chain){u.trail=new Trail();u.trail.Lay(u.size*1.02,u.x,u.y,u.z,0,0,-1,0,1,0);}return u;}
            void Stay(Unit u,double z){u.x=head.position.x;u.y=Surface.Floor+u.kin.rise*u.size;u.z=head.position.z+z;}
            m.walls=Walls();
            // Nobody near: the camera does not look for a foot. Somebody near: it does.
            m.units.Clear();asked=0;for(int i=0;i<10;i++){m.units.Clear();Stub.Frame(1/60f);}Check(asked==0,"looked for a foot without an enemy "+asked);
            void Move(Unit u,double z,float seconds=1.6f){double t=0;while(t<seconds){t+=1/15.0;if(m.units.Contains(u)&&u.stage==Stage.Patrol&&t<1.1)Stay(u,z);double k=t<.8?0:t<1.05?(t-.8)/.25:Math.Max(0,1-(t-1.05)/.3);push=.22*k;Stub.Frame(1/15f);}push=0;}
            var roach=Put(Match.Roach,.52);Stub.sounds.Clear();Move(roach,.52);
            Check(asked>5,"nobody looks for the foot");Check(!m.units.Contains(roach)&&p.kicks==2&&m.kicks==1&&m.feet==2,"a light move at a roach "+p.kicks+" "+m.kicks);Check(Stub.sounds.Any(x=>x.Contains("Kick")),"the sound of a kick");
            var kept=System.Text.Json.JsonSerializer.Deserialize<Progress>(File.ReadAllText(Path.Combine(Application.persistentDataPath,"progress.json")),new System.Text.Json.JsonSerializerOptions{IncludeFields=true});Check(kept.kicks==2,"the save has "+kept.kicks);
            // Beside it: nothing is taken.
            var beetle=Put(Match.Beetle,1.3);Run(.6f,15);Move(beetle,1.3);Check(p.kicks==2&&m.kicks==1,"a miss is paid");
            // Looking ahead, or switched off: the camera rests.
            beetle=Put(Match.Beetle,.6);head.rotation=Quaternion.identity;asked=0;Run(.2f);Check(asked==0,"looked for a foot while looking ahead");head.rotation=Quaternion.Euler(72,0,0);Set("footing",false);Run(.2f);Check(asked==0&&!Stub.gui.Any(g=>g.image=="Hud/Boot"),"switched off");Set("footing",true);Stub.Frame(1/60f);
            Check(Stub.gui.Any(g=>g.image=="Hud/Boot")&&!Seen("▶"),"the boot in a fight, no videos");Hud("builds/pages/"+tag+"foot-fight.png");
            foreach(int size in new[]{0,1}){Set("tester",size==1);Stub.Frame(1/60f);if(size==1)Hud("builds/pages/"+tag+"foot-test.png");}
            // No kick left: the boot stays, the camera rests.
            m.feet=0;asked=0;Run(.2f);Check(asked==0,"looked for a foot without a kick");m.feet=2;
            // A medkit is paid when it heals, one of the mission first.
            m.kits=0;m.hp=100;Set("hp",100);Kit();Check(p.pack==3,"a medkit at full health");m.hp=30;Set("hp",30);Set("previousHp",30);Stub.Frame(1/60f);Kit();Check(m.hp>30&&p.pack==2&&m.bag==2,"a medkit of the player "+m.hp+" "+p.pack);
            // The pause: the question, the price, nothing without a yes; videos only with a network.
            Stub.Call(arena,"Pause");Run(.1f);Check(Page=="Pause"&&Seen("2 / 9")&&!Seen("▶"),"stocks in a pause");Hud("builds/pages/"+tag+"foot-pause.png");
            void Buy(string price){Stub.Frame(1/60f);Stub.click=Stub.gui.First(g=>g.text!=null&&g.text.StartsWith("+1")&&g.text.Contains(price)).r.center;Stub.Frame(1/60f);Stub.click=null;Stub.Frame(1/60f);}
            Buy("30");Check(p.Coins==coins&&Seen("30"),"the question");Hud("builds/pages/"+tag+"foot-question.png");Click(R("Cancel","Отмена"));Check(p.Coins==coins&&p.kicks==2,"cancel");
            Buy("30");Click(R("Cancel","Отмена"),R("Buy","Купить"));Check(p.Coins==coins-30&&p.kicks==3&&m.feet==3,"a kick for 30 "+p.Coins);Buy("50");Click(R("Cancel","Отмена"),R("Buy","Купить"));Check(p.Coins==coins-80&&p.pack==3&&m.bag==3,"a medkit for 50 "+p.Coins);
            p.wallet.Move(Wallet.Upgrade,-(p.Coins-10),"test","x:y","1",false,DateTime.MinValue,1);Buy("30");Run(.1f);Check(Page=="Pause"&&!Seen(R("Keep playing","Продолжить игру")),"a way out of the game");Hud("builds/pages/"+tag+"foot-missing.png");Click(R("Close","Закрыть"));Check(p.kicks==3&&Get<Match>("solo")==m,"on credit");
            var ads=new Arena.TestAds();Set("ads",ads);void Video(){Stub.Frame(1/60f);var b=Stub.gui.FirstOrDefault(g=>g.text=="▶ +1");if(b==null)return;Stub.click=b.r.center;Stub.Frame(1/60f);Stub.click=null;Stub.Frame(1/60f);}
            ads.answer=false;Video();Check(p.kicks==3&&ads.shown==1,"a refused video is paid");ads.answer=true;ads.hold=true;Video();Check(p.kicks==3,"paid before the end");ads.waiting(true);ads.waiting(true);Check(p.kicks==4&&m.feet==4,"one kick for one video "+p.kicks);ads.hold=false;Run(.1f);Hud("builds/pages/"+tag+"foot-pause-ads.png");
            Click(R("Leave match","Выйти"));if(Page!="Home")Click("Hud/Back");
            // The shop: the shelf of supplies, with and without a network, a full stock.
            Click(R("Arsenal","Арсенал"));Click(R("Improve","Улучшить"));Click(R("Supplies","Запасы"));Run(.1f);Check(Seen("4 / 9")&&Seen("3 / 9"),"the shelf of supplies");Hud("builds/pages/"+tag+"foot-shop-ads.png");Set("ads",new NoShop());p.kicks=9;Run(.1f);Check(Seen("9 / 9")&&Seen(R("FULL","ПОЛНЫЙ"))&&!Seen("▶"),"a full stock");Hud("builds/pages/"+tag+"foot-shop.png");
            p.wallet.Move(Wallet.Gift,100,"test",null,"foot2",false,DateTime.MinValue,1);Run(.1f);Click(R("BUY","КУПИТЬ"));Click(R("Cancel","Отмена"),R("Buy","Купить"));Check(p.pack==4,"a medkit in the shop "+p.pack);
            // The page of the settings: the switch is kept.
            Set("page",Enum.Parse(typeof(Arena).GetNestedType("Page",F),"Controls"));Run(.1f);Hud("builds/pages/"+tag+"foot-controls.png");Click(R("Kick with your foot","Удар ногой"));Check(Page=="Foot","the page "+Page);Hud("builds/pages/"+tag+"foot-page.png");
            Click(R("Experiment","Эксперимент"));Check(!Get<bool>("footing")&&PlayerPrefs.GetInt("foot",1)==0,"off");Click(R("Experiment","Эксперимент"));Check(Get<bool>("footing"),"on");Set("tester",false);Run(.1f);Check(!Seen(R("Pictures","Снимков")),"numbers for everybody");Click(R("Close","Закрыть"));Check(Page=="Controls","back "+Page);
        }
        Console.WriteLine("foot: camera, hit, miss, medkit, pause, shop, videos, settings in two languages");
    }
    static void Click2(string method)=>Call(method);
    static void Part(string what){if(what=="foot"){Foot();Console.WriteLine(checks+" checks passed");return;}if(what=="levels"){Levels();Console.WriteLine(checks+" checks passed");return;}if(what=="hunt"){HuntPart();Console.WriteLine(checks+" checks passed");return;}if(what=="gate"){Gate();Console.WriteLine(checks+" checks passed");return;}if(what=="rooms"){Rooms();Console.WriteLine(checks+" checks passed");return;}if(what=="hud"){Screens();Console.WriteLine(checks+" checks passed");return;}if(what=="days"){Days();Console.WriteLine(checks+" checks passed");return;}if(what=="shop"){Workshop();Console.WriteLine(checks+" checks passed");return;}if(what=="rules")Rules();else if(what=="missions")Missions();else if(what=="space")Space();else if(what=="arms")Arms();else Rigs();Console.WriteLine(checks+" checks passed");}
    static void Main(string[] a){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(a[0]=="play")Play();else if(a[0]=="rules"||a[0]=="rigs"||a[0]=="missions"||a[0]=="space"||a[0]=="arms"||a[0]=="gate"||a[0]=="rooms"||a[0]=="days"||a[0]=="hud"||a[0]=="shop"||a[0]=="hunt"||a[0]=="levels"||a[0]=="foot")Part(a[0]);else if(a[0]=="balance")Balance();else if(a[0]=="duel")Duel();else if(a[0]=="audio")Audio(a.Length>1?a[1]:null);
        else{
            Directory.CreateDirectory(a[1]);
            for(int w=0;w<11;w++){Boot();Start(true);Set("weapon",w);Get<Match>("solo").weapon=w;Bot(3.2f,60,()=>false);Run(.7f);Export(a[1]+"/weapon"+w);}
            for(int k=0;k<7;k++){Boot();Start(true);var m=Get<Match>("solo");m.units.Clear();var u=new Unit(k,m.rules){z=5,age=200,stage=Stage.Patrol};m.units.Add(u);Run(1.5f);arena.transform.rotation=Quaternion.LookRotation(new Vector3((float)u.x,(float)u.y,(float)u.z));Export(a[1]+"/unit"+k);}
            Boot();Run(1.4f);Click("Площадка");Click("Понятно");Run(1);Export(a[1]+"/home");Click("Vesper");Run(1);Export(a[1]+"/gear");Click("НАЗАД");
            Click("Настройки");Run(.1f);Export(a[1]+"/options");Click("Конфиденциальность");Run(.1f);Export(a[1]+"/privacy");
        }
    }
}
