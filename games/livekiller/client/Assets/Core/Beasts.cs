using System;
using System.Collections.Generic;

namespace Rift {
// One of the twelve infected species. All the numbers live in Resources/Balance.json, "breeds"; the number of a species is its place there from 1.
[Serializable]
public class Breed {
    public string id,en,ru;
    public int danger,hp,points,xp;              // points: for a kill, before the series factor
    public int most,pack,wave;                   // alive at once; how many come one after another; the first wave of an endless game
    public double size,rise,thick,half;          // metres of the body; the middle over the feet, the radius of a hit and half of its line in lengths of the body
    public double speed,turn,strike,stride;      // m/s, radians in a second, metres from which it attacks, lengths of the body in one round of the legs
    public double hides,rests,lands,mass;        // how often it goes behind something; seconds of a pause; how often a flying one sits down
    public double armour,stagger;                // share of the damage while closed; share of its health that breaks an attack
    public double raise,sway;                    // how high the front rises, how wide it winds
    public bool fly,walls,roof,chain;
    public string way;                           // lunge, charge, leap, strike, claw, dive, circle, swoop, grab
    public Temper attack;
}
// The way a long body has gone: the body follows its own head, around every corner.
public partial class Trail {
    const int N=64;
    readonly double[] p=new double[N*6];
    int head,count;double gap;
    public double Length { get { return gap*(N-4); } }
    public void Lay(double length,double x,double y,double z,double hx,double hy,double hz,double nx,double ny,double nz){
        gap=length/(N-4);head=0;count=N;
        for(int i=0;i<N;i++){int k=(N-i)%N*6;double s=gap*i;p[k]=x-hx*s;p[k+1]=y-hy*s;p[k+2]=z-hz*s;p[k+3]=nx;p[k+4]=ny;p[k+5]=nz;}
    }
    // The first point is the head itself and moves with it; a new one is laid down every `gap`.
    public void Go(double x,double y,double z,double nx,double ny,double nz){
        int b=(head+N-1)%N*6;double dx=x-p[b],dy=y-p[b+1],dz=z-p[b+2];
        if(dx*dx+dy*dy+dz*dz>=gap*gap)head=(head+1)%N;
        int k=head*6;p[k]=x;p[k+1]=y;p[k+2]=z;p[k+3]=nx;p[k+4]=ny;p[k+5]=nz;
    }
    // A point so many metres behind the head.
    public void At(double s,double[] to){
        int a=head;double left=s;
        for(int i=0;i<count-1;i++){
            int b=(a+N-1)%N,i0=a*6,i1=b*6;double dx=p[i1]-p[i0],dy=p[i1+1]-p[i0+1],dz=p[i1+2]-p[i0+2],d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            if(d>=left||i==count-2){double t=d<1e-9?0:Math.Min(1,left/d);for(int k=0;k<6;k++)to[k]=p[i0+k]+(p[i1+k]-p[i0+k])*t;return;}
            left-=d;a=b;
        }
    }
}
public partial class Unit {
    public int breed;public Breed kin;           // 0: a fly
    public bool called;                          // brought by a boss: it gives neither coins nor experience
    public const int Feet=0,Leap=1,Thread=2;
    public int air;                              // on its feet, in a jump, on its thread
    public bool hunt;                            // on its way to the player
    public int goalAt,huntAt,wayAt,shiftAt=-999,stuck,style,next,stage2;
    public int rageUntil;                        // stronger near a parasite or in an infected place
    public double hurt;                          // damage during this attack
    public double lift,coil,stab;                // 0 to 1: the raised front, the drawn up body, the thrust of head, claws, sting or arms
    public double gait,gone;                     // rounds of the legs; metres of the way
    public double ux,uy,uz;                      // away from its surface
    public double qx,qy,qz;                      // where it wants to turn
    public double lx,ly,lz;                      // the point it strikes at
    public double anchor;                        // the height of its thread
    public Trail trail;
    public bool stunned;
    public bool Crawls { get { return breed>0&&!kin.fly; } }
    public bool Chief { get { return breed>0&&kind==4; } }
    static readonly double[] at=new double[6];
    // A point of a long body, s from 0 at the head to 1 at the tail, with its normal: x y z nx ny nz.
    public void Spot(double s,double[] to){
        double tight=1-.22*coil;trail.At(s*size*tight,to);
        if(coil>.01){
            // Drawn together it lies in curves.
            double side=Math.Sin(s*15)*coil*size*.085*Math.Min(1,s*4),ax=to[4]*hz-to[5]*hy,ay=to[5]*hx-to[3]*hz,az=to[3]*hy-to[4]*hx;to[0]+=ax*side;to[1]+=ay*side;to[2]+=az*side;
        }
        double k=1-s/.40;if(k<=0||lift<.005&&stab<.005)return;k=k*k*(3-2*k);
        double up=lift*kin.raise*size*k,back=up*.45*Math.Sin(Math.PI*Math.Min(1,s/.40));
        to[0]+=ux*up-hx*back;to[1]+=uy*up-hy*back;to[2]+=uz*up-hz*back;
        if(stab>.005){double q=stab*k*k;to[0]+=(lx-to[0])*q;to[1]+=(ly-to[1])*q;to[2]+=(lz-to[2])*q;}
    }
    // What a shot or a blow can hit: middles of balls and their radius.
    public int Shape(double[] to,out double r){
        if(breed==0){to[0]=x;to[1]=y;to[2]=z;r=size*.6;return 1;}
        r=size*kin.thick+.02;
        if(kin.chain&&trail!=null&&air==Feet){for(int i=0;i<10;i++){Spot(i/9.0,at);to[i*3]=at[0];to[i*3+1]=at[1];to[i*3+2]=at[2];}return 10;}
        if(kin.half<=0){to[0]=x;to[1]=y;to[2]=z;return 1;}
        for(int i=0;i<3;i++){double k=(i-1)*kin.half*size;to[i*3]=x+hx*k;to[i*3+1]=y+hy*k;to[i*3+2]=z+hz*k;}
        return 3;
    }
}
// An infected place: enemies in it are quicker.
public class Blight { public double x,y,z;public int age;public const double Radius=.55,Seconds=9; }

// Those who walk: worms, cockroaches, spiders, scorpions, centipedes, snakes and beetles. They live on the found surfaces, never in the air,
// go around things, hide, come up, show what they are going to do, attack and rest. All of it needs no step of the player.
public partial class Match {
    public const int Worm=1,Roach=2,Mosquito=3,Spider=4,Wasp=5,Scorpion=6,Centipede=7,Snake=8,Beetle=9,Mother=10,Moth=11,Parasite=12;
    public int webUntil,dustUntil,venomUntil;    // what the player suffers from for a moment
    public int stuns,broken,threads,leaps,shifts,called;      // for the tests and the sounds
    public int[] byBreed=new int[13];
    public readonly List<Blight> blights=new List<Blight>();
    protected virtual bool Known { get { return false; } }     // the phone has found something in this room
    protected virtual bool Bare { get { return false; } }
    protected virtual int Depth { get { return 99; } }
    protected bool hatching;                     // the new one comes out of a nest: only those with wings
    int packOf,packLeft;
    public Breed Kin(int breed){return breed>0&&rules.breeds!=null&&breed<=rules.breeds.Length?rules.breeds[breed-1]:null;}
    protected bool Firm(Surface s){return !s.guess||!Known;}
    bool Stands(Breed b,Surface s){
        if(s.patch)return false;double flat=Math.Abs(s.ny);
        return s.place==Place.Ceiling?b.roof:flat>.7||b.walls&&flat<.4;
    }
    bool Room(Breed b){if(b.fly)return true;if(Bare)return false;foreach(Surface s in walls)if(Firm(s)&&Stands(b,s)&&s.place!=Place.Ceiling)return true;return false;}
    int Alive(int breed){int n=0;foreach(Unit u in units)if(u.breed==breed&&!u.called)n++;return n;}
    // Species that the player has not reached in the campaign yet never come; null: everything may come. debut: the one that is met here for the first time.
    protected bool[] shut;protected int debut;
    public bool Shut(int breed){return breed>0&&shut!=null&&breed<shut.Length&&shut[breed];}
    // Which species comes now, 0 for a fly. Asked only in levels that have them.
    int Species(Level l){
        if(rules.breeds==null)return 0;
        if(packLeft>0&&!hatching){packLeft--;var p=Kin(packOf);if(p!=null&&Alive(packOf)<p.most&&Room(p))return packOf;packLeft=0;}
        // The new one is the second that comes, and comes again until there has been one.
        if(debut>0&&spawned>0&&!met[debut]&&Alive(debut)==0&&Weight(l,debut)>0)return debut;
        if(random.NextDouble()>=l.wild)return 0;
        int sum=0;for(int i=0;i<l.breeds.Length;i++)sum+=Weight(l,i+1);if(sum==0)return 0;
        int pick=random.Next(sum);
        for(int i=0;i<l.breeds.Length;i++){pick-=Weight(l,i+1);if(pick<0){var b=Kin(i+1);if(b.pack>1){packOf=i+1;packLeft=b.pack-1;}return i+1;}}
        return 0;
    }
    int Weight(Level l,int breed){var b=Kin(breed);return b==null||Shut(breed)||b.wave>Depth||hatching&&!b.fly||Alive(breed)>=b.most||!Room(b)?0:l.breeds[breed-1];}
    public void Become(Unit u,int breed){
        var b=Kin(breed);u.breed=breed;u.kin=b;u.skin=9+breed;u.mood=Unit.Calm;u.shell=false;u.size=b.size*(u.kind==4?1:Pick(.92,1.08));u.hp=u.full=b.hp;
    }
    void Plainly(Unit u){u.breed=0;u.kin=null;u.skin=u.kind;u.size=rules.flySize[u.kind];u.hp=u.full=rules.flyHealth[u.kind];}
    protected static double Flat(double x,double z){return Math.Sqrt(x*x+z*z);}
    double Beside(Unit u){return Flat(u.x-px,u.z-pz);}
    // Between the eye and a place stands something.
    bool Veiled(double x,double y,double z,Surface own){
        double dx=x-px,dy=y-py,dz=z-pz,d=Math.Sqrt(dx*dx+dy*dy+dz*dz);if(d<.1)return false;dx/=d;dy/=d;dz/=d;
        foreach(Surface s in walls){if(s==own||s.guess)continue;double t=s.Hit(px,py,pz,dx,dy,dz);if(t>0&&t<d-.05&&s.Holds(px+dx*t,py+dy*t,pz+dz*t))return true;}
        return probe!=null&&probe(px,py,pz,dx,dy,dz,d-.12,0,other)>=0;
    }
    // ---------- how it comes ----------
    // Out of a corner, from behind or from under something, on a surface that has really been found.
    bool Emerge(Unit u,Level l){
        var b=u.kin;if(Bare||walls.Count==0)return false;
        Surface best=null;double top=-1e9,bx=0,by=0,bz=0,reach=Math.Max(3.0,l.far+.9);
        for(int i=0;i<60;i++){
            var s=walls[own.Next(walls.Count)];if(!Firm(s)||!Stands(b,s))continue;
            double p=Pick(-.96,.96),q=Pick(-.96,.96),x=s.x+s.ax*p+s.bx*q,y=s.y+s.ay*p+s.by*q,z=s.z+s.az*p+s.bz*q,flat=Flat(x-px,z-pz);
            if(flat<1.25||flat>reach+1||y>py+1.1&&s.place==Place.Wall||s.place==Place.Table&&(b.chain||u.kind==4)||!s.Holds(x,y,z,Math.Min(.12,u.size*.35))||Tight(s,x,y,z,b.rise*u.size+.03))continue;
            double nx,ny,nz;Out(s,out nx,out ny,out nz);
            if(probe!=null&&probe(x+nx*.45,y+ny*.45,z+nz*.45,-nx,-ny,-nz,.36,.05,other)>=0)continue;      // something stands there
            double a=Math.Abs(Math.Atan2(x-px,z-pz)),worth=Pick(0,1)-Math.Abs(flat-2.3)*.35-(a>Around(l)?2:0)+(s.place==Place.Ceiling?.3:0);
            if(Veiled(x,y+.05,z,s))worth+=u.exposed?-3:b.hides>0?.8:0;
            if(worth>top&&Within(x+nx*.05,y+ny*.05,z+nz*.05)<=0){top=worth;best=s;bx=x;by=y;bz=z;}
        }
        if(best==null)return false;
        u.offset=Next(-3,3);u.turn=own.Next(120);u.air=Unit.Feet;u.hunt=u.stunned=false;u.lift=u.coil=u.stab=0;u.next=tick+Ticks(5);
        Settle(u,best,bx,by,bz);Along(u,px-bx,py-by,pz-bz);u.trail=null;
        if(b.chain){
            // The long body lies where there is room for it.
            double free=-1,kx=0,ky=0,kz=0;for(int i=0;i<10;i++){double x,y,z;Swing(u,(i%2==0?1:-1)*(i+1)/2*.6,out x,out y,out z);double t=Path(u,-x,-y,-z,u.size);if(t>free+.05){free=t;kx=x;ky=y;kz=z;}}
            Along(u,kx,ky,kz);u.trail=new Trail();u.trail.Lay(u.size*1.02,u.x,u.y,u.z,u.hx,u.hy,u.hz,u.ux,u.uy,u.uz);
        }
        u.gx=u.x;u.gy=u.y;u.gz=u.z;u.goalAt=0;u.dartAt=int.MaxValue;return true;
    }
    // The feet stand at this place of a surface.
    void Settle(Unit u,Surface s,double x,double y,double z){
        double nx,ny,nz;Out(s,out nx,out ny,out nz);if(s.place==Place.Floor&&ny<0){nx=-nx;ny=-ny;nz=-nz;}
        double r=u.kin.rise*u.size;u.on=s;u.ux=nx;u.uy=ny;u.uz=nz;u.x=x+nx*r;u.y=y+ny*r;u.z=z+nz*r;u.air=Unit.Feet;u.lostAt=-1;u.vx=u.vy=u.vz=0;
    }
    // A direction laid down on its surface.
    void Along(Unit u,double x,double y,double z){
        double k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;double n=Math.Sqrt(x*x+y*y+z*z);
        if(n<1e-4){x=u.uy;y=u.uz;z=u.ux;k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;n=Math.Max(1e-6,Math.Sqrt(x*x+y*y+z*z));}
        u.hx=x/n;u.hy=y/n;u.hz=z/n;u.qx=u.hx;u.qy=u.hy;u.qz=u.hz;
    }
    // ---------- the way ----------
    bool Allowed(Unit u,double x,double y,double z){
        var s=u.on;if(s.Holds(x,y,z))return true;
        if((u.to!=null||u.age-u.shiftAt<Ticks(3))&&s.Covers(x,y,z,.45))return true;
        // The floor goes on before the feet of the player, where nobody looks.
        return s.place==Place.Floor&&(s.guess||Beside(u)<1.6&&s.Covers(x,y,z,1.2));
    }
    // Free metres in this direction along its surface.
    double Path(Unit u,double dx,double dy,double dz,double most){
        double free=most,r=Math.Max(.02,u.kin.rise*u.size*.8);
        for(int k=1;k<=3;k++){double t=most*k/3;if(!Allowed(u,u.x+dx*t,u.y+dy*t,u.z+dz*t)){free=most*(k-1)/3;break;}}
        foreach(Surface s in walls){
            if(s==u.on||s==u.to||s.guess&&Known)continue;
            double a=s.Side(u.x,u.y,u.z),v=dx*s.nx+dy*s.ny+dz*s.nz;if(a*v>=0||Math.Abs(v)<.05)continue;
            double t=(Math.Abs(a)-r)/Math.Abs(v);if(t>=free||t<-.3||!s.Covers(u.x+dx*t,u.y+dy*t,u.z+dz*t,.02))continue;
            free=Math.Max(0,t);
        }
        if(probe!=null&&free>.02){
            double t=probe(u.x+u.ux*.03,u.y+u.uy*.03,u.z+u.uz*.03,dx,dy,dz,free,Math.Min(.06,r),other);
            if(t>=0&&other[0]*u.ux+other[1]*u.uy+other[2]*u.uz<.75){
                // The wall it is going to climb is no obstacle.
                if(u.to==null||Math.Abs(u.to.Side(u.x+dx*t,u.y+dy*t,u.z+dz*t))>.12)free=t;
            }
        }
        return free;
    }
    static readonly double[] Turnings={0,.45,-.45,.9,-.9,1.4,-1.4,2.1,-2.1,2.9};
    void Guide(Unit u){
        if(u.age<u.wayAt)return;u.wayAt=u.age+9+(u.turn&3);
        double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;
        double n=Math.Sqrt(x*x+y*y+z*z);if(n<.02)return;x/=n;y/=n;z/=n;
        // Two of them do not share one place.
        foreach(Unit o in units){
            if(o==u||!o.Crawls)continue;double ex=u.x-o.x,ey=u.y-o.y,ez=u.z-o.z,d=Math.Sqrt(ex*ex+ey*ey+ez*ez),r=.45*(u.size+o.size);if(d>=r||d<1e-4)continue;
            double f=1.1*(1-d/r)/d;x+=ex*f;y+=ey*f;z+=ez*f;
        }
        k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;n=Math.Max(1e-6,Math.Sqrt(x*x+y*y+z*z));x/=n;y/=n;z/=n;
        double wx=u.uy*z-u.uz*y,wy=u.uz*x-u.ux*z,wz=u.ux*y-u.uy*x,look=Math.Max(.18,u.size*(u.kin.chain?.25:.6)+u.creep*.3),best=-1e9;
        foreach(double a in Turnings){
            double c=Math.Cos(a),s=Math.Sin(a),dx=x*c+wx*s,dy=y*c+wy*s,dz=z*c+wz*s,free=Path(u,dx,dy,dz,look);
            double worth=free/look-Math.Abs(a)*.16+.12*(dx*u.hx+dy*u.hy+dz*u.hz);
            if(worth>best){best=worth;u.qx=dx;u.qy=dy;u.qz=dz;}
            if(a==0&&free>=look*.999)break;
        }
    }
    static void Spin(Unit u,double most){
        double c=u.hx*u.qx+u.hy*u.qy+u.hz*u.qz,s=(u.hy*u.qz-u.hz*u.qy)*u.ux+(u.hz*u.qx-u.hx*u.qz)*u.uy+(u.hx*u.qy-u.hy*u.qx)*u.uz,a=Math.Atan2(s,c);
        a=Math.Max(-most,Math.Min(most,a));if(Math.Abs(a)<1e-6)return;Swing(u,a,out u.hx,out u.hy,out u.hz);
        double k=u.hx*u.ux+u.hy*u.uy+u.hz*u.uz;u.hx-=u.ux*k;u.hy-=u.uy*k;u.hz-=u.uz*k;double n=Math.Max(1e-9,Math.Sqrt(u.hx*u.hx+u.hy*u.hy+u.hz*u.hz));u.hx/=n;u.hy/=n;u.hz/=n;
    }
    static void Swing(Unit u,double a,out double x,out double y,out double z){
        double c=Math.Cos(a),s=Math.Sin(a),hx=u.hx,hy=u.hy,hz=u.hz;x=hx*c+(u.uy*hz-u.uz*hy)*s;y=hy*c+(u.uz*hx-u.ux*hz)*s;z=hz*c+(u.ux*hy-u.uy*hx)*s;
    }
    // One step on its feet. Returns false when something stands in the way.
    bool Tread(Unit u,double want,double turn){
        var b=u.kin;Spin(u,turn*Step120*(u.creep>.05||!b.chain?1:.35));
        double push=(want>u.creep?3.2:5.5)*Step120;u.creep+=Math.Max(-push,Math.Min(push,want-u.creep));
        double go=u.creep*Step120;if(b.id=="worm")go*=.55+.9*Math.Pow(Math.Sin(u.age*.032+u.offset),2);      // it draws itself together and stretches
        double dx=u.hx,dy=u.hy,dz=u.hz;
        if(b.sway>0&&u.stage!=Stage.Attack)Swing(u,b.sway*Math.Sin(u.gone/(u.size*.30)*2*Math.PI),out dx,out dy,out dz);
        u.vx=dx*u.creep;u.vy=dy*u.creep;u.vz=dz*u.creep;if(go<=1e-7)return true;
        double nose=.02+go;bool ok=Allowed(u,u.x+dx*nose,u.y+dy*nose,u.z+dz*nose);
        if(ok&&(u.age+u.turn)%4==0){double t=Path(u,dx,dy,dz,.05+go*4);ok=t>go*4+.004;u.blind=!ok;}else if(u.blind)ok=false;
        if(Corner(u))return true;
        if(!ok){u.creep=0;u.vx=u.vy=u.vz=0;u.stuck++;u.wayAt=Math.Min(u.wayAt,u.age+3);return false;}
        // Along a thing of the relief: its flank keeps its own thickness away.
        if(probe!=null&&(u.age+u.turn)%6==0){
            double r=Math.Max(.03,b.rise*u.size*.8),sx=u.uy*u.hz-u.uz*u.hy,sy=u.uz*u.hx-u.ux*u.hz,sz=u.ux*u.hy-u.uy*u.hx;
            for(int i=-1;i<2;i+=2){double t=probe(u.x-sx*i*r+u.ux*.02,u.y-sy*i*r+u.uy*.02,u.z-sz*i*r+u.uz*.02,sx*i,sy*i,sz*i,2*r,0,other);if(t>=0&&Math.Abs(other[0]*u.ux+other[1]*u.uy+other[2]*u.uz)<.6){double back=Math.Min(.012,2*r-t);u.x-=sx*i*back;u.y-=sy*i*back;u.z-=sz*i*back;}}
        }
        u.x+=dx*go;u.y+=dy*go;u.z+=dz*go;u.gone+=go;u.gait+=go/Math.Max(.02,b.stride*u.size);
        Beware(u);
        // The feet stay on the surface, also when the phone moves it a little.
        double off=b.rise*u.size-Math.Abs(u.on.Side(u.x,u.y,u.z)),pull=Math.Max(-.002,Math.Min(.002,off*.25));u.x+=u.ux*pull;u.y+=u.uy*pull;u.z+=u.uz*pull;
        return true;
    }
    // A place that lies in a wall or behind it.
    bool Tight(Surface on,double x,double y,double z,double r){
        foreach(Surface s in walls){
            if(s==on||s.place!=Place.Wall||s.patch||s.guess&&Known)continue;double a=s.Side(px,py,pz),d=s.Side(x,y,z)*(a>0?1:-1);
            if(Math.Abs(a)>.02&&d<r&&d>-.6&&s.Covers(x,y,z,.45))return true;      // also in the corner where two of them end
        }
        return false;
    }
    // Along a wall it keeps its own thickness away from it: the floor of a phone often goes on under the wall.
    void Beware(Unit u){
        double r=Math.Max(.03,u.kin.rise*u.size);
        foreach(Surface s in walls){
            if(s==u.on||s==u.to||s.patch||s.place==Place.Table||s.guess&&Known||Math.Abs(s.nx*u.ux+s.ny*u.uy+s.nz*u.uz)>.5)continue;
            double b=s.Side(u.x,u.y,u.z),sign=b>0?1:-1,d=Math.Abs(b);if(d>=r||!s.Covers(u.x,u.y,u.z,.02))continue;      // on its own side, whichever it is
            double push=Math.Min(r-d,.8*Step120)*sign;u.x+=s.nx*push;u.y+=s.ny*push;u.z+=s.nz*push;
        }
    }
    // From one surface to the next around an inner corner: the middle of the body is equally far from both, so nothing jumps.
    bool Corner(Unit u){
        var t=u.to;if(t==null)return false;double a=t.Side(u.x,u.y,u.z),r=u.kin.rise*u.size,f=a>0?1:-1;
        // The floor and the ceiling have one inner side, that of the player: whoever has run along the edge a little too far still comes back.
        if(t.place!=Place.Wall){double own1=t.Side(px,py,pz);if(Math.Abs(own1)>.1)f=own1>0?1:-1;}
        a*=f;double v=(u.hx*t.nx+u.hy*t.ny+u.hz*t.nz)*f;
        if(a>r+.012||a<-.3||v>-.15&&a>r*.5||!t.Covers(u.x,u.y,u.z,.45))return false;
        double ox=u.ux,oy=u.uy,oz=u.uz;u.on=t;u.ux=t.nx*f;u.uy=t.ny*f;u.uz=t.nz*f;Along(u,ox,oy,oz);u.to=null;u.shiftAt=u.age;u.wayAt=0;shifts++;return true;
    }
    // The map has changed: the same surface under its feet has a new name, or it is gone and the creature falls.
    bool Grip(Unit u){
        if(walls.Contains(u.on))return true;
        double r=u.kin.rise*u.size,x=u.x-u.ux*r,y=u.y-u.uy*r,z=u.z-u.uz*r,near=.22;Surface best=null;
        foreach(Surface s in walls){if(s.patch||Math.Abs(s.nx*u.ux+s.ny*u.uy+s.nz*u.uz)<.9)continue;double d=Math.Abs(s.Side(x,y,z))+(s.guess?.05:0);if(d<near&&s.Covers(x,y,z,.3)){near=d;best=s;}}
        u.to=null;if(best!=null){u.on=best;u.lostAt=-1;return true;}
        if(u.lostAt<0)u.lostAt=u.age;if(u.age-u.lostAt<Ticks(1.2))return true;
        Drop(u,0,0,0);return false;
    }
    void Drop(Unit u,double vx,double vy,double vz){u.air=Unit.Leap;u.vx=vx;u.vy=vy;u.vz=vz;u.shiftAt=u.age;u.to=null;u.creep=0;u.stab=u.coil=0;}
    // ---------- what it wants ----------
    void Wish(Unit u,Level l,bool flee){
        var b=u.kin;u.to=null;u.stuck=0;u.goalAt=u.age+Ticks(Pick(4,7));Surface best=null;double top=-1e9;
        bool hide=(flee&&b.hides>0||own.NextDouble()<b.hides)&&!u.exposed&&!Last,near=!flee&&(Swings||own.NextDouble()<l.close);
        for(int i=0;i<18;i++){
            var s=i%3==0?u.on:walls[own.Next(walls.Count)];if(!Firm(s)||!Stands(b,s)||s!=u.on&&s.place==Place.Table)continue;
            if(s!=u.on&&!b.walls||s.place==Place.Ceiling&&u.on.place==Place.Floor)continue;
            double p=Pick(-.94,.94),q=Pick(-.94,.94),x=s.x+s.ax*p+s.bx*q,y=s.y+s.ay*p+s.by*q,z=s.z+s.az*p+s.bz*q,flat=Flat(x-px,z-pz),far=Flat(x-u.x,z-u.z);
            if(flat<.7||!s.Holds(x,y,z)||s.place==Place.Wall&&y>py+.9||Tight(s,x,y,z,b.rise*u.size))continue;
            double worth=Pick(0,.8)-Math.Abs(flat-(near?1.0:flee?3.0:(l.near+l.far)*.5))*.5-Math.Max(0,far-3)*.4-(Math.Abs(Math.Atan2(x-px,z-pz))>Around(l)?1.5:0);
            worth+=Taste(u,x,y,z,Math.Max(Math.Abs(p),Math.Abs(q)));
            if(hide)worth+=Veiled(x,y+.04,z,s)?1.2:0;else if(u.exposed||Last)worth-=Veiled(x,y+.04,z,s)?2.5:0;
            // Never through the player.
            double hx=x-u.x,hz=z-u.z,h=Math.Max(.01,hx*hx+hz*hz),t=Math.Max(0,Math.Min(1,((px-u.x)*hx+(pz-u.z)*hz)/h));if(Flat(u.x+hx*t-px,u.z+hz*t-pz)<.45)worth-=flee&&t>.02?6:1;
            if(worth>top){top=worth;best=s;u.gx=x;u.gy=y;u.gz=z;}
        }
        if(best==null){double a=Pick(0,2*Math.PI);u.gx=u.x+Math.Sin(a)*.5;u.gz=u.z+Math.Cos(a)*.5;u.gy=u.y;return;}
        if(best==u.on)return;
        // A spider jumps over to the other surface when the way through the air is free.
        if(b.roof&&u.kind<4&&u.air==Unit.Feet&&own.NextDouble()<.45&&Hop(u,best,.62))return;
        u.to=best;u.goalAt+=Ticks(3);
    }
    const double Pull=5.2;      // m/s2, the weight in a jump: slower than in life, so the eye can follow
    bool Hop(Unit u,Surface s,double seconds){
        double nx,ny,nz;Out(s,out nx,out ny,out nz);double r=u.kin.rise*u.size,x=u.gx+nx*r-u.x,y=u.gy+ny*r-u.y,z=u.gz+nz*r-u.z,d=Math.Sqrt(x*x+y*y+z*z);
        if(d<.5||d>2.6||Shut(u.x+u.ux*.05,u.y+u.uy*.05,u.z+u.uz*.05,x/d,y/d,z/d,d-.12))return false;
        Drop(u,x/seconds,y/seconds+.5*Pull*seconds,z/seconds);u.x+=u.ux*.02;u.y+=u.uy*.02;u.z+=u.uz*.02;u.to=s;leaps++;return true;
    }
    double Haste(Unit u,Level l){return Math.Max(.7,Math.Min(1.5,l.speed/.8))*(u.rageUntil>tick?1.25:1)*u.Vigour*(u.twist>0?TwistOf(u).speed:1);}
    static double Ease(double now,double want,double rate){return now+Math.Max(-rate*Step120,Math.Min(rate*Step120,want-now));}

    protected void Crawl(Unit u,Level l){
        var b=u.kin;u.age++;if(u.flinch>0)u.flinch--;
        bool up=u.stage==Stage.Warn,wait=u.stage==Stage.Patrol&&u.creep<.02;
        u.lift=Ease(u.lift,up||u.stage==Stage.Attack?1:u.breed==Snake&&wait?.55:0,up?2.6:1.8);
        u.coil=Ease(u.coil,b.sway>0&&b.id=="snake"&&(up||wait&&u.lift>.3)?1:0,1.6);
        if(u.stage!=Stage.Attack)u.stab=Ease(u.stab,0,3.2);
        if(u.air==Unit.Leap){Soar(u,l);return;}
        if(u.air==Unit.Thread){Hang(u,l);return;}
        if(!Grip(u))return;
        if(u.shove>0){Slip(u);return;}
        if(u.stage==Stage.Spawn){if(u.age>=50)u.stage=Stage.Patrol;else return;}
        double d=Beside(u),haste=Haste(u,l);
        if(u.stage==Stage.Patrol){
            if(u.kind<4&&b.danger<4&&Frightened(u)){Flee(u,l);return;}
            if(u.Chief){Rally(u,l);if(u.stage!=Stage.Patrol){Trace(u);return;}}
            if(u.hunt){Chase(u,l,d,haste);Trace(u);return;}
            double x=u.gx-u.x,y=u.gy-u.y,z=u.gz-u.z,k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;bool there=u.to==null&&x*x+y*y+z*z<.10*.10;
            if(there&&u.since>=0){u.since=-1-u.age-Ticks(b.rests*Pick(.5,1.4)*(Swings?.5:1));}
            if(u.since<0){
                // It waits and looks around, at the player when it is a hunter.
                if(b.danger>2){u.qx=u.hx;u.qy=u.hy;u.qz=u.hz;Face(u);}
                Tread(u,0,b.turn*.6);
                if(u.age>=-1-u.since){u.since=0;if(b.roof&&u.on.place==Place.Ceiling&&own.NextDouble()<.6)Spool(u);else Wish(u,l,false);}
            }else{
                if(u.age>=u.goalAt||u.stuck>Ticks(.8))Wish(u,l,false);
                if(u.air==Unit.Feet){Guide(u);Tread(u,b.speed*.62*haste,b.turn);}
            }
        }else if(u.stage==Stage.Evade){
            if(u.age-u.since>Ticks(d<1.1&&u.on.place==Place.Floor?6:1.3)||u.stuck>Ticks(.5)){u.stage=Stage.Patrol;u.since=0;u.goalAt=0;}
            else{Guide(u);Tread(u,Math.Max(b.speed*1.5*haste,d<.75?.55:0),b.turn*(d<.75?2.6:1.8));}
        }else if(u.stage==Stage.Warn)Threaten(u,l,d);
        else if(u.stage==Stage.Attack)Strike(u,l,d);
        else if(u.stage==Stage.Retreat){
            Tread(u,0,b.turn);
            if(u.age-u.since>Ticks(b.attack.rest*(u.stunned?2.2:1))){
                u.stage=Stage.Patrol;u.open=u.stunned=false;u.since=0;
                if(d<.75&&u.on.place==Place.Floor)Flee(u,l);else Wish(u,l,true);      // after a blow it goes back out of the feet
            }
        }
        if(!done&&u.air==Unit.Feet)Trace(u);
    }
    void Trace(Unit u){if(u.breed<3)Carry(u);if(u.trail!=null)u.trail.Go(u.x,u.y,u.z,u.ux,u.uy,u.uz);}
    void Face(Unit u){
        double x=px-u.x,y=py-u.y,z=pz-u.z,k=x*u.ux+y*u.uy+z*u.uz;x-=u.ux*k;y-=u.uy*k;z-=u.uz*k;double n=Math.Sqrt(x*x+y*y+z*z);if(n<.02)return;u.qx=x/n;u.qy=y/n;u.qz=z/n;
    }
    void Flee(Unit u,Level l){u.hunt=u.open=false;u.locked=false;u.stage=Stage.Evade;u.since=u.age;Wish(u,l,true);u.wayAt=0;}
    void Chase(Unit u,Level l,double d,double haste){
        var b=u.kin;bool leaps=b.way=="leap",low=Math.Abs(u.on.ny)>.7&&u.on.place!=Place.Ceiling;
        if(u.age-u.huntAt>Ticks(9)){Yield(u);u.hunt=false;u.since=0;Wish(u,l,false);return;}
        if((leaps?Far(u)<b.strike+.4&&d>.6:low&&(b.way!="charge"||d>1.0)&&d<b.strike+(b.chain?0:u.size*.4))&&!Blocked(u)&&!Veiled(u.x,u.y,u.z,u.on)){Menace(u);return;}
        // At the feet and still no way to attack: it goes off instead of standing where nobody can aim at it.
        if(low&&d<(b.way=="charge"?1.0:.6)){Flee(u,l);return;}
        if(!low){
            // Down to the floor first.
            if(u.to==null||u.to.place!=Place.Floor){foreach(Surface s in walls)if(s.place==Place.Floor&&(u.to==null||!s.guess)){u.to=s;u.gx=u.x+u.ux*.3;u.gy=s.y;u.gz=u.z+u.uz*.3;}}
            if(u.to==null||u.stuck>Ticks(1)){Drop(u,u.ux*.5,0,u.uz*.5);return;}
        }else{
            u.to=null;u.gx=px;u.gy=u.y;u.gz=pz;
            if(u.stuck>Ticks(2)){u.hunt=false;u.since=0;Wish(u,l,false);return;}
        }
        Guide(u);Tread(u,b.speed*haste*(d<b.strike+.5?.75:1),b.turn);
    }
    void Menace(Unit u){
        u.hunt=false;u.stage=Stage.Warn;Called(u);u.hurt=0;u.locked=u.open=false;u.stuck=0;u.style=0;u.stage2++;
        if(u.breed==Scorpion)u.style=u.stage2%2;                                       // claws, then the sting
        if(u.breed==Spider&&Far(u)>1.1&&u.stage2%3==0)u.style=2;                        // a web instead of a jump
    }
    // It stands still, turns to the player and shows what comes. The time is never shorter than a person needs.
    void Threaten(Unit u,Level l,double d){
        var b=u.kin;Face(u);Tread(u,0,b.turn*1.4);double t=(u.age-u.since)/120.0,wait=Warning(u);
        if(u.style==3){                                                                 // she calls her brood
            u.open=true;if(t<1.6)return;Summon(u,Spider,2+(u.hp*3<u.full?1:0));Foul(u,u.x,u.y-.05,u.z);Rest(u);return;
        }
        u.open=b.armour<1&&t>wait*.35;
        if(t<wait)return;
        // It does not strike at somebody who has not seen it: it holds its threat, the arrow and its voice call the eye. Then it goes elsewhere.
        if(!JustSeen(u)){if(t>wait+1.6){Yield(u);u.stage=Stage.Retreat;u.since=u.age-Ticks(b.attack.rest*.7);u.locked=u.open=false;u.creep=0;}return;}
        if(Blocked(u)||d>b.strike+1.3){Rest(u);u.since=u.age-Ticks(b.attack.rest*.6);return;}
        u.stage=Stage.Attack;u.since=u.age;u.locked=true;u.lx=px;u.ly=py-.12;u.lz=pz;
        if(u.style==2){Throw(u,true);Rest(u);return;}
        if(b.way=="leap"){
            double x=px-u.x,y=py-.05-u.y,z=pz-u.z,far=Math.Max(.2,Math.Sqrt(x*x+y*y+z*z)),time=Math.Max(.42,far/b.attack.speed);
            Drop(u,x/time,y/time+.5*Pull*time,z/time);u.x+=u.ux*.02;u.y+=u.uy*.02;u.z+=u.uz*.02;leaps++;
        }
    }
    void Rest(Unit u){u.stage=Stage.Retreat;u.since=u.age;u.locked=u.hunt=false;u.creep=0;u.open=u.kin.armour<1;u.next=tick+Ticks(Pick(4.5,6.5)*(u.hp*3<u.full?.7:1));}
    // The body of the player from the floor to the eyes stands in the way.
    bool Meets(Unit u,double x,double z,double r){double y=py-u.y;return Flat(x-px,z-pz)<r&&y>-.5&&y<2.1;}
    void Strike(Unit u,Level l,double d){
        var b=u.kin;double t=(u.age-u.since)/120.0,r=b.attack.range;
        if(b.way=="strike"||b.way=="claw"){
            // The head, the claws or the sting go out and come back; the body stays.
            double quick=b.way=="strike"?.15:.20;Tread(u,b.way=="claw"&&u.style==0&&t<quick&&d>.45?b.attack.speed:0,b.turn*.3);
            u.stab=t<quick?t/quick:Math.Max(0,1-(t-quick)/.45);
            if(t>=quick&&u.locked){
                // Who has moved aside since it began is not there any more.
                u.locked=false;double miss=Flat(px-u.lx,pz-u.lz);
                if(miss<r&&d<b.strike+r+u.size*.3){Bite(l,u);if(done)return;}else missed++;
            }
            if(t>quick+.45)Rest(u);
            return;
        }
        // Over the ground in a straight line: a step aside or a shot saves the player.
        double nx=u.x+u.hx*u.size*(b.chain?0:b.half),nz=u.z+u.hz*u.size*(b.chain?0:b.half);
        if(Meets(u,nx,nz,r)){u.stab=1;Bite(l,u);if(!done){u.stab=0;Rest(u);}return;}
        bool charge=b.way=="charge",free=Tread(u,b.attack.speed,charge?.35:.9);if(u.creep<b.attack.speed*.9)u.creep=Math.Min(b.attack.speed,u.creep+14*Step120);
        bool past=(px-u.x)*u.hx+(pz-u.z)*u.hz<-.15;
        if(!free&&t>.12){
            missed++;Rest(u);if(charge){u.stunned=true;u.flinch=24;stuns++;}
        }else if(past&&!charge||t>(charge?1.9:1.1)){missed++;Rest(u);}
    }
    // In the air after a jump or a fall.
    void Soar(Unit u,Level l){
        double ox=u.x,oy=u.y,oz=u.z,r=u.kin.rise*u.size,half=u.size*.4;int since=u.age-u.shiftAt;
        u.vy-=Pull*Step120;u.x+=u.vx*Step120;u.y+=u.vy*Step120;u.z+=u.vz*Step120;
        double flat=Flat(u.vx,u.vz);if(flat>.2){double c=1-Math.Exp(-8*Step120);u.hx+=(u.vx/flat-u.hx)*c;u.hz+=(u.vz/flat-u.hz)*c;u.hy+=(u.vy*.25/flat-u.hy)*c;}
        if(u.stage==Stage.Attack&&u.locked){
            double d=Far(u);
            if(d<u.kin.attack.range+half){u.locked=false;Bite(l,u);if(done)return;u.vx*=-.35;u.vz*=-.35;u.vy=Math.Min(u.vy,.2);}
            else if(since>Ticks(.3)&&(u.x-px)*u.vx+(u.y-py)*u.vy+(u.z-pz)*u.vz>0){missed++;u.locked=false;}
        }
        // Never inside the head of the player.
        double hx=u.x-px,hy=u.y-py,hz=u.z-pz,h=Math.Sqrt(hx*hx+hy*hy+hz*hz),gap=.20+half;if(h<gap&&h>.001){double k=gap/h;u.x=px+hx*k;u.y=py+hy*k;u.z=pz+hz*k;}
        if(since<6)return;
        foreach(Surface s in walls){
            if(s.patch)continue;double a=s.Side(ox,oy,oz),b=s.Side(u.x,u.y,u.z),sign=a>=0?1:-1;if(b*sign>r||b*sign>=a*sign||a*sign>r+.4&&a*b>0||Math.Abs(b)>.5||!s.Covers(u.x,u.y,u.z,.05))continue;
            // On its open side it lands, from below or behind it only strikes against it.
            double kx0,ky0,kz0;Out(s,out kx0,out ky0,out kz0);bool face=(kx0*s.nx+ky0*s.ny+kz0*s.nz)*sign>0;
            if(face&&Stands(u.kin,s)&&(s.place!=Place.Ceiling||u.to==s)&&(s.Holds(u.x,u.y,u.z)||s.place==Place.Floor)){
                double kx=u.hx,ky=u.hy,kz=u.hz;Settle(u,s,u.x-s.nx*b,u.y-s.ny*b,u.z-s.nz*b);Along(u,kx,ky,kz);Landed(u,l);return;
            }
            double v=(u.vx*s.nx+u.vy*s.ny+u.vz*s.nz)*sign;if(v<0){v*=1.3*sign;u.vx-=s.nx*v;u.vy-=s.ny*v;u.vz-=s.nz*v;}double back=(r-b*sign)*sign;u.x+=s.nx*back;u.y+=s.ny*back;u.z+=s.nz*back;
        }
        if(probe!=null){
            double x=u.x-ox,y=u.y-oy,z=u.z-oz,d=Math.Sqrt(x*x+y*y+z*z);
            if(d>1e-6&&probe(ox,oy,oz,x/d,y/d,z/d,d+r*.6,0,other)>=0){double v=u.vx*other[0]+u.vy*other[1]+u.vz*other[2];if(v<0){u.vx-=other[0]*v*1.3;u.vy-=other[1]*v*1.3;u.vz-=other[2]*v*1.3;}u.x=ox;u.y=oy;u.z=oz;}
        }
        if(since<Ticks(2.6)&&u.y>py-2.6)return;
        // Nothing has caught it: the floor of the room does.
        Surface low=null;foreach(Surface s in walls)if(s.place==Place.Floor&&(low==null||!s.guess))low=s;
        if(low==null){Plainly(u);u.air=Unit.Feet;Enter(u,l);u.stage=Stage.Patrol;return;}
        double w=low.Side(u.x,u.y,u.z);Settle(u,low,u.x-low.nx*w,u.y-low.ny*w,u.z-low.nz*w);Along(u,u.hx,0,u.hz);Landed(u,l);
    }
    void Landed(Unit u,Level l){
        u.to=null;u.shiftAt=u.age;u.wayAt=0;u.stuck=0;if(u.trail!=null)u.trail.Lay(u.size*1.02,u.x,u.y,u.z,u.hx,u.hy,u.hz,u.ux,u.uy,u.uz);
        if(u.stage==Stage.Attack)Rest(u);else if(u.stage==Stage.Patrol){u.since=0;if(!u.hunt)Wish(u,l,false);}
    }
    // A spider lets itself down on a thread to the height of the eyes, waits and goes up again.
    void Spool(Unit u){u.air=Unit.Thread;u.anchor=u.on.y;u.shiftAt=u.age;u.creep=0;u.goalAt=u.age+Ticks(Pick(4,7));threads++;}
    void Hang(Unit u,Level l){
        double t=(u.age-u.shiftAt)/120.0,low=py+.12,want=u.age>u.goalAt?u.anchor-u.kin.rise*u.size:Math.Min(u.anchor-.2,low);
        double v=Math.Max(-.5,Math.Min(.4,(want-u.y)*2));u.vx=u.vz=0;u.vy=v;u.y+=v*Step120;
        double x=px-u.x,z=pz-u.z,n=Math.Max(.05,Flat(x,z));u.ux=0;u.uy=1;u.uz=0;u.hx+=(x/n-u.hx)*.02;u.hz+=(z/n-u.hz)*.02;u.hy+=(0-u.hy)*.02;
        if(u.stage==Stage.Warn){Threaten(u,l,Beside(u));return;}
        if(Frightened(u)||u.hurt>0){u.hurt=0;Drop(u,-x/n*.6,.3,-z/n*.6);return;}
        if(u.hunt&&t>1){if(Far(u)<u.kin.strike+.5&&!Blocked(u))Menace(u);else{u.hunt=false;Drop(u,x/n*.8,.4,z/n*.8);}return;}
        if(u.age>u.goalAt&&Math.Abs(want-u.y)<.03){Settle(u,u.on,u.x,u.on.y,u.z);Along(u,x,0,z);u.since=0;Wish(u,l,false);}
    }
    // ---------- the mother of the spiders ----------
    // First she stalks and jumps, then she calls her brood, and with little health she is quick and rests less.
    void Rally(Unit u,Level l){
        if(tick<u.next||u.hunt||Alive(u.breed)==0)return;
        double d=Beside(u);bool weak=u.hp*3<u.full*2;
        u.stage2++;
        if(weak&&u.stage2%3==1&&Brood()<3&&called<6){Menace(u);u.style=3;return;}
        if(u.stage2%2==0&&d<3.4&&!Blocked(u)){Menace(u);u.style=2;return;}
        u.hunt=true;u.huntAt=u.age;
    }
    public int Brood(){int n=0;foreach(Unit u in units)if(u.called)n++;return n;}
    protected virtual void Summon(Unit u,int breed,int many){}
    protected virtual void Throw(Unit u,bool web){}
    // A small helper of a boss at its feet. Six in one fight at the most.
    protected Unit Helper(Unit u,int breed,Level l){
        var o=new Unit(0,rules);Become(o,breed);o.called=true;o.size*=.6;o.hp=o.full=Math.Max(1,o.full/2);
        if(!Emerge(o,l))return null;
        if(u.on!=null&&u.Crawls&&Math.Abs(u.on.ny)>.7){double a=Pick(0,2*Math.PI),r=u.size*.5,x=u.x+Math.Cos(a)*r,z=u.z+Math.Sin(a)*r;if(u.on.Holds(x,u.on.y,z)){Settle(o,u.on,x,u.on.y,z);Along(o,x-u.x,0,z-u.z);if(o.trail!=null)o.trail.Lay(o.size*1.02,o.x,o.y,o.z,o.hx,o.hy,o.hz,o.ux,o.uy,o.uz);}}
        called++;return o;
    }
    // ---------- a hit ----------
    // Enough damage breaks an attack; a small one runs away, a big one goes on.
    void Reel(Unit u,int harm){
        u.hurt+=harm;bool acts=u.stage==Stage.Warn||u.stage==Stage.Attack&&u.air==Unit.Feet&&!(u.kin.fly&&u.locked);
        if(acts){if(u.hurt>=u.full*u.kin.stagger){broken++;u.hurt=0;if(u.kin.fly&&!u.Chief)Leave(u,Now);else{if(u.air==Unit.Thread)Drop(u,0,.2,0);Rest(u);}}return;}
        if(u.stage!=Stage.Patrol||u.Chief)return;
        if(u.kin.fly)Dart(u,Now,true);else if(u.air==Unit.Feet&&u.kin.danger<4)Flee(u,Now);
    }
    // What an attack leaves for a moment. Nothing of it can end a game.
    void Ill(Unit u){
        if(u.breed==Scorpion&&u.style==1||u.breed==Snake)venomUntil=Math.Max(venomUntil,tick+Ticks(4)+1);
        if(u.breed==Moth){dustUntil=tick+Ticks(3.2);Foul(u,u.x,u.y,u.z);}
    }
    protected void Webbed(){webUntil=tick+Ticks(3.5);}
    protected void Ail(){
        if(tick<venomUntil&&(venomUntil-tick)%Rate==0&&hp>1)hp--;
        for(int i=blights.Count-1;i>=0;i--){
            var b=blights[i];if(++b.age>Ticks(Blight.Seconds)){blights.RemoveAt(i);continue;}
            if(b.age%30==0)foreach(Unit u in units)if(u.kind<4&&Flat(u.x-b.x,u.z-b.z)<Blight.Radius)u.rageUntil=tick+Ticks(1);
        }
    }
    // ---------- those with wings ----------
    // Their own part of a warning. Returns true while it leads the flight.
    bool Poise(Unit u,Level l,double far){
        double t=(u.age-u.since)/120.0;
        if(u.breed==Wasp&&u.style==0){
            // Around the player to the side; there it turns and shows the sting. The warning begins only then.
            if(t<.02)u.anchor=Math.Atan2(look[6],look[8])+(own.Next(2)==0?-1:1)*Pick(1.3,2.4);
            double a=Math.Atan2(u.x-px,u.z-pz),left=Math.Atan2(Math.Sin(u.anchor-a),Math.Cos(u.anchor-a));
            if(Math.Abs(left)<.3||t>1.8){u.style=1;u.since=u.age;u.blindSide=!Seen(u);return true;}
            double go=a+Math.Sign(left)*Math.Min(.6,Math.Abs(left)),x=px+Math.Sin(go)*1.5-u.x,y=py+.15+.12*Math.Sin(u.age*.09)-u.y,z=pz+Math.Cos(go)*1.5-u.z,n=Math.Max(.01,Math.Sqrt(x*x+y*y+z*z));
            u.wx=x/n*2.5;u.wy=y/n*2.5;u.wz=z/n*2.5;return true;
        }
        if(u.breed==Mosquito){u.wx+=.5*Math.Sin(u.age*.11+u.offset);u.wy+=.4*Math.Sin(u.age*.083);u.wz+=.5*Math.Cos(u.age*.097);}      // it trembles on the spot
        if(u.breed==Moth)u.wy=(py+.26-u.y)*2.2;                                         // up first, still in the picture, then down on the player
        return false;
    }
    // Where a winged one goes besides the usual ways.
    void Roam(Unit u,Level l){
        if(u.breed==Mosquito)u.gy=py+Pick(-.9,.7);
        if(u.breed==Wasp)foreach(Unit o in units)if(o.kind==5&&own.NextDouble()<.5){double a=Pick(0,2*Math.PI);u.gx=o.x+Math.Cos(a)*.5;u.gy=o.y+Pick(-.1,.4);u.gz=o.z+Math.Sin(a)*.5;break;}
        if(u.breed==Moth){u.gy=py+Pick(-.1,.8);if(tick-flash<Ticks(2.5)){u.gx=px+look[6]*1.3+Pick(-.4,.4);u.gz=pz+look[8]*1.3+Pick(-.4,.4);u.gy=py+look[7]*1.3+Pick(0,.4);}}
        Inside(u);
    }
    int flash=-9999;
    public void Flash(){flash=tick;}        // the fire of a barrel: a moth comes to the light
    // ---------- the parasite ----------
    double drift;
    protected void Drift(Unit u,Level l){
        var b=u.kin;u.age++;if(u.flinch>0)u.flinch--;double d=Far(u),t=(u.age-u.since)/120.0,push=6;int phase=u.hp*3<=u.full?2:u.hp*3<=u.full*2?1:0;
        if(u.stage==Stage.Spawn){if(u.age>=Ticks(1))u.stage=Stage.Patrol;u.next=Math.Max(u.next,tick+Ticks(3));}
        else if(u.stage==Stage.Patrol||u.stage==Stage.Evade){
            u.stage=Stage.Patrol;u.open=false;u.stab=Ease(u.stab,0,2);drift+=(.35+.12*phase)*Step120;
            double far=(Swings?1.45:1.9)+.25*Math.Sin(u.age*.006),x=px+Math.Sin(drift)*far,y=py+.05+.22*Math.Sin(u.age*.011),z=pz+Math.Cos(drift)*far;u.gx=x;u.gy=y;u.gz=z;Inside(u);
            x=u.gx-u.x;y=u.gy-u.y;z=u.gz-u.z;double n=Math.Max(.01,Math.Sqrt(x*x+y*y+z*z)),v=b.speed*(1+.2*phase)*Math.Min(1,n/.4);u.wx=x/n*v;u.wy=y/n*v;u.wz=z/n*v;
            if(tick>=u.next&&!Blocked(u)){u.stage=Stage.Warn;Called(u);u.hurt=0;int k=u.stage2++%4;u.style=k==1&&phase>0?1:k==3?2:0;}
        }else if(u.stage==Stage.Warn){
            // The shell gets clear and the core is seen: this is the time to shoot.
            if(Tired(u)){Yield(u);Calm(u);Move(u,push,u.size*.5);return;}
            if(Come(u,1.3,1.9)){Move(u,14,u.size*.5);return;}
            u.open=true;double want=u.style==0?.95:Swings?1.2:1.9,      // the swatter must have its chance as well
                k=(want-d)*1.1/Math.Max(.05,d);u.wx=(u.x-px)*k;u.wy=(py-u.y)*.9;u.wz=(u.z-pz)*k;u.lift=Ease(u.lift,1,1.5);
            if(t<Warning(u)*(u.style==0?1:1.4)||u.style==0&&d>1.25&&t<3)return_(u,push);
            else{
                if(u.style==1){foreach(Unit o in units)if(o!=u&&o.kind<4)o.rageUntil=tick+Ticks(7);pulses++;Summon(u,Worm,1+phase/2);Foul(u,u.x,u.y,u.z);Calm(u);}
                else if(u.style==2){Seed(u);Calm(u);}
                else if(d>1.45||Blocked(u)||!JustSeen(u))Calm(u);
                else{u.stage=Stage.Attack;u.since=u.age;u.locked=true;u.lx=px;u.ly=py;u.lz=pz;}
                Move(u,push,u.size*.5);
            }
            return;
        }else if(u.stage==Stage.Attack){
            u.wx=u.wy=u.wz=0;u.stab=t<.22?t/.22:Math.Max(0,1-(t-.22)/.5);
            if(t>=.22&&u.locked){u.locked=false;double x=px-u.lx,y=py-u.ly,z=pz-u.lz;if(d<b.attack.range+u.size*.5&&Math.Sqrt(x*x+y*y+z*z)<.30){Bite(l,u);if(done)return;}else missed++;}
            if(t>.7)Calm(u);
        }else{u.wx=u.wy=u.wz=0;u.open=true;if(t>b.attack.rest*(1-.2*phase)){u.stage=Stage.Patrol;u.open=false;drift=Math.Atan2(u.x-px,u.z-pz);}}
        if(u.stage!=Stage.Warn)u.lift=Ease(u.lift,0,1);
        Move(u,push,u.size*.5);
    }
    void return_(Unit u,double push){Move(u,push,u.size*.5);}
    void Calm(Unit u){u.stage=Stage.Retreat;u.since=u.age;u.locked=false;u.next=tick+Ticks(Pick(4.2,6.2)*(u.hp*3<u.full?.75:1));}
    public int pulses;
    void Seed(Unit u){
        foreach(Surface s in walls){
            if(s.place!=Place.Floor||!Firm(s)||blights.Count>=2)continue;
            for(int i=0;i<12;i++){double a=Pick(0,2*Math.PI),r=Pick(1.2,2.2),x=px+Math.Sin(a)*r,z=pz+Math.Cos(a)*r;if(!s.Holds(x,s.y,z,.2))continue;blights.Add(new Blight{x=x,y=s.y,z=z});Foul(u,x,s.y,z);return;}
        }
    }
    // How much of a shot goes through the shell.
    protected int Pierce(int power,Unit u){return u.breed==0||u.kin.armour>=1||u.kin.armour<=0||u.open?power:Math.Max(1,(int)Math.Round(power*u.kin.armour));}
}
}
