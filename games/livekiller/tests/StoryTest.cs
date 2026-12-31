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
 // The campaign of six chapters: every species has its own first meeting, nobody comes before it, the mission always shows it; ranks, old saves, two places for weapons.
 public static void Protocol(){
    var story=Read<Story>("Story");var zoo=Read<Bestiary>("Bestiary");var shop=Read<Shop>("Shop");var modes=Read<Story>("Modes");
    Check(story.quests.Length==30&&story.chaptersRu.Length==6&&story.chaptersEn.Length==6&&story.alertsRu.Length==7&&story.alertsEn.Length==7,"six chapters");
    for(int i=0;i<30;i++)Check(story.quests[i].id==(i/5+1)+"-"+(i%5+1),"order "+i);
    foreach(var c in zoo.cards)Check(story.quests.Count(q=>q.Meets(c.id))==1,"one first meeting of "+c.id);
    foreach(var q in story.quests)if(q.meets!=null){Check(q.meets.Length==1&&zoo.cards.Any(c=>c.id==q.meets[0]),"one new species in "+q.id);}
    // As a player goes through it: the closed ones never come, the new one is there in its own mission.
    var p=new Progress();p.Settle(story,shop);
    for(int i=0;i<30;i++){
        var q=story.quests[i];p.xp=Math.Max(p.xp,20000);Check(p.Open(story.quests,i)&&(i==29||!p.Open(story.quests,i+1)),"one mission after another "+q.id);
        var shut=p.Closed(numbers,q);
        for(int b=1;b<=12;b++){if(q.level.breeds!=null&&q.level.breeds[b-1]>0)Check(!shut[b],numbers.breeds[b-1].id+" is planned too early in "+q.id);}
        if(q.champion>0)Check(!shut[q.champion],"a closed leader in "+q.id);
        for(int seed=1;seed<=3;seed++){
            var m=new Mission(q,Emitter.Arsenal(),numbers,null,seed,null,2,shut);var seen=new bool[13];var r=new Random(seed);double next=1;
            while(!m.done&&m.tick<120*600){
                m.Update(1/60.0);Care(m);m.hp=Math.Max(m.hp,60);foreach(var u in m.units)seen[u.breed]=true;
                if(m.tick/120.0<next)continue;next=m.tick/120.0+.45;if(m.Ammo==0){m.Reload();continue;}
                var a=m.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:u.kind==Mission.Nest?2:3).FirstOrDefault();if(a!=null){Look(m,a);m.Fire(r.NextDouble()<.8?a:null);}
            }
            Check(m.outcome==1,"not finished "+q.id+" "+m.tick/120);
            for(int b=1;b<=12;b++){Check(!seen[b]||!shut[b],numbers.breeds[b-1].id+" comes before its time in "+q.id);if(q.Meets(numbers.breeds[b-1].id))Check(seen[b],numbers.breeds[b-1].id+" is not in its own mission "+q.id+" "+seed);}
            if(q.last)Check(m.crisis&&m.saved&&seen[Match.Parasite],"the source of the infection does not come out");
            if(seed==1){int cards=zoo.cards.Count(c=>p.Studied(c)>0);var got=p.Add(m,shop);Check(got.opened.Count==(q.meets==null?0:1)&&zoo.cards.Count(c=>p.Studied(c)>0)==cards+got.opened.Count,"cards after "+q.id);Check(p.Add(New(q,1),shop).opened.Count==0,"a card twice");}
        }
    }
    Check(zoo.cards.All(c=>p.Studied(c)>0),"all the species are open at the end");
    // The modes at the beginning: no closed species, also as the big one of a wave, as a helper and as the boss of a full infection.
    var young=new Progress();young.Settle(story,shop);
    foreach(string id in new[]{"survival","infection"})for(int seed=1;seed<=2;seed++){
        var m=new Mission(modes.quests.First(q=>q.id==id),Emitter.Arsenal(),numbers,null,seed,null,2,young.Closed(numbers,null));bool boss=false;
        while(m.tick<120*(id=="survival"?700:240)&&!m.done){m.Update(1/60.0);m.hp=100;if(id=="infection")m.infection.Add(.02);foreach(var u in m.units){Check(u.breed==0,"a closed species in "+id);boss|=u.kind==4;}
            if(id=="survival"){var a=m.units.FirstOrDefault(u=>u.stage!=Stage.Spawn);if(a!=null&&m.tick%40==0){m.rounds[2]=9;m.recharge=0;Look(m,a);m.Fire(a);}}}
        Check(boss,"no big one in "+id);
    }
    // The rank: enough after the plainest victories, and a real condition without them.
    p=new Progress();p.Settle(story,shop);foreach(var q in story.quests){int i=Array.IndexOf(story.quests,q);Check(p.Open(story.quests,i),"the rank stops an honest player at "+q.id+": "+p.Rank+" of "+q.rank);var m=New(q,1);m.units.Clear();m.outcome=1;m.done=true;m.hp=10;p.Add(m,shop);}
    p=new Progress();p.Settle(story,shop);foreach(var q in story.quests.Take(15))p.medals.Add(new Medal{id=q.id,stars=1});Check(!p.Open(story.quests,15),"a chapter without its rank");p.xp=5000;Check(p.Open(story.quests,15)&&!p.Open(story.quests,16),"a chapter with its rank");
    // A save of version 5: all that has been won, met and bought stays; a snake that has been met stays open, a scorpion that has not is closed.
    p=new Progress{version=5,xp=6000,gun="LK-W03",guns=new List<string>{"LK-W01","LK-W03"}};foreach(var q in story.quests.Take(15))p.medals.Add(new Medal{id=q.id,stars=3,best=900});
    p.tally.Add(new Tally{id="met:snake",n=1});p.tally.Add(new Tally{id="foe:snake",n=7});p.wallet.Mark(Wallet.Goal,"campaign","1");p.wallet.Move(Wallet.Gift,777,"t",null,null,false,DateTime.MinValue,1);p.Settle(story,shop);
    Check(p.version==Progress.Version&&p.Coins==777&&p.xp==6000&&p.AllStars==45&&p.Open(story.quests,15)&&p.guns.Count==2&&p.Second(story)==2&&p.Chosen(story)==2,"an old save");
    Check(p.Opened("snake")&&p.Opened("wasp")&&!p.Opened("scorpion")&&!p.Closed(numbers,null)[Match.Snake]&&p.Closed(numbers,null)[Match.Scorpion]&&p.Studied(zoo.cards.First(c=>c.id=="snake"))>0&&p.Studied(zoo.cards.First(c=>c.id=="scorpion"))==0,"species of an old save");
    p.version=6;p.Settle(story,shop);Check(p.Coins==777&&p.tally.Count(t=>t.id=="open:snake")==1,"moved twice");
    // Two places: the swatter and one own weapon.
    p=new Progress();p.Settle(story,shop);Check(p.Second(story)==-1&&p.Other(story,Emitter.Swatter)==Emitter.Swatter,"only the swatter");
    p.guns.Add("LK-W02");p.guns.Add("LK-W07");Check(p.Second(story)==6,"the last bought one");p.Hold(story,1);Check(p.second=="LK-W02"&&p.Other(story,Emitter.Swatter)==1&&p.Other(story,1)==Emitter.Swatter&&p.Chosen(story)==1,"a choice");
    p.Hold(story,Emitter.Swatter);Check(p.Second(story)==1&&p.Chosen(story)==Emitter.Swatter,"the swatter does not empty the second place");p.second="LK-W05";Check(p.Second(story)==6,"a weapon that is not owned");
    // Changing them loads nothing and saves no time: cartridges, the pause after a shot, a reload that was left.
    {var m=New(story.quests[0],1,null,null,2);m.units.Clear();m.rounds[2]=3;m.cooldown=0;Check(m.Fire(null),"a shot");int left=m.rounds[2],wait=m.cooldown;m.Choose(Emitter.Swatter);Check(m.cooldown==wait&&m.Left(2)==left,"the pause is gone");m.Choose(2);Check(m.rounds[2]==left,"free cartridges");
     m.cooldown=0;Check(m.Reload()&&m.recharge>0,"a reload");m.Choose(Emitter.Swatter);for(int i=0;i<600;i++){m.hp=100;m.Update(1/60.0);}m.Choose(2);Check(m.rounds[2]==left&&m.recharge==0,"a reload goes on in the pocket");}
    Console.WriteLine("protocol: "+checks+" checks");
 }
 public static void Run(){
    Protocol();var story=Read<Story>("Story");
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
