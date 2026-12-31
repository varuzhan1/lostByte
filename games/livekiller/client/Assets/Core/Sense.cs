using System;

namespace Rift {
// Where a fly is on its way down and up again. Follows from the stage, it is never stored.
public enum Perch { Flying, Approaching, Landing, Resting, TakingOff }

// What the relief of the real room answers (Sensors/Spatial.cs, only phones with LiDAR): the metres along a way of length `most` in the direction d
// (length 1) until a ball of this radius touches something, or -1. across gets the normal of that place, turned against the way.
public delegate double Probe(double x,double y,double z,double dx,double dy,double dz,double most,double radius,double[] across);

// The senses of a fly: it looks ahead, slows down before a thing, turns along it and never gets caught in a corner.
// Works on the found planes everywhere and on the relief where there is one. A fly looks some times a second, not in every step,
// and the flies take turns, so the cost of a frame stays even.
public partial class Match {
    public Probe probe;
    public int senseEvery=10;                  // steps of 1/120 s between two looks; more on a hot or slow phone
    public int senses,slides,freed,held;       // looks, turns before a thing, flies helped out of a corner, flies stopped at a thing: for the tests
    protected readonly Random own;             // the small things of the bodies: they must not change who comes and who attacks
    readonly double[] across=new double[3],other=new double[3];
    protected double Pick(double from,double to){return from+(to-from)*own.NextDouble();}

    // The nearest thing on a way. The surface where the fly wants to sit is no obstacle.
    double Ahead(Unit u,double x,double y,double z,double dx,double dy,double dz,double most,double r,double[] n,out bool solid){
        double best=-1;solid=false;
        foreach(Surface s in walls){
            if(u!=null&&u.Lands&&s==u.to)continue;
            double a=s.Side(x,y,z),k=dx*s.nx+dy*s.ny+dz*s.nz;if(a*k>=0||Math.Abs(k)<1e-4)continue;
            // The other side of a wall is a mistake of the measurement: Bounce brings the fly back.
            if(s.place!=Place.Table&&a*s.Side(px,py,pz)<0)continue;
            double far=Math.Abs(a/k);if(far>most+r||!s.Covers(x+dx*far,y+dy*far,z+dz*far,r))continue;
            double d=Math.Max(0,far-r/Math.Abs(k));if(d>most||best>=0&&d>=best)continue;
            double side=a>0?1:-1;best=d;n[0]=s.nx*side;n[1]=s.ny*side;n[2]=s.nz*side;
        }
        if(probe!=null){
            double d=probe(x,y,z,dx,dy,dz,best>=0?best:most,r,other);
            if(d>=0){
                if(u!=null&&u.Lands){double ex=x+dx*d-u.gx,ey=y+dy*d-u.gy,ez=z+dz*d-u.gz;if(ex*ex+ey*ey+ez*ez<.24*.24)return best;}
                best=d;solid=true;n[0]=other[0];n[1]=other[1];n[2]=other[2];
            }
        }
        return best;
    }
    protected double Free(Unit u,double dx,double dy,double dz,double most){
        bool solid;double d=Ahead(u,u.x,u.y,u.z,dx,dy,dz,most,.03+u.size*.4,other2,out solid);return d<0?most:d;
    }
    readonly double[] other2=new double[3];

    void Sense(Unit u){
        // On its way back out of a thing: a quick movement of a few steps, not a jump.
        if(u.backing>0){
            double x=u.ox-u.x,y=u.oy-u.y,z=u.oz-u.z,far=Math.Sqrt(x*x+y*y+z*z),go=Math.Min(far,.035);u.backing--;
            if(far>1e-6){u.x+=x/far*go;u.y+=y/far*go;u.z+=z/far*go;}
            if(far-go<.001)u.backing=0;if(u.backing>0){u.vx=u.vy=u.vz=0;return;}
        }
        double v=Math.Sqrt(u.vx*u.vx+u.vy*u.vy+u.vz*u.vz),dx=u.vx,dy=u.vy,dz=u.vz,n=v;
        if(v<.08){dx=u.wx;dy=u.wy;dz=u.wz;n=Math.Sqrt(dx*dx+dy*dy+dz*dz);}
        bool turned=n>.08&&(dx*u.sx+dy*u.sy+dz*u.sz)/n<.86||u.age-u.tookAt<30;
        if((u.age+u.turn)%senseEvery!=0&&!(turned&&u.age>=u.senseAt))return;
        u.senseAt=u.age+3;senses++;
        double r=.03+u.size*.4;
        if(probe!=null){
            // From the last good place to this one: nothing of the relief may lie between them.
            if(u.safe){
                double x=u.x-u.ox,y=u.y-u.oy,z=u.z-u.oz,d=Math.Sqrt(x*x+y*y+z*z);
                if(d>.001&&d<1.5){
                    double t=probe(u.ox,u.oy,u.oz,x/d,y/d,z/d,d,0,other);
                    double ex=u.ox+x/d*t-u.gx,ey=u.oy+y/d*t-u.gy,ez=u.oz+z/d*t-u.gz;
                    // Only the surface it comes down on may be touched, not the side of the thing beside it.
                    if(t>=0&&!(u.Lands&&ex*ex+ey*ey+ez*ez<.05&&(u.to==null||Math.Abs(other[0]*u.to.nx+other[1]*u.to.ny+other[2]*u.to.nz)>.6))){
                        double back=Math.Max(0,t-.03),atx=u.x,aty=u.y,atz=u.z;u.x=u.ox+x/d*back;u.y=u.oy+y/d*back;u.z=u.oz+z/d*back;held++;
                        if(t<.03){double off=.03-t;u.x+=other[0]*off;u.y+=other[1]*off;u.z+=other[2]*off;}      // slowly pressed against it: a finger's breadth away again
                        double into=u.vx*other[0]+u.vy*other[1]+u.vz*other[2];if(into<0){u.vx-=other[0]*into*1.4;u.vy-=other[1]*into*1.4;u.vz-=other[2]*into*1.4;}
                        double rx=atx-u.x,ry=aty-u.y,rz=atz-u.z,step=Math.Sqrt(rx*rx+ry*ry+rz*rz);
                        if(step>.035){u.ox=u.x;u.oy=u.y;u.oz=u.z;u.safe=true;u.backing=12;u.x=atx-rx/step*.035;u.y=aty-ry/step*.035;u.z=atz-rz/step*.035;u.vx=u.vy=u.vz=0;u.near=false;return;}
                    }
                }
            }
            u.ox=u.x;u.oy=u.y;u.oz=u.z;u.safe=true;
        }
        u.near=false;if(n<=.08){u.sx=u.sy=u.sz=0;return;}
        dx/=n;dy/=n;dz/=n;u.sx=dx;u.sy=dy;u.sz=dz;
        bool solid;double most=Math.Min(1.5,.14+n*.5),hit=Ahead(u,u.x,u.y,u.z,dx,dy,dz,most,r,across,out solid);if(hit<0)return;
        u.near=true;u.solid=solid;u.nearSince=u.age;u.nx=across[0];u.ny=across[1];u.nz=across[2];
        u.bx=u.x+dx*hit-u.nx*r;u.by=u.y+dy*hit-u.ny*r;u.bz=u.z+dz*hit-u.nz*r;
        // Along the thing: first towards the destination, then the freest of the four ways.
        double gx=u.gx-u.x,gy=u.gy-u.y,gz=u.gz-u.z,g=gx*u.nx+gy*u.ny+gz*u.nz;gx-=u.nx*g;gy-=u.ny*g;gz-=u.nz*g;double l=Math.Sqrt(gx*gx+gy*gy+gz*gz);
        if(l<.05){double m=dx*u.nx+dy*u.ny+dz*u.nz;gx=dx-u.nx*m;gy=dy-u.ny*m;gz=dz-u.nz*m;l=Math.Sqrt(gx*gx+gy*gy+gz*gz);}
        if(l<.05){bool flat=Math.Abs(u.ny)<.9;gx=flat?u.nz:1;gy=0;gz=flat?-u.nx:0;double m=gx*u.nx+gz*u.nz;gx-=u.nx*m;gy-=u.ny*m;gz-=u.nz*m;l=Math.Max(.001,Math.Sqrt(gx*gx+gy*gy+gz*gz));}
        gx/=l;gy/=l;gz/=l;double hx=u.ny*gz-u.nz*gy,hy=u.nz*gx-u.nx*gz,hz=u.nx*gy-u.ny*gx,best=-1;
        for(int i=0;i<4;i++){
            double c=i==0?1:i==3?-1:0,s=i==1?1:i==2?-1:0,x=gx*c+hx*s,y=gy*c+hy*s,z=gz*c+hz*s;
            // It keeps the side it has already chosen: no trembling between two ways.
            double worth=Free(u,x,y,z,.7)+(i==0?.25:i==3?-.15:0)+.3*Math.Max(0,x*u.tx+y*u.ty+z*u.tz);
            if(worth<=best)continue;best=worth;across[0]=x;across[1]=y;across[2]=z;if(i==0&&worth>=.9)break;
        }
        u.tx=across[0];u.ty=across[1];u.tz=across[2];slides++;
    }
    // Slower towards the thing, faster along it. The nearer, the more.
    void Steer(Unit u){
        if(!u.near)return;if(u.age-u.nearSince>senseEvery*3){u.near=false;return;}
        double d=(u.x-u.bx)*u.nx+(u.y-u.by)*u.ny+(u.z-u.bz)*u.nz-(.03+u.size*.4),into=-(u.wx*u.nx+u.wy*u.ny+u.wz*u.nz),may=Math.Max(0,d)*2.8;
        if(into<=may)return;
        double cut=into-may,had=Math.Sqrt(u.wx*u.wx+u.wy*u.wy+u.wz*u.wz);
        u.wx+=u.nx*cut+u.tx*cut*.8;u.wy+=u.ny*cut+u.ty*cut*.8;u.wz+=u.nz*cut+u.tz*cut*.8;
        double now=Math.Sqrt(u.wx*u.wx+u.wy*u.wy+u.wz*u.wz);if(now>had&&now>.01){u.wx*=had/now;u.wy*=had/now;u.wz*=had/now;}
    }
    // The body does not enter a thing of the relief. The planes have their own rule, see Bounce.
    void Stop(Unit u){
        if(!u.near||!u.solid)return;
        double x=u.x-u.bx,y=u.y-u.by,z=u.z-u.bz,d=x*u.nx+y*u.ny+z*u.nz,gap=u.Lands?.01:.02+u.size*.35;
        if(d>=gap||d<-.3||x*x+y*y+z*z>.4*.4)return;
        double push=Math.Min(gap-d,3*Step120);u.x+=u.nx*push;u.y+=u.ny*push;u.z+=u.nz*push;
        double into=u.vx*u.nx+u.vy*u.ny+u.vz*u.nz;if(into<0){u.vx-=u.nx*into;u.vy-=u.ny*into;u.vz-=u.nz*into;}
    }
    // It wants to go and stays where it is: another destination, where there is room.
    void Unstick(Unit u){
        if(u.Lands||u.stage!=Stage.Patrol){u.markAt=u.age+Ticks(2.5);u.mx=u.x;u.my=u.y;u.mz=u.z;u.tried=0;return;}
        if(u.wx*u.wx+u.wy*u.wy+u.wz*u.wz>.01)u.tried++;
        if(u.age<u.markAt)return;
        double x=u.x-u.mx,y=u.y-u.my,z=u.z-u.mz;
        if(u.tried>Ticks(1.2)&&x*x+y*y+z*z<.10*.10){Aim(u);u.near=false;freed++;}
        u.markAt=u.age+Ticks(2.5);u.mx=u.x;u.my=u.y;u.mz=u.z;u.tried=0;
    }
    // The way from the player to a destination is free of the relief, otherwise the destination comes nearer or to another side.
    // So nobody appears or flies inside a cupboard, behind a wall or in the next flat.
    static readonly double[] Turns={0,.5,-.5,1.0,-1.0,1.7,-1.7,2.5,-2.5};
    void Open(Unit u){
        if(probe==null)return;
        double x=u.gx-px,y=u.gy-py,z=u.gz-pz,d=Math.Sqrt(x*x+y*y+z*z);if(d<.05)return;
        double r=.05+u.size*.5,best=-1,bx=x,by=y,bz=z,want=Math.Min(d,1.1);
        foreach(double a in Turns){
            double c=Math.Cos(a),s=Math.Sin(a),ex=(x*c+z*s)/d,ey=y/d,ez=(z*c-x*s)/d,t=probe(px,py,pz,ex,ey,ez,d,r,other),far=t<0?d:Math.Max(0,t-.08);
            if(far>best){best=far;bx=ex*far;by=ey*far;bz=ez*far;}
            if(far>=want)break;
        }
        u.gx=px+bx;u.gy=py+by;u.gz=pz+bz;
    }
    // A way around a thing of the relief: the smallest turn that is free.
    static readonly double[] Ways={.6,-.6,1.1,-1.1,1.6,-1.6};
    bool Around(Unit u,ref double x,ref double y,ref double z){
        if(probe==null)return false;
        double d=Math.Sqrt(x*x+y*y+z*z);if(d<.3)return false;
        double ex=x/d,ey=y/d,ez=z/d,most=Math.Min(d,2.2),t=probe(u.x,u.y,u.z,ex,ey,ez,most,.03+u.size*.4,other);
        if(t<0||u.Lands&&t>d-.3)return false;
        double need=Math.Min(1.0,d),best=t,bx=ex,by=ey,bz=ez;
        for(int i=0;i<Ways.Length+1;i++){
            double qx,qy,qz;
            if(i==2){qx=ex*.7;qy=ey*.7+.75;qz=ez*.7;double m=Math.Sqrt(qx*qx+qy*qy+qz*qz);qx/=m;qy/=m;qz/=m;}      // over it
            else{double a=Ways[i>2?i-1:i],c=Math.Cos(a),s=Math.Sin(a);qx=ex*c+ez*s;qy=ey;qz=ez*c-ex*s;}
            double free=Free(u,qx,qy,qz,need);if(free>best+.05){best=free;bx=qx;by=qy;bz=qz;}
            if(free>=need)break;
        }
        x=bx*best;y=by*best;z=bz*best;detours++;return true;
    }
    // Something real stands on the way of a shot or a blow before it has gone so far. Only inside the outlines that the phone has seen.
    public bool Shut(double x,double y,double z,double dx,double dy,double dz,double far){
        if(far<=.05)return false;
        foreach(Surface s in walls){
            if(s.guess)continue;
            double k=dx*s.nx+dy*s.ny+dz*s.nz;if(Math.Abs(k)<1e-4)continue;
            double t=-s.Side(x,y,z)/k;if(t>.05&&t<far&&s.Holds(x+dx*t,y+dy*t,z+dz*t))return true;
        }
        return probe!=null&&probe(x,y,z,dx,dy,dz,far,0,other)>=0;
    }
    bool Shut(Unit u){double d=Far(u);return d>.05&&Shut(px,py,pz,(u.x-px)/d,(u.y-py)/d,(u.z-pz)/d,d-u.size*.5-.05);}
    // The normal of a surface on the side of the player.
    protected void Out(Surface s,out double x,out double y,out double z){
        // The top of a thing that is higher than the eyes: with the relief it is known that below it is the thing itself, so the open side is above.
        double k=probe!=null&&s.place==Place.Table?(s.ny<0?-1:1):!s.patch&&s.Side(px,py,pz)<0?-1:1;x=s.nx*k;y=s.ny*k;z=s.nz*k;}
}
}
