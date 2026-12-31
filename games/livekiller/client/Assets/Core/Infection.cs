using System;
using System.Collections.Generic;

namespace Rift {
// The infection of a room. All the numbers live in Resources/Balance.json, "plague".
[Serializable]
public class Plague {
    // Per cent. nest: for one nest in nestSeconds; focus: for one focus in the same time; most: all growth together in ten seconds.
    public double nest,nestSeconds,focus,fresh,roach,moth,boss,most;
    public double kill,elite,endFocus,endNest,endBoss;
    public double calm;                          // per cent in a second when no source is left: what remains goes away by itself
    public double lag;                           // a stage ends so much below its border: it does not tremble
    public double[] start;                       // by the difficulty
    public double[] surge;                       // how far every new outbreak lifts the level
    public int[] surges,batch;                   // by the difficulty: outbreaks of a game; sources of every one
    public double surgeSpeed,surgeWait,surgeMost;// per cent in a second; seconds of peace before the next one; after so many seconds it comes also without peace
    public double focusSize,focusSeconds,nestRest,hold,rescue;      // focusSeconds: the life of a focus; hold: the least level while something is still to come
    public int focusHealth,nestHealth,nestBrood;
    public double[] sourceSeconds,spawnSeconds,wild,attackSeconds;  // by the stage
    public int[] foci,nests,active,attackers;    // at most, by the stage
    public int[] breeds;                         // five rows of twelve weights
    public double[] campaign;                    // how far every mission of the story is infected at its beginning
    public double mutants,mutantsLate;           // share of the rare mutations: from the third stage on; in the last chapters and late waves
    public Twist[] twists;
}
// A rare mutation: another behaviour, another body, another reward.
[Serializable]
public class Twist {
    public string id,en,ru;
    public int weight,coins,points;
    public double hp,speed,harm,size,skin,will;  // factors; skin: share of the damage until half of the health is gone; will: how often it attacks
    public bool toxic;
}
public partial class Unit {
    public int twist;                            // 0: none, otherwise the place in Plague.twists from 1
    public bool focus;                           // a small source of the infection; its kind is that of a nest
    public bool carries;                         // a cockroach that has been at a source
    public int keenUntil,carryAt;                // it defends a nest; when it may carry again
    // Nobody is like the other: .92 to 1.08 of the usual haste.
    public double Vigour { get { double k=offset*.61+7;return .92+.16*(k-Math.Floor(k)); } }
}
public enum News { None, Focus, Spread, Nest, Mutation, Critical, Last, FocusGone, NestGone, Clean }
// What the creatures tell each other. Only those who are near hear it.
public enum Signal { Shot, Seen, Hurt, Killed, NestHit, NestGone, Spread, Boss, Clean }

// A grown place on a surface that has really been found: a root with veins around it.
public class Bloom {
    public double x,y,z,nx,ny,nz;                // nx: away from the surface into the room
    public double lx,ly,lz;                      // the direction to the place it has grown from; 0: none
    public double size,grow,want,need;           // metres; 0 to 1; the level from which it grows
    public int seed,until,lostAt=-1,version;     // until: a trace that goes away by itself; version: it has been moved
    public Surface on;public Unit root;public bool trace,roof;
}
public class Infection {
    public readonly Plague rules;
    public double level,peak;
    public int stage;                            // 0: clean, 1 to 5
    public bool own;                             // it has its own course; otherwise it only shows how much of a mission is left
    public readonly List<Bloom> blooms=new List<Bloom>();
    public News news;public int newsAt=-9999,newsCount;
    public double grown,cured;                   // all that was added and taken away
    double budget;
    public Infection(Plague p,double start){rules=p;level=Math.Max(0,Math.Min(100,start));budget=p.most*.5;Judge();}
    public static readonly string[] Roman={"0","I","II","III","IV","V"};
    // All the sources together never bring more than `most` in ten seconds.
    public double Add(double n){
        if(n<=0||level<=0)return 0;
        double got=Math.Min(n,Math.Min(budget,100-level));budget-=got;level+=got;grown+=got;if(level>99.999)level=100;Judge();return got;
    }
    // Never below what the living sources hold; a level that is already lower stays where it is.
    public double Cut(double n,double floor){
        if(n<=0)return 0;
        double to=Math.Max(Math.Min(level,floor),level-n),got=level-to;level=to<.0001?0:to;cured+=got;Judge();return got;
    }
    public void To(double want,double step){
        level=level<want?Math.Min(want,level+step):Math.Max(want,level-step);if(level<.0001)level=0;Judge();
    }
    // An outbreak: slower than an eye blinks, quick enough to be seen. Its own limit is its speed.
    public void Rise(double n){n=Math.Min(n,100-level);level+=n;grown+=n;Judge();}
    public void Wait(double seconds){budget=Math.Min(rules.most,budget+rules.most*.1*seconds);}
    void Judge(){
        peak=Math.Max(peak,level);
        int want=level<=0?0:Math.Min(5,(int)Math.Ceiling(level/20-1e-9));
        if(want>stage||want<stage&&(want==0||level<=20*(stage-1)-rules.lag))stage=want;
    }
    public void Tell(News n,int tick){news=n;newsAt=tick;newsCount++;}
}
}
