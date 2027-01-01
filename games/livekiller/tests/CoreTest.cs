using System;
using System.IO;
using System.Linq;
using Rift;
class CoreTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
 static string json=File.ReadAllText("client/Assets/Resources/Balance.json");
 static Balance Numbers(){return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Balance>(json);}
 static Match New(bool levels,int seed=1){return new Match(levels,Emitter.Defaults(),Numbers(),seed);}
 static Unit Ready(Match m){return m.units.Find(u=>u.stage!=Stage.Spawn);}
 static void Main(string[] args){
    // "story" and "core" run one half, for test-core.ps1; without a word both run side by side.
    if(args.Length>0&&args[0]!="core"){if(args[0]=="kick")KickTest.Run();else if(args[0]=="economy")EconomyTest.Run();else if(args[0]=="months")EconomyTest.Report();else if(args[0]=="polish")PolishTest.Run();else if(args[0]=="sense")SenseTest.Run();else if(args[0]=="life")LifeTest.Run();else if(args[0]=="survival")SurvivalTest.Run();else StoryTest.Run();return;}
    var story=args.Length>0?null:System.Threading.Tasks.Task.WhenAll(System.Threading.Tasks.Task.Run((System.Action)EconomyTest.Run),System.Threading.Tasks.Task.Run((System.Action)KickTest.Run),System.Threading.Tasks.Task.Run((System.Action)SenseTest.Run),System.Threading.Tasks.Task.Run((System.Action)LifeTest.Run),System.Threading.Tasks.Task.Run((System.Action)PolishTest.Run),System.Threading.Tasks.Task.Run((System.Action)SurvivalTest.Run),System.Threading.Tasks.Task.Run((System.Action)StoryTest.Run));
    // The numbers of the owner
    var n=Numbers();
    Check(n.levels.Select(l=>l.flies).SequenceEqual(new[]{5,8,12,16,20,25,30,35,40,50}),"flies of the levels");
    Check(n.hitPoints==10&&n.killPoints==50&&n.maxMultiplier==5&&n.health==100&&n.levels.All(l=>l.bite==5),"points and bites");
    for(int i=1;i<n.levels.Length;i++){
        Level a=n.levels[i-1],b=n.levels[i];
        Check(b.speed>a.speed&&b.agility>a.agility&&b.spawnSeconds<a.spawnSeconds&&b.active>=a.active&&b.attackSeconds<a.attackSeconds&&b.attackers>=a.attackers&&b.mix.Length==4&&(a.dodgeSeconds==0||b.dodgeSeconds<a.dodgeSeconds),"level "+(i+1)+" is not harder");
        Check(b.active<=6,"crowded screen");
    }
    foreach(int rate in new[]{30,60,90,120}){
        var m=New(false);
        for(int i=0;i<rate*60;i++)m.Update(1.0/rate);
        Check(m.tick==7200&&m.done&&m.outcome==-1&&!m.Fire(null),"timer");
        m=New(true);int last=100;
        for(int i=0;i<rate*600&&!m.done;i++){m.Update(1.0/rate);Check(last-m.hp==0||last-m.hp==5,"one bite at a time");last=m.hp;}
        Console.WriteLine(rate+" Hz: a passive player lives "+m.tick/120+" s, bites "+m.bites);
        Check(m.hp==0&&m.outcome==-1&&m.bites==20&&m.level==1&&m.kills==0,"defeat");
        int end=m.tick;m.Update(1);Check(m.tick==end&&!m.Fire(null)&&!m.Reload(),"nothing after the end");
    }
    // Ten levels: the number of flies, their gradual arrival, the limit at one time, the pause between levels
    for(int seed=1;seed<=4;seed++){
        var m=New(true,seed);int level=1,passed=0,most=0;var kills=new int[11];var top=new double[11];double hidden=0,frames=0;
        while(!m.done&&m.tick<120*1500){
            int before=m.units.Count;m.Update(1.0/120);m.hp=Math.Max(m.hp,60);
            Check(m.units.Count-before<=1,"flies come one by one");Check(m.units.Count<=m.Now.active&&m.spawned<=m.Now.flies,"crowd");most=Math.Max(most,m.units.Count);
            if(m.level!=level){Check(m.level==level+1&&m.cleared==0,"order of levels");level=m.level;passed++;}
            if(m.Passage>=0)Check(m.units.Count==0,"flies during the passage");
            foreach(Unit u in m.units){
                double d=Math.Sqrt(u.x*u.x+u.y*u.y+u.z*u.z);Check(!double.IsNaN(d)&&d<6&&d>.2,"place of a fly "+d);
                if(u.stage==Stage.Patrol&&u.age>240)top[level]=Math.Max(top[level],Math.Sqrt(u.vx*u.vx+u.vy*u.vy+u.vz*u.vz));
                foreach(Unit o in m.units)if(o!=u){frames++;double x=u.x-o.x,y=u.y-o.y,z=u.z-o.z;if(x*x+y*y+z*z<.25*(u.size+o.size)*(u.size+o.size))hidden++;}
            }
            Unit t=Ready(m);
            if(t!=null&&m.cooldown==0&&m.tick%100==0){if(m.Ammo==0)m.Reload();else{int done=m.kills;m.Fire(t);if(m.kills>done)kills[level]++;}}
        }
        Check(m.outcome==1&&m.level==10&&passed==9&&m.kills==241,"campaign "+m.kills);
        for(int i=1;i<=10;i++)Check(kills[i]==n.levels[i-1].flies,"level "+i+" flies "+kills[i]);
        Check(top[10]>top[1]*1.5,"speed grows");Check(hidden/Math.Max(1,frames)<.01,"flies inside each other "+hidden/frames);
        if(seed==1)Console.WriteLine("campaign "+m.tick/120+" s, at one time "+most+", touching "+(100*hidden/Math.Max(1,frames)).ToString("F1")+"%, top speed "+string.Join(" ",top.Skip(1).Select(v=>v.ToString("F1"))));
    }
    // Points: 10 for a hit, 50 more for the kill, the multiplier grows with the series and a miss resets it
    var s=New(false);s.weapon=0;Action<bool> shoot=hit=>{while(s.cooldown>0||hit&&Ready(s)==null)s.Update(1.0/120);if(s.Ammo==0){s.Reload();while(s.recharge>0)s.Update(1.0/120);}Check(s.Fire(hit?Ready(s):null),"shot");};
    shoot(true);Check(s.points==60&&s.score==60,"kill "+s.points);
    var big=New(true);big.units.Clear();var boss=new Unit(4,big.rules){stage=Stage.Patrol,z=2};big.units.Add(boss);
    int total=0;for(int i=1;i<=14;i++){big.rounds[0]=9;big.cooldown=0;big.Fire(boss);int x=Math.Min(5,1+i/3);Check(big.Multiplier==x&&big.points==10*x,"series "+i);total+=big.points;}
    big.cooldown=0;big.Fire(boss);Check(big.points==(10+50)*5&&boss.stage==Stage.Down&&big.score==total+300,"kill in a series");
    big.cooldown=0;big.rounds[0]=9;big.Fire(null);Check(big.combo==0&&big.Multiplier==1&&big.points==0&&big.best==15,"a miss resets");
    // Magazines: every weapon, no recovery by time, an interrupted reload gives nothing
    for(int g=0;g<10;g++){
        var m=New(true);m.Choose(g);bool hold=m.guns[g].mode==FireMode.Hold;int shots=0;
        while(m.Ammo>0){m.units.Clear();m.hp=100;if(!hold||m.charge>=0&&m.tick-m.charge>=72){if(m.Fire(null))shots++;}else if(m.charge<0)m.Begin();m.Update(1.0/120);}
        Check(shots==(m.guns[g].magazine+m.guns[g].Rounds-1)/m.guns[g].Rounds,"magazine of "+m.guns[g].title+" "+shots);
        for(int i=0;i<1200;i++){m.units.Clear();m.Update(1.0/120);}
        Check(m.Ammo==0&&!m.Fire(null)&&!m.Begin(),"an empty weapon");
        Check(m.Reload()&&!m.Reload()&&!m.Fire(null),"reload");m.Update(.2);m.Choose((g+1)%10);m.Choose(g);m.Update(.25);
        Check(m.Ammo==0&&m.recharge==0,"interrupted reload");m.Reload();for(int i=0;i<m.ReloadTicks;i++)m.Update(1.0/120);
        Check(m.Ammo==m.guns[g].magazine&&!m.Reload(),"full");
    }
    var h=New(false);h.weapon=9;Check(h.Begin()&&!h.Fire(null),"early");h.Begin();for(int i=0;i<72;i++)h.Update(1.0/120);Check(h.Fire(h.units[0])&&h.Ammo==7&&h.kills==1,"hold");
    // Training: still, moving and paired targets, never a bite
    var k=New(false);bool still=false,moving=false,pair=false;
    while(!k.done){k.Update(1.0/120);if(k.units.Count==0)continue;if(k.units[0].still)still=true;else moving=true;pair|=k.units.Count==2;if(k.units[0].stage==Stage.Patrol&&k.cooldown==0&&k.recharge==0){if(k.Ammo==0)k.Reload();else k.Fire(k.units[0]);}}
    Check(still&&moving&&pair&&k.outcome==1&&k.bites==0&&k.hp==100,"training");
    // Every weapon passes the campaign with a steady hand, and none of them is much stronger than another
    double fast=1e9,slow=0;
    for(int g=0;g<10;g++){
        double time=0;
        for(int seed=1;seed<=3;seed++){
            var a=New(true,seed);a.Choose(g);bool hold=a.guns[g].mode==FireMode.Hold;
            while(!a.done){
                a.Update(1.0/120);if(a.Ammo==0)a.Reload();
                Unit v=a.units.Where(u=>u.stage!=Stage.Spawn).OrderBy(u=>u.stage==Stage.Attack?0:u.stage==Stage.Warn?1:2).FirstOrDefault();if(v==null||a.cooldown>0||a.recharge>0)continue;
                if(!hold||a.charge>=0&&a.tick-a.charge>=72)a.Fire(v);else if(a.charge<0)a.Begin();
            }
            Check(a.outcome==1,"weapon "+a.guns[g].title+" level "+a.level);time+=a.tick/360.0;
        }
        Console.WriteLine(Emitter.Defaults()[g].title+": "+time.ToString("F0")+" s");fast=Math.Min(fast,time);slow=Math.Max(slow,time);
    }
    Check(slow/fast<1.7,"weapon balance "+slow/fast);
    if(story!=null)story.GetAwaiter().GetResult();
    Console.WriteLine(checks+" checks passed");
 }
}
