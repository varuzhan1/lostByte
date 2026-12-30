using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rift;
// Build 16: the space that the swatter sweeps, nests on trembling and vanishing planes, their foot, the way around furniture, the three models of nests.
static class PolishTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("polish: "+label);}
 static readonly System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static readonly Balance n=js.Deserialize<Balance>(File.ReadAllText("client/Assets/Resources/Balance.json"));
 static readonly Story story=js.Deserialize<Story>(File.ReadAllText("client/Assets/Resources/Story.json"));
 static Mission New(string id,int seed,int gun=0,List<Surface> room=null){return new Mission(story.quests.First(q=>q.id==id),Emitter.Arsenal(),n,room,seed,null,gun);}
 public static void Run(){Swatter();Slope();Foot();Planes();Ways();Kinds();Console.WriteLine("polish: "+checks+" checks");}

 // One blow at things that are held in their places; how many wounds each of them gets.
 static int[] Blow(int fps,int kind,params double[][] at){
    var m=New("1-2",1,Emitter.Swatter);m.units.Clear();var all=new List<Unit>();
    foreach(var p in at){var u=new Unit(kind,n){x=p[0],y=p[1],z=p[2],age=300,since=300,stage=kind==Mission.Nest?Stage.Rest:Stage.Patrol,on=m.room[0]};u.hp=u.full=9000;u.brood=5;u.until=99999;      // an empty nest dries up by itself
     m.units.Add(u);all.Add(u);}
    var hits=new int[at.Length];m.Fire(null);
    for(int i=0;i<fps*8/10;i++){
        for(int k=0;k<at.Length;k++){var u=all[k];double t=i/(double)fps;u.x=at[k][0]+(at[k].Length>3?at[k][3]*(t-.2):0);u.y=at[k][1];u.z=at[k][2];u.vx=u.vy=u.vz=0;u.stage=kind==Mission.Nest?Stage.Rest:Stage.Patrol;}
        var had=all.Select(u=>u.hp).ToArray();m.hp=100;m.Update(1.0/fps);for(int k=0;k<at.Length;k++)if(all[k].hp<had[k])hits[k]++;
    }
    return hits;
 }
 // A desk with a lid at 30 degrees: flies land on it, at their usual distance and inside its outline.
 static void Slope(){
    int landed=0;double c=Math.Cos(Math.PI/6),s=Math.Sin(Math.PI/6);
    for(int seed=1;seed<=6;seed++){
        var lid=new Surface(Place.Table,new[]{0.0,-.2,1.6},new[]{.8,0,0},new[]{0,.5*s,.5*c});
        var m=New("1-2",seed,0,new List<Surface>{new Surface(Place.Floor,new[]{0,Surface.Floor,0},new[]{3.0,0,0},new[]{0,0,3.0}),lid});var on=new HashSet<Unit>();
        for(int i=0;i<60*60;i++){m.hp=100;m.Update(1/60.0);
            foreach(var u in m.units){if(u.kind>=4||u.stage!=Stage.Rest||u.on!=lid){on.Remove(u);continue;}
                double d=Math.Abs(lid.Side(u.x,u.y,u.z));Check(d<.16&&lid.Covers(u.x,u.y,u.z,.12),"a fly beside the slope "+d);if(on.Add(u))landed++;}}
    }
    Check(landed>3,"nobody lands on a slope: "+landed);Console.WriteLine("landings on a slope: "+landed);
 }
 static void Swatter(){
    foreach(int fps in new[]{30,60,120}){
        foreach(double d in new[]{.10,.20,.40,.60,.80,1.0,1.2})Check(Blow(fps,0,new[]{0,0,d})[0]==1,"one wound at "+d+" m, "+fps+" FPS: "+Blow(fps,0,new[]{0,0,d})[0]);
        foreach(double d in new[]{1.9,2.5,4})Check(Blow(fps,0,new[]{0,0,d})[0]==0,"a hit at "+d+" m");
        // Beside, above and behind: the net has its size, not the whole view.
        Check(Blow(fps,0,new[]{.75,0,.6})[0]==0&&Blow(fps,0,new[]{-.6,0,.8})[0]==0&&Blow(fps,0,new[]{0,.8,.5})[0]==0&&Blow(fps,0,new[]{0,0,-.4})[0]==0,"a hit beside, "+fps);
        // Very near and aside: before build 16 such a fly was moved to 76 cm and counted there.
        Check(Blow(fps,0,new[]{-.35,-.25,.15})[0]==0,"a hit at the elbow, "+fps);
        // The end of the reach is the same at every rate.
        double edge=0;for(double d=1.2;d<1.8;d+=.02)if(Blow(fps,0,new[]{0,0,d})[0]==1)edge=d;Check(Math.Abs(edge-(1.30+Match.Paddle+n.flySize[0]*.6))<.05,"the end of the reach "+edge+" at "+fps);
        // Three at once, each once; a fly that crosses the way of the net; a nest.
        Check(Blow(fps,0,new[]{0,0,.5},new[]{.05,0,.8},new[]{0,.02,1.1}).All(h=>h==1),"three at once, "+fps);
        Check(Blow(fps,3,new[]{0,.05,.9,1.5})[0]==1,"a quick fly, "+fps);
        foreach(double d in new[]{.25,.6,1.0,1.4})Check(Blow(fps,Mission.Nest,new[]{0,0,d})[0]==1,"a nest at "+d+" "+fps+": "+Blow(fps,Mission.Nest,new[]{0,0,d})[0]);
    }
 }
 // The foot of a nest is a circle: it lies on the surface as a whole.
 static void Foot(){
    var round=new Surface(Place.Table,new[]{0,-.8,2.0},new[]{.5,0,0},new[]{0,0,.5});round.edge=Enumerable.Range(0,24).SelectMany(i=>new[]{.5*Math.Cos(i*Math.PI/12),.5*Math.Sin(i*Math.PI/12)}).ToArray();
    Check(round.Holds(0,-.8,2,.2)&&round.Holds(.25,-.8,2,.2)&&!round.Holds(.36,-.8,2,.2)&&!round.Holds(.3,-.8,2.3,.2),"a round table");
    // An inner corner: four points around the nest lie on the surface, the corner still cuts into the circle.
    var corner=new Surface(Place.Wall,new[]{0,0,2.0},new[]{1.0,0,0},new[]{0,1.0,0});corner.edge=new[]{-1,-1, 1,-1, 1,0, 0,0, 0,1.0, -1,1.0};
    Check(corner.Holds(-.5,-.5,2,.2)&&!corner.Holds(-.12,-.12,2,.2)&&!corner.Holds(.5,.5,2,.2)&&corner.Holds(-.12,-.12,2),"an inner corner");
    var shelf=new Surface(Place.Table,new[]{0,-.4,1.8},new[]{1.0,0,0},new[]{0,0,.16});
    for(int seed=1;seed<=60;seed++){
        var room=new List<Surface>{shelf,round,corner};var m=New("1-3",seed);m.Refit(room);
        foreach(var u in m.units.Where(u=>u.kind==Mission.Nest))if(u.on!=null&&!u.on.guess){
            Check(u.on.Holds(u.x,u.y,u.z,u.size*Mission.NestBase*.999),"a nest over an edge, seed "+seed);Check(u.on!=shelf||u.size<n.flySize[Mission.Nest],"a whole nest on a narrow shelf");}
    }
 }
 static Surface Wall(double z,double wide=2,double high=1.4){return new Surface(Place.Wall,new[]{0,0,z},new[]{wide,0,0},new[]{0,high,0});}
 // What the phone may tell: small corrections, a plane that comes and goes, two planes that become one, a quick turn, a lost room.
 static void Planes(){
    var r=new Random(7);
    for(int seed=1;seed<=40;seed++){
        var m=New("1-3",seed);m.Refit(new List<Surface>{Wall(2),Wall(-2)});var nests=m.units.Where(u=>u.kind==Mission.Nest).ToArray();var full=nests.Select(u=>u.full).ToArray();var hp=nests.Select(u=>u.hp-=15).ToArray();var brood=nests.Select(u=>u.brood).ToArray();
        Action<double> wait=s=>{for(int i=0;i<s*60;i++){m.hp=100;m.Update(1/60.0);}};
        Action<string> same=what=>{Check(nests.All(u=>m.units.Contains(u))&&m.units.Count(u=>u.kind==Mission.Nest)==nests.Length,what+": the same nests");for(int i=0;i<nests.Length;i++)Check(nests[i].hp==hp[i]&&nests[i].full==full[i]&&nests[i].brood<=brood[i]&&nests[i].brood>=0,what+": health and brood");};
        // A trembling plane: the nest never moves more than the plane does.
        var at=nests.Select(u=>new[]{u.x,u.y,u.z}).ToArray();
        for(int k=0;k<20;k++){double a=.02*(r.NextDouble()-.5);m.Learn(new List<Surface>{Wall(2+a),Wall(-2+a)});wait(.1);}
        for(int i=0;i<nests.Length;i++){double x=nests[i].x-at[i][0],y=nests[i].y-at[i][1],z=nests[i].z-at[i][2];Check(Math.Sqrt(x*x+y*y+z*z)<.04,"a nest wanders with the noise");}same("noise");
        // One of the walls is missing in some answers: shorter than the threshold it changes nothing.
        at=nests.Select(u=>new[]{u.x,u.y,u.z}).ToArray();
        for(int k=0;k<5;k++){m.Learn(new List<Surface>{Wall(-2)});wait(1);m.Learn(new List<Surface>{Wall(2),Wall(-2)});wait(.2);}
        for(int i=0;i<nests.Length;i++)Check(Math.Abs(nests[i].x-at[i][0])<.05&&Math.Abs(nests[i].z-at[i][2])<.05,"a flicker of a plane moves a nest");same("flicker");
        // Two halves become one wall; its middle is somewhere else, the nest is not.
        m.Learn(new List<Surface>{new Surface(Place.Wall,new[]{.3,.1,2},new[]{2.4,0,0},new[]{0,1.6,0}),Wall(-2)});
        for(int i=0;i<nests.Length;i++)Check(Math.Abs(nests[i].x-at[i][0])<.05,"a union of planes moves a nest");same("union");
        // The outline has shrunk by a few centimetres under a nest: a small step to the middle instead of a new place.
        var edge=nests.First();double side=Math.Max(.2,Math.Abs(edge.x)-.05);m.Learn(new List<Surface>{Wall(2,edge.z>0?side:2),Wall(-2,edge.z<0?side:2)});Check(Math.Abs(edge.x-at[0][0])<=.11,"a jump at a smaller outline");
        // The wall is gone for good: the nest, the same one, finds another place, and only once.
        double z0=edge.z;var left=new List<Surface>{Wall(z0>0?-2:2)};m.Learn(left);Check(edge.z==z0,"gone at once");wait(Mission.LooseSeconds+.2);m.Learn(left);
        Check(edge.z*z0<0&&Math.Abs(left[0].Side(edge.x,edge.y,edge.z))<.005,"no new place");same("moved");double x1=edge.x;wait(2);m.Learn(left);Check(edge.x==x1,"moved twice");
        // No planes at all, a pause and the return.
        m.Learn(new List<Surface>());wait(5);m.Learn(new List<Surface>());same("nothing found");m.Settle();m.Learn(left);same("return");
    }
 }
 // A table between the fly and its goal is flown around; nothing gets stuck and the number of checks stays small.
 static void Ways(){
    int tries=0,through=0;var wall=new Surface(Place.Wall,new[]{0,0,1.7},new[]{.45,0,0},new[]{0,.45,0});
    for(int seed=1;seed<=30;seed++){
        var m=New("1-1",seed,0,new List<Surface>{wall});m.walls=new List<Surface>{wall};
        for(int i=0;i<120*20&&!m.done;i++){
            var old=m.units.ToDictionary(u=>u,u=>new[]{u.x,u.y,u.z});m.hp=100;m.Update(1/120.0);
            foreach(var u in m.units)if(old.ContainsKey(u)&&u.stage!=Stage.Spawn){var o=old[u];tries++;double a=wall.Side(o[0],o[1],o[2]),b=wall.Side(u.x,u.y,u.z);if(a*b<0&&wall.Holds(u.x,u.y,wall.z))through++;}
        }
        Check(m.units.Count>0||m.kills>0,"nobody is left in the air");
    }
    Check(through<tries/2000+1,"flies go through a screen "+through+" of "+tries);
    Check(Match.Mass(new Unit(2,n))>Match.Mass(new Unit(0,n))&&Match.Mass(new Unit(3,n))<Match.Mass(new Unit(0,n))&&Match.Mass(new Unit(4,n))>Match.Mass(new Unit(2,n)),"weights");
 }
 static void Kinds(){
    var seen=new HashSet<int>();
    foreach(var q in story.quests.Where(q=>q.nests>0))for(int seed=1;seed<=5;seed++){
        var m=New(q.id,seed);var nests=m.units.Where(u=>u.kind==Mission.Nest).ToArray();
        foreach(var u in nests){seen.Add(u.skin);Check(u.skin>=Mission.NestWet&&u.skin<=Mission.NestLeaf&&(u.skin==Mission.NestLeaf)==(q.chapter==3),"a model of "+q.id);}
        // Whoever comes out belongs to the nest.
        for(int i=0;i<120*40&&!m.done;i++){m.hp=100;m.Update(1/120.0);foreach(var u in m.units)if(u.home!=null&&u.kind<4&&u.home.skin!=Mission.NestLeaf){bool big=u.kind>1;if(q.level.mix[big?0:2]+q.level.mix[big?1:3]>0&&q.level.mix[big?2:0]+q.level.mix[big?3:1]>0)Check(big==(u.home.skin==Mission.NestPear),"a stranger out of a nest in "+q.id+": "+u.kind+" of "+u.home.skin);}}
    }
    Check(seen.Count==3,"three nests in the campaign: "+string.Join(",",seen));
 }
}
