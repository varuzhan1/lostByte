using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Rift;
// Health, medkits, threats, difficulty, rooms, experience, workshop, paints, the save, falling bodies.
class SurvivalTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("survival: "+label);}
 static System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static T Read<T>(string name){return js.Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static Balance n=Read<Balance>("Balance");static Story story=Read<Story>("Story");static Shop shop=Read<Shop>("Shop");
 static Quest Q(string id){return story.quests.First(q=>q.id==id);}
 static Mission New(string id,int seed=1,Grade g=null,int gun=0,List<Surface> room=null){return new Mission(Q(id),Emitter.Arsenal(),n,room,seed,g,gun);}
 // A fly in the last moment of its attack.
 static Unit Biter(Match m,double x,double z,int mood=0){
    // Since build 22 only somebody who has been in the picture can bite: they come from the front, a little to the left or to the right.
    double d=Math.Sqrt(x*x+z*z),a=x>0?.25:x<0?-.25:0,s=Math.Sin(a),c=Math.Cos(a);var u=new Unit(0,m.rules){x=s*d,z=c*d,age=300,since=300,stage=Stage.Attack,mood=mood,vx=-s*2.6,vz=-c*2.6,seen=120,seenAt=m.tick};m.units.Add(u);return u;
 }
 static void Kill(Match m,Unit u){m.recharge=0;m.cooldown=0;m.rounds[m.weapon]=9;u.hp=1;if(u.stage==Stage.Spawn)u.stage=Stage.Patrol;m.Fire(u);}
 static void Wipe(Mission m){for(int i=0;i<120*900&&!m.done&&!m.resting;i++){m.hp=100;foreach(var u in m.units.ToArray())if(u.stage!=Stage.Spawn){if(u.kind==Mission.Queen)u.open=true;Kill(m,u);if(m.done||m.resting)break;}m.Update(1/120.0);}}
 public static void Run(){Bites();Kits();Rooms();Rewards();Workshop();Save();Falls();Nests();Levels();Tune();Console.WriteLine("survival: "+checks+" checks");}

 // Nests keep to what the phone has really seen: a wall with a doorway, a wall that turns out to be somewhere else, a wall that is gone.
 static Surface Wall(double z,bool door){
    var w=new Surface(Place.Wall,new[]{0,0,z},new[]{2.0,0,0},new[]{0,1.4,0});
    if(door)w.edge=new[]{-2,-1.4, -.6,-1.4, -.6,.9, 1.2,.9, 1.2,-1.4, 2,-1.4, 2,1.4, -2,1.4};return w;
 }
 static bool Stuck(Mission m,List<Surface> seen){
    foreach(var u in m.units)if(u.kind==Mission.Nest&&!seen.Any(w=>Math.Abs(w.Side(u.x,u.y,u.z))<.005&&w.Holds(u.x,u.y,u.z)))return false;return true;
 }
 static void Nests(){
    var h=Wall(2,true);Check(h.Holds(-1.5,0,2)&&!h.Holds(0,0,2)&&h.Holds(0,1.2,2)&&!h.Holds(3,0,2)&&!h.Holds(-1.99,0,2,.14),"outline");
    for(int seed=1;seed<=60;seed++)foreach(string id in new[]{"1-2","1-3","2-4","3-3"}){
        var m=New(id,seed);m.bare=true;var seen=new List<Surface>{Wall(2,true),Wall(-2.2,false)};m.Refit(seen);
        int count=m.units.Count(u=>u.kind==Mission.Nest);Check(count>0&&Stuck(m,seen),id+" "+seed+": a nest in the air");
        var first=m.units.First(u=>u.kind==Mission.Nest);first.hp-=20;int hp=first.hp;
        seen=new List<Surface>{Wall(2.15,true),Wall(-2.05,false)};m.Learn(seen);Check(Stuck(m,seen)&&first.hp==hp&&m.units.Contains(first),id+": the nest follows its wall");
        seen=new List<Surface>{first.z>0?Wall(-2.05,false):Wall(2.15,true)};var was=new[]{first.x,first.y,first.z};
        // Many answers of the phone in one moment are still one moment: nothing moves. Then the time of the game goes on.
        for(int i=0;i<9;i++)m.Learn(seen);Check(first.x==was[0]&&first.y==was[1]&&first.z==was[2],id+": the nest has jumped at once");
        for(int i=0;i<4;i++){for(int k=0;k<60;k++){m.hp=100;m.Update(1/60.0);}m.Learn(seen);}
        Check(Stuck(m,seen)&&m.units.Contains(first)&&first.hp==hp&&m.units.Count(u=>u.kind==Mission.Nest)==count&&m.units.Any(u=>u.kind==Mission.Nest&&u.hp==hp),id+" "+seed+": the wall is gone");
        // Nothing is found at all: the mission goes on.
        m.Learn(new List<Surface>());Check(m.units.Count(u=>u.kind==Mission.Nest)==count,"a nest is lost");
    }
    // The swatter meets a nest at every distance up to the reach of the arm, and none beyond it.
    foreach(double far in new[]{.24,.35,.5,.8,1.2,1.4,2.2}){
        var m=New("1-2",1,null,Emitter.Swatter);m.units.RemoveAll(u=>u.kind!=Mission.Nest);var n0=m.units[0];n0.x=0;n0.y=0;n0.z=far;int had=n0.hp;m.Fire(null);for(int i=0;i<50;i++)m.Update(1/120.0);
        Check((n0.hp<had)==(far<2),"a blow at "+far);
    }
 }

 static void Bites(){
    // Two flies in the same moment: one bite, one direction.
    var m=New("1-4");m.units.Clear();Biter(m,.45,0);Biter(m,0,.45);int hp=m.hp;for(int i=0;i<40;i++)m.Update(1/120.0);
    Check(m.bites==1&&m.hp==hp-m.lastHarm,"two bites at once "+m.bites);Check(m.biteX*m.biteX+m.biteZ*m.biteZ>.05,"side of the bite");
    // The last health: the end, once, and nothing after it.
    m=New("1-4");m.units.Clear();m.hp=3;m.kits=2;Biter(m,.42,0);Biter(m,-.42,0);for(int i=0;i<60;i++)m.Update(1/120.0);
    Check(m.done&&m.hp==0&&m.outcome==-1&&m.bites==1,"the last health");int tick=m.tick;m.Update(1);Check(m.tick==tick&&!m.Heal()&&!m.Fire(null)&&!m.Reload()&&m.hp==0&&!m.NextRoom(true),"something after the end");
    // The last fly dies in the same step in which another bite would come: the end of the room or the defeat, never both.
    for(int k=0;k<2;k++){
        m=New("1-1",4);Wipe(m);Check(m.done&&m.outcome==1,"first mission");hp=m.hp;var late=Biter(m,.36,0);m.Update(.1);Check(m.hp==hp&&m.outcome==1,"a bite after the victory");
    }
    var swat=New("1-1",3,null,Emitter.Swatter);while(swat.spawned<swat.quest.level.flies){foreach(var u in swat.units.ToArray())if(u.stage!=Stage.Spawn){swat.units.Remove(u);swat.cleared++;}swat.hp=100;swat.Update(1/120.0);}
    swat.units.Clear();swat.hp=1;double nx,ny,nz;Match.Net(.6,out nx,out ny,out nz);var last=new Unit(0,n){x=nx,y=ny,z=nz,age=300,stage=Stage.Patrol,hp=1};last.gx=nx;last.gz=nz;swat.units.Add(last);swat.cooldown=0;swat.Fire(null);
    int step=0;while(!swat.done&&step++<60){last.x=nx;last.y=ny;last.z=nz;if(step==24)Biter(swat,.37,0);swat.Update(1/120.0);}
    Check(swat.done&&(swat.outcome==1&&swat.hp==1||swat.outcome==-1&&swat.hp==0),"a bite and a victory at once");
    // A bite is broken off: the fly is dead, was hit, is behind a table, the game was paused.
    m=New("1-4");m.units.Clear();var a=Biter(m,.8,0);a.hp=a.full=60;m.cooldown=0;m.Fire(a);Check(a.stage==Stage.Retreat&&m.hp==100,"a hit breaks the attack");
    m=New("1-4");m.units.Clear();a=Biter(m,.8,0);Kill(m,a);for(int i=0;i<60;i++)m.Update(1/120.0);Check(m.bites==0,"a dead fly bites");
    var wall=new Surface(Place.Wall,new[]{.24,0,0},new[]{0,0,1.0},new[]{0,1.0,0});m=New("1-4",1,null,0,new List<Surface>{wall});m.units.Clear();a=new Unit(0,n){x=.31,age=300,stage=Stage.Attack,since=300,seen=120,seenAt=m.tick};m.Face(0,0,-1,0,1,0,1,0,0);m.units.Add(a);Check(m.Blocked(a),"a wall between");m.Update(1/120.0);Check(m.bites==0&&m.lastSpared==Spared.Hidden,"a bite through a wall "+m.lastSpared+" "+a.stage);
    m=New("1-4",1,null,0,new List<Surface>{new Surface(Place.Wall,new[]{3.0,0,0},new[]{0,0,1.0},new[]{0,1.0,0})});m.units.Clear();a=new Unit(0,n){x=.31,age=300,stage=Stage.Attack,since=300,seen=120,seenAt=m.tick};m.Face(0,0,-1,0,1,0,1,0,0);m.units.Add(a);m.Update(1/120.0);Check(m.bites==1,"the same bite without a wall");
    m=New("1-4");m.units.Clear();a=Biter(m,.40,0);m.Settle();for(int i=0;i<60;i++)m.Update(1/120.0);Check(m.bites==0&&a.stage!=Stage.Attack,"a bite right after a pause");
    // The warnings: long enough for a person, longer from behind; three kinds with their own numbers.
    foreach(int mood in new[]{0,1,2}){var u=new Unit(0,n){mood=mood};Check(m.Warning(u)>=n.reactSeconds,"warning");double w=m.Warning(u);u.blindSide=true;Check(m.Warning(u)>w*1.2,"warning from behind");}
    Check(n.tempers[1].speed>n.tempers[0].speed&&n.tempers[1].rest>n.tempers[0].rest&&n.tempers[2].harm>n.tempers[1].harm&&n.tempers[2].warn>n.tempers[0].warn,"tempers");
    // In whole games: never more attackers than allowed, never a bite sooner than the warning.
    foreach(var g in n.grades)foreach(string id in new[]{"1-4","2-2","2-4"})for(int seed=1;seed<=3;seed++){
        m=New(id,seed,g);var warned=new Dictionary<Unit,int>();int bites=0;
        for(int i=0;i<120*120&&!m.done;i++){
            m.Update(1/120.0);StoryTest.Care(m);int busy=m.units.Count(u=>u.stage==Stage.Warn||u.stage==Stage.Attack);Check(busy<=m.Now.attackers,"attackers");
            foreach(var u in m.units)if(u.stage==Stage.Warn){if(!warned.ContainsKey(u))warned[u]=m.tick;}else if(u.stage==Stage.Attack)Check(warned.ContainsKey(u)&&m.tick-warned[u]>=(int)(n.reactSeconds*120)-1,"no time to answer");else warned.Remove(u);
            if(m.bites>bites){bites=m.bites;if(!m.done)m.hp=100;}
        }
        Check(bites>2,"nobody attacks in "+id);
    }
 }
 static void Kits(){
    var m=New("1-4",1,n.grades[0]);Check(m.kits==2,"kits at the start");Check(!m.Heal()&&m.kits==2,"a medkit at full health");
    m.hp=90;Check(m.Heal()&&m.hp==100&&m.kits==1,"more than full");m.hp=40;Check(m.Heal()&&m.hp==75&&m.kits==0&&!m.Heal(),"an empty stock");
    // A pause gives nothing.
    m.Settle();Check(m.hp==75&&m.kits==0,"a pause heals");
    // A series is paid once in a room; the stock has a limit.
    m=New("1-4",2,n.grades[0]);m.kits=3;m.units.Clear();for(int i=0;i<12;i++){var u=new Unit(4,n){stage=Stage.Patrol,z=2};m.units.Add(u);m.cooldown=0;m.rounds[0]=9;m.Fire(u);m.units.Remove(u);}
    Check(m.bonuses==1&&m.kits==3,"side goal "+m.bonuses+" "+m.kits);
    Check(n.grades[0].kitStart>n.grades[1].kitStart&&n.grades[1].kitStart>n.grades[2].kitStart&&n.grades[0].streak<n.grades[2].streak,"rarer medkits");
 }
 static void Rooms(){
    // Looking around: half of the used circle, the floor does not count.
    var z=new Zones();z.Look(0,0,1);Check(z.Cover(1)==0,"the floor");for(int i=0;i<3;i++)z.Look(Math.Sin(i),Math.Cos(i),.5);Check(z.Cover(1)>.6,"looked around "+z.Cover(1));z.Unsee();Check(z.Cover(1)==0,"unsee");
    Check(z.Judge(0,0,0)==Ground.Fresh&&z.Confirm(0,0,0)&&z.Judge(.5,0,.5)==Ground.Same&&!z.Confirm(.5,0,.5),"the same room");
    z.Clear();Check(z.Judge(1,0,0)==Ground.Cleared&&!z.Confirm(1,0,0),"a cleared room");Check(z.Confirm(3.5,0,0)&&z.all.Count==2,"another room");
    Check(!z.Away(3.6,0,0)&&z.Away(8,0,0)&&z.Away(7,0,0)&&!z.Away(6,0,0),"away and back");
    z.Unbind();Check(z.Judge(0,0,0)==Ground.Unsure&&!z.Confirm(0,0,0)&&!z.Away(50,0,0),"a lost map");Check(z.Link(z.all[0],5,0,5)&&z.Judge(5,0,5)==Ground.Cleared&&!z.Confirm(5,0,5),"a linked cleared room stays cleared");Check(z.Confirm(0,0,0,true),"the player answers for a new room");
    // A mission of two rooms: nothing comes back into the cleared one.
    foreach(var g in n.grades)foreach(var q in story.quests){
        var m=New(q.id,7,g);m.zones.Confirm(0,0,0);int stages=0,kits=0;
        for(int s=0;s<5&&!m.done;s++){
            Check(m.Left>0||q.goal=="boss"||m.units.Count>0,"nothing to do in "+q.id);Wipe(m);stages++;
            Check(m.Left==0&&m.units.Count==0,"the room is not empty "+q.id+" "+g.id+" stage "+m.stage+" left "+m.Left+" found "+m.found+" done "+m.done+" resting "+m.resting+" hp "+m.hp+" tick "+m.tick+" "+string.Join(",",m.units.Select(u=>u.kind+":"+u.stage+":"+u.brood)));
            if(m.done)break;
            Check(m.resting&&m.zones.active.cleared&&m.emptied==stages,"rest");int tick=m.tick;for(int i=0;i<600;i++){m.Stand(Math.Sin(i*.01),0,0,1/60.0);m.Update(1/60.0);}Check(m.units.Count==0&&m.tick==tick,"a cleared room fills again");
            Check(!m.NextRoom(false),"a next room without a new place");kits=m.kits;Check(m.Collect()&&!m.Collect()&&m.kits==Math.Min(n.kitMost,kits+1),"the medkit twice");
            if(s%2==0){Check(!m.zones.Confirm(1,0,0)&&m.zones.Confirm(4,0,0)&&m.NextRoom(false)&&m.zones.all.Count==2,"another room");m.Stand(4,0,0,0);}
            else Check(m.NextRoom(true),"the same room");
            Check(!m.NextRoom(true)&&!m.resting,"two starts");
        }
        Check(m.done&&m.outcome==1&&stages==q.Rooms&&m.Progress==m.Total,"rooms of "+q.id+" "+stages);
    }
    // Staying in one room gives the same as walking.
    Mission here=New("1-4",7,n.grades[1]),there=New("1-4",7,n.grades[1]);foreach(var m in new[]{here,there})m.zones.Confirm(0,0,0);
    Wipe(here);Wipe(there);here.NextRoom(true);there.zones.Confirm(3.5,0,0);there.NextRoom(false);there.Stand(3.5,0,0,0);Wipe(here);Wipe(there);
    Check(here.outcome==1&&there.outcome==1&&here.RoomXp==there.RoomXp&&here.GoalXp==there.GoalXp&&here.emptied==2,"one room gives less");
    // Walking away stops the fight; the pause between waves is not a victory.
    var w=New("1-4",3);w.zones.Confirm(0,0,0);w.Update(3);w.Stand(9,0,0,1);int t0=w.tick;w.Update(1);Check(w.Away&&w.tick==t0&&!w.Fire(null),"the fight goes on alone");w.Stand(0,0,0,1);w.Update(1);Check(!w.Away&&w.tick>t0,"and goes on after the return");
    w=New("1-4",3);while(!w.Waiting){w.hp=100;foreach(var u in w.units.ToArray())if(u.stage!=Stage.Spawn){Kill(w,u);break;}w.Update(1/120.0);}Check(w.units.Count==0&&!w.done&&!w.resting&&w.Left>0,"a pause between waves");
    // The medkit lies on a found surface that can be seen, or nowhere.
    var table=new Surface(Place.Table,new[]{0,-.8,1.4},new[]{.5,0,0},new[]{0,0,.3});var floor=new Surface(Place.Floor,new[]{0,-1.6,0},new[]{3.0,0,0},new[]{0,0,3.0});var wall=new Surface(Place.Wall,new[]{0,0,.9},new[]{2.0,0,0},new[]{0,2.0,0});
    for(int seed=1;seed<9;seed++){
        w=New("1-4",seed);Wipe(w);Check(!w.gift.placed,"a medkit in the air");
        w=New("1-4",seed);w.Learn(new List<Surface>{table,floor});Wipe(w);Check(w.gift.placed&&(Math.Abs(w.gift.y+.8)<.01||Math.Abs(w.gift.y+1.6)<.01),"on the table");
        w=New("1-4",seed);w.Learn(new List<Surface>{table,wall});Wipe(w);Check(!w.gift.placed,"behind the wall");
    }
 }
 static void Rewards(){
    // A victory gives experience and coins apart from each other; a weapon is only bought.
    var easy=n.grades[0];Wipe(null0());
    var m=New("1-1",2,easy);Wipe(m);m.hp=1;m.shots=1000;Check(m.Stars==1,"one star");var p=Fresh();var got=p.Add(m,shop);
    Check(got.fresh&&got.total==got.kills+got.bonus+got.rooms+got.goal+got.first&&got.first>0&&p.xp==got.total,"sources");Check(!p.Has(story,0)&&got.guns.Count==0&&p.Coins==got.coins&&got.coins>=shop.economy.first,"a victory gives coins and opens nothing");
    // The same game twice, also after a restart.
    Check(!p.Add(m,shop).fresh&&p.xp==got.total,"paid twice");p=js.Deserialize<Progress>(js.Serialize(p));p.Settle(story,shop);Check(!p.Add(m,shop).fresh&&p.xp==got.total,"paid after a restart");
    // An honest repeat is a normal income without the bonus of the first victory.
    var again=New("1-1",2,easy);Wipe(again);again.hp=1;again.shots=1000;var second=p.Add(again,shop);Check(second.first==0&&second.goal==got.goal&&second.kills==got.kills,"repeat");
    // A defeat keeps the kills and gives no victory.
    var lost=New("1-4",2);for(int i=0;i<120*12;i++){lost.hp=100;foreach(var u in lost.units.ToArray())if(u.stage!=Stage.Spawn){Kill(lost,u);break;}lost.Update(1/120.0);}
    lost.units.Clear();lost.hp=1;Biter(lost,.4,0);lost.Update(1);Check(lost.outcome==-1&&lost.kills>0&&lost.GoalXp==0&&lost.FirstXp==0&&lost.KillXp>0,"defeat");int xp=p.xp;got=p.Add(lost,shop);Check(p.xp==xp+got.kills+got.bonus+got.rooms&&got.goal==0&&got.first==0&&p.Stars("1-4")==0,"defeat is paid");
    // The factor of the grade is there once: a perfect victory without a series gives 1 : 1.25 : 1.6.
    var sums=new List<double>();foreach(var g in n.grades){var x=New("2-3",5,g);while(!x.done){Wipe(x);x.NextRoom(true);}sums.Add(x.GoalXp/g.xp);Check(Math.Abs(x.GoalXp-x.quest.xp*(2+x.Stars)/3.0*g.xp)<=.5,"goal of "+g.id);Check(Math.Abs(x.KillXp/g.xp-22*2.6)<22,"kills of "+g.id+" "+x.KillXp/g.xp);}
    // Saves of the builds 12-15, whose thresholds were lower: whatever was open there stays open, and what comes next is asked by the new ones.
    {int[] old={90,220,400,680,1000,1350,1750,2200,2650,3100};foreach(int had in new[]{100,450,1100,1800,2700,3200,5000}){
        var o=Fresh();o.version=4;o.xp=had;for(int i=0;i<10;i++)if(had>=old[i])o.guns.Add(Story.Id(i));int open=o.guns.Count;o.gun=Story.Id(open-1);
        o=js.Deserialize<Progress>(js.Serialize(o));o.Settle(story,shop);Check(o.guns.Distinct().Count()==o.guns.Count&&o.guns.Count>=open&&Enumerable.Range(0,open).All(i=>o.Has(story,i))&&o.Chosen(story)==open-1&&o.xp==had&&o.Coins==had,"a save of build 15 with "+had);
        int own=o.guns.Count;o.xp=100000;o=js.Deserialize<Progress>(js.Serialize(o));o.Settle(story,shop);Check(o.guns.Count==own&&o.Coins==had,"experience opens a weapon or gives coins");}}
    // Thresholds grow, every weapon has one, unlocked is never closed.
    Check(shop.gates.Length==10&&shop.gates.Select(g=>Story.Gun(g.gun)).Distinct().Count()==10&&shop.gates.Zip(shop.gates.Skip(1),(x,y)=>y.xp>x.xp).All(o=>o),"thresholds");
    p=new Progress{version=4,xp=shop.gates[2].xp};p.spent=p.xp-100;p.Settle(story,shop);Check(p.Arsenal(story,11)==4&&p.Coins==100,"spending closed a weapon");
 }
 static Mission null0(){return New("1-1");}
 static Progress Fresh(){var p=new Progress{version=Progress.Version};p.Settle(story,shop);return p;}
 static void Pay(Progress p,int n){Check(p.wallet.Move(Wallet.Enemy,n,"test",null,null,false,DateTime.MinValue,1),"coins of a test");}
 static void Workshop(){
    var guns=Emitter.Arsenal();var p=Fresh();Check(p.Arsenal(story,11)==1&&p.Chosen(story)==Emitter.Swatter&&!p.Buy(story,shop,guns[10],10,"swing",0),"a new profile");
    for(int i=0;i<10;i++)p.guns.Add(Story.Id(i));Pay(p,30);Check(!p.Buy(story,shop,guns[0],0,"reload",0)&&p.Coins==30,"not enough coins");Pay(p,1000);
    Check(p.Buy(story,shop,guns[0],0,"reload",0)&&!p.Buy(story,shop,guns[0],0,"reload",0)&&p.Level(0,"reload")==1&&p.Coins==950,"the same level twice");
    Check(!p.Buy(story,shop,guns[10],10,"magazine",0)&&!p.Buy(story,shop,guns[0],0,"swing",0)&&!p.Buy(story,shop,guns[0],0,"?",0),"a line of another weapon");
    for(int g=0;g<11;g++)foreach(string part in Shop.Lines(guns[g])){
        Pay(p,20000);var before=p.Tuned(shop,guns[g],g);int power=before.power;double rate=before.cooldown,mag=before.magazine,reload=before.reload,kick=before.kick;
        for(int i=p.Level(g,part);i<3;i++){Check(p.Buy(story,shop,guns[g],g,part,i),"buy "+part);var now=p.Tuned(shop,guns[g],g);Check(part=="power"?now.power>power:part=="reload"?now.reload<reload:part=="magazine"?now.magazine>mag&&now.magazine%guns[g].Rounds==0:part=="recoil"?now.kick<kick&&now.cooldown==guns[g].cooldown:now.cooldown<rate,"no change of "+part+" "+guns[g].title);power=now.power;reload=now.reload;mag=now.magazine;rate=now.cooldown;kick=now.kick;}
        Check(p.Price(shop,g,part)==-1&&!p.Buy(story,shop,guns[g],g,part,3),"a fourth level");
    }
    Check(guns[0].magazine==17&&guns[0].reload==1&&Emitter.Defaults()[0].cooldown==36,"the weapons of a duel have changed");
    var best=new Emitter[11];for(int g=0;g<11;g++)best[g]=p.Tuned(shop,guns[g],g);Check(best.All(b=>b.cooldown>=6&&b.reload>.5&&b.recover>.5),"limits");
    // In a game: a shorter reload, a bigger magazine, a quicker hand.
    var m=new Mission(Q("1-4"),best,n,null,1,null,0);Check(m.Ammo==best[0].magazine&&m.ReloadTicks<120*1.6,"magazine in a game");m.Fire(null);m.Reload();for(int i=0;i<m.ReloadTicks;i++){m.hp=100;m.Update(1/120.0);}Check(m.Ammo==best[0].magazine,"reload in a game");
    var s=new Mission(Q("1-1"),best,n,null,1,null,10);int swings=0;for(int i=0;i<120*10;i++){if(s.Fire(null))swings++;s.hp=100;s.Update(1/120.0);}var o=New("1-1",1,null,10);int old=0;for(int i=0;i<120*10;i++){if(o.Fire(null))old++;o.hp=100;o.Update(1/120.0);}Check(swings>old+2,"a quicker hand "+old+" "+swings);
    // Paints: earned, kept for each weapon, no other numbers.
    p=Fresh();p.guns.Add("LK-W01");p.guns.Add("LK-W02");p.kills=60;Pay(p,149);Check(p.Skin(shop,0)=="field"&&!p.Wear(story,shop,0,"sand")&&!p.Buy(story,shop,0,"sand"),"a closed paint");Pay(p,1);Check(p.Buy(story,shop,0,"sand")&&!p.Buy(story,shop,0,"sand")&&p.Coins==0&&!p.Wear(story,shop,1,"sand")&&p.Wear(story,shop,0,"sand")&&p.Skin(shop,0)=="sand"&&p.Skin(shop,1)=="field"&&!p.Wear(story,shop,9,"sand")&&!p.Wear(story,shop,0,"none"),"paint");
    p=js.Deserialize<Progress>(js.Serialize(p));Check(p.Skin(shop,0)=="sand","paint after a restart");
    // Gloves: bare from the beginning, olive for coins once, black for the whole third chapter; the choice is kept and joined.
    p=Fresh();Check(shop.gloves.Length==3&&p.Glove(shop)==0&&p.Earned(shop.gloves[0])&&!p.Earned(shop.gloves[1])&&!p.Earned(shop.gloves[2]),"gloves at the beginning");
    int price=shop.gloves[1].cost;Pay(p,price-1);Check(!p.Buy(shop,"olive")&&!p.PutOn(shop,"olive")&&!p.Buy(shop,"black")&&!p.Buy(shop,"none")&&p.Coins==price-1,"gloves without coins");
    Pay(p,1);Check(p.Buy(shop,"olive")&&p.Coins==0&&!p.Buy(shop,"olive")&&p.PutOn(shop,"olive")&&p.Glove(shop)==1,"gloves for coins");
    p=js.Deserialize<Progress>(js.Serialize(p));Check(p.Sound&&p.Glove(shop)==1,"gloves after a restart");
    var other=Fresh();other.xp=9000;Check(Progress.Merge(other,js.Deserialize<Progress>(js.Serialize(p))).Glove(shop)==1,"gloves of two saves");
    for(int i=1;i<=5;i++){Check(!p.PutOn(shop,"black"),"black gloves too early");p.medals.Add(new Medal{id="3-"+i,stars=1});}Check(p.PutOn(shop,"black")&&p.Glove(shop)==2,"black gloves");
    p.glove="unknown";Check(p.Glove(shop)==0,"unknown gloves");var bare=js.Deserialize<Progress>("{\"version\":4,\"xp\":5,\"medals\":[]}");Check(bare.Sound&&bare.Glove(shop)==0,"a save without gloves");
 }
 static void Save(){
    Func<string,Progress> read=x=>js.Deserialize<Progress>(x);Func<Progress,string> write=x=>js.Serialize(x);
    string path=Path.Combine(Path.GetTempPath(),"lk-progress-"+System.Diagnostics.Process.GetCurrentProcess().Id+".json");
    Action clean=()=>{foreach(string f in new[]{path,path+".bak",path+".new",path+".v1",path+".v2",path+".v3"})File.Delete(f);};
    Func<Progress> load=()=>{var x=Progress.Load(path,read);x.Settle(story,shop);return x;};
    clean();var p=load();Check(p.version==Progress.Version&&p.xp==0&&p.Rank==1&&p.Open(story.quests,0)&&!p.Open(story.quests,1)&&p.Arsenal(story,11)==1,"first run");
    // Versions 1 and 2: weapons of the won missions stay although the experience is below the thresholds.
    foreach(int v in new[]{1,2}){
        clean();string medals=string.Join(",",story.quests.Take(4).Select(q=>"{\"id\":\""+q.id+"\",\"stars\":2,\"best\":700,\"plays\":3}"));
        File.WriteAllText(path,"{\"version\":"+v+",\"xp\":50"+(v==2?",\"gun\":\"LK-W03\"":"")+",\"medals\":["+medals+"]}");p=load();
        Check(p.version==Progress.Version&&p.xp==50&&p.Arsenal(story,11)==5&&Enumerable.Range(0,4).All(g=>p.Has(story,g))&&p.Of("1-2").best==700&&p.AllStars==8&&p.Chosen(story)==(v==2?2:Emitter.Swatter),"version "+v);
        Check(p.firsts.Count==4&&p.Save(path,write),"no second bonus of a first victory");p=load();Check(p.Arsenal(story,11)==5&&p.Coins==50,"after moving over");
    }
    clean();File.WriteAllText(path,"{\"version\":2,\"xp\":"+shop.gates[2].xp+",\"medals\":[{\"id\":\"2-5\",\"stars\":1,\"best\":1,\"plays\":1}]}");p=load();Check(p.Arsenal(story,11)==5&&p.Has(story,9)&&p.Has(story,2)&&!p.Has(story,3),"old rights and thresholds together");
    // Broken files.
    p.xp=1000;Check(p.Save(path,write)&&p.Save(path,write),"save");
    foreach(string bad in new[]{"","{","{\"version\":3,\"xp\":-5}","{\"version\":3,\"xp\":10,\"spent\":90}"}){File.WriteAllText(path,bad);p=load();Check(p.xp==1000,"the copy after "+bad);}
    Check(p.Save(path,write),"save after a broken file");File.WriteAllText(path,"{");p=load();Check(p.xp==1000,"the copy was replaced by the broken file");
    File.Delete(path);File.WriteAllText(path+".new",write(p));File.WriteAllText(path+".bak","?");p=load();Check(p.xp==1000,"a save cut in the middle");
    // A file of a newer version is read, not overwritten.
    clean();string future="{\"version\":9,\"xp\":777,\"medals\":[],\"more\":1}";File.WriteAllText(path,future);p=load();Check(p.xp==777&&p.frozen&&!p.Save(path,write)&&File.ReadAllText(path)==future&&!File.Exists(path+".bak"),"a newer file was touched");
    clean();p=Fresh();p.xp=119;Check(p.Rank==1,"rank 1");p.xp=120;Check(p.Rank==2,"rank 2");p.xp=300;Check(p.Rank==3,"rank 3");
 }
 static void Falls(){
    var floor=new Surface(Place.Floor,new[]{0,-1.5,0},new[]{3.0,0,0},new[]{0,0,3.0});var table=new Surface(Place.Table,new[]{0,-.7,1.5},new[]{.5,0,0},new[]{0,0,.4});var wall=new Surface(Place.Wall,new[]{1.2,0,0},new[]{0,0,3.0},new[]{0,2.0,0});
    foreach(int fps in new[]{30,60,120}){
        var b=new Body{z=1.5,vy=.5};while(!b.Over)b.Step(1.0/fps,.04,new List<Surface>{floor,table});Check(b.rests&&Math.Abs(b.y+.66)<.02&&b.bounces<=4,"on the table "+b.y);
        b=new Body{z=.2,vx=.4};while(!b.Over)b.Step(1.0/fps,.04,new List<Surface>{floor,table});Check(b.rests&&Math.Abs(b.y+1.46)<.02,"on the floor "+b.y);
        b=new Body{vx=3};while(!b.Over){b.Step(1.0/fps,.04,new List<Surface>{floor,wall});Check(b.x<1.2,"through the wall");}
        b=new Body{};while(!b.Over)b.Step(1.0/fps,.04,null);Check(!b.landed&&b.age<Body.Life,"without a floor it fades early");
    }
 }
 static void Levels(){
    var q=Q("2-2");var e=q.With(n.grades[0]);var h=q.With(n.grades[2]);
    Check(e.waves.Sum()<q.waves.Sum()&&h.waves.Sum()>q.waves.Sum()&&e.level.speed<q.level.speed&&h.level.attackSeconds<q.level.attackSeconds&&e.level.bite==3&&q.level.bite==5&&h.level.bite==7&&q.waves.Sum()==33,"grades");
    foreach(var x in story.quests)foreach(var g in n.grades){var m=New(x.id,1,g);Check(m.Total>0&&m.Now.bite>=1&&(x.goal!="hunt"||m.Total==g.Count(x.level.flies)),"goal of "+x.id);}
    var free=new Match(true,Emitter.Defaults(),n,1,n.grades[2]);Check(free.Now.flies==7&&free.kits==0,"levels at the hard grade");
 }
 // The way of a player through the campaign. These are bots: numbers for tuning, not opinions of people.
 static void Tune(){
    foreach(var g in n.grades){
        foreach(var b in new[]{new{n="new",aim=.35,pause=.95},new{n="average",aim=.55,pause=.62},new{n="good",aim=.75,pause=.45}}){
            string line=g.id+" "+b.n+":";var p=Fresh();double time=0,first=-1;int lost=0;
            foreach(var q in story.quests){
                int tries=0,harm=0;double spent=0;
                while(tries<12){
                    int gun=p.Chosen(story);for(int k=4;k>=0;k--)if(p.Has(story,k)){gun=k;break;}
                    var m=StoryTest.Play(q,tries*31+7,b.aim,b.pause,null,g,gun);tries++;spent+=m.tick/120.0;harm+=m.bites;p.Add(m,shop);if(first<0&&p.Coins>=shop.Price(0))first=(time+spent)/60;for(int k=0;k<10;k++)if(!p.Has(story,k)&&!p.Buy(story,shop,k))break;if(m.outcome==1)break;lost++;
                }
                time+=spent;line+="  "+q.id+" x"+tries+" "+spent.ToString("F0")+"s b"+harm+" xp"+p.xp+" g"+(p.Arsenal(story,11)-1);
                // The hard grade may stop a beginner with a third of the shots on target; the other two never do.
                if(p.Stars(q.id)==0&&g.id=="hard"&&b.n=="new"){line+="  stopped";break;}
                Check(p.Stars(q.id)>0,"the campaign stops at "+q.id+" "+g.id+" "+b.n);
            }
            Console.WriteLine(line+"  | "+(time/60).ToString("F0")+" min, lost "+lost+", "+(p.xp/(time/60)).ToString("F0")+" xp/min");
            // The swatter carries a player to the first weapon; the pauses between the games come on top of these minutes.
            Console.WriteLine("    the first weapon after "+first.ToString("F1")+" min of fighting, "+(p.Arsenal(story,11)-1)+" weapons at the end");Check(first>0&&first<25,"the first weapon after "+first+" min: "+g.id+" "+b.n);
        }
        // Only the swatter, standing at one place.
        string only=g.id+" swatter:";foreach(var q in story.quests){int wins=0;double t=0;for(int s=1;s<=6;s++){var m=StoryTest.Play(q,s,.9,.3,null,g,Emitter.Swatter);if(m.outcome==1)wins++;t+=m.tick/120.0;}only+=" "+q.id+" "+wins+"/6 "+(t/6).ToString("F0")+"s";if(q.id=="1-1"||g.id=="easy")Check(wins>=4,"the swatter cannot win "+q.id+" at "+g.id+": "+wins);}
        Console.WriteLine(only);
    }
 }
}
