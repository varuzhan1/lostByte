using System;
using System.Collections.Generic;

namespace Rift {
public enum Place { Floor, Table, Wall, Ceiling }
// A flat piece of the room in the frame of the player: metres, x right, y up from the eyes, z forward.
public class Surface {
    public Place place;
    public double x,y,z;         // the middle
    public double ax,ay,az;      // half of the first side
    public double bx,by,bz;      // half of the second side
    public double nx,ny,nz;      // across it, length 1
    public double[] edge;        // the outline that the phone has really seen: pairs of metres along the two sides; null is the whole piece
    double la,lb;
    public bool patch;           // a small piece of the relief under one fly, not a plane
    public bool guess;           // not found by the phone: the floor goes on beyond what has been seen, or the plain room of the tests
    public Surface(Place kind,double[] middle,double[] a,double[] b){
        place=kind;x=middle[0];y=middle[1];z=middle[2];ax=a[0];ay=a[1];az=a[2];bx=b[0];by=b[1];bz=b[2];
        nx=ay*bz-az*by;ny=az*bx-ax*bz;nz=ax*by-ay*bx;double n=Math.Max(1e-9,Math.Sqrt(nx*nx+ny*ny+nz*nz));nx/=n;ny/=n;nz/=n;
        la=Math.Max(1e-6,Math.Sqrt(ax*ax+ay*ay+az*az));lb=Math.Max(1e-6,Math.Sqrt(bx*bx+by*by+bz*bz));
    }
    // Metres from the plane, the sign tells the side.
    public double Side(double px,double py,double pz){return (px-x)*nx+(py-y)*ny+(pz-z)*nz;}
    public bool Covers(double px,double py,double pz,double more){
        double u=((px-x)*ax+(py-y)*ay+(pz-z)*az)/la,v=((px-x)*bx+(py-y)*by+(pz-z)*bz)/lb;
        return Math.Abs(u)<=la+more&&Math.Abs(v)<=lb+more;
    }
    // Inside the seen outline. Where the phone has only guessed a corner there may be a door or air.
    // margin: a round thing of this radius lies on it with its whole base, also beside an inner corner of the outline.
    public bool Holds(double px,double py,double pz,double margin=0){
        if(margin>0)return Fits(px,py,pz,margin);
        if(edge==null||edge.Length<6)return Covers(px,py,pz,0);
        double u=((px-x)*ax+(py-y)*ay+(pz-z)*az)/la,v=((px-x)*bx+(py-y)*by+(pz-z)*bz)/lb;bool inside=false;
        for(int i=0,j=edge.Length-2;i<edge.Length;j=i,i+=2)
            if((edge[i+1]>v)!=(edge[j+1]>v)&&u<(edge[j]-edge[i])*(v-edge[i+1])/(edge[j+1]-edge[i+1])+edge[i])inside=!inside;
        return inside;
    }
    bool Fits(double px,double py,double pz,double r){
        double u=((px-x)*ax+(py-y)*ay+(pz-z)*az)/la,v=((px-x)*bx+(py-y)*by+(pz-z)*bz)/lb;
        if(edge==null||edge.Length<6)return Math.Abs(u)<=la-r&&Math.Abs(v)<=lb-r;
        if(!Holds(px,py,pz))return false;
        for(int i=0,j=edge.Length-2;i<edge.Length;j=i,i+=2){
            double dx=edge[i]-edge[j],dy=edge[i+1]-edge[j+1],n=dx*dx+dy*dy,t=n<1e-12?0:Math.Max(0,Math.Min(1,((u-edge[j])*dx+(v-edge[j+1])*dy)/n));
            double ex=u-edge[j]-dx*t,ey=v-edge[j+1]-dy*t;if(ex*ex+ey*ey<r*r)return false;
        }
        return true;
    }
    // A point that has slipped over a trembling outline by no more than this many metres is taken back to the middle.
    public bool Pull(ref double px,ref double py,ref double pz,double most){
        if(Holds(px,py,pz))return true;
        double dx=x-px,dy=y-py,dz=z-pz,s=dx*nx+dy*ny+dz*nz;dx-=nx*s;dy-=ny*s;dz-=nz*s;double n=Math.Sqrt(dx*dx+dy*dy+dz*dz);if(n<1e-6)return false;
        for(double k=.02;k<=most+1e-9;k+=.02)if(Holds(px+dx/n*k,py+dy/n*k,pz+dz/n*k)){px+=dx/n*k;py+=dy/n*k;pz+=dz/n*k;return true;}
        return false;
    }
    // Metres along a ray of length 1 to this piece, or -1.
    public double Hit(double ox,double oy,double oz,double dx,double dy,double dz){
        double k=dx*nx+dy*ny+dz*nz;if(Math.Abs(k)<1e-4)return -1;
        double t=-Side(ox,oy,oz)/k;return t>.05&&Covers(ox+dx*t,oy+dy*t,oz+dz*t,0)?t:-1;
    }
    // A room of 6.4 x 3 x 6.4 metres with the player in the middle: the virtual hall has exactly these walls (Art/Hall.cs).
    // Also used when the phone knows nothing about the real room.
    public const double Half=3.2,Floor=-1.65,Top=1.35;
    public static List<Surface> Plain(){
        double y=(Floor+Top)/2,h=(Top-Floor)/2,s=Half;
        var list=new List<Surface>{
            new Surface(Place.Floor,new[]{0,Floor,0},new[]{s,0,0},new[]{0,0,s}),
            new Surface(Place.Wall,new[]{0,y,s},new[]{s,0,0},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{0,y,-s},new[]{s,0,0},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{-s,y,0},new[]{0,0,s},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{s,y,0},new[]{0,0,s},new[]{0,h,0}),
            new Surface(Place.Ceiling,new[]{0,Top,0},new[]{s,0,0},new[]{0,0,s})};
        foreach(Surface o in list)o.guess=true;return list;
    }
}
// One level of the story. All the numbers and texts live in Resources/Story.json.
[Serializable]
public class Quest {
    public string id,goal;                 // goal: hunt, source, nests, waves, boss; endless and defend only in the modes
    public int chapter,number;
    public string en,ru,briefEn,briefRu;
    public Level level;                    // how the flies move and bite, the same fields as in Balance.json
    public int nests,nestHealth,nestGuards,brood;   // brood: flies that one nest can let out; an empty nest dries up
    public double nestSeconds;             // a nest lets out a new fly
    public int[] waves;
    public int waveHeal;                   // health after every wave
    public double landing;                 // chance to sit down instead of flying on
    public int bossHealth,bossCalls;       // flies called at every change of its behaviour
    public double bossSize,bossSeconds,shell;   // pause between its attacks; share of the damage that passes when it is closed
    public int accuracy;                   // per cent for the third star
    public int champion;                   // of waves: this species (Beasts.cs) leads the last one
    // The same mode with another boss, for the trial of a week: a few flies first, then the big one.
    public Quest With(int breed){var q=(Quest)MemberwiseClone();q.champion=breed;q.goal="waves";q.waves=new[]{3,3};q.trick=null;q.bossHealth=0;q.limit=240;return q;}
    public string[] meets;                 // cards of the bestiary that are met here for the first time: a victory opens them
    public int rank;                       // the rank of the account that this mission asks for, the first one of a chapter
    public double mutants;                 // chance of a rare mutation; 0: the usual one of its chapter
    public bool last;                      // of an infected room: the boss always comes, after the last source
    public bool Meets(string card){return meets!=null&&Array.IndexOf(meets,card)>=0;}
    public int bossSkin;                   // the look of the boss: 0 is the Queen
    public bool silent;                    // no arrows to the nests: only the ear helps
    public int xp;
    public int rooms;                      // rooms or stages that follow each other; 0 is one
    public int fronts;                     // sides from which one wave comes: 0 all, 1 one, 2 two opposite ones
    public bool mutant;                    // the boss attacks in series and hides in its last phase
    public string trick;                   // the own attack of the boss: call, flank or spit
    public string mode;                    // a game outside the campaign (Resources/Modes.json): it has a record instead of stars
    public bool Extra { get { return !string.IsNullOrEmpty(mode); } }
    public string after;                   // the mission that opens the mode
    public int limit;                      // seconds for the whole game, 0 is no limit
    public bool fragile;                   // one bite ends the game
    public int cake;                       // health of the thing that is defended
    public bool Waves { get { return goal=="waves"||goal=="endless"||goal=="defend"; } }
    public string unlock;                  // before the save of version 3 a first victory gave this weapon
    public int Rooms { get { return Math.Max(1,rooms); } }
    public Quest With(Grade g){
        var q=(Quest)MemberwiseClone();
        q.level=level.With(g);q.bossCalls=g.Count(bossCalls);q.brood=g.Count(brood);q.nestGuards=g.Count(nestGuards);
        if(waves!=null){q.waves=new int[waves.Length];for(int i=0;i<waves.Length;i++)q.waves[i]=g.Count(waves[i]);}
        return q;
    }
    // How much of the work is done when this room is empty.
    public static int Share(int all,int room,int rooms){return (all*room+rooms-1)/rooms;}
}
[Serializable]
public class Story {
    public Quest[] quests;
    public string first;                   // the weapon everybody has from the beginning
    public string[] chaptersEn,chaptersRu;
    public string[] alertsEn,alertsRu;     // the warning before every chapter, and the last one after the campaign
    // The number of a weapon in Emitter.Arsenal: LK-W01 is 0, the swatter LK-W00 comes last.
    public static int Gun(string id){
        int n;if(string.IsNullOrEmpty(id)||id.Length!=6||!int.TryParse(id.Substring(4),out n)||n<0||n>10)return -1;
        return n==0?Emitter.Swatter:n-1;
    }
    public static string Id(int gun){return "LK-W"+(gun==Emitter.Swatter?0:gun+1).ToString("00");}
    // The mission that opens the weapon; -1: it is there from the beginning.
    public int Source(int gun){for(int i=0;i<quests.Length;i++)if(Gun(quests[i].unlock)==gun)return i;return -1;}
}

// A thing that lies in a cleared room and is taken once.
public class Gift { public bool placed,taken; public double x,y,z; public int kits; }

// The thing that the player defends. It stands on a table, or on its own stand on the floor.
public class Cake { public double x,y,z,stand; public int hp,full; public bool sure; public Surface top; }

public partial class Mission : Match {
    public Cake cake;
    Level now;                             // of an endless game: it grows with every wave
    bool giant;                            // the big fly of every fifth wave is still to come
    int roomAt;                            // when this room began
    public int quickRooms;                 // rooms that were cleared in a minute and a half
    public bool Endless { get { return quest.goal=="endless"; } }
    protected override bool Fragile { get { return quest!=null&&quest.fragile; } }
    public double SecondsLeft { get { return quest.limit<=0?-1:Math.Max(0,quest.limit-tick/(double)Rate); } }
    int WaveSize(int n){return Endless?grade.Count(Math.Min(14,3+n)):plan.waves[n-1];}
    public const int Nest=5,Queen=6;
    public readonly Quest quest,plan;      // as written in Story.json, and as changed by the difficulty
    public readonly List<Surface> room;
    public readonly Zones zones=new Zones();
    public int wave,found,phase;           // of the waves, of the sources, of the boss
    public int stage=1,emptied;            // the room now, the number of cleared ones
    public bool resting;                   // the room is empty; the next one begins only by the player
    public Gift gift;
    public Unit boss;
    int waveAt=-1,left,bossAt,reserve;
    double front;
    bool real;                             // the phone has found something in this room
    readonly List<Unit> born=new List<Unit>(),dry=new List<Unit>();
    public Mission(Quest q,Emitter[] config,Balance balance,List<Surface> surfaces,int seed=1,Grade hard=null,int gun=0,bool[] closed=null):base(config,balance,seed,hard){
        shut=closed;quest=q;if(q.meets!=null&&balance.breeds!=null)for(int i=0;i<balance.breeds.Length;i++)if(balance.breeds[i].fly?q.Meets(balance.breeds[i].id):q.Meets(balance.breeds[i].id)&&i+1!=q.champion)debut=i+1;
        plan=q.With(grade);weapon=gun;room=surfaces!=null&&surfaces.Count>0?surfaces:Surface.Plain();walls=room;level=q.number;
        real=room.Exists(o=>!o.guess);
        now=plan.level;Infect(seed);if(q.cake>0){cake=new Cake{hp=q.cake,full=q.cake};Serve();}
        spawnAt=Ticks(1.6);attackAt=spawnAt+Ticks(Now.attackSeconds);Open();
        if(q.goal=="boss")AddQueen();
        if(q.fragile)kits=0;
    }
    public override Level Now { get { return now??plan.level; } }
    public override int Levels { get { return 1; } }
    public int Rooms { get { return quest.Rooms; } }
    public override bool Held { get { return resting||zones.Away(px,py,pz); } }
    public bool Away { get { return !resting&&zones.Away(px,py,pz); } }
    // Flies of this room that are still to be destroyed: in the air and still to come. Only then the room is empty.
    protected override bool Last { get { return !Outbreak&&Left<=1; } }
    public int Left { get {
        int n=Flies+born.Count+reserve;
        if(Outbreak)return n+seeds+Sources;
        if(quest.goal=="hunt")n+=Quota-spawned;
        if(quest.Waves){n+=left+(giant?1:0);if(!Endless)for(int i=wave;i<LastWave;i++)n+=plan.waves[i];}
        foreach(Unit u in units)if(u.kind==Nest)n+=u.brood;
        return Math.Max(0,n);
    }}
    int Quota { get { return Quest.Share(plan.level.flies,stage,Rooms); } }
    int LastWave { get { return Endless?int.MaxValue:Quest.Share(plan.waves.Length,stage,Rooms); } }
    int NestsHere { get { return Quest.Share(quest.nests,stage,Rooms); } }
    // What is left to do, for the line under the score.
    public int Total { get {
        if(quest.goal=="hunt")return plan.level.flies;
        if(Endless)return 0;if(Outbreak)return 100;
        if(quest.Waves)return plan.waves.Length;
        return quest.goal=="boss"?3:quest.nests;
    }}
    public int Progress { get {
        if(quest.goal=="hunt")return cleared;
        if(Endless)return wave;if(Outbreak)return 100-(int)Math.Ceiling(infection.level);
        if(quest.Waves)return done&&outcome==1?plan.waves.Length:resting?wave:wave-1;
        return quest.goal=="boss"?phase:found;
    }}
    public int Stars { get {
        if(outcome!=1)return 0;
        int n=1;
        if(hp*2>=rules.health)n++;
        if(shots>0&&hits*100>=quest.accuracy*shots)n++;
        return n;
    }}
    // The parts of the reward. The factor of the difficulty is in each of them exactly once.
    public int GoalXp { get { return outcome==1?Paid(quest.xp*(2+Stars)/3.0):0; } }
    public int RoomXp { get { return Paid(emptied*rules.xpRoom+(quest.Extra&&quest.Waves?Math.Max(0,wave-1)*rules.xpWave:0)); } }
    public int FirstXp { get { return outcome==1?Paid(quest.xp*.5):0; } }      // only for the first victory: Progress.Add
    public int Xp { get { return KillXp+BonusXp+RoomXp+GoalXp; } }

    // ---------- rooms ----------
    void Open(){
        roomAt=tick;bonusTaken=false;gift=null;front=Next(-1,1)*Around(Now);
        if(quest.goal=="nests"){int n=NestsHere-found;for(int i=0;i<n;i++)AddNest(((i+.5)/n*2-1)*Around(Now));}
        if(quest.goal=="source")AddNest(Side());
        if(quest.goal=="nests"||quest.goal=="source")reserve=plan.nestGuards*(NestsHere-found);
        if(quest.Waves)StartWave(wave+1);
        Sow();
    }
    // here: the player stays, the next stage begins in the same room. Otherwise the new place must have been confirmed in zones.
    // Returns false when nothing begins: a cleared room never fills again by itself.
    public bool NextRoom(bool here){
        if(!resting||done)return false;
        if(here)zones.Stay();else if(zones.active==null||zones.active.cleared)return false;
        Collect();resting=false;stage++;swing=charge=-1;spawnAt=tick+Ticks(1.6);attackAt=spawnAt+Ticks(Now.attackSeconds);Open();return true;
    }
    // The medkit of a cleared room: by a touch or by the button, once.
    public bool Collect(){
        if(gift==null||gift.taken)return false;
        gift.taken=true;Gain(gift.kits);return true;
    }
    void Empty(){
        zones.Clear();emptied++;if(tick-roomAt<=Ticks(90))quickRooms++;reserve=0;swing=charge=-1;
        if(stage>=Rooms){End(1);return;}
        resting=true;gift=new Gift{kits=grade.kitRoom};Lay(gift);
    }
    // On a found surface that is near, open to the eye and not at the feet. If there is none, only the button gives it.
    void Lay(Gift g){
        double best=1e9;if(!real||bare)return;
        foreach(Surface s in room){
            if(s.guess||Math.Abs(s.ny)<.8||s.place==Place.Ceiling)continue;
            for(int i=0;i<24;i++){
                double a=Next(-.8,.8),b=Next(-.8,.8),x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,dx=x-px,dy=y-py,dz=z-pz,flat=Math.Sqrt(dx*dx+dz*dz);
                if(flat<.6||flat>2.4||dy>.2||!s.Holds(x,y,z)||Covered(x,y,z,s))continue;
                double miss=Math.Abs(flat-1.3)+(s.place==Place.Table?0:.5);if(miss>=best)continue;
                best=miss;g.placed=true;g.x=x;g.y=y;g.z=z;
            }
        }
    }
    bool Covered(double x,double y,double z,Surface own){
        double dx=x-px,dy=y-py,dz=z-pz,d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
        foreach(Surface s in room){if(s==own||s.guess)continue;double t=s.Hit(px,py,pz,dx/d,dy/d,dz/d);if(t>0&&t<d-.03)return true;}
        return false;
    }
    // The place on a found plane is inside a thing that stands or hangs before it: a wall goes on behind a wardrobe.
    bool Filled(double x,double y,double z,Surface s){double nx,ny,nz;Out(s,out nx,out ny,out nz);return Within(x+nx*.05,y+ny*.05,z+nz*.05)>0;}
    protected override double Entry(Level l){
        if(quest==null||quest.fronts==0)return base.Entry(l);
        return front+(quest.fronts==2&&spawned%2==1?Math.PI:0)+Next(-.55,.55);
    }
    // The room is empty when nothing is alive and nothing can come any more. A pause between waves is not a victory.
    void Check(){
        if(Outbreak||done||resting||born.Count>0||Flies>0||reserve>0&&!Finished)return;
        if(quest.Waves){
            if(left>0||giant||waveAt>=0)return;
            if(wave<LastWave){waveAt=tick+Ticks(rules.levelPauseSeconds);hp=Math.Min(rules.health,hp+quest.waveHeal);if(quest.Extra&&wave%5==0&&!Fragile)Gain(1);return;}
        }else if(!Finished)return;
        Empty();
    }
    bool Finished { get {
        if(quest.goal=="hunt")return spawned>=Quota;
        if(quest.goal=="boss")return phase==3;
        return !quest.Waves&&found>=NestsHere;
    }}
    public bool Waiting { get { return waveAt>=0; } }

    double Side(){return (random.Next(2)==0?-1:1)*Next(.25,.95)*Around(Now);}
    // Three models of nests, the numbers after the seven flies: the first lets out house and green flies, the second horseflies and bluebottles,
    // the third belongs to the last chapter. Their shares follow the flies of the mission.
    public const int NestWet=7,NestPear=8,NestLeaf=9;
    int NestSkin(){
        if(quest.chapter>2)return NestLeaf;
        var mix=plan.level.mix;double all=0,big=mix[2]+mix[3];foreach(int m in mix)all+=m;int n=found+units.FindAll(o=>o.kind==Nest).Count;
        return Math.Floor((n+1)*big/all+.5)>Math.Floor(n*big/all+.5)?NestPear:NestWet;
    }
    int Hatch(Unit nest){
        var mix=Now.mix;int first=nest.skin==NestPear?2:0,sum=mix[first]+mix[first+1];
        if(nest.skin!=NestWet&&nest.skin!=NestPear||sum==0)return Kind(Now);
        return random.Next(sum)<mix[first]?first:first+1;
    }
    public const double NestBase=.58;      // the radius of its foot in lengths of the nest
    // angle: the wanted direction from the player, radians from the first view to the right. old: the nest that looks for another place.
    bool AddNest(double angle,bool found=false,Unit old=null,double small=0){
        if(room.Count==0)return false;      // the map has just been lost: nothing to build on
        Surface s=null;double best=1e9,u0=0,v0=0,big=small>0?small:old!=null&&old.focus?old.size:rules.flySize[Nest];
        // A small one for a room with nothing but shelves and narrow tables: it never hangs over an edge.
        for(int round=0;round<2&&s==null;round++){if(round>0)big*=.7;for(int i=0;i<90;i++){
            var c=room[random.Next(room.Count)];double a=Next(-.85,.85),b=Next(-.75,.75);
            double x=c.x+c.ax*a+c.bx*b-px,z=c.z+c.az*a+c.bz*b-pz,y=c.y+c.ay*a+c.by*b-py,flat=Math.Sqrt(x*x+z*z);
            if(flat<.9||found&&c.guess||!c.Holds(px+x,py+y,pz+z,big*NestBase))continue;
            double turn=Math.Atan2(x,z)-angle;turn=Math.Abs(Math.Atan2(Math.Sin(turn),Math.Cos(turn)));
            double miss=turn+Math.Max(0,Math.Abs(y/flat)-.55)*3+Math.Max(0,flat-3.6)*.5;
            if(Outbreak&&Swings)miss+=Math.Max(0,flat-1.6)*1.5+Math.Max(0,Math.Abs(y+.2)-.7)*2;      // the hand has to reach it
            // Not behind the back of a sofa, seen from here.
            if(Outbreak&&probe!=null){double far=Math.Sqrt(flat*flat+y*y);if(probe(px,py,pz,x/far,y/far,z/far,far-.15,0,felt)>=0)miss+=4;}
            if(real&&c.guess)miss+=8;                   // a surface that has been seen is better than a guess
            if(Filled(px+x,py+y,pz+z,c))miss+=8;else if(Covered(px+x,py+y,pz+z,c))miss+=6;      // not behind a wall and not under a table
            foreach(Unit o in units)if(o.kind==Nest&&o!=old){double dx=o.x-x-px,dy=o.y-y-py,dz=o.z-z-pz;if(dx*dx+dy*dy+dz*dz<1)miss+=3;}
            if(found&&old!=null){double dx=old.x-x-px,dy=old.y-y-py,dz=old.z-z-pz;miss+=.8*Math.Sqrt(dx*dx+dy*dy+dz*dz);}
            if(miss<best){best=miss;s=c;u0=a;v0=b;}
        }}
        if(s==null){if(found)return false;s=room[0];}
        var n=new Unit(Nest,rules){stage=Stage.Rest,place=room.IndexOf(s),on=s,size=big,skin=NestSkin()};
        n.hp=n.full=quest.nestHealth;n.brood=Math.Max(1,plan.brood);n.until=Ticks(quest.nestSeconds*Next(.4,1));
        n.x=s.x+s.ax*u0+s.bx*v0;n.y=s.y+s.ay*u0+s.by*v0;n.z=s.z+s.az*u0+s.bz*v0;
        units.Add(n);return true;
    }
    // The map of the room gets better during the game: a nest follows its surface, also when two planes have become one. A plane that is missing
    // in one answer of the phone changes nothing: only after some seconds of the game, and the game stands while the phone is lost,
    // the nest looks for another place, the nearest good one.
    public const double LooseSeconds=3;
    void Fasten(){
        if(!real)return;
        foreach(Unit n in units.FindAll(u=>u.kind==Nest)){
            Surface own=null;double best=.3,ox=0,oy=0,oz=0;
            foreach(Surface s in room){
                if(s.guess||n.on!=null&&Math.Abs(s.nx*n.on.nx+s.ny*n.on.ny+s.nz*n.on.nz)<.9)continue;
                double d=s.Side(n.x,n.y,n.z);if(Math.Abs(d)>=best)continue;
                double x=n.x-s.nx*d,y=n.y-s.ny*d,z=n.z-s.nz*d;if(!s.Pull(ref x,ref y,ref z,.10))continue;
                best=Math.Abs(d);own=s;ox=x;oy=y;oz=z;
            }
            if(own!=null){n.x=ox;n.y=oy;n.z=oz;n.on=own;n.looseAt=-1;continue;}
            if(n.looseAt<0)n.looseAt=tick;
            if(tick-n.looseAt<Ticks(LooseSeconds)||!AddNest(Math.Atan2(n.x-px,n.z-pz),true,n))continue;
            Replace(n);
        }
    }
    // The place of a fly on the new map: the same surface, a little moved or grown. Then `to` is the new one and the place lies on it.
    bool Same(Unit u,Surface was){
        Surface own=null;double best=.15,ox=0,oy=0,oz=0;
        foreach(Surface s in room){
            if(s.guess!=was.guess||Math.Abs(s.nx*was.nx+s.ny*was.ny+s.nz*was.nz)<.9)continue;
            double d=s.Side(u.gx,u.gy,u.gz);if(Math.Abs(d)>=best)continue;
            double x=u.gx-s.nx*d,y=u.gy-s.ny*d,z=u.gz-s.nz*d;if(!s.Pull(ref x,ref y,ref z,.10))continue;
            best=Math.Abs(d);own=s;ox=x;oy=y;oz=z;
        }
        if(own==null)return false;
        u.gx=ox;u.gy=oy;u.gz=oz;u.to=own;return true;
    }
    // The same for a fly that sits: it moves with its surface, and it flies up when the surface is gone, a chair that has been taken away.
    void Cling(){
        if(!real)return;
        foreach(Unit u in units){
            if(u.kind>=Nest||u.stage!=Stage.Rest||u.eats||u.on==null||u.on.guess||u.on.patch)continue;
            if(Same(u,u.on)){u.on=u.to;u.lostAt=-1;}
            else if(u.lostAt<0)u.lostAt=u.age;else if(u.age-u.lostAt>Ticks(1.5))u.until=u.age;
        }
    }
    // The nest goes to the place that has just been found. It stays the same one: health, brood, its flies, its voice and its model.
    void Replace(Unit old){
        Unit n=units[units.Count-1];units.RemoveAt(units.Count-1);
        old.x=n.x;old.y=n.y;old.z=n.z;old.on=n.on;old.place=n.place;old.size=n.size;old.looseAt=-1;
        if(!units.Contains(old))units.Add(old);
    }
    // The phone looks at a real room but has not found a surface yet: nobody sits down in the air.
    public bool bare;
    // The planes grow while the player looks around. Those who sit already keep their places.
    public void Learn(List<Surface> seen){
        real=seen.Count>0;
        double floor=1e9;foreach(Surface s in seen)if(s.place==Place.Floor&&s.y<floor)floor=s.y;
        // Only this room: the planes of the rooms before are far away or behind walls.
        var list=seen.FindAll(o=>Math.Abs(o.Side(px,py,pz))<5.5&&o.Covers(px,py,pz,5.5));
        // The floor goes on beyond the part that has been seen. Without any floor it is taken at the height of a standing person.
        list.Add(new Surface(Place.Floor,new[]{px,floor<1e8?floor:py+Surface.Floor,pz},new[]{3.0,0,0},new[]{0,0,3.0}){guess=true});
        room.Clear();room.AddRange(list);
        Fasten();
        if(cake!=null&&!cake.sure&&real&&!units.Exists(u=>u.eats&&u.stage==Stage.Rest))Serve();
        // Whoever is on the way down goes on when its place is still there: the phone answers every two seconds, a landing takes as long.
        foreach(Unit u in units)if(u.kind<Nest&&u.Lands&&u.stage!=Stage.Rest){
            if(u.to!=null&&(u.to.patch&&probe!=null||Same(u,u.to))){if(!u.to.patch)u.place=room.IndexOf(u.to);continue;}
            u.Up();base.Aim(u);
        }
        Cling();Reroot();
    }
    // The camera has found real surfaces: everybody moves over to them.
    public void Refit(List<Surface> real){
        if(cake!=null)cake.sure=false;
        placed=true;Learn(real);bare=false;if(cake!=null&&!cake.sure)Serve();
        foreach(Unit u in units)if(u.kind<Nest&&u.Lands){u.Up();if(u.stage==Stage.Rest)u.stage=Stage.Patrol;base.Aim(u);}
        // The room is smaller than the plan of the fight: the boss waits before the wall, not behind it.
        if(boss!=null&&boss.age<Ticks(1.5)){boss.gx=boss.x;boss.gy=boss.y;boss.gz=boss.z;Inside(boss);boss.x=boss.gx;boss.y=boss.gy;boss.z=boss.gz;}
        var old=units.FindAll(u=>u.kind==Nest);units.RemoveAll(u=>u.kind==Nest);
        for(int i=0;i<old.Count;i++){
            if(quest.goal=="source")AddNest(Side());else AddNest(((i+.5)/old.Count*2-1)*Around(Now),false,old[i]);
            Replace(old[i]);
        }
    }
    // Where the cake stands: on a table that has been found, or on a stand on the floor, within reach of the hand.
    void Serve(){
        double best=1e9,y0=py+Surface.Floor;bool sure=false;Surface own=null;cake.stand=0;
        foreach(Surface s in room)if(s.place==Place.Floor){y0=s.y;if(!s.guess)sure=true;}
        cake.x=px;cake.z=pz+.95;cake.stand=.72;cake.y=y0+cake.stand;
        foreach(Surface s in room){
            if(s.guess||s.place!=Place.Table||Math.Abs(s.ny)<.8)continue;
            for(int i=0;i<24;i++){
                double a=Next(-.7,.7),b=Next(-.7,.7),x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,dx=x-px,dz=z-pz,flat=Math.Sqrt(dx*dx+dz*dz);
                if(flat<.5||flat>1.7||y>py-.2||!s.Holds(x,y,z)||Covered(x,y,z,s))continue;
                double miss=Math.Abs(flat-.9);if(miss>=best)continue;best=miss;cake.x=x;cake.y=y;cake.z=z;cake.stand=0;own=s;sure=true;
            }
        }
        // Without a table: any free side, not inside a wall.
        for(int i=0;own==null&&i<12;i++){double a=i*Math.PI/6,x=px+Math.Sin(a)*.95,z=pz+Math.Cos(a)*.95;if(Covered(x,cake.y,z,null))continue;cake.x=x;cake.z=z;break;}
        cake.sure=sure;cake.top=new Surface(Place.Table,new[]{cake.x,cake.y+.13,cake.z},new[]{.11,0,0},new[]{0,0,.11});
    }
    // The big one of every fifth wave: the huge fly, the mother of the spiders, the parasite, and again.
    void Giant(){
        int breed=Endless?wave%15==10?Mother:wave%15==0?Parasite:0:quest.champion;bool leads=breed==0||breed==Mother||breed==Parasite;if(Shut(breed))breed=0;
        // Another species leads as its own enlarged mutation.
        var u=new Unit(leads?4:0,rules);if(breed>0&&Kin(breed)!=null){Become(u,breed);if(!leads)Alter(u,1);}
        Enter(u,Now);if(leads)u.next=tick+Ticks(4);born.Add(u);spawned++;
    }
    protected override bool Known { get { return real; } }
    protected override bool Bare { get { return bare; } }
    protected override int Depth { get { return Endless?wave:99; } }
    protected override void Summon(Unit u,int breed,int many){
        if(Shut(breed))return;
        for(int i=0;i<many&&called<6&&Brood()+i<4;i++){var o=Helper(u,breed,Now);if(o!=null)born.Add(o);}
    }
    protected override void Throw(Unit u,bool web){
        double x=px-u.x,y=py-.03-u.y,z=pz-u.z,d=Math.Max(.1,Math.Sqrt(x*x+y*y+z*z));
        spits.Add(new Spit{x=u.x,y=u.y+u.uy*.05,z=u.z,vx=x/d*SpitSpeed,vy=y/d*SpitSpeed,vz=z/d*SpitSpeed,web=web});spat++;
    }
    void AddQueen(){
        boss=new Unit(Queen,rules){size=quest.bossSize,skin=quest.bossSkin>0?quest.bossSkin:Queen};
        boss.hp=boss.full=quest.bossHealth;boss.gx=px;boss.gy=py+.5;boss.gz=pz+Now.far+.3;Inside(boss);boss.x=boss.gx;boss.y=boss.gy;boss.z=boss.gz;boss.dartAt=int.MaxValue;
        units.Add(boss);bossAt=Ticks(4);
    }
    void StartWave(int number){
        wave=number;left=WaveSize(number);if(Endless){now=plan.level.Grow(number);giant=number%5==0;}
        else giant=quest.champion>0&&number==plan.waves.Length;
        waveAt=-1;front=Next(-1,1)*Math.PI;spawnAt=Math.Max(spawnAt,tick+Ticks(.6));
        attackAt=spawnAt+Ticks(Now.attackSeconds);
    }
    int Flies { get { int n=0;foreach(Unit u in units)if(u.kind<Nest)n++;return n; } }
    Unit Birth(Unit from){
        var u=new Unit(from==null?Kind(Now):Hatch(from),rules);hatching=from!=null;Nature(u,Now);hatching=false;Enter(u,Now);
        if(from!=null){
            // Out of the opening, not out of the wall.
            double k=from.size*.3*(from.on!=null&&from.on.Side(px,py,pz)<0?-1:1);u.home=from;from.brood--;u.x=from.x;u.y=from.y;u.z=from.z;
            if(from.on!=null){u.x+=from.on.nx*k;u.y+=from.on.ny*k;u.z+=from.on.nz*k;}
            // A nest behind the back of a sofa: the young one comes out over it, not inside it.
            double deep=Within(u.x,u.y,u.z);if(deep>0&&!u.Crawls){double d=Far(u),go=Math.Min(d-.6,deep+.05+u.size*.5);if(go>0){u.x+=(px-u.x)/d*go;u.y+=(py-u.y)/d*go;u.z+=(pz-u.z)/d*go;}}
        }
        born.Add(u);spawned++;return u;
    }
    protected override void Direct(){
        if(quest.limit>0&&tick>=Ticks(quest.limit)){End(-1);return;}
        Watch();Spread();if(done||cleanAt>=0)return;
        Level l=Now;int flies=Flies,crowd=Crowd(l);
        if(waveAt>=0){if(tick>=waveAt)StartWave(wave+1);}
        else if(tick>=spawnAt&&flies<crowd){
            bool more=Outbreak?Sources+seeds>0||Fighting:quest.goal=="hunt"?spawned<Quota:quest.Waves?left>0||giant:quest.goal=="boss"?reserve>0:reserve>0&&flies<Math.Max(1,plan.nestGuards);
            if(more){
                if(giant&&left==0){giant=false;Giant();}else{Birth(null);if(quest.Waves)left--;}if(quest.goal!="hunt"&&!quest.Waves&&!Outbreak)reserve--;
                spawnAt=tick+Ticks(l.spawnSeconds*Next(.8,1.2)*(1+.4*mercy));
            }
        }
        if(tick>=attackAt)Attack(l);
        foreach(Unit u in units){
            if(u.stage==Stage.Down)continue;
            if(u.kind==Nest){
                u.age++;if(u.flinch>0)u.flinch--;
                if(u.focus){if(u.age>=u.until)dry.Add(u);}
                else if(u.brood<=0){if(!units.Exists(o=>o.home==u)&&!born.Exists(o=>o.home==u))dry.Add(u);}
                else if(u.age>=u.until){if(flies+born.Count<crowd)Birth(u);u.until=u.age+Ticks(quest.nestSeconds*Next(.8,1.2));}
            }else if(u.kind==Queen)Rule(u,l);
            else if(Beast(u,l)){}
            else if(u.stage==Stage.Rest)Sit(u);
            else{
                Fly(u,l);
                // From the next room a wall is not a place to sit down: the way to it goes through the wall.
                if(probe!=null&&u.stage==Stage.Patrol&&u.to!=null&&u.to.place==Place.Wall&&!u.to.patch&&u.to.Side(u.x,u.y,u.z)*u.to.Side(px,py,pz)<0&&Math.Abs(u.to.Side(u.x,u.y,u.z))>.06)Aim(u);
                if(u.stage==Stage.Patrol&&u.eats&&Near(u,.12)){Alight(u,cake.top);u.since=u.age;u.vx=u.vy=u.vz=0;u.until=u.age+Ticks(Next(5,8));}
                else if(u.stage==Stage.Patrol&&u.to!=null&&Near(u,.10)){Alight(u,u.to);u.since=u.age;u.vx=u.vy=u.vz=0;u.until=u.age+Ticks(Next(1.4,3.4));}
            }
            if(done)return;
        }
        if(born.Count>0){units.AddRange(born);born.Clear();}
        if(spits.Count>0){Drip(l);if(done)return;}
        Ail();Spend();if(done||resting)return;
        // A nest without flies dries up: with the swatter it is also a way to win.
        if(dry.Count>0){foreach(Unit u in dry){u.stage=Stage.Down;units.Remove(u);if(Outbreak){sourcesEnded++;continue;}Nested();if(done||resting)break;}dry.Clear();}
    }
    static bool Near(Unit u,double r){double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;return x*x+y*y+z*z<r*r;}
    // The feet touch: the head keeps the direction of the flight.
    void Alight(Unit u,Surface s){
        u.stage=Stage.Rest;u.on=s;u.creep=0;u.stepAt=u.age+Ticks(Pick(.3,.9));u.lostAt=-1;u.near=false;
        Along(u,u.vx,u.vy,u.vz);
    }
    // A direction laid down on the surface under the fly.
    void Along(Unit u,double x,double y,double z){
        Surface s=u.on;double k=x*s.nx+y*s.ny+z*s.nz;x-=s.nx*k;y-=s.ny*k;z-=s.nz*k;double n=Math.Sqrt(x*x+y*y+z*z);
        if(n<.05){double a=Pick(0,2*Math.PI),la=Math.Sqrt(s.ax*s.ax+s.ay*s.ay+s.az*s.az);double tx=s.ax/la,ty=s.ay/la,tz=s.az/la,c=Math.Cos(a),q=Math.Sin(a);x=tx*c+(s.ny*tz-s.nz*ty)*q;y=ty*c+(s.nz*tx-s.nx*tz)*q;z=tz*c+(s.nx*ty-s.ny*tx)*q;n=1;}
        u.hx=x/n;u.hy=y/n;u.hz=z/n;
    }
    // On its feet: a few steps, a stop, a turn, a few steps again. Never over the edge that the phone has seen.
    void Walk(Unit u){
        if(u.eats||u.on==null||u.age-u.since<20)return;
        if(u.age>=u.stepAt){
            bool rests=u.creep>0;u.creep=rests?0:Pick(.045,.10)*Math.Min(1.6,u.size/.12);u.stepAt=u.age+Ticks(rests?Pick(.35,1.3):Pick(.35,1.1));
            if(!rests){double a=Pick(-1.1,1.1),c=Math.Cos(a),q=Math.Sin(a);Surface s=u.on;Along(u,u.hx*c+(s.ny*u.hz-s.nz*u.hy)*q,u.hy*c+(s.nz*u.hx-s.nx*u.hz)*q,u.hz*c+(s.nx*u.hy-s.ny*u.hx)*q);}
        }
        if(u.on.patch&&probe!=null&&(u.age+u.turn)%senseEvery==0){
            // On the relief it feels the place under its feet; when there is nothing any more, it flies up.
            double nx,ny,nz;Out(u.on,out nx,out ny,out nz);double ahead=u.creep>0?.03:0,x=u.gx+u.hx*ahead+nx*.07,y=u.gy+u.hy*ahead+ny*.07,z=u.gz+u.hz*ahead+nz*.07;
            double t=probe(x,y,z,-nx,-ny,-nz,.16,0,felt);
            if(t<0||felt[0]*nx+felt[1]*ny+felt[2]*nz<.75){
                if(u.creep>0){u.creep=0;u.hx=-u.hx;u.hy=-u.hy;u.hz=-u.hz;u.stepAt=u.age+Ticks(.4);}else if(t<0){if(u.lostAt<0)u.lostAt=u.age;else if(u.age-u.lostAt>Ticks(.8))u.until=u.age;}
            }else{
                u.lostAt=-1;double k=t-.07;u.gx-=nx*k;u.gy-=ny*k;u.gz-=nz*k;
                if(felt[0]*nx+felt[1]*ny+felt[2]*nz<.995){u.on=Patch(u.gx,u.gy,u.gz,felt[0],felt[1],felt[2]);Along(u,u.hx,u.hy,u.hz);}
            }
        }
        // Not into a gap that is narrower than the body, like the one between a bed and the wall: there is no way to take off from there.
        if(u.creep>0&&probe!=null&&(u.age+u.turn)%senseEvery==0){
            double nx,ny,nz;Out(u.on,out nx,out ny,out nz);double f=.03+u.size*.6;
            if(probe(u.gx+u.hx*f+nx*.02,u.gy+u.hy*f+ny*.02,u.gz+u.hz*f+nz*.02,nx,ny,nz,.08+u.size*.6,0,felt)>=0){u.creep=0;u.hx=-u.hx;u.hy=-u.hy;u.hz=-u.hz;u.stepAt=u.age+Ticks(.4);}
        }
        if(u.creep<=0)return;
        double go=u.creep*Step120,ex=u.gx+u.hx*go,ey=u.gy+u.hy*go,ez=u.gz+u.hz*go;
        if(!u.on.patch&&!u.on.Holds(ex+u.hx*u.size*.4,ey+u.hy*u.size*.4,ez+u.hz*u.size*.4)){u.creep=0;u.hx=-u.hx;u.hy=-u.hy;u.hz=-u.hz;u.stepAt=u.age+Ticks(Pick(.3,.8));return;}
        u.gx=ex;u.gy=ey;u.gz=ez;
    }
    readonly double[] felt=new double[3];
    // A small flat piece of the relief as a surface: the back of a sofa, a lamp, a chair.
    static Surface Patch(double x,double y,double z,double nx,double ny,double nz){
        double ax=nz,ay=0,az=-nx,n=Math.Sqrt(ax*ax+az*az);if(n<.05){ax=1;az=0;double k=nx;ax-=nx*k;ay-=ny*k;az-=nz*k;n=Math.Sqrt(ax*ax+ay*ay+az*az);}
        const double h=.09;ax*=h/n;ay*=h/n;az*=h/n;
        return new Surface(ny>.7?Place.Table:ny<-.7?Place.Ceiling:Place.Wall,new[]{x,y,z},new[]{ax,ay,az},new[]{ny*az-nz*ay,nz*ax-nx*az,nx*ay-ny*ax}){patch=true};
    }
    // A place to sit on the relief itself: seen from the player, flat enough for six feet.
    bool Seat(Unit u){
        if(probe==null||!real)return false;
        for(int i=0;i<5;i++){
            double a=Pick(-1,1)*Around(Now),e=Pick(-.75,.35),c=Math.Cos(e),dx=Math.Sin(a)*c,dy=Math.Sin(e),dz=Math.Cos(a)*c,t=probe(px,py,pz,dx,dy,dz,4,0,felt);
            if(t<.9)continue;
            double nx=felt[0],ny=felt[1],nz=felt[2],x=px+dx*t,y=py+dy*t,z=pz+dz*t;if(-(nx*dx+ny*dy+nz*dz)<.2)continue;
            var s=Patch(x,y,z,nx,ny,nz);bool flat=true;
            for(int k=0;k<4&&flat;k++){
                double p=k==0?.6:k==1?-.6:0,q=k==2?.6:k==3?-.6:0,ex=x+s.ax*p+s.bx*q+nx*.06,ey=y+s.ay*p+s.by*q+ny*.06,ez=z+s.az*p+s.bz*q+nz*.06,d=probe(ex,ey,ez,-nx,-ny,-nz,.12,0,felt);
                flat=d>=0&&Math.Abs(d-.06)<.03&&felt[0]*nx+felt[1]*ny+felt[2]*nz>.85;
            }
            if(!flat)continue;
            u.gx=x;u.gy=y;u.gz=z;u.to=s;u.turnAt=u.age;u.aimAt=u.age+Ticks(7);seats++;return true;
        }
        return false;
    }
    public int seats;
    // A moth sits down on a wall.
    bool Seat2(Unit u){
        for(int i=0;i<14;i++){
            var s=room[own.Next(room.Count)];if(s.place!=Place.Wall&&s.place!=Place.Ceiling||real&&s.guess)continue;
            double a=Pick(-.9,.9),b=Pick(-.9,.9),x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,flat=Flat(x-px,z-pz);
            if(flat<.9||flat>3.6||Math.Abs(y-py)>1||Math.Abs(Math.Atan2(x-px,z-pz))>Around(Now)||!s.Holds(x,y,z)||Covered(x,y,z,s)||Filled(x,y,z,s))continue;
            u.gx=x;u.gy=y;u.gz=z;u.place=room.IndexOf(s);u.to=s;u.turnAt=u.age;u.aimAt=u.age+Ticks(7);return true;
        }
        return false;
    }
    void Sit(Unit u){
        u.age++;if(u.flinch>0)u.flinch--;Mend(u);
        if(u.eats&&(u.age-u.since)%Rate==0){cake.hp=Math.Max(0,cake.hp-1);if(cake.hp==0){End(-1);return;}}
        if(Frightened(u)){Leave(u);return;}
        Walk(u);
        double nx,ny,nz;Out(u.on,out nx,out ny,out nz);double soft=(u.x-u.gx)*nx+(u.y-u.gy)*ny+(u.z-u.gz)*nz<-.01?.4:.1;
        u.x+=(u.gx-u.x)*soft;u.y+=(u.gy-u.y)*soft;u.z+=(u.gz-u.z)*soft;      // a soft touch; out of the thing at once
        if(u.age>=u.until)Leave(u);
    }
    void Leave(Unit u){
        Surface s=u.on;u.Up();u.creep=0;u.stage=Stage.Patrol;Dart(u,Now,true);u.tookAt=u.age;u.safe=u.near=false;if(s==null)return;
        // The legs push it off the surface, then the wings carry it away.
        double nx,ny,nz;Out(s,out nx,out ny,out nz);
        double k=u.wx*nx+u.wy*ny+u.wz*nz;if(k<.6){u.wx+=nx*(.6-k);u.wy+=ny*(.6-k);u.wz+=nz*(.6-k);}
        u.vx+=nx*.5;u.vy+=ny*.5;u.vz+=nz*.5;u.ox=u.x+nx*.02;u.oy=u.y+ny*.02;u.oz=u.z+nz*.02;u.safe=true;
    }
    protected override void Aim(Unit u){
        base.Aim(u);u.Up();
        // A medic keeps near a wounded friend.
        if(u.mood==Unit.Medic&&u.kind<Nest)foreach(Unit o in units)if(o!=u&&o.kind<4&&o.hp<o.full&&o.hp>0){u.gx=o.x+Next(-.5,.5);u.gy=o.y+.3;u.gz=o.z+Next(-.5,.5);Inside(u);return;}
        if(u.breed>0&&u.kin.fly&&u.kin.lands>0&&own.NextDouble()<u.kin.lands&&!bare&&u.age>=120&&Seat2(u))return;
        if(cake!=null&&u.kind<Nest&&u.age>=120&&!(Swings&&u.nearAt==u.age)&&random.NextDouble()<.6){
            int busy=0;foreach(Unit o in units)if(o.eats)busy++;
            if(busy<3){double a=Next(0,2*Math.PI);u.eats=true;u.gx=cake.x+Math.Cos(a)*.09;u.gz=cake.z+Math.Sin(a)*.09;u.gy=cake.y+.13;u.turnAt=u.age;u.aimAt=u.age+Ticks(7);return;}
        }
        if(quest==null||bare||room.Count==0||u.kind>=Nest||u.age<120||Swings&&u.nearAt==u.age)return;
        if(random.NextDouble()>=quest.landing){Homeward(u);return;}      // it does not sit down: now and then back to its nest
        if(probe!=null&&own.NextDouble()<.5&&Seat(u))return;
        // Not at arm's length and not in the farthest corner of a hall.
        for(int i=0;i<10;i++){
            int n=random.Next(room.Count);var s=room[n];double a=Next(-.9,.9),b=Next(-.9,.9);
            double x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,dx=x-px,dy=y-py,dz=z-pz,flat=Math.Sqrt(dx*dx+dz*dz);
            if(flat<.9||flat>4||Math.Abs(dy)>flat*.75||Math.Abs(Math.Atan2(dx,dz))>Around(Now)||!s.Holds(x,y,z)||Covered(x,y,z,s)||Filled(x,y,z,s))continue;
            u.gx=x;u.gy=y;u.gz=z;u.place=n;u.to=s;u.turnAt=u.age;u.aimAt=u.age+Ticks(7);return;
        }
    }
    // A shot past the target frightens everybody who sits near it.
    protected override void Missed(){foreach(Unit u in units)if(u.stage==Stage.Rest&&u.kind<Nest&&random.NextDouble()<.7)Leave(u);}

    public override void Forget(){
        var nests=units.FindAll(u=>u.kind==Nest);foreach(Unit n in nests)units.Remove(n);base.Forget();units.AddRange(nests);
        spits.Clear();bare=true;Refit(new List<Surface>());
    }

    // Every second attack of a boss is its own one.
    // call: she hangs still and open and calls the swarm; enough damage stops her. flank: she flies around the player and attacks from behind.
    // spit: slow drops that can be shot, struck or avoided by leaning aside.
    public const int Plain=0,Call=1,Flank=2,Spew=3;
    public int act,calls,stopped,spat;     // the attack now; calls begun and broken off; drops thrown
    int attacks,actHp,spew;
    double behind;
    public class Spit { public double x,y,z,vx,vy,vz; public int age,seen; public bool web; }
    public readonly List<Spit> spits=new List<Spit>();
    const double SpitSpeed=1.7,SpitSize=.15,SpitReach=.23;
    void Begin(Unit u){
        u.stage=Stage.Warn;Called(u);act=Plain;u.blindSide=false;
        if(again>0||string.IsNullOrEmpty(quest.trick)||++attacks%2!=0)return;
        act=quest.trick=="call"?Call:quest.trick=="flank"?Flank:Spew;actHp=u.hp;
        if(act==Call)calls++;
        if(act==Spew)spew=1+(phase>0?1:0);
        if(act==Flank)behind=Math.Atan2(look[6],look[8])+Math.PI;
    }
    // Returns false when the ordinary attack goes on from here.
    bool Trick(Unit u,Level l,double d){
        double t=(u.age-u.since)/120.0;
        if(act==Call){
            u.open=true;double k=(1.9-d)*.8/Math.Max(.01,d);u.wx=(u.x-px)*k;u.wy=(py+.25-u.y)*.8;u.wz=(u.z-pz)*k;
            if(actHp-u.hp>=Math.Max(1,u.full/10)){stopped++;Retreat(u);}
            else if(t>=2.8){reserve+=Math.Max(1,Math.Min(2,l.active-Flies));spawnAt=Math.Min(spawnAt,tick+Ticks(.3));Retreat(u);}
            return true;
        }
        if(act==Flank){
            // Along a circle, never through the head of the player.
            u.open=false;double a=Math.Atan2(u.x-px,u.z-pz),left=Math.Atan2(Math.Sin(behind-a),Math.Cos(behind-a));
            if(Math.Abs(left)<.35||t>2.4){act=Plain;u.since=u.age;u.blindSide=true;return true;}
            double go=a+Math.Sign(left)*Math.Min(.7,Math.Abs(left));Goal(u,go,1.8,.2);
            double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,n=Math.Max(.001,Math.Sqrt(x*x+y*y+z*z));
            u.wx=x/n*2.8;u.wy=y/n*2.8;u.wz=z/n*2.8;return true;
        }
        if(act==Spew){
            u.open=true;double k=(2.1-d)*.8/Math.Max(.01,d);u.wx=(u.x-px)*k;u.wy=(py+.15-u.y)*.8;u.wz=(u.z-pz)*k;
            // Her drops must be seen on their way: first she comes before the eyes.
            if(!Tired(u)&&Come(u,2.0,2.2))return true;
            if(t<1.1||!JustSeen(u)&&!Tired(u))return true;
            if(!JustSeen(u)){Retreat(u);return true;}
            // Never at once at arm's length and never through a wall: then it bites as usual.
            if(d<1.2&&t<2.5)return true;
            if(d<1.2||Blocked(u)){act=Plain;u.since=u.age;return true;}
            spits.Add(new Spit{x=u.x,y=u.y,z=u.z,vx=(px-u.x)/d*SpitSpeed,vy=(py-.03-u.y)/d*SpitSpeed,vz=(pz-u.z)/d*SpitSpeed});spat++;
            if(--spew>0)u.since=u.age-Ticks(.45);else Retreat(u);
            return true;
        }
        return false;
    }
    // A drop is not a bite: the one who has thrown it may be far away by now.
    void Splashed(Level l,Unit from){Hurt(l,from);biter=null;}
    void Drip(Level l){
        for(int i=spits.Count-1;i>=0;i--){
            var s=spits[i];s.age++;s.x+=s.vx*Step120;s.y+=s.vy*Step120;s.z+=s.vz*Step120;
            double x=s.x-px,y=s.y-py,z=s.z-pz;
            // A drop stops at a thing of the room, and one that was never in the picture does no harm.
            if(InFrame(s.x,s.y,s.z)&&(masked==null||s.age%6!=0||!masked(s.x,s.y,s.z)))s.seen++;
            if(s.age%4==0&&Shut(s.x-s.vx*Step120*4,s.y-s.vy*Step120*4,s.z-s.vz*Step120*4,s.vx/SpitSpeed,s.vy/SpitSpeed,s.vz/SpitSpeed,SpitSpeed*Step120*4)){spits.RemoveAt(i);missed++;continue;}
            if(x*x+y*y+z*z<SpitReach*SpitReach){spits.RemoveAt(i);if(s.seen<Ticks(SeenSeconds)||!steady)missed++;else if(s.web)Webbed();else if(boss!=null)Splashed(l,boss);if(done)return;}
            else if(s.age>Ticks(3)){spits.RemoveAt(i);missed++;}
        }
    }
    protected override bool Parry(bool hand){
        int best=-1;double near=1e9;
        for(int i=0;i<spits.Count;i++){
            var s=spits[i];double t,miss;
            if(hand){
                double x=s.x-px,y=s.y-py,z=s.z-pz;t=x*look[6]+y*look[7]+z*look[8];
                if(t>1.35)continue;miss=Math.Sqrt(Math.Max(0,x*x+y*y+z*z-t*t))-Paddle*lens;
            }else{
                double x=s.x-point[0],y=s.y-point[1],z=s.z-point[2];t=x*point[3]+y*point[4]+z*point[5];
                miss=Math.Sqrt(Math.Max(0,x*x+y*y+z*z-t*t));
            }
            if(t<=0||miss>SpitSize||t>=near)continue;near=t;best=i;
        }
        if(best<0)return false;
        parryX=spits[best].x;parryY=spits[best].y;parryZ=spits[best].z;spits.RemoveAt(best);return true;
    }

    // The Queen: a slow arc before the player, then full circles around, then sharp jumps. She opens her soft side only while she attacks.
    double ring;
    void Rule(Unit u,Level l){
        u.age++;if(u.flinch>0)u.flinch--;
        if(u.stage==Stage.Spawn&&u.age>=Ticks(1.2))u.stage=Stage.Patrol;
        double t=u.age/120.0,pace=l.speed*(1+.25*phase),push=5+3*phase,far=(l.near+l.far)/2,d=Far(u);
        if(u.stage==Stage.Patrol){
            u.open=false;
            if(phase==0){double a=.75*Math.Sin(t*.45);Goal(u,a,far,.15+.25*Math.Cos(t*.6));}
            else if(phase==1){ring+=.55*Step120;Goal(u,ring,far,.15+.35*Math.Sin(t*1.3));}
            else if(u.age>=u.turnAt){Goal(u,Next(-Math.PI,Math.PI),Next(l.near,l.far),Next(-.2,.5));u.turnAt=u.age+Ticks(Next(.8,1.4));}
            double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,n=Math.Max(.001,Math.Sqrt(x*x+y*y+z*z)),v=pace*Math.Min(1,n/.35);
            u.wx=x/n*v;u.wy=y/n*v;u.wz=z/n*v;
            if(tick>=bossAt)Begin(u);
        }else if(u.stage==Stage.Warn&&Trick(u,l,d)){push=Math.Max(push,act==Flank?20:9);
        }else if(u.stage==Stage.Warn&&u.age-u.since>=Ticks(rules.warnSeconds*1.6*(u.blindSide?rules.behindPart:1))&&!JustSeen(u)){
            // From behind she is heard and shown by the arrow; whoever has not turned meets her when she comes around.
            if(Tired(u))Retreat(u);else{int since=u.since;u.open=true;push=14;if(Come(u,1.7,2.6))u.since=since;else u.since=u.age;}
        }else if(u.stage==Stage.Warn){
            u.open=true;double k=(1.7-d)*.8/Math.Max(.01,d);u.wx=(u.x-px)*k;u.wy=(u.y-py)*k*.6;u.wz=(u.z-pz)*k;
            if(u.age-u.since>=Ticks(rules.warnSeconds*1.6*(u.blindSide?rules.behindPart:1))&&(d<2.2||u.age-u.since>Ticks(3))){u.stage=Stage.Attack;u.locked=false;}
        }else if(u.stage==Stage.Attack){
            push=16;double v=rules.lungeSpeed*.85;
            if(!u.locked){u.wx=(px-u.x)/d*v;u.wy=(py-.05-u.y)/d*v;u.wz=(pz-u.z)/d*v;if(d<v*.45)u.locked=true;}
            if(tick-u.seenAt>Ticks(GraceSeconds)&&d>Reach+u.size*.5+.15&&!Tired(u)){u.stage=Stage.Warn;u.locked=false;u.since=u.age;}
            else if(d<Reach+u.size*.5){Bite(l,u);if(done)return;Retreat(u);}
            else if(u.locked&&(u.x-px)*u.wx+(u.y-py)*u.wy+(u.z-pz)*u.wz>0){missed++;Retreat(u);}
        }
        u.cloak=quest.mutant&&phase==2;
        Move(u,push,u.size*.5);
    }
    int again;      // attacks of a series that have already been made
    void Goal(Unit u,double angle,double far,double high){u.gx=px+Math.Sin(angle)*far;u.gz=pz+Math.Cos(angle)*far;u.gy=py+high;Inside(u);}
    void Retreat(Unit u){u.stage=Stage.Patrol;u.open=u.blindSide=false;act=Plain;u.turnAt=0;ring=Math.Atan2(u.x-px,u.z-pz);bossAt=tick+Ticks(quest.bossSeconds*(1-.18*phase)*Next(.85,1.15));if(quest.mutant&&u.hp>0&&again<phase){again++;bossAt=tick+Ticks(1.4);}else again=0;}
    protected override int Damage(Emitter gun,Unit u){
        if(u.kind!=Queen)return base.Damage(gun,u);
        int harm=u.open?gun.power:Math.Max(1,(int)Math.Round(gun.power*quest.shell));
        int after=u.hp-harm,next=after*3<=u.full?2:after*3<=u.full*2?1:0;
        if(next>phase&&after>0){
            // A new behaviour and help from the swarm: the attack she was preparing is broken.
            phase=next;reserve+=plan.bossCalls;spawnAt=Math.Min(spawnAt,tick+Ticks(.4));Retreat(u);
        }
        return harm;
    }
    protected override void Killed(Unit u){
        Cure(u);if(Outbreak){if(u.kind==Nest){sourcesEnded++;if(u.focus)foci++;Tell(Signal.NestGone,u.x,u.y,u.z,3,u);}else if(!u.called)cleared++;return;}
        if(u.kind==Queen){phase=3;reserve=0;spits.Clear();Check();return;}
        if(u.kind==Nest){Nested();return;}
        if(!u.called)cleared++;Check();
    }
    void Nested(){
        found++;
        if(found<NestsHere){if(quest.goal=="source")AddNest(Side());}
        else{reserve=0;Check();}
    }
    public override void Settle(){base.Settle();spits.Clear();foreach(Unit u in units)u.looseAt=-1;if(boss!=null&&boss.hp>0&&(boss.stage==Stage.Warn||boss.stage==Stage.Attack))Retreat(boss);}
}
}
