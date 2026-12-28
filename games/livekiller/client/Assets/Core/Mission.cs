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
    double la,lb;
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
    // A room of 6.4 x 3 x 6.4 metres with the player in the middle: the virtual hall has exactly these walls (Art/Hall.cs).
    // Also used when the phone knows nothing about the real room.
    public const double Half=3.2,Floor=-1.65,Top=1.35;
    public static List<Surface> Plain(){
        double y=(Floor+Top)/2,h=(Top-Floor)/2,s=Half;
        return new List<Surface>{
            new Surface(Place.Floor,new[]{0,Floor,0},new[]{s,0,0},new[]{0,0,s}),
            new Surface(Place.Wall,new[]{0,y,s},new[]{s,0,0},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{0,y,-s},new[]{s,0,0},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{-s,y,0},new[]{0,0,s},new[]{0,h,0}),
            new Surface(Place.Wall,new[]{s,y,0},new[]{0,0,s},new[]{0,h,0}),
            new Surface(Place.Ceiling,new[]{0,Top,0},new[]{s,0,0},new[]{0,0,s})};
    }
}
// One level of the story. All the numbers and texts live in Resources/Story.json.
[Serializable]
public class Quest {
    public string id,goal;                 // goal: hunt, source, nests, waves, boss
    public int chapter,number;
    public string en,ru,briefEn,briefRu;
    public Level level;                    // how the flies move and bite, the same fields as in Balance.json
    public int nests,nestHealth,nestGuards;
    public double nestSeconds;             // a nest lets out a new fly
    public int[] waves;
    public int waveHeal;                   // health after every wave
    public double landing;                 // chance to sit down instead of flying on
    public int bossHealth,bossCalls;       // flies called at every change of its behaviour
    public double bossSize,bossSeconds,shell;   // pause between its attacks; share of the damage that passes when it is closed
    public int accuracy;                   // per cent for the third star
    public int bossSkin;                   // the look of the boss: 0 is the Queen
    public bool silent;                    // no arrows to the nests: only the ear helps
    public int xp;
    public string unlock;                  // the weapon given for the first victory, LK-W01 and so on
}
[Serializable]
public class Story {
    public Quest[] quests;
    public string first;                   // the weapon everybody has from the beginning
    public string[] chaptersEn,chaptersRu;
    // The number of a weapon in Emitter.Arsenal: LK-W01 is 0, the swatter LK-W00 comes last.
    public static int Gun(string id){
        int n;if(string.IsNullOrEmpty(id)||id.Length!=6||!int.TryParse(id.Substring(4),out n)||n<0||n>10)return -1;
        return n==0?Emitter.Swatter:n-1;
    }
    public static string Id(int gun){return "LK-W"+(gun==Emitter.Swatter?0:gun+1).ToString("00");}
    // The mission that opens the weapon; -1: it is there from the beginning.
    public int Source(int gun){for(int i=0;i<quests.Length;i++)if(Gun(quests[i].unlock)==gun)return i;return -1;}
}

public class Mission : Match {
    public const int Nest=5,Queen=6;
    public readonly Quest quest;
    public readonly List<Surface> room;
    public int wave,found,phase;           // of the waves, of the sources, of the boss
    public Unit boss;
    int waveAt=-1,left,bossAt,reserve;
    readonly List<Unit> born=new List<Unit>();
    public Mission(Quest q,Emitter[] config,Balance balance,List<Surface> surfaces,int seed=1):base(config,balance,seed){
        quest=q;room=surfaces!=null&&surfaces.Count>0?surfaces:Surface.Plain();walls=room;level=q.number;
        spawnAt=Ticks(1.6);attackAt=spawnAt+Ticks(q.level.attackSeconds);
        if(q.goal=="nests")for(int i=0;i<q.nests;i++)AddNest(((i+.5)/q.nests*2-1)*Around(q.level));
        if(q.goal=="source")AddNest(Side());
        if(q.goal=="waves")StartWave(1);
        if(q.goal=="boss")AddQueen();
    }
    public override Level Now { get { return quest.level; } }
    public override int Levels { get { return 1; } }
    // What is left to do, for the line under the score.
    public int Total { get {
        if(quest.goal=="hunt")return quest.level.flies;
        if(quest.goal=="waves")return quest.waves.Length;
        return quest.goal=="boss"?3:quest.nests;
    }}
    public int Progress { get {
        if(quest.goal=="hunt")return cleared;
        if(quest.goal=="waves")return done&&outcome==1?quest.waves.Length:wave-1;
        return quest.goal=="boss"?phase:found;
    }}
    public int Stars { get {
        if(outcome!=1)return 0;
        int n=1;
        if(hp*2>=rules.health)n++;
        if(shots>0&&hits*100>=quest.accuracy*shots)n++;
        return n;
    }}
    public int Xp { get { return outcome==1?quest.xp*(2+Stars)/3:Math.Min(quest.xp/4,kills*2); } }

    double Side(){return (random.Next(2)==0?-1:1)*Next(.25,.95)*Around(quest.level);}
    // angle: the wanted direction from the player, radians from the first view to the right.
    void AddNest(double angle){
        Surface s=null;double best=1e9,u0=0,v0=0;
        for(int i=0;i<90;i++){
            var c=room[random.Next(room.Count)];double a=Next(-.85,.85),b=Next(-.75,.75);
            double x=c.x+c.ax*a+c.bx*b-px,z=c.z+c.az*a+c.bz*b-pz,y=c.y+c.ay*a+c.by*b-py,flat=Math.Sqrt(x*x+z*z);
            if(flat<.9)continue;
            double turn=Math.Atan2(x,z)-angle;turn=Math.Abs(Math.Atan2(Math.Sin(turn),Math.Cos(turn)));
            double miss=turn+Math.Max(0,Math.Abs(y/flat)-.55)*3+Math.Max(0,flat-3.6)*.5;
            foreach(Unit o in units)if(o.kind==Nest){double dx=o.x-x-px,dy=o.y-y-py,dz=o.z-z-pz;if(dx*dx+dy*dy+dz*dz<1)miss+=3;}
            if(miss<best){best=miss;s=c;u0=a;v0=b;}
        }
        if(s==null)s=room[0];
        var n=new Unit(Nest,rules){stage=Stage.Rest,place=room.IndexOf(s),on=s};
        n.hp=n.full=quest.nestHealth;n.until=Ticks(quest.nestSeconds*Next(.4,1));
        n.x=s.x+s.ax*u0+s.bx*v0;n.y=s.y+s.ay*u0+s.by*v0;n.z=s.z+s.az*u0+s.bz*v0;
        units.Add(n);
    }
    // The phone looks at a real room but has not found a surface yet: nobody sits down in the air.
    public bool bare;
    // The planes grow while the player looks around. Those who sit already keep their places.
    public void Learn(List<Surface> real){
        double floor=1e9;foreach(Surface s in real)if(s.place==Place.Floor&&s.y<floor)floor=s.y;
        var list=new List<Surface>(real);
        // The floor goes on beyond the part that has been seen. Without any floor it is taken at the height of a standing person.
        list.Add(new Surface(Place.Floor,new[]{px,floor<1e8?floor:py+Surface.Floor,pz},new[]{3.0,0,0},new[]{0,0,3.0}));
        room.Clear();room.AddRange(list);
        foreach(Unit u in units)if(u.kind<Nest&&u.place>=0&&u.stage!=Stage.Rest){u.place=-1;base.Aim(u);}
    }
    // The camera has found real surfaces: everybody moves over to them.
    public void Refit(List<Surface> real){
        Learn(real);bare=false;
        foreach(Unit u in units)if(u.kind<Nest&&u.place>=0){u.place=-1;if(u.stage==Stage.Rest)u.stage=Stage.Patrol;base.Aim(u);}
        var old=units.FindAll(u=>u.kind==Nest);units.RemoveAll(u=>u.kind==Nest);
        for(int i=0;i<old.Count;i++){
            if(quest.goal=="source")AddNest(Side());else AddNest(((i+.5)/old.Count*2-1)*Around(quest.level));
            Unit n=units[units.Count-1];n.hp=old[i].hp;n.age=old[i].age;n.until=old[i].until;
        }
    }
    void AddQueen(){
        boss=new Unit(Queen,rules){size=quest.bossSize,skin=quest.bossSkin>0?quest.bossSkin:Queen};
        boss.hp=boss.full=quest.bossHealth;boss.x=px;boss.y=py+.5;boss.z=pz+quest.level.far+.3;boss.dartAt=int.MaxValue;
        units.Add(boss);bossAt=Ticks(4);
    }
    void StartWave(int number){
        wave=number;left=quest.waves[number-1];waveAt=-1;spawnAt=Math.Max(spawnAt,tick+Ticks(.6));
        attackAt=spawnAt+Ticks(Now.attackSeconds);
    }
    int Flies { get { int n=0;foreach(Unit u in units)if(u.kind<Nest)n++;return n; } }
    Unit Birth(Unit from){
        var u=new Unit(Kind(Now),rules);Enter(u,Now);
        if(from!=null){u.x=from.x;u.y=from.y;u.z=from.z;}
        born.Add(u);spawned++;return u;
    }
    protected override void Direct(){
        Level l=Now;int flies=Flies;
        if(waveAt>=0){if(tick>=waveAt)StartWave(wave+1);}
        else if(tick>=spawnAt&&flies<l.active){
            bool more=quest.goal=="hunt"?spawned<l.flies:quest.goal=="waves"?left>0:quest.goal=="boss"?reserve>0:flies<quest.nestGuards;
            if(more){
                Birth(null);if(quest.goal=="waves")left--;if(quest.goal=="boss")reserve--;
                spawnAt=tick+Ticks(l.spawnSeconds*Next(.8,1.2));
            }
        }
        if(tick>=attackAt)Attack(l);
        foreach(Unit u in units){
            if(u.kind==Nest){
                u.age++;if(u.flinch>0)u.flinch--;
                if(u.age>=u.until){if(flies+born.Count<l.active)Birth(u);u.until=u.age+Ticks(quest.nestSeconds*Next(.8,1.2));}
            }else if(u.kind==Queen)Rule(u,l);
            else if(u.stage==Stage.Rest)Sit(u);
            else{
                Fly(u,l);
                if(u.stage==Stage.Patrol&&u.place>=0&&Near(u,.10)){u.stage=Stage.Rest;u.on=room[u.place];u.since=u.age;u.vx=u.vy=u.vz=0;u.until=u.age+Ticks(Next(1.4,3.4));}
            }
            if(done)return;
        }
        if(born.Count>0){units.AddRange(born);born.Clear();}
    }
    static bool Near(Unit u,double r){double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;return x*x+y*y+z*z<r*r;}
    void Sit(Unit u){
        u.age++;if(u.flinch>0)u.flinch--;
        if(Frightened(u)){Leave(u);return;}
        u.x+=(u.gx-u.x)*.1;u.y+=(u.gy-u.y)*.1;u.z+=(u.gz-u.z)*.1;      // a soft touch
        if(u.age>=u.until)Leave(u);
    }
    void Leave(Unit u){u.place=-1;u.stage=Stage.Patrol;Dart(u,Now,true);}
    protected override void Aim(Unit u){
        base.Aim(u);u.place=-1;
        if(quest==null||bare||u.kind>=Nest||u.age<120||random.NextDouble()>=quest.landing)return;
        // Not at arm's length and not in the farthest corner of a hall.
        for(int i=0;i<10;i++){
            int n=random.Next(room.Count);var s=room[n];double a=Next(-.9,.9),b=Next(-.9,.9);
            double x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b,dx=x-px,dy=y-py,dz=z-pz,flat=Math.Sqrt(dx*dx+dz*dz);
            if(flat<.9||flat>4||Math.Abs(dy)>flat*.75||Math.Abs(Math.Atan2(dx,dz))>Around(Now))continue;
            u.gx=x;u.gy=y;u.gz=z;u.place=n;u.turnAt=u.age;u.aimAt=u.age+Ticks(7);return;
        }
    }
    // A shot past the target frightens everybody who sits near it.
    protected override void Missed(){foreach(Unit u in units)if(u.stage==Stage.Rest&&u.kind<Nest&&random.NextDouble()<.7)Leave(u);}

    public override void Forget(){
        var nests=units.FindAll(u=>u.kind==Nest);foreach(Unit n in nests)units.Remove(n);base.Forget();units.AddRange(nests);
        bare=true;Refit(new List<Surface>());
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
            if(tick>=bossAt){u.stage=Stage.Warn;u.since=u.age;}
        }else if(u.stage==Stage.Warn){
            u.open=true;double k=(1.7-d)*.8/Math.Max(.01,d);u.wx=(u.x-px)*k;u.wy=(u.y-py)*k*.6;u.wz=(u.z-pz)*k;
            if(u.age-u.since>=Ticks(rules.warnSeconds*1.6)&&(d<2.2||u.age-u.since>Ticks(3))){u.stage=Stage.Attack;u.locked=false;}
        }else if(u.stage==Stage.Attack){
            push=16;double v=rules.lungeSpeed*.85;
            if(!u.locked){u.wx=(px-u.x)/d*v;u.wy=(py-.05-u.y)/d*v;u.wz=(pz-u.z)/d*v;if(d<v*.45)u.locked=true;}
            if(d<Reach+u.size*.5){Bite(l,u);if(done)return;Retreat(u);}
            else if(u.locked&&(u.x-px)*u.wx+(u.y-py)*u.wy+(u.z-pz)*u.wz>0){missed++;Retreat(u);}
        }
        Move(u,push,u.size*.5);
    }
    void Goal(Unit u,double angle,double far,double high){u.gx=px+Math.Sin(angle)*far;u.gz=pz+Math.Cos(angle)*far;u.gy=py+high;Inside(u);}
    void Retreat(Unit u){u.stage=Stage.Patrol;u.open=false;u.turnAt=0;ring=Math.Atan2(u.x-px,u.z-pz);bossAt=tick+Ticks(quest.bossSeconds*(1-.18*phase)*Next(.85,1.15));}
    protected override int Damage(Emitter gun,Unit u){
        if(u.kind!=Queen)return gun.power;
        int harm=u.open?gun.power:Math.Max(1,(int)Math.Round(gun.power*quest.shell));
        int after=u.hp-harm,next=after*3<=u.full?2:after*3<=u.full*2?1:0;
        if(next>phase&&after>0){
            // A new behaviour and help from the swarm: the attack she was preparing is broken.
            phase=next;reserve+=quest.bossCalls;spawnAt=Math.Min(spawnAt,tick+Ticks(.4));Retreat(u);
        }
        return harm;
    }
    protected override void Killed(Unit u){
        if(u.kind==Queen){phase=3;Win();return;}
        if(u.kind==Nest){
            found++;
            if(found>=quest.nests)Win();else if(quest.goal=="source")AddNest(Side());
            return;
        }
        cleared++;
        if(quest.goal=="hunt"&&cleared>=Now.flies)Win();
        if(quest.goal=="waves"&&left==0&&Flies==0){
            if(wave==quest.waves.Length)Win();
            else{waveAt=tick+Ticks(rules.levelPauseSeconds);hp=Math.Min(rules.health,hp+quest.waveHeal);}
        }
    }
    void Win(){done=true;outcome=1;}
}
}
