using System;
using System.Collections.Generic;

namespace Rift {
// The duel "Fly Hunter": the server gives one seed, both phones let the same flies come at the same moments, everyone in the own room.
// Here is only what the phone needs; points and the winner are named by the server (backend, Hunt.java).
public sealed class Hunt : Match {
    public struct Target { public int at,kind,angle; public bool gold; }
    public static readonly int[] Kit={0,2,8,Emitter.Swatter};
    public const int GoldPoints=100,Together=6;
    // The same small generator as in Hunt.java: only whole numbers.
    public static List<Target> Plan(int seed,int length){
        var list=new List<Target>();long s=seed&0x7fffffffL;int at=800;
        while(at<length-2500){
            s=Turn(s);int k=(int)(s>>8)%9;s=Turn(s);bool gold=(s>>8)%10==0;s=Turn(s);int angle=(int)((s>>8)%360);
            list.Add(new Target{at=at,kind=k<3?0:k<6?1:k<7?2:3,gold=gold,angle=angle});
            s=Turn(s);at+=700+(int)((s>>8)%500);
        }
        return list;
    }
    static long Turn(long s){return (s*1103515245L+12345L)&0x7fffffffL;}

    public readonly List<Target> targets;
    public readonly int length;
    public double clock=-1e9;               // ms since the start by the clock of the server; it never waits
    readonly Dictionary<Unit,int> names=new Dictionary<Unit,int>();
    readonly Level now;
    int next;double entry;
    public Hunt(Emitter[] guns,Balance b,int seed,int length):base(guns,b,seed,b.Middle){
        this.length=length;targets=Plan(seed,length);bonusTaken=true;kits=0;
        // Nobody is bitten here: only the hunt counts.
        now=new Level{flies=targets.Count,active=Together,attackers=0,bite=0,spawnSeconds=1,speed=.8,agility=2.6,dodgeSeconds=5,near=1.1,far=2.3,attackSeconds=9999,mix=new[]{3,3,1,2},around=.6,close=.3};
    }
    public override Level Now { get { return now; } }
    public override int Levels { get { return 1; } }
    public bool Runs { get { return clock>=0&&clock<length; } }
    // 0 is no fly at all.
    public int Name(Unit u){int n;return u!=null&&names.TryGetValue(u,out n)?n+1:0;}
    protected override double Entry(Level l){return entry;}
    protected override void Direct(){
        while(next<targets.Count&&units.Count<Together&&targets[next].at<=clock){
            Target t=targets[next];var u=new Unit(t.kind,rules);if(t.gold)u.mood=Unit.Gold;
            entry=(t.angle/180.0-1)*Around(now);Enter(u,now);names[u]=next++;spawned++;units.Add(u);
        }
        foreach(Unit u in units)Fly(u,now);
    }
    protected override int Extra(Unit u){return u.mood==Unit.Gold?GoldPoints:0;}
    protected override void Killed(Unit u){cleared++;}
    public void Close(int result){End(result);}
}
}
