using System;
using Rift;
class CoreTest {
 static int checks;
 static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
 static int Covered(Unit[] u,int wave,int late){
    int bad=0;
    for(int i=0;i<late;i++)u[0].Advance(wave);
    for(int i=0;i<7200;i++){
        foreach(Unit q in u)q.Advance(wave);
        if(i<120)continue;
        for(int a=0;a<u.Length;a++)for(int b=0;b<a;b++){
            double x=u[a].x/u[a].z-u[b].x/u[b].z,y=u[a].y/u[a].z-u[b].y/u[b].z,r=.52*(u[a].size/u[a].z+u[b].size/u[b].z);
            if(x*x+y*y<r*r)bad++;
        }
    }
    return bad;
 }
 static void Main(){
    foreach(int rate in new[]{30,60,90,120}){
        var m=new Match(false,Emitter.Defaults());
        for(int i=0;i<rate*60;i++)m.Update(1.0/rate);
        Check(m.tick==7200&&m.done&&m.outcome==-1&&!m.Fire(null),"timer");
        m=new Match(true,Emitter.Defaults());
        for(int i=0;i<rate*10;i++)m.Update(1.0/rate);
        Console.WriteLine(rate+" Hz -> tick "+m.tick+" hp "+m.hp);
        Check(m.tick==1200&&m.hp==86,"damage");
        while(!m.done)m.Update(.1);
        Check(m.hp==0&&m.outcome==-1,"defeat");
    }
    var s=new Match(true,Emitter.Defaults());
    Check(s.Shield()&&!s.Shield(),"barrier");
    for(int i=0;i<60000&&!s.done;i++){
        s.Update(1.0/120);
        if(s.units.Count>0&&s.units[0].stage==Stage.Patrol)s.Fire(s.units[0]);
        if(s.energy<12)s.Reload();
    }
    Check(s.done&&s.outcome==1&&s.wave==Match.Waves&&s.hits==s.shots,"survival win");
    // The boss calls help once, its defeat ends the match; a cleared wave restores a little health
    var b=new Match(true,Emitter.Defaults());int most=0,healed=0;b.hp=60;
    for(int i=0;i<60000&&!b.done;i++){
        int before=b.hp;b.Update(1.0/120);
        Unit boss=b.units.Find(u=>u.kind==4),aim=boss??(b.units.Count>0?b.units[0]:null);
        if(b.barrier==0&&b.units.Exists(u=>u.stage==Stage.Warn&&u.next-u.age<30))b.Shield();
        if(aim!=null&&aim.stage==Stage.Patrol&&b.cooldown==0&&b.energy>40)b.Fire(aim);
        if(b.energy<26)b.Reload();
        if(boss!=null)most=Math.Max(most,b.units.Count);
        if(b.hp>before)healed++;
    }
    Check(b.outcome==1&&most==3&&b.units.Count==0&&healed>=2,"boss "+b.outcome+" "+most);
    var k=new Match(false,Emitter.Defaults());bool still=false,moving=false,pair=false;
    while(!k.done){k.Update(1.0/120);if(k.units.Count==0)continue;if(k.units[0].still)still=true;else moving=true;pair|=k.units.Count==2;if(k.units[0].stage==Stage.Patrol&&k.cooldown==0)k.Fire(k.units[0]);if(k.energy<12)k.Reload();}
    Check(still&&moving&&pair,"training targets");
    // A shot that destroys the boss at once must not call helpers
    var strong=Emitter.Defaults();strong[0]=new Emitter("Test",12,1000,36);var o=new Match(true,strong);
    while(!o.done){o.Update(1.0/120);if(o.wave==8&&o.units.Count>1)throw new Exception("helpers of a destroyed boss");if(o.units.Count>0&&o.units[0].stage==Stage.Patrol)o.Fire(o.units[0]);if(o.energy<12)o.Reload();}
    Check(o.outcome==1,"boss in one shot");
    // No drone hides another one: every mix of kinds, a minute of flight; the boss with late helpers
    int covered=0,sets=0;
    for(int wave=1;wave<=5;wave+=2)for(int n=2;n<=4;n++)for(int mix=0;mix<Math.Pow(3,n);mix++){
        var u=new Unit[n];for(int i=0,m=mix;i<n;i++,m/=3)u[i]=new Unit(1+m%3,i,n,wave);
        covered+=Covered(u,wave,0);sets++;
    }
    for(int late=0;late<2400;late+=97){
        var u=new[]{new Unit(4,0,1,8),new Unit(1,0,2,8),new Unit(1,1,2,8)};u[1].offset=-3.7;u[2].offset=3.7;
        covered+=Covered(u,8,late);sets++;
    }
    Check(covered==0,"drones overlap: "+covered);Console.WriteLine(sets+" formations without overlap");
    var t=new Match(false,Emitter.Defaults());
    t.weapon=9;Check(t.Begin()&&!t.Fire(null),"early");
    t.Begin(); for(int i=0;i<72;i++)t.Update(1.0/120);
    Check(t.Fire(t.units[0])&&t.energy==65&&t.score==60&&!t.Fire(null),"hold");
    Check(t.Reload()&&!t.Begin(),"recharge");
    for(int i=0;i<140;i++)t.Update(1.0/120);
    t.weapon=5; Check(t.Fire(null)&&t.combo==0&&t.energy==85,"burst");
    // Every weapon can win the survival, and none of them is much stronger than another
    double fast=1e9,slow=0;
    for(int g=0;g<Emitter.Defaults().Length;g++){
        var a=new Match(true,Emitter.Defaults());a.weapon=g;bool hold=a.guns[g].mode==FireMode.Hold;
        for(int i=0;i<90000&&!a.done;i++){
            a.Update(1.0/120);if(a.units.Exists(u=>u.stage==Stage.Warn&&u.next-u.age<30))a.Shield();
            if(a.energy<a.guns[g].cost+1)a.Reload();
            Unit v=a.units.Find(u=>u.stage!=Stage.Shield&&u.stage!=Stage.Spawn);if(v==null||a.cooldown>0)continue;
            if(!hold||a.charge>=0&&a.tick-a.charge>=72)a.Fire(v);else if(a.charge<0)a.Begin();
        }
        Console.WriteLine(a.guns[g].title+": "+a.tick/120+"s hp "+a.hp+" score "+a.score);
        Check(a.done&&a.outcome==1,"weapon "+a.guns[g].title);fast=Math.Min(fast,a.tick);slow=Math.Max(slow,a.tick);
    }
    Check(slow/fast<1.5,"weapon balance "+slow/fast);
    foreach(int d in Emitter.Duel)Check(d<Emitter.Defaults().Length,"duel weapon");
    t.weapon=0;
    while(!t.done){t.Update(.1);if(t.units.Count>0&&t.units[0].stage==Stage.Patrol)t.Fire(t.units[0]);}
    Check(t.outcome==1&&t.best>=10,"training");
    Console.WriteLine(checks+" checks passed");
 }
}
