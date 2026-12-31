using System;
using System.Collections.Generic;

namespace Rift {
// The infection in a mission. In the mode "infection" it leads the game: sources grow, nests let out creatures, the stage decides who comes,
// at a hundred per cent one boss comes once, at zero the room is clean. In the other missions it only shows how much of the work is left:
// their goals, their order and their rewards are not touched.
public partial class Mission {
    public Infection infection;
    public bool Outbreak { get { return quest.goal=="infection"; } }
    public bool crisis,saved;                    // a hundred per cent has been reached; its boss has been defeated
    public int seeds,foci,sourcesEnded;          // sources still to come; destroyed foci; all that are gone
    public int surges;                           // outbreaks that have begun
    int ripe,actAt,peaceAt=-1;double lift;       // sources of this outbreak; when it began; since when it is quiet; how far it goes
    public int cleanAt=-1;                       // the moment of zero: the room gets a moment to be seen clean
    public int bossBreed;                        // who comes at a hundred per cent
    public const double CleanSeconds=2.6;
    // Its own dice: what the infection draws never changes the way of a creature.
    Random dice=new Random(1);
    double Roll(double a,double b){return a+(b-a)*dice.NextDouble();}
    bool placed;                                 // the phone looks at a real room: only what it has found may be drawn on
    bool Solid(Surface s){return s!=null&&!s.patch&&!(s.guess&&placed);}
    int seedAt,bossDue=-1,hitAt=-9999;
    double part=1,whole;
    Level[] byStage;
    Plague P { get { return rules.plague; } }
    int Grade3 { get { return Math.Max(0,Math.Min(2,Array.IndexOf(rules.grades,grade))); } }
    public int Sources { get { int n=0;foreach(Unit u in units)if(u.kind==Nest)n++;return n; } }
    // With the swatter alone every source takes longer: fewer of them, and they grow more slowly.
    int Batch { get { return Swings?Math.Min(2,P.batch[Grade3]):P.batch[Grade3]; } }
    int Many(bool focus){int n=0;foreach(Unit u in units)if(u.kind==Nest&&u.focus==focus)n++;return n;}
    bool Fighting { get { return bossDue>=0||units.Exists(u=>u.kind==4)||born.Exists(u=>u.kind==4); } }
    // What the living sources hold: without them destroyed the room does not get clean.
    public double Floor { get {
        if(!Outbreak||cleanAt>=0)return 0;
        double n=0;foreach(Unit u in units)if(u.kind==Nest)n+=u.focus?P.endFocus:P.endNest;
        if(seeds>0)n=Math.Max(n,P.hold);if(Fighting)n=Math.Max(n,P.rescue);return Math.Min(95,n);
    }}
    void Infect(int seed){
        if(P==null)return;dice=new Random(seed^0x1f3a);
        if(Outbreak){
            infection=new Infection(P,P.start[Grade3]){own=true};seeds=2+P.surges[Grade3]*Batch;ripe=2;bossBreed=quest.champion>0?quest.champion:dice.Next(2)==0?Mother:Parasite;
            if(Shut(bossBreed))bossBreed=bossBreed==Mother?Parasite:Mother;if(Shut(bossBreed))bossBreed=0;      // a huge fly comes instead
            byStage=new Level[6];for(int i=0;i<6;i++)byStage[i]=plan.level.Sick(P,Math.Max(1,i));
            now=byStage[infection.stage];
        }else infection=new Infection(P,Usual());
    }
    // How sick a room of the story is at its beginning.
    double Usual(){
        if(Endless)return Math.Min(95,8+6*Math.Max(0,wave-1));
        if(quest.Extra)return quest.goal=="boss"?70:35;
        int i=(quest.chapter-1)*5+quest.number-1;return i>=0&&i<P.campaign.Length?P.campaign[i]:20;
    }
    // At the beginning of a room.
    void Sow(){
        if(infection==null)return;
        whole=Math.Max(1,Left);part=1;
        if(!Outbreak){if(stage>1)infection=new Infection(P,Usual());return;}
        Source(true);Source(true);seedAt=tick+Ticks(P.sourceSeconds[0]);
    }
    // A new source: a small focus, or a nest from the third stage on.
    bool Source(bool first){
        if(ripe<=0||units.Count+born.Count>40)return false;
        int s=Math.Max(1,infection.stage)-1;bool nest=!first&&Many(false)<(Swings?1:P.nests[s])&&s>1&&(Many(true)>=P.foci[s]||dice.NextDouble()<.55);
        if(!nest&&Many(true)>=P.foci[s])return false;
        if(!AddNest(first?Ahead():Roll(-1,1)*Around(Now),false,null,nest?0:P.focusSize))return false;
        var u=units[units.Count-1];u.focus=!nest;u.hp=u.full=nest?P.nestHealth:P.focusHealth;u.brood=nest?P.nestBrood:1;
        u.until=nest?Ticks(P.nestRest*Roll(.5,1)):Ticks(P.focusSeconds*Roll(.9,1.2));seeds--;ripe--;
        if(!first){infection.Add(P.fresh);infection.Tell(nest?News.Nest:News.Focus,tick);Tell(Signal.Spread,u.x,u.y,u.z,3,u);}
        return true;
    }
    // The first sources are found soon: they are where the player looks.
    double Ahead(){double most=Around(Now),a=Math.Atan2(look[6],look[8])+Roll(-.7,.7);if(a>Math.PI)a-=2*Math.PI;if(a<-Math.PI)a+=2*Math.PI;return Math.Max(-most,Math.Min(most,a));}
    // Every step of a game, before the creatures move.
    void Spread(){
        var f=infection;if(f==null)return;
        const double dt=Step120;f.Wait(dt);
        if(!Outbreak){
            // The room gets better with every enemy that is gone; a new wave does not make it worse again.
            double left=boss!=null?Math.Max(0,boss.hp)/(double)boss.full:Endless?1:Math.Min(1,Left/Math.Max(1,whole));part=Math.Min(part,left);
            f.To(Endless?Usual():Usual()*(.30+.70*part),(Endless?2:4)*dt);
        }else if(cleanAt<0)Sicken(f,dt);
        else if(tick-cleanAt>=Ticks(CleanSeconds)){Empty();return;}
        if(tick%30==0)Tend(.25);
    }
    bool Ending { get { return quest.last&&!crisis&&seeds==0&&ripe==0&&Sources==0; } }
    void Sicken(Infection f,double dt){
        int was=f.stage;
        foreach(Unit u in units)if(u.kind==Nest)f.Add((u.focus?P.focus:P.nest)/P.nestSeconds*dt*(Swings?.6:1)/(1+Math.Max(0,tick-Ticks(300))/(double)Ticks(100)));
        // No nest for ever: one that has not been reached for minutes becomes weak and dries up by itself. With the swatter it may sit too high.
        if(tick%Ticks(1)==0){Unit old=null;foreach(Unit u in units)if(u.kind==Nest&&!u.focus&&u.age>Ticks(Swings?150:240)&&(old==null||u.age>old.age))old=u;if(old!=null){old.hp-=Math.Max(1,old.full/20);if(old.hp<=0){old.hp=0;dry.Add(old);}}}
        int sources=Sources;bool fights=Fighting;
        // Whoever puts out all of its sources at once has stopped it.
        if(lift>0){if(ripe==0&&sources==0&&!Ending)lift=0;else{f.Rise(P.surgeSpeed*(Ending?3:1)*dt);if(f.level>=lift)lift=0;}}
        // The next outbreak: after some seconds without a source, or when the last one has not been put out for long.
        if(ripe==0&&seeds>0&&!fights){
            if(sources>0)peaceAt=-1;else if(peaceAt<0)peaceAt=tick;
            if(peaceAt>=0&&tick-peaceAt>=Ticks(P.surgeWait)||tick-actAt>=Ticks(P.surgeMost)){
                ripe=Math.Min(seeds,Batch);double to=P.surge[Math.Min(P.surge.Length-1,surges)];surges++;lift=to>f.level?to:0;actAt=tick;peaceAt=-1;seedAt=tick+Ticks(.8);f.Tell(News.Spread,tick);
            }
        }
        if(ripe>0&&!fights&&tick>=seedAt){
            seedAt=tick+Ticks(P.sourceSeconds[Math.Max(1,f.stage)-1]*Roll(.85,1.15)*(1+.4*mercy));Source(false);
        }else if(sources==0&&ripe>0&&!fights)seedAt=Math.Min(seedAt,tick+Ticks(3));      // no empty minutes
        // The end of the campaign: without its sources the parasite itself comes out.
        if(Ending&&lift==0)lift=100;
        // A hundred per cent: a last warning, then one boss, once in a game.
        if(f.level>=100&&!crisis){crisis=true;bossDue=tick+Ticks(4);f.Tell(News.Last,tick);Tell(Signal.Boss,px,py,pz,6,null);}
        if(bossDue>=0&&tick>=bossDue){
            bossDue=-1;var u=new Unit(4,rules);if(Kin(bossBreed)!=null)Become(u,bossBreed);Enter(u,Now);u.next=tick+Ticks(4);born.Add(u);spawned++;
        }
        if(sources==0&&seeds==0&&!Fighting&&!Ending)f.Cut(P.calm*dt,0);
        now=byStage[Math.Max(1,f.stage)];
        if(f.stage>was)f.Tell(f.stage==5?News.Critical:f.stage==4?News.Mutation:News.Spread,tick);
        if(f.level<=0)Purge();
    }
    // Zero: whatever is still there withers. It gives nothing and does no harm any more.
    void Purge(){
        cleanAt=tick;seeds=ripe=0;bossDue=-1;infection.Tell(News.Clean,tick);Tell(Signal.Clean,px,py,pz,9,null);
        foreach(Unit u in units.ToArray()){u.stage=Stage.Down;units.Remove(u);}
        born.Clear();dry.Clear();spits.Clear();blights.Clear();foreach(Bloom b in infection.blooms){b.root=null;b.want=0;}
    }
    // Only for the eye, after the last enemy of a mission: the green goes away. Returns true while there is something to see.
    public bool Fade(double seconds){
        if(infection==null||outcome!=1)return false;
        infection.To(0,70*seconds);foreach(Bloom b in infection.blooms){b.root=null;b.want=0;b.grow=Math.Max(0,b.grow-.75*seconds);}
        infection.blooms.RemoveAll(b=>b.grow<=0);return infection.blooms.Count>0||infection.level>0;
    }
    // One event is counted once: the unit has left the list when this is called.
    void Cure(Unit u){
        if(infection==null||!Outbreak||cleanAt>=0)return;
        double n=u.kind==Nest?u.focus?P.endFocus:P.endNest:u.kind==4?quest.last?60:P.endBoss:u.called?0:u.twist>0||u.breed>0&&u.kin.danger>3?P.elite:P.kill;
        if(u.kind==4){saved=true;seeds=ripe=0;lift=0;}
        infection.Cut(n,Floor);
        if(u.kind==Nest)infection.Tell(u.focus?News.FocusGone:News.NestGone,tick);
        if(infection.level<=0)Purge();
    }
    // A special deed of a creature or a boss.
    protected override void Foul(Unit u,double x,double y,double z){
        if(infection==null||infection.level<=0||cleanAt>=0)return;
        if(infection.own)infection.Add(u.kind==4?P.boss:u.breed==Moth?P.moth:P.roach);
        Trace(x,y,z,u.kind==4?.75:.42);Tell(Signal.Spread,x,y,z,1.5,u);
    }
    // ---------- the grown places ----------
    const int Places=20,Traces=5;const double Pace5=4.8;      // Pace5: per cent of the level between two places
    void Trace(double x,double y,double z,double size){
        int n=0;Bloom old=null;foreach(Bloom b in infection.blooms)if(b.trace){n++;if(old==null||b.until<old.until)old=b;if((b.x-x)*(b.x-x)+(b.y-y)*(b.y-y)+(b.z-z)*(b.z-z)<.10)return;}
        if(n>=Traces){old.until=tick;return;}
        Surface on=null;double near=.30;foreach(Surface s in room){if(!Solid(s))continue;double d=Math.Abs(s.Side(x,y,z));if(d<near&&s.Holds(x-s.nx*s.Side(x,y,z),y-s.ny*s.Side(x,y,z),z-s.nz*s.Side(x,y,z),.06)){near=d;on=s;}}
        if(on==null)return;double k=on.Side(x,y,z);
        var t=Lie(on,x-on.nx*k,y-on.ny*k,z-on.nz*k,size);t.trace=true;t.until=tick+Ticks(14);infection.blooms.Add(t);
    }
    Bloom Lie(Surface s,double x,double y,double z,double size){
        var b=new Bloom{x=x,y=y,z=z,on=s,size=size,seed=dice.Next(1<<20),roof=s.place==Place.Ceiling};double nx,ny,nz;Out(s,out nx,out ny,out nz);b.nx=nx;b.ny=ny;b.nz=nz;
        // It has come from the nearest one: its strongest vein goes there.
        double best=2.2*2.2;foreach(Bloom o in infection.blooms){double dx=o.x-x,dy=o.y-y,dz=o.z-z,d=dx*dx+dy*dy+dz*dz;if(d>=best||d<.01)continue;best=d;d=Math.Sqrt(d);b.lx=dx/d;b.ly=dy/d;b.lz=dz/d;}
        return b;
    }
    void Tend(double dt){
        var f=infection;var list=f.blooms;if(bare){foreach(Bloom b in list)b.grow=Math.Max(0,b.grow-2*dt);return;}
        foreach(Unit u in units)if(u.kind==Nest&&Solid(u.on)&&!list.Exists(b=>b.root==u)){var b=Lie(u.on,u.x,u.y,u.z,u.focus?.62:.95);b.root=u;list.Add(b);}
        int free=0;double level=f.level;
        foreach(Bloom b in list){
            if(b.root!=null){
                if(!units.Contains(b.root)||!Solid(b.root.on)){b.root=null;b.trace=true;b.until=tick;}
                else{b.want=.42+.58*Math.Min(1,level/70);double dx=b.root.x-b.x,dy=b.root.y-b.y,dz=b.root.z-b.z;if(dx*dx+dy*dy+dz*dz>.0001){if(dx*dx+dy*dy+dz*dz>.09)b.grow=0;b.x=b.root.x;b.y=b.root.y;b.z=b.root.z;if(b.root.on!=null){b.on=b.root.on;double nx,ny,nz;Out(b.on,out nx,out ny,out nz);b.nx=nx;b.ny=ny;b.nz=nz;b.roof=b.on.place==Place.Ceiling;}b.version++;}}
            }
            if(b.root==null){
                if(b.trace)b.want=tick<b.until&&level>0?.55:0;
                else{b.need=2+free*Pace5;free++;b.want=level>b.need?.30+.70*Math.Min(1,(level-b.need)/22):0;}
                if(b.lostAt>=0&&tick-b.lostAt>Ticks(LooseSeconds))b.want=0;
            }
            b.grow=b.grow<b.want?Math.Min(b.want,b.grow+.16*dt):Math.Max(b.want,b.grow-.34*dt);
        }
        list.RemoveAll(b=>b.want<=0&&b.grow<=0);
        // One new place at a time, a second after the last one.
        if(free<Places&&level>2+free*Pace5&&tick%Ticks(1)==0)Sprout();
    }
    void Sprout(){
        if(room.Count==0)return;
        Bloom best=null;double top=-1e9,x0=0,y0=0,z0=0;Surface on=null;int stage=infection.stage;
        for(int i=0;i<36;i++){
            var s=room[dice.Next(room.Count)];if(!Solid(s)||s.place==Place.Ceiling&&stage<3)continue;
            double a=Roll(-.92,.92),b=Roll(-.92,.92),x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,flat=Flat(x-px,z-pz);
            if(flat<.75||flat>4.6||!s.Holds(x,y,z,.16)||Covered(x,y,z,s))continue;
            double near=9,same=0;foreach(Bloom o in infection.blooms){double d=Math.Sqrt((o.x-x)*(o.x-x)+(o.y-y)*(o.y-y)+(o.z-z)*(o.z-z));near=Math.Min(near,d);if(o.roof==(s.place==Place.Ceiling)&&o.on==s)same++;}
            if(near<.55)continue;
            double worth=Roll(0,.6)-(near<9?Math.Min(.7,Math.Abs(near-1.0)*.7):0)-same*.22-Math.Abs(flat-2.2)*.18-(Math.Abs(Math.Atan2(x-px,z-pz))>Around(Now)?1:0)+(s.place==Place.Wall?.25:s.place==Place.Ceiling&&stage>3?.45:0)+(infection.blooms.Count<8?1.1:.6)*Math.Max(0,((x-px)*look[6]+(z-pz)*look[8])/flat);
            // Not on a wall behind the back of a sofa, seen from here.
            if(worth>top&&probe!=null){double y1=y-py,far=Math.Sqrt(flat*flat+y1*y1);if(probe(px,py,pz,(x-px)/far,y1/far,(z-pz)/far,far-.15,0,felt)>=0)worth-=.9;}
            if(worth>top){top=worth;on=s;x0=x;y0=y;z0=z;}
        }
        if(on==null)return;best=Lie(on,x0,y0,z0,Roll(.75,1.05)*(on.place==Place.Table?.6:1));infection.blooms.Add(best);
    }
    // The map has changed: every place stays on its surface, or goes away when the surface is gone.
    void Reroot(){
        if(infection==null)return;
        foreach(Bloom b in infection.blooms){
            if(b.root!=null)continue;Surface found=null;double best=.3,ox=0,oy=0,oz=0;
            foreach(Surface s in room){
                if(!Solid(s)||Math.Abs(s.nx*b.nx+s.ny*b.ny+s.nz*b.nz)<.9)continue;double d=s.Side(b.x,b.y,b.z);if(Math.Abs(d)>=best)continue;
                double x=b.x-s.nx*d,y=b.y-s.ny*d,z=b.z-s.nz*d;if(!s.Pull(ref x,ref y,ref z,.10))continue;best=Math.Abs(d);found=s;ox=x;oy=y;oz=z;
            }
            if(found==null){if(b.lostAt<0)b.lostAt=tick;continue;}
            b.lostAt=-1;b.on=found;if((ox-b.x)*(ox-b.x)+(oy-b.y)*(oy-b.y)+(oz-b.z)*(oz-b.z)>.0001){b.x=ox;b.y=oy;b.z=oz;b.version++;}
        }
    }
    // ---------- what the creatures know of the infection ----------
    // How much a species likes a place: worms and cockroaches live where it is green, the big ones stand before the sources.
    protected override double Taste(Unit u,double x,double y,double z,double edge){
        double n=u.breed==Roach?edge*.7:0;if(infection==null)return n;
        bool guard=u.breed==Beetle||u.breed==Scorpion||u.breed==Mother;double near=9;
        if(guard){foreach(Unit o in units)if(o.kind==Nest)near=Math.Min(near,Flat(o.x-x,o.z-z)+Math.Abs(o.y-y)*.3);}
        else if(u.breed==Worm||u.breed==Roach&&!u.carries)foreach(Bloom b in infection.blooms)if(!b.trace)near=Math.Min(near,Flat(b.x-x,b.z-z)+Math.Abs(b.y-y)*.5);
        return near<9?n+(guard?.9:.6)*Math.Max(0,1-near/2):n;
    }
    // A cockroach takes the infection along; a worm leaves small traces on its way.
    protected override void Carry(Unit u){
        if(infection==null||infection.level<=0||tick<u.carryAt||u.air!=Unit.Feet||u.on==null)return;
        if(u.breed==Worm){u.carryAt=tick+Ticks(Roll(5,8));if(u.creep>.03)Trace(u.x,u.y,u.z,.30);return;}
        double near=9;foreach(Bloom b in infection.blooms)if(!b.trace)near=Math.Min(near,Flat(b.x-u.x,b.z-u.z)+Math.Abs(b.y-u.y));
        if(!u.carries){if(near<.7)u.carries=true;u.carryAt=tick+Ticks(.5);return;}
        if(near<1.1){u.carryAt=tick+Ticks(.4);return;}
        u.carries=false;u.carryAt=tick+Ticks(9);Foul(u,u.x,u.y,u.z);
    }
    // A fly goes back to its nest now and then.
    bool Homeward(Unit u){
        if(u.home==null||u.kind>3||!units.Contains(u.home)||dice.NextDouble()>=.22)return false;
        double nx=0,ny=1,nz=0;if(u.home.on!=null)Out(u.home.on,out nx,out ny,out nz);double r=u.home.size*.5+.28;
        u.gx=u.home.x+nx*r+Roll(-.25,.25);u.gy=u.home.y+ny*r+Roll(-.15,.25);u.gz=u.home.z+nz*r+Roll(-.25,.25);Inside(u);return true;
    }
    public readonly int[] signals=new int[9];
    public int answers;                          // how many have done something about a signal
    // Heard only near its place, the farther the later, and never by the whole crowd at once.
    protected override void Tell(Signal s,double x,double y,double z,double reach,Unit from){
        signals[(int)s]++;int most=s==Signal.Clean?0:s==Signal.NestHit?3:s==Signal.Shot?2:3;
        if(s==Signal.NestHit){if(tick-hitAt<Ticks(5))return;hitAt=tick;}
        foreach(Unit u in units){
            if(most<=0)return;
            if(u==from||u.kind>3||u.stage!=Stage.Patrol&&u.stage!=Stage.Rest||u.fearAt>=0)continue;
            double d=Math.Sqrt((u.x-x)*(u.x-x)+(u.y-y)*(u.y-y)+(u.z-z)*(u.z-z));if(d>reach)continue;
            bool timid=u.breed==0?u.mood!=Unit.Angry:u.breed==Roach||u.breed==Moth||u.breed==Mosquito||u.breed==Worm,brave=u.breed==Wasp||u.breed==Beetle||u.breed==Scorpion||u.breed==0&&u.mood==Unit.Angry;
            if(s==Signal.NestHit&&brave){u.keenUntil=tick+Ticks(5);u.rageUntil=Math.Max(u.rageUntil,tick+Ticks(4));u.shyUntil=-9999;attackAt=Math.Min(attackAt,Math.Max(tick+Ticks(1.0),safeUntil));}
            else if((s==Signal.Killed||s==Signal.Shot||s==Signal.Hurt)&&timid&&u.age>=u.calmAt&&dice.NextDouble()<(s==Signal.Killed?.8:u.breed==Roach?.9:.35)*u.Courage){u.fearAt=u.age+Ticks(.06+.30*d/reach);u.calmAt=u.fearAt+Ticks(Roll(1.8,3.4));}
            else continue;
            answers++;most--;
        }
    }
    // ---------- a rare mutation ----------
    public int twisted;
    protected override void Change(Unit u,Level l){
        if(P==null||P.twists==null||u.kind>3||u.called||quest.id=="1-1")return;
        double chance=quest.mutants>0?quest.mutants:Outbreak?infection.stage>=3?P.mutants:0:Endless?wave>=4?P.mutantsLate:0:quest.chapter>=2?P.mutantsLate:0;
        if(chance<=0||dice.NextDouble()>=chance||units.FindAll(o=>o.twist>0).Count+born.FindAll(o=>o.twist>0).Count>=(quest.mutants>0?2:1))return;
        int sum=0;foreach(Twist t in P.twists)sum+=t.weight;int pick=dice.Next(Math.Max(1,sum));
        for(int i=0;i<P.twists.Length;i++){pick-=P.twists[i].weight;if(pick<0){Alter(u,i+1);twisted++;return;}}
    }
    // ---------- help for a player in trouble ----------
    // Only easier, never harder: a longer warning, a longer pause, fewer at once. The weapon and its improvements stay as they are.
    double pain;int hpWas,shotsWas,hitsWas;
    void Watch(){
        if(tick%Rate!=0)return;
        if(tick==Rate){hpWas=hp;}
        pain=pain*.965+Math.Max(0,hpWas-hp);hpWas=hp;
        int fired=shots-shotsWas,met=hits-hitsWas;if(fired>=12){aimless=met*3<fired;shotsWas=shots;hitsWas=hits;}
        double want=Endless?0:Math.Min(1,Math.Max(0,(pain-12)/45)+(hp*100<rules.health*35?.35:0)+(aimless?.2:0))*(Grade3==2?.5:Grade3==1?.8:1);
        mercy+=(want-mercy)*.12;if(mercy<.01)mercy=0;
    }
    bool aimless;
    // A small room holds fewer of them.
    int Crowd(Level l){
        int n=l.active;if(mercy>.6)n--;
        if(Outbreak&&real){double area=0;foreach(Surface s in room)if(s.place==Place.Floor&&!s.guess)area=Math.Max(area,4*Math.Sqrt(s.ax*s.ax+s.ay*s.ay+s.az*s.az)*Math.Sqrt(s.bx*s.bx+s.by*s.by+s.bz*s.bz));if(area>0&&area<5)n--;}
        return Math.Max(Math.Min(2,l.active),n);
    }
}
}
