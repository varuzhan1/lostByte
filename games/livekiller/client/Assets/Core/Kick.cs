using System;
using System.Collections.Generic;

namespace Rift {
// The real foot of the player. Three steps, each of them works without a phone and is checked by tests/KickTest.cs:
// Sole finds the toes in a small mask of the picture, Stride decides whether they have made one light deliberate move, Match.Kick says what it has met.
public class Sight {
    public double time;                          // of the picture, seconds
    public double x,y,z,lx,ly,lz,rx,ry,rz;       // the eye of the phone in the room, where it looks and its right side
    public int feet;                             // how many toes are seen, two at most
    public readonly double[] toe=new double[6];
    public double sure;                          // 0 to 1
}
// The toes in a mask of the player's own legs. Nobody else is looked at: a part of the mask that does not come from the lower edge of the picture is left out.
public class Sole {
    public const int W=128,H=96;
    const int Bins=70;const double Bin=.02,Low=.03,Wide=1.2;
    readonly byte[] state=new byte[W*H];readonly int[] stack=new int[W*H];
    readonly double[] top=new double[Bins],soft=new double[Bins];readonly int[] many=new int[Bins];readonly bool[] cut=new bool[Bins];
    readonly double[] px=new double[W*H],pz=new double[W*H];
    int lower=1;
    // mask: 0..255; depth: metres along the view or null; fx fy cx cy for the size of the mask; at, right, up, back: the camera in the room.
    public int Find(byte[] mask,float[] depth,double fx,double fy,double cx,double cy,double[] at,double[] right,double[] up,double[] back,double floor,Sight to){
        to.feet=0;to.sure=0;to.x=at[0];to.y=at[1];to.z=at[2];to.lx=-back[0];to.ly=-back[1];to.lz=-back[2];to.rx=right[0];to.ry=right[1];to.rz=right[2];
        // The picture of the sensor does not turn with the screen. Its lower side is the side of the player.
        if(Math.Abs(up[1])>.12)lower=up[1]>0?1:-1;
        double ax=up[0]*lower,az=up[2]*lower,n=Math.Sqrt(ax*ax+az*az);if(n<.2||back[1]<.2)return 0;ax/=n;az/=n;
        for(int v=0;v<H;v++)for(int u=0;u<W;u++){
            int i=v*W+u;state[i]=0;double a=(u+.5-cx)/fx,b=-(v+.5-cy)/fy;
            double dx=right[0]*a+up[0]*b-back[0],dy=right[1]*a+up[1]*b-back[1],dz=right[2]*a+up[2]*b-back[2];
            double d=depth==null?0:depth[i];bool known=d>.15&&d<4;bool leg=mask[i]>=128;
            if(!known){if(dy>-.15)continue;d=(floor+Low-at[1])/dy;if(d<=0)continue;}
            double x=at[0]+dx*d-at[0],h=at[1]+dy*d-floor,z=dz*d;if(x*x+z*z>Wide*Wide)continue;
            px[i]=x;pz[i]=z;
            // 1: a leg somewhere above the floor, 2: a foot, 3: something low beside the mask, a dark shoe is often missing in it.
            state[i]=leg?(byte)(!known||h<.20&&h>-.08?2:1):known&&h>.025&&h<.16?(byte)3:(byte)0;
        }
        for(int i=0;i<Bins;i++){top[i]=-9;many[i]=0;}
        int seen=0;long light=0;
        for(int s=0;s<W*H;s++){
            if(state[s]!=1&&state[s]!=2)continue;
            // One connected part. It counts when it reaches the side of the player.
            int size=0,end=0;bool own=false;stack[end++]=s;state[s]|=16;
            while(size<end){
                int i=stack[size++],u=i%W,v=i/W;bool body=(state[i]&15)!=3;if(body&&(lower>0?v>=H-6:v<6))own=true;
                for(int k=0;k<4;k++){
                    int q=k==0?u-1:k==1?u+1:u,w=k==2?v-1:k==3?v+1:v;if(q<0||w<0||q>=W||w>=H)continue;int j=w*W+q;
                    if(state[j]==0||state[j]>=16)continue;
                    if((state[j]&15)==3){int far=(state[i]>>5)+1;if(!body&&far>6)continue;state[j]=(byte)(3|16|(body?1:far)<<5);}else state[j]|=16;
                    stack[end++]=j;
                }
            }
            if(!own||end<40)continue;
            for(int k=0;k<end;k++){
                int i=stack[k];if((state[i]&15)==1)continue;
                double f=px[i]*ax+pz[i]*az,side=px[i]*az-pz[i]*ax;int b=(int)Math.Floor(side/Bin)+Bins/2;if(b<0||b>=Bins)continue;
                many[b]++;if(f>top[b]){top[b]=f;int u=i%W,v=i/W;cut[b]=u<1||u>=W-1||(lower>0?v<1:v>=H-1);}seen++;light+=(state[i]&15)==3?128:mask[i];
            }
        }
        if(seen<30)return 0;
        for(int i=0;i<Bins;i++){
            soft[i]=-9;if(many[i]<2)continue;double sum=top[i]*2;int c=2;
            for(int k=-1;k<2;k+=2)if(i+k>=0&&i+k<Bins&&many[i+k]>=2&&Math.Abs(top[i+k]-top[i])<.08){sum+=top[i+k];c++;}soft[i]=sum/c;
        }
        // Every foot is a hill of this line; between two of them lies a valley or a gap.
        int one=-1,two=-1;for(int i=0;i<Bins;i++)if(soft[i]>-9&&(one<0||soft[i]>soft[one]))one=i;
        if(one<0)return 0;
        for(int i=0;i<Bins;i++){
            if(soft[i]<=-9||Math.Abs(i-one)*Bin<.07||two>=0&&soft[i]<=soft[two]||soft[i]<soft[one]-.45)continue;
            double least=9;for(int k=Math.Min(i,one)+1;k<Math.Max(i,one);k++)least=Math.Min(least,soft[k]);
            if(least<soft[i]-.025)two=i;
        }
        // A toe on the edge of the picture is cut off: nobody knows how far it goes.
        if(!cut[one])Toe(one,ax,az,floor,at,to);if(two>=0&&!cut[two])Toe(two,ax,az,floor,at,to);
        to.sure=light/(255.0*seen);return to.feet;
    }
    void Toe(int peak,double ax,double az,double floor,double[] at,Sight to){
        double side=0,far=0;int n=0;
        for(int step=-1;step<2;step+=2)for(int i=step<0?peak:peak+1;i>=0&&i<Bins&&soft[i]>soft[peak]-.03&&Math.Abs(i-peak)<=4;i+=step){side+=(i-Bins/2+.5)*Bin;far+=soft[i];n++;}
        side/=n;far/=n;int k=to.feet++*3;to.toe[k]=at[0]+ax*far+az*side;to.toe[k+1]=floor+Low;to.toe[k+2]=at[2]+az*far-ax*side;
    }
}
// One light move of a foot that has stood still, while the phone stays where it is. Everything else is refused and counted by its reason.
public class Stride {
    public enum No { Walk,Camera,Slow,Short,Jump,Long }
    public const double Calm=.20,Near=.035,Quick=.50,Least=.07,Most=.80,Longest=.80,Again=.45,Gap=.30,Turning=55,Moved=.35,Leap=.32,Settled=.30;
    const int Kept=24;
    class Foot {
        public bool on,moves,cold;public int count,first,steps;public double calmFrom,peak,far,turn,fx,fz,ex,ey,ez,done=-9;
        public readonly double[] t=new double[Kept],x=new double[Kept],y=new double[Kept],z=new double[Kept];
        public int At(int back){return (count-1-back)%Kept;}
        public void Put(double a,double b,double c,double d){int i=count++%Kept;t[i]=a;x[i]=b;y[i]=c;z[i]=d;}
        public void Clear(){on=moves=false;cold=true;count=0;}
    }
    readonly Foot[] feet={new Foot(),new Foot()};
    double last=-9,lx,ly,lz,rx,ry,rz;double spentAt=-9,turnedAt=-9;readonly double[] eyes=new double[Kept*4];int looks;
    // The way of the accepted move, from the place where the foot stood to the farthest one: x y z for each point.
    public readonly double[] way=new double[Kept*3];public int points;
    // For the check on a phone.
    public int pictures,seen,moves,hits;public readonly int[] no=new int[6];public double best,sure;public No lastNo;
    public bool Ready {get;private set;}         // a foot stands still in the picture: a move would be accepted
    public void Clear(){foreach(Foot f in feet)f.Clear();looks=0;last=-9;Ready=false;}
    public void Forget(){Clear();pictures=seen=moves=hits=0;best=sure=0;Array.Clear(no,0,no.Length);}
    bool Refuse(Foot f,No why){no[(int)why]++;lastNo=why;f.moves=false;f.cold=true;f.calmFrom=last;return false;}
    // Every picture once. True: `way` holds one finished move.
    public bool Push(Sight s){
        if(s.time<=last)return false;
        double gap=s.time-last,turn=0;pictures++;
        if(gap>Gap){foreach(Foot f in feet)f.Clear();looks=0;}else {turn=Math.Max(Angle(s.lx*lx+s.ly*ly+s.lz*lz),Angle(s.rx*rx+s.ry*ry+s.rz*rz))/gap;if(turn>Turning)turnedAt=s.time;if(s.time-turnedAt<Settled)turn=Math.Max(turn,Turning+1);}
        int e=looks++%Kept*4;eyes[e]=s.time;eyes[e+1]=s.x;eyes[e+2]=s.y;eyes[e+3]=s.z;last=s.time;lx=s.lx;ly=s.ly;lz=s.lz;rx=s.rx;ry=s.ry;rz=s.rz;Ready=false;
        if(s.feet==0||s.sure<.5){foreach(Foot f in feet)if(f.on&&s.time-f.t[f.At(0)]>.15)f.Clear();return false;}
        seen++;sure+=(s.sure-sure)*.05;
        // Every toe goes to the nearest foot that is known.
        int a=0,b=1;
        if(s.feet==2){if(Cost(feet[0],s,0)+Cost(feet[1],s,1)>Cost(feet[0],s,1)+Cost(feet[1],s,0)){a=1;b=0;}}
        else if(Cost(feet[1],s,0)<Cost(feet[0],s,0)){a=-1;b=0;}else b=-1;
        bool done=false;for(int i=0;i<2;i++){int k=i==0?a:b;if(k<0){if(feet[i].on&&s.time-feet[i].t[feet[i].At(0)]>.15)feet[i].Clear();continue;}done|=Go(feet[i],s,k*3,turn,done);}
        return done;
    }
    // Looking down at the feet a turn of the player hardly moves the view, but it does move the sides of the phone.
    static double Angle(double c){return Math.Acos(Math.Max(-1,Math.Min(1,c)))*180/Math.PI;}
    static double Cost(Foot f,Sight s,int k){if(!f.on)return .25;int i=f.At(0);double x=s.toe[k*3]-f.x[i],z=s.toe[k*3+2]-f.z[i];return Math.Min(.6,Math.Sqrt(x*x+z*z));}
    // Metres that the phone has gone in the last moment, also before the move of the foot began.
    double Gone(Sight s){
        double most=0;for(int i=1;i<looks&&i<Kept;i++){int e=(looks-1-i)%Kept*4;if(s.time-eyes[e]>.45)break;double x=s.x-eyes[e+1],y=s.y-eyes[e+2],z=s.z-eyes[e+3];most=Math.Max(most,Math.Sqrt(x*x+y*y+z*z));}
        return most;
    }
    bool Go(Foot f,Sight s,int k,double turn,bool taken){
        double x=s.toe[k],y=s.toe[k+1],z=s.toe[k+2];
        if(f.on){
            int l=f.At(0);double sx=x-f.x[l],sz=z-f.z[l];
            // The other foot or a wrong picture: nobody moves like this.
            if(Math.Sqrt(sx*sx+sz*sz)>Leap){bool was=f.moves;f.Clear();if(was)Refuse(f,No.Jump);}
        }
        if(!f.on){f.on=true;f.moves=false;f.cold=true;f.count=0;f.calmFrom=s.time;f.Put(s.time,x,y,z);return false;}
        f.Put(s.time,x,y,z);
        if(!f.moves){
            // Still: everything of the last moment lies in one small place.
            int n=0;double mx=0,mz=0;for(;n<f.count-1&&n<Kept-1&&s.time-f.t[f.At(n+1)]<=Calm+.1;n++){mx+=f.x[f.At(n+1)];mz+=f.z[f.At(n+1)];}
            if(n==0)return false;mx/=n;mz/=n;double off=Math.Sqrt((x-mx)*(x-mx)+(z-mz)*(z-mz));
            if(off<Near){
                if(s.time-f.calmFrom>=Calm&&s.time-spentAt>=Again)f.cold=false;Ready|=!f.cold&&turn<Turning;
                f.fx=mx;f.fz=mz;f.ex=s.x;f.ey=s.y;f.ez=s.z;f.first=f.count-1;return false;
            }
            f.calmFrom=s.time;if(f.cold)return false;
            f.moves=true;f.steps=0;f.peak=f.far=0;f.turn=0;
        }
        int now=f.At(0),before=f.At(1);double dt=Math.Max(.001,f.t[now]-f.t[before]),qx=x-f.x[before],qz=z-f.z[before],step=Math.Sqrt(qx*qx+qz*qz),speed=step/dt;
        double gx=x-f.fx,gz=z-f.fz,far=Math.Sqrt(gx*gx+gz*gz),since=s.time-f.t[f.first%Kept];
        double ox=s.x-f.ex,oy=s.y-f.ey,oz=s.z-f.ez,eye=Math.Sqrt(ox*ox+oy*oy+oz*oz);
        if(step>=.018)f.steps++;f.turn=Math.Max(f.turn,turn);bool on=far>f.far+.004;f.far=Math.Max(f.far,far);f.peak=Math.Max(f.peak,speed);
        if(since>Longest||f.count-f.first>=Kept)return Refuse(f,No.Long);
        if(f.far>Most)return Refuse(f,No.Walk);
        if(on&&speed>f.peak*.5)return false;                       // it still goes on
        // The end of the move. The whole of it is judged at once: one move is one answer.
        if(f.turn>Turning)return Refuse(f,No.Camera);
        if(eye>Math.Max(.045,f.far*Moved)||Gone(s)>.07)return Refuse(f,No.Walk);     // the body has gone with the foot
        if(f.steps<2)return Refuse(f,f.far<Least?No.Short:No.Jump);
        if(f.far<Least)return Refuse(f,No.Short);
        if(f.peak<Quick)return Refuse(f,No.Slow);
        f.moves=false;f.cold=true;f.calmFrom=s.time;if(taken)return false;
        foreach(Foot o in feet){o.moves=false;o.cold=true;o.calmFrom=s.time;}
        spentAt=s.time;moves++;best=Math.Max(best,f.peak);points=0;way[points++*3]=f.fx;way[1]=y;way[2]=f.fz;
        for(int i=f.first;i<f.count&&points<Kept;i++){int q=i%Kept;double wx=f.x[q]-f.fx,wz=f.z[q]-f.fz;if(points>1&&Math.Sqrt(wx*wx+wz*wz)<.01)continue;way[points*3]=f.x[q];way[points*3+1]=f.y[q];way[points*3+2]=f.z[q];points++;}
        return true;
    }
}
// What a foot has done to a creature.
public enum Effect { Crush,Stun,Break,Push,Boss }
public class Blowfoot { public Unit unit;public Effect effect;public int points;public bool dead;public double x,y,z,dx,dz; }
public partial class Unit {
    public double shove,shoveX,shoveZ;           // metres that it still slides after a kick, and where to
}
public partial class Trail { public void Shift(double x,double y,double z){for(int i=0;i<N;i++){p[i*6]+=x;p[i*6+1]+=y;p[i*6+2]+=z;}} }
public partial class Match {
    public const double Toe=.07;                 // metres around the toe that are the shoe
    public int feet,kicks;                       // kicks that the player still has; hits with the foot in this game
    public int bag;                              // medkits of the player, used after those of the mission
    public int owedFeet,owedKits;                // used and not yet taken from the save, see Progress.Charge
    public readonly List<Blowfoot> stomps=new List<Blowfoot>();
    public int Aid { get { return kits+bag; } }
    public bool CanKick { get { return campaign&&!done&&!Held&&feet>0; } }
    public void Bring(int medkits,int foot){bag=Fragile?0:Math.Max(0,medkits);feet=Math.Max(0,foot);}
    // Who a foot can reach at all: on its feet and on the floor. Those with wings, on a wall, on a thread or in a jump are out of reach.
    public bool Underfoot(Unit u){return u.Crawls&&u.air==Unit.Feet&&u.stage!=Stage.Spawn&&u.stage!=Stage.Down&&u.on!=null&&u.on.place==Place.Floor;}
    // One finished move of the foot, n points of x y z. It meets one creature at most and costs a kick only then.
    public Blowfoot Kick(double[] way,int n){
        if(!CanKick||n<2)return null;
        Unit met=null;double first=1e9,hx=0,hz=0,hy=0,gone=0;
        for(int i=0;i<n-1;i++){
            double ax=way[i*3],ay=way[i*3+1],az=way[i*3+2],dx=way[i*3+3]-ax,dz=way[i*3+5]-az,length=Math.Sqrt(dx*dx+dz*dz);
            foreach(Unit u in units){
                if(!Underfoot(u))continue;double r;int m=u.Shape(shape,out r);
                for(int k=0;k<m;k++){
                    double x=shape[k*3],y=shape[k*3+1],z=shape[k*3+2];if(ay<y-.25||ay>y+r+.16)continue;
                    double t=length<1e-6?0:Math.Max(0,Math.Min(1,((x-ax)*dx+(z-az)*dz)/(length*length))),cx=ax+dx*t,cz=az+dz*t,gap=Flat(x-cx,z-cz);
                    double order=gone+length*t+gap*.5;if(gap>Math.Min(r,.14)+Toe||order>=first)continue;
                    // A real thing between the shoe and the creature: a leg of a chair, a box, a wall.
                    if(gap>.03){double qx=(x-cx)/gap,qz=(z-cz)/gap;if(Shut(cx-qx*.1,Math.Max(y,ay),cz-qz*.1,qx,0,qz,gap+.1))continue;}
                    first=order;met=u;hx=x;hy=y;hz=z;
                }
            }
            gone+=length;
        }
        if(met==null)return null;
        double wx=way[(n-1)*3]-way[0],wz=way[(n-1)*3+2]-way[2],w=Flat(wx,wz);if(w<.01){wx=met.x-px;wz=met.z-pz;w=Math.Max(.01,Flat(wx,wz));}wx/=w;wz/=w;
        feet--;owedFeet++;kicks++;
        var b=new Blowfoot{unit=met,x=hx,y=hy,z=hz,dx=wx,dz=wz};bool acts=met.stage==Stage.Warn||met.stage==Stage.Attack;points=0;
        if(met.Chief){b.effect=Effect.Boss;Stamp(met,Math.Max(1,met.full/50));}
        else if(met.breed==Worm||met.breed==Roach){b.effect=Effect.Crush;met.vx=wx*3;met.vy=0;met.vz=wz*3;Stamp(met,met.hp);}
        else if(met.breed==Spider||met.breed==Centipede){
            b.effect=Effect.Stun;Stamp(met,Math.Max(1,met.full*2/5));
            if(met.stage!=Stage.Down){if(acts)broken++;Rest(met);met.stunned=true;Shove(met,wx,wz,.12);}
        }else if(met.breed==Snake){
            b.effect=Effect.Break;Stamp(met,0);if(acts){broken++;met.hurt=0;Rest(met);}met.hunt=false;Shove(met,wx,wz,.40);
        }else{b.effect=Effect.Push;Stamp(met,0);Shove(met,wx,wz,.18);}
        b.points=points;b.dead=met.stage==Stage.Down;stomps.Add(b);return b;
    }
    bool stamping;
    void Stamp(Unit u,int harm){stamping=true;Land(u,harm);stamping=false;}
    // It slides only as far as the whole of it finds room.
    void Shove(Unit u,double x,double z,double far){
        double r;int n=u.Shape(shape,out r);r=Math.Min(r,.12);
        for(int k=0;k<n;k++)while(far>.01&&Shut(shape[k*3]-x*.06,shape[k*3+1]+.01,shape[k*3+2]-z*.06,x,0,z,far+r+.06))far-=.02;
        u.shove=Math.Max(0,far);u.shoveX=x;u.shoveZ=z;
    }
    void Slip(Unit u){
        double go=Math.Min(u.shove,(u.shove*9+.25)*Step120),r=u.size*(u.kin.chain?u.kin.thick:Math.Max(u.kin.half,u.kin.thick)*.6);
        if(Path(u,u.shoveX,0,u.shoveZ,go+r)<go+r*.98){u.shove=0;return;}
        u.x+=u.shoveX*go;u.z+=u.shoveZ*go;u.gx=u.x;u.gz=u.z;u.shove-=go;if(u.shove<.002)u.shove=0;
        if(u.trail!=null)u.trail.Shift(u.shoveX*go,0,u.shoveZ*go);
    }
}
}
