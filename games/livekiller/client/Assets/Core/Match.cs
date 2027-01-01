using System;
using System.Collections.Generic;

namespace Rift {
// Tap: one shot per press. Auto: fires while held. Burst: three rounds, one hit. Hold: steady the aim for 0.6 s, release to fire.
// Swing: no cartridges, a blow of the hand that reaches only near targets.
public enum FireMode { Tap, Auto, Burst, Hold, Swing }
[Serializable]
public class Emitter {
    public string title;
    public int magazine, power, cooldown;
    public FireMode mode;
    // Changed by the workshop only (Core/Shop.cs): shares of the usual time or kick. A duel always takes the numbers as they are.
    public double reload=1,kick=1,recover=1;
    public Emitter Copy(){return (Emitter)MemberwiseClone();}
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
    // The numbers 0..9 are used by the server, the sounds and old saves, so the fly swatter comes after them: LK-W00 has the number 10.
    public const int Swatter=10;
    public static Emitter[] Arsenal() {
        var all=new List<Emitter>(Defaults());all.Add(new Emitter("Fly Swatter",0,40,66,FireMode.Swing));return all.ToArray();
    }
}

public enum Stage { Spawn, Patrol, Evade, Warn, Attack, Down, Rest, Retreat }
public partial class Unit {
    public int kind,hp,age,flinch,turnAt,dartAt,since;
    public double x,y,z,vx,vy,vz,size,offset;
    public double gx,gy,gz;      // where it flies to
    public double wx,wy,wz;      // the velocity it wants now: a straight piece of the way or a short hover
    public int aimAt,fearAt=-1,calmAt;   // a new destination; the moment it takes fright; not before
    public bool locked;          // the last part of an attack: it does not follow the player any more
    public bool still;
    public Surface on;           // the surface it sits on
    public int mood;             // Calm, Angry or Sick: how it attacks
    public const int Calm=0,Angry=1,Sick=2,Gold=3,Armour=4,Medic=5,Ghost=6,Diver=7;
    public bool shell;           // of an armoured fly: the first hit only breaks it
    public bool eats;            // flies to the thing that is defended, or sits on it
    public bool Lands { get { return place>=0||eats||to!=null; } }
    public void Up(){place=-1;eats=false;to=null;}
    public Surface to;           // the surface it flies to, a plane of the room or a small piece of the relief
    public double hx,hy,hz;      // where its head points while it sits, along the surface
    public double creep;         // m/s on its feet
    public int stepAt,tookAt=-999,lostAt=-1;    // the next change of the walk; when it took off; when its surface was lost
    // How near a hasty player may come: every fly has its own courage, from .75 to 1.25 of the usual one.
    public double Courage { get { double k=offset*.37+9;return .75+.5*(k-Math.Floor(k)); } }
    public Perch Perch { get {
        if(stage==Stage.Rest)return Perch.Resting;
        if(age-tookAt<30&&(stage==Stage.Evade||stage==Stage.Patrol))return Perch.TakingOff;
        if(stage!=Stage.Patrol||!Lands)return Perch.Flying;
        double dx=gx-x,dy=gy-y,dz=gz-z;return dx*dx+dy*dy+dz*dz<.28*.28?Perch.Landing:Perch.Approaching;
    } }
    // Its senses, see Sense.cs: the thing before it, the way along it, the last good place.
    public bool near,solid,safe,hid,blind;
    public int turn,nearSince,senseAt,markAt,tried,backing;
    public double sx,sy,sz,bx,by,bz,nx,ny,nz,tx,ty,tz,ox,oy,oz,mx,my,mz;
    public bool cloak;           // a boss that hides like a ghost
    // How much of it cannot be seen, 0 to 1. Always in full view while it threatens and after a hit.
    public double Veil { get {
        if(mood!=Ghost&&!cloak||stage==Stage.Warn||stage==Stage.Attack||stage==Stage.Down||flinch>0)return 0;
        double t=(age/120.0+offset+9)%5.2-3.0;return t<0?0:Math.Min(1,Math.Min(t,2.2-t)/.35);
    } }
    public int nearAt;           // when it last came within reach of the hand
    public bool blindSide;       // the attack began outside the view: the warning is longer
    public Unit home;            // the nest it came from
    public int brood;            // flies that a nest can still let out
    public int full,skin;        // skin: which model is drawn, usually the same as the kind
    public int place=-1,until;   // the surface it sits on or flies to, and when it leaves
    public int looseAt=-1;       // the moment when the surface of a nest was lost, -1: it holds
    public bool open;            // a boss shows its weak place
    public Stage stage;
    public Unit(int type,Balance b) {
        kind=skin=type; hp=full=b.flyHealth[type]; size=b.flySize[type];
    }
    // A training target: it stands or sways and never bites. far: how many metres away.
    public void Sway(double far) {
        age++;
        double t=age/120.0;
        x=offset*far*.3+(still?0:Math.Sin(t*1.25+offset*.25)*far*.42);
        y=still?far*.07*Math.Sin(offset*4):far*.13*Math.Sin(t*1.4+offset*2);
        z=still?far:far*(.94+.10*Math.Cos(t));
        z+=Math.Max(0,1-t)*1.2;
        if(flinch>0) { flinch--; x+=Math.Sin(flinch*Math.PI/24)*far*.06; }
        stage=age<40?Stage.Spawn:flinch>0?Stage.Evade:Stage.Patrol;
    }
}

public partial class Match {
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
    public readonly Grade grade;       // chosen before the start, never changed during a game
    readonly Level[] levels;
    protected int spawnAt,attackAt,safeUntil,nextLevelAt=-1,turn;
    // The player in the frame of the room: metres, y up. The flies live in the same frame and do not know where the camera looks.
    public double px,py,pz,pvx,pvy,pvz;
    protected readonly double[] look={1,0,0,0,1,0,0,0,1};      // right, up, forward: only for the swing of the hand
    public double lens=1;                            // how much narrower the camera of the phone is than the one the hand is drawn for
    bool placed;
    // Real or virtual walls: nobody flies through them.
    public List<Surface> walls=new List<Surface>();
    public void Stand(double x,double y,double z,double seconds){
        if(placed&&seconds>0){
            double dx=x-px,dy=y-py,dz=z-pz,k=1-Math.Exp(-seconds/.12);
            // A jump is a correction of the tracking, not a step.
            if(dx*dx+dy*dy+dz*dz>.09)pvx=pvy=pvz=0;
            else{pvx+=(dx/seconds-pvx)*k;pvy+=(dy/seconds-pvy)*k;pvz+=(dz/seconds-pvz)*k;}
        }
        px=x;py=y;pz=z;placed=true;
    }
    // The player has chosen a new middle of the room: the living flies come in again around it.
    public virtual void Forget(){
        px=py=pz=pvx=pvy=pvz=0;placed=false;walls.Clear();
        foreach(Unit u in units){u.Up();u.stage=Stage.Patrol;u.locked=u.open=false;u.fearAt=-1;Enter(u,Now);}
    }
    public void Face(double rx,double ry,double rz,double ux,double uy,double uz,double fx,double fy,double fz){
        look[0]=rx;look[1]=ry;look[2]=rz;look[3]=ux;look[4]=uy;look[5]=uz;look[6]=fx;look[7]=fy;look[8]=fz;
    }
    protected double Far(Unit u){double x=u.x-px,y=u.y-py,z=u.z-pz;return Math.Sqrt(x*x+y*y+z*z);}
    public Match(bool waves,Emitter[] config,Balance balance,int seed=1,Grade hard=null) {
        campaign=waves; guns=config; rules=balance; random=new Random(seed);own=new Random(seed^0x5a17); hp=balance.health;
        grade=hard??balance.Middle;levels=new Level[balance.levels.Length];
        for(int i=0;i<levels.Length;i++)levels[i]=balance.levels[i].With(grade);
        rounds=new int[config.Length];
        for(int i=0;i<rounds.Length;i++)rounds[i]=config[i].magazine;
        if(campaign){kits=Math.Min(balance.kitMost,grade.kitStart);Begin(1);}else Target();
    }
    // For the missions of the story: the same flies and weapons, another director. Nothing starts by itself.
    protected Match(Emitter[] config,Balance balance,int seed,Grade hard) {
        campaign=true; guns=config; rules=balance; random=new Random(seed);own=new Random(seed^0x5a17); hp=balance.health;
        grade=hard??balance.Middle;kits=Math.Min(balance.kitMost,grade.kitStart);
        rounds=new int[config.Length];
        for(int i=0;i<rounds.Length;i++)rounds[i]=config[i].magazine;
    }
    protected static int Ticks(double seconds) { return (int)Math.Round(seconds*Rate); }
    protected double Next(double from,double to) { return from+(to-from)*random.NextDouble(); }
    public virtual Level Now { get { return levels[level-1]; } }
    public virtual int Levels { get { return rules.levels.Length; } }
    public bool Swings { get { return guns[weapon].mode==FireMode.Swing; } }
    public int Ammo { get { return Swings?1:rounds[weapon]; } }
    public int ReloadTicks { get { return Math.Max(1,Ticks(rules.reloadSeconds*guns[weapon].reload)); } }
    public int Multiplier { get { return Math.Min(rules.maxMultiplier,1+combo/rules.hitsPerStep); } }
    public bool Low { get { return hp>0&&hp<=rules.lowHealth; } }
    // Between two levels: from 0 to 1 while the picture of the next level is shown, otherwise -1.
    public double Passage { get { return nextLevelAt<0?-1:1-Math.Max(0,nextLevelAt-tick)/(double)Ticks(rules.levelPauseSeconds); } }

    // ---------- first aid ----------
    public int kits,healed;            // in stock; how many were used
    public int bonuses;                // side goals: a series of hits without a miss, once in a room or a level
    protected bool bonusTaken;
    public int Streak { get { return Swings?(grade.streak+1)/2:grade.streak; } }
    public bool BonusOpen { get { return campaign&&!bonusTaken&&!done; } }
    public bool CanHeal { get { return !done&&hp>0&&hp<rules.health&&Aid>0; } }
    public bool Heal(){
        if(!CanHeal)return false;
        if(kits>0)kits--;else{bag--;owedKits++;}healed++;hp=Math.Min(rules.health,hp+rules.kitHeal);return true;
    }
    public void Pack(int n){if(!Fragile)Gain(n);}      // medkits that the player brings along
    protected void Gain(int n){kits=Math.Max(0,Math.Min(rules.kitMost,kits+n));}
    // Nothing moves while this is true: between two rooms, or when the player has left the place of the fight.
    public virtual bool Held { get { return false; } }
    // The one and only end of a game: whatever happens later in the same moment changes nothing.
    protected void End(int result){if(done)return;done=true;outcome=result;charge=swing=-1;recharge=0;}
    // After a pause or a lost camera: attacks that had begun are broken off and the player gets a moment to look around.
    public virtual void Settle(){
        if(!campaign||done)return;
        foreach(Unit u in units)if(u.kind<5&&(u.stage==Stage.Warn||u.stage==Stage.Attack||u.hunt))Leave(u,Now);
        safeUntil=Math.Max(safeUntil,tick+Ticks(rules.returnSeconds));attackAt=Math.Max(attackAt,tick+Ticks(rules.returnSeconds*1.5));
    }

    void Begin(int number){
        bonusTaken=false;
        level=number;cleared=spawned=0;nextLevelAt=-1;
        spawnAt=tick+(number==1?Ticks(1.6):Ticks(.3));attackAt=spawnAt+Ticks(Now.attackSeconds);
    }
    // Training: a still target, then a moving one; pairs of small targets in the last 20 seconds.
    double targetFar=2.3;
    void Target(){
        turn++;
        bool late=tick>=Ticks(rules.trainingSeconds-20);
        for(int i=0;i<(late?2:1);i++){
            Unit u=new Unit(0,rules);
            u.offset=Math.Sin(turn*2.3)*1.3+(late?(i*2-1)*1.4:0);
            u.still=!late&&turn%2==1;
            if(late)u.size*=.8;
            u.Sway(targetFar); units.Add(u);
        }
    }
    protected int Kind(Level l){
        int sum=0;foreach(int m in l.mix)sum+=m;
        int pick=random.Next(sum);
        for(int i=0;i<l.mix.Length;i++){pick-=l.mix[i];if(pick<0)return i;}
        return 0;
    }
    void Spawn(){
        Level l=Now;
        Unit u=new Unit(l.boss&&spawned==l.flies-1?4:Kind(l),rules);
        Nature(u,l);Enter(u,l);units.Add(u);spawned++;spawnAt=tick+Ticks(l.spawnSeconds*Next(.8,1.2));
    }
    protected void Nature(Unit u,Level l){
        if(u.kind>3)return;
        if(l.wild>0&&l.breeds!=null){int breed=Species(l);if(breed>0){Become(u,breed);Change(u,l);return;}}
        double r=random.NextDouble();u.mood=r<l.sick?Unit.Sick:r<l.sick+l.angry?Unit.Angry:Unit.Calm;
        // The rare kinds. A level without them asks for no further random number.
        if(l.special>0&&l.kinds!=null&&random.NextDouble()<l.special){int sum=0;foreach(int k in l.kinds)sum+=k;int pick=random.Next(Math.Max(1,sum));for(int i=0;i<l.kinds.Length;i++){pick-=l.kinds[i];if(pick<0){u.mood=Unit.Gold+i;break;}}}
        if(fest!=null){
            if(fest.sick>0&&u.mood==Unit.Calm&&random.NextDouble()<fest.sick)u.mood=Unit.Sick;
            if(fest.gold>0&&random.NextDouble()<fest.gold)u.mood=Unit.Gold;
        }
        if(u.mood==Unit.Sick){u.size*=1.12;u.hp=u.full=u.hp+rules.sickHealth;}
        if(u.mood==Unit.Armour){u.size*=1.1;u.shell=true;}
        if(u.mood==Unit.Diver)u.size*=.92;
        if(u.mood==Unit.Calm)Change(u,l);
    }
    protected virtual void Change(Unit u,Level l){}
    // One of the five rare mutations, see Plague.twists.
    public void Alter(Unit u,int twist){
        var t=rules.plague.twists[twist-1];u.twist=twist;u.size*=t.size;u.hp=u.full=Math.Max(1,(int)Math.Round(u.full*t.hp));
    }
    public Twist TwistOf(Unit u){return u.twist>0?rules.plague.twists[u.twist-1]:null;}
    // What the creatures tell each other and what they do to the room: only a mission has it, see Outbreak.cs.
    protected double mercy;                      // 0 to 1: help for a player in trouble
    public double Mercy { get { return mercy; } }
    protected virtual void Tell(Signal s,double x,double y,double z,double reach,Unit from){}
    protected virtual void Foul(Unit u,double x,double y,double z){}
    protected virtual void Carry(Unit u){}
    protected virtual double Taste(Unit u,double x,double y,double z,double edge){return 0;}
    public Fest fest;                  // what is special today, set before the start
    protected Temper Of(Unit u){return u.breed>0?u.kin.attack:rules.tempers[u.mood];}
    // The side a new fly comes from.
    protected virtual double Entry(Level l){return Next(-1,1)*Around(l);}
    // The part of the circle around the player that a level uses, to each side of the first direction.
    protected static double Around(Level l){return Math.PI*(l.around<=0?1:Math.Min(1,l.around));}
    // It comes from the edge of the room at any side.
    protected void Enter(Unit u,Level l){
        if(u.Crawls){if(Emerge(u,l))return;if(u.kind==4&&!Shut(Parasite)){Become(u,Parasite);}else Plainly(u);}      // no ground has been found: something with wings comes
        if(u.Chief)u.next=tick+Ticks(4);
        u.offset=Next(-3,3);
        double a=Entry(l),d=l.far+.5;
        u.gx=px+Math.Sin(a)*d;u.gy=py+Next(-.4,.8);u.gz=pz+Math.Cos(a)*d;Inside(u);
        u.x=u.gx;u.y=u.gy;u.z=u.gz;u.safe=u.near=false;u.turn=own.Next(120);
        Aim(u);u.dartAt=l.dodgeSeconds>0?Ticks(l.dodgeSeconds*Next(.5,1.3)):int.MaxValue;
    }
    // Now and then a fly is curious and comes near; to a player with a swatter much more often, so nobody has to walk.
    protected virtual void Aim(Unit u){
        Level l=Now;double close=Math.Max(l.close,Swings?.6:0);
        // With the swatter every fly comes within reach after a while: a mission never waits for a fly that keeps away.
        bool near=u.kind<4&&(random.NextDouble()<close||Swings&&u.age-u.nearAt>Ticks(8));
        if(near)u.nearAt=u.age;
        double d=near?Next(.6,1.05):Next(l.near,l.far),a;
        if(near){a=Math.Atan2(u.x-px,u.z-pz)+Next(-.7,.7);}      // it does not cross the head of the player on its way
        else a=Next(-1,1)*Around(l);
        u.gx=px+Math.Sin(a)*d;u.gz=pz+Math.Cos(a)*d;u.gy=py+Next(-.28,.32)*Math.Min(d,1.8);
        Inside(u);u.aimAt=u.age+Ticks(Next(2.0,4.0));u.turnAt=u.age;
        if(u.breed>0)Roam(u,l);
    }
    // The way from the player to the destination ends before a wall.
    protected void Inside(Unit u){
        const double gap=.22;
        foreach(Surface s in walls){
            double a=s.Side(px,py,pz),b=s.Side(u.gx,u.gy,u.gz);
            if(a*b>0&&Math.Abs(b)>=gap||Math.Abs(a)<.02)continue;
            double k=a*b>0?1:a/(a-b);
            if(!s.Covers(px+(u.gx-px)*k,py+(u.gy-py)*k,pz+(u.gz-pz)*k,.15))continue;
            double want=Math.Sign(a)*Math.Min(gap,Math.Abs(a)*.5)-b;
            u.gx+=s.nx*want;u.gy+=s.ny*want;u.gz+=s.nz*want;
        }
        Open(u);
    }
    // The body itself: the wall stops it and turns it back.
    protected void Bounce(Unit u){
        double gap=u.Lands?.005:.05+u.size*.5;      // a landing fly may touch the wall
        if(u.age-u.tookAt<30)gap*=(u.age-u.tookAt)/30.0;      // and one that takes off leaves it without a jump
        foreach(Surface s in walls){
            double a=s.Side(px,py,pz),b=s.Side(u.x,u.y,u.z);if(Math.Abs(a)<.02)continue;
            // Under a table there is room: a fly stays on its own side of it and is not pushed up through the wood.
            if(s.place==Place.Table&&a*b<0){if(Math.Abs(b)>=gap||u.Lands&&s==u.to)continue;a=b;}
            double d=a>0?b:-b,sign=a>0?1:-1;
            if(d>=gap||d<(probe!=null?-.15:-1.2)||!s.Covers(u.x,u.y,u.z,.1))continue;
            // Behind the wall by a new measurement: it comes back in a moment and does not jump. With the relief it can only have come through a door.
            double push=Math.Min(gap-d,3*Step120)*sign;
            u.x+=s.nx*push;u.y+=s.ny*push;u.z+=s.nz*push;
            double v=(u.vx*s.nx+u.vy*s.ny+u.vz*s.nz)*sign;
            if(v<0){v*=1.4*sign;u.vx-=s.nx*v;u.vy-=s.ny*v;u.vz-=s.nz*v;}
            double w=(u.wx*s.nx+u.wy*s.ny+u.wz*s.nz)*sign;
            if(w<0){w*=1.6*sign;u.wx-=s.nx*w;u.wy-=s.ny*w;u.wz-=s.nz*w;}
        }
    }
    public void Update(double seconds){
        if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds)) return;
        pending+=Math.Min(.25,seconds)*Rate;
        if(Held){pending=0;return;}
        while(pending>=.99999999&&!done&&!Held) {pending--; Step();}
    }
    void Step(){
        tick++;
        if(cooldown>0) cooldown--;
        if(recharge>0&&--recharge==0) rounds[weapon]=guns[weapon].magazine;
        if(charge>=0&&tick-charge>480) charge=-1;
        if(swing>=0){Sweep();if(done||Held)return;}
        if(!campaign){
            if(tick>=Ticks(rules.trainingSeconds)){End(hits>=rules.trainingGoal?1:-1);return;}
            if(units.Count==0&&tick>=spawnAt) Target();
            targetFar+=((Swings?.85:2.3)-targetFar)*.02;foreach(Unit u in units)u.Sway(targetFar);
            return;
        }
        Notice();Direct();if(!done&&!Held&&tick%60==0)Rescue();
    }
    // Who comes and who attacks.
    protected virtual void Direct(){
        if(nextLevelAt>=0){if(tick>=nextLevelAt)Begin(level+1);return;}
        Level l=Now;
        if(units.Count==0&&spawnAt>tick+50&&spawned>0)spawnAt=tick+50;
        if(spawned<l.flies&&units.Count<l.active&&tick>=spawnAt&&!(l.boss&&spawned==l.flies-1&&units.Count>0)) Spawn();
        if(tick>=attackAt) Attack(l);
        foreach(Unit u in units){if(!Beast(u,l))Fly(u,l);if(done)return;}
        Ail();
        Spend();
    }
    protected void Attack(Level l){
        int busy=0;double ready=0;
        foreach(Unit u in units){
            if(u.stage==Stage.Warn||u.stage==Stage.Attack||u.hunt)busy++;
            else ready+=Will(u);
        }
        if(ready<=0||busy>=l.attackers){attackAt=tick+12;return;}
        double pick=random.NextDouble()*ready;
        foreach(Unit u in units){double w=Will(u);if(w<=0||(pick-=w)>0)continue;if(u.Crawls){u.hunt=true;u.huntAt=u.age;u.stuck=0;break;}u.Up();u.style=0;u.hurt=0;u.stage=Stage.Warn;Called(u);break;}
        attackAt=tick+Ticks(l.attackSeconds*Next(.8,1.2)*(1+.5*mercy));
    }
    // How much a fly wants to attack now; never through a wall or a table that the phone has found.
    double Will(Unit u){return u.stage==Stage.Patrol&&u.age>150&&u.kind<5&&!u.hunt&&!u.Chief&&(tick>=u.shyUntil||u.shown)&&Far(u)<Detect&&(u.Crawls||!Blocked(u))?Of(u).will*(u.keenUntil>tick?4:1)*(u.twist>0?TwistOf(u).will:1):0;}
    bool Seen(Unit u){double x=u.x-px,y=u.y-py,z=u.z-pz;return x*look[6]+y*look[7]+z*look[8]>.72*Far(u);}
    public bool Blocked(Unit u){
        if(u.hid)return true;
        foreach(Surface s in walls){
            double a=s.Side(px,py,pz),b=s.Side(u.x,u.y,u.z);if(a*b>=0||Math.Abs(a)<.02||Math.Abs(b)<.02)continue;
            double k=a/(a-b);if(s.Covers(px+(u.x-px)*k,py+(u.y-py)*k,pz+(u.z-pz)*k,0))return true;
        }
        return false;
    }
    // The time of a warning: never shorter than a person needs to answer, longer for an attack from behind.
    public double Warning(Unit u){return Math.Max(rules.reactSeconds,Of(u).warn)*(u.blindSide?rules.behindPart:1)*(1+.35*mercy);}
    // Those who do not fly as flies do.
    protected bool Beast(Unit u,Level l){if(u.Crawls)Crawl(u,l);else if(u.breed==Parasite)Drift(u,l);else return false;return true;}
    double Pace(Unit u){return (u.breed>0?u.kin.speed:Pace(u.kind))*(u.rageUntil>tick?1.25:1)*u.Vigour*(u.twist>0?TwistOf(u).speed:1);}
    protected static double Pace(int kind){return kind==1?1.1:kind==2?.95:kind==3?1.25:kind==4?.75:1;}
    // How hard it is to turn: a horsefly draws wide curves, a bluebottle is nervous. Attacks and their warnings stay the same for all.
    public static double Mass(Unit u){return u.breed>0?u.kin.mass:(u.kind==1?.95:u.kind==2?1.4:u.kind==3?.8:u.kind==4?1.6:1)*(u.mood==Unit.Sick||u.mood==Unit.Armour?1.15:1);}
    // A found surface between the fly and its destination, the nearest one. Asked only when a new piece of the way begins.
    Surface Barrier(Unit u,double gx,double gy,double gz,out double at){
        Surface best=null;at=2;
        foreach(Surface s in walls){
            double a=s.Side(u.x,u.y,u.z),b=s.Side(gx,gy,gz);if(a*b>=0||Math.Abs(a)<.02||Math.Abs(b)<.02)continue;
            double k=a/(a-b);if(k<at&&s.Covers(u.x+(gx-u.x)*k,u.y+(gy-u.y)*k,u.z+(gz-u.z)*k,.05)){at=k;best=s;}
        }
        return best;
    }
    // Around the nearest free edge of a table or a cupboard instead of along its surface. Returns false when there is nothing to avoid.
    public int detours;
    bool Detour(Unit u,ref double x,ref double y,ref double z){
        double k;Surface s=Barrier(u,u.gx,u.gy,u.gz,out k);if(s==null)return Around(u,ref x,ref y,ref z);
        double cx=u.x+x*k-s.x,cy=u.y+y*k-s.y,cz=u.z+z*k-s.z,la=Math.Sqrt(s.ax*s.ax+s.ay*s.ay+s.az*s.az),lb=Math.Sqrt(s.bx*s.bx+s.by*s.by+s.bz*s.bz);
        double p=(cx*s.ax+cy*s.ay+cz*s.az)/la,q=(cx*s.bx+cy*s.by+cz*s.bz)/lb,gap=.18+u.size,best=1e9,tx=0,ty=0,tz=0;
        for(int i=0;i<4;i++){
            double a=i==0?la+gap:i==1?-la-gap:p,b=i==2?lb+gap:i==3?-lb-gap:q,go=Math.Abs(a-p)+Math.Abs(b-q);if(go>=best||go>3)continue;
            double ex=s.x+s.ax*a/la+s.bx*b/lb,ey=s.y+s.ay*a/la+s.by*b/lb,ez=s.z+s.az*a/la+s.bz*b/lb,free;
            if(Barrier(u,ex,ey,ez,out free)!=null)continue;
            best=go;tx=ex-u.x;ty=ey-u.y;tz=ez-u.z;
        }
        if(best>1e8)return false;
        x=tx;y=ty;z=tz;detours++;return true;
    }
    // Straight pieces joined by quick turns, short hovers and small corrections: that is how real flies cross a room.
    void Turn(Unit u,double pace){
        double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;
        if(u.to!=null){
            // It comes down on a place from above it, not along the wall.
            double nx,ny,nz;Out(u.to,out nx,out ny,out nz);double k=x*nx+y*ny+z*nz,q=Math.Sqrt(Math.Max(0,x*x+y*y+z*z-k*k)),up=Math.Min(.16,q*.5);x+=nx*up;y+=ny*up;z+=nz*up;
        }
        bool aside=Detour(u,ref x,ref y,ref z);
        double d=Math.Max(.001,Math.Sqrt(x*x+y*y+z*z));
        bool landing=u.Lands;
        if(!landing&&random.NextDouble()<.26){u.wx=u.wy=u.wz=0;u.turnAt=u.age+Ticks(Next(.15,1.0));return;}
        double wide=landing||aside?.12:Math.Min(1.15,.35+d*.5),a=Next(-wide,wide),c=Math.Cos(a),s=Math.Sin(a);
        double fx=(x*c+z*s)/d,fz=(z*c-x*s)/d,fy=y/d+(landing?0:Next(-.35,.35)),n=Math.Max(1e-6,Math.Sqrt(fx*fx+fy*fy+fz*fz));      // no free way at all: it stays, and does not vanish
        pace*=landing?.9:Next(.55,1.25);
        u.wx=fx/n*pace;u.wy=fy/n*pace;u.wz=fz/n*pace;
        u.turnAt=u.age+Ticks(landing?.12:Next(.22,.8));
    }
    protected const double Reach=.30;      // how near a fly must come to bite, without the half of its body
    protected bool Frightened(Unit u){
        double far=Far(u);
        if(u.fearAt<0&&u.age>=u.calmAt&&far<2.4&&far>.01){
            // Only steps of the player count: neither the turn of the phone nor the own flight of the fly.
            double toward=(pvx*(u.x-px)+pvy*(u.y-py)+pvz*(u.z-pz))/far;
            // A slow hand comes nearer than a quick one.
            if(toward>.5&&toward<6&&far<1.6*u.Courage*Math.Min(1.2,.75+.25*toward))Scare(u,.12,.34);
        }
        if(u.fearAt<0||u.age<u.fearAt)return false;
        u.fearAt=-1;return true;
    }
    void Scare(Unit u,double from,double to){u.fearAt=u.age+Ticks(Next(from,to));u.calmAt=u.fearAt+Ticks(Next(1.6,3.2));}
    // A shot past a fly may frighten it: o is the start of the shot, d its direction of length 1.
    public void Alarm(double ox,double oy,double oz,double dx,double dy,double dz){
        double brave=Now.dodgeSeconds>0?.55:.2;
        foreach(Unit u in units){
            if(u.kind>=4||u.fearAt>=0||u.age<u.calmAt||u.stage!=Stage.Patrol&&u.stage!=Stage.Rest)continue;
            double x=u.x-ox,y=u.y-oy,z=u.z-oz,t=x*dx+y*dy+z*dz;if(t<0)continue;
            x-=dx*t;y-=dy*t;z-=dz*t;
            if(x*x+y*y+z*z<.35*.35&&random.NextDouble()<brave)Scare(u,.06,.28);
        }
    }
    protected void Fly(Unit u,Level l){
        u.age++;
        if(u.flinch>0)u.flinch--;
        Mend(u);
        if(u.stage==Stage.Spawn&&u.age>=40)u.stage=Stage.Patrol;
        double pace=l.speed*Pace(u),push=l.agility*4,far=Far(u),half=u.size*.5;
        if(u.stage==Stage.Patrol||u.stage==Stage.Evade)if(Frightened(u))Dart(u,l,true);
        if(u.stage==Stage.Evade){
            push=Math.Max(16,push*2.4);
            if(u.age-u.since>Ticks(.26)){u.stage=Stage.Patrol;u.turnAt=u.age;}
        }else if(u.stage==Stage.Patrol){
            if(u.age>=u.dartAt&&!u.Lands)Dart(u,l,false);
            else{
                double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;
                if(u.age>=u.aimAt||!u.Lands&&x*x+y*y+z*z<.05){
                    // It watches the place for a moment, then goes on.
                    if(u.age<u.aimAt&&u.kind<4){u.wx=u.wy=u.wz=0;u.turnAt=u.age+Ticks(Next(.4,1.3));u.aimAt=u.turnAt;u.gx=u.x+9;}
                    else Aim(u);
                }
                if(u.age>=u.turnAt)Turn(u,pace);
                if(u.Lands){
                    // It brakes before it touches the place.
                    x=u.gx-u.x;y=u.gy-u.y;z=u.gz-u.z;double most=.20+2.1*Math.Sqrt(x*x+y*y+z*z),w=Math.Sqrt(u.wx*u.wx+u.wy*u.wy+u.wz*u.wz);
                    if(w>most){u.wx*=most/w;u.wy*=most/w;u.wz*=most/w;}
                }
            }
        }else if(u.stage==Stage.Warn){
            // It hangs in the air opposite the player, comes up to its distance and gathers itself.
            // Outside the picture it first flies around into it: only then the warning begins.
            if(Tired(u)||tick-u.clearAt>Ticks(1.2)){Yield(u);Leave(u,l);Move(u,20,half);return;}
            double want=Math.Min(l.near,Ready+half),k=(want-far)*2.2/Math.Max(.01,far);
            if(!(u.breed==Wasp&&u.style==0)&&Come(u,Math.Max(want,1.05),2.4)){Move(u,20,half);return;}
            u.wx=(u.x-px)*k;u.wy=(u.y-py)*k*.6;u.wz=(u.z-pz)*k;
            if(u.breed>0&&Poise(u,l,far)){Move(u,22,half);return;}
            double wait=Warning(u);
            if(u.age-u.since>=Ticks(wait)&&far<Math.Max(Lunge,want+.35)&&JustSeen(u)&&u.line){u.stage=Stage.Attack;u.locked=false;u.since=u.age;}
        }else if(u.stage==Stage.Attack){
            push=26;double v=Of(u).speed;
            if(!u.locked){
                u.wx=(px-u.x)/far*v;u.wy=(py-.03-u.y)/far*v;u.wz=(pz-u.z)/far*v;
                if(far<v*.45)u.locked=true;      // from here it cannot turn any more: a step aside saves the player
            }
            if(u.age-u.since>Ticks(2.2)||far>3.2)Leave(u,l);
            // The player has turned away before the last piece: it comes into the picture again instead of biting the back of the head.
            else if(tick-u.seenAt>Ticks(GraceSeconds)&&far>Of(u).range+half+.12&&!Tired(u)){u.stage=Stage.Warn;u.locked=false;u.since=u.age;}
            else if(far<Of(u).range+half){Bite(l,u);if(done)return;if(u.mood==Unit.Diver){u.stage=Stage.Down;spent.Add(u);return;}Leave(u,l);}
            else if(u.locked&&(u.x-px)*u.wx+(u.y-py)*u.wy+(u.z-pz)*u.wz>0){missed++;Leave(u,l);}
        }else if(u.stage==Stage.Retreat){
            push=20;
            if(u.age-u.since>Ticks(.9))u.wx=u.wy=u.wz=0;      // away, then it rests in the air
            if(u.age-u.since>Ticks(Of(u).rest)){u.stage=Stage.Patrol;Aim(u);}
        }
        Unstick(u);
        Move(u,u.stage==Stage.Patrol||u.stage==Stage.Evade?push/Mass(u):push,half);
    }
    // A diver gives its life for one bite. It leaves the list after the round over all the flies.
    readonly List<Unit> spent=new List<Unit>();
    public int burst;       // how many went this way: destroyed, but not by the player
    protected void Spend(){
        if(spent.Count==0)return;
        var list=spent.ToArray();spent.Clear();foreach(Unit u in list)if(units.Remove(u)){burst++;if(done)return;Killed(u);}
    }
    // A medic mends one wounded friend near it. It never helps a boss or a nest.
    protected void Mend(Unit u){
        if(u.mood!=Unit.Medic||u.stage!=Stage.Patrol&&u.stage!=Stage.Rest||u.age%Ticks(rules.mendSeconds)!=0||u.age==0)return;
        foreach(Unit o in units){
            if(o==u||o.kind>=4||o.hp>=o.full||o.hp<=0)continue;double x=o.x-u.x,y=o.y-u.y,z=o.z-u.z;
            if(x*x+y*y+z*z>1.6*1.6)continue;
            o.hp=Math.Min(o.full,o.hp+rules.mendHealth);mended++;mendFrom=u;mendTo=o;return;
        }
    }
    public int mended;public Unit mendFrom,mendTo;      // the last help, for the picture
    public int missed;      // attacks the player has avoided
    // Aside and away from the player: whoever has bitten is still seen.
    protected void Leave(Unit u,Level l){
        if(u.Crawls){if(u.air==Unit.Thread)Drop(u,0,.2,0);Rest(u);return;}
        if(u.breed==Parasite){Calm(u);return;}
        double x=u.x-px,z=u.z-pz,d=Math.Max(.05,Math.Sqrt(x*x+z*z)),side=random.Next(2)==0?-1:1,v=Math.Min(3.2,rules.lungeSpeed*1.1);
        u.stage=Stage.Retreat;u.since=u.age;u.locked=false;
        double tx=z/d*side*.75+x/d*.75,tz=-x/d*side*.75+z/d*.75,n=Math.Sqrt(tx*tx+tz*tz);
        u.wx=tx/n*v;u.wz=tz/n*v;u.wy=Next(-.1,.9);
    }
    protected void Move(Unit u,double push,double half){
        Sense(u);if(u.stage!=Stage.Attack)Steer(u);
        // Two flies never share one place.
        double sx=0,sy=0,sz=0;
        foreach(Unit o in units){
            if(o==u||o.kind==5||o.Crawls)continue;
            double x=u.x-o.x,y=u.y-o.y,z=u.z-o.z,d=Math.Sqrt(x*x+y*y+z*z),r=1.6*(u.size+o.size);
            if(d>=r)continue;
            if(d<.001){x=u.offset<o.offset?-1:1;d=1;}
            double f=2.2*(1-d/r);sx+=x/d*f;sy+=y/d*f;sz+=z/d*f;
        }
        // Whoever does not attack keeps a hand's breadth away from the lens; when the player comes nearer, it gives way.
        if(u.stage!=Stage.Attack&&u.kind<5){double kx=u.x-px,ky=u.y-py,kz=u.z-pz,q=Math.Sqrt(kx*kx+ky*ky+kz*kz),r=Guard+half;if(q<r&&q>.01&&!(u.near&&(kx*u.nx+ky*u.ny+kz*u.nz)/q<.1)){double f=5*(1-q/r)+1.2;sx+=kx/q*f;sy+=ky/q*f;sz+=kz/q*f;push=Math.Max(push,18);}}
        double ax=u.wx+sx-u.vx,ay=u.wy+sy+.10*Math.Sin(u.age*.045+u.offset*3)-u.vy,az=u.wz+sz-u.vz,a=Math.Sqrt(ax*ax+ay*ay+az*az),most=push*Step120;
        if(a>most){ax*=most/a;ay*=most/a;az*=most/a;}
        u.vx+=ax;u.vy+=ay;u.vz+=az;
        u.x+=u.vx*Step120;u.y+=u.vy*Step120;u.z+=u.vz*Step120;
        // Never inside the head of the player: the body slides around it.
        double hx=u.x-px,hy=u.y-py,hz=u.z-pz,h=Math.Sqrt(hx*hx+hy*hy+hz*hz),free=.22+half;
        if(h<free){if(h<.001){hz=1;h=1;}double k=free/h;u.x=px+hx*k;u.y=py+hy*k;u.z=pz+hz*k;}
        Bounce(u);Stop(u);
    }
    // A sudden jump aside; from fear also away from the player.
    protected void Dart(Unit u,Level l,bool fear){
        if(u.Crawls){if(u.air==Unit.Feet)Flee(u,l);return;}
        double x=u.x-px,z=u.z-pz,d=Math.Max(.05,Math.Sqrt(x*x+z*z)),a=Next(0,2*Math.PI),side=Math.Cos(a),up=Math.Sin(a)*.7,away=fear?Next(.4,1.1):Next(-.2,.3);
        double tx=z/d*side+x/d*away,tz=-x/d*side+z/d*away,n=Math.Sqrt(tx*tx+up*up+tz*tz),v=Math.Min(3.4,Math.Max(1.5,l.speed*Pace(u)*2.3));
        u.Up();u.wx=tx/n*v;u.wy=up/n*v;u.wz=tz/n*v;
        // Not into the wall: of the same jump, its mirror and the way up it takes the freest.
        double free=Free(u,tx/n,up/n,tz/n,.7);
        if(free<.5){
            double mx=-z/d*side+x/d*away,mz=x/d*side+z/d*away,other=Free(u,mx/n,up/n,mz/n,.7),high=Free(u,tx/n*.5,.866,tz/n*.5,.7);
            if(other>free+.1&&other>=high){u.wx=mx/n*v;u.wz=mz/n*v;}else if(high>free+.1){u.wx=tx/n*.5*v;u.wy=.7*v;u.wz=tz/n*.5*v;}
        }
        u.stage=Stage.Evade;u.since=u.age;
        u.dartAt=l.dodgeSeconds>0?u.age+Ticks(l.dodgeSeconds*Next(.7,1.3)):int.MaxValue;
    }
    // ---------- the swing of the hand ----------
    public struct Blow { public Unit unit; public int points; public bool dead; }
    public readonly List<Blow> blows=new List<Blow>();      // read and cleared by the game
    readonly HashSet<Unit> struck=new HashSet<Unit>();
    readonly double[] shape=new double[30];
    // Metres along a shot to the body of this one, or -1. Long bodies have ten places to hit.
    public double Meet(Unit u,double ox,double oy,double oz,double dx,double dy,double dz){
        double r,best=-1;int n=u.Shape(shape,out r);
        for(int i=0;i<n;i++){
            double x=shape[i*3]-ox,y=shape[i*3+1]-oy,z=shape[i*3+2]-oz,t=Math.Max(0,x*dx+y*dy+z*dz);x-=dx*t;y-=dy*t;z-=dz*t;
            if(x*x+y*y+z*z<r*r&&(best<0||t<best))best=t;
        }
        return best;
    }
    public int swing=-1;
    bool swatted;      // this swing has knocked down a spit
    public const double SwingBack=.11,SwingHit=.13,SwingEnd=.52,Paddle=.10;      // seconds; the radius of the net in metres
    // The middle of the net in the frame of the camera. part: 0 at the end of the backswing, 1 at the end of the blow.
    // The model in the hand (Art/Rig.cs) follows the same line, so what is seen is what hits.
    public static void Net(double part,out double x,out double y,out double z){
        double p=Math.Max(0,Math.Min(1,part)),q=Math.Min(1,p/.38),s=q*q*(3-2*q);
        x=.17*(1-s);y=.24*(1-s)-.02*p;z=.42+.88*p;
    }
    // Metres from a point to a piece of a line that begins in a and goes along d.
    static double Gap(double x,double y,double z,double ax,double ay,double az,double dx,double dy,double dz){
        x-=ax;y-=ay;z-=az;double t=Math.Max(0,Math.Min(1,(x*dx+y*dy+z*dz)/(dx*dx+dy*dy+dz*dz)));x-=dx*t;y-=dy*t;z-=dz*t;return Math.Sqrt(x*x+y*y+z*z);
    }
    void Sweep(){
        swing++;
        double from=(swing-1)*Step120-SwingBack,to=swing*Step120-SwingBack;
        if(to>0&&from<SwingHit){
            double ax,ay,az,bx,by,bz;Net(from/SwingHit,out ax,out ay,out az);Net(to/SwingHit,out bx,out by,out bz);
            for(int i=units.Count-1;i>=0&&!done;i--){
                if(i>=units.Count)continue;      // a blow may end a room and take several away at once
                Unit u=units[i];if(u.stage==Stage.Spawn||struck.Contains(u))continue;
                double r;int n=u.Shape(shape,out r);r+=Paddle*lens;bool met=false;
                // Down to the floor the player bends: a creature at the feet is nearer to the hand than to the eye.
                double bend=u.Crawls&&u.y<py-.7?.70:1;
                for(int k=0;k<n&&!met;k++){
                    double x=(shape[k*3]-px)*bend,y=(shape[k*3+1]-py)*bend,z=(shape[k*3+2]-pz)*bend;
                    double cx=x*look[0]+y*look[1]+z*look[2],cy=x*look[3]+y*look[4]+z*look[5],cz=x*look[6]+y*look[7]+z*look[8];
                    // Two bodies sweep the space: the net goes from its last place to the next one, and the stretched arm with the handle
                    // goes with it from the eye to the net. Every target is asked at its true place.
                    met=Gap(cx,cy,cz,ax*lens,ay*lens,az,(bx-ax)*lens,(by-ay)*lens,bz-az)<=r
                        ||cz>0&&Gap(cx,cy,cz,0,-.04,.04,bx*lens,by*lens+.04,bz-.04)<=r;
                }
                if(!met||Shut(u))continue;
                if(struck.Count==0&&!swatted)hits++;
                struck.Add(u);points=0;Land(u);
                blows.Add(new Blow{unit=u,points=points,dead=u.stage==Stage.Down});
            }
        }
        if(to>0&&from<SwingHit&&Parry(true)){if(struck.Count==0&&!swatted)hits++;swatted=true;Parried();}
        if(from<SwingHit&&to>=SwingHit&&struck.Count==0&&!swatted){combo=0;Missed();}
        if(to>=SwingHit+(SwingEnd-SwingBack-SwingHit)*guns[weapon].recover)swing=-1;
    }
    protected virtual int Damage(Emitter gun,Unit target){int n=Pierce(gun.power,target);var t=TwistOf(target);return t==null||t.skin>=1||target.hp*2<=target.full?n:Math.Max(1,(int)Math.Round(n*t.skin));}
    protected virtual int Extra(Unit target){return (target.twist>0?TwistOf(target).points:0)+(target.breed>0&&!target.called?target.kin.points-rules.killPoints:0);}      // points of a kill above the usual ones
    protected virtual void Missed(){}
    protected virtual void Bite(Level l,Unit u){
        var why=Judge(u);lastSpared=why;spared[(int)why]++;if(why!=Spared.None){if(why!=Spared.Shield&&why!=Spared.Over)missed++;return;}
        biter=u;Hurt(l,u);
    }
    protected void Hurt(Level l,Unit u){
        if(done||tick<safeUntil)return;
        lastHarm=Math.Max(1,(int)Math.Round(l.bite*Of(u).harm*(u.twist>0?TwistOf(u).harm:1),MidpointRounding.AwayFromZero));
        hp=Math.Max(0,hp-lastHarm);bites++;safeUntil=tick+Ticks(rules.protectionSeconds);
        biteX=u.x-px;biteZ=u.z-pz;biteMood=u.mood;if(u.breed>0)Ill(u);if(u.twist>0&&TwistOf(u).toxic)venomUntil=Math.Max(venomUntil,tick+Ticks(4)+1);
        if(Fragile)hp=0;
        if(hp==0)End(-1);
    }
    protected virtual bool Fragile { get { return false; } }      // one bite ends the game
    public int lastHarm,biteMood;      // of the last bite; "bites" counts the accepted ones, each has one signal
    public double biteX,biteZ;         // where it came from
    public bool Protected { get { return tick<safeUntil; } }
    public int Left(int gun){return guns[gun].mode==FireMode.Swing?1:rounds[gun];}
    public void Choose(int gun){weapon=gun;recharge=0;charge=swing=-1;}      // an interrupted reload gives nothing
    public bool Reload(){
        if(done||Held||Swings||recharge>0||rounds[weapon]>=guns[weapon].magazine) return false;
        recharge=ReloadTicks;charge=-1;return true;
    }
    public bool Begin(){
        if(done||Held||recharge>0||cooldown>0||Ammo<=0) return false;
        charge=tick;return true;
    }
    // target: the fly whose body is exactly on the line of the shot, or null.
    // With the swatter it starts a swing; what it hits is decided by the way of the net.
    public bool Fire(Unit target){
        if(Swings){
            if(swing>=0||!Begin())return false;
            charge=-1;points=0;cooldown=guns[weapon].cooldown;shots++;swing=0;swatted=false;struck.Clear();return true;
        }
        if(guns[weapon].mode==FireMode.Hold&&(charge<0||tick-charge<72||tick-charge>480)) {charge=-1;return false;}
        if(!Begin())return false;
        charge=-1;points=0;
        Emitter gun=guns[weapon];
        onlyHand=false;rounds[weapon]=Math.Max(0,rounds[weapon]-gun.Rounds); cooldown=gun.cooldown;shots++;if(campaign)Tell(Signal.Shot,px,py,pz,2.2,null);
        if(Parry(false)){hits++;Parried();return true;}
        if(target==null||!units.Contains(target)||target.stage==Stage.Spawn){
            combo=0;Missed();return true;
        }
        hits++;Land(target);return true;
    }
    // A thing in the air that is no fly and can be knocked down. point: the line of the last shot, set before Fire.
    protected readonly double[] point=new double[6];
    public void Point(double ox,double oy,double oz,double dx,double dy,double dz){point[0]=ox;point[1]=oy;point[2]=oz;point[3]=dx;point[4]=dy;point[5]=dz;}
    public int parries;public double parryX,parryY,parryZ;
    protected virtual bool Parry(bool hand){return false;}
    void Parried(){parries++;combo++;best=Math.Max(combo,best);points=rules.hitPoints*Multiplier;score+=points;}
    void Land(Unit target){Land(target,Damage(guns[weapon],target));}
    void Land(Unit target,int harm){
        combo++;best=Math.Max(combo,best);
        if(BonusOpen&&combo>=Streak){bonusTaken=true;bonuses++;Gain(1);}
        int had=target.hp;if(target.shell)target.shell=false;else target.hp-=harm;
        target.flinch=24;
        bool dead=target.hp<=0;
        points=(rules.hitPoints+(dead?rules.killPoints+Extra(target):0))*Multiplier;score+=points;
        if(campaign)Tell(target.kind==5?dead?Signal.NestGone:Signal.NestHit:dead?Signal.Killed:Signal.Hurt,target.x,target.y,target.z,target.kind==5?3.5:dead?1.4:.8,target);
        if(!dead){
            if(stamping)return;      // a foot has its own answers, see Kick.cs
            // The wounded one leaves the attack to the others for a while.
            if(campaign&&target.kind<4&&target.hp*5<target.full*2)target.shyUntil=tick+Ticks(5);
            if(campaign&&target.breed>0)Reel(target,had-target.hp);
            else if(campaign&&target.kind<4){
                if(target.stage==Stage.Patrol)Dart(target,Now,true);
                else if(target.stage==Stage.Warn||target.stage==Stage.Attack&&!target.locked&&target.mood!=Unit.Sick)Leave(target,Now);      // a hit breaks the attack; the last part of it and an infected fly only stop when they are dead
            }
            return;
        }
        target.stage=Stage.Down;units.Remove(target);kills++;Count(target);
        if(!campaign){if(units.Count==0)spawnAt=tick+18;}else Killed(target);
    }
    // Experience for the kills of this game. A harder game has more flies: their number does not raise it, only the factor of the grade does.
    protected double worth;
    public int sickKills,goldKills,rareKills,bossKills;
    public int[] byGun=new int[Emitter.Swatter+1];      // kills of every weapon
    public int[] byMood=new int[8];                     // flies by their mood, for the coins: every enemy is counted once
    public int nestKills;
    public int[] byTwist=new int[6];public int twistCoins;public readonly List<int> turned=new List<int>();      // rare mutations
    public bool bossMet;public bool[] met=new bool[13];                     // species that have been in the picture, 0: a fly
    public bool onlyHand=true;                          // no other weapon than the swatter has been used
    void Count(Unit u){
        if(!campaign)return;
        if(u.mood==Unit.Sick)sickKills++;if(u.mood==Unit.Gold)goldKills++;if(u.mood>=Unit.Gold)rareKills++;if(u.kind==6||u.kind==4)bossKills++;
        if(weapon<byGun.Length&&!stamping)byGun[weapon]++;
        if(u.called)return;
        if(u.twist>0){byTwist[u.twist]++;turned.Add(u.breed*10+u.twist);twistCoins+=TwistOf(u).coins;}
        if(u.breed>0)byBreed[u.breed]++;
        if(u.focus){worth+=2;return;}
        if(u.kind==5)nestKills++;else if(u.kind<4&&u.breed==0)byMood[u.mood]++;
        worth+=u.kind==5?rules.xpNest:u.kind==6||u.kind==4?rules.xpBoss:Of(u).xp/Math.Max(.1,grade.flies);
    }
    protected int Paid(double xp){return (int)Math.Round(xp*grade.xp,MidpointRounding.AwayFromZero);}
    public int KillXp { get { return Paid(worth); } }
    public int BonusXp { get { return Paid(bonuses*rules.xpBonus); } }
    public string run=Guid.NewGuid().ToString("N");      // the name of this game: its reward is given once
    protected virtual void Killed(Unit target){
        if(++cleared<Now.flies)return;
        if(level==Levels){End(1);return;}
        if(level%3==0)Gain(1);
        hp=Math.Min(rules.health,hp+rules.levelHeal);
        nextLevelAt=tick+Ticks(rules.levelPauseSeconds);
    }
}
}
