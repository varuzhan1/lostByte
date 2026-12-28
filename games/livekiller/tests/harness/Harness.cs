using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Text;
using UnityEngine;using Rift;
static class Harness {
    static int checks;static void Check(bool ok,string s){checks++;if(!ok)throw new Exception(s);}
    static Arena arena;const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static T Get<T>(string n)=>(T)typeof(Arena).GetField(n,F).GetValue(arena);static void Set(string n,object v)=>typeof(Arena).GetField(n,F).SetValue(arena,v);
    static string Page=>typeof(Arena).GetField("page",F).GetValue(arena).ToString();
    static void Run(float seconds,int fps=60){for(int i=0;i<seconds*fps;i++)Stub.Frame(1f/fps);}
    static void Boot(bool russian=true,bool keep=false,bool all=true){
        foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);
        PlayerPrefs.d.Clear();if(!keep&&Directory.Exists(Application.persistentDataPath))Directory.Delete(Application.persistentDataPath,true);Directory.CreateDirectory(Application.persistentDataPath);if(!keep&&all)File.WriteAllText(Path.Combine(Application.persistentDataPath,"progress.json"),Won("LK-W01",10));Input.touches.Clear();Application.systemLanguage=russian?SystemLanguage.Russian:SystemLanguage.English;
        arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();
    }
    static readonly string[] Ids={"1-1","1-2","1-3","1-4","1-5","2-1","2-2","2-3","2-4","2-5"};
    // A save of a player who has won the first n missions.
    static string Won(string gun,int n,int version=2)=>"{\"version\":"+version+",\"xp\":50,\"gun\":\""+gun+"\",\"medals\":["+string.Join(",",Ids.Take(n).Select(i=>"{\"id\":\""+i+"\",\"stars\":1,\"best\":0,\"plays\":1}"))+"]}";
    static object Call(string n,params object[] a)=>typeof(Arena).GetMethod(n,F).Invoke(arena,a);
    static bool Seen(string text)=>Stub.gui.Any(g=>g.text!=null&&g.text.Contains(text));
    static void Click(params string[] labels){
        Stub.Frame(1/60f);
        var item=Stub.gui.LastOrDefault(i=>i.text!=null&&labels.Any(l=>i.text.Contains(l))&&Stub.buttons.Any(b=>b.Contains(i.r.center)));Check(item!=null,"no button "+labels[0]+" on "+Page+": "+string.Join(" | ",Stub.gui.Where(i=>i.text!=null).Select(i=>i.text)));
        Stub.click=item.r.center;Stub.Frame(1/60f);Check(Stub.click==null,"dead button "+labels[0]+" on "+Page);
    }
    static void Start(bool waves){
        Run(1.4f);if(Page=="Safety")Click("Площадка","Area checked");if(Page=="Permissions")Click("Играть без камеры","Play without camera");
        Click(waves?"Атака мух":"Тренировка",waves?"Fly swarm":"Training");Click("Готов","Ready");Check(Page=="Game","game did not start: "+Page);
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
                var q=Quaternion.Inverse(view.transform.rotation)*(go.transform.position-view.transform.position);near=q.magnitude<1.05f&&q.z>0&&Math.Abs(q.x)<.35f;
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
        foreach(var (open,back) in new[]{("Профиль|Profile","НАЗАД|BACK"),("Настройки|Settings","Сохранить|Save"),("Арсенал|Arsenal","НАЗАД|BACK")}){Click(open.Split('|'));Check(Page!="Home","page "+open);Click(back.Split('|'));Check(Page=="Home","back from "+open);}
        // Camera denied: the game explains it and continues without the camera
        Boot();Run(1.4f);Click("Площадка");Click("Включать в матчах");Click("Тренировка");Run(1);Check(Page=="CameraIssue","denied camera: "+Page);Click("Продолжить без камеры");Check(Page=="Game","play without camera");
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
        for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Check(Page=="Result"&&m.hp==0&&m.outcome==-1,"game over");Run(.1f);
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
        Boot(true,false,false);Run(1.4f);Click("Площадка");Click("Играть без камеры");Click("Протокол");Run(.1f);Check(Page=="Story","page of the story "+Page);
        Check(Stub.gui.Count(g=>g.text!=null&&g.text.Contains("Закрыто"))==4,"closed missions");
        var quests=Get<Story>("story").quests;
        for(int k=0;k<quests.Length;k++){
            var q=quests[k];if(q.chapter==2&&Page=="Story"&&!Seen(q.id))Click("Глава 2");Click("Начать");Check(Page=="Calibration","calibration");Click("Готов");Check(Page=="Game","mission");
            var m=(Mission)Get<Match>("solo");Check(m.quest.id==q.id,"mission "+m.quest.id+" instead of "+q.id);Run(.6f);
            foreach(var pair in Get<Dictionary<Unit,GameObject>>("actors"))if(pair.Key.kind==Mission.Nest){var tr=pair.Value.transform;var s=pair.Key.on;Vector3 face=tr.rotation*Vector3.up;
                Console.WriteLine($"nest on {s.place} at {tr.position.x:F2} {tr.position.y:F2} {tr.position.z:F2} faces {face.x:F2} {face.y:F2} {face.z:F2}");Check(Vector3.Dot(face,tr.position)<0,"a nest shows its bottom");}
            Check(Stub.gui.Any(g=>g.text==q.ru),"title of the mission");int sat=0,turned=0;
            for(int part=0;part<60&&Page=="Game";part++){m.hp=100;Bot(5,60,()=>Page!="Game");
                foreach(var pair in Get<Dictionary<Unit,GameObject>>("actors")){var fly=pair.Value.GetComponent<Fly>();if(pair.Key.stage==Stage.Rest)sat++;if(fly.sitting!=(pair.Key.stage==Stage.Rest))turned++;}}
            Check(Page=="Result"&&m.outcome==1,"the bot did not finish "+q.id+": "+m.Progress+"/"+m.Total+" "+Page+" hits "+m.hits+"/"+m.shots);Check(turned==0,"pose of a sitting fly");Run(.1f);
            Check(Stub.gui.Any(g=>g.text!=null&&g.text.Contains("Задание выполнено")),"result page");
            Console.WriteLine($"mission {q.id}: {m.tick/120}s, stars {m.Stars}, xp {m.Xp}, hits {m.hits}/{m.shots}");
            // The reward: belongs to the player at once, is shown after a moment, and only then the next mission.
            int prize=Story.Gun(q.unlock);var own=Get<Progress>("progress");Check(own.Has(Get<Story>("story"),prize)&&own.Arsenal(Get<Story>("story"),11)==k+2,"weapon of "+q.id);
            Check(File.ReadAllText(Path.Combine(Application.persistentDataPath,"progress.json")).Contains(q.id),"the reward is saved before it is shown");
            int bells=Stub.sounds.Count(n=>n.Contains("Unlock"));Run(3);Check(Page=="Reward","page of the reward "+Page);Check(!Seen("НОВОЕ ОРУЖИЕ"),"closed at first");Run(1.8f);
            Check(Seen("НОВОЕ ОРУЖИЕ ОТКРЫТО")&&Seen(arena.config.weapons[prize].title)&&Stub.sounds.Count(n=>n.Contains("Unlock"))==bells+1,"opened");
            if(k%2==0){Click("Экипировать");Check(Get<int>("weapon")==prize,"equip the reward");}else{int w=Get<int>("weapon");Click("Продолжить");Check(Get<int>("weapon")==w,"continue keeps the weapon");}
            Check(Page=="Result","back to the result");Run(4);Check(Page=="Result","the reward is shown once");
            Check(Stub.gui.Any(g=>g.text=="Следующее задание")==(k<quests.Length-1),"next mission button");Click("Задания");Check(Page=="Story","back to the missions");
        }
        int xp=Get<Progress>("progress").xp;Boot(true,true);Check(Get<Progress>("progress").xp==xp&&xp>0&&Get<Progress>("progress").Open(quests,9),"progress after a restart");
        // Pause, defeat and the free mode after a mission.
        Run(1.4f);Click("Площадка");if(Page=="Permissions")Click("Играть без камеры");Click("Протокол");Click("Начать");Click("Готов");Run(3);Stub.Call(arena,"Pause");Click("Продолжить");Click("Готов");Check(Page=="Game"&&Get<Match>("solo") is Mission,"resume a mission");
        Get<Match>("solo").hp=5;for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Run(.1f);Check(Page=="Result"&&Stub.gui.Any(g=>g.text=="GAME OVER"),"defeat in a mission");Click("Задания");Click("НАЗАД");Check(Page=="Home","home");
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
    static void Real(bool on){var f=Get<Feed>("feed");typeof(Feed).GetProperty("Spatial").SetValue(f,true);typeof(Feed).GetProperty("Tracking").SetValue(f,on);if(on)typeof(Feed).GetField("trackedAt",F).SetValue(f,Time.realtimeSinceStartup);}
    static Unit Put(int kind,Vector3 at){var m=Get<Match>("solo");var u=new Unit(kind,m.rules){x=at.x,y=at.y,z=at.z,age=200,stage=Stage.Patrol};m.units.Add(u);Hold(u,at);return u;}
    static void Hold(Unit u,Vector3 at){u.x=at.x;u.y=at.y;u.z=at.z;u.vx=u.vy=u.vz=0;}
    static void Space(){
        Boot();Start(true);Real(true);Call("StartSolo",true);var head=arena.transform;var actors=Get<Dictionary<Unit,GameObject>>("actors");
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
        Call("StartSolo",true);g=Get<Match>("solo");Run(4);var before=g.units.ToArray();Check(before.Length>0,"flies");Real(false);Run(.1f);int tick=0;Run(.6f);tick=g.tick;int hp=g.hp;Run(5);
        Check(g.tick==tick&&g.hp==hp&&g.units.SequenceEqual(before)&&actors.Count==before.Length,"the world changed while the phone was lost");Check(Seen("Восстанавливаем отслеживание")||Seen("Задержи телефон")||Seen("предметы"),"hint of a lost place");Check(buzz.Heard==0,"buzzing while waiting");
        Real(true);Run(.2f);Check(g.tick>tick&&before.Where(u=>g.units.Contains(u)).Count()>=before.Length-1&&actors.Count==g.units.Count,"the same flies after the return");
        // Real walls: flies stay inside them.
        var f=Get<Feed>("feed");f.stand=Surface.Plain().Select(s=>new Surface(s.place,new[]{s.x*.6,s.y,s.z*.6},new[]{s.ax,s.ay,s.az},new[]{s.bx,s.by,s.bz})).ToList();Call("StartSolo",true);g=Get<Match>("solo");head.position=Vector3.zero;Run(3);Check(g.walls.Count>=6,"walls of the room");
        double worst=0;for(int i=0;i<60*25;i++){g.hp=100;Stub.Frame(1/60f);foreach(var u in g.units)if(u.stage!=Stage.Spawn)worst=Math.Max(worst,Math.Max(Math.Abs(u.x),Math.Abs(u.z)));}Check(worst<1.95,"a fly behind a real wall "+worst);
        // Pause and resume keep the world.
        before=g.units.ToArray();Stub.Call(arena,"Pause");Run(1);Check(Page=="Pause"&&buzz.Heard==0,"pause");Click("Продолжить");Click("Готов");Check(Page=="Game"&&before.All(u=>g.units.Contains(u)),"flies after a pause");
        Console.WriteLine(checks+" checks passed");
    }
    // The swatter, the arsenal, the drops, the wounds.
    static void Arms(){
        Boot(true,false,false);Check(Get<int>("weapon")==10,"the first weapon is the swatter");var p=Get<Progress>("progress");var story=Get<Story>("story");
        Check(p.Arsenal(story,11)==1&&story.quests.Select(q=>q.unlock).Distinct().Count()==10&&story.quests.All(q=>Story.Gun(q.unlock)>=0),"one weapon at first, ten rewards");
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
        Stub.Call(arena,"Pause");Click("Выйти");Click("Арсенал");Run(.2f);Click("Bulwark");Run(.1f);Check(Seen("Заблокировано")&&Seen("Пройдите уровень")&&Get<int>("weapon")==10&&Get<int>("viewing")==8,"a closed weapon in the arsenal");Click("Мухобойка");Click("НАЗАД");
        // Old and broken saves, and an old choice in the settings.
        string file=Path.Combine(Application.persistentDataPath,"progress.json");
        PlayerPrefs.SetInt("gun",5);File.Delete(file);File.Delete(file+".bak");Boot2();Check(Get<int>("weapon")==10,"an old choice opened a weapon");
        File.WriteAllText(file,"{\"version\":1,\"xp\":80,\"medals\":[{\"id\":\"1-1\",\"stars\":2,\"best\":10,\"plays\":1}]}");Boot2();p=Get<Progress>("progress");Check(p.version==2&&p.xp==80&&p.Has(story,0)&&p.Arsenal(story,11)==2,"a save of the first version");
        Call("Take",0);Boot2();Check(Get<int>("weapon")==0,"the choice after a restart");File.WriteAllText(file,"{broken");Boot2();Check(Get<Progress>("progress").xp==80,"the copy of a broken save");
        void Boot2(){var prefs=new Dictionary<string,object>();foreach(var k in PlayerPrefs.d)prefs[k.Key]=k.Value;foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();}
        // Drops: only from near kills in the view, few of them, the middle and the buttons stay clean, gone after a restart.
        Boot();Start(true);var head=arena.transform;head.rotation=Quaternion.identity;Run(.2f);
        Call("Splash",new Vector3(0,0,5),.14f);Check(Get<int>("splats")==0,"a far fly wetted the screen");Call("Splash",new Vector3(0,0,-1.5f),.14f);Check(Get<int>("splats")==0,"a fly behind wetted the screen");
        for(int i=0;i<20;i++)Call("Splash",new Vector3(0,0,.4f),.4f);int wet=Get<int>("splats");Check(wet>0&&wet<=12,"drops "+wet);
        var drops=(Array)typeof(Arena).GetField("wet",F).GetValue(arena);foreach(var d in drops){var t=d.GetType();float x=(float)t.GetField("x").GetValue(d),y=(float)t.GetField("y").GetValue(d),life=(float)t.GetField("life").GetValue(d);if(life<=0)continue;Check(life>=.4f&&life<=2.5f,"life of a drop");Check(((x-480)/190)*((x-480)/190)+((y-240)/120)*((y-240)/120)>=1,"a drop in the middle");}
        float clock=Get<float>("bloodClock");Stub.Call(arena,"Pause");Run(1);Check(Get<float>("bloodClock")==clock,"drops go on in a pause");Click("Продолжить");Click("Готов");Check(Get<int>("splats")==wet,"drops after a pause");Call("StartSolo",true);Check(Get<int>("splats")==0,"drops after a new start");
        // Wounds: strength, order, no double tap, once at the end, silence when it is switched off.
        var w=new HapticFeedbackController();Run(1);Check(!w.Damage(10,10)&&!w.Damage(10,20),"no wound");Check(HapticFeedbackController.DamageStyle(5,95)==0&&HapticFeedbackController.DamageStyle(10,60)==1&&HapticFeedbackController.DamageStyle(20,60)==2&&HapticFeedbackController.DamageStyle(5,15)==2,"strength of a wound");
        Check(w.Play(Haptic.Light)&&w.Damage(100,95),"a wound goes over a shot");Check(!w.Play(Haptic.Heavy)&&!w.Play(Haptic.Warn)&&!w.Damage(95,90),"one tap for one moment");Check(w.Play(Haptic.Event)==false&&w.Play(Haptic.Victory),"the end goes over a wound");
        Run(1);w.level=0;Check(!w.Damage(90,10)&&!w.Play(Haptic.Bite),"vibration is off");
        haptics=Get<HapticFeedbackController>("haptics");m=Get<Match>("solo");m.hp=5;for(int i=0;i<60*120&&Page=="Game";i++)Stub.Frame(1/60f);Check(Page=="Result","the end");felt=haptics.Count;Run(2);Check(haptics.Count==felt,"vibration after the end");
        Console.WriteLine(checks+" checks passed");
    }
    static void Audio(string folder){
        Boot();var manager=arena.GetComponent<GameAudioManager>();
        foreach(var c in (AudioClip[])typeof(GameAudioManager).GetField("effects",F).GetValue(manager)){float peak=c.data.Max(Math.Abs);Check(c.data.All(float.IsFinite)&&peak<=.95f&&peak>.05f,"clip "+c.name);if(!c.name.Contains("Bed"))Check(Math.Abs(c.data[0])<.05f&&Math.Abs(c.data[^1])<.05f,"click at the edge of "+c.name);}
        for(int k=0;k<3;k++){var d=Buzz.Loop(k);double step=0;for(int i=1;i<d.Length;i++)step=Math.Max(step,Math.Abs(d[i]-d[i-1]));Check(d.All(float.IsFinite)&&Math.Abs(d[0]-d[^1])<=step,"the loop of the wings "+k+" has a seam");}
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
            Boot();Run(1.4f);Click("Площадка");Click("Включать в матчах");arena.config.duel=true;
            var net=Get<Link>("net");var feed=Get<Feed>("feed");feed.Simulated=true;net.bench=true;feed.StandVisible=true;feed.StandLocked=false;Set("consent",true);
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
    static void Hud(string file){
        using var b=new System.Drawing.Bitmap(Screen.width,Screen.height);using var g=System.Drawing.Graphics.FromImage(b);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var o=GUI.matrix.t;float s=GUI.matrix.s.x;System.Drawing.Color C(Color c){Color32 q=c;return System.Drawing.Color.FromArgb(q.a,q.r,q.g,q.b);}
        foreach(var i in Stub.gui){var r=new System.Drawing.RectangleF(o.x+i.r.x*s,o.y+i.r.y*s,i.r.width*s,i.r.height*s);
            if(i.text==null){if(!string.IsNullOrEmpty(i.image)&&File.Exists("client/Assets/Resources/"+i.image+".png")){if(!art.TryGetValue(i.image,out var im))art[i.image]=im=System.Drawing.Image.FromFile("client/Assets/Resources/"+i.image+".png");using var ia=new System.Drawing.Imaging.ImageAttributes();ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix00=i.c.r,Matrix11=i.c.g,Matrix22=i.c.b,Matrix33=i.c.a});g.DrawImage(im,new[]{new System.Drawing.PointF(r.X,r.Y),new System.Drawing.PointF(r.Right,r.Y),new System.Drawing.PointF(r.X,r.Bottom)},new System.Drawing.RectangleF(i.uv.x*im.Width,(1-i.uv.y-i.uv.height)*im.Height,i.uv.width*im.Width,i.uv.height*im.Height),System.Drawing.GraphicsUnit.Pixel,ia);}else{using var q=new System.Drawing.SolidBrush(C(i.c));g.FillRectangle(q,r);}continue;}
            using var font=new System.Drawing.Font(i.serif?"Times New Roman":"Arial",i.size*s,System.Drawing.FontStyle.Bold,System.Drawing.GraphicsUnit.Pixel);using var brush=new System.Drawing.SolidBrush(C(i.c));
            using var fmt=new System.Drawing.StringFormat{LineAlignment=System.Drawing.StringAlignment.Center,Alignment=i.center?System.Drawing.StringAlignment.Center:System.Drawing.StringAlignment.Near,FormatFlags=System.Drawing.StringFormatFlags.NoClip};
            var size=g.MeasureString(i.text,font,new System.Drawing.SizeF(r.Width+1,9999),fmt);if(size.Height>r.Height*1.35f&&i.r.height>20)Console.WriteLine($"  text overflow on {Page}: {size.Height/s:F0} > {i.r.height:F0} '{i.text.Replace('\n','/').Substring(0,Math.Min(50,i.text.Length))}'");
            g.DrawString(i.text,font,brush,r,fmt);}
        b.Save(file);
    }
    static void Part(string what){if(what=="rules")Rules();else if(what=="missions")Missions();else if(what=="space")Space();else if(what=="arms")Arms();else Rigs();Console.WriteLine(checks+" checks passed");}
    static void Main(string[] a){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(a[0]=="play")Play();else if(a[0]=="rules"||a[0]=="rigs"||a[0]=="missions"||a[0]=="space"||a[0]=="arms")Part(a[0]);else if(a[0]=="balance")Balance();else if(a[0]=="duel")Duel();else if(a[0]=="audio")Audio(a.Length>1?a[1]:null);
        else{
            Directory.CreateDirectory(a[1]);
            for(int w=0;w<11;w++){Boot();Start(true);Set("weapon",w);Get<Match>("solo").weapon=w;Bot(3.2f,60,()=>false);Run(.7f);Export(a[1]+"/weapon"+w);}
            for(int k=0;k<7;k++){Boot();Start(true);var m=Get<Match>("solo");m.units.Clear();var u=new Unit(k,m.rules){z=5,age=200,stage=Stage.Patrol};m.units.Add(u);Run(1.5f);arena.transform.rotation=Quaternion.LookRotation(new Vector3((float)u.x,(float)u.y,(float)u.z));Export(a[1]+"/unit"+k);}
            Boot();Run(1.4f);Click("Площадка");Click("Играть без камеры");Run(1);Export(a[1]+"/home");Click("Vesper");Run(1);Export(a[1]+"/gear");Click("НАЗАД");
            Click("Настройки");Run(.1f);Export(a[1]+"/options");Click("Конфиденциальность");Run(.1f);Export(a[1]+"/privacy");
        }
    }
}
