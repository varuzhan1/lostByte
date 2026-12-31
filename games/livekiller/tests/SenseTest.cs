using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rift;
// Build 16: flies in furnished rooms. The relief of a phone with LiDAR is played by boxes, a phone without it by the faces of the same boxes as planes.
// It says nothing about how well a real phone measures a real room.
static class SenseTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("sense: "+label);}
 static readonly System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static readonly Balance n=js.Deserialize<Balance>(File.ReadAllText("client/Assets/Resources/Balance.json"));
 static readonly Story story=js.Deserialize<Story>(File.ReadAllText("client/Assets/Resources/Story.json"));
 public class Box { public string name;public double[] a,b;public Box(string what,double x0,double y0,double z0,double x1,double y1,double z1){name=what;a=new[]{x0,y0,z0};b=new[]{x1,y1,z1};}
    public double Deep(double x,double y,double z){return Math.Min(Math.Min(Math.Min(x-a[0],b[0]-x),Math.Min(y-a[1],b[1]-y)),Math.Min(z-a[2],b[2]-z));} }
 public class World {
    public string name;public List<Box> all=new List<Box>();public int casts;
    // A ball against boxes; like the physics of Unity it does not see what it touches at the start, then a thin ray is asked.
    double Cast(double[] o,double[] d,double most,double r,double[] across){
        double best=-1;
        foreach(Box s in all){
            double t0=0,t1=most;int axis=-1;double sign=0;bool miss=false;
            for(int i=0;i<3&&!miss;i++){
                double lo=s.a[i]-r,hi=s.b[i]+r;
                if(Math.Abs(d[i])<1e-9){if(o[i]<=lo||o[i]>=hi)miss=true;continue;}
                double p=(lo-o[i])/d[i],q=(hi-o[i])/d[i],e=-1;if(p>q){double t=p;p=q;q=t;e=1;}
                if(p>t0){t0=p;axis=i;sign=e;}if(q<t1)t1=q;if(t0>t1)miss=true;
            }
            if(miss||axis<0||best>=0&&t0>=best)continue;best=t0;across[0]=across[1]=across[2]=0;across[axis]=sign;
        }
        return best;
    }
    public double Probe(double x,double y,double z,double dx,double dy,double dz,double most,double r,double[] across){
        casts++;var o=new[]{x,y,z};var d=new[]{dx,dy,dz};double t=r>0?Cast(o,d,most,r,across):-1;
        double[] thin=new double[3];double k=Cast(o,d,most+r,0,thin);if(k>=0&&(t<0||k-r<t)){t=Math.Max(0,k-r);Array.Copy(thin,across,3);}return t;
    }
    public double Deep(double x,double y,double z){return all.Max(s=>s.Deep(x,y,z));}
    // The planes that a phone would find: the walls, the floor, the ceiling and the tops of the furniture, nothing of its sides.
    public List<Surface> Planes(){
        var list=new List<Surface>();
        foreach(Box s in all){
            double cx=(s.a[0]+s.b[0])/2,cy=(s.a[1]+s.b[1])/2,cz=(s.a[2]+s.b[2])/2,hx=(s.b[0]-s.a[0])/2,hy=(s.b[1]-s.a[1])/2,hz=(s.b[2]-s.a[2])/2;
            if(s.name=="floor")list.Add(new Surface(Place.Floor,new[]{cx,s.b[1],cz},new[]{hx,0,0},new[]{0,0,hz}));
            else if(s.name=="ceiling")list.Add(new Surface(Place.Ceiling,new[]{cx,s.a[1],cz},new[]{hx,0,0},new[]{0,0,hz}));
            else if(s.name=="wall")list.Add(hx<hz?new Surface(Place.Wall,new[]{cx>0?s.a[0]:s.b[0],cy,cz},new[]{0,0,hz},new[]{0,hy,0}):new Surface(Place.Wall,new[]{cx,cy,cz>0?s.a[2]:s.b[2]},new[]{hx,0,0},new[]{0,hy,0}));
            else if(hx>.15&&hz>.15&&s.b[1]<.3)list.Add(new Surface(Place.Table,new[]{cx,s.b[1],cz},new[]{hx,0,0},new[]{0,0,hz}));
        }
        return list;
    }
 }
 static World Shell(string name,double x0,double x1,double z0,double z1){
    var w=new World{name=name};const double f=-1.55,c=1.05,t=.4;
    w.all.Add(new Box("floor",x0-t,f-t,z0-t,x1+t,f,z1+t));w.all.Add(new Box("ceiling",x0-t,c,z0-t,x1+t,c+t,z1+t));
    w.all.Add(new Box("wall",x0-t,f,z0,x0,c,z1));w.all.Add(new Box("wall",x1,f,z0,x1+t,c,z1));w.all.Add(new Box("wall",x0,f,z0-t,x1,c,z0));w.all.Add(new Box("wall",x0,f,z1,x1,c,z1+t));return w;
 }
 static World[] Worlds(){
    var living=Shell("living room",-2.4,2.4,-1.8,2.8);
    living.all.Add(new Box("sofa seat",-1.0,-1.55,1.7,1.0,-1.1,2.5));living.all.Add(new Box("sofa back",-1.0,-1.55,2.5,1.0,-.65,2.75));
    living.all.Add(new Box("table top",-.6,-.85,.9,.5,-.80,1.45));living.all.Add(new Box("cupboard",1.6,-1.55,-.6,2.35,.55,.7));living.all.Add(new Box("lamp",-2.1,-.3,1.9,-1.8,.15,2.2));
    var hall=Shell("corridor",-.65,.65,-2.6,2.6);hall.all.Add(new Box("shoe rack",.3,-1.55,.9,.65,-.75,1.7));hall.all.Add(new Box("coat",-.65,-.9,-1.6,-.4,.3,-1.1));
    var door=Shell("two rooms",-2.2,2.2,-1.6,3.6);
    door.all.Add(new Box("wall",-2.2,-1.55,1.5,-.45,1.05,1.6));door.all.Add(new Box("wall",.45,-1.55,1.5,2.2,1.05,1.6));door.all.Add(new Box("lintel",-.45,.5,1.5,.45,1.05,1.6));
    door.all.Add(new Box("desk",.9,-.85,.5,2.0,-.8,1.2));
    return new[]{living,hall,door};
 }
 static Mission New(string id,int seed,World w,bool lidar,int gun=0){
    var m=new Mission(story.quests.First(q=>q.id==id),Emitter.Arsenal(),n,null,seed,null,gun);m.bare=true;m.Stand(0,0,0,0);if(lidar)m.probe=w.Probe;m.Refit(w.Planes());return m;
 }
 public static void Run(){Rooms();Shots();Turns();Change();Courage();Load();Console.WriteLine("sense: "+checks+" checks");}

 static void Rooms(){
    foreach(var w in Worlds())foreach(bool lidar in new[]{true,false}){
        int inside=0,steps=0,born=0,bornBad=0,landed=0,soft=0,wrong=0,shaky=0,tried=0,given=0;double walked=0,longest=0,deepest=0,quick=0;var places=new HashSet<string>();int moved=0,slides=0,freed=0,held=0,detours=0;
        for(int seed=1;seed<=8;seed++){
            var m=New(seed%2==0?"1-2":"2-2",seed,w,lidar);var perch=new Dictionary<Unit,Perch>();var last=new Dictionary<Unit,double[]>();var anchor=new Dictionary<Unit,double[]>();var flips=new Dictionary<Unit,Queue<int>>();
            for(int i=0;i<120*45&&!m.done;i++){
                // The player walks a little and looks around.
                double s=i/120.0;m.hp=100;m.Stand(.25*Math.Sin(s*.4),0,.25*Math.Sin(s*.3),1/120.0);if(i%240==239)m.Learn(w.Planes());m.Update(1/120.0);
                foreach(var u in m.units){
                    if(u.kind>=4||u.stage==Stage.Down)continue;double deep=w.Deep(u.x,u.y,u.z);
                    if(!last.ContainsKey(u)){born++;if(deep>.0)bornBad++;last[u]=new[]{u.x,u.y,u.z,u.vx,u.vy,u.vz};anchor[u]=new[]{u.x,u.y,u.z,i};perch[u]=u.Perch;flips[u]=new Queue<int>();continue;}
                    steps++;var o=last[u];bool rest=u.stage==Stage.Rest;
                    if(deep>(rest?.03:.025)){inside++;deepest=Math.Max(deepest,deep);}
                    double go=Math.Sqrt((u.x-o[0])*(u.x-o[0])+(u.y-o[1])*(u.y-o[1])+(u.z-o[2])*(u.z-o[2]))*120;if(u.movedAt!=m.tick)quick=Math.Max(quick,go);else moved++;      // helped out of a hole that nobody can see into: tests/RoomTest.cs looks at that
                    // Flying: approaching: landing: resting: taking off. Only a fright may leave the order out.
                    var p=u.Perch;var q=perch[u];
                    if(p!=q){
                        if(p==Perch.Approaching||p==Perch.Landing&&q!=Perch.Approaching)tried++;
                        if(p==Perch.Resting){landed++;if(u.on.patch)soft++;places.Add(Math.Abs(u.on.ny)<.5?"side":u.on.ny*(u.on.patch?1:u.on.Side(m.px,m.py,m.pz)<0?-1:1)>0?"top":"under");if(q!=Perch.Landing)wrong++;}
                        if(q==Perch.Resting&&p!=Perch.TakingOff&&u.stage!=Stage.Warn&&u.stage!=Stage.Retreat)wrong++;
                        if(q==Perch.Approaching&&p==Perch.Flying)given++;
                        perch[u]=p;
                    }
                    if(rest){
                        if(u.creep>0)walked+=go/120;
                        Check(Math.Abs(u.hx*u.on.nx+u.hy*u.on.ny+u.hz*u.on.nz)<.05,"the head points into the surface");
                        if(u.age-u.since>60)Check(Math.Abs(u.on.Side(u.x,u.y,u.z))<.03,"it does not touch its surface "+u.on.Side(u.x,u.y,u.z));
                    }
                    // Caught: it wants to fly and does not leave a ball of 12 cm.
                    var c=anchor[u];if(rest||u.stage!=Stage.Patrol||(u.x-c[0])*(u.x-c[0])+(u.y-c[1])*(u.y-c[1])+(u.z-c[2])*(u.z-c[2])>.12*.12)anchor[u]=new[]{u.x,u.y,u.z,i};else longest=Math.Max(longest,(i-c[3])/120);
                    // Trembling: three sharp turns in a third of a second.
                    double a=Math.Sqrt(o[3]*o[3]+o[4]*o[4]+o[5]*o[5]),b=Math.Sqrt(u.vx*u.vx+u.vy*u.vy+u.vz*u.vz);
                    if(!rest&&a>.15&&b>.15&&(o[3]*u.vx+o[4]*u.vy+o[5]*u.vz)/a/b<0){var f=flips[u];f.Enqueue(i);while(f.Peek()<i-40)f.Dequeue();if(f.Count>=3)shaky++;}
                    last[u]=new[]{u.x,u.y,u.z,u.vx,u.vy,u.vz};
                }
            }
            slides+=m.slides;freed+=m.freed;held+=m.held;detours+=m.detours;
        }
        string who=w.name+(lidar?", relief":", planes");
        Console.WriteLine("{0}: {1} fly-seconds, inside things {2:F2}% (deepest {3:F2} m), born {4} (inside a thing {5}), landings {6} ({7} on the relief) on {8}, given up {9}, walked {10:F1} m, longest in one place {11:F1} s, shaky {12}, fastest {13:F1}; turns {14}, freed {15}, held {16}, ways around {17}",
            who,steps/120,100.0*inside/steps,deepest,born,bornBad,landed,soft,string.Join("/",places),given,walked,longest,shaky,quick,slides,freed,held,detours);
        Check(wrong==0,who+": the order of a landing "+wrong);Check(landed>5,who+": landings");Check(walked>.3,who+": nobody walks");Check(longest<6,who+": caught for "+longest);
        Check(shaky<steps/6000+2,who+": trembling "+shaky);Check(quick<6,who+": a jump "+quick);Check(moved<=6,who+": helped too often "+moved);
        if(lidar){Check(inside==0,who+": inside things "+inside);Check(bornBad==0,who+": born inside "+bornBad);Check(soft>0,who+": nobody sits on the relief");}
    }
 }
 // A shot and the net stop at the furniture; a fly that is half behind an edge can be hit in its visible part.
 static void Shots(){
    var w=Worlds()[0];
    foreach(bool lidar in new[]{true,false}){
        var m=New("1-1",3,w,lidar);
        Check(m.Shut(0,0,0,0,-.6,.8,2),"through the table");Check(!m.Shut(0,0,0,0,0,1,2),"a free way");Check(!m.Shut(0,0,0,0,-.6,.8,1.2),"before the table");
        Check(m.Shut(0,0,0,1,0,0,4)&&!m.Shut(0,0,0,1,0,0,1.4),"the wall or the cupboard");
        var desk=Shell("desk",-2,2,-2,2);desk.all.Add(new Box("table top",-.5,-.4,.3,.5,-.35,1.0));
        foreach(double y in new[]{-.62,-.18}){      // under the table and over it, within the reach of the net
            var s=New("1-1",3,desk,lidar,Emitter.Swatter);s.units.Clear();var u=new Unit(0,n){x=0,y=y,z=.8,age=300,stage=Stage.Patrol,hp=900,full=900};s.units.Add(u);double l=Math.Sqrt(y*y+.64);
            s.Face(1,0,0,0,.8/l,-y/l,0,y/l,.8/l);s.Fire(null);for(int i=0;i<60;i++){u.x=0;u.y=y;u.z=.8;u.vx=u.vy=u.vz=0;u.stage=Stage.Patrol;s.hp=100;s.Update(1/60.0);}
            Check(u.hp<900==(y>-.3),"the net and the table, "+(lidar?"relief ":"planes ")+y+" "+u.hp);
        }
    }
    // The virtual hall and the guessed floor never stop a shot.
    var hall=new Mission(story.quests[0],Emitter.Arsenal(),n,null,1,null,0);Check(!hall.Shut(0,0,0,0,-1,0,3),"a guess stops nothing");
 }
 // The way of the flies does not depend on where the camera looks.
 static void Turns(){
    var w=Worlds()[0];foreach(double speed in new[]{Math.PI,2*Math.PI}){
        var a=New("1-2",5,w,true);var b=New("1-2",5,w,true);
        for(int i=0;i<120*20;i++){double t=i/120.0*speed;b.Face(Math.Cos(t),0,-Math.Sin(t),0,1,0,Math.Sin(t),0,Math.Cos(t));a.hp=b.hp=100;a.Update(1/120.0);b.Update(1/120.0);
            
            // An attack from outside the view gives a longer warning: that is a rule of the game, not a place of a fly.
            if(a.units.Any(u=>u.stage==Stage.Warn)||b.units.Any(u=>u.stage==Stage.Warn)){Check(i>120*2,"compared for too short a time");break;}
            Check(a.units.Count==b.units.Count,"another number of flies");for(int k=0;k<a.units.Count;k++)Check(Math.Abs(a.units[k].x-b.units[k].x)+Math.Abs(a.units[k].y-b.units[k].y)+Math.Abs(a.units[k].z-b.units[k].z)<1e-9,"the camera moves a fly");}
    }
 }

 // A thing is carried away: whoever sat on it flies up; a plane that trembles takes its fly along.
 static void Change(){
    int left=0,kept=0;
    for(int seed=1;seed<=40;seed++){
        var w=Worlds()[0];var m=New("1-2",seed,w,seed%2==0);Unit u=null;
        for(int i=0;i<120*60&&!m.done;i++){m.hp=100;m.Update(1/120.0);u=m.units.FirstOrDefault(o=>o.kind<4&&o.stage==Stage.Rest&&o.age-o.since>30&&!o.on.guess&&w.all.Any(s=>s.name!="wall"&&s.name!="floor"&&s.name!="ceiling"&&s.Deep(o.x,o.y,o.z)>-.03));if(u!=null)break;}
        if(u==null)continue;
        if(seed%4<2){
            u.until=u.age+9999;var thing=w.all.First(s=>s.name!="wall"&&s.name!="floor"&&s.name!="ceiling"&&s.Deep(u.x,u.y,u.z)>-.03);w.all.Remove(thing);
            int sat=0;while(u.stage==Stage.Rest&&sat<120*8){m.hp=100;m.Update(1/120.0);if(sat++%120==0)m.Learn(w.Planes());}
            Check(sat<120*5,"it sits in the air for "+sat/120.0+" s on "+thing.name);left++;
        }else if(!u.on.patch){
            u.until=u.age+9999;double was=u.on.Side(u.gx,u.gy,u.gz);var near=w.Planes();foreach(var s in near){s.x+=.03*s.nx;s.y+=.03*s.ny;s.z+=.03*s.nz;}m.Learn(near);for(int i=0;i<30;i++)m.Update(1/120.0);
            if(u.stage==Stage.Rest){Check(Math.Abs(u.on.Side(u.x,u.y,u.z))<.02,"it did not follow its surface");kept++;}
        }
    }
    Console.WriteLine("furniture carried away: "+left+" flies left, "+kept+" followed a moved plane");Check(left>4&&kept>2,"change of the room "+left+" "+kept);
 }
 // A quick step frightens from farther away than a slow one, and not every fly in the same moment.
 static void Courage(){
    Func<double,double> reach=v=>{double sum=0;for(int seed=1;seed<=30;seed++){double far=0;for(double d=2.3;d>.3;d-=.1){
        var m=New("1-1",seed,Worlds()[0],false);m.units.Clear();var u=new Unit(0,n){x=0,y=0,z=d,age=300,stage=Stage.Rest,on=new Surface(Place.Wall,new[]{0,0,d},new[]{1.0,0,0},new[]{0,1.0,0}),offset=seed*.61-3,gz=d,until=99999};m.units.Add(u);
        double z=0;for(int i=0;i<30;i++){z+=v/120;m.Stand(0,0,z,1/120.0);m.Update(1/120.0);}if(u.fearAt>=0||u.stage!=Stage.Rest){far=d;break;}}sum+=far;}return sum/30;};
    double slow=reach(.35),walk=reach(.9),run=reach(2.2);Console.WriteLine("frightened from {0:F2} m by a slow, {1:F2} m by a usual, {2:F2} m by a quick step",slow,walk,run);
    Check(slow<.3&&walk>.9&&run>walk+.2,"the speed of the player");
    Check(Enumerable.Range(0,40).Select(i=>new Unit(0,n){offset=i*.15-3}.Courage).Distinct().Count()>30,"every fly has its own courage");
 }
 // The most flies of the game at once: how often they look and how long it takes here.
 static void Load(){
    var w=Worlds()[0];
    foreach(int every in new[]{10,20}){
        var m=New("1-4",3,w,true);m.senseEvery=every;m.units.Clear();for(int i=0;i<20;i++)m.units.Add(new Unit(i%4,n){x=Math.Sin(i)*1.2,y=.1+.02*i,z=Math.Cos(i)*1.2,age=200+i,offset=i*.3-3,turn=i*7,stage=Stage.Patrol});
        m.Update(1/60.0);w.casts=0;m.senses=0;int most=0;var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<60*10&&!m.done;i++){int had=w.casts;m.hp=100;m.Update(1/60.0);most=Math.Max(most,w.casts-had);}
        Console.WriteLine("{0} flies, a look every {1} steps: {2:F0} questions to the relief in a frame, at most {3}; {4:F2} ms a frame with the boxes of this test",m.units.Count,every,w.casts/600.0,most,watch.Elapsed.TotalMilliseconds/600);
        Check(w.casts/600.0<40&&most<160,"too many questions "+w.casts/600.0+" "+most);
    }
 }
}
