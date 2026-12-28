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
    public Surface(Place kind,double[] middle,double[] a,double[] b){
        place=kind;x=middle[0];y=middle[1];z=middle[2];ax=a[0];ay=a[1];az=a[2];bx=b[0];by=b[1];bz=b[2];
    }
    // Used when the phone knows nothing about the room, and in the virtual hall.
    public static List<Surface> Plain(){
        return new List<Surface>{
            new Surface(Place.Floor,new[]{0,-1.35,4.6},new[]{2.6,0,0},new[]{0,0,1.6}),
            new Surface(Place.Wall,new[]{0,.35,6.6},new[]{2.8,0,0},new[]{0,1.0,0}),
            new Surface(Place.Wall,new[]{-3.4,.2,4.4},new[]{0,0,1.4},new[]{0,.9,0}),
            new Surface(Place.Wall,new[]{3.4,.2,4.4},new[]{0,0,1.4},new[]{0,.9,0}),
            new Surface(Place.Ceiling,new[]{0,1.6,5.0},new[]{2.4,0,0},new[]{0,0,1.2})};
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
    public int xp;
}
[Serializable]
public class Story { public Quest[] quests; }

public class Mission : Match {
    public const int Nest=5,Queen=6;
    public readonly Quest quest;
    public readonly List<Surface> room;
    public int wave,found,phase;           // of the waves, of the sources, of the boss
    public Unit boss;
    int waveAt=-1,left,bossAt,reserve;
    readonly List<Unit> born=new List<Unit>();
    public Mission(Quest q,Emitter[] config,Balance balance,List<Surface> surfaces,int seed=1):base(config,balance,seed){
        quest=q;room=surfaces!=null&&surfaces.Count>0?surfaces:Surface.Plain();level=q.number;
        spawnAt=Ticks(1.6);attackAt=spawnAt+Ticks(q.level.attackSeconds);
        if(q.goal=="nests")for(int i=0;i<q.nests;i++)AddNest((i+.5)/q.nests*2-1,.55);
        if(q.goal=="source")AddNest(Side(),.8);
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

    double Side(){return (random.Next(2)==0?-1:1)*Next(.7,1);}
    Surface Pick(Func<Surface,bool> fits){
        var some=room.FindAll(s=>fits(s));if(some.Count==0)some=room;
        return some[random.Next(some.Count)];
    }
    static void Put(Unit u,Surface s,double a,double b){
        u.x=s.x+s.ax*a+s.bx*b;u.y=s.y+s.ay*a+s.by*b;u.z=Math.Max(1.2,s.z+s.az*a+s.bz*b);
    }
    // side: -1 is far to the left, 1 far to the right, never behind the player.
    void AddNest(double side,double wide){
        Surface s=null;double best=1e9,u0=0,v0=0;
        for(int i=0;i<60;i++){
            var c=room[random.Next(room.Count)];double a=Next(-.8,.8),b=Next(-.7,.7);
            double x=c.x+c.ax*a+c.bx*b,z=c.z+c.az*a+c.bz*b,y=c.y+c.ay*a+c.by*b;
            if(z<1.2)continue;
            double miss=Math.Abs(Math.Atan2(x,z)-side*wide)+Math.Max(0,Math.Abs(y/z)-.45)*4;
            foreach(Unit o in units)if(o.kind==Nest){double dx=o.x/o.z-x/z,dy=o.y/o.z-y/z;if(dx*dx+dy*dy<.09)miss+=3;}
            if(miss<best){best=miss;s=c;u0=a;v0=b;}
        }
        if(s==null)s=room[0];
        var n=new Unit(Nest,rules){stage=Stage.Rest,place=room.IndexOf(s)};
        n.hp=n.full=quest.nestHealth;Put(n,s,u0,v0);n.until=Ticks(quest.nestSeconds*Next(.4,1));
        units.Add(n);
    }
    // The camera has found real surfaces: everybody moves over to them.
    public void Refit(List<Surface> real){
        int usable=0;
        foreach(Surface s in real)if(s.z>1&&Math.Abs(s.x)<s.z*1.2)usable++;
        if(usable<2)real.AddRange(Surface.Plain());
        room.Clear();room.AddRange(real);
        foreach(Unit u in units)if(u.kind<Nest&&u.place>=0){u.place=-1;if(u.stage==Stage.Rest)u.stage=Stage.Patrol;base.Aim(u);}
        var old=units.FindAll(u=>u.kind==Nest);units.RemoveAll(u=>u.kind==Nest);
        for(int i=0;i<old.Count;i++){
            if(quest.goal=="source")AddNest(Side(),.8);else AddNest((i+.5)/old.Count*2-1,.55);
            Unit n=units[units.Count-1];n.hp=old[i].hp;n.age=old[i].age;n.until=old[i].until;
        }
    }
    void AddQueen(){
        boss=new Unit(Queen,rules){size=quest.bossSize};
        boss.hp=boss.full=quest.bossHealth;boss.z=quest.level.far+4;boss.y=.6;Aim(boss);boss.dartAt=int.MaxValue;
        units.Add(boss);bossAt=Ticks(4);
    }
    void StartWave(int number){
        wave=number;left=quest.waves[number-1];waveAt=-1;spawnAt=Math.Max(spawnAt,tick+Ticks(.6));
        attackAt=spawnAt+Ticks(Now.attackSeconds);
    }
    int Flies { get { int n=0;foreach(Unit u in units)if(u.kind<Nest)n++;return n; } }
    Unit Birth(Unit from){
        int kind=1,sum=0;foreach(int m in Now.mix)sum+=m;
        int pick=random.Next(sum);for(int i=0;i<Now.mix.Length;i++){pick-=Now.mix[i];if(pick<0){kind=i+1;break;}}
        var u=new Unit(kind,rules);u.offset=Next(-3,3);
        if(from!=null){u.x=from.x;u.y=from.y;u.z=from.z;}
        else{double a=Next(-.55,.55),d=Now.far+3;u.x=Math.Sin(a)*d;u.z=Math.Cos(a)*d;u.y=Next(-.5,1.4);}
        Aim(u);u.dartAt=Now.dodgeSeconds>0?Ticks(Now.dodgeSeconds*Next(.5,1.3)):int.MaxValue;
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
                if(u.stage==Stage.Patrol&&u.place>=0&&Near(u,.35)){u.stage=Stage.Rest;u.since=u.age;u.vx=u.vy=u.vz=0;u.until=u.age+Ticks(Next(1.4,3.4));}
            }
            if(done)return;
        }
        if(born.Count>0){units.AddRange(born);born.Clear();}
    }
    static bool Near(Unit u,double r){double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z;return x*x+y*y+z*z<r*r;}
    void Sit(Unit u){
        u.age++;if(u.flinch>0)u.flinch--;
        u.x+=(u.gx-u.x)*.1;u.y+=(u.gy-u.y)*.1;u.z+=(u.gz-u.z)*.1;      // a soft touch
        if(u.age>=u.until)Leave(u);
    }
    void Leave(Unit u){u.place=-1;u.stage=Stage.Patrol;Dart(u,Now);}
    protected override void Aim(Unit u){
        base.Aim(u);u.place=-1;
        if(quest==null||u.kind>=Nest||u.age<120||random.NextDouble()>=quest.landing)return;
        // Only a place in front of the player and not at arm's length.
        for(int i=0;i<8;i++){
            int n=random.Next(room.Count);var s=room[n];double a=Next(-.85,.85),b=Next(-.85,.85);
            double x=s.x+s.ax*a+s.bx*b,y=s.y+s.ay*a+s.by*b,z=s.z+s.az*a+s.bz*b;
            if(z<1.8||Math.Abs(x/z)>.75||Math.Abs(y/z)>.42)continue;
            u.gx=x;u.gy=y;u.gz=z;u.place=n;u.turnAt=u.age+Ticks(5);return;
        }
    }
    // A shot past the target frightens everybody who sits near it.
    protected override void Missed(){foreach(Unit u in units)if(u.stage==Stage.Rest&&u.kind<Nest&&random.NextDouble()<.7)Leave(u);}

    // The Queen: wide circles, then a figure of eight, then sharp jumps. She opens her soft side only while she attacks.
    void Rule(Unit u,Level l){
        u.age++;if(u.flinch>0)u.flinch--;
        if(u.stage==Stage.Spawn&&u.age>=Ticks(1.6))u.stage=Stage.Patrol;
        double t=u.age/120.0,pace=l.speed*(1+.25*phase),turn=2.2+phase,far=(l.near+l.far)/2+.6;
        if(u.stage==Stage.Patrol){
            u.open=false;
            if(phase==0){u.gx=Math.Sin(t*.55)*far*.42;u.gy=.35+Math.Cos(t*.55)*.55;u.gz=far;}
            else if(phase==1){u.gx=Math.Sin(t*.8)*far*.45;u.gy=.3+Math.Sin(t*1.6)*.7;u.gz=far-.4;}
            else if(u.age>=u.turnAt){u.gx=Next(-.45,.45)*far;u.gy=Next(-.12,.24)*far;u.gz=Next(l.near,l.far);u.turnAt=u.age+Ticks(Next(.7,1.2));}
            if(tick>=bossAt){u.stage=Stage.Warn;u.since=u.age;}
        }else if(u.stage==Stage.Warn){
            u.open=true;pace*=.12;
            if(u.age-u.since>=Ticks(rules.warnSeconds*1.6))u.stage=Stage.Attack;
        }else if(u.stage==Stage.Attack){
            u.gx=u.x*.2;u.gy=u.y*.2;u.gz=u.z*.2;pace=rules.lungeSpeed*.8;turn=7;
            if(u.x*u.x+u.y*u.y+u.z*u.z<1.9*1.9){Bite(l,u);if(done)return;Retreat(u);}
        }
        double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,d=Math.Max(.001,Math.Sqrt(x*x+y*y+z*z)),k=Math.Min(1,turn*Step120);
        if(u.stage==Stage.Spawn)pace=3.5;
        pace*=Math.Min(1,d/.6);
        u.vx+=(x/d*pace-u.vx)*k;u.vy+=(y/d*pace-u.vy)*k;u.vz+=(z/d*pace-u.vz)*k;
        u.x+=u.vx*Step120;u.y+=u.vy*Step120;u.z=Math.Max(.8,u.z+u.vz*Step120);
    }
    void Retreat(Unit u){u.stage=Stage.Patrol;u.open=false;u.vz=Math.Abs(u.vz)*.8+1;u.turnAt=0;bossAt=tick+Ticks(quest.bossSeconds*(1-.18*phase)*Next(.85,1.15));}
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
            if(found>=quest.nests)Win();else if(quest.goal=="source")AddNest(Side(),.8);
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
