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
public class Unit {
    public int kind,hp,age,flinch,turnAt,dartAt,since;
    public double x,y,z,vx,vy,vz,size,offset;
    public double gx,gy,gz;      // where it flies to
    public double wx,wy,wz;      // the velocity it wants now: a straight piece of the way or a short hover
    public int aimAt,fearAt=-1,calmAt;   // a new destination; the moment it takes fright; not before
    public bool locked;          // the last part of an attack: it does not follow the player any more
    public bool still;
    public Surface on;           // the surface it sits on
    public int full,skin;        // skin: which model is drawn, usually the same as the kind
    public int place=-1,until;   // the surface it sits on or flies to, and when it leaves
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
    // The player in the frame of the room: metres, y up. The flies live in the same frame and do not know where the camera looks.
    public double px,py,pz,pvx,pvy,pvz;
    readonly double[] look={1,0,0,0,1,0,0,0,1};      // right, up, forward: only for the swing of the hand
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
        foreach(Unit u in units){u.place=-1;u.stage=Stage.Patrol;u.locked=u.open=false;u.fearAt=-1;Enter(u,Now);}
    }
    public void Face(double rx,double ry,double rz,double ux,double uy,double uz,double fx,double fy,double fz){
        look[0]=rx;look[1]=ry;look[2]=rz;look[3]=ux;look[4]=uy;look[5]=uz;look[6]=fx;look[7]=fy;look[8]=fz;
    }
    protected double Far(Unit u){double x=u.x-px,y=u.y-py,z=u.z-pz;return Math.Sqrt(x*x+y*y+z*z);}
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
    public bool Swings { get { return guns[weapon].mode==FireMode.Swing; } }
    public int Ammo { get { return Swings?1:rounds[weapon]; } }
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
        Enter(u,l);units.Add(u);spawned++;spawnAt=tick+Ticks(l.spawnSeconds*Next(.8,1.2));
    }
    // The part of the circle around the player that a level uses, to each side of the first direction.
    protected static double Around(Level l){return Math.PI*(l.around<=0?1:Math.Min(1,l.around));}
    // It comes from the edge of the room at any side.
    protected void Enter(Unit u,Level l){
        u.offset=Next(-3,3);
        double a=Next(-1,1)*Around(l),d=l.far+.5;
        u.gx=px+Math.Sin(a)*d;u.gy=py+Next(-.4,.8);u.gz=pz+Math.Cos(a)*d;Inside(u);
        u.x=u.gx;u.y=u.gy;u.z=u.gz;
        Aim(u);u.dartAt=l.dodgeSeconds>0?Ticks(l.dodgeSeconds*Next(.5,1.3)):int.MaxValue;
    }
    // Now and then a fly is curious and comes near; to a player with a swatter much more often, so nobody has to walk.
    protected virtual void Aim(Unit u){
        Level l=Now;double close=Math.Max(l.close,Swings?.6:0);
        bool near=u.kind<4&&random.NextDouble()<close;
        double d=near?Next(.6,1.05):Next(l.near,l.far),a;
        if(near){a=Math.Atan2(u.x-px,u.z-pz)+Next(-.7,.7);}      // it does not cross the head of the player on its way
        else a=Next(-1,1)*Around(l);
        u.gx=px+Math.Sin(a)*d;u.gz=pz+Math.Cos(a)*d;u.gy=py+Next(-.28,.32)*Math.Min(d,1.8);
        Inside(u);u.aimAt=u.age+Ticks(Next(2.0,4.0));u.turnAt=u.age;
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
    }
    // The body itself: the wall stops it and turns it back.
    protected void Bounce(Unit u){
        double gap=u.place>=0?.005:.05+u.size*.5;      // a landing fly may touch the wall
        foreach(Surface s in walls){
            double a=s.Side(px,py,pz),b=s.Side(u.x,u.y,u.z);if(Math.Abs(a)<.02)continue;
            double d=a>0?b:-b,sign=a>0?1:-1;
            if(d>=gap||d<-1.2||!s.Covers(u.x,u.y,u.z,.1))continue;
            // Behind the wall by a new measurement: it comes back in a moment and does not jump.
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
        while(pending>=.99999999&&!done) {pending--; Step();}
    }
    void Step(){
        tick++;
        if(cooldown>0) cooldown--;
        if(recharge>0&&--recharge==0) rounds[weapon]=guns[weapon].magazine;
        if(charge>=0&&tick-charge>480) charge=-1;
        if(swing>=0) Sweep();
        if(!campaign){
            if(tick>=Ticks(rules.trainingSeconds)){done=true;outcome=hits>=rules.trainingGoal?1:-1;return;}
            if(units.Count==0&&tick>=spawnAt) Target();
            targetFar+=((Swings?.85:2.3)-targetFar)*.02;foreach(Unit u in units)u.Sway(targetFar);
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
    protected static double Pace(int kind){return kind==1?1.1:kind==2?.95:kind==3?1.25:kind==4?.75:1;}
    // Straight pieces joined by quick turns, short hovers and small corrections: that is how real flies cross a room.
    void Turn(Unit u,double pace){
        double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,d=Math.Max(.001,Math.Sqrt(x*x+y*y+z*z));
        bool landing=u.place>=0;
        if(!landing&&random.NextDouble()<.26){u.wx=u.wy=u.wz=0;u.turnAt=u.age+Ticks(Next(.15,1.0));return;}
        double wide=landing?.12:Math.Min(1.15,.35+d*.5),a=Next(-wide,wide),c=Math.Cos(a),s=Math.Sin(a);
        double fx=(x*c+z*s)/d,fz=(z*c-x*s)/d,fy=y/d+(landing?0:Next(-.35,.35)),n=Math.Sqrt(fx*fx+fy*fy+fz*fz);
        pace*=landing?.9:Next(.55,1.25);
        u.wx=fx/n*pace;u.wy=fy/n*pace;u.wz=fz/n*pace;
        u.turnAt=u.age+Ticks(landing?.12:Next(.22,.8));
    }
    protected const double Reach=.30;      // how near a fly must come to bite, without the half of its body
    protected bool Frightened(Unit u){
        double far=Far(u);
        if(u.fearAt<0&&u.age>=u.calmAt&&far<1.6&&far>.01){
            // Only steps of the player count: neither the turn of the phone nor the own flight of the fly.
            double toward=(pvx*(u.x-px)+pvy*(u.y-py)+pvz*(u.z-pz))/far;
            if(toward>.5&&toward<6)Scare(u,.12,.34);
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
        if(u.stage==Stage.Spawn&&u.age>=40)u.stage=Stage.Patrol;
        double pace=l.speed*Pace(u.kind),push=l.agility*4,far=Far(u),half=u.size*.5;
        if(u.stage==Stage.Patrol||u.stage==Stage.Evade)if(Frightened(u))Dart(u,l,true);
        if(u.stage==Stage.Evade){
            push=Math.Max(16,push*2.4);
            if(u.age-u.since>Ticks(.26)){u.stage=Stage.Patrol;u.turnAt=u.age;}
        }else if(u.stage==Stage.Patrol){
            if(u.age>=u.dartAt&&u.place<0)Dart(u,l,false);
            else{
                double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;
                if(u.age>=u.aimAt||u.place<0&&x*x+y*y+z*z<.05){
                    // It watches the place for a moment, then goes on.
                    if(u.age<u.aimAt&&u.kind<4){u.wx=u.wy=u.wz=0;u.turnAt=u.age+Ticks(Next(.4,1.3));u.aimAt=u.turnAt;u.gx=u.x+9;}
                    else Aim(u);
                }
                if(u.age>=u.turnAt)Turn(u,pace);
            }
        }else if(u.stage==Stage.Warn){
            // It hangs in the air opposite the player, comes up to its distance and gathers itself.
            double want=Math.Min(l.near,1.5),k=(want-far)*.9/Math.Max(.01,far);
            u.wx=(u.x-px)*k;u.wy=(u.y-py)*k*.6;u.wz=(u.z-pz)*k;
            if(u.age-u.since>=Ticks(rules.warnSeconds)&&(far<want+.6||u.age-u.since>=Ticks(rules.warnSeconds*2.5))){u.stage=Stage.Attack;u.locked=false;}
        }else if(u.stage==Stage.Attack){
            push=26;double v=rules.lungeSpeed;
            if(!u.locked){
                u.wx=(px-u.x)/far*v;u.wy=(py-.03-u.y)/far*v;u.wz=(pz-u.z)/far*v;
                if(far<v*.45)u.locked=true;      // from here it cannot turn any more: a step aside saves the player
            }
            if(far<Reach+half){Bite(l,u);if(done)return;Leave(u,l);}
            else if(u.locked&&(u.x-px)*u.wx+(u.y-py)*u.wy+(u.z-pz)*u.wz>0){missed++;Leave(u,l);}
        }else if(u.stage==Stage.Retreat){
            push=20;
            if(u.age-u.since>Ticks(.9)){u.stage=Stage.Patrol;Aim(u);}
        }
        Move(u,push,half);
    }
    public int missed;      // attacks the player has avoided
    // Past the head of the player and away behind the back.
    void Leave(Unit u,Level l){
        double x=u.x-px,z=u.z-pz,d=Math.Max(.05,Math.Sqrt(x*x+z*z)),side=random.Next(2)==0?-1:1,v=Math.Min(3.2,rules.lungeSpeed*1.1);
        u.stage=Stage.Retreat;u.since=u.age;u.locked=false;
        double tx=z/d*side*1.0-x/d*.45,tz=-x/d*side*1.0-z/d*.45,n=Math.Sqrt(tx*tx+tz*tz);
        u.wx=tx/n*v;u.wz=tz/n*v;u.wy=Next(-.1,.9);
    }
    protected void Move(Unit u,double push,double half){
        // Two flies never share one place.
        double sx=0,sy=0,sz=0;
        foreach(Unit o in units){
            if(o==u||o.kind==5)continue;
            double x=u.x-o.x,y=u.y-o.y,z=u.z-o.z,d=Math.Sqrt(x*x+y*y+z*z),r=1.6*(u.size+o.size);
            if(d>=r)continue;
            if(d<.001){x=u.offset<o.offset?-1:1;d=1;}
            double f=2.2*(1-d/r);sx+=x/d*f;sy+=y/d*f;sz+=z/d*f;
        }
        double ax=u.wx+sx-u.vx,ay=u.wy+sy+.10*Math.Sin(u.age*.045+u.offset*3)-u.vy,az=u.wz+sz-u.vz,a=Math.Sqrt(ax*ax+ay*ay+az*az),most=push*Step120;
        if(a>most){ax*=most/a;ay*=most/a;az*=most/a;}
        u.vx+=ax;u.vy+=ay;u.vz+=az;
        u.x+=u.vx*Step120;u.y+=u.vy*Step120;u.z+=u.vz*Step120;
        // Never inside the head of the player: the body slides around it.
        double hx=u.x-px,hy=u.y-py,hz=u.z-pz,h=Math.Sqrt(hx*hx+hy*hy+hz*hz),free=.22+half;
        if(h<free){if(h<.001){hz=1;h=1;}double k=free/h;u.x=px+hx*k;u.y=py+hy*k;u.z=pz+hz*k;}
        Bounce(u);
    }
    // A sudden jump aside; from fear also away from the player.
    protected void Dart(Unit u,Level l,bool fear){
        double x=u.x-px,z=u.z-pz,d=Math.Max(.05,Math.Sqrt(x*x+z*z)),a=Next(0,2*Math.PI),side=Math.Cos(a),up=Math.Sin(a)*.7,away=fear?Next(.4,1.1):Next(-.2,.3);
        double tx=z/d*side+x/d*away,tz=-x/d*side+z/d*away,n=Math.Sqrt(tx*tx+up*up+tz*tz),v=Math.Min(3.4,Math.Max(1.5,l.speed*Pace(u.kind)*2.3));
        u.place=-1;u.wx=tx/n*v;u.wy=up/n*v;u.wz=tz/n*v;u.stage=Stage.Evade;u.since=u.age;
        u.dartAt=l.dodgeSeconds>0?u.age+Ticks(l.dodgeSeconds*Next(.7,1.3)):int.MaxValue;
    }
    // ---------- the swing of the hand ----------
    public struct Blow { public Unit unit; public int points; public bool dead; }
    public readonly List<Blow> blows=new List<Blow>();      // read and cleared by the game
    readonly HashSet<Unit> struck=new HashSet<Unit>();
    public int swing=-1;
    public const double SwingBack=.11,SwingHit=.13,SwingEnd=.52,Paddle=.10;      // seconds; the radius of the net in metres
    // The middle of the net in the frame of the camera. part: 0 at the end of the backswing, 1 at the end of the blow.
    // The model in the hand (Art/Rig.cs) follows the same line, so what is seen is what hits.
    public static void Net(double part,out double x,out double y,out double z){
        double p=Math.Max(0,Math.Min(1,part)),q=Math.Min(1,p/.38),s=q*q*(3-2*q);
        x=.17*(1-s);y=.24*(1-s)-.02*p;z=.42+.88*p;
    }
    void Sweep(){
        swing++;
        double from=(swing-1)*Step120-SwingBack,to=swing*Step120-SwingBack;
        if(to>0&&from<SwingHit){
            double ax,ay,az,bx,by,bz;Net(from/SwingHit,out ax,out ay,out az);Net(to/SwingHit,out bx,out by,out bz);
            for(int i=units.Count-1;i>=0&&!done;i--){
                Unit u=units[i];if(u.stage==Stage.Spawn||struck.Contains(u))continue;
                double x=u.x-px,y=u.y-py,z=u.z-pz;
                double cx=x*look[0]+y*look[1]+z*look[2],cy=x*look[3]+y*look[4]+z*look[5],cz=x*look[6]+y*look[7]+z*look[8];
                double dx=(bx-ax)*lens,dy=(by-ay)*lens,dz=bz-az,ex=cx-ax*lens,ey=cy-ay*lens,ez=cz-az;
                double t=Math.Max(0,Math.Min(1,(ex*dx+ey*dy+ez*dz)/(dx*dx+dy*dy+dz*dz)));
                ex-=dx*t;ey-=dy*t;ez-=dz*t;double r=Paddle*lens+u.size*.6;
                if(ex*ex+ey*ey+ez*ez>r*r)continue;
                if(struck.Count==0)hits++;
                struck.Add(u);points=0;Land(u);
                blows.Add(new Blow{unit=u,points=points,dead=u.stage==Stage.Down});
            }
        }
        if(from<SwingHit&&to>=SwingHit&&struck.Count==0){combo=0;Missed();}
        if(to>=SwingEnd-SwingBack)swing=-1;
    }
    protected virtual int Damage(Emitter gun,Unit target){return gun.power;}
    protected virtual void Missed(){}
    protected virtual void Bite(Level l,Unit u){
        if(tick<safeUntil)return;      // a short protection: two flies cannot bite in the same moment
        hp=Math.Max(0,hp-l.bite);bites++;safeUntil=tick+Ticks(rules.protectionSeconds);
        if(hp==0){done=true;outcome=-1;}
    }
    public bool Protected { get { return tick<safeUntil; } }
    public void Choose(int gun){weapon=gun;recharge=0;charge=swing=-1;}      // an interrupted reload gives nothing
    public bool Reload(){
        if(done||Swings||recharge>0||rounds[weapon]>=guns[weapon].magazine) return false;
        recharge=ReloadTicks;charge=-1;return true;
    }
    public bool Begin(){
        if(done||recharge>0||cooldown>0||Ammo<=0) return false;
        charge=tick;return true;
    }
    // target: the fly whose body is exactly on the line of the shot, or null.
    // With the swatter it starts a swing; what it hits is decided by the way of the net.
    public bool Fire(Unit target){
        if(Swings){
            if(swing>=0||!Begin())return false;
            charge=-1;points=0;cooldown=guns[weapon].cooldown;shots++;swing=0;struck.Clear();return true;
        }
        if(guns[weapon].mode==FireMode.Hold&&(charge<0||tick-charge<72||tick-charge>480)) {charge=-1;return false;}
        if(!Begin())return false;
        charge=-1;points=0;
        Emitter gun=guns[weapon];
        rounds[weapon]=Math.Max(0,rounds[weapon]-gun.Rounds); cooldown=gun.cooldown;shots++;
        if(target==null||!units.Contains(target)||target.stage==Stage.Spawn){
            combo=0;Missed();return true;
        }
        hits++;Land(target);return true;
    }
    void Land(Unit target){
        combo++;best=Math.Max(combo,best);
        target.hp-=Damage(guns[weapon],target); target.flinch=24;
        bool dead=target.hp<=0;
        points=(rules.hitPoints+(dead?rules.killPoints:0))*Multiplier;score+=points;
        if(!dead){
            if(campaign&&target.stage==Stage.Patrol&&target.kind<4)Dart(target,Now,true);
            return;
        }
        target.stage=Stage.Down;units.Remove(target);kills++;
        if(!campaign){if(units.Count==0)spawnAt=tick+18;}else Killed(target);
    }
    protected virtual void Killed(Unit target){
        if(++cleared<Now.flies)return;
        if(level==Levels){done=true;outcome=1;return;}
        hp=Math.Min(rules.health,hp+rules.levelHeal);
        nextLevelAt=tick+Ticks(rules.levelPauseSeconds);
    }
}
}
