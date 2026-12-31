using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rift;
// The infection of a room: its numbers, its stages, the boss at a hundred per cent, the way back to zero, the places it grows in, what the creatures tell each other.
static class InfectionTest {
 static readonly System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static T Read<T>(string name){return js.Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static readonly Balance n=Read<Balance>("Balance");static readonly Story story=Read<Story>("Story"),modes=Read<Story>("Modes");
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("infection: "+label);}
 static Quest Q(string id){return story.quests.Concat(modes.quests).First(q=>q.id==id);}
 static List<Surface> Room(double w=3,double d=2.6){double f=-1.55,c=1.15;return new List<Surface>{
    new Surface(Place.Floor,new[]{0,f,0},new[]{w,0,0},new[]{0,0,d}),new Surface(Place.Ceiling,new[]{0,c,0},new[]{w,0,0},new[]{0,0,d}),
    new Surface(Place.Wall,new[]{0,(f+c)/2,d},new[]{w,0,0},new[]{0,(c-f)/2,0}),new Surface(Place.Wall,new[]{0,(f+c)/2,-d},new[]{w,0,0},new[]{0,(c-f)/2,0}),
    new Surface(Place.Wall,new[]{w,(f+c)/2,0},new[]{0,0,d},new[]{0,(c-f)/2,0}),new Surface(Place.Wall,new[]{-w,(f+c)/2,0},new[]{0,0,d},new[]{0,(c-f)/2,0}),
    new Surface(Place.Table,new[]{1.2,-.8,1.4},new[]{.6,0,0},new[]{0,0,.4})};}
 static Mission New(int seed,int grade=1,int gun=0,List<Surface> room=null,string id="infection"){var m=new Mission(Q(id),Emitter.Arsenal(),n,null,seed,n.grades[grade],gun);m.bare=true;m.Stand(0,0,0,0);m.Refit(room??Room());return m;}
 static void Run(Mission m,double seconds,Action each=null){for(int i=0;i<seconds*120&&!m.done;i++){m.hp=100;m.Update(1/120.0);if(each!=null)each();}}
 // Everything on the found surfaces, inside their borders, not too many.
 static void Places(Mission m,string who){
    int plain=0,traces=0;foreach(var b in m.infection.blooms){
        Check(b.on!=null&&!b.on.patch&&(!b.on.guess||b.grow==0),who+": a place on nothing");
        if(b.lostAt<0&&(b.root==null||b.root.looseAt<0)){Check(Math.Abs(b.on.Side(b.x,b.y,b.z))<.02,who+": it hangs in the air "+b.on.Side(b.x,b.y,b.z));Check(b.on.Holds(b.x,b.y,b.z),who+": outside its surface");}
        Check(Math.Abs(b.nx*b.nx+b.ny*b.ny+b.nz*b.nz-1)<1e-6&&b.grow>=0&&b.grow<=1&&!double.IsNaN(b.x+b.y+b.z+b.grow),who+": broken numbers");
        if(b.trace)traces++;else if(b.root==null)plain++;
    }
    Check(plain<=20&&traces<=12&&m.infection.blooms.Count<=34,who+": too many places "+m.infection.blooms.Count);
 }
 static void Numbers(){
    var p=n.plague;Check(p.breeds.Length==60&&p.foci.Length==5&&p.nests.Length==5&&p.active.Length==5&&p.attackers.Length==5&&p.spawnSeconds.Length==5&&p.wild.Length==5&&p.attackSeconds.Length==5&&p.sourceSeconds.Length==5,"five stages");
    Check(p.campaign.Length==story.quests.Length&&p.start.Length==3&&p.batch.Length==3&&p.surges.Length==3&&p.surge.Length>=p.surges.Max(),"tables");
    Check(p.nest==2&&p.nestSeconds==10&&p.fresh==3&&p.roach==1&&p.moth==1&&p.boss==3&&p.kill==1&&p.elite==2&&p.endFocus==5&&p.endNest==10&&p.endBoss==25,"the agreed numbers");
    for(int s=0;s<5;s++){Check(p.breeds[s*12+9]==0&&p.breeds[s*12+11]==0,"a boss is no ordinary guest");Check(p.active[s]<=4&&p.attackers[s]<=2,"a crowd");}
    Check(p.breeds[3]+p.breeds[4]+p.breeds[5]+p.breeds[6]+p.breeds[7]+p.breeds[8]==0,"the first stage is easy");Check(p.nests[0]==0&&p.nests[1]==0&&p.nests[2]>0,"nests from the third stage");
    // Stages and borders, one by one.
    foreach(int start in new[]{1,20,21,40,41,60,61,80,81,100}){var f=new Infection(p,start);Check(f.stage==(start+19)/20,"stage of "+start+": "+f.stage);}
    var i=new Infection(p,50);for(int k=0;k<4000;k++)i.Add(9);Check(i.level<=50+p.most,"a flood in one moment "+i.level);
    for(int k=0;k<100*120;k++){i.Wait(1/120.0);i.Add(5);}Check(i.level==100&&i.stage==5,"up to a hundred");Check(i.grown<=50+1e-6,"counted");
    i.Cut(1e9,0);Check(i.level==0&&i.stage==0,"down to zero");Check(i.Add(5)==0&&i.level==0,"a clean room stays clean");
    i=new Infection(p,50);Check(i.Cut(30,40)==10&&i.level==40,"a floor");i=new Infection(p,30);Check(i.Cut(5,40)==0&&i.level==30,"a floor never lifts");
    i=new Infection(p,41);int news=i.stage;i.Cut(1.5,0);Check(i.stage==news,"a stage does not tremble");i.Cut(2,0);Check(i.stage==news-1,"but it goes back");
    // The growth of ten seconds is limited, whatever happens in them.
    i=new Infection(p,10);i.Add(99);double was=i.level;for(int k=0;k<1200;k++){i.Wait(1/120.0);i.Add(1);}Check(i.level-was<=p.most+1e-6,"growth of ten seconds "+(i.level-was));
 }
 static void Events(){
    foreach(bool nest in new[]{false,true}){
        var m=New(3);Run(m,2);var f=m.infection;f.level=70;var u=m.units.First(o=>o.kind==Mission.Nest);u.focus=!nest;u.hp=1;double was=f.level;int had=m.nestKills;
        m.Fire(u);Check(!m.units.Contains(u),"a source is destroyed");Check(Math.Abs(was-f.level-(nest?n.plague.endNest:n.plague.endFocus))<.2,"what a source is worth "+(was-f.level));Check(m.nestKills-had==(nest?1:0),"only nests are paid as nests");
        double now=f.level;int shots=m.shots;Run(m,.6);m.Fire(u);Check(f.level>now-1.2,"a dead source counts once");
    }
    {var m=New(4);Run(m,4);var f=m.infection;f.level=60;m.units.RemoveAll(o=>o.kind<5);var u=new Unit(0,n){hp=1,age=300,stage=Stage.Patrol,z=2,safe=true};m.units.Add(u);double was=f.level;m.Fire(u);Check(Math.Abs(was-f.level-1)<.1,"a fly "+(was-f.level));
     Run(m,1);f.level=60;u=new Unit(0,n){hp=1,age=300,stage=Stage.Patrol,z=2,safe=true};m.units.Add(u);m.Alter(u,1);u.hp=1;was=f.level;m.Fire(u);Check(Math.Abs(was-f.level-2)<.1,"a mutation "+(was-f.level));}
 }
 // A player who does nothing: every stage comes, one boss comes, nothing ends by itself.
 static void Idle(){
    for(int grade=0;grade<3;grade++)for(int seed=1;seed<=4;seed++){
        var m=New(seed,grade);var stages=new HashSet<int>();int bosses=0,most=0;var known=new HashSet<Unit>();double last=m.infection.level,up=0;string who="idle "+grade+"/"+seed;
        Run(m,420,()=>{
            var f=m.infection;stages.Add(f.stage);Check(f.level>=0&&f.level<=100,who+" "+f.level);up=Math.Max(up,f.level-last);last=f.level;
            foreach(var u in m.units)if(u.Chief&&known.Add(u))bosses++;most=Math.Max(most,m.units.Count(u=>u.kind<5));
            if(m.tick%60==0)Places(m,who);
        });
        Check(!m.done,who+": the end of an idle game "+m.outcome);Check(stages.IsSupersetOf(new[]{1,2,3,4,5}),who+": stages "+string.Join(",",stages));Check(m.crisis&&bosses==1,who+": bosses "+bosses);
        Check(up<=n.plague.fresh+n.plague.boss+.05,who+": a jump of "+up);Check(most<=9,who+": a crowd of "+most);Check(m.infection.level>20,who+": it has cured itself "+m.infection.level);
        // Again and again over the border: no second boss.
        for(int k=0;k<4;k++){m.infection.level=70;Run(m,6);m.infection.level=100;Run(m,8,()=>{foreach(var u in m.units)if(u.Chief&&known.Add(u))bosses++;});}Check(bosses==1,who+": the boss came again");
        // Now everything is destroyed: the room becomes clean and the mission ends, nothing is left.
        double t=0;while(!m.done&&t<240){t+=.5;Run(m,.5);foreach(var u in m.units.ToArray())if(u.stage!=Stage.Spawn){u.hp=1;m.cooldown=0;m.rounds[0]=9;m.Fire(u);if(m.done)break;}}
        Check(m.done&&m.outcome==1,who+": not finished, level "+m.infection.level);Check(m.infection.level==0&&m.infection.stage==0&&m.units.Count==0&&m.blights.Count==0&&m.spits.Count==0,who+": something is left");Check(m.bossKills==1,who+": bosses killed "+m.bossKills);
        for(int k=0;k<60*6&&m.Fade(1/60.0);k++){}Check(m.infection.blooms.Count==0,who+": green is left");
        Check(m.infection.newsCount>=5,who+": news");
    }
 }
 // 0, 20, 40 ... 100 and back: the drawing follows, and it goes away.
 static void Drawing(){
    var m=New(9);Run(m,3);var f=m.infection;var count=new List<int>();var full=new List<double>();
    foreach(int to in new[]{10,30,50,75,100}){m.crisis=true;for(int i=0;i<30;i++){f.level=to;Run(m,1,()=>f.level=to);}m.units.RemoveAll(u=>u.kind<4);count.Add(f.blooms.Count(b=>!b.trace));full.Add(f.blooms.Where(b=>!b.trace).Sum(b=>b.grow*b.size));Places(m,"at "+to);}
    for(int i=1;i<5;i++)Check(full[i]>full[i-1]*1.15,"it does not grow from step "+i+": "+string.Join(" ",full.Select(x=>x.ToString("F1"))));
    Check(f.blooms.Any(b=>b.roof),"nothing on the ceiling at 100");Check(f.blooms.Select(b=>b.on).Distinct().Count()>=4,"on few surfaces");
    foreach(int to in new[]{60,20,5}){for(int i=0;i<10;i++){f.level=to;Run(m,1,()=>f.level=to);}double now=f.blooms.Where(b=>!b.trace).Sum(b=>b.grow*b.size);Check(now<full.Last()*.95,"it does not go back at "+to);full.Add(now);}
    // The wall moves by three centimetres; then it is gone; then nothing has been found at all.
    var room=Room();foreach(var s in room)s.x+=.03;var ids=f.blooms.ToArray();m.Learn(room);Run(m,.6);Places(m,"a moved room");Check(ids.Count(b=>f.blooms.Contains(b))>=ids.Length-2,"the places have been lost");
    room=Room();room.RemoveAt(2);for(int i=0;i<4;i++){m.Learn(room);Run(m,2);}Check(!f.blooms.Any(b=>b.lostAt>=0&&b.grow>0&&m.tick-b.lostAt>120*7),"a place without a surface stays");
    m=New(10);m.Forget();Run(m,5);Check(m.infection.blooms.All(b=>b.grow==0||b.on!=null&&!b.on.guess),"drawn without a surface");
    // Without anything found (no camera): the guessed hall may carry it, nothing breaks.
    m=new Mission(Q("infection"),Emitter.Arsenal(),n,null,5,n.grades[1],0);Run(m,20);Check(m.infection.blooms.Count>0,"the hall");
 }
 // The missions of the story keep their goals. The infection only follows them and is gone at the end.
 static void Stories(){
    foreach(var q in story.quests)for(int seed=1;seed<=2;seed++){
        var m=StoryLike(q,seed);string who=q.id+"/"+seed;Check(m.done&&m.outcome==1,who+" "+m.outcome+" left "+m.Left);Check(m.infection!=null&&m.infection.own==(q.goal=="infection"),who);
        for(int k=0;k<60*6&&m.Fade(1/60.0);k++){}Check(m.infection.level==0&&m.infection.blooms.Count==0,who+": green is left "+m.infection.level);
    }
    var a=New(1,1,0,null,"1-1");Check(a.infection.level==n.plague.campaign[0],"the first mission begins at "+a.infection.level);
 }
 static Mission StoryLike(Quest q,int seed){
    var m=new Mission(q,Emitter.Arsenal(),n,null,seed,n.grades[0],0);m.bare=true;m.Stand(0,0,0,0);m.Refit(Room());double last=101;int room=0;
    for(int i=0;i<120*500&&!m.done;i++){
        m.hp=100;m.Update(1/120.0);if(m.resting)m.NextRoom(true);if(m.stage!=room){room=m.stage;last=101;}
        Check(q.goal=="infection"||m.infection.level<=last+.3,q.id+": it grows in a mission of the story");last=m.infection.level;
        if(i%40==0){var u=m.units.FirstOrDefault(o=>o.stage!=Stage.Spawn);if(u!=null){m.cooldown=0;m.rounds[0]=9;m.Fire(u);}}
        if(i%120==0)Places(m,q.id);
    }
    return m;
 }
 // One nest is hit: some of those who are near answer, not all at once, and the attackers stay as many as the level allows.
 static void Talk(){
    int answers=0,games=0;
    for(int seed=1;seed<=12;seed++){
        var m=New(seed,2);Run(m,2);var f=m.infection;m.units.RemoveAll(o=>o.kind<5);var nest=m.units.First(o=>o.kind==Mission.Nest);
        for(int i=0;i<8;i++){var u=new Unit(0,n){age=400,stage=Stage.Patrol,x=nest.x+(i<4?.3:9),y=nest.y,z=nest.z+.1*i,safe=true};if(i%4==0)m.Become(u,Match.Wasp);u.stage=Stage.Patrol;m.units.Add(u);}
        int was=m.answers;m.cooldown=0;nest.hp=nest.full=900;m.Fire(nest);Check(m.answers-was<=6,"too many answers at once "+(m.answers-was));answers+=m.answers-was;games++;
        foreach(var u in m.units.Where(o=>o.kind<5&&Math.Abs(o.x-nest.x)>5))Check(u.keenUntil<=m.tick&&u.fearAt<0,"heard through the whole flat");
        int busy=0;Run(m,12,()=>{busy=Math.Max(busy,m.units.Count(u=>u.stage==Stage.Attack));});Check(busy<=n.plague.attackers.Max(),"attacks at once "+busy);
    }
    Check(answers>=games,"nobody answers");
 }
 static void Twists(){
    var p=n.plague;Check(p.twists.Length==5&&p.twists.Select(t=>t.id).SequenceEqual(new[]{"strong","fast","armoured","toxic","glowing"}),"five mutations");
    foreach(var t in p.twists)Check(t.ru!=""&&t.en!=""&&t.coins>0&&t.coins<=6&&t.hp>=.8&&t.hp<=2&&t.speed>=.7&&t.speed<=1.5&&t.harm<=1.4,"a mutation "+t.id);
    var seen=new int[6];int born=0;for(int seed=1;seed<=60;seed++){var m=New(seed,2);var f=m.infection;var known=new HashSet<Unit>();Run(m,40,()=>{f.level=70;foreach(var u in m.units)if(u.kind<4&&known.Add(u)){born++;seen[u.twist]++;}if(m.tick%240==0)m.units.RemoveAll(u=>u.kind<4);Check(m.units.Count(u=>u.twist>0)<=1,"two mutations at once");});}
    double share=1-seen[0]/(double)born;Check(share>.05&&share<.16,"how rare they are "+share);for(int i=1;i<6;i++)Check(seen[i]>0,"never seen: "+i);Check(seen[5]<seen[1],"the rarest one");
    // The first mission has none; armour breaks at a half; poison is felt.
    for(int seed=0;seed<20;seed++){var m=New(seed,2,0,null,"1-1");Run(m,20,()=>Check(m.units.All(u=>u.twist==0),"a mutation in the first mission"));}
    {var m=New(2);var u=new Unit(2,n);m.Alter(u,3);u.hp=u.full=100;u.stage=Stage.Patrol;u.age=300;u.z=2;m.units.Add(u);int a=u.hp;m.Fire(u);a-=u.hp;u.hp=50;m.cooldown=0;int b=u.hp;m.Fire(u);b-=u.hp;Check(b>a,"the armour "+a+" "+b);}
 }
 // Help only makes it easier, and never touches the weapon.
 static void Help(){
    var m=New(6,0);Check(m.Mercy==0,"help from the beginning");for(int i=0;i<120*20;i++){if(i%240==0)m.hp=Math.Max(20,m.hp-15);m.Update(1/120.0);if(m.done)break;}
    Check(m.Mercy>.2&&m.Mercy<=1,"no help for a player in trouble "+m.Mercy);var u=new Unit(0,n);double w=m.Warning(u);var calm=New(6,0);Check(w>calm.Warning(u),"a longer warning");
    foreach(var g in Emitter.Arsenal()){}Check(m.guns[0].power==Emitter.Arsenal()[0].power,"the weapon stays");
    double was=m.Mercy;Run(m,60);Check(m.Mercy<was,"the help goes away");
 }
 static void Broken(){
    // Pause, a lost phone, another room, 30 and 120 pictures a second.
    foreach(int fps in new[]{30,60,120}){var m=New(8);for(int i=0;i<fps*100;i++){m.hp=100;m.Update(1.0/fps);if(i%(fps*20)==fps*19){m.Settle();}if(i==fps*50){m.Forget();for(int k=0;k<fps*2;k++)m.Update(1.0/fps);m.Refit(Room(2,1.8));}if(i%fps==0)Places(m,"fps "+fps);}Check(!m.done&&m.infection.level>0,"fps "+fps);}
    var a=New(21);var b=New(21);Run(a,60);Run(b,60);Check(a.infection.level==b.infection.level&&a.units.Count==b.units.Count,"the same game twice");
 }
 public static int Main(string[] a){
    System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
    var all=new Dictionary<string,Action>{{"numbers",Numbers},{"events",Events},{"idle",Idle},{"drawing",Drawing},{"stories",Stories},{"talk",Talk},{"twists",Twists},{"help",Help},{"broken",Broken}};
    foreach(var t in all)if(a.Length==0||a.Contains(t.Key)){var c=System.Diagnostics.Stopwatch.StartNew();t.Value();Console.WriteLine(t.Key+" "+c.ElapsedMilliseconds+" ms");}
    Console.WriteLine("infection: "+checks+" checks");return 0;
 }
}
