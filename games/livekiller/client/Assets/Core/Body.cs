using System;
using System.Collections.Generic;

namespace Rift {
// A dead fly: it keeps a part of its speed, falls, jumps a little from what the phone has found and lies still. It is nobody's enemy.
public class Body {
    public const double Gravity=7.5,Bounce=.24,Slide=.45,Life=1.7,Lost=1.1;
    public double x,y,z,vx,vy,vz,age;
    public bool rests,landed;
    public int bounces;
    // Without a surface below the fly fades while it falls: it never lies in the air.
    public double End { get { return landed?Life:Lost; } }
    public bool Over { get { return age>=End; } }
    public void Step(double seconds,double half,List<Surface> walls){
        seconds=Math.Min(.1,seconds);
        // Small steps: a slow frame does not let it through a table.
        while(seconds>1e-6){double dt=Math.Min(1/60.0,seconds);seconds-=dt;One(dt,half,walls);}
    }
    void One(double dt,double half,List<Surface> walls){
        age+=dt;if(rests)return;
        vy-=Gravity*dt;double ox=x,oy=y,oz=z;x+=vx*dt;y+=vy*dt;z+=vz*dt;
        if(walls==null)return;
        foreach(Surface s in walls){
            double a=s.Side(ox,oy,oz),b=s.Side(x,y,z),sign=a>=0?1:-1;
            double d=b*sign;if(d>=half||d<-.5||Math.Abs(a)<1e-9&&d>=0)continue;
            if(!s.Covers(x,y,z,.02))continue;
            double push=(half-d)*sign;x+=s.nx*push;y+=s.ny*push;z+=s.nz*push;
            double v=(vx*s.nx+vy*s.ny+vz*s.nz)*sign;if(v>=0)continue;
            double tx=vx-s.nx*v*sign,ty=vy-s.ny*v*sign,tz=vz-s.nz*v*sign,back=-v*Bounce;
            if(back<.22)back=0;else bounces++;
            vx=tx*Slide+s.nx*back*sign;vy=ty*Slide+s.ny*back*sign;vz=tz*Slide+s.nz*back*sign;
            if(Math.Abs(s.ny)>.7&&s.ny*sign>0){landed=true;if(back==0){rests=true;vx=vy=vz=0;}}
            if(bounces>4){vx=vz=0;}
        }
    }
}
}
