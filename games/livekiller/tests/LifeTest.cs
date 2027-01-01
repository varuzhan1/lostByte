using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Rift;
// Rare flies, the mutant, the modes, and everything that brings a player back: tasks, presents, honours, titles, events, coins, two saves.
class LifeTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("life: "+label);}
 static System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static T Read<T>(string name){return js.Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static Balance n=Read<Balance>("Balance");static Story story=Read<Story>("Story"),modes=Read<Story>("Modes");static Shop shop=Read<Shop>("Shop");static Life life=Read<Life>("Life");
 static Quest Q(string id){return story.quests.Concat(modes.quests).First(q=>q.id==id);}
 static Mission New(string id,int seed=1,Grade g=null,int gun=0){return new Mission(Q(id),Emitter.Arsenal(),n,null,seed,g,gun);}
 static Unit Put(Match m,int mood,double z=1.5,int kind=0){var u=new Unit(kind,m.rules){z=z,age=300,stage=Stage.Patrol,mood=mood,shell=mood==Unit.Armour,aimAt=9999,turnAt=9999};m.units.Add(u);return u;}
 static void Hit(Match m,Unit u){m.cooldown=0;m.recharge=0;m.rounds[m.weapon]=9;m.Fire(u);}
 public static void Run(){Kinds();Mutant();Tricks();Modes();Days();Weeks();Zoo();Money();Saves();Notes();Tune();Console.WriteLine("life: "+checks+" checks");}
 static void Kinds(){
    Check(n.tempers.Length==8&&n.tempers.All(t=>t.warn>=n.reactSeconds)&&n.tempers[Unit.Gold].will==0,"tempers");
    var m=New("3-2");m.units.Clear();var a=Put(m,Unit.Armour);int hp=a.hp;Hit(m,a);Check(a.hp==hp&&!a.shell&&m.hits==1,"the shell takes the first hit");Hit(m,a);Check(a.hp<hp||a.stage==Stage.Down,"the second hit");
    // A medic mends a wounded friend beside it, never more than full, never a boss.
    m=New("1-4");m.units.Clear();var doc=Put(m,Unit.Medic,1.5);var ill=Put(m,0,1.9,2);ill.hp=5;for(int i=0;i<120*4&&m.mended==0;i++){m.hp=100;doc.x=doc.y=0;doc.z=1.5;doc.stage=Stage.Patrol;ill.x=ill.y=0;ill.z=1.9;m.Update(1/120.0);}
    Check(m.mended==1&&ill.hp==5+n.mendHealth,"a medic helps "+ill.hp);for(int i=0;i<120*30;i++){m.hp=100;m.Update(1/120.0);foreach(var u in m.units)Check(u.hp<=u.full,"more than full");}
    // A ghost: seen for more than half of the time, always in view while it threatens.
    var g=new Unit(0,n){mood=Unit.Ghost,stage=Stage.Patrol};int seen=0;for(g.age=0;g.age<120*52;g.age++){double v=g.Veil;Check(v>=0&&v<=1,"veil");if(v<.05)seen++;g.stage=Stage.Attack;Check(g.Veil==0,"a hidden attack");g.stage=Stage.Warn;Check(g.Veil==0,"a hidden warning");g.stage=Stage.Patrol;}
    Check(seen>120*52*.55&&seen<120*52*.75,"a ghost in view "+seen);g.age=120*4;g.offset=0;g.flinch=9;Check(g.Veil==0,"a hit shows it");Check(new Unit(0,n).Veil==0,"the usual fly");
    // A diver bites once, hard, and dies; it counts for the goal and not for the experience.
    m=New("3-4");m.units.Clear();var d=Put(m,Unit.Diver,.6);d.stage=Stage.Attack;d.since=300;d.seen=120;d.seenAt=m.tick;int cleared=m.cleared;for(int i=0;i<60;i++)m.Update(1/120.0);
    Check(m.bites==1&&m.lastHarm==12&&m.burst==1&&m.kills==0&&m.cleared==cleared+1&&!m.units.Contains(d),"a diver "+m.bites+" "+m.lastHarm+" "+m.burst);
    // Gold never attacks. Every rare kind comes in its mission.
    m=New("3-1",3);var met=new HashSet<int>();for(int i=0;i<120*240;i++){m.hp=100;m.Update(1/120.0);if(m.resting)m.NextRoom(true);foreach(var u in m.units){met.Add(u.mood);Check(u.mood!=Unit.Gold||u.stage!=Stage.Warn&&u.stage!=Stage.Attack,"gold attacks");}if(m.tick%240==0&&m.units.Count>0){var u=m.units[0];if(u.stage!=Stage.Spawn){u.hp=1;u.shell=false;Hit(m,u);}}if(m.done)break;}
    Check(met.Contains(Unit.Gold)&&met.Contains(Unit.Ghost),"rare kinds "+string.Join(",",met));
    foreach(var q in story.quests.Where(q=>q.chapter<3))Check(q.level.special==0,"old missions are the same");
    // No two flies move together.
    m=New("2-2",5);for(int i=0;i<120*6;i++){m.hp=100;m.Update(1/120.0);}var fly=m.units.Where(u=>u.stage==Stage.Patrol).ToArray();for(int i=0;i<fly.Length;i++)for(int k=0;k<i;k++)Check(Math.Abs(fly[i].wx-fly[k].wx)+Math.Abs(fly[i].wz-fly[k].wz)>1e-6||fly[i].wx==0,"a formation");
 }
 static void Mutant(){
    var q=Q("3-5");int series=0;bool hidden=false;
    for(int seed=1;seed<=6;seed++){var m=New("3-5",seed);int last=-9999;bool was=false;m.boss.hp=q.bossHealth/4;m.phase=2;
        for(int i=0;i<120*60&&!m.done;i++){m.hp=100;m.Update(1/120.0);bool now=m.boss.stage==Stage.Warn||m.boss.stage==Stage.Attack;if(now&&!was){if(m.tick-last<120*3.5)series++;}if(was&&!now)last=m.tick;was=now;hidden|=m.boss.Veil>.9;Check(!now||m.boss.Veil==0,"a hidden attack of the mutant");foreach(var u in m.units.ToArray())if(u!=m.boss&&u.stage!=Stage.Spawn){u.shell=false;u.hp=1;Hit(m,u);}}}
    Check(series>6&&hidden,"series and hiding "+series);
 }
 // Every boss has its own attack, each of them has an answer.
 static Mission Until(string id,int act,Predicate<Mission> stop,int seed=1){
    var m=New(id,seed);m.weapon=0;for(int i=0;i<120*90&&!((act<0||m.act==act)&&stop(m));i++){m.hp=100;foreach(var u in m.units.ToArray())if(u.kind<Mission.Nest)m.units.Remove(u);m.Update(1/120.0);}
    Check(stop(m)&&(act<0||m.act==act)&&!m.done,"no trick "+act+" in "+id);return m;
 }
 static void Tricks(){
    // The call: left alone it brings flies, a tenth of her health stops it.
    var m=Until("1-5",Mission.Call,x=>true);Check(m.calls==1,"calls "+m.calls);int before=m.Left;while(m.act==Mission.Call)m.Update(1/120.0);Check(m.Left>before&&m.stopped==0,"nobody has come");
    m=Until("1-5",Mission.Call,x=>x.boss.open);before=m.Left;Hit(m,m.boss);m.Update(1/60.0);Check(m.stopped==1&&m.act==Mission.Plain&&m.Left==before,"the call goes on "+m.stopped);
    // The flank: the look of the player is forward, the attack comes from behind with a longer warning.
    int back=0;for(int seed=1;seed<=5;seed++){m=Until("2-5",Mission.Flank,x=>true,seed);double near=9;while(m.act==Mission.Flank){m.Update(1/120.0);near=Math.Min(near,Math.Sqrt(m.boss.x*m.boss.x+m.boss.z*m.boss.z));}Check(near>.35,"through the head "+near);if(m.boss.z<0)back++;Check(m.boss.blindSide&&!m.boss.open,"no warning from behind");}
    Check(back>=4,"in front of the player "+back);
    // The spit: a player who stands still is hit once, a shot knocks it down, a step aside avoids it.
    m=Until("3-5",-1,x=>x.spits.Count>0);m.hp=100;int bites=m.bites;while(m.spits.Count>0)m.Update(1/120.0);Check(m.bites==bites+1&&m.hp<100,"the spit does nothing");
    m=Until("3-5",-1,x=>x.spits.Count>0);bites=m.bites;var s=m.spits[0];double n1=Math.Sqrt(s.x*s.x+s.y*s.y+s.z*s.z);m.cooldown=0;m.rounds[0]=9;m.Point(0,0,0,-s.x/n1,-s.y/n1,-s.z/n1);m.Fire(null);Check(m.parries==0&&m.spits.Count==1,"a shot backwards");
    int hits=m.hits;m.cooldown=0;m.Point(0,0,0,s.x/n1,s.y/n1,s.z/n1);Check(m.Fire(null)&&m.parries==1&&m.spits.Count==0&&m.hits==hits+1&&m.combo>0,"the spit is not knocked down");
    m=Until("3-5",-1,x=>x.spits.Count>0);bites=m.bites;s=m.spits[0];m.Stand(s.vz>0?-.4*Math.Sign(-s.vx+.001):.4,0,0,.5);for(int i=0;i<120*2&&m.spits.Contains(s);i++)m.Update(1/120.0);Check(m.bites==bites,"no way to avoid it");
    // The swatter reaches it at arm's length.
    m=Until("3-5",-1,x=>x.spits.Count>0);s=m.spits[0];double far;do{m.Update(1/120.0);far=Math.Sqrt(s.x*s.x+s.y*s.y+s.z*s.z);}while(far>1.1);double fx=s.x/far,fy=s.y/far,fz=s.z/far,h=Math.Sqrt(fx*fx+fz*fz);
    m.Face(fz/h,0,-fx/h,-fx*fy/h,h,-fz*fy/h,fx,fy,fz);m.weapon=Emitter.Swatter;m.cooldown=0;Check(m.Fire(null),"no swing");for(int i=0;i<40;i++)m.Update(1/120.0);Check(m.parries==1&&!m.spits.Contains(s)&&m.combo>0,"the swatter misses the spit");
    // A pause and the end leave nothing in the air.
    m=Until("3-5",-1,x=>x.spits.Count>0);m.Settle();Check(m.spits.Count==0,"after a pause");
 }
 static void Modes(){
    Check(modes.quests.Length==5&&modes.quests.All(q=>q.mode==q.id&&q.after!=null&&q.ru!=""&&story.quests.Any(s=>s.id==q.after)),"modes");
    foreach(var q in modes.quests)for(int seed=1;seed<=3;seed++)foreach(var g in n.grades){
        var m=StoryTest.Play(q,seed,.8,.4,x=>{int c=x.units.Count(u=>u.kind<Mission.Nest);Check(c<=Math.Max(x.Now.active,1)+1&&c<=8,"crowd in "+q.id+" "+c);Check(x.hp>=0&&x.hp<=100&&x.Left>=0,"numbers of "+q.id);},g);
        Check(m.done,"no end of "+q.id+" seed "+seed+" "+g.id+" wave "+m.wave+" hp "+m.hp+" bites "+m.bites+" kits "+m.kits);if(m.Endless)Check(m.outcome==-1&&m.wave>0&&m.GoalXp==0,"an endless game");
        var idle=New(q.id,seed,g);while(!idle.done&&idle.tick<120*900)idle.Update(1/60.0);Check(idle.outcome==-1,"idle in "+q.id);
    }
    var one=New("onelife",1,n.grades[0]);Check(one.kits==0,"one life has no medkits");one.Pack(1);Check(one.kits==0,"brought along");while(one.bites==0&&one.tick<120*300)one.Update(1/120.0);Check(one.done&&one.hp==0,"one bite");
    var hunt=New("bosshunt");hunt.weapon=0;while(!hunt.done){hunt.hp=100;hunt.Update(1/60.0);}Check(hunt.outcome==-1&&Math.Abs(hunt.tick-120*120)<3&&hunt.SecondsLeft==0,"the limit");
    // The cake: on a real table, else on a stand; it is eaten only by a fly that sits on it.
    var c1=New("defend",2);Check(c1.cake.stand>.5&&Math.Abs(c1.cake.y+1.65-.72)<.01,"on a stand");
    var table=new Surface(Place.Table,new[]{0,-.8,1.0},new[]{.5,0,0},new[]{0,0,.3});var floor=new Surface(Place.Floor,new[]{0,-1.6,0},new[]{3.0,0,0},new[]{0,0,3.0});
    c1.Refit(new List<Surface>{floor,table});Check(c1.cake.stand==0&&Math.Abs(c1.cake.y+.8)<.01&&c1.cake.sure,"on the table");double x0=c1.cake.x;c1.Learn(new List<Surface>{floor});Check(c1.cake.x==x0,"the cake walks");
    int hp=c1.cake.hp;bool ate=false;for(int i=0;i<120*90&&!c1.done;i++){c1.hp=100;int had=c1.cake.hp;c1.Update(1/120.0);if(c1.cake.hp<had){ate=true;Check(c1.units.Any(u=>u.eats&&u.stage==Stage.Rest),"it melts");}Check(c1.units.Count(u=>u.eats)<=3,"too many at the cake");}
    Check(ate&&c1.cake.hp<hp,"nobody eats");
    // Growth has borders.
    var l=Q("survival").level;Check(l.Grow(1).speed==l.speed&&l.Grow(500).active==7&&l.Grow(500).attackers==3&&l.Grow(500).attackSeconds>=2&&l.Grow(500).special<=.45,"growth");
    var sv=New("survival",4);int giants=0;while(sv.wave<11){sv.hp=100;foreach(var u in sv.units.ToArray())if(u.stage!=Stage.Spawn){if(u.kind==4)giants++;u.shell=false;u.hp=1;Hit(sv,u);}sv.Update(1/120.0);}Check(giants==2,"giants "+giants);
 }
 // Every day a simple, a medium and a hard task; two trials of a week, the same all week, paid once; a clock that is put back gives nothing.
 static Progress Old(){var p=Fresh();foreach(var q in story.quests)p.medals.Add(new Medal{id=q.id,stars=1});return p;}
 static void Weeks(){
    for(int i=0;i<200;i++)foreach(var p in new[]{Fresh(),Old()}){p.Dawn(day0.AddDays(i));Check(p.duties.Select(d=>life.Find(d.id).tier).OrderBy(t=>t).SequenceEqual(new[]{1,2,3}),"one of each "+i);}
    var monday=new DateTime(2027,1,4);Check(Life.Week(monday)==Life.Week(monday.AddDays(6.9))&&Life.Week(monday.AddMinutes(-1))==Life.Week(monday)-1&&monday.DayOfWeek==DayOfWeek.Monday,"weeks begin on Monday");
    var seen=new HashSet<string>();
    for(int w=0;w<40;w++){
        var p=Old();p.Dawn(monday.AddDays(7*w));Check(p.trials.Count==2&&p.trials.Count(d=>life.Find(d.id).boss)==1,"two trials "+w);foreach(var d in p.trials)seen.Add(d.id);
        string was=string.Join(",",p.trials.Select(d=>d.id));p.Dawn(monday.AddDays(7*w+5));Check(was==string.Join(",",p.trials.Select(d=>d.id)),"another trial in the week");
        var f=Fresh();f.Dawn(monday.AddDays(7*w));Check(f.trials.Count==2&&f.trials.All(d=>life.Find(d.id).after==null),"a trial that a beginner cannot do");
    }
    Check(seen.Count==life.trials.Length,"trials that never come "+seen.Count);
    // Paid once, over a restart; the clock goes back a week and forward again.
    var a=Old();a.Dawn(monday);a.trials.Clear();a.trials.Add(new Duty{id="w-nokit"});for(int i=0;i<3;i++){var g=a.Add(Won("1-1",30+i),shop,monday);Check(g.trials.Count==0,"too early");}
    a=js.Deserialize<Progress>(js.Serialize(a));a.Settle(story,shop,life);int had=a.Coins;var last=a.Add(Won("1-1",40),shop,monday);Check(last.trials.Count==1&&a.trials[0].paid&&a.Coins==had+last.coins+last.honours.Sum(h=>h.coins)&&last.coins>=80,"a trial is paid");
    Check(a.Add(Won("1-1",41),shop,monday).trials.Count==0,"paid twice");Check(!a.Dawn(monday.AddDays(-7))&&a.trials[0].paid,"a clock put back");Check(a.Dawn(monday.AddDays(7))&&!a.trials.Any(d=>d.paid),"the next week");
    // An old save has no trials at all; two saves are joined without a loss.
    var o=js.Deserialize<Progress>("{\"version\":5,\"xp\":500,\"kills\":77,\"tally\":[{\"id\":\"nests\",\"n\":9}]}");Check(o.Sound,"an old save");o.Settle(story,shop,life);o.Dawn(monday);Check(o.kills==77&&o.trials.Count==2&&o.Count("nests")==9&&!o.Met("fly"),"an old save");
    var x=Old();var y=Old();x.Dawn(monday);y.Dawn(monday);y.trials[0].paid=true;y.trials[1].have=1;x=Progress.Merge(x,y);Check(x.trials[0].paid&&x.trials[1].have==1,"two saves of one week");
    // The boss of the week comes in its mode, and can be defeated in time.
    foreach(int breed in new[]{0,Match.Mother,Match.Parasite}){
        var p=Old();p.trials.Clear();p.trials.Add(new Duty{id=breed==0?"w-queen":breed==Match.Mother?"w-mother":"w-parasite"});var plain=Q("bosshunt");var q=p.Special(plain);
        Check(plain.champion==0&&plain.goal=="boss"&&(breed==0?q==plain:q!=plain&&q.champion==breed&&q.mode=="bosshunt")&&p.Special(Q("survival"))==Q("survival"),"the copy of the mode");
        var m=new Mission(q,Emitter.Arsenal(),n,null,5,null,0);int guard=0;while(!m.done&&guard++<120*240){m.hp=100;foreach(var u in m.units.ToArray())if(u.stage!=Stage.Spawn&&guard%60==0){u.open=true;u.shell=false;if(!u.Chief&&u.kind<4)u.hp=1;Hit(m,u);if(m.done)break;}m.Update(1/120.0);}
        Check(m.outcome==1&&m.bossKills==1&&(breed==0||m.byBreed[breed]==1),"the boss of the week "+breed+" "+m.outcome+" "+m.bossKills);
        var got=p.Add(m,shop,monday);Check(got.trials.Count==1,"the trial of the boss");if(breed>0)Check(p.Count("foe:"+m.Kin(breed).id)==1,"the card of the boss");
    }
 }
 // The bestiary, new species, mutations, bonuses, honours.
 static void Zoo(){
    var zoo=Read<Bestiary>("Bestiary");Check(zoo.cards.Length==16&&zoo.cards.Select(c=>c.id).Distinct().Count()==16,"cards");
    foreach(var c in zoo.cards){Check(c.danger>=1&&c.danger<=5&&c.learn.Length==2&&c.learn[0]<c.learn[1]&&new[]{c.en,c.ru,c.wayEn,c.wayRu,c.biteEn,c.biteRu,c.weakEn,c.weakRu,c.tipEn,c.tipRu}.All(t=>!string.IsNullOrEmpty(t)&&t.Length<=110),"a card "+c.id);
        if(c.breed>0){var k=New("1-1").Kin(c.breed);Check(k.id==c.id&&k.danger==c.danger&&k.ru==c.ru,"a card and its species "+c.id);}}
    for(int i=1;i<13;i++)Check(zoo.cards.Any(c=>c.breed==i),"a species without a card "+i);
    var p=Fresh();var spider=zoo.cards.First(c=>c.id=="spider");Check(p.Studied(spider)==0,"unknown");
    var m=Won("3-3",50);m.met[Match.Spider]=true;var got=p.Add(m,shop,day0);Check(p.Studied(spider)==1&&got.found.SequenceEqual(new[]{"spider"})&&got.bill.finds==5,"met for the first time");
    m=Won("3-3",51);m.met[Match.Spider]=true;m.byBreed[Match.Spider]=6;got=p.Add(m,shop,day0);Check(p.Studied(spider)==2&&got.found.Count==0&&got.bill.finds==0,"never paid twice");
    m=Won("1-1",52);m.byBreed[Match.Spider]=14;p.Add(m,shop,day0);Check(p.Studied(spider)==3&&p.Met("fly")&&p.Count("foe:spider")==20,"everything is known");
    m=Won("1-5",53);p.Add(m,shop,day0);Check(p.Met("queen")&&!p.Met("titan")&&p.Count("foe:queen")==1,"the Queen");
    // Mutations: a limit for one game, all five make a collector, once.
    m=Won("1-1",54);for(int i=1;i<6;i++)m.byTwist[i]=3;m.twistCoins=60;got=p.Add(m,shop,day0);Check(got.bill.twists==shop.economy.twistMost&&p.Count("types")==5&&got.honours.Any(h=>h.id=="types5"),"mutations");m=Won("1-1",55);m.byTwist[1]=1;Check(!p.Add(m,shop,day0).honours.Any(h=>h.id=="types5"),"an honour twice");
    // A clean room: its bonus, its facts.
    var sick=New("infection",3);sick.outcome=1;sick.done=true;sick.tick=120*60;var b=Bill.Of(sick,Fresh(),shop.economy,story.quests,1);Check(b.cure==shop.economy.cure&&b.fast==shop.economy.fast,"a quick cleaning");sick.tick=120*200;Check(Bill.Of(sick,Fresh(),shop.economy,story.quests,1).fast==0,"a slow one");
    var f=Progress.Facts(sick);Check(f["cured"]==1&&f["calm"]==1&&f["spotless"]==1&&f["saved"]==0&&f["nokit"]==1,"facts of a cleaning");sick.infection.peak=41;sick.crisis=true;sick.healed=1;f=Progress.Facts(sick);Check(f["calm"]==0&&f["saved"]==1&&f["nokit"]==0,"facts of a hard one");
    foreach(var h in life.honours)Check(!string.IsNullOrEmpty(h.icon)&&!string.IsNullOrEmpty(h.noteEn)&&!string.IsNullOrEmpty(h.noteRu)&&(f.ContainsKey(h.stat)||new[]{"kills","guns","missions","species","types"}.Contains(h.stat)),"honour "+h.id);
    // The norm of a day also holds for the new bonuses: the same room again and again gives less and less.
    var farm=Fresh();int first=0,late=0;for(int i=0;i<30;i++){var r=New("infection",60+i);r.outcome=1;r.done=true;r.tick=120*60;r.byMood[0]=30;r.nestKills=6;r.twistCoins=12;int c=farm.Add(r,shop,day0).bill.Usual;if(i==1)first=c;late=c;}Check(late*3<first&&farm.dayCoins<900,"a farm "+first+" "+late+" "+farm.dayCoins);
 }
 static readonly DateTime day0=new DateTime(2026,12,29,10,0,0);
 static Progress Fresh(){var p=new Progress{version=Progress.Version};p.wallet.phone="test";p.Settle(story,shop,life);return p;}
 static Mission Won(string id,int seed=3){var m=New(id,seed);while(!m.done){if(m.resting)m.NextRoom(true);m.hp=100;foreach(var u in m.units.ToArray())if(u.stage!=Stage.Spawn){u.open=true;u.shell=false;u.hp=1;Hit(m,u);if(m.done||m.resting)break;}m.Update(1/120.0);}return m;}
 static void Days(){
    Check(life.duties.Select(d=>d.id).Distinct().Count()==life.duties.Length&&life.duties.All(d=>d.gun||Progress.Facts(New("1-1")).ContainsKey(d.stat)),"names of the tasks");
    // Every day three different tasks; a beginner never gets one that cannot be done.
    var seen=new HashSet<string>();
    for(int i=0;i<200;i++){var p=Fresh();Check(p.Dawn(day0.AddDays(i))&&p.duties.Count==3&&p.duties.Select(d=>d.id).Distinct().Count()==3,"three tasks "+i);foreach(var d in p.duties){var e=life.Find(d.id);seen.Add(d.id);Check(e.after==null&&(d.gun==null||d.gun=="LK-W00"),"impossible task "+d.id);}}
    var old=Fresh();foreach(var q in story.quests)old.medals.Add(new Medal{id=q.id,stars=1});old.xp=9000;for(int i=0;i<10;i++)old.guns.Add(Story.Id(i));for(int i=0;i<200;i++){old.Dawn(day0.AddDays(i));foreach(var d in old.duties){seen.Add(d.id);Check(d.gun==null||old.Has(story,Story.Gun(d.gun)),"a closed weapon");}}Check(seen.Count==life.duties.Count(d=>!d.duel),"tasks that never come");
    var a=Fresh();a.Dawn(day0);string three=string.Join(",",a.duties.Select(d=>d.id));Check(!a.Dawn(day0.AddHours(5))&&!a.Dawn(day0.AddDays(-3))&&three==string.Join(",",a.duties.Select(d=>d.id)),"the same day and a clock put back");
    // A task is paid once, by one game or by several, and survives a restart.
    a=Fresh();a.Dawn(day0);a.duties.Clear();a.duties.Add(new Duty{id="wins"});a.duties.Add(new Duty{id="kills"});a.duties.Add(new Duty{id="nests"});
    var g1=a.Add(Won("1-1",3),shop,day0);Check(!a.duties[0].paid&&a.duties[0].have==1,"half of a task");a=js.Deserialize<Progress>(js.Serialize(a));a.Settle(story,shop,life);
    int coins=a.Coins;var m2=Won("1-1",4);var g2=a.Add(m2,shop,day0);Check(a.duties[0].paid&&g2.duties.Any(d=>d.id=="wins")&&g2.coins==g2.bill.Total+g2.duties.Concat(g2.trials).Sum(d=>life.Find(d.id).coins)&&a.Coins==coins+g2.coins+g2.honours.Sum(o=>o.coins),"the task is paid");coins=a.Coins;Check(!a.Add(m2,shop,day0).fresh&&a.Coins==coins,"the same game");a.Add(Won("1-1",5),shop,day0);Check(a.duties[0].have==2,"more than needed");
    Check(a.duties[1].have>=12,"flies of three games "+a.duties[1].have);
    for(int s=20;a.duties[1].have<28;s++)a.Add(Won("1-1",s),shop,day0);Check(!a.allPaid,"too early");
    coins=a.Coins;var g3=a.Add(Won("1-2",5),shop,day0);Check(a.duties.All(d=>d.paid)&&g3.all&&a.allPaid&&a.Coins==coins+g3.coins+g3.honours.Sum(o=>o.coins)&&g3.coins==g3.bill.Total+g3.duties.Concat(g3.trials).Sum(d=>life.Find(d.id).coins)+shop.economy.allDuties,"all three tasks "+string.Join(",",a.duties.Select(d=>d.id+d.have))+" "+g3.coins+" "+g3.bill.Total+" "+(a.Coins-coins));Check(!a.Add(Won("1-2",6),shop,day0).all,"all three tasks twice");
    // Presents: one a day, a missed day breaks nothing, a clock put back gives nothing, a whole week opens a paint.
    var p7=Fresh();Check(p7.CanGift(day0),"first present");for(int i=0;i<7;i++){var now=day0.AddDays(i*3);var gift=p7.Next();Check(p7.Gift(now,shop)==gift&&p7.Gift(now.AddHours(3),shop)==null&&p7.Gift(now.AddDays(-1),shop)==null,"present "+i);}
    Check(p7.giftStep==7&&p7.Coins==180&&p7.pack==3&&p7.tickets==0,"a week "+p7.Coins);p7.pack=3;
    var kit=New("1-1",1,n.grades[2]);p7.Equip(kit);Check(kit.kits==0&&kit.bag==3&&kit.Aid==3&&p7.pack==3,"nothing is paid at the door");kit=New("onelife");p7.Equip(kit);Check(p7.pack==3&&kit.bag==0,"no medkit for one life");kit=New("1-1");kit.kits=3;p7.Equip(kit);Check(p7.pack==3,"a full stock");
    var raw=Emitter.Arsenal();p7=Fresh();p7.tickets=1;Check(p7.Buy(story,shop,raw[10],10,"swing",0)&&p7.tickets==0&&p7.Coins==0&&!p7.Buy(story,shop,raw[10],10,"swing",1),"a free improvement");
    // Honours and titles.
    var h=Fresh();h.kills=99;var got=h.Add(Won("1-1",6),shop,day0);Check(got.honours.Any(o=>o.id=="k100")&&got.honours.Any(o=>o.id=="first")&&!h.Add(Won("1-1",7),shop,day0).honours.Any(o=>o.id=="k100"),"honours once");
    h=Fresh();Check(life.titles.Length==6&&h.Career()==0,"novice");h.xp=300;Check(h.Career()==0,"a hunter without flies");h.kills=60;Check(h.Career()==1,"hunter");h.xp=99999;h.kills=99999;Check(h.Career()==1,"a legend without bosses");h.tally.Add(new Tally{id="bosses",n=20});Check(h.Career()==5,"legend");
    // Events.
    Check(life.Today(new DateTime(2027,3,3)).gold>0&&life.Today(new DateTime(2027,3,1))==null&&life.Today(new DateTime(2027,3,6)).coins==1.5,"days of the week");
    Check(life.Today(new DateTime(2026,12,28)).id=="winter"&&life.Today(new DateTime(2027,1,4)).id=="winter"&&life.Today(new DateTime(2027,1,11))==null,"a season over the new year");
    var we=Fresh();var pay=we.Add(Won("1-1",8),shop,new DateTime(2027,3,6));Check(pay.bill.factor==1.5&&pay.bill.Usual==Economy.Round(pay.bill.Raw*1.5)&&pay.bill.first==shop.economy.first,"coins of a weekend");
    int golden=0;for(int seed=0;seed<20;seed++){var f=New("1-4",seed);f.fest=new Fest{gold=.5};for(int i=0;i<120*20;i++){f.hp=100;f.Update(1/120.0);}golden+=f.units.Count(u=>u.mood==Unit.Gold);}Check(golden>5,"golden flies of an event");
    // Records of the modes stand apart from the stars of the campaign.
    var r=Fresh();var sv=StoryTest.Play(Q("survival"),1,.6,.6);var inc=r.Add(sv,shop,day0);Check(inc.record&&r.AllStars==0&&r.medals.Count==0&&r.Of("survival",false).waves==sv.wave&&r.Count("survive")==sv.tick/120,"a record of survival");
 }
 static void Money(){
    var e=shop.economy;var p=Fresh();Check(p.Grant(e,"match","run1:double",25,day0)&&!p.Grant(e,"match","run1:double",25,day0)&&p.Coins==25&&!p.Grant(e,"match","",5,day0)&&!p.Grant(e,"match","x",-5,day0)&&!p.Grant(e,"match","y",26,day0)&&!p.Grant(e,"other","z",1,day0),"a video is paid once");p=js.Deserialize<Progress>(js.Serialize(p));p.Settle(story,shop,life);Check(!p.Grant(e,"match","run1:double",25,day0),"after a restart");
    var buy=new Deal{id="1000",product="skin.pack"};Check(p.Settle(buy)&&!p.Settle(buy)&&p.Bought("skin.pack")&&p.deals.Count==1,"a purchase once");Check(!p.Settle(new Deal{id="1000",product="other"})&&!p.Settle((Deal)null),"another product under the same number");
    Check(p.Settle(new Deal{id="1000",product="skin.pack",refunded=true})&&!p.Bought("skin.pack")&&!p.Settle(buy)&&!p.Bought("skin.pack"),"a refund stays");
    var none=new NoShop();bool called=false,yes=true;none.Show("t",ok=>{called=true;yes=ok;});Check(!none.Ready&&called&&!yes,"no video, no reward");
 }
 static void Saves(){
    // Two phones of one player: nothing earned or bought is lost, nothing is doubled, the order does not matter.
    Func<Progress> one=()=>{var p=Fresh();p.xp=1200;p.kills=50;for(int i=1;i<6;i++)p.guns.Add("LK-W0"+i);p.wallet.phone="one";p.wallet.Move(Wallet.Enemy,900,"t",null,null,false,day0,1);p.wallet.Move(Wallet.Weapon,-150,"shop","LK-W01",null,true,day0,1);p.tunes.Add(new Tune{gun="LK-W01",part="power",level=2});p.medals.Add(new Medal{id="1-1",stars=3,best=10});p.deals.Add(new Deal{id="7",product="a"});p.today=5;return p;};
    Func<Progress> two=()=>{var p=Fresh();p.xp=500;p.kills=90;p.guns.Add("LK-W09");p.wallet.phone="two";p.wallet.Move(Wallet.Enemy,500,"t",null,null,false,day0,1);p.wallet.Move(Wallet.Weapon,-150,"shop","LK-W01",null,true,day0,1);p.tunes.Add(new Tune{gun="LK-W01",part="power",level=1});p.tunes.Add(new Tune{gun="LK-W09",part="reload",level=1});p.medals.Add(new Medal{id="1-1",stars=1,best=900});p.deals.Add(new Deal{id="7",product="a",refunded=true});p.giftStep=3;p.pack=2;return p;};
    foreach(var m in new[]{Progress.Merge(one(),two()),Progress.Merge(two(),one())}){Check(m.xp==1200&&m.kills==90&&m.guns.Contains("LK-W09")&&m.guns.Contains("LK-W05")&&m.Level(0,"power")==2&&m.Level(8,"reload")==1&&m.Stars("1-1")==3&&m.Of("1-1").best==900&&m.deals.Count==1&&!m.Bought("a")&&m.Coins==1250&&m.wallet.Purchases().Count==2&&m.pack==2&&m.guns.Distinct().Count()==m.guns.Count,"two saves");}
    Func<Progress,Progress> copy=x=>{var c=js.Deserialize<Progress>(js.Serialize(x));Check(c.Sound,"a copy");return c;};var alone=one();var same=Progress.Merge(copy(alone),copy(alone));alone.wallet.Join(copy(alone).wallet);Check(js.Serialize(same)==js.Serialize(alone)&&same.Coins==one().Coins,"a save with itself");
    // From version 3: everything stays, the old file stays beside the new one for a way back.
    string path=Path.Combine(Path.GetTempPath(),"lk-life-"+System.Diagnostics.Process.GetCurrentProcess().Id+".json");Action clean=()=>{foreach(string f in Directory.GetFiles(Path.GetTempPath(),Path.GetFileName(path)+"*"))File.Delete(f);};clean();
    string v3="{\"version\":3,\"xp\":1100,\"spent\":300,\"kills\":120,\"sick\":4,\"hard\":1,\"gun\":\"LK-W02\",\"guns\":[\"LK-W01\",\"LK-W02\",\"LK-W03\",\"LK-W04\",\"LK-W05\"],\"medals\":[{\"id\":\"1-1\",\"stars\":2,\"best\":5,\"plays\":1}],\"tunes\":[{\"gun\":\"LK-W01\",\"part\":\"recoil\",\"level\":2}],\"looks\":[{\"gun\":\"LK-W01\",\"skin\":\"sand\"}]}";
    File.WriteAllText(path,v3);var o=Progress.Load(path,x=>js.Deserialize<Progress>(x));o.Settle(story,shop,life);
    Check(o.version==Progress.Version&&o.xp==1100&&o.kills==120&&o.Arsenal(story,11)==6&&o.Level(0,"recoil")==2&&o.Skin(shop,0)=="sand"&&o.honours.Contains("k100")&&o.Owns(shop.Paint("sand"),0)&&o.Owns(shop.Paint("sand"),5)&&!o.Owns(shop.Paint("moss"),0)&&o.Coins==800+life.honours.Where(h=>o.honours.Contains(h.id)).Sum(h=>h.coins)&&o.duties.Count==0,"from version 3");
    Check(o.Save(path,x=>js.Serialize(x))&&File.ReadAllText(path+".v3")==v3,"the way back");o=Progress.Load(path,x=>js.Deserialize<Progress>(x));int b=o.Coins;o.Settle(story,shop,life);Check(o.version==Progress.Version&&o.Coins==b,"honours or the moving twice");clean();
 }
 static void Notes(){
    var j=new Journal();Check(!j.Write("game",day0)&&j.notes.Count==0,"without a permission");j.Allow(true);Check(j.Write("game",day0,3,"1-1")&&!j.Write("photo",day0)&&j.notes.Count==1,"only known names");for(int i=0;i<900;i++)j.Write("win",day0);Check(j.notes.Count==Journal.Most&&j.notes.Select(x=>x.id).Distinct().Count()==Journal.Most,"a border");j.Allow(false);Check(j.notes.Count==0,"taken back");
 }
 static void Tune(){
    foreach(var g in n.grades)foreach(var b in new[]{new{n="new",aim=.35,pause=.95},new{n="average",aim=.55,pause=.62},new{n="good",aim=.75,pause=.45}}){
        string line=g.id+" "+b.n+":";foreach(var q in modes.quests){double t=0,w=0;int wins=0,xp=0;for(int s=0;s<10;s++){var m=StoryTest.Play(q,s,b.aim,b.pause,null,g);t+=m.tick/120.0;w+=m.wave;xp+=m.Xp;if(m.outcome==1)wins++;}line+="  "+q.id+" "+(t/10).ToString("F0")+"s wave "+(w/10).ToString("F1")+" won "+wins+"/10 xp "+xp/10;}Console.WriteLine(line);
    }
    string only="swatter:";foreach(var q in modes.quests){double t=0;int wins=0;for(int s=1;s<=6;s++){var m=StoryTest.Play(q,s,.9,.3,null,n.grades[0],Emitter.Swatter);t+=m.tick/120.0;if(m.outcome==1)wins++;}only+=" "+q.id+" "+(t/6).ToString("F0")+"s "+wins+"/6";}Console.WriteLine(only);
 }
}
