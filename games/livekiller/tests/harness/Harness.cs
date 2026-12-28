using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Text;
using UnityEngine;using Rift;
static class Harness {
    static int checks;static void Check(bool ok,string s){checks++;if(!ok)throw new Exception(s);}
    static Arena arena;const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static T Get<T>(string n)=>(T)typeof(Arena).GetField(n,F).GetValue(arena);static void Set(string n,object v)=>typeof(Arena).GetField(n,F).SetValue(arena,v);
    static string Page=>typeof(Arena).GetField("page",F).GetValue(arena).ToString();
    static void Run(float seconds,int fps=60){for(int i=0;i<seconds*fps;i++)Stub.Frame(1f/fps);}
    static void Boot(bool russian=true){
        foreach(var g in Stub.objects.ToArray())if(!g.dead)UnityEngine.Object.Destroy(g);
        PlayerPrefs.d.Clear();Input.touches.Clear();Application.systemLanguage=russian?SystemLanguage.Russian:SystemLanguage.English;
        arena=new GameObject("Arena",typeof(Camera),typeof(AudioListener)).AddComponent<Arena>();
    }
    static void Click(params string[] labels){
        Stub.Frame(1/60f);
        var item=Stub.gui.LastOrDefault(i=>i.text!=null&&labels.Any(l=>i.text.Contains(l))&&Stub.buttons.Any(b=>b.Contains(i.r.center)));Check(item!=null,"no button "+labels[0]+" on "+Page+": "+string.Join(" | ",Stub.gui.Where(i=>i.text!=null).Select(i=>i.text)));
        Stub.click=item.r.center;Stub.Frame(1/60f);Check(Stub.click==null,"dead button "+labels[0]+" on "+Page);
    }
    static void Start(bool waves){
        Run(1.4f);if(Page=="Safety")Click("Площадка","Area checked");if(Page=="Permissions")Click("Играть без камеры","Play without camera");
        Click(waves?"Атака дронов":"Тренировка",waves?"Drone survival":"Training");Click("Готов","Ready");Check(Page=="Game","game did not start: "+Page);
    }
    // Follows the nearest unit with one finger and fires with another, like a player would.
    static void Bot(float seconds,int fps,Func<bool> stop){
        bool look=false,fire=false;
        for(int i=0;i<seconds*fps&&!stop();i++){
            var m=Get<Match>("solo");var view=arena.GetComponent<Camera>();var pads=Get<TouchLayout>("pads");float scale=Get<float>("scale");var origin=Get<Vector2>("origin");
            Vector2 Px(float x,float y){var p=new Vector2(x,y)*scale+origin;return new Vector2(p.x,Screen.height-p.y);}
            Input.touches.Clear();
            var target=m?.units.Where(u=>u.stage!=Stage.Shield&&u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Warn?0:1).FirstOrDefault();
            var actors=Get<Dictionary<Unit,GameObject>>("actors");Vector2 delta=Vector2.zero;
            if(target!=null&&actors.TryGetValue(target,out var go)){var s=view.WorldToScreenPoint(go.transform.position);delta=new Vector2(s.x-Screen.width/2,s.y-Screen.height/2)*.35f;}
            Input.touches.Add(new Touch{fingerId=1,position=Px(500,200),deltaPosition=look?delta:Vector2.zero,phase=look?TouchPhase.Moved:TouchPhase.Began});look=true;
            if(m!=null&&m.energy<20&&m.recharge==0)Tap(3,Px(pads.reload.x+20,pads.reload.y+20));
            else if(m!=null&&m.survival&&m.barrier==0&&m.energy>40&&m.units.Any(u=>u.stage==Stage.Warn&&u.next-u.age<40))Tap(3,Px(pads.shield.x+20,pads.shield.y+20));
            bool want=i%24<8;if(want||fire)Input.touches.Add(new Touch{fingerId=2,position=Px(pads.fire.x+30,pads.fire.y+30),phase=!want?TouchPhase.Ended:fire?TouchPhase.Stationary:TouchPhase.Began});fire=want;
            Stub.Frame(1f/fps);
        }
        Input.touches.Clear();
        void Tap(int id,Vector2 p)=>Input.touches.Add(new Touch{fingerId=id,position=p,phase=TouchPhase.Began});
    }
    static void Play(){
        foreach(int fps in new[]{30,60,120})foreach(bool waves in new[]{false,true}){
            Boot(fps!=60);Start(waves);Bot(waves?400:70,fps,()=>Page!="Game");var m=Get<Match>("solo");
            Console.WriteLine($"{fps} FPS {(waves?"survival":"training")}: {Page} outcome {m.outcome} wave {m.wave} hits {m.hits}/{m.shots} hp {m.hp} time {m.tick/120}s");
            Check(Page=="Result","match did not finish");Check(m.hits>5,"bot cannot hit");
            Click("Ещё раз","Rematch");Click("Готов","Ready");Check(Page=="Game"&&Get<Match>("solo").tick<10,"rematch");
        }
        // Interruptions, lost focus and memory warnings
        Stub.Call(arena,"OnApplicationFocus",false);Check(Page=="Pause","focus loss must pause");int tick=Get<Match>("solo").tick;Run(2);Check(Get<Match>("solo").tick==tick,"paused match runs");
        Click("Продолжить","Resume");Click("Готов","Ready");Check(Page=="Game"&&Get<Match>("solo").tick-tick<10,"resume keeps the match");
        Application.RaiseLowMemory();Run(1);Check(Page=="Game","memory warning");
        Stub.Call(arena,"Pause");Click("Выйти","Leave");Check(Page=="Home","leave");
        // Every menu page opens and has a way back
        foreach(var (open,back) in new[]{("Профиль|Profile","НАЗАД|BACK"),("Настройки|Settings","Сохранить|Save"),("Vesper","НАЗАД|BACK")}){Click(open.Split('|'));Check(Page!="Home","page "+open);Click(back.Split('|'));Check(Page=="Home","back from "+open);}
        // Camera denied: the game explains it and continues without the camera
        Boot();Run(1.4f);Click("Площадка");Click("Включать в матчах");Click("Тренировка");Run(1);Check(Page=="CameraIssue","denied camera: "+Page);Click("Продолжить без камеры");Check(Page=="Game","play without camera");
        Rigs();Console.WriteLine(checks+" checks passed");
    }
    // Simple players: chance to hit, seconds between shots and chance to raise the shield in time.
    static void Balance(){
        foreach(var (name,aim,pause,guard) in new[]{("new",.45,.75,.35),("average",.65,.5,.6),("good",.85,.38,.85)}){
            int wins=0;double time=0,wave=0;const int N=400;
            for(int s=0;s<N;s++){
                var r=new System.Random(s);var m=new Match(true,Emitter.Defaults());double next=1;var seen=new HashSet<(Unit,int)>();
                while(!m.done&&m.tick<120*900){
                    m.Update(1/60.0);double t=m.tick/120.0;
                    foreach(var u in m.units)if(u.stage==Stage.Warn&&u.next-u.age<60&&seen.Add((u,u.next))&&m.barrier==0&&r.NextDouble()<guard)m.Shield();
                    if(t<next)continue;next=t+pause*(.7+.6*r.NextDouble());
                    if(m.energy<37&&m.recharge==0){m.Reload();continue;}
                    var a=m.units.Where(u=>u.stage!=Stage.Shield&&u.stage!=Stage.Spawn).OrderBy(u=>u.next-u.age).FirstOrDefault();if(a!=null)m.Fire(r.NextDouble()<aim?a:null);
                }
                if(m.outcome==1)wins++;time+=m.tick/120.0;wave+=m.wave;
            }
            Console.WriteLine($"{name}: wins {100*wins/N}%, average {time/N:F0}s, wave {wave/N:F1}/{Match.Waves}");
        }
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
            Check(step<.02f,"rig shakes at rest");Check(settle<.0005f,"recoil does not settle");
        }
        // A stutter of 0.2 s right after the shot: the recoil must be almost over, as at a steady rate.
        Boot();Start(false);Run(2,60);var r=Get<Rig>("rig");float z0=r.transform.localPosition.z;r.Fire();Stub.Frame(.2f);Stub.Frame(1/60f);Stub.Frame(1/60f);
        float left=(z0-r.transform.localPosition.z)*1000;Console.WriteLine($"rig after a 0.2 s stutter: {left:F2} mm");Check(left<6,"recoil waits for slow frames");
        Check(peaks.Max()/peaks.Min()<1.25f,"recoil depends on FPS");
    }
    static void Audio(string folder){
        Boot();var manager=arena.GetComponent<GameAudioManager>();
        foreach(var c in (AudioClip[])typeof(GameAudioManager).GetField("effects",F).GetValue(manager)){float peak=c.data.Max(Math.Abs);Check(c.data.All(float.IsFinite)&&peak<=.95f&&peak>.05f,"clip "+c.name);if(!c.name.Contains("Bed"))Check(Math.Abs(c.data[0])<.05f&&Math.Abs(c.data[^1])<.05f,"click at the edge of "+c.name);}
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
        int before=Stub.sounds.Count;manager.player.Reload(3);Run(1.3f);Check(Stub.sounds.Skip(before).Count(n=>n.Contains("Complete"))==1,"reload completes once");
        // Room profiles
        Run(2);SoundSettings.space=Chamber.LargeRoom;Run(.1f);before=manager.Voices;manager.player.Fire(5);int echo=manager.Voices;SoundSettings.space=Chamber.Neutral;Run(3);manager.player.Fire(5);Check(echo==manager.Voices+1,"early reflection "+echo);
        // Repeated and late network events
        var events=new AudioEventDispatcher();events.Begin(0);int played=0;foreach(long id in new long[]{0,3,3,3,5,4,5,9,9,2})if(events.Once(id))played++;Check(played==3&&events.Dropped==2,"events "+played+" "+events.Dropped);
        // Haptics: four levels, no merging
        var tap=new HapticFeedbackController{level=0};Check(!tap.Play(Haptic.Heavy),"haptics off");tap.level=3;int felt=0;for(int i=0;i<60;i++){if(tap.Play(Haptic.Light))felt++;Stub.Frame(1/60f);}Check(felt>5&&felt<=15,"haptic pace "+felt);
        for(int l=1;l<4;l++)Check(HapticFeedbackController.Power(Haptic.Heavy,l)>HapticFeedbackController.Power(Haptic.Heavy,l-1),"haptic level");
        Console.WriteLine(checks+" audio checks passed");
    }
    static float[] Wav(string file,out int rate){var b=File.ReadAllBytes(file);rate=BitConverter.ToInt32(b,24);Check(BitConverter.ToInt16(b,22)==1&&BitConverter.ToInt16(b,34)==16,"wav "+file);var d=new float[(b.Length-44)/2];for(int i=0;i<d.Length;i++)d[i]=BitConverter.ToInt16(b,44+i*2)/32768f;return d;}
    // The client side of a duel: snapshots arrive ten times a second with a changing delay, like over the air.
    static void Duel(){
        foreach(int fps in new[]{30,60,120}){
            Boot();Run(1.4f);Click("Площадка");Click("Включать в матчах");arena.config.duel=true;
            var net=Get<Link>("net");var feed=Get<Feed>("feed");feed.Simulated=true;net.bench=true;feed.StandVisible=true;feed.StandLocked=false;Set("consent",true);
            typeof(Arena).GetMethod("OpenDuel",F).Invoke(arena,null);typeof(Arena).GetMethod("StartCalibrated",F).Invoke(arena,null);Check(Page=="Network","duel page "+Page);
            var r=new System.Random(fps);long server=0;var queue=new List<(float at,Snapshot s)>();float next=0;var now=new Snapshot{code="123456",phase="LOBBY",stage="CALIBRATION",me=1,players=2,hp=100,enemyHp=100,maxHp=100,targetWins=2,energy=100,enemyOnline=true,round=1,roundNumber=1,history="",name="",enemyName="Player 2"};float end=0;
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
    static void Hud(string file){
        using var b=new System.Drawing.Bitmap(Screen.width,Screen.height);using var g=System.Drawing.Graphics.FromImage(b);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var o=GUI.matrix.t;float s=GUI.matrix.s.x;System.Drawing.Color C(Color c){Color32 q=c;return System.Drawing.Color.FromArgb(q.a,q.r,q.g,q.b);}
        foreach(var i in Stub.gui){var r=new System.Drawing.RectangleF(o.x+i.r.x*s,o.y+i.r.y*s,i.r.width*s,i.r.height*s);
            if(i.text==null){if(i.image=="LaunchIcon"){using var im=System.Drawing.Image.FromFile("client/Assets/Resources/LaunchIcon.png");g.DrawImage(im,r);}else{using var q=new System.Drawing.SolidBrush(C(i.c));g.FillRectangle(q,r);}continue;}
            using var font=new System.Drawing.Font("Arial",i.size*s,System.Drawing.FontStyle.Bold,System.Drawing.GraphicsUnit.Pixel);using var brush=new System.Drawing.SolidBrush(C(i.c));
            using var fmt=new System.Drawing.StringFormat{LineAlignment=System.Drawing.StringAlignment.Center,Alignment=i.center?System.Drawing.StringAlignment.Center:System.Drawing.StringAlignment.Near,FormatFlags=System.Drawing.StringFormatFlags.NoClip};
            var size=g.MeasureString(i.text,font,new System.Drawing.SizeF(r.Width+1,9999),fmt);if(size.Height>r.Height*1.35f&&i.r.height>20)Console.WriteLine($"  text overflow on {Page}: {size.Height/s:F0} > {i.r.height:F0} '{i.text.Replace('\n','/').Substring(0,Math.Min(50,i.text.Length))}'");
            g.DrawString(i.text,font,brush,r,fmt);}
        b.Save(file);
    }
    static void Main(string[] a){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(a[0]=="play")Play();else if(a[0]=="balance")Balance();else if(a[0]=="duel")Duel();else if(a[0]=="audio")Audio(a.Length>1?a[1]:null);
        else{
            Directory.CreateDirectory(a[1]);
            for(int w=0;w<10;w++){Boot();Start(true);Set("weapon",w);Get<Match>("solo").weapon=w;Bot(3.2f,60,()=>false);Run(.7f);Export(a[1]+"/weapon"+w);}
            for(int k=0;k<5;k++){Boot();Start(true);var m=Get<Match>("solo");m.units.Clear();var u=new Unit(k,0,1,1){next=100000};m.units.Add(u);Run(1.5f);arena.transform.rotation=Quaternion.LookRotation(new Vector3((float)u.x,(float)u.y,(float)u.z));Export(a[1]+"/unit"+k);}
            Boot();Run(1.4f);Click("Площадка");Click("Играть без камеры");Run(1);Export(a[1]+"/home");Click("Vesper");Run(1);Export(a[1]+"/gear");Click("НАЗАД");
            Click("Настройки");Run(.1f);Export(a[1]+"/options");Click("Конфиденциальность");Run(.1f);Export(a[1]+"/privacy");
        }
    }
}
