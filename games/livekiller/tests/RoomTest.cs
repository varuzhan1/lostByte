using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rift;
// Flies, furniture and a player who sees only what the picture shows: rooms.exe FROM TO runs that many random games, every one can be repeated by its number.
// TRUE things are what stands in the room. KNOWN things are what the phone has measured: less, later and not exactly.
// The bot gets the view (what is drawn inside the frame), the arrows and nothing else; the checker knows everything.
// It says nothing about how well a real phone measures a real room.
static class RoomTest {
 static readonly System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static readonly Balance n=js.Deserialize<Balance>(File.ReadAllText("client/Assets/Resources/Balance.json"));
 static readonly Story story=js.Deserialize<Story>(File.ReadAllText("client/Assets/Resources/Story.json"));
 static readonly Story modes=js.Deserialize<Story>(File.ReadAllText("client/Assets/Resources/Modes.json"));
 // The mode "infection" in the same rooms, with the same players: rooms.exe FROM TO infection.
 static bool sick;
 const double WideTan=.64,TallTan=.30;      // half of the picture of a phone held flat

 class Box { public string name;public double[] a,b;public double known=0,gone=1e9;public bool never;
    public Box(string what,double x0,double y0,double z0,double x1,double y1,double z1){name=what;a=new[]{x0,y0,z0};b=new[]{x1,y1,z1};}
    public double Deep(double x,double y,double z){return Math.Min(Math.Min(Math.Min(x-a[0],b[0]-x),Math.Min(y-a[1],b[1]-y)),Math.Min(z-a[2],b[2]-z));}
    public bool Main{get{return name=="wall"||name=="floor"||name=="ceiling";}}
    // Metres along a ray to this box or -1; from inside it is 0.
    public double Ray(double[] o,double[] d,double most){double t0=0,t1=most;for(int i=0;i<3;i++){if(Math.Abs(d[i])<1e-9){if(o[i]<=a[i]||o[i]>=b[i])return -1;continue;}double p=(a[i]-o[i])/d[i],q=(b[i]-o[i])/d[i];if(p>q){double t=p;p=q;q=t;}t0=Math.Max(t0,p);t1=Math.Min(t1,q);if(t0>t1)return -1;}return t0;}
 }
 class Scene {
    public string name;public List<Box> all=new List<Box>();public double floor=-1.6,top=1.2,now;public bool relief;public double noise,slack=1;public Random dice;public Dictionary<Box,double> fronts=new Dictionary<Box,double>();
    public void Add(string what,double x,double z,double w,double d,double y0,double y1){all.Add(new Box(what,x-w/2,floor+y0,z-d/2,x+w/2,floor+y1,z+d/2));}
    public void Legs(double x,double z,double w,double d,double h){foreach(int i in new[]{-1,1})foreach(int k in new[]{-1,1})Add("leg",x+i*(w/2-.03),z+k*(d/2-.03),.05,.05,0,h);}
    public void Board(string what,double x,double z,double w,double d,double h){Add(what,x,z,w,d,h-.04,h);Legs(x,z,w,d,h-.04);}
    public void Chair(double x,double z,int side){Board("chair seat",x,z,.44,.44,.46);if(side==0)Add("chair back",x,z+.20,.44,.04,.46,.95);else if(side==1)Add("chair back",x,z-.20,.44,.04,.46,.95);else Add("chair back",x+(side==2?.20:-.20),z,.04,.44,.46,.95);}
    public bool Known(Box s){return !s.never&&now>=s.known&&now<s.gone+1.5;}
    public bool There(Box s){return now<s.gone;}
    double Cast(double[] o,double[] d,double most,double r,double[] across){
        double best=-1;
        foreach(Box s in all){
            if(!Known(s))continue;double t0=0,t1=most;int axis=-1;double sign=0;bool miss=false;
            for(int i=0;i<3&&!miss;i++){
                double lo=s.a[i]-r,hi=s.b[i]+r;if(Math.Abs(d[i])<1e-9){if(o[i]<=lo||o[i]>=hi)miss=true;continue;}
                double p=(lo-o[i])/d[i],q=(hi-o[i])/d[i],e=-1;if(p>q){double t=p;p=q;q=t;e=1;}
                if(p>t0){t0=p;axis=i;sign=e;}if(q<t1)t1=q;if(t0>t1)miss=true;
            }
            if(miss||axis<0||best>=0&&t0>=best)continue;best=t0;across[0]=across[1]=across[2]=0;across[axis]=sign;
        }
        return best;
    }
    readonly double[] thin=new double[3];
    public double Probe(double x,double y,double z,double dx,double dy,double dz,double most,double r,double[] across){
        var o=new[]{x,y,z};var d=new[]{dx,dy,dz};double t=r>0?Cast(o,d,most,r,across):-1;
        double k=Cast(o,d,most+r,0,thin);if(k>=0&&(t<0||k-r<t)){t=Math.Max(0,k-r);Array.Copy(thin,across,3);}
        return t<0||noise==0?t:Math.Max(0,t+(dice.NextDouble()*2-1)*noise);
    }
    // The planes a phone finds: the shell, the tops, some fronts of large things.
    public List<Surface> Planes(){
        var list=new List<Surface>();
        foreach(Box s in all){
            if(!Known(s))continue;double q=noise*(dice.NextDouble()*2-1)*.5;
            double cx=(s.a[0]+s.b[0])/2,cy=(s.a[1]+s.b[1])/2,cz=(s.a[2]+s.b[2])/2,hx=(s.b[0]-s.a[0])/2,hy=(s.b[1]-s.a[1])/2,hz=(s.b[2]-s.a[2])/2;
            if(s.name=="floor")list.Add(new Surface(Place.Floor,new[]{cx,s.b[1]+q,cz},new[]{hx,0,0},new[]{0,0,hz}));
            else if(s.name=="ceiling")list.Add(new Surface(Place.Ceiling,new[]{cx,s.a[1]+q,cz},new[]{hx,0,0},new[]{0,0,hz}));
            else if(s.name=="wall")list.Add(hx<hz?new Surface(Place.Wall,new[]{(cx>0?s.a[0]:s.b[0])+q,cy,cz},new[]{0,0,hz},new[]{0,hy,0}):new Surface(Place.Wall,new[]{cx,cy,(cz>0?s.a[2]:s.b[2])+q},new[]{hx,0,0},new[]{0,hy,0}));
            else{
                if(hx>.15&&hz>.15&&s.b[1]<.3)list.Add(new Surface(Place.Table,new[]{cx,s.b[1]+q,cz},new[]{hx,0,0},new[]{0,0,hz}));
                double front;if(!fronts.TryGetValue(s,out front))fronts[s]=front=dice.NextDouble();
                if(hy>.4&&front<.5&&(hx>.3||hz>.3))list.Add(hx<hz?new Surface(Place.Wall,new[]{cx>0?s.a[0]:s.b[0],cy,cz},new[]{0,0,hz},new[]{0,hy,0}):new Surface(Place.Wall,new[]{cx,cy,cz>0?s.a[2]:s.b[2]},new[]{hx,0,0},new[]{0,hy,0}));
            }
        }
        return list;
    }
    public double Deep(double x,double y,double z,out string what){double best=-9;what="";foreach(Box s in all)if(There(s)&&Known(s)&&now>s.known+1.5){double d=s.Deep(x,y,z);if(d>best){best=d;what=s.name;}}return best;}
    // A straight look: 0 is free, 1 a thing that the phone knows, 2 a thing that only the room knows.
    public int Between(double[] o,double x,double y,double z,double less,List<Surface> planes,out string what){
        double dx=x-o[0],dy=y-o[1],dz=z-o[2],d=Math.Sqrt(dx*dx+dy*dy+dz*dz);what="";if(d<.05)return 0;var way=new[]{dx/d,dy/d,dz/d};int worst=0;
        foreach(Box s in all){
            double t=s.Ray(o,way,d-less);if(t<0||s.Deep(o[0],o[1],o[2])>0)continue;
            bool here=There(s),known=Known(s)&&relief;if(known&&here&&s.Ray(o,way,d-less-.05-noise)>=0){what=s.name;return 1;}if(here){worst=2;what=s.name;}
        }
        if(!relief)foreach(Surface s in planes){if(s.guess)continue;double t=s.Hit(o[0],o[1],o[2],way[0],way[1],way[2]);if(t>0&&t<d-.04*slack-noise*slack&&s.Holds(o[0]+way[0]*t,o[1]+way[1]*t,o[2]+way[2]*t)){what=s.place.ToString();return 1;}}
        return worst;
    }
 }
 static Scene Shell(string name,double x0,double x1,double z0,double z1,double top){
    var w=new Scene{name=name,top=top};double f=w.floor,c=top,t=.3;
    w.all.Add(new Box("floor",x0-t,f-t,z0-t,x1+t,f,z1+t));w.all.Add(new Box("ceiling",x0-t,c,z0-t,x1+t,c+t,z1+t));
    w.all.Add(new Box("wall",x0-t,f,z0,x0,c,z1));w.all.Add(new Box("wall",x1,f,z0,x1+t,c,z1));w.all.Add(new Box("wall",x0,f,z0-t,x1,c,z0));w.all.Add(new Box("wall",x0,f,z1,x1,c,z1+t));return w;
 }
 public static readonly string[] Names={"empty","living","small","two","dynamic"};
 static Scene Make(int kind,Random r){
    Scene w;
    if(kind==0)return Shell("empty",-2.5,2.5,-2.2,2.3,1.1);
    if(kind==2){
        w=Shell("small",-1.5,1.5,-1.5,1.5,1.05);w.Add("bed",-.95,.55,1.0,1.8,.12,.5);w.Legs(-.95,.55,1.0,1.8,.12);w.Board("desk",.95,1.15,1.0,.6,.75);w.Chair(.9,.62,1);
        w.Add("wardrobe",1.15,-.95,.6,1.0,0,2.1);w.Add("nightstand",-1.25,-.65,.4,.4,0,.5);return w;
    }
    if(kind==3){
        w=Shell("two",-2.3,2.3,-1.7,4.2,1.1);double f=w.floor;w.all.Add(new Box("wall",-2.3,f,1.7,-.45,1.1,1.8));w.all.Add(new Box("wall",.45,f,1.7,2.3,1.1,1.8));w.all.Add(new Box("lintel",-.45,f+2.05,1.7,.45,1.1,1.8));
        if(r.Next(2)==0){var door=new Box("door",-.47,f,1.72,.47,f+2.05,1.77);if(r.Next(2)==0)door.gone=20+r.Next(20);w.all.Add(door);}
        w.Board("desk",1.5,.9,1.2,.6,.75);w.Add("chest",-1.9,-.8,.6,1.0,0,.9);w.Add("sofa",0,3.6,1.8,.8,.1,.8);return w;
    }
    w=Shell(kind==4?"dynamic":"living",-3,3,-2.3,2.7,1.2);
    w.Add("sofa seat",0,2.05,2.0,.8,.14,.45);w.Legs(0,2.05,2.0,.8,.14);w.Add("sofa back",0,2.52,2.0,.2,.14,.9);w.Add("sofa arm",-1.05,2.1,.2,.9,.14,.65);w.Add("sofa arm",1.05,2.1,.2,.9,.14,.65);
    w.Board("coffee table",0,1.15,1.0,.5,.45);
    w.Board("dining table",-1.95,-.9,.9,1.5,.75);w.Chair(-1.35,-1.25,2);w.Chair(-1.35,-.55,2);w.Chair(-2.6,-1.25,3);w.Chair(-2.6,-.55,3);
    w.Add("cupboard",2.65,.9,.6,1.2,0,2.1);w.Add("chest",.6,-2.05,1.4,.45,0,.6);w.Add("tv",.6,-2.1,1.1,.06,.65,1.3);
    w.Add("armchair",-2.3,1.5,.8,.8,.12,.45);w.Add("armchair back",-2.62,1.5,.16,.8,.45,.95);
    w.Add("pot",2.6,2.3,.35,.35,0,.35);w.Add("leaves",2.6,2.3,.6,.6,.6,1.4);
    foreach(double y in new[]{.05,.5,.95,1.4,1.85})w.Add("shelf",2.75,-1.3,.35,1.0,y,y+.03);w.Add("shelf side",2.75,-1.8,.35,.03,0,1.88);w.Add("shelf side",2.75,-.8,.35,.03,0,1.88);
    return w;
 }

 class Eye { public double x,y,z,yaw,pitch;public double[] r=new double[3],u=new double[3],f=new double[3];
    public void Set(){double c=Math.Cos(pitch),s=Math.Sin(pitch),q=Math.Cos(yaw),p=Math.Sin(yaw);f[0]=p*c;f[1]=s;f[2]=q*c;r[0]=q;r[1]=0;r[2]=-p;u[0]=-p*s;u[1]=c;u[2]=-q*s;}
    public bool Frame(double X,double Y,double Z,double more){double a=X-x,b=Y-y,c=Z-z,d=a*f[0]+b*f[1]+c*f[2];return d>.02&&Math.Abs(a*r[0]+b*r[1]+c*r[2])<d*WideTan*more&&Math.Abs(a*u[0]+b*u[1]+c*u[2])<d*TallTan*more;}
 }
 class Watch { public int seen,seenAt=-9999,plainAt=-9999,since=-1,clearAt;public Stage stage;public double x,y,z;public int deepFor;public bool counted; }
 class Result { public double peak;public bool crisis;public int bosses;public int bites,unseen,through,far,blindspot,idle,inside,spits,stolen;public double hidden,time;public bool end,mustEnd,jump;public string first; }
 static string[] Ids={"1-1","2-3","1-2","3-1","1-4","2-2","2-4","3-3","3-2","3-4","1-5","2-5","3-5","many"};
 static readonly int[] Crowd={1,5,10,20,30};

 static Result Play(int seed,bool talk){
    var r=new Random(seed*7919+13);var R=new Result();int kind=seed%5;var w=Make(kind,r);w.dice=new Random(seed);w.relief=r.Next(3)>0;
    // What the phone does not know.
    int fault=r.Next(6);w.noise=fault==1?.02:0;
    foreach(Box s in w.all){if(s.name=="leg"&&r.Next(2)==0)s.never=true;if(!s.Main&&fault==2&&r.Next(4)==0)s.never=true;if(!s.Main&&fault==3)s.known=r.NextDouble()*12;if(s.name=="tv"&&fault==4)s.never=true;}
    if(kind==4){
        // Things move: a chair is taken away, a box appears in another place.
        for(int i=0;i<3;i++){var c=w.all.Where(s=>!s.Main&&s.gone>1e8).ElementAt(r.Next(20));c.gone=15+r.NextDouble()*40;double x=r.NextDouble()*4-2,z=r.NextDouble()*3-1.5;if(x*x+z*z>1.1)w.all.Add(new Box("moved",x-.25,w.floor,z-.25,x+.25,w.floor+.9,z+.25){known=c.gone+1+r.NextDouble()*2});}
    }
    string id=sick?"infection":Ids[(seed/5)%Ids.Length];int crowd=0;Quest q;
    if(id=="many"){crowd=Crowd[seed/7%5];q=story.quests[seed%2==0?0:2+r.Next(1)*0].With(n.grades[1]);q=story.quests.First(o=>o.id=="2-3").With(n.grades[1]);q.level.flies=q.level.active=crowd;q.level.spawnSeconds=.3;q.level.attackers=1+crowd/8;q.rooms=1;}
    else{q=(sick?modes:story).quests.First(o=>o.id==id);if(!sick)q=q.With(n.grades[1]);q.rooms=1;}
    int gun=r.Next(4)==0?Emitter.Swatter:r.Next(10);var guns=Emitter.Arsenal();
    var m=new Mission(q,guns,n,null,seed,sick?n.grades[seed/5%3]:null,gun);m.bare=true;var eye=new Eye();eye.Set();m.Stand(0,0,0,0);if(w.relief)m.probe=w.Probe;m.Refit(w.Planes());m.lens=TallTan/Math.Tan(Math.PI/6);m.wide=WideTan;m.tall=TallTan;
    double t0=0;int fps=new[]{30,60,120}[r.Next(3)];double dt=1.0/fps;int mood=r.Next(8);      // 0: looks only ahead, 1: turns all the time, others play
    R.mustEnd=mood>1;double limit=mood>1?sick&&gun==Emitter.Swatter?900:400:60;
    double wantYaw=0,wantPitch=0,goX=0,goZ=0,wander=0,shake=0,react=0,kitAt=0,pauseAt=8+r.NextDouble()*30,pauseTo=0,jumpAt=fault==5?20:1e9;Unit aim=null;var log=new Dictionary<Unit,Watch>();int bites=0;double held=0,quiet=0;int extra=0;
    for(double t=0;t<limit&&!m.done;t+=dt){
        w.now=t;t0=t;
        // ---------- the bot: what it sees ----------
        Unit best=null;double score=1e9;var planes=m.walls;
        foreach(Unit u in m.units){
            if(u.stage==Stage.Spawn||u.stage==Stage.Down)continue;if(!eye.Frame(u.x,u.y,u.z,1)||u.Veil>.8)continue;string no;if(w.Between(new[]{eye.x,eye.y,eye.z},u.x,u.y,u.z,u.size*.5,planes,out no)==1)continue;
            double d=Math.Sqrt((u.x-eye.x)*(u.x-eye.x)+(u.y-eye.y)*(u.y-eye.y)+(u.z-eye.z)*(u.z-eye.z)),k=d-(u.stage==Stage.Warn||u.stage==Stage.Attack?2:0)-(u==aim?.6:0);if(k<score){score=k;best=u;}
        }
        aim=best;
        if(mood==0){wantYaw=.3*Math.Sin(t*.3);wantPitch=-.1;}
        else if(mood==1)wantYaw=eye.yaw+(seed%2==0?1:-1)*2;
        else if(aim!=null){double x=aim.x-eye.x,y=aim.y-eye.y,z=aim.z-eye.z;wantYaw=Math.Atan2(x,z);wantPitch=Math.Atan2(y,Math.Sqrt(x*x+z*z));react=t;}
        else if(t-react>.35){
            // The arrows of the game: the side of a danger, otherwise the side of the nearest one.
            Unit lost=null;double near=1e9;foreach(Unit u in m.units){if(u.stage==Stage.Spawn||u.stage==Stage.Down)continue;double d=(u.x-eye.x)*(u.x-eye.x)+(u.z-eye.z)*(u.z-eye.z)-(u.stage==Stage.Warn||u.stage==Stage.Attack?99:0);if(d<near){near=d;lost=u;}}
            if(lost!=null){double x=lost.x-eye.x,z=lost.z-eye.z,a=Math.Atan2(x*eye.r[0]+z*eye.r[2],x*Math.Sin(eye.yaw)+z*Math.Cos(eye.yaw));wantYaw=eye.yaw+(Math.Abs(a)<.35?0:Math.Sign(a)*.8);double up=Math.Atan2(lost.y-eye.y,Math.Sqrt(x*x+z*z));wantPitch=Math.Abs(a)<.6?eye.pitch+Math.Sign(up-eye.pitch)*.35:wantPitch*.9;}
            react=t-.1;
        }
        // ---------- its hands ----------
        double turn=Math.Atan2(Math.Sin(wantYaw-eye.yaw),Math.Cos(wantYaw-eye.yaw)),fast=(mood==1?5:mood==2?1.5:3.5)*dt;eye.yaw+=Math.Max(-fast,Math.Min(fast,turn*(mood==1?1:Math.Min(1,9*dt))));
        eye.pitch+=Math.Max(-fast,Math.Min(fast,(Math.Max(-1.45,Math.Min(1.2,wantPitch))-eye.pitch)*Math.Min(1,9*dt)));shake=.004*Math.Sin(t*7+seed);eye.pitch+=shake*dt;
        if(t>wander){wander=t+2+r.NextDouble()*4;double a=r.NextDouble()*6.28,far=r.NextDouble()*(mood==3?1.1:.5);goX=Math.Sin(a)*far;goZ=Math.Cos(a)*far;if(aim!=null&&r.Next(3)==0){goX=eye.x+(aim.x-eye.x)*.6;goZ=eye.z+(aim.z-eye.z)*.6;double e=Math.Sqrt(goX*goX+goZ*goZ),most=m.Swings?2.6:1.3;if(e>most){goX*=most/e;goZ*=most/e;}}}
        {double x=goX-eye.x,z=goZ-eye.z,d=Math.Sqrt(x*x+z*z);if(d>.02){double go=Math.Min(d,(mood==4?1.4:.6)*dt),nx=eye.x+x/d*go,nz=eye.z+z/d*go;bool free=true;foreach(Box s in w.all)if(w.There(s)&&s.name!="floor"&&s.name!="ceiling"&&s.b[1]>w.floor+.2&&s.a[1]<.1&&nx>s.a[0]-.22&&nx<s.b[0]+.22&&nz>s.a[2]-.22&&nz<s.b[2]+.22)free=false;if(free){eye.x=nx;eye.z=nz;}else wander=0;}}
        if(t>jumpAt){eye.x+=.05;jumpAt=1e9;}
        eye.Set();
        // ---------- a pause or a lost camera ----------
        if(t>pauseAt&&pauseTo==0)pauseTo=t+1.5;
        if(t<pauseTo){int was=m.bites,hp0=m.hp;continue;}      // the game calls neither Stand nor Update
        if(pauseTo>0){pauseTo=0;pauseAt=t+25+r.NextDouble()*30;m.Settle();quiet=t;}
        m.Stand(eye.x,eye.y,eye.z,dt);m.Face(eye.r[0],eye.r[1],eye.r[2],eye.u[0],eye.u[1],eye.u[2],eye.f[0],eye.f[1],eye.f[2]);
        if((int)(t/2)!=(int)((t-dt)/2))m.Learn(w.Planes());
        if(m.resting){m.NextRoom(true);continue;}
        if(m.hp<40&&t>kitAt){m.Heal();kitAt=t+1;}
        if(mood>1){
            if(m.Ammo==0)m.Reload();
            Unit hit=null;double depth=1e9;
            foreach(Unit u in m.units){if(u.stage==Stage.Spawn||u.stage==Stage.Down)continue;double at=m.Meet(u,eye.x,eye.y,eye.z,eye.f[0],eye.f[1],eye.f[2]);if(at<0||at>=depth||m.Shut(eye.x,eye.y,eye.z,eye.f[0],eye.f[1],eye.f[2],at-u.size*.5-.04))continue;depth=at;hit=u;}
            if(aim!=null&&(m.Swings?score<1.6:hit!=null)||r.Next(400)==0){
                if(guns[gun].mode==FireMode.Hold){if(m.charge<0)m.Begin();else if(m.tick-m.charge>75)Shoot(m,eye,hit,w,R);}else Shoot(m,eye,hit,w,R);
            }
        }
        // ---------- the game and the checker ----------
        var before=m.units.ToArray();int spit=m.spits.Count;int had=m.hp;bool ill=m.tick<0;
        m.Update(dt);var o=new[]{eye.x,eye.y,eye.z};
        foreach(Unit u in before){
            if(double.IsNaN(u.x+u.vx+u.wx)){Watch q0=log[u];throw new Exception(string.Format("not a number: {0}/{1} {2} x {3} v {4} w {5} to {6} was {7} {8} {9} on {10}",u.kind,u.breed,u.stage,u.x,u.vx,u.wx,u.gx,q0.x,q0.y,q0.z,u.to==null?"-":u.to.place+" "+u.to.nx+" "+u.to.ny));}
            Watch c;if(!log.TryGetValue(u,out c)){log[u]=c=new Watch{x=u.x,y=u.y,z=u.z,clearAt=m.tick};}
            bool acts=u.stage==Stage.Warn||u.stage==Stage.Attack;if(acts&&c.stage!=Stage.Warn&&c.stage!=Stage.Attack)c.seen=0;c.stage=u.stage;
            string no;int line=w.Between(o,u.x,u.y,u.z,u.size*.5+.02,m.walls,out no);w.slack=-1;string no2;bool plain=line!=1&&w.Between(o,u.x,u.y,u.z,.02,m.walls,out no2)!=1;w.slack=1;bool see=line!=1&&eye.Frame(u.x,u.y,u.z,1.02),had2=m.tick-c.plainAt<30||plain&&eye.Frame(u.x,u.y,u.z,.75);
            if(plain&&eye.Frame(u.x,u.y,u.z,1))c.plainAt=m.tick;
            if(see){c.seen+=(int)Math.Round(120*dt);c.seenAt=m.tick;}
            if(line!=1)c.clearAt=m.tick;else if(u.kind<5){double hid=(m.tick-c.clearAt)/120.0;if(hid>R.hidden){R.hidden=hid;}}
            double step=Math.Sqrt((u.x-c.x)*(u.x-c.x)+(u.y-c.y)*(u.y-c.y)+(u.z-c.z)*(u.z-c.z));if(step>.12+7*dt&&had2&&u.age>60&&u.kind<5&&!R.jump){R.jump=true;Say(R,seed,w,"jumps "+step.ToString("F2")+string.Format(" from ({0:F2} {1:F2} {2:F2}), rescued {3}, seen {4:F1} s ago",c.x,c.y,c.z,m.rescued,(m.tick-c.seenAt)/120.0),u,c,m,eye,t,no,talk);}
            string what;double deep=u.kind<5?w.Deep(u.x,u.y,u.z,out what):-1;what="";if(deep>.06&&w.relief&&u.stage!=Stage.Rest&&!u.Crawls)c.deepFor++;else c.deepFor=0;if(c.deepFor>.8*fps&&!c.counted){c.counted=true;R.inside++;Say(R,seed,w,"inside a thing",u,c,m,eye,t,what,talk);}
            c.x=u.x;c.y=u.y;c.z=u.z;
        }
        if(m.bites>bites){
            bites=m.bites;R.bites++;if(t<quiet+.5)R.idle++;
            Unit by=m.biter;
            if(by==null)R.spits++;
            else{
                if(by==null){R.first=R.first??"seed "+seed+": nobody has bitten";R.unseen++;}
                else{
                    var c=log.ContainsKey(by)?log[by]:new Watch();string no;double d=Math.Sqrt((by.x-m.px)*(by.x-m.px)+(by.y-m.py)*(by.y-m.py)+(by.z-m.pz)*(by.z-m.pz));int line=w.Between(o,by.x,by.y,by.z,by.size*.5+.02,m.walls,out no);
                    double most=by.kind==6?.75:by.breed>0?by.kin.strike+by.kin.attack.range+by.size*.5+1.7*0+(by.Crawls?1.2:.25):.34+by.size*.5+.15;
                    if(c.seen<36||m.tick-c.seenAt>42){R.unseen++;Say(R,seed,w,"a bite nobody saw (in view "+c.seen/120.0+" s, last "+(m.tick-c.seenAt)/120.0+" s ago)",by,c,m,eye,t,no,talk);}
                    if(line==1){R.through++;Say(R,seed,w,"through a thing",by,c,m,eye,t,no,talk);}else if(line==2)R.blindspot++;
                    if(d>most){R.far++;Say(R,seed,w,"from too far "+d,by,c,m,eye,t,no,talk);}
                }
            }
        }
        if(mood!=5||m.hp<30)m.hp=Math.Max(m.hp,60);      // the game goes on: the subject is the space, not the skill
        R.time=t;
    }
    R.end=m.done&&m.outcome==1;
    if(sick){
        var f=m.infection;R.peak=f.peak;R.crisis=m.crisis;R.bosses=m.bossKills;
        if(f.level<0||f.level>100||double.IsNaN(f.level))throw new Exception("infection "+f.level);
        if(R.end&&(f.level>0||m.units.Count>0||m.crisis&&m.bossKills!=1))throw new Exception("a victory with "+f.level+" %, "+m.units.Count+" left, bosses "+m.bossKills);
        if(m.bossKills>1)throw new Exception("the boss came again");
        if(R.mustEnd)Console.WriteLine("  #{0} {1} grade {2} mood {3} gun {4}: {5:F0} s, peak {6:F0}, left {7:F0}, crisis {8}, kills {9}, bites {10}, sources {11}, answers {12}, mutations {13}, mercy {14:F2}",seed,w.name,seed/5%3,mood,gun,t0,f.peak,f.level,m.crisis,m.kills,m.bites,m.sourcesEnded,m.answers,m.twisted,m.Mercy);
    }
    if(R.mustEnd&&!R.end){var left=m.units.Where(u=>u.kind!=5||true).Take(3).Select(u=>string.Format("{0}/{1} {2} ({3:F2} {4:F2} {5:F2}) hid {6:F0}s",u.kind,u.breed,u.stage,u.x,u.y,u.z,log.ContainsKey(u)?(m.tick-log[u].clearAt)/120.0:0));R.first=R.first??string.Format("seed {0} {1} {2} gun {3} mood {4} relief {5}: not finished, left {6}: {7}",seed,w.name,q.id,gun,mood,w.relief,m.Left,string.Join("; ",left));if(talk)Console.WriteLine(R.first);}
    return R;
 }
 static void Shoot(Mission m,Eye eye,Unit hit,Scene w,Result R){
    m.Point(eye.x,eye.y,eye.z,eye.f[0],eye.f[1],eye.f[2]);
    if(m.Fire(hit)&&hit!=null&&!m.Swings){string no;if(w.Between(new[]{eye.x,eye.y,eye.z},hit.x,hit.y,hit.z,hit.size*.6+.3*(hit.breed>0?1:0)+.05,m.walls,out no)==1&&hit.kind<5){double d=m.Meet(hit,eye.x,eye.y,eye.z,eye.f[0],eye.f[1],eye.f[2])-hit.size*.5-.02;if(d>.1&&w.Between(new[]{eye.x,eye.y,eye.z},eye.x+eye.f[0]*d,eye.y+eye.f[1]*d,eye.z+eye.f[2]*d,.04,m.walls,out no)==1)R.stolen++;}}
 }
 static void Say(Result R,int seed,Scene w,string what,Unit u,Watch c,Mission m,Eye eye,double t,string thing,bool talk){
    string s=string.Format("seed {0} {1} {2:F1}s {3}: kind {4}/{5} {6} at ({7:F2} {8:F2} {9:F2}), player ({10:F2} {11:F2} {12:F2}) looks {13:F0}/{14:F0}, {15}{16}",seed,w.name,t,what,u.kind,u.breed,u.stage,u.x,u.y,u.z,eye.x,eye.y,eye.z,eye.yaw*57.3%360,eye.pitch*57.3,w.relief?"relief":"planes",thing==""?"":", "+thing);
    R.first=R.first??s;if(talk)Console.WriteLine(s);
 }
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("rule: "+label);}
 // The rule of harm by itself: every distance, every reason, every rate of frames.
 static Mission Quiet(){var m=new Mission(story.quests.First(q=>q.id=="1-4"),Emitter.Arsenal(),n,null,1,null,0);for(int i=0;i<300;i++)m.Update(1/120.0);m.units.Clear();return m;}
 static Unit Attacker(Mission m,double d,double turn,double size=0){var u=new Unit(0,n){x=Math.Sin(turn)*d,z=Math.Cos(turn)*d,age=300,since=300,stage=Stage.Attack,seen=120,seenAt=m.tick};if(size>0)u.size=size;m.units.Add(u);return u;}
 static void Rule(){
    double reach=n.tempers[0].range+new Unit(0,n).size*.5;
    foreach(double d in new[]{.1,.25,.5,1,2,3,5}){
        var m=Quiet();var u=Attacker(m,d,0);var want=d<=reach+.08?Spared.None:Spared.Far;Check(m.Judge(u)==want,"at "+d+" m: "+m.Judge(u));
        // The same place behind the head, at the side, over the picture: never.
        foreach(double turn in new[]{Math.PI,Math.PI/2,-Math.PI/2,1.0}){m=Quiet();u=Attacker(m,d,turn);u.seen=0;u.seenAt=-9999;Check(m.Judge(u)!=Spared.None,"unseen at "+d+" m, "+turn);}
    }
    {var m=Quiet();var u=Attacker(m,.3,0);Check(m.Judge(u)==Spared.None,"the plain blow");
     u.stage=Stage.Patrol;Check(m.Judge(u)==Spared.Unready,"not attacking");u.stage=Stage.Attack;
     m.steady=false;Check(m.Judge(u)==Spared.Lost,"the phone has lost its place");m.steady=true;
     m.masked=(x,y,z)=>true;Check(m.Judge(u)==Spared.Hidden,"behind the measured depth");m.masked=null;
     m.probe=(ox,oy,oz,dx,dy,dz,far,r,hit)=>.05;Check(m.Judge(u)==Spared.Hidden,"behind the relief");m.probe=null;
     u.hp=0;Check(m.Judge(u)==Spared.Gone,"dead");u.hp=20;m.units.Remove(u);Check(m.Judge(u)==Spared.Gone,"in the pool");m.units.Add(u);
     u.seenAt=m.tick-60;Check(m.Judge(u)==Spared.Unseen,"the player has looked away");u.seenAt=m.tick;u.seen=5;Check(m.Judge(u)==Spared.Unseen,"no time to notice it");u.seen=120;
     m.Settle();Check(m.Judge(u)!=Spared.None,"right after a pause");}
    {var m=Quiet();var u=Attacker(m,.3,0);m.hp=0;Check(m.Judge(u)==Spared.Over,"after the defeat");}
    // The whole way of an attack with nobody touching the phone: the same number of bites at 30, 60 and 120 frames.
    var bites=new List<int>();foreach(int fps in new[]{30,60,120}){var m=new Mission(story.quests.First(q=>q.id=="1-3"),Emitter.Arsenal(),n,null,4,null,0);for(int i=0;i<fps*90;i++){m.hp=100;m.Update(1.0/fps);}bites.Add(m.bites);}
    Check(bites.Min()>3&&bites.Max()-bites.Min()<=1,"the rate of frames changes the fight "+string.Join(" ",bites));
    // The weapon in the hand.
    for(int g=0;g<10;g++){
        double x,y;var h=new Hand();h.Shot(g,true,1,out x,out y);Check(x==0&&y==0,"a calm shot through the sights is not exact");
        h.Rest();h.Shot(g,false,1,out x,out y);Check(Math.Sqrt(x*x+y*y)<.3,"a calm shot from the hip "+g);
        double wide=0;for(int i=0;i<200;i++){h.Cool(g,.05,0);h.Shot(g,false,1,out x,out y);wide=Math.Max(wide,Math.Sqrt(x*x+y*y));}Check(wide<2.1&&h.heat<=1.3+1e-6,"the series grows for ever "+g+" "+wide);
        double tight=0;h.Rest();for(int i=0;i<200;i++){h.Cool(g,.05,0);h.Shot(g,true,1,out x,out y);tight=Math.Max(tight,Math.Sqrt(x*x+y*y));}Check(tight<wide*.6,"the sights do not help "+g);
        for(int i=0;i<30;i++)h.Cool(g,1/30.0,0);Check(h.heat==0&&h.series==0&&h.Cone(g,true)<.01,"no way back "+g);
        // The same series twice, and with other frames: the same figure.
        var a=new Hand();var b=new Hand();for(int s=0;s<12;s++){double ax,ay,bx,by;a.Shot(g,false,1,out ax,out ay);b.Shot(g,false,1,out bx,out by);Check(Math.Abs(ax-bx)+Math.Abs(ay-by)<1e-6,"another figure at other frames "+g);for(int i=0;i<3;i++)a.Cool(g,1/30.0,0);for(int i=0;i<12;i++)b.Cool(g,1/120.0,0);}
        a=new Hand();for(int i=0;i<30;i++)a.Cool(g,1/60.0,6);Check(a.Cone(g,true)>.1&&a.Cone(g,true)<.4,"a quick turn "+a.Cone(g,true));
    }
    Console.WriteLine("rule of harm and the weapon in the hand: "+checks+" checks");
 }
 public static int Main(string[] a){
    System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
    if(a.Length>0&&a[0]=="rule"){Rule();return 0;}
    int from=int.Parse(a[0]),to=int.Parse(a[1]);sick=a.Length>2&&a[2]=="infection";bool talk=a.Length>(sick?3:2);var all=new Result();int must=0,ended=0,n0=0,broken=0;var lines=new List<string>();double hidden=0,time=0;int jumps=0;
    for(int s=from;s<to;s++){
        Result r;try{r=Play(s,talk);}catch(Exception e){broken++;lines.Add("seed "+s+" "+e.GetType().Name+" "+e.Message+string.Join("|",(e.StackTrace??"").Split('\n').Take(4)));continue;}
        n0++;all.bites+=r.bites;all.unseen+=r.unseen;all.through+=r.through;all.far+=r.far;all.blindspot+=r.blindspot;all.idle+=r.idle;all.inside+=r.inside;all.spits+=r.spits;all.stolen+=r.stolen;hidden=Math.Max(hidden,r.hidden);time+=r.time;if(r.jump)jumps++;
        if(r.mustEnd){must++;if(r.end)ended++;}if(r.first!=null&&lines.Count<14)lines.Add(r.first);
    }
    Console.WriteLine("games {0} ({1:F0} min of play), bites {2}, UNSEEN {3}, THROUGH {4}, TOO FAR {5}, IN A PAUSE {6}, jumps {7}, inside things {8}, shots through things {9}, finished {10} of {11}, exceptions {12}; spits {13}, bites past a thing the phone does not know {14}, longest out of reach {15:F0} s",
        n0,time/60,all.bites,all.unseen,all.through,all.far,all.idle,jumps,all.inside,all.stolen,ended,must,broken,all.spits,all.blindspot,hidden);
    foreach(string s in lines)Console.WriteLine("  "+s);
    return all.unseen+all.through+all.far+all.idle+jumps+all.inside+all.stolen+broken>0||ended<must?1:0;
 }
}
