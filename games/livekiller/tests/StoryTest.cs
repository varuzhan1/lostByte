using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Rift;
// The missions of the story: rules, surfaces, landing, nests, waves, the Queen, and a bot for the difficulty.
class StoryTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("story: "+label);}
 static T Read<T>(string name){return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static Balance numbers=Read<Balance>("Balance");
 static Mission New(Quest q,int seed,List<Surface> room=null,Grade grade=null,int gun=0){return new Mission(q,Emitter.Arsenal(),numbers,room,seed,grade,gun);}
 // One room after another without leaving the place, and a medkit when it is worth it: what every player can do.
 public static void Care(Mission m){if(m.resting)m.NextRoom(true);if(m.hp<=m.rules.health-m.rules.kitHeal-10)m.Heal();}
 // An automatic weapon is held for three rounds, as people do; single: one round for every decision, the measure of the builds before 16.
 public static bool single;
 // The phone is turned towards somebody: whoever is shot at is in the picture.
 public static void Look(Match m,Unit u){double x=u.x-m.px,y=u.y-m.py,z=u.z-m.pz,l=Math.Max(.01,Math.Sqrt(x*x+y*y+z*z)),h=Math.Max(1e-6,Math.Sqrt(x*x+z*z)),rx=z/h,rz=-x/h;x/=l;y/=l;z/=l;m.Face(rx,0,rz,y*rz,z*rx-x*rz,-y*rx,x,y,z);}
 public static Mission Play(Quest q,int seed,double aim,double pause,Action<Mission> watch=null,Grade grade=null,int gun=-1){
    int k=q.chapter>2||q.mode!=null?9:Story.Gun(q.unlock);if(gun<0)gun=k<=0?Emitter.Swatter:new[]{0,1,2,3,4}.Where(g=>g<k).Last();
    var r=new Random(seed);var m=New(q,seed,null,grade,gun);if(m.Swings)return Swat(m,seed,aim,pause,watch);double next=1;int held=0;
    while(!m.done&&m.tick<120*(q.goal=="endless"?1200:600)){
        m.Update(1/60.0);Care(m);if(watch!=null)watch(m);
        double t=m.tick/120.0;
        if(held>0&&m.Ammo>0){if(m.cooldown>0)continue;held--;}
        else{
            held=0;if(t<next)continue;next=t+pause*(.7+.6*r.NextDouble());
            if(m.Ammo==0){m.Reload();continue;}
            if(!single&&m.guns[m.weapon].mode==FireMode.Auto){held=2;next+=.28;}
        }
        var a=m.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:u.kind==Mission.Nest?2:3).FirstOrDefault();
        if(a!=null){Look(m,a);m.Fire(r.NextDouble()<aim?a:null);}
    }
    return m;
 }
 // A player with the swatter who never leaves the place: turns to the nearest fly and strikes when it is near.
 // aim: how well the swing is directed; pause: how late it comes.
 static Mission Swat(Mission m,int seed,double aim,double pause,Action<Mission> watch){
    var r=new Random(seed);double yaw=0,pitch=0,next=0;
    while(!m.done&&m.tick<120*(m.Endless?1200:600)){
        var a=m.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:u.x*u.x+u.y*u.y+u.z*u.z+2).FirstOrDefault();
        if(a!=null){
            double wy=Math.Atan2(a.x,a.z),wp=Math.Atan2(a.y,Math.Sqrt(a.x*a.x+a.z*a.z)),turn=Math.Atan2(Math.Sin(wy-yaw),Math.Cos(wy-yaw)),most=(.8+2.4*aim)/60;
            yaw+=Math.Max(-most,Math.Min(most,turn));pitch+=Math.Max(-most,Math.Min(most,wp-pitch));
        }
        double cy=Math.Cos(yaw),sy=Math.Sin(yaw),cp=Math.Cos(pitch),sp=Math.Sin(pitch);
        m.lens=.55;m.Stand(0,0,0,1/60.0);m.Face(cy,0,-sy,-sy*sp,cp,-cy*sp,sy*cp,sp,cy*cp);
        double t=m.tick/120.0;
        if(a!=null&&t>=next){
            double x=a.x,y=a.y,z=a.z,d=Math.Sqrt(x*x+y*y+z*z),along=(x*sy*cp+y*sp+z*cy*cp)/d;
            if(a.Crawls&&y<-.7)d*=.70;      // the player bends to the floor, see Match.Sweep
            if(d<1.35&&along>.96){m.Fire(null);next=t+pause*(.6+.8*r.NextDouble());}
        }
        m.Update(1/60.0);Care(m);m.blows.Clear();if(watch!=null)watch(m);
    }
    return m;
 }
 public static void Run(){
    var story=Read<Story>("Story");
    Check(story.quests.Select(q=>q.id).Distinct().Count()==story.quests.Length,"names of the missions");
    foreach(var q in story.quests){
        Check(q.en!=""&&q.ru!=""&&q.briefEn!=""&&q.briefRu!=""&&q.id==q.chapter+"-"+q.number&&q.level.bite==5&&q.level.mix.Length==4,"texts of "+q.id);
        int rests=0,phases=0;var rested=new HashSet<Unit>();
        Action<Mission> watch=x=>{
                int flies=0;foreach(var u in x.units)if(u.kind<Mission.Nest)flies++;
                if(flies>q.level.active)Check(false,"crowd in "+q.id+" "+flies);
                checks++;foreach(var u in x.units){
                    double d=Math.Sqrt(u.x*u.x+u.y*u.y+u.z*u.z);if(double.IsNaN(d)||d>=5||d<.2)Check(false,"place in "+q.id+" "+d);
                    if(u.stage!=Stage.Spawn&&(Math.Abs(u.x)>3.21||Math.Abs(u.z)>3.21||u.y<-1.66||u.y>1.36))Check(false,"behind the wall in "+q.id+" "+u.stage+" "+u.x+" "+u.y+" "+u.z);
                    if(u.stage==Stage.Rest&&u.kind<Mission.Nest&&u.age-u.since>60){
                        if(rested.Add(u))rests++;var s=x.room[u.place];
                        // Exactly on its surface: the distance to the plane is zero.
                        double nx=s.ay*s.bz-s.az*s.by,ny=s.az*s.bx-s.ax*s.bz,nz=s.ax*s.by-s.ay*s.bx,n=Math.Sqrt(nx*nx+ny*ny+nz*nz);
                        Check(Math.Abs((u.x-s.x)*nx+(u.y-s.y)*ny+(u.z-s.z)*nz)/n<.01,"sits in the air");
                    }
                }
                phases=Math.Max(phases,x.phase);
            };
        // A quiet player who only looks: the flies must sit down and take off again.
        for(int seed=1;seed<=3;seed++){var calm=New(q,seed);while(calm.tick<120*60){calm.Update(1/60.0);Care(calm);calm.hp=100;watch(calm);}}
        for(int seed=1;seed<=6;seed++){
            var m=Play(q,seed,.9,.34,watch);
            phases=Math.Max(phases,m.phase);
            Check(m.done&&m.outcome==1,"strong player loses "+q.id+" seed "+seed+" at "+m.tick/120+" s, hp "+m.hp);
            Check(m.Progress==m.Total&&m.Stars>=1&&m.Stars<=3&&m.Xp>0,"result of "+q.id+" "+m.Progress+"/"+m.Total);
            if(q.goal=="hunt")Check(m.kills+m.burst==q.level.flies,"flies of "+q.id);
            if(q.goal=="waves"){
                // Two missions end with a leader; those whom it has called come on top and are paid by nothing.
                int all=q.waves.Sum()+(q.champion>0?1:0),got=m.kills+m.burst;Check(got>=all&&got<=all+(q.champion>0?m.called:0)&&m.wave==q.waves.Length,"waves of "+q.id+": "+got+" of "+all+", called "+m.called);
            }
        }
        if(q.landing>=.3)Check(rests>3,"nobody sits down in "+q.id+": "+rests);
        if(q.goal=="boss")Check(phases==3,"phases of the boss");
        // A player who does nothing loses, never wins and never waits for ever.
        var idle=New(q,3);while(!idle.done&&idle.tick<120*900)idle.Update(1/60.0);
        Check(idle.outcome==-1&&idle.Stars==0,"idle player in "+q.id);
        // The same speed of the game at any frame rate.
        var a=New(q,5);var b=New(q,5);for(int i=0;i<30*20;i++)a.Update(1/30.0);for(int i=0;i<120*20;i++)b.Update(1/120.0);
        Check(a.tick==b.tick&&a.hp==b.hp&&a.units.Count==b.units.Count,"frame rate in "+q.id);
        // A room with one small floor and nothing else.
        var small=New(q,2,new List<Surface>{new Surface(Place.Floor,new[]{0,-1.2,2.5},new[]{.6,0,0},new[]{0,0,.5})});
        for(int i=0;i<60*30;i++)small.Update(1/60.0);
    }
    var queen=New(story.quests.First(q=>q.goal=="boss"),1);queen.weapon=0;while(queen.tick<360)queen.Update(1/60.0);
    var e=queen.boss;e.open=false;int full=e.hp;queen.Fire(e);Check(full-e.hp==(int)Math.Round(20*queen.quest.shell),"closed shell "+(full-e.hp));
    queen.cooldown=0;e.open=true;full=e.hp;queen.Fire(e);Check(full-e.hp==20,"open shell "+(full-e.hp));
    foreach(var p in new[]{new{n="new",aim=.35,pause=.95},new{n="average",aim=.55,pause=.62},new{n="good",aim=.75,pause=.45}}){
        string line=p.n+":",why=p.n+" is bitten by:";
        foreach(var q in story.quests){int wins=0,stars=0,behind=0,all=0;double time=0;const int N=40;var from=new int[9];
            for(int s=0;s<N;s++){
                int had=0;Action<Mission> note=x=>{if(x.bites==had)return;had=x.bites;all++;from[x.units.Any(u=>u.kind==Mission.Queen)&&x.biteMood==0?8:x.biteMood]++;if(x.biteZ<0)behind++;};
                var m=Play(q,s,p.aim,p.pause,note);if(m.outcome==1)wins++;stars+=m.Stars;time+=m.tick/120.0;
            }
            line+="  "+q.id+" "+100*wins/N+"% "+(time/N).ToString("F0")+"s "+(stars/(double)N).ToString("F1")+"*";
            if(wins<N)why+="  "+q.id+" "+(all/(double)N).ToString("F1")+" a game: "+string.Join(" ",new[]{"calm","angry","sick","gold","armour","medic","ghost","diver","boss"}.Select((n,i)=>new{n,i}).Where(w=>from[w.i]*10>=all).Select(w=>w.n+" "+100*from[w.i]/Math.Max(1,all)+"%").ToArray());
            // The third part of the chapters is long, but nobody has to stand for minutes: the middle player.
            if(p.n=="new"&&q.id=="1-4")Check(time/N>=80&&time/N<=155,"length of the eight waves for a beginner "+time/N);}
        Console.WriteLine(line);Console.WriteLine(why);
    }
    single=true;foreach(string id in new[]{"1-4","2-4","3-5"}){
        double time=0;int wins=0,all=0;var from=new int[9];var q=story.quests.First(x=>x.id==id);
        for(int s=0;s<30;s++){int had=0;var m=Play(q,s,.35,.95,x=>{if(x.bites==had)return;had=x.bites;all++;from[x.units.Any(u=>u.kind==Mission.Queen)&&x.biteMood==0?8:x.biteMood]++;});time+=m.tick/120.0;if(m.outcome==1)wins++;}
        Console.WriteLine(id+" of a beginner, one round for every decision: "+(time/30).ToString("F0")+"s, "+100*wins/30+"%, bites "+(all/30.0).ToString("F1")+": "+string.Join(" ",new[]{"calm","angry","sick","gold","armour","medic","ghost","diver","boss"}.Select((n,i)=>n+" "+100*from[i]/Math.Max(1,all)+"%").ToArray()));
    }single=false;
    Console.WriteLine("story: "+checks+" checks");
 }
}
