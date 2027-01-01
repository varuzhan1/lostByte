using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rift;
// Coins: the catalogue, the wallet, the bill of a game, the moving of old saves, videos. Report(): months of play with the real rules.
static class EconomyTest {
 static int checks;
 // The infected creatures except the two leaders: those are bosses.
    static int Common(Mission m){return m.byBreed.Sum()-m.byBreed[Match.Mother]-m.byBreed[Match.Parasite];}
     static void Check(bool ok,string label){System.Threading.Interlocked.Increment(ref checks);if(!ok)throw new Exception("economy: "+label);}
 static System.Web.Script.Serialization.JavaScriptSerializer js=new System.Web.Script.Serialization.JavaScriptSerializer();
 static T Read<T>(string name){return js.Deserialize<T>(File.ReadAllText("client/Assets/Resources/"+name+".json"));}
 static Balance n=Read<Balance>("Balance");static Story story=Read<Story>("Story"),modes=Read<Story>("Modes");static Shop shop=Read<Shop>("Shop");static Life life=Read<Life>("Life");
 static Economy e=shop.economy;static Emitter[] raw=Emitter.Arsenal();
 static readonly DateTime day0=new DateTime(2027,1,12,10,0,0);      // a Tuesday without an event
 static Quest Q(string id){return story.quests.Concat(modes.quests).First(q=>q.id==id);}
 static Mission New(string id,int seed=1,int grade=1,int gun=0){return new Mission(Q(id),Emitter.Arsenal(),n,null,seed,n.grades[grade],gun);}
 static Progress Fresh(Life l=null){var p=new Progress{version=Progress.Version};p.Settle(story,shop,l);return p;}
 static Progress Copy(Progress p,Life l=null){p=js.Deserialize<Progress>(js.Serialize(p));Check(p.Sound,"a save that cannot be read");p.Settle(story,shop,l);return p;}
 static void Pay(Progress p,int c){Check(p.wallet.Move(Wallet.Enemy,c,"test",null,null,false,DateTime.MinValue,1),"coins of a test");}
 // A finished game with the numbers that the test needs.
 static Mission End(string id,int outcome=1,int grade=1,int bites=0,int shots=20,int hits=20,int hp=100){var m=New(id,1,grade);m.units.Clear();m.outcome=outcome;m.done=true;m.bites=bites;m.shots=shots;m.hits=hits;m.hp=hp;return m;}
 public static void Run(){Catalogue();Purse();Bills();Shopping();Moving();Joining();Videos();Duels();Console.WriteLine("economy: "+checks+" checks");}

 static void Catalogue(){
    var bad=shop.Faults(story,life,raw,n);Check(bad.Count==0,string.Join(", ",bad));
    // The approved numbers of the owner.
    Check(shop.guns.Select(g=>g.price).SequenceEqual(new[]{0,150,350,600,900,1250,1650,2100,2600,3200,4000})&&shop.guns.Sum(g=>g.price)==16800,"prices of the weapons");
    Check(Enumerable.Range(0,11).Select(i=>shop.FullPrice(raw[i],i)).SequenceEqual(new[]{2910,2910,3492,3492,4365,4365,5238,5238,5820,5820,560}),"prices of the improvements "+string.Join(",",Enumerable.Range(0,11).Select(i=>shop.FullPrice(raw[i],i))));
    Check(shop.skins.Select(s=>s.price).SequenceEqual(new[]{0,150,200,450,600,1000,1250,1500,1800,3500}),"prices of the paints");
    Check(life.week.Select(w=>w.coins).SequenceEqual(new[]{5,10,15,20,25,30,75})&&life.duties.All(d=>d.tier==1?d.coins>=15&&d.coins<=25:d.tier==2?d.coins>=30&&d.coins<=50:d.tier==3&&d.coins>=60&&d.coins<=100)&&life.trials.All(d=>d.coins>=60&&d.coins<=100)&&e.allDuties==20&&e.adMost==165,"presents and tasks");
    // Every kind of a wrong number is found.
    Action<Action<Shop,Life>,string> spoil=(change,what)=>{var s=Read<Shop>("Shop");var l=Read<Life>("Life");change(s,l);Check(s.Faults(story,l,raw,n).Count>0,"not found: "+what);};
    spoil((s,l)=>s.guns[3].price=-5,"a negative price");spoil((s,l)=>s.guns[3].gun="LK-W01","a repeated weapon");spoil((s,l)=>s.guns=s.guns.Take(9).ToArray(),"a weapon without a price");spoil((s,l)=>s.guns[4].factor=0,"a factor");
    spoil((s,l)=>s.skins[2].id="sand","a repeated paint");spoil((s,l)=>s.parts[0].cost[1]=1,"a cheaper level");spoil((s,l)=>s.economy.foes=s.economy.foes.Skip(1).ToArray(),"an enemy without coins");spoil((s,l)=>s.economy.grades=new[]{1.0},"grades");
    spoil((s,l)=>s.economy.ads[0].coins=99,"videos above the limit");spoil((s,l)=>l.duties[0].after="9-9","a task of a missing mission");spoil((s,l)=>l.trials[0].after="9-9","a trial of a missing mission");spoil((s,l)=>s.economy=null,"no economy");
    // An improvement is what its price says: ten, twenty, thirty per cent, as near as whole numbers allow; the pace of a gun never changes.
    for(int g=0;g<11;g++)for(int k=0;k<=3;k++){int level=k;var t=shop.Tune(raw[g],x=>level);
        // A level that has been paid for adds one unit at least: with a damage of 8 or 9 that is a little more than ten per cent.
        Check(Math.Abs(t.power-raw[g].power*(1+.1*k))<=.51||t.power==raw[g].power+k,"damage of "+raw[g].title+" "+t.power);
        if(g<10){Check(t.cooldown==raw[g].cooldown,"the pace of "+raw[g].title);Check(Math.Abs(t.kick-(1-.1*k))<1e-9&&Math.Abs(t.reload-(1-.1*k))<1e-9,"kick, reload");Check(Math.Abs(t.magazine-raw[g].magazine*(1+.1*k))<=Math.Max(1.5,raw[g].Rounds*1.01)||t.magazine==raw[g].magazine+k*raw[g].Rounds,"magazine of "+raw[g].title+" "+t.magazine);}
    }
 }
 static void Purse(){
    var p=Fresh();Check(p.Coins==0&&p.xp==0&&p.Arsenal(story,11)==1&&p.wallet.log.Count==1&&p.wallet.log[0].kind==Wallet.Initial,"a new player");
    var w=p.wallet;Check(!w.Move(Wallet.Weapon,-1,"shop","x",null,false,day0,1)&&w.log.Count==1&&w.Coins==0,"below zero");
    Check(w.Move(Wallet.Enemy,10,"t",null,"run",false,day0,1)&&w.Coins==10,"coins");var last=w.log.Last();Check(last.before==0&&last.after==10&&last.link=="run"&&last.economy==1&&last.at=="2027-01-12T"+day0.ToUniversalTime().ToString("HH")+":00:00Z","an entry");
    Check(w.Move(Wallet.Goal,25,"t","first","1-1",true,day0,1)&&!w.Move(Wallet.Goal,25,"t","first","1-1",true,day0,1)&&w.Coins==35,"once in a life");
    Check(w.Move(Wallet.Enemy,int.MaxValue-100,"t",null,null,false,day0,1)&&!w.Move(Wallet.Enemy,1000,"t",null,null,false,day0,1)&&w.Coins==int.MaxValue-65,"the largest number");
    // The history has a border, purchases stay; the sum does not depend on it.
    p=Fresh();Pay(p,5000);for(int i=0;i<10;i++)Check(p.Buy(story,shop,0)==(i==0),"a weapon twice");for(int i=0;i<500;i++)Pay(p,1);
    Check(p.wallet.log.Count(x=>!x.Purchase)==Wallet.Kept&&p.wallet.Purchases().Count==1&&p.Coins==5350,"the history "+p.Coins);p=Copy(p);Check(p.Coins==5350&&p.wallet.Purchases()[0].item=="LK-W01"&&p.wallet.log.Select(x=>x.id).Distinct().Count()==p.wallet.log.Count,"after a restart");
    Pay(p,1);Check(p.wallet.log.Select(x=>x.id).Distinct().Count()==p.wallet.log.Count,"numbers of the entries repeat");
 }
 static void Bills(){
    // One mission: a first victory, a repeat, three stars, a wound, a miss.
    var p=Fresh();var got=p.Add(End("1-1"),shop,day0);Check(got.bill.first==25&&got.bill.again==0&&got.bill.clean==5&&got.bill.sharp==5&&got.bill.stars==10&&got.coins==45&&p.Coins==45,"the first victory "+got.coins);
    got=p.Add(End("1-1"),shop,day0);Check(got.bill.first==0&&got.bill.again==8&&got.bill.stars==0&&got.coins==18&&p.Coins==63,"a repeat "+got.coins);
    got=p.Add(End("1-1",1,1,2,20,16),shop,day0);Check(got.coins==8,"eighty per cent is not more than eighty");Check(p.Add(End("1-1",-1,1,0),shop,day0).coins==0,"a defeat");
    // The difficulty is once in the ordinary part and never in the fixed one.
    foreach(int g in new[]{0,1,2}){p=Fresh();var m=End("1-2",1,g);m.byMood[Unit.Calm]=7;m.byMood[Unit.Sick]=2;m.nestKills=3;got=p.Add(m,shop,day0);int ordinary=7+4+15+10;Check(got.bill.Raw==ordinary&&got.coins==(int)Math.Floor(ordinary*e.grades[g]+.5)+35,"grade "+g+" "+got.coins);Check(got.bill.Enemy+got.bill.Boss+got.bill.Goal==got.coins&&p.wallet.log.Where(x=>x.link==m.run||x.kind==Wallet.Goal).Sum(x=>x.n)==got.coins,"parts of the sum");}
    // Every enemy by its price; the limit of flies; bosses.
    string[] prices={"1","2","2","8","3","3","4","4"};for(int k=0;k<8;k++){var m=End("1-1",-1);m.byMood[k]=3;Check(Bill.Of(m,Fresh(),e,story.quests,1).flies==3*int.Parse(prices[k]),"the price of the mood "+k);}
    {var m=End("1-1",-1);m.byMood[0]=500;Check(Bill.Of(m,Fresh(),e,story.quests,1).Total==30,"the most for flies");m=End("1-5",-1);m.bossKills=1;Check(Bill.Of(m,Fresh(),e,story.quests,1).Total==20,"a boss");m=End("3-5",-1);m.bossKills=1;Check(Bill.Of(m,Fresh(),e,story.quests,1).Total==35,"the last boss");}
    // Chapters and the campaign: once, whichever mission is the last one.
    p=Fresh();int chapters=0,whole=0;foreach(var q in story.quests.Reverse()){got=p.Add(End(q.id),shop,day0);chapters+=got.bill.chapter;whole+=got.bill.campaign;}Check(chapters==75*6&&whole==200,"chapters "+chapters+" "+whole);foreach(var q in story.quests){got=p.Add(End(q.id),shop,day0);Check(got.bill.Fixed==0,"a chapter twice");}
    // The promise before a game is exactly what a plain victory pays: every mission, every difficulty, the first time and later, on a long day too.
    foreach(var q in story.quests)foreach(int g in new[]{0,1,2})foreach(int old in new[]{0,1,2}){
        p=Fresh();if(old>0)p.Add(End(q.id,1,g,2,20,5),shop,day0);if(old>1)p.dayCoins=e.dayMost+5;
        var sure=Bill.Promise(q,p,e,story.quests,e.grades[g],day0);var plain=End(q.id,1,g,2,20,5);plain.tick=Match.Rate*(e.fastSeconds+30);int coinsWere=p.Coins;var paid=p.Add(plain,shop,day0).bill;
        Check(sure.Total==paid.Total&&sure.first==paid.first&&sure.again==paid.again&&p.Coins-coinsWere==sure.Total,"promise of "+q.id+" "+g+" "+old+": "+sure.Total+" and "+paid.Total);}
    p=Fresh();foreach(var q in story.quests){var sure=Bill.Promise(q,p,e,story.quests,1,day0);got=p.Add(End(q.id,1,1,2,20,5),shop,day0);Check(sure.chapter==got.bill.chapter&&sure.campaign==got.bill.campaign&&sure.chapter==(q.number==5?75:0),"the end of a chapter "+q.id);}
    // Endless games: waves have a price that grows slowly and a border.
    int before=0;for(int wave=1;wave<60;wave++){var m=End("survival",-1);m.wave=wave;m.byMood[0]=999;m.bossKills=wave/5;var b=Bill.Of(m,Fresh(),e,story.quests,1);Check(b.Total>=before&&b.Total<=e.flyMost+e.waveMost&&b.first==0,"wave "+wave+" "+b.Total);before=b.Total;}
    // A real game: every kill is counted in exactly one line; the same game pays once.
    foreach(string id in new[]{"1-1","1-3","1-5","3-1","3-5"})for(int seed=1;seed<3;seed++){var m=StoryTest.Play(Q(id),seed,.8,.45,null,n.grades[1],8);Check(m.kills>0&&m.byMood.Sum()+m.nestKills+m.bossKills+Common(m)==m.kills,"kills of "+id+": "+m.byMood.Sum()+"+"+m.nestKills+"+"+m.bossKills+"+"+Common(m)+" of "+m.kills);p=Fresh();int c=p.Add(m,shop,day0).coins;Check(p.Coins==c&&p.Add(m,shop,day0).coins==0&&p.Coins==c,"a game twice");p=Copy(p);Check(!p.Add(m,shop,day0).fresh&&p.Coins==c,"a game twice after a restart");}
    // A very long day: above the border ordinary coins become fewer, one-time ones stay, the next day is a new one.
    p=Fresh();for(int i=0;i<60;i++){var m=End("1-2");m.byMood[1]=20;p.Add(m,shop,day0);}int day=p.dayCoins;Check(day>=e.dayMost&&day<e.dayMost*3,"a long day "+day);{var m=End("2-1");m.byMood[1]=20;got=p.Add(m,shop,day0);Check(got.bill.part<=e.dayLess&&got.bill.Fixed==35&&got.bill.Usual<=10,"after the border "+got.bill.Usual);m=End("1-2");m.byMood[1]=20;Check(p.Add(m,shop,day0.AddDays(1)).bill.part==1,"the next day");}
    // Experience, score and coins do not know each other.
    p=Fresh();p.xp=100000;p=Copy(p);Check(p.Coins==0&&p.guns.Count==0,"experience becomes something");Pay(p,10);Check(p.xp==100000,"coins become experience");
 }
 static void Shopping(){
    // Any order, exactly the price, nothing with one coin less, nothing twice.
    for(int g=0;g<10;g++){var p=Fresh();int c=shop.Price(g);Pay(p,c-1);Check(!p.Buy(story,shop,g)&&p.Coins==c-1&&!p.Has(story,g)&&p.wallet.Purchases().Count==0,"without one coin");Pay(p,1);Check(p.Buy(story,shop,g)&&p.Coins==0&&p.Has(story,g)&&!p.Buy(story,shop,g),"weapon "+g);p=Copy(p);Check(p.Has(story,g)&&p.Coins==0,"the weapon after a restart");}
    var a=Fresh();Pay(a,50000);Check(!a.Buy(story,shop,Emitter.Swatter)&&!a.Buy(story,shop,77)&&!a.Buy(story,shop,-1),"things without a price");
    // Improvements: only for an own weapon, one level after another.
    Check(!a.Buy(story,shop,raw[4],4,"power",0),"an improvement of a foreign weapon");a.Buy(story,shop,4);int had=a.Coins;Check(!a.Buy(story,shop,raw[4],4,"power",1)&&!a.Buy(story,shop,raw[4],4,"power",2)&&a.Coins==had,"a level is left out");
    foreach(string part in Shop.Lines(raw[4]))for(int i=0;i<3;i++)Check(a.Buy(story,shop,raw[4],4,part,i),"level "+i);Check(had-a.Coins==4365,"a whole improvement "+(had-a.Coins));
    // Paints: for one weapon; the legendary one asks for its deed as well.
    had=a.Coins;Check(!a.Buy(story,shop,4,"field")&&a.Buy(story,shop,4,"night")&&a.Coins==had-1000&&!a.Buy(story,shop,4,"night")&&a.Wear(story,shop,4,"night"),"a paint");Check(!a.Buy(story,shop,4,"crimson")&&!a.Buy(story,shop,3,"sand"),"without the deed or the weapon");a.kills=3000;Check(a.Buy(story,shop,4,"crimson"),"with the deed");
    a=Copy(a);Check(a.Skin(shop,4)=="night"&&a.Level(4,"magazine")==3&&a.wallet.Purchases().Count==15,"after a restart "+a.wallet.Purchases().Count);
 }
 // Saves of the versions before 5: rights by the old rule first, then the rest of the points one to one, and never again.
 static void Moving(){
    foreach(int version in new[]{1,2,3,4})foreach(int xp in new[]{0,89,500,1500,4000,9000}){
        var p=new Progress{version=version,xp=xp,bonus=version<4?0:120,spent=xp/3,kills=70,sick=3,pack=2,tickets=1,giftStep=4,giftDay=300};p.medals.Add(new Medal{id="1-1",stars=3,best=5});p.medals.Add(new Medal{id="1-2",stars=1,best=7});p.guns.Add("LK-W04");p.tunes.Add(new Tune{gun="LK-W04",part="recoil",level=2});p.looks.Add(new Look{gun="LK-W04",skin="sand"});p.gun="LK-W04";
        int rest=xp+p.bonus-p.spent;string file=js.Serialize(p);p=Copy(p);
        Check(p.Coins==rest&&p.xp==xp&&p.version==Progress.Version,"coins of version "+version+" with "+xp+": "+p.Coins);
        foreach(var g in shop.gates)Check(!(xp>=g.xp)||p.guns.Contains(g.gun),"a lost weapon "+g.gun);Check(p.Has(story,3)&&p.Chosen(story)==3&&p.Level(3,"recoil")==2&&p.Skin(shop,3)=="sand"&&p.Owns(shop.Paint("sand"),8)&&!p.Owns(shop.Paint("night"),3),"a lost right");
        Check(p.pack==5&&p.kicks==3&&p.tickets==1&&p.giftStep==4&&p.kills==70&&p.Of("1-2").best==7&&p.AllStars==4,"something else is lost");
        int coins=p.Coins,guns=p.guns.Count;for(int i=0;i<3;i++)p=Copy(p);Check(p.Coins==coins&&p.guns.Count==guns&&p.wallet.log.Count(x=>x.kind==Wallet.Migration)==1,"moved twice");
        // What was won before is not paid as a first victory now.
        var got=p.Add(End("1-1"),shop,day0);Check(got.bill.first==0&&got.bill.stars==0&&got.bill.again==8,"an old victory is new");got=p.Add(End("1-2"),shop,day0);Check(got.bill.first==0&&got.bill.stars==10,"new stars of an old mission");
        // The same old file on two phones, or restored from a copy: the points are moved once.
        var one=js.Deserialize<Progress>(file);var two=js.Deserialize<Progress>(file);one.Settle(story,shop);two.Settle(story,shop);Check(one.wallet.phone!=two.wallet.phone&&Progress.Merge(one,two).Coins==rest,"moved on two phones");
    }
    var old=new Progress{version=4,xp=50};foreach(var q in story.quests)old.medals.Add(new Medal{id=q.id,stars=3});old=Copy(old);int sum=0;foreach(var q in story.quests)sum+=old.Add(End(q.id),shop,day0).bill.Fixed;Check(sum==0,"an old campaign is paid again");
 }
 // Two phones: any order, any number of times, the same coins.
 static void Joining(){
    var random=new Random(5);
    for(int round=0;round<60;round++){
        var a=Fresh();Pay(a,3000);string file=js.Serialize(a);var b=js.Deserialize<Progress>(file);b.wallet.phone="other"+round;Check(b.Sound,"a copy");
        int sum=3000;var bought=new HashSet<int>();
        for(int i=0;i<14;i++){var p=random.Next(2)==0?a:b;int g=random.Next(3);if(random.Next(2)==0){int c=random.Next(1,90);Pay(p,c);sum+=c;}else if(p.Buy(story,shop,g)&&bought.Add(g))sum-=shop.Price(g);}
        Func<Progress,Progress> copy=x=>{var c=js.Deserialize<Progress>(js.Serialize(x));Check(c.Sound,"copy");return c;};
        var ab=Progress.Merge(copy(a),copy(b));var ba=Progress.Merge(copy(b),copy(a));Check(ab.Coins==sum&&ba.Coins==sum,"two phones: "+ab.Coins+" and "+ba.Coins+", not "+sum);Check(bought.All(g=>ab.Has(story,g)&&ba.Has(story,g)),"a purchase is lost");
        Check(Progress.Merge(copy(ab),copy(b)).Coins==sum&&Progress.Merge(copy(a),copy(ab)).Coins==sum&&Progress.Merge(copy(ab),copy(ab)).Coins==sum&&ab.wallet.phone==a.wallet.phone&&ba.wallet.phone==b.wallet.phone,"joined again");
        Check(ab.wallet.log.Select(x=>x.id).Distinct().Count()==ab.wallet.log.Count,"an entry twice");
    }
 }
 static void Videos(){
    var p=Fresh(life);int c=p.Coins;for(int i=0;i<9;i++)p.Grant(e,"shop","s"+i,p.VideoCoins(e,"shop",0),day0);Check(p.Coins==c+60&&p.VideosLeft(e,"shop",day0)==0,"three in the shop");
    Check(p.VideoCoins(e,"match",12)==12&&p.VideoCoins(e,"match",80)==25&&p.VideoCoins(e,"match",0)==0&&p.VideoCoins(e,"gift",75)==30&&p.VideoCoins(e,"gift",5)==5,"what a video gives");
    for(int i=0;i<9;i++){p.Grant(e,"match","m"+i,25,day0);p.Grant(e,"gift","g"+i,30,day0);p.Grant(e,"kit","k"+i,0,day0);p.Grant(e,"life","l"+i,0,day0);}Check(p.Coins==c+165&&p.pack==5&&p.videos.seen.Count==10,"the most of a day "+(p.Coins-c));
    p=Copy(p,life);Check(!p.Grant(e,"shop","new",20,day0.AddHours(9))&&!p.Grant(e,"shop","new",20,day0.AddDays(-4)),"a restart or a clock put back");Check(p.Grant(e,"shop","new",20,day0.AddDays(1))&&p.VideosLeft(e,"shop",day0.AddDays(1))==2,"the next day");Check(!p.Grant(e,"shop","s1",20,day0.AddDays(2)),"an old number");
    p=Fresh();p.pack=Progress.PackMost;Check(!p.Grant(e,"kit","full",0,day0)&&p.VideosLeft(e,"kit",day0)==2,"a full bag loses the video");
 }
 static void Duels(){
    var p=Fresh();Check(!e.duelPaid&&p.Duel(e,"a",1,true,day0)==0&&p.Coins==0,"duels are paid already");
    var on=Read<Shop>("Shop").economy;on.duelPaid=true;Check(p.Duel(on,"b",1,false,day0)==0&&p.Duel(on,"c",1,true,day0)==15&&p.Duel(on,"c",1,true,day0)==0&&p.Duel(on,"d",0,true,day0)==7&&p.Duel(on,"f",-1,true,day0)==3&&p.Coins==25,"duels");for(int i=0;i<40;i++)p.Duel(on,"x"+i,1,true,day0);Check(p.Coins==25+15*7,"a day of duels "+p.Coins);
 }

 // ---------- months of play ----------
 class Who { public string name;public double aim,pause;public double minutes;public int videos,grade;public string wish; }
 static Dictionary<string,List<Mission>> pool=new Dictionary<string,List<Mission>>();
 static string Key(string id,double aim,int grade,int gun){return id+"|"+aim+"|"+grade+"|"+gun;}
 // Three real games for every mission, skill and class of a weapon. The months are put together from them.
 static readonly int[] tiers={10,0,3,8};      // the bot has no patience for the scope of Sentinel: Bulwark stands for both
 private const double Between=60;             // seconds between two games: the menu, the room, the result. An assumption, not a measurement
 static int Tier(Progress p){if(p.Has(story,9)||p.Has(story,8))return 8;for(int g=7;g>=2;g--)if(p.Has(story,g))return 3;return p.Has(story,0)||p.Has(story,1)?0:10;}
 public static void Report(){
    Console.OutputEncoding=new System.Text.UTF8Encoding(false);
    var who=new[]{
        new Who{name="новичок",aim=.35,pause=.95,minutes=20,grade=0,wish="next"},new Who{name="средний",aim=.55,pause=.62,minutes=25,grade=1,wish="next"},
        new Who{name="опытный",aim=.75,pause=.45,minutes=25,grade=2,wish="next"},new Who{name="активный (60 мин)",aim=.55,pause=.62,minutes=60,grade=1,wish="next"},
        new Who{name="средний, 2 видео",aim=.55,pause=.62,minutes=25,grade=1,videos=2,wish="next"},new Who{name="средний, 5 видео",aim=.55,pause=.62,minutes=25,grade=1,videos=5,wish="next"},
        new Who{name="средний, все видео",aim=.55,pause=.62,minutes=25,grade=1,videos=10,wish="next"},new Who{name="любит улучшения",aim=.55,pause=.62,minutes=25,grade=1,wish="tune"},
        new Who{name="любит раскраски",aim=.55,pause=.62,minutes=25,grade=1,wish="skin"},new Who{name="копит на Sentinel",aim=.55,pause=.62,minutes=25,grade=1,wish="best"},
        new Who{name="Sentinel, все видео",aim=.55,pause=.62,minutes=25,grade=1,videos=10,wish="best"},new Who{name="8 часов в день",aim=.75,pause=.45,minutes=480,grade=2,videos=10,wish="next"}};
    var ids=story.quests.Select(q=>q.id).Concat(new[]{"survival","defend"}).ToArray();var jobs=new List<Action>();
    foreach(var s in who.Select(w=>new{w.aim,w.pause,w.grade}).Distinct())foreach(string id in ids)foreach(int gun in tiers){
        string key=Key(id,s.aim,s.grade,gun);var list=new List<Mission>();pool[key]=list;string qid=id;int g=gun;var sk=s;
        jobs.Add(()=>{for(int seed=1;seed<=3;seed++)list.Add(StoryTest.Play(Q(qid),seed,sk.aim,sk.pause,null,n.grades[sk.grade],g));});}
    System.Threading.Tasks.Parallel.ForEach(jobs,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=4},j=>j());
    // Is a mission closed for somebody who has only the swatter?
    Console.WriteLine("Only the swatter, victories of 3 (beginner easy / average / good hard):");
    Console.WriteLine("  "+string.Join("  ",story.quests.Select(q=>q.id+" "+string.Join("/",new[]{Key(q.id,.35,0,10),Key(q.id,.55,1,10),Key(q.id,.75,2,10)}.Select(k=>pool[k].Count(m=>m.outcome==1))))));
    foreach(int g in tiers)Console.WriteLine("gun "+g+": "+string.Join("  ",ids.Select(q=>{var l=pool[Key(q,.55,1,g)];return q+" "+l.Count(m=>m.outcome==1)+" "+l.Average(m=>m.tick/120.0).ToString("F0")+"s "+l.Average(m=>Bill.Of(m,Fresh(),e,story.quests,1).Usual).ToString("F0");})));
    Console.WriteLine("== as configured: the norm of a day "+e.dayMost+", above it x"+e.dayLess);foreach(var w in who)Months(w);
    int norm=e.dayMost;foreach(int other in new[]{115}){e.dayMost=other;Console.WriteLine("== a norm of "+other);foreach(int i in new[]{1,6,9,10,11})Months(who[i]);}e.dayMost=norm;
 }
 static void Months(Who w){
    var p=Fresh(life);var r=new Random(7);double played=0;double first=-1;int sentinel=-1,arsenal=-1,tuned=-1,rare=-1;long earned=0;var income=new Dictionary<string,int>();var marks=new List<string>();int fails=0,longest=0,chosen=0;
    for(int day=1;day<=180;day++){
        var now=day0.AddDays(day-1);int serial=p.wallet.serial;p.Dawn(now);if(p.CanGift(now)){int g=p.Next().coins;p.Gift(now,shop);if(w.videos>0)p.Grant(e,"gift","g"+day,p.VideoCoins(e,"gift",g),now);}
        int seen=w.videos>0?1:0;for(int i=0;i<3&&seen<w.videos;i++,seen++)p.Grant(e,"shop","s"+day+"-"+i,20,now);
        double left=w.minutes*60;
        while(left>0){
            // The next mission of the campaign; after it any of the missions, survival and the cake.
            int next=Array.FindIndex(story.quests,q=>p.Stars(q.id)==0);string id=next>=0&&fails<4?story.quests[next].id:next>=0?story.quests[r.Next(Math.Max(1,next))].id:r.Next(6)==0?(r.Next(2)==0?"survival":"defend"):story.quests[r.Next(story.quests.Length)].id;
            if(next<0||fails>=4)fails=0;
            var m=pool[Key(id,w.aim,w.grade,Tier(p))][r.Next(3)];m.run=Guid.NewGuid().ToString("N");double time=m.tick/120.0+Between;left-=time;played+=time;
            var got=p.Add(m,shop,now);if(next>=0&&id==story.quests[next].id){fails=m.outcome==1?0:fails+1;chosen=m.outcome==1?0:chosen+1;longest=Math.Max(longest,chosen);}
            if(seen<w.videos&&got.bill.Usual>0&&p.Grant(e,"match",m.run,p.VideoCoins(e,"match",got.bill.Usual),now))seen++;
            Spend(p,w.wish);if(first<0&&p.guns.Count>0)first=played/60;
        }
        if(sentinel<0&&p.Has(story,9))sentinel=day;if(arsenal<0&&p.guns.Count==10)arsenal=day;if(rare<0&&p.skins.Any(s=>s.EndsWith("night")||s.EndsWith("aurora")||s.EndsWith("venom")||s.EndsWith("gilded")))rare=day;
        if(tuned<0&&p.guns.Count==10&&Enumerable.Range(0,11).All(g=>Shop.Lines(raw[g]).All(l=>p.Level(g,l)==3)))tuned=day;
        earned=p.wallet.purses.Sum(x=>(long)x.earned);if(new[]{1,7,14,30,60,90,180}.Contains(day))marks.Add(day+"д "+earned);
        foreach(var x in p.wallet.log)if(x.n>0&&int.Parse(x.id.Substring(x.id.IndexOf('-')+1))>serial){int c;income.TryGetValue(x.kind,out c);income[x.kind]=c+x.n;}
    }
    long rest=p.Coins;Check(rest>=0&&p.wallet.purses.Sum(x=>(long)x.earned-x.spent)==rest,"the sum of the months");
    Console.WriteLine(w.name+": первое оружие "+(first<0?"—":first.ToString("F0")+" мин")+"; Sentinel "+Say(sentinel)+"; весь арсенал "+Say(arsenal)+"; все улучшения "+Say(tuned)+"; редкая раскраска "+Say(rare)+"; в день "+earned/180+" (в минуту "+(earned/(played/60)).ToString("F1")+"); дольше всего на одной миссии "+longest+" поражений; пройдено "+story.quests.Count(q=>p.Stars(q.id)>0)+"/15");
    Console.WriteLine("    всего: "+string.Join(", ",marks)+"; остаток "+rest+"");
    int days=180;Console.WriteLine("    источники в день: "+string.Join(", ",income.OrderByDescending(x=>x.Value).Select(x=>x.Key+" "+(x.Value/(double)days).ToString("F0"))));
 }
 static string Say(int day){return day<0?"—":day+" дн";}
 static void Spend(Progress p,string wish){
    for(;;){
        if(wish=="best"&&!p.Has(story,9)){if(!p.Buy(story,shop,9))return;continue;}
        int g=Enumerable.Range(0,10).Where(i=>!p.Has(story,i)).DefaultIfEmpty(-1).First();
        if(wish=="tune"&&p.guns.Count>0||g<0){
            bool any=false,more=false;for(int i=0;i<11&&!any;i++)if(p.Has(story,i))foreach(string l in Shop.Lines(raw[i])){int c=p.Price(shop,i,l);if(c<0)continue;more=true;if(p.Buy(story,shop,raw[i],i,l,p.Level(i,l))){any=true;break;}}
            if(any)continue;if(g<0||more&&wish=="tune")return;
        }
        if(wish=="skin"&&p.guns.Count>0){int own=Story.Gun(p.guns[p.guns.Count-1]);var s=shop.skins.FirstOrDefault(x=>x.price>0&&!p.Owns(x,own)&&p.Worthy(x));if(s!=null){if(!p.Buy(story,shop,own,s.id))return;continue;}}
        if(g<0||!p.Buy(story,shop,g))return;
    }
 }
}
