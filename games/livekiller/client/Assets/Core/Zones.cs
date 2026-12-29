using System;
using System.Collections.Generic;

namespace Rift {
// What the game knows about the place where the player stands.
// Fresh: a new room. Same: the room of the fight. Cleared: already empty, nobody comes back there. Unsure: the map was lost, only the player can tell.
public enum Ground { Fresh, Same, Cleared, Unsure }
// A room is not recognised by the phone: it is a place that the player has confirmed, with a circle around it.
public class Zone {
    public int id;
    public double x,y,z;
    public bool cleared;
    public bool bound=true;      // its place on the map of the phone is known
}
// The rooms of one mission. It lives only in the memory of the game: nothing about the flat is saved or sent.
public class Zones {
    public const double Apart=2.6;             // the middles of two rooms are at least so far from each other
    public const double Leash=3.8,Back=3.2;    // the fight waits when the player has gone farther than this, until the return
    public const int Sectors=12;
    public readonly List<Zone> all=new List<Zone>();
    public Zone active;
    readonly bool[] seen=new bool[Sectors];
    bool away;
    // ---------- looking around ----------
    // half: half of the angle that the camera sees, radians.
    public void Look(double fx,double fz,double half){
        if(fx*fx+fz*fz<.05)return;             // the floor or the ceiling tells nothing about the sides
        double a=Math.Atan2(fx,fz),step=2*Math.PI/Sectors;
        for(int i=0;i<Sectors;i++){double d=(i+.5)*step-a;d=Math.Abs(Math.Atan2(Math.Sin(d),Math.Cos(d)));if(d<=Math.Max(half,step*.5))seen[i]=true;}
    }
    public void Unsee(){Array.Clear(seen,0,Sectors);}
    public bool Seen(int sector){return seen[sector];}
    // From 0 to 1. around: the part of the circle that the mission uses. Half of it is enough: nobody has to spin.
    public double Cover(double around){
        int n=0;foreach(bool b in seen)if(b)n++;
        return Math.Min(1,n/Math.Max(2,Math.Ceiling(Sectors*(around<=0?1:Math.Min(1,around))*.5)));
    }
    // ---------- rooms ----------
    static double Far(Zone o,double x,double y,double z){double a=x-o.x,b=y-o.y,c=z-o.z;return Math.Sqrt(a*a+(Math.Abs(b)>2?b*b:0)+c*c);}
    Zone Near(double x,double y,double z){
        Zone best=null;double d=Apart;
        foreach(Zone o in all)if(o.bound&&Far(o,x,y,z)<d){d=Far(o,x,y,z);best=o;}
        return best;
    }
    // Planes do not matter here: another number of a plane is not another room.
    public Ground Judge(double x,double y,double z){
        Zone o=Near(x,y,z);
        if(o!=null)return o.cleared?Ground.Cleared:Ground.Same;
        foreach(Zone u in all)if(!u.bound)return Ground.Unsure;
        return Ground.Fresh;
    }
    // sure: the player answers for it that this is another room after the map was lost.
    public bool Confirm(double x,double y,double z,bool sure=false){
        var g=Judge(x,y,z);if(g!=Ground.Fresh&&!(g==Ground.Unsure&&sure))return false;
        active=new Zone{id=all.Count+1,x=x,y=y,z=z};all.Add(active);away=false;return true;
    }
    public void Clear(){if(active!=null)active.cleared=true;}
    // The next stage in the same room, by the clear wish of the player.
    public void Stay(){if(active!=null)active.cleared=false;away=false;}
    public bool Away(double x,double y,double z){
        if(active==null||!active.bound)return false;
        double d=Far(active,x,y,z);away=away?d>Back:d>Leash;return away;
    }
    // The map is gone: the places are unknown, but what has been done there is not forgotten.
    public void Unbind(){foreach(Zone o in all)o.bound=false;away=false;}
    // The player shows where a known room is. Its state stays: a cleared room gives nothing twice.
    public bool Link(Zone o,double x,double y,double z){
        if(o==null||!all.Contains(o))return false;
        o.x=x;o.y=y;o.z=z;o.bound=true;away=false;return true;
    }
}
}
