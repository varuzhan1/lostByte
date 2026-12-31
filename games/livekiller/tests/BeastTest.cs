using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Rift;
// The twelve infected creatures: how they come, move, attack, are hit, die and are paid. Everything here are the rules without Unity.
class BeastTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("beasts: "+label);}
 static System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static T Read<T>(string name){return js.Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static Balance n=Read<Balance>("Balance");static Story story=Read<Story>("Story"),modes=Read<Story>("Modes");static Shop shop=Read<Shop>("Shop");
 const double Dt=1/120.0;
 // A game without anybody else: a long hunt whose own creatures never come.
 static Mission Empty(int seed,List<Surface> room=null,string id="3-1"){
    var q=story.quests.First(o=>o.id==id);var m=new Mission(q,Emitter.Arsenal(),n,room,seed);m.units.Clear();Quiet(m);return m;
 }
 static readonly System.Reflection.FieldInfo spawn=typeof(Match).GetField("spawnAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic),
    attack=typeof(Match).GetField("attackAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
 static readonly System.Reflection.MethodInfo enter=typeof(Match).GetMethod("Enter",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
 static void Quiet(Mission m){spawn.SetValue(m,int.MaxValue);}
 static Unit Add(Mission m,int breed){
    var u=new Unit(breed==10||breed==12?4:0,n);m.Become(u,breed);enter.Invoke(m,new object[]{u,m.Now});m.units.Add(u);return u;
 }
 static List<Surface> Flat(){
    // A real room: floor with a corner cut out, two walls, a ceiling, a table with a floor under it.
    var floor=new Surface(Place.Floor,new[]{0,-1.6,0},new[]{2.6,0,0},new[]{0,0,2.4});floor.edge=new[]{-2.6,-2.4, 1.4,-2.4, 1.4,-1.2, 2.6,-1.2, 2.6,2.4, -2.6,2.4};
    return new List<Surface>{floor,new Surface(Place.Wall,new[]{0,-.3,2.4},new[]{2.6,0,0},new[]{0,1.3,0}),new Surface(Place.Wall,new[]{-2.6,-.3,0},new[]{0,0,2.4},new[]{0,1.3,0}),
        new Surface(Place.Ceiling,new[]{0,1.0,0},new[]{2.6,0,0},new[]{0,0,2.4}),new Surface(Place.Table,new[]{1.2,-.85,1.2},new[]{.6,0,0},new[]{0,0,.4})};
 }
 static double Feet(Unit u){return Math.Abs(u.on.Side(u.x,u.y,u.z))-u.kin.rise*u.size;}
 class Log { public int bites,warned,attacks,shifts,leaps;public double way,jump,time;public HashSet<Place> places=new HashSet<Place>(); }
 // The player looks at an attacker, or keeps the back to it whatever it does.
 static void Watch(Match m,Unit u,bool blind){
    if(!blind&&u.stage!=Stage.Warn&&u.stage!=Stage.Attack)return;double k=blind?-1:1,x=(u.x-m.px)*k,y=(u.y-m.py)*k,z=(u.z-m.pz)*k,l=Math.Max(.01,Math.Sqrt(x*x+y*y+z*z));x/=l;y/=l;z/=l;
    double h=Math.Max(1e-6,Math.Sqrt(x*x+z*z)),rx=z/h,rz=-x/h;m.Face(rx,0,rz,y*rz,z*rx-x*rz,-y*rx,x,y,z);
 }
 // Lives for some seconds with a player who does nothing, and everything that must never happen is asked in every step.
 static Log Live(int breed,int seed,double seconds,List<Surface> room,double dt=Dt,bool blind=false){
    var m=Empty(seed,room);bool real=room!=null;var u=Add(m,breed);var log=new Log();string who=n.breeds[breed-1].id+" "+seed;
    Check(u.breed==breed,who+" did not find a place");double x=u.x,y=u.y,z=u.z;Stage was=u.stage;m.hp=100;
    for(double t=0;t<seconds;t+=dt){
        m.hp=Math.Max(m.hp,60);int bites=m.bites;Watch(m,u,blind);m.Update(dt);
        double d=Math.Sqrt((u.x-x)*(u.x-x)+(u.y-y)*(u.y-y)+(u.z-z)*(u.z-z));log.way+=d;log.jump=Math.Max(log.jump,d/(dt/Dt));x=u.x;y=u.y;z=u.z;
        Check(!double.IsNaN(u.x+u.y+u.z+u.hx+u.hy+u.hz),who+" is nowhere");
        if(u.Crawls){
            Check(Math.Abs(u.hx*u.hx+u.hy*u.hy+u.hz*u.hz-1)<.2||u.air!=0,who+" has no head");
            if(u.air==Unit.Feet){Check(Math.Abs(Feet(u))<.03,who+" does not stand on its surface: "+Feet(u)+" "+u.on.place);log.places.Add(u.on.place);}
        }
        if(u.stage==Stage.Warn&&was!=Stage.Warn)log.warned++;if(u.stage==Stage.Attack&&was!=Stage.Attack)log.attacks++;was=u.stage;log.bites+=m.bites-bites;
        if(u.breed!=12&&u.breed!=10&&real){var h=m.room.Where(s=>!s.guess);Check(u.air!=0||!u.Crawls||h.Any(s=>s.Covers(u.x,u.y,u.z,.5))||u.on.guess,who+" has left the room");}
    }
    log.shifts=m.shifts;log.leaps=m.leaps;return log;
 }

 // One shot straight at a point of the body.
 static bool Shoot(Mission m,Unit u,double x,double y,double z,int gun=2){
    m.weapon=gun;m.recharge=0;m.cooldown=0;m.rounds[gun]=9;double n=Math.Sqrt(x*x+y*y+z*z);double t=m.Meet(u,0,0,0,x/n,y/n,z/n);if(t<0)return false;
    m.cooldown=0;return m.Fire(u);
 }
 static void Data(){
    Check(n.breeds.Length==12&&n.breeds.Select(b=>b.id).Distinct().Count()==12,"twelve species");
    foreach(var b in n.breeds){
        Check(b.hp>0&&b.points>0&&b.most>=1&&b.size>.1&&b.size<1.4&&b.speed>0&&b.attack!=null&&!string.IsNullOrEmpty(b.ru)&&!string.IsNullOrEmpty(b.en),b.id+" numbers");
        Check(b.attack.warn>=n.reactSeconds&&b.attack.rest>=1&&b.attack.harm<=2.5&&b.armour>0&&b.armour<=1&&b.stagger>0,b.id+" fair");Check(b.danger>=1&&b.danger<=5&&(b.fly||b.rise>0),b.id+" stands");
    }
    Check(n.breeds.Select(b=>b.size+":"+b.speed+":"+b.way+":"+b.hp).Distinct().Count()==12,"every species is its own");
    var all=story.quests.Concat(modes.quests).ToArray();Check(story.quests.First(q=>q.id=="1-1").level.wild==0,"the first mission is only about flies");
    for(int b=1;b<=12;b++)Check(b==10||b==12?all.Any(q=>q.champion==b):story.quests.Any(q=>q.level.breeds!=null&&q.level.breeds.Length>=b&&q.level.breeds[b-1]>0),n.breeds[b-1].id+" is nowhere in the campaign");
    foreach(var q in all)if(q.level.breeds!=null)Check(q.level.breeds.Length==12&&q.level.breeds[9]==0&&q.level.breeds[11]==0&&q.level.wild<=.5,q.id+" shares");
 }
 static void Lives(int b){
    foreach(bool real in new[]{false,true}){
        var all=new List<Log>();for(int s=1;s<=5;s++)all.Add(Live(b,s,30,real?Flat():null));string who=n.breeds[b-1].id+(real?" in a real room":"");
        int warned=all.Sum(l=>l.warned),attacks=all.Sum(l=>l.attacks),bites=all.Sum(l=>l.bites);
        Check(attacks>=3&&warned>=attacks&&bites>0&&(b==4||b==10||bites<=attacks),who+": warned "+warned+", attacks "+attacks+", bites "+bites);
        // Somebody who always has it behind the back is never touched by it: no harm that could not be seen coming.
        int unseen=0;for(int s=1;s<=3;s++)unseen+=Live(b,s,30,real?Flat():null,Dt,true).bites;Check(unseen==0,who+": bites that nobody could see "+unseen);
        Check(all.All(l=>l.jump<.06),who+" jumps "+all.Max(l=>l.jump));Check(all.All(l=>l.way>.3),who+" does not move");
        if(n.breeds[b-1].fly)continue;
        Check(!all.SelectMany(l=>l.places).Any(p=>p==Place.Wall&&!n.breeds[b-1].walls||p==Place.Ceiling&&!n.breeds[b-1].roof),who+" is on a wrong surface");
    }
 }
 // Nobody waits under the feet of the player, where it can hardly be aimed at.
 static void Feet(int b){
    if(n.breeds[b-1].fly)return;int longest=0;
    for(int seed=1;seed<=8;seed++){int stay=0;var m=Empty(seed,Flat());var u=Add(m,b);for(int i=0;i<120*40;i++){m.hp=100;m.Update(Dt);if(u.stage!=Stage.Patrol&&u.stage!=Stage.Evade)continue;stay=Math.Sqrt((u.x-m.px)*(u.x-m.px)+(u.z-m.pz)*(u.z-m.pz))<.5?stay+1:0;longest=Math.Max(longest,stay);}}
    Console.WriteLine(n.breeds[b-1].id+" under the feet at most "+(longest/120.0).ToString("F1")+" s");Check(longest<120*3,n.breeds[b-1].id+" stays under the feet for "+longest/120+" s");
 }
 // The same life at 30, 60 and 120 pictures in a second.
 static void Pace(int b){
    string last=null;foreach(int fps in new[]{30,60,120}){
        var m=Empty(7,Flat());var u=Add(m,b);for(int i=0;i<fps*14;i++){m.hp=90;m.Update(1.0/fps);}
        string now=u.x.ToString("F5")+" "+u.y.ToString("F5")+" "+u.z.ToString("F5")+" "+u.stage+" "+m.bites;Check(last==null||now==last,n.breeds[b-1].id+" depends on the pictures: "+last+" / "+now);last=now;
    }
 }
 static void Hits(int b){
    var kin=n.breeds[b-1];string who=kin.id;
    for(int seed=1;seed<=4;seed++){
        var m=Empty(seed,Flat());var u=Add(m,b);for(int i=0;i<120*3;i++){m.hp=100;m.Update(Dt);}
        double r;var at=new double[30];int count=u.Shape(at,out r);Check(count==(kin.chain?10:kin.half>0?3:1)&&r>.02,who+" shape");
        for(int k=0;k<count;k++){
            double x=at[k*3],y=at[k*3+1],z=at[k*3+2],l=Math.Sqrt(x*x+y*y+z*z);double t=m.Meet(u,0,0,0,x/l,y/l,z/l);Check(t>0&&t<=l+r,who+" is not hit at "+k);
            Check(m.Meet(u,0,0,0,-x/l,-y/l,-z/l)<0||l<r,who+" is hit from behind the back");
        }
        // Far beside the whole body nothing is hit.
        {double y=u.y+u.size*1.3+.5,l=Math.Sqrt(u.x*u.x+y*y+u.z*u.z);Check(m.Meet(u,0,0,0,u.x/l,y/l,u.z/l)<0,who+" is hit in the air above it");}
        int full=u.full,shots=0,score=m.score,kills=m.kills,by=m.byBreed[b];Check(full==kin.hp&&u.hp==full,who+" health");
        while(u.hp>0&&shots<400){m.hp=100;u.Shape(at,out r);if(Shoot(m,u,at[0],at[1],at[2]))shots++;else{m.Update(Dt);continue;}if(u.hp>0)for(int i=0;i<30;i++)m.Update(Dt);}
        Check(u.stage==Stage.Down&&!m.units.Contains(u)&&m.kills==kills+1&&m.byBreed[b]==by+1,who+" dies once");Check(m.score>score+kin.points*.9,who+" points");
        int was=m.kills;double xp=m.KillXp;m.recharge=0;m.cooldown=0;m.Fire(u);Check(m.kills==was&&m.KillXp==xp&&m.byBreed[b]==by+1,who+" is paid twice");
    }
    // The shell: closed it takes less, open it takes all.
    if(kin.armour<1){
        var m=Empty(3,Flat());var u=Add(m,b);u.stage=Stage.Patrol;u.open=false;int hp=u.hp;m.weapon=2;m.cooldown=0;m.Fire(u);int closed=hp-u.hp;u.open=true;hp=u.hp;m.cooldown=0;m.recharge=0;m.Fire(u);int open=hp-u.hp;Check(closed>0&&open>closed,who+" shell "+closed+" "+open);
    }
    // Enough damage in time breaks the attack: no bite follows.
    for(int seed=1;seed<=3;seed++){
        var m=Empty(seed,null);var u=Add(m,b);int i=0;while(u.stage!=Stage.Warn&&i++<120*60){m.hp=100;m.Update(Dt);}Check(u.stage==Stage.Warn,who+" never warns");
        for(int k=0;k<60;k++)m.Update(Dt);int bites=m.bites;if(u.stage!=Stage.Warn)continue;int left=u.hp;while(u.stage==Stage.Warn&&u.hp>0){int before=u.hp;m.cooldown=0;m.recharge=0;m.rounds[2]=9;u.full=1000;u.hp=1000;u.hurt=kin.stagger*1000;m.weapon=2;m.Fire(u);if(u.stage==Stage.Warn&&before==u.hp)break;}
        Check(u.stage!=Stage.Warn&&u.stage!=Stage.Attack&&m.bites==bites,who+" is not stopped: "+u.stage);
    }
 }
 static void Swatted(int b){
    var kin=n.breeds[b-1];int struck=0;
    for(int seed=1;seed<=6;seed++){
        var m=Empty(seed,null);m.weapon=Emitter.Swatter;var u=Add(m,b);for(int i=0;i<120*40;i++){
            m.hp=100;m.Update(Dt);if(m.blows.Count>0){struck++;break;}if(u.stage!=Stage.Warn&&u.stage!=Stage.Attack&&u.stage!=Stage.Retreat)continue;
            // The player turns the hand to it.
            double l=Math.Sqrt(u.x*u.x+u.y*u.y+u.z*u.z),fx=u.x/l,fy=u.y/l,fz=u.z/l,h=Math.Max(1e-6,Math.Sqrt(fx*fx+fz*fz)),rx=fz/h,rz=-fx/h;m.Face(rx,0,rz,fy*rz,fz*rx-fx*rz,-fy*rx,fx,fy,fz);
            if(m.swing<0){m.cooldown=0;m.Fire(null);}
        }
    }
    Check(struck>=4,kin.id+" is out of the reach of the swatter: "+struck);
 }
 static void Walls(){
    // Between the player and a creature stands a wall: no bite comes through it.
    for(int b=1;b<=12;b++)for(int seed=1;seed<=3;seed++){
        var room=Flat();room.Add(new Surface(Place.Wall,new[]{0,-.3,1.0},new[]{2.6,0,0},new[]{0,1.3,0}));var m=Empty(seed,room);var u=new Unit(b==10||b==12?4:0,n);m.Become(u,b);
        enter.Invoke(m,new object[]{u,m.Now});if(u.breed!=b)continue;m.units.Add(u);int bites=0;
        for(int i=0;i<120*25;i++){int was=m.bites;m.hp=100;bool behind=u.z>1.0;m.Update(Dt);if(m.bites>was&&behind&&u.air==0)bites++;}
        Check(bites==0,n.breeds[b-1].id+" bites through a wall");
    }
 }
 static void Big(){
    int calls=0,seeds=0,waves=0;
    for(int seed=1;seed<=6;seed++){
        var m=Empty(seed,Flat());var u=Add(m,10);u.hp=(int)(u.full*.3);int most=0,kills=0;
        for(int i=0;i<120*90;i++){m.hp=100;m.Update(Dt);most=Math.Max(most,m.Brood());foreach(var o in m.units.Where(o=>o.called&&o.stage!=Stage.Spawn).ToArray()){double xp=m.KillXp;int clear=m.cleared,by=m.byBreed.Sum();o.hp=1;m.weapon=2;m.cooldown=0;m.recharge=0;m.rounds[2]=9;m.Fire(o);kills++;Check(m.KillXp==xp&&m.cleared==clear&&m.byBreed.Sum()==by,"a called one is paid");}}
        Check(m.called<=6&&most<=4,"too many are called: "+m.called+", "+most);calls+=m.called;
        m=Empty(seed,Flat());u=Add(m,12);u.hp=(int)(u.full*.3);most=0;for(int i=0;i<120*60;i++){m.hp=100;m.Update(Dt);most=Math.Max(most,m.blights.Count);seeds+=m.blights.Count>0?1:0;Check(m.units.Count(o=>o.called)<=4,"helpers of the parasite");}waves+=m.pulses;Check(most<=2,"infected places "+most);
    }
    Check(calls>4&&seeds>0&&waves>0,"the bosses do their work: "+calls+" "+seeds+" "+waves);
 }
 static void Ills(){
    // Poison never ends a game, a web, pollen and poison end soon.
    var m=Empty(1,Flat());m.hp=2;m.venomUntil=m.tick+120*4;m.webUntil=m.tick+120*3;m.dustUntil=m.tick+120*3;for(int i=0;i<120*8;i++)m.Update(Dt);
    Check(m.hp>=1&&!m.done&&m.tick>m.venomUntil&&m.tick>m.webUntil,"poison");
    // The way back after a lost place: what was on its way to the player waits.
    foreach(int b in new[]{1,4,6,8}){m=Empty(2,Flat());var u=Add(m,b);int i=0;while(!u.hunt&&u.stage!=Stage.Warn&&i++<120*40){m.hp=100;m.Update(Dt);}m.Settle();Check(!u.hunt&&u.stage!=Stage.Warn&&u.stage!=Stage.Attack,n.breeds[b-1].id+" goes on after a pause");int bites=m.bites;for(int k=0;k<120*1.5;k++)m.Update(Dt);Check(m.bites==bites,"a bite right after a pause");}
    // Nothing of the room is known yet: only those with wings come.
    for(int seed=1;seed<=20;seed++){m=New("3-1",seed);m.bare=true;for(int k=0;k<120*20;k++){m.hp=100;m.Update(Dt);Check(!m.units.Any(o=>o.Crawls),"a crawling one without a floor");}}
    // The map changes under the feet.
    for(int b=1;b<=10;b++)if(!n.breeds[b-1].fly)for(int seed=1;seed<=3;seed++){
        m=Empty(seed,Flat());var u=Add(m,b);var r=new Random(seed);
        for(int k=0;k<20;k++){for(int i=0;i<90;i++){m.hp=100;m.Update(Dt);}var room=Flat();if(k%5==3)room.RemoveAt(1+r.Next(3));if(k%7==6)room.RemoveAll(s=>s.place!=Place.Floor);foreach(var s in room){s.y+=.01*(k%3);}m.Learn(room);Check(!double.IsNaN(u.x+u.y+u.z)&&u.y>-2.8&&u.y<1.6&&Math.Abs(u.x)<5&&Math.Abs(u.z)<5,n.breeds[b-1].id+" is lost with the map");}
    }
 }
 static Mission New(string id,int seed){return new Mission(story.quests.Concat(modes.quests).First(q=>q.id==id),Emitter.Arsenal(),n,null,seed);}
 // Every mission to its end, played by a hand that hits something every half a second.
 static void Whole(){
    var seen=new int[13];
    foreach(var q in story.quests)for(int seed=1;seed<=3;seed++){
        var m=New(q.id,seed);int next=0,most=0,cap=0;for(int i=0;i<120*900&&!m.done;i++){
            m.hp=100;m.Update(Dt);most=Math.Max(most,m.units.Count(u=>u.kind<Mission.Nest&&!u.called));cap=m.Now.active+1;if(m.resting){m.NextRoom(true);continue;}
            if(m.tick<next||m.done)continue;next=m.tick+50;var u0=m.units.Where(u=>u.stage!=Stage.Spawn&&u.stage!=Stage.Down).OrderBy(u=>u.kind==Mission.Nest?1:0).FirstOrDefault();if(u0==null)continue;m.weapon=3;m.cooldown=0;m.recharge=0;m.rounds[3]=9;m.Fire(u0);
        }
        Check(m.done&&m.outcome==1,q.id+" "+seed+" does not end: left "+m.Left);for(int b=1;b<13;b++)seen[b]+=m.byBreed[b];Check(q.id!="1-1"||m.byBreed.Sum()==0,"creatures in the first mission");
        if(q.champion>0)Check(q.champion>=Match.Mother?m.byBreed[q.champion]==1:m.byBreed[q.champion]>0,q.id+" without its leader");
    }
    for(int b=1;b<13;b++)Check(seen[b]>0,n.breeds[b-1].id+" was never met in the campaign");
    Console.WriteLine("met: "+string.Join(" ",n.breeds.Select((b,i)=>b.id+" "+seen[i+1])));
    // Survival: the leaders come in their waves, the crowd stays small.
    var w=New("survival",5);int at=0;for(int i=0;i<120*1500&&!w.done&&w.wave<17;i++){w.hp=100;w.Update(Dt);Check(w.units.Count<=16,"a crowd of "+w.units.Count);if(w.tick<at)continue;at=w.tick+40;var u=w.units.Where(o=>o.stage!=Stage.Spawn).FirstOrDefault();if(u!=null){w.weapon=3;w.cooldown=0;w.recharge=0;w.rounds[3]=9;w.Fire(u);}}
    Check(w.wave>=16&&w.byBreed[10]>0&&w.byBreed[12]>0,"leaders of survival, wave "+w.wave+": "+string.Join(",",w.byBreed));
 }
 static void Money(){
    foreach(var b in n.breeds)if(b.id!="mother"&&b.id!="parasite")Check(shop.economy.foes.Any(f=>f.id==b.id&&f.coins>0),b.id+" has no price");
 }
 public static void Main(string[] a){
    var parts=new Dictionary<string,Action>{{"data",()=>{Data();Money();}},{"live",()=>{for(int b=1;b<=12;b++){Lives(b);Pace(b);Feet(b);}}},{"hits",()=>{for(int b=1;b<=12;b++){Hits(b);Swatted(b);}}},{"world",()=>{Walls();Big();Ills();}},{"whole",Whole}};
    var tasks=(a.Length>0?a:parts.Keys.ToArray());foreach(string p in tasks){int was=checks;parts[p]();Console.WriteLine("beasts "+p+": "+(checks-was)+" checks");}
 }
}
