using System;

namespace Rift {
// Why a blow has not reached the player. None: it has.
public enum Spared { None, Over, Shield, Lost, Gone, Unready, Far, Hidden, Unseen }

public partial class Unit {
    public int seen;             // steps in which the player could see it during this attack
    public int seenAt=-9999;     // the last moment in the picture, in ticks of the game
    public int clearAt=-1;       // the last moment with a free line to the eye, wherever the player looked
    public int calledAt;         // when this attack began, in its own age: coming into view takes no longer than ComeSeconds
    public bool shown;           // in the picture now, and nothing real stands before it
    public int handAt=-1;        // when it was last near and open to the player: the swatter needs that
    public int dared;            // threats in a row at which nobody looked
    public int shyUntil=-9999;   // it threatened and nobody looked: the next attack is somebody else's
    public int movedAt=-9999;    // when the game helped it out of a place that nobody can reach
}

// One rule for all harm by touch: a creature hurts only when it is really there, near, not behind a thing, and the player has had it before the eyes.
// Whoever attacks from the side or from behind is heard and shown by the arrow, flies around into the picture and only then begins its warning.
public partial class Match {
    // Half of the picture as tangents, set by the camera. The numbers are those of an iPhone held flat.
    public double wide=.64,tall=.30;
    public bool steady=true;                     // the phone knows its place
    public Func<double,double,double,bool> masked;      // the measured depth of the picture hides this place now; null: there is no such picture
    // Metres. Detect: farther ones do not think of an attack. Ready: where an attack gathers itself. Lunge: from here it may begin. Guard: nobody
    // who does not attack comes nearer to the eye. The blow itself: Temper.range and half of the body.
    public const double Detect=4.6,Ready=.95,Lunge=1.45,Guard=.42;
    public const double SeenSeconds=.35,GraceSeconds=.25,ComeSeconds=5;
    public readonly int[] spared=new int[9];     // how often the rule has held a blow back, by its reason: for the tests
    public Spared lastSpared;
    public Unit biter;                           // of the last accepted bite; null: a thrown drop
    protected bool InFrame(double x,double y,double z,double more=1){
        x-=px;y-=py;z-=pz;double d=x*look[6]+y*look[7]+z*look[8];
        return d>.03&&Math.Abs(x*look[0]+y*look[1]+z*look[2])<d*wide*more&&Math.Abs(x*look[3]+y*look[4]+z*look[5])<d*tall*more;
    }
    // Something real between the eye and this one, asked now and not remembered.
    bool Relieved(Unit u){
        double d=Far(u),far=d-u.size*.3-.06;if(probe==null||far<=.05)return true;
        double x=(u.x-px)/d,y=(u.y-py)/d,z=(u.z-pz)/d,t=probe(px,py,pz,x,y,z,far,0,other);if(t<0){u.buried=0;return true;}
        // The relief has only an outer side. Closed from the eye and open towards it: the body is inside a thing that has been measured or moved
        // just now. It comes out on the side of the player, where nobody has seen it going in.
        if(!u.Crawls&&u.stage!=Stage.Rest&&u.dig<=0){
            double back=probe(u.x,u.y,u.z,-x,-y,-z,d-.05,0,other);if(back<0)back=d-.05;back-=.04;
            double skin=back<.02?-1:probe(u.x-x*back,u.y-y*back,u.z-z*back,x,y,z,back,0,other);
            // Only its corner has been touched from behind: back again, not through the whole thing.
            double past=skin<0||probe(u.x,u.y,u.z,x,y,z,.12,0,other)>=0?-1:probe(u.x+x*.08,u.y+y*.08,u.z+z*.08,-x,-y,-z,.08,0,other);
            if(past>=0){u.buried=0;double go=.08-past+.03;u.ox=u.x+x*go;u.oy=u.y+y*go;u.oz=u.z+z*go;u.safe=true;u.backing=12;u.near=false;}
            else if(skin<0)u.buried=0;else if(++u.buried>=2){u.dig=back-skin+.05+u.size*.5;u.buried=0;dug++;}
        }
        return false;
    }
    public int dug;
    // A new one must not begin inside a thing: how far this place has to come towards the player to be outside, 0 when it is free. The relief has only an
    // outer side, so a place is inside when the way from the eye is closed just before it and the way back out of it meets nothing.
    protected double Within(double x,double y,double z){
        double dx=x-px,dy=y-py,dz=z-pz,d=Math.Sqrt(dx*dx+dy*dy+dz*dz);if(probe==null||d<.3)return 0;dx/=d;dy/=d;dz/=d;
        if(probe(px,py,pz,dx,dy,dz,d,0,other)<0)return 0;
        double back=probe(x,y,z,-dx,-dy,-dz,d-.05,0,other);if(back<0)back=d-.05;back-=.04;if(back<.02)return 0;
        double skin=probe(x-dx*back,y-dy*back,z-dz*back,dx,dy,dz,back,0,other);return skin<0?0:back-skin;
    }
    protected bool Line(Unit u,bool picture){u.hid=!Relieved(u);return !Blocked(u)&&!(picture&&masked!=null&&masked(u.x,u.y,u.z));}
    static bool Acts(Unit u){return u.stage==Stage.Warn||u.stage==Stage.Attack;}
    // What the player could see in this step. The line of an attacker is asked thirty times a second, that of the others as often as they look themselves.
    protected void Notice(){
        foreach(Unit u in units){
            if(u.stage==Stage.Down)continue;
            if(u.dig>0){double d=Math.Max(.05,Far(u)),go=Math.Min(u.dig,5*Step120);u.dig-=go;if(d>.5){u.x+=(px-u.x)/d*go;u.y+=(py-u.y)/d*go;u.z+=(pz-u.z)/d*go;}else u.dig=0;u.vx=u.vy=u.vz=0;u.near=u.safe=false;}
            bool acts=Acts(u);int every=acts?4:senseEvery*2;
            if(u.clearAt<0){u.clearAt=tick;u.line=true;}
            if((tick+u.turn)%every==0)u.line=Line(u,acts);
            if(u.line)u.clearAt=tick;
            u.shown=u.line&&u.stage!=Stage.Spawn&&InFrame(u.x,u.y,u.z);if(u.shown){if(u.kind<5)met[u.breed]=true;else if(u.kind==6)bossMet=true;}
            if(u.shown){u.seen++;u.seenAt=tick;u.dared=0;}
        }
    }
    protected bool JustSeen(Unit u){return u.seen>=Ticks(SeenSeconds)&&tick-u.seenAt<=Ticks(GraceSeconds);}
    // How far a blow of this one can reach at all, whatever its own rule says.
    double Longest(Unit u){return u.breed==0?(u.kind==6?Reach:Of(u).range)+u.size*.5+.08:u.Crawls?u.kin.strike+u.kin.attack.range+u.size*.5+.9:u.kin.attack.range+u.size*.5+.08;}
    // Asked in the very moment of the blow.
    public Spared Judge(Unit u){
        if(done||hp<=0)return Spared.Over;
        if(!steady||Held)return Spared.Lost;
        if(tick<safeUntil)return Spared.Shield;                       // two of them cannot bite in the same moment, and a pause gives time to look around
        if(u.hp<=0||!units.Contains(u))return Spared.Gone;
        if(u.stage!=Stage.Attack)return Spared.Unready;
        if(Far(u)>Longest(u))return Spared.Far;
        if(!Line(u,true))return Spared.Hidden;
        if(!JustSeen(u))return Spared.Unseen;
        return Spared.None;
    }
    protected void Called(Unit u){u.seen=0;u.calledAt=u.age;u.since=u.age;u.blindSide=!Seen(u);}
    // Around the player into the picture, never through the head. Returns false when it is there, or when its patience is over.
    public int came;       // attackers that have flown into the picture first
    protected bool Come(Unit u,double radius,double speed){
        if(u.shown||tick-u.seenAt<Ticks(.12)&&u.seen>0){if(u.blindSide){u.blindSide=false;came++;}return false;}
        u.since=u.age;
        double x=u.x-px,y=u.y-py,z=u.z-pz,d=Math.Max(.05,Math.Sqrt(x*x+y*y+z*z));x/=d;y/=d;z/=d;
        // Not to the floor or the ceiling: the picture has a lower and an upper half.
        double lx=look[6],ly=Math.Max(-.75,Math.Min(.6,look[7])),lz=look[8],n=Math.Sqrt(lx*lx+lz*lz);if(n<.05){lx=look[3];lz=look[5];if(look[7]>0){lx=-lx;lz=-lz;}n=Math.Max(.05,Math.Sqrt(lx*lx+lz*lz));}
        double flat=Math.Sqrt(1-ly*ly);lx=lx/n*flat;lz=lz/n*flat;
        double turn=Math.Atan2(lx,lz)-Math.Atan2(x,z);turn=Math.Atan2(Math.Sin(turn),Math.Cos(turn));
        if(Math.Abs(turn)>2.9)turn=u.offset>0?2.9:-2.9;
        double go=Math.Atan2(x,z)+Math.Sign(turn)*Math.Min(.6,Math.Abs(turn)),part=Math.Min(1,.6/Math.Max(.6,Math.Abs(turn))),h=y+(ly-y)*part,c=Math.Sqrt(Math.Max(.1,1-h*h));
        double wx=px+Math.Sin(go)*c*radius-u.x,wy=py+h*radius-u.y,wz=pz+Math.Cos(go)*c*radius-u.z,w=Math.Max(.05,Math.Sqrt(wx*wx+wy*wy+wz*wz)),v=speed*Math.Min(1,w/.25);
        u.wx=wx/w*v;u.wy=wy/w*v;u.wz=wz/w*v;return true;
    }
    // Its turn is over without a blow. The place among the attackers goes to the next one at once, so a player who does not look around is not safe from all.
    protected void Yield(Unit u){u.shyUntil=tick+Ticks(14);u.dared++;attackAt=Math.Min(attackAt,tick+Ticks(.4));}
    protected bool Tired(Unit u){return u.age-u.calledAt>Ticks(ComeSeconds);}

    // ---------- nobody waits where the player cannot get at it ----------
    // The line to the eye has been closed for a long time although it has looked for other ways: a fly in a wall, under the floor, in the next room.
    // First new destinations, then a checked free place outside the picture. Whoever can be seen, or could be seen by a turn, is never touched.
    public const double SeekSeconds=9,HelpSeconds=18;
    public int rescued,sought;
    protected virtual bool Last { get { return false; } }
    // The last one has not been found for a while: its voice gets louder and the arrow to it larger. There is no sign over it.
    public bool Sought(Unit u){return Last&&u.kind<5&&!u.shown&&tick-Math.Max(u.seenAt,0)>Ticks(12);}
    public int changed;
    protected void Rescue(){
        // Somebody on the floor has threatened twice and the player never looked down: it crawls away unseen, and a fly comes at the height of the eyes
        // in its place. The number of enemies stays the same. Not a wounded one, not a big one, not a helper.
        for(int i=0;i<units.Count;i++){
            Unit o=units[i];if(!o.Crawls||o.dared<2||o.kind>3||o.called||o.hp<o.full||o.stage!=Stage.Patrol||o.shown||tick-o.seenAt<Ticks(4)||InFrame(o.x,o.y,o.z,1.25))continue;
            var u=new Unit(o.kind,rules){home=o.home};Enter(u,Now);units[i]=u;changed++;
        }
        foreach(Unit u in units){
            if(u.kind==5||u.stage==Stage.Down||u.stage==Stage.Spawn)continue;
            bool odd=double.IsNaN(u.x+u.y+u.z+u.vx+u.vy+u.vz)||Far(u)>Math.Max(9,Now.far+6);
            double shut=(tick-u.clearAt)/(double)Rate;
            // A creature that has not left its hole for long and is the last one, or keeps out of the reach of the hand.
            if(u.Crawls&&u.air==Unit.Feet){double hx=u.x-u.holeX,hy=u.y-u.holeY,hz=u.z-u.holeZ;if(hx*hx+hy*hy+hz*hz>.35*.35){u.holeX=u.x;u.holeY=u.y;u.holeZ=u.z;u.holeAt=tick;}}else u.holeAt=tick;
            bool caught=(Last||Swings)&&tick-u.holeAt>Ticks(20)&&!u.shown&&tick-u.seenAt>Ticks(2);
            // It walks up and down behind a wall and only now and then passes the door: with the swatter nobody would ever get it.
            if(u.handAt<0||u.line&&Far(u)<1.7)u.handAt=tick;
            caught|=(Last||Swings)&&u.Crawls&&!u.line&&tick-u.handAt>Ticks(30)&&tick-u.seenAt>Ticks(2);
            if(!odd&&!caught&&(shut<SeekSeconds||u.shown))continue;
            if(!odd&&!caught&&shut<HelpSeconds){if((tick-u.clearAt)%Ticks(3)==0){sought++;Urge(u);}continue;}
            if(!odd&&tick-u.movedAt<Ticks(4))continue;
            // While its hiding place is in the picture it waits a little longer: a part of the body may show.
            if(!odd&&InFrame(u.x,u.y,u.z,1.1)&&shut<HelpSeconds+6)continue;
            if(!odd&&Line(u,false)&&(!caught||InFrame(u.x,u.y,u.z,1.1))){u.clearAt=tick;continue;}      // the player has just found a way to look at it
            u.movedAt=u.holeAt=u.handAt=tick;if(Bring(u))rescued++;
        }
    }
    void Urge(Unit u){
        if(u.Crawls){if(u.air==Unit.Feet&&u.stage==Stage.Patrol){bool was=u.exposed;u.exposed=true;u.since=0;Wish(u,Now,false);u.exposed=was;}return;}
        if(u.stage==Stage.Rest){u.until=u.age;return;}
        if(u.stage==Stage.Patrol&&u.kind<5){u.Up();Aim(u);}
    }
    bool Bring(Unit u){
        double ox=u.x,oy=u.y,oz=u.z;Level l=Now;
        if(double.IsNaN(ox+oy+oz)){u.x=px;u.y=py;u.z=pz+l.far;}
        u.vx=u.vy=u.vz=u.wx=u.wy=u.wz=0;
        if(u.Crawls){
            var on=u.on;var trail=u.trail;int air=u.air;double ux=u.ux,uy=u.uy,uz=u.uz,hx=u.hx,hy=u.hy,hz=u.hz;
            for(int i=0;i<12;i++){
                u.exposed=true;bool ok=Emerge(u,l);u.exposed=false;if(!ok)break;
                if(InFrame(u.x,u.y,u.z,1.25)||!Line(u,false))continue;
                u.stage=Stage.Patrol;u.since=0;u.clearAt=tick;u.line=true;return true;
            }
            u.x=ox;u.y=oy;u.z=oz;u.gx=ox;u.gy=oy;u.gz=oz;u.on=on;u.trail=trail;u.air=air;u.ux=ux;u.uy=uy;u.uz=uz;u.hx=hx;u.hy=hy;u.hz=hz;return false;
        }
        for(int i=0;i<40;i++){
            double a=Pick(-1,1)*Around(l),d=Pick(1.0,Math.Max(1.4,l.far));
            u.gx=px+Math.Sin(a)*d;u.gz=pz+Math.Cos(a)*d;u.gy=py+Pick(-.3,.5);Inside(u);
            if(InFrame(u.gx,u.gy,u.gz,1.25))continue;
            double x=u.gx-px,y=u.gy-py,z=u.gz-pz;if(x*x+y*y+z*z<.7*.7)continue;
            u.x=u.gx;u.y=u.gy;u.z=u.gz;if(!Line(u,false)){u.x=ox;u.y=oy;u.z=oz;continue;}
            u.Up();u.stage=Stage.Patrol;u.safe=u.near=false;u.hid=false;u.locked=u.open=false;u.clearAt=tick;u.line=true;u.ox=u.x;u.oy=u.y;u.oz=u.z;if(u.kind<5&&u.breed!=Parasite)Aim(u);return true;
        }
        return false;
    }
}
public partial class Unit {
    public bool line;           // the last answer about the free line to the eye
    public double holeX,holeY,holeZ;public int holeAt;      // where a walking one stays, and since when
    public double dig;           // metres to go out of a thing
    public int buried;           // answers in a row that it is inside a thing
    public bool exposed;         // looks only for places that can be seen
}
}
