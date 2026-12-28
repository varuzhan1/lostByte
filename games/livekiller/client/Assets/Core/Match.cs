using System;
using System.Collections.Generic;

namespace Rift {
// Tap: one shot per press. Auto: fires while held. Burst: three rounds, one hit. Hold: steady the aim for 0.6 s, release to fire.
public enum FireMode { Tap, Auto, Burst, Hold }
[Serializable]
public class Emitter {
    public string title;
    public int cost, power, cooldown;
    public FireMode mode;
    public Emitter(string name,int energy,int damage,int ticks,FireMode trigger=FireMode.Tap) {
        title=name; cost=energy; power=damage; cooldown=ticks; mode=trigger;
    }
    // The duel server knows three weapons: these are their places in Defaults.
    public static readonly int[] Duel={0,9,1};
    public static Emitter[] Defaults() {
        return new [] {
            new Emitter("Vesper",12,20,36),new Emitter("Marshal",22,40,78),
            new Emitter("Hornet",6,9,17,FireMode.Auto),new Emitter("Prism",5,8,15,FireMode.Auto),
            new Emitter("Sable",9,15,28,FireMode.Auto),new Emitter("Ranger",15,24,46,FireMode.Burst),
            new Emitter("Dune",14,24,44),new Emitter("Warden",17,27,52,FireMode.Burst),
            new Emitter("Bulwark",26,45,90),new Emitter("Sentinel",35,70,108,FireMode.Hold)};
    }
}

public enum Stage { Spawn, Patrol, Evade, Shield, Warn, Attack, Down }
public class Unit {
    public int kind,hp,age,next,flinch;
    public double x,y,z,size,offset;
    public bool still;
    public readonly int full;
    public Stage stage;
    public Unit(int type,int index,int count,int wave) {
        int level=Math.Min(wave,5);
        kind=type; hp=full=new[]{20,20,60,40,360}[type]+(type>0&&type<4?10*(level-1):0);
        offset=(index-(count-1)*.5)*2.1;
        size=kind==4?1.85:kind==2?1.15:.92;
        next=620+index*150-level*30;
    }
    public int Advance(int wave) {
        age++;
        double t=age/120.0;
        int level=Math.Min(wave,5);
        // One pace for the whole wave: neighbours sway almost together and never cover each other.
        double pace=kind==0?1.25:.95+.07*level;
        x=offset+Math.Sin(t*pace+offset*.25)*(kind==0?2.6:kind==4?.5:1.1);
        y=.74*Math.Sin(t*1.4+offset*2);
        z=5.5+.65*Math.Cos(t)+Math.Max(0,1-t)*3;
        if(still) {x=offset;y=.35*Math.Sin(offset*4);z=6.2+Math.Max(0,1-t)*3;}
        if(flinch>0) { flinch--; x+=Math.Sin(flinch*Math.PI/24)*.28; }
        stage=age<40?Stage.Spawn:flinch>0?Stage.Evade:Stage.Patrol;
        if(kind==0) return 0;
        if(age>=next) {
            stage=Stage.Attack;
            next=age+860-level*55+(kind==2?90:0);
            return kind==4?20:kind==2?13:7;
        }
        if(next-age<110) stage=Stage.Warn;
        else if((kind==3||kind==4)&&age%360<110) stage=Stage.Shield;
        return 0;
    }
}

public class Match {
    public readonly List<Unit> units=new List<Unit>();
    public readonly bool survival;
    public readonly Emitter[] guns;
    public int tick,wave,hp=100,shots,hits,score,combo,best,barrier,flash,impact,outcome;
    public double energy=100;
    public int weapon, recharge, cooldown,charge=-1;
    public bool done;
    public const int Rate=120,Waves=8,Heal=20;
    // The last wave is the boss; it calls two drones when half of its armour is gone.
    static readonly int[][] Plan={new[]{1,1},new[]{2,1,3},new[]{1,1,1,1},new[]{3,2,1,3},new[]{2,2,1},new[]{3,1,1,3},new[]{2,3,2,3},new[]{4}};
    bool called;
    double pending;
    int spawnAt;
    public Match(bool waves,Emitter[] config) { survival=waves; guns=config; Spawn(); }
    void Spawn(){
        wave++;
        // Training: a still target, then a moving one; pairs of small targets in the last 20 seconds.
        bool late=!survival&&tick>=4800;
        int[] types=survival?Plan[wave-1]:late?new[]{0,0}:new[]{0};
        for(int i=0;i<types.Length;i++){
            Unit u=new Unit(types[i],i,types.Length,wave);
            if(!survival) {
                u.offset=Math.Sin(wave*2.3)*1.3+(late?(i*2-1)*1.4:0);
                u.still=!late&&wave%2==1;
                if(late)u.size=.74;
            }
            u.Advance(wave); units.Add(u);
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
        if(flash>0) flash--;
        if(impact>0) impact--;
        if(barrier>0) barrier--;
        if(recharge>0&&--recharge==0) energy=100;
        energy=Math.Min(100,energy+.1);
        if(charge>=0&&tick-charge>480) charge=-1;
        if(!survival&&tick>=7200){done=true;outcome=hits>=10?1:-1;return;}
        if(units.Count==0&&tick>=spawnAt) Spawn();
        foreach(Unit u in units){
            int damage=u.Advance(wave);
            if(damage>0&&barrier==0){
                hp=Math.Max(0,hp-damage);impact=30;
                if(hp==0){done=true;outcome=-1;return;}
            }
        }
    }
    public bool Shield(){
        if(!survival||done||energy<25||barrier>0||recharge>0) return false;
        energy-=25;barrier=165;return true;
    }
    public bool Reload(){
        if(done||recharge>0||energy>=99) return false;
        recharge=140;charge=-1;return true;
    }
    public bool Begin(){
        if(done||recharge>0||cooldown>0||energy<guns[weapon].cost) return false;
        charge=tick;return true;
    }
    public bool Fire(Unit target){
        if(guns[weapon].mode==FireMode.Hold&&(charge<0||tick-charge<72||tick-charge>480)) {charge=-1;return false;}
        if(!Begin())return false;
        charge=-1;
        Emitter gun=guns[weapon];
        energy-=gun.cost; cooldown=gun.cooldown;shots++;
        if(target==null||!units.Contains(target)||target.stage==Stage.Shield||target.stage==Stage.Spawn){
            combo=0;return true;
        }
        flash=18;hits++;combo++;best=Math.Max(combo,best);
        // Points follow the damage done, so a fast weapon does not earn more than a slow one.
        score+=(int)Math.Round(Math.Min(target.hp,gun.power)*.5*Math.Min(combo,5));
        target.hp-=gun.power; if(target.flinch==0)target.flinch=24;
        if(target.kind==4&&!called&&target.hp>0&&target.hp<=target.full/2){
            called=true;
            for(int i=0;i<2;i++){
                Unit u=new Unit(1,i,2,wave);u.offset=i==0?-3.7:3.7;u.Advance(wave);units.Add(u);
            }
        }
        if(target.hp<=0){
            score+=target.kind==4?500:50;
            target.stage=Stage.Down;units.Remove(target);
            if(target.kind==4){
                foreach(Unit u in units)u.stage=Stage.Down;
                units.Clear();done=true;outcome=1;
            }else if(units.Count==0){
                spawnAt=tick+(survival?260:18);
                if(survival)hp=Math.Min(100,hp+Heal);
            }
        }
        return true;
    }
}
}
