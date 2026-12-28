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
        Boot();var clips=(AudioClip[])typeof(Foley).GetField("clips",F).GetValue(arena.GetComponent<Foley>());
        foreach(var c in clips.Concat((AudioClip[])typeof(Foley).GetField("guns",F).GetValue(arena.GetComponent<Foley>()))){float peak=c.data.Max(Math.Abs),step=0;for(int i=1;i<c.data.Length;i++)step=Math.Max(step,Math.Abs(c.data[i]-c.data[i-1]));
            Console.WriteLine($"{c.name}: {c.data.Length/(float)c.rate:F2}s peak {peak:F2} edges {c.data[0]:F3} {c.data[^1]:F3}");Check(c.data.All(float.IsFinite)&&peak<=1,"clip "+c.name);}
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
        if(a[0]=="play")Play();else if(a[0]=="balance")Balance();else if(a[0]=="audio")Audio(a.Length>1?a[1]:null);
        else{
            Directory.CreateDirectory(a[1]);
            for(int w=0;w<10;w++){Boot();Start(true);Set("weapon",w);Get<Match>("solo").weapon=w;Bot(3.2f,60,()=>false);Run(.7f);Export(a[1]+"/weapon"+w);}
            for(int k=0;k<5;k++){Boot();Start(true);var m=Get<Match>("solo");m.units.Clear();var u=new Unit(k,0,1,1){next=100000};m.units.Add(u);Run(1.5f);arena.transform.rotation=Quaternion.LookRotation(new Vector3((float)u.x,(float)u.y,(float)u.z));Export(a[1]+"/unit"+k);}
            Boot();Run(1.4f);Click("Площадка");Click("Играть без камеры");Run(1);Export(a[1]+"/home");Click("Vesper");Run(1);Export(a[1]+"/gear");Click("НАЗАД");
            Click("Настройки");Run(.1f);Export(a[1]+"/options");Click("Конфиденциальность");Run(.1f);Export(a[1]+"/privacy");
        }
    }
}
