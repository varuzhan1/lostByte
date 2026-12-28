using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using Rift;

sealed class DesktopLab:Form {
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer timer=new Timer{Interval=15};
    readonly Color cyan=Color.FromArgb(0,229,255), amber=Color.FromArgb(255,120,73), purple=Color.FromArgb(150,130,255);
    Match m;
    PointF pointer=new PointF(540,304),beam;
    bool pause;
    int trace;
    public DesktopLab(){
        Text="LostByte    /    Offline gameplay lab";ClientSize=new Size(1080,608);
        MinimumSize=new Size(720,440);DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
        Cursor=Cursors.Cross;KeyPreview=true;
        timer.Tick+=delegate {double dt=clock.Elapsed.TotalSeconds;clock.Restart();if(m!=null&&!pause)m.Update(dt);Invalidate();};
        Deactivate+=delegate{if(m!=null&&!m.done)pause=true;};
        timer.Start();
    }
    static readonly Balance Numbers=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Balance>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"../client/Assets/Resources/Balance.json")));
    void Start(bool wave){m=new Match(wave,Emitter.Defaults(),Numbers);pause=false;trace=0;clock.Restart();}
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode==Keys.T){Start(false);return;}
        if(e.KeyCode==Keys.S){Start(true);return;}
        if(m==null)return;
        if(e.KeyCode==Keys.Escape){m=null;return;}
        if(e.KeyCode==Keys.P){pause=!pause;m.charge=-1;}
        if(pause)return;
        if(e.KeyValue>=48&&e.KeyValue<=57)m.Choose((e.KeyValue+1)%10);
        if(e.KeyCode==Keys.R)m.Reload();
    }
    PointF Project(Unit u){return new PointF(540+(float)(535*u.x/u.z),300-(float)(535*u.y/u.z));}
    float Radius(Unit u){return (float)(278*u.size/u.z);}
    Unit Pick(){
        Unit found=null;
        foreach(Unit u in m.units){
            PointF v=Project(u);float a=v.X-pointer.X,b=v.Y-pointer.Y;
            if(a*a+b*b<=Radius(u)*Radius(u)&&(found==null||found.z>u.z))found=u;
        }
        return found;
    }
    void Fire(){if(m.Fire(Pick())){trace=m.tick+14;beam=pointer;}}
    void Track(MouseEventArgs e){pointer=new PointF(e.X*1080f/ClientSize.Width,e.Y*608f/ClientSize.Height);}
    protected override void OnMouseMove(MouseEventArgs e){Track(e);}
    protected override void OnMouseDown(MouseEventArgs e){
        Track(e);
        if(m==null||m.done){Start(pointer.X>=540);return;}
        if(pause)return;
        if(m.guns[m.weapon].mode==FireMode.Hold)m.Begin();else Fire();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        Track(e);
        if(m!=null&&!pause&&m.guns[m.weapon].mode==FireMode.Hold&&m.charge>=0)Fire();
    }
    void Title(Graphics g,string value,float x,float y,int size,Color color){
        using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(value,f,brush,x,y);
    }
    void Ring(Graphics g,PointF v,float r,Color c,float width){
        using(var p=new Pen(c,width))g.DrawEllipse(p,v.X-r,v.Y-r,2*r,2*r);
    }
    void Orb(Graphics g,PointF v,float r,Color c,int kind,float phase){
        var state=g.Save();g.TranslateTransform(v.X,v.Y);g.RotateTransform(phase);
        using(var p=new Pen(c,4))
        using(var glow=new SolidBrush(Color.FromArgb(42,c)))
        using(var metal=new LinearGradientBrush(new PointF(-r,-r),new PointF(r,r),Color.FromArgb(93,116,156),Color.FromArgb(12,15,30))){
            g.FillEllipse(glow,-r*1.23f,-r*1.23f,r*2.46f,r*2.46f);
            for(int i=0;i<4+kind;i++){
                g.RotateTransform(360f/(4+kind));
                g.FillPolygon(metal,new[]{new PointF(-.34f*r,-.5f*r),new PointF(-.29f*r,-.98f*r),new PointF(.28f*r,-.8f*r),new PointF(.34f*r,-.45f*r)});
                g.DrawArc(p,-r,-r,2*r,2*r,254,24);
            }
            g.FillEllipse(metal,-.68f*r,-.68f*r,1.36f*r,1.36f*r);
            Ring(g,PointF.Empty,.46f*r,c,3);
            g.FillEllipse(Brushes.White,-.16f*r,-.16f*r,.32f*r,.32f*r);
        }
        g.Restore(state);
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(ClientSize.Width/1080f,ClientSize.Height/608f);
        using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,608),Color.FromArgb(9,14,29),Color.FromArgb(20,39,64)))g.FillRectangle(b,0,0,1080,608);
        using(var p=new Pen(Color.FromArgb(52,86,154,222))){
            for(int i=-16;i<=16;i++)g.DrawLine(p,540+i*26,370,540+i*116,608);
            for(int i=0;i<14;i++)g.DrawLine(p,0,370+i*i*2,1080,370+i*i*2);
            for(int i=0;i<120;i++)g.DrawEllipse(p,(i*173)%1080,(i*i*13)%360,2,2);
        }
        Title(g,"L O S T B Y T E     /     0 1                                    OFFLINE    +    SIMULATION",36,25,15,cyan);
        if(m==null||m.done){
            Title(g,m==null?"ORBIT   /   LAB":m.outcome>0?"VICTORY":"DEFEAT",32,90,72,Color.White);
            Title(g,m==null?"Select a drill    /    Mouse to aim and fire":"Score  "+m.score+"     Hits  "+m.hits+" / "+m.shots+"     Best streak  "+m.best,39,192,24,cyan);
            Orb(g,new PointF(847,176),100,purple,4,(float)clock.Elapsed.TotalSeconds);
            for(int i=0;i<2;i++){
                int x=40+i*515;
                using(var b=new SolidBrush(Color.FromArgb(220,12,22,42)))g.FillRectangle(b,x,348,485,155);
                Title(g,i==0?"[ T ]   TRAINING":"[ S ]   SURVIVAL",x+24,371,31,i==0?cyan:amber);
                Title(g,i==0?"10 hits in 60 seconds":"Ten levels of flies",x+26,431,20,Color.White);
            }
        }else{
            foreach(Unit u in m.units){
                PointF v=Project(u);float r=Radius(u);
                Color color=u.stage==Stage.Warn||u.stage==Stage.Attack?amber:cyan;
                Orb(g,v,r,color,u.kind,u.age*.35f);
                Title(g,u.stage==Stage.Warn?"!":u.stage==Stage.Spawn?"...":u.hp.ToString(),v.X-12,v.Y-r-38,17,color);
            }
            if(trace>m.tick)using(var pen=new Pen(cyan,3))g.DrawLine(pen,new PointF(680,548),beam);
            Title(g,"HP   "+m.hp+"      "+m.guns[m.weapon].title+"   "+m.Ammo+" / "+m.guns[m.weapon].magazine,35,58,23,Color.White);
            Title(g,m.campaign?"LEVEL   "+m.level+" / "+m.Levels+"    "+m.score:(60-m.tick/120)+" s    "+m.hits+" / 10",515,58,23,cyan);
            Title(g,"SCORE   "+m.score,832,58,23,Color.White);
            Title(g,pause?"PAUSED    /    P":m.recharge>0?"RELOADING":m.Ammo==0?"EMPTY    /    R":m.charge>=0?(m.tick-m.charge>=72?"RELEASE":"CHARGING"):"",403,482,23,cyan);
            Ring(g,pointer,12,Color.White,2);Ring(g,pointer,2,cyan,2);
        }
        Title(g,"1 - 9   Weapons      0   Sentinel (hold)        R   Reload        P   Pause        Esc   Menu",37,555,18,Color.White);
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        using(var lab=new DesktopLab()){
            if(args.Length==0){Application.Run(lab);return;}
            using(var b=new Bitmap(1080,608)){
                using(var g=Graphics.FromImage(b))lab.OnPaint(new PaintEventArgs(g,lab.ClientRectangle));
                b.Save(args[0],System.Drawing.Imaging.ImageFormat.Png);
                lab.Start(true);while(lab.m.units.Count==0||lab.m.units[0].stage==Stage.Spawn)lab.m.Update(.1);
                lab.pointer=lab.Project(lab.m.units[0]);lab.Fire();
                if(lab.m.hits!=1)throw new Exception("Picking failed");
                using(var g=Graphics.FromImage(b))lab.OnPaint(new PaintEventArgs(g,lab.ClientRectangle));
                b.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
