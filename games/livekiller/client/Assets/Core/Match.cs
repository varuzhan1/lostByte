using System;
using System.Collections.Generic;

namespace Rift {
// Tap: one shot per press. Auto: fires while held. Burst: three rounds, one hit. Hold: steady the aim for 0.6 s, release to fire.
public enum FireMode { Tap, Auto, Burst, Hold }
[Serializable]
public class Emitter {
    public string title;
    public int magazine, power, cooldown;
    public FireMode mode;
    public Emitter(string name,int rounds,int damage,int ticks,FireMode trigger=FireMode.Tap) {
        title=name; magazine=rounds; power=damage; cooldown=ticks; mode=trigger;
    }
    public int Rounds { get { return mode==FireMode.Burst?3:1; } }
    // The duel server uses the same places and numbers: Room.DUEL.
    public static Emitter[] Defaults() {
        return new [] {
            new Emitter("Vesper",17,20,36),new Emitter("Marshal",6,40,78),
            new Emitter("Hornet",30,9,17,FireMode.Auto),new Emitter("Prism",50,8,15,FireMode.Auto),
            new Emitter("Sable",30,15,28,FireMode.Auto),new Emitter("Ranger",30,24,46,FireMode.Burst),
            new Emitter("Dune",20,24,44),new Emitter("Warden",30,27,52,FireMode.Burst),
            new Emitter("Bulwark",7,45,90),new Emitter("Sentinel",8,70,72,FireMode.Hold)};
    }
}

public enum Stage { Spawn, Patrol, Evade, Warn, Attack, Down, Rest }
public class Unit {
    public int kind,hp,age,flinch,turnAt,dartAt,since;
    public double x,y,z,vx,vy,vz,size,offset;
    public double gx,gy,gz;      // where it flies to
    public bool still;
    public int full;
    public int place=-1,until;   // the surface it sits on or flies to, and when it leaves
    public bool open;            // a boss shows its weak place
    public Stage stage;
    public Unit(int type,Balance b) {
        kind=type; hp=full=b.flyHealth[type]; size=b.flySize[type];
    }
    // A training target: it stands or sways and never bites.
    public void Sway() {
        age++;
        double t=age/120.0;
        x=offset+(still?0:Math.Sin(t*1.25+offset*.25)*2.6);
        y=still?.35*Math.Sin(offset*4):.74*Math.Sin(t*1.4+offset*2);
        z=still?5.2:4.7+.65*Math.Cos(t);
        z+=Math.Max(0,1-t)*3;
        if(flinch>0) { flinch--; x+=Math.Sin(flinch*Math.PI/24)*.28; }
        stage=age<40?Stage.Spawn:flinch>0?Stage.Evade:Stage.Patrol;
    }
}

public class Match {
    public readonly List<Unit> units=new List<Unit>();
    public readonly bool campaign;
    public readonly Emitter[] guns;
    public readonly Balance rules;
    public readonly int[] rounds;      // cartridges left in every weapon
    public int tick,level=1,hp,shots,hits,kills,score,combo,best,bites,outcome;
    public int points;                 // of the last shot, for the flying number
    public int cleared,spawned;        // flies of this level: destroyed, already in the air
    public int weapon,recharge,cooldown,charge=-1;
    public bool done;
    public const int Rate=120;
    protected const double Step120=1.0/Rate;
    protected readonly Random random;
    double pending;
    protected int spawnAt,attackAt,safeUntil,nextLevelAt=-1,turn;
    public Match(bool levels,Emitter[] config,Balance balance,int seed=1) {
        campaign=levels; guns=config; rules=balance; random=new Random(seed); hp=balance.health;
        rounds=new int[config.Length];
        for(int i=0;i<rounds.Length;i++)rounds[i]=config[i].magazine;
        if(campaign) Begin(1); else Target();
    }
    // For the missions of the story: the same flies and weapons, another director. Nothing starts by itself.
    protected Match(Emitter[] config,Balance balance,int seed) {
        campaign=true; guns=config; rules=balance; random=new Random(seed); hp=balance.health;
        rounds=new int[config.Length];
        for(int i=0;i<rounds.Length;i++)rounds[i]=config[i].magazine;
    }
    protected static int Ticks(double seconds) { return (int)Math.Round(seconds*Rate); }
    protected double Next(double from,double to) { return from+(to-from)*random.NextDouble(); }
    public virtual Level Now { get { return rules.levels[level-1]; } }
    public virtual int Levels { get { return rules.levels.Length; } }
    public int Ammo { get { return rounds[weapon]; } }
    public int ReloadTicks { get { return Ticks(rules.reloadSeconds); } }
    public int Multiplier { get { return Math.Min(rules.maxMultiplier,1+combo/rules.hitsPerStep); } }
    public bool Low { get { return hp>0&&hp<=rules.lowHealth; } }
    // Between two levels: from 0 to 1 while the picture of the next level is shown, otherwise -1.
    public double Passage { get { return nextLevelAt<0?-1:1-Math.Max(0,nextLevelAt-tick)/(double)Ticks(rules.levelPauseSeconds); } }

    void Begin(int number){
        level=number;cleared=spawned=0;nextLevelAt=-1;
        spawnAt=tick+(number==1?Ticks(1.6):Ticks(.3));attackAt=spawnAt+Ticks(Now.attackSeconds);
    }
    // Training: a still target, then a moving one; pairs of small targets in the last 20 seconds.
    void Target(){
        turn++;
        bool late=tick>=Ticks(rules.trainingSeconds-20);
        for(int i=0;i<(late?2:1);i++){
            Unit u=new Unit(0,rules);
            u.offset=Math.Sin(turn*2.3)*1.3+(late?(i*2-1)*1.4:0);
            u.still=!late&&turn%2==1;
            if(late)u.size*=.8;
            u.Sway(); units.Add(u);
        }
    }
    void Spawn(){
        Level l=Now;int kind=1,sum=0;
        foreach(int m in l.mix)sum+=m;
        int pick=random.Next(sum);
        for(int i=0;i<l.mix.Length;i++){pick-=l.mix[i];if(pick<0){kind=i+1;break;}}
        if(l.boss&&spawned==l.flies-1)kind=4;
        Unit u=new Unit(kind,rules);
        u.offset=Next(-3,3);
        // It comes from the depth of the scene, never out of nowhere in front of the player.
        double a=Next(-.55,.55),d=l.far+3;
        u.x=Math.Sin(a)*d;u.z=Math.Cos(a)*d;u.y=Next(-.5,1.4);
        Aim(u);u.dartAt=l.dodgeSeconds>0?Ticks(l.dodgeSeconds*Next(.5,1.3)):int.MaxValue;
        units.Add(u);spawned++;spawnAt=tick+Ticks(l.spawnSeconds*Next(.8,1.2));
    }
    protected virtual void Aim(Unit u){
        Level l=Now;double d=Next(l.near,l.far)+(u.kind==4?.8:0),a=Next(-.5,.5);
        u.gx=Math.Sin(a)*d;u.gz=Math.Cos(a)*d;u.gy=Next(-.17,.23)*d;
        u.turnAt=u.age+Ticks(Next(1.2,2.8));
    }
    public void Update(double seconds){
        if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds)) return;
        pending+=Math.Min(.25,seconds)*Rate;
        while(pending>=.99999999&&!done) {pending--; Step();}
    }
    void Step(){
        tick++;
        if(cooldown>0) cooldown--;
        if(recharge>0&&--recharge==0) rounds[weapon]=guns[weapon].magazine;
        if(charge>=0&&tick-charge>480) charge=-1;
        if(!campaign){
            if(tick>=Ticks(rules.trainingSeconds)){done=true;outcome=hits>=rules.trainingGoal?1:-1;return;}
            if(units.Count==0&&tick>=spawnAt) Target();
            foreach(Unit u in units)u.Sway();
            return;
        }
        Direct();
    }
    // Who comes and who attacks.
    protected virtual void Direct(){
        if(nextLevelAt>=0){if(tick>=nextLevelAt)Begin(level+1);return;}
        Level l=Now;
        if(units.Count==0&&spawnAt>tick+50&&spawned>0)spawnAt=tick+50;
        if(spawned<l.flies&&units.Count<l.active&&tick>=spawnAt&&!(l.boss&&spawned==l.flies-1&&units.Count>0)) Spawn();
        if(tick>=attackAt) Attack(l);
        foreach(Unit u in units){Fly(u,l);if(done)return;}
    }
    protected void Attack(Level l){
        int busy=0,ready=0;
        foreach(Unit u in units){
            if(u.stage==Stage.Warn||u.stage==Stage.Attack)busy++;
            else if(u.stage==Stage.Patrol&&u.age>150&&u.kind<5)ready++;
        }
        if(ready==0||busy>=l.attackers){attackAt=tick+12;return;}
        int pick=random.Next(ready);
        foreach(Unit u in units)if(u.stage==Stage.Patrol&&u.age>150&&u.kind<5&&pick--==0){u.place=-1;u.stage=Stage.Warn;u.since=u.age;break;}
        attackAt=tick+Ticks(l.attackSeconds*Next(.8,1.2));
    }
    protected void Fly(Unit u,Level l){
        u.age++;
        if(u.flinch>0)u.flinch--;
        if(u.stage==Stage.Spawn&&u.age>=40)u.stage=Stage.Patrol;
        double pace=l.speed*(u.kind==2?.85:u.kind==3?1.2:u.kind==4?.8:1),turn=l.agility;
        double distance=Math.Sqrt(u.x*u.x+u.y*u.y+u.z*u.z);
        if(u.stage==Stage.Evade){
            if(u.age-u.since>30)u.stage=Stage.Patrol;
            pace*=2.4;turn*=3;
        }else if(u.stage==Stage.Patrol){
            if(u.age>=u.dartAt)Dart(u,l);
            double dx=u.gx-u.x,dy=u.gy-u.y,dz=u.gz-u.z;
            if(u.age>=u.turnAt||u.place<0&&dx*dx+dy*dy+dz*dz<.16)Aim(u);
        }else if(u.stage==Stage.Warn){
            pace*=.15;
            if(u.age-u.since>=Ticks(rules.warnSeconds))u.stage=Stage.Attack;
        }else if(u.stage==Stage.Attack){
            // Straight to the player along its own bearing, so it can be seen and shot on the way.
            u.gx=u.x*.2;u.gy=u.y*.2;u.gz=u.z*.2;pace=rules.lungeSpeed;turn=9;
            if(distance<(u.kind==4?1.6:1.0)){Bite(l,u);if(done)return;Aim(u);u.stage=Stage.Patrol;u.vx=-u.vx;u.vy=.8;u.vz=-u.vz*.6;}
        }
        double tx=u.gx-u.x,ty=u.gy-u.y,tz=u.gz-u.z,far=Math.Max(.001,Math.Sqrt(tx*tx+ty*ty+tz*tz)),k=Math.Min(1,turn*Step120);
        if(u.stage==Stage.Spawn||u.age<120)pace=Math.Max(pace,3);
        u.vx+=(tx/far*pace-u.vx)*k;u.vy+=(ty/far*pace-u.vy)*k;u.vz+=(tz/far*pace-u.vz)*k;
        // Two flies do not hide each other for long.
        foreach(Unit o in units){
            if(o==u)continue;
            double sx=u.x/u.z-o.x/o.z,sy=u.y/u.z-o.y/o.z,s=Math.Sqrt(sx*sx+sy*sy),r=.72*(u.size/u.z+o.size/o.z);
            if(s<r){double f=20*Step120*(1-s/r);if(s<.001){sx=u.offset<o.offset?-1:1;s=1;}u.vx+=sx/s*f;u.vy+=sy/s*f;}
        }
        u.x+=u.vx*Step120;u.y+=u.vy*Step120;u.z+=u.vz*Step120;
        if(u.z<.6)u.z=.6;
    }
    protected void Dart(Unit u,Level l){
        double a=Next(0,2*Math.PI),d=Math.Max(2,u.z);
        double x=Math.Max(-.52*d,Math.Min(.52*d,u.x+Math.Cos(a)*1.9)),y=Math.Max(-.18*d,Math.Min(.26*d,u.y+Math.Sin(a)*1.1));
        u.place=-1;u.gx=x;u.gy=y;u.gz=u.z+Next(-.4,.4);u.stage=Stage.Evade;u.since=u.age;u.turnAt=u.age+30;
        u.dartAt=l.dodgeSeconds>0?u.age+Ticks(l.dodgeSeconds*Next(.7,1.3)):int.MaxValue;
    }
    protected virtual int Damage(Emitter gun,Unit target){return gun.power;}
    protected virtual void Missed(){}
    protected virtual void Bite(Level l,Unit u){
        if(tick<safeUntil)return;      // a short protection: two flies cannot bite in the same moment
        hp=Math.Max(0,hp-l.bite);bites++;safeUntil=tick+Ticks(rules.protectionSeconds);
        if(hp==0){done=true;outcome=-1;}
    }
    public bool Protected { get { return tick<safeUntil; } }
    public void Choose(int gun){weapon=gun;recharge=0;charge=-1;}      // an interrupted reload gives nothing
    public bool Reload(){
        if(done||recharge>0||rounds[weapon]>=guns[weapon].magazine) return false;
        recharge=ReloadTicks;charge=-1;return true;
    }
    public bool Begin(){
        if(done||recharge>0||cooldown>0||rounds[weapon]<=0) return false;
        charge=tick;return true;
    }
    // target: the fly whose body is exactly on the line of the shot, or null.
    public bool Fire(Unit target){
        if(guns[weapon].mode==FireMode.Hold&&(charge<0||tick-charge<72||tick-charge>480)) {charge=-1;return false;}
        if(!Begin())return false;
        charge=-1;points=0;
        Emitter gun=guns[weapon];
        rounds[weapon]=Math.Max(0,rounds[weapon]-gun.Rounds); cooldown=gun.cooldown;shots++;
        if(target==null||!units.Contains(target)||target.stage==Stage.Spawn){
            combo=0;Missed();return true;
        }
        hits++;combo++;best=Math.Max(combo,best);
        target.hp-=Damage(gun,target); target.flinch=24;
        bool dead=target.hp<=0;
        points=(rules.hitPoints+(dead?rules.killPoints:0))*Multiplier;score+=points;
        if(!dead){
            if(campaign&&target.stage==Stage.Patrol&&target.kind<4)Dart(target,Now);
            return true;
        }
        target.stage=Stage.Down;units.Remove(target);kills++;
        if(!campaign){if(units.Count==0)spawnAt=tick+18;}else Killed(target);
        return true;
    }
    protected virtual void Killed(Unit target){
        if(++cleared<Now.flies)return;
        if(level==Levels){done=true;outcome=1;return;}
        hp=Math.Min(rules.health,hp+rules.levelHeal);
        nextLevelAt=tick+Ticks(rules.levelPauseSeconds);
    }
}
}
