using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Rift;

// The kick with the real foot: a drawn leg before a drawn camera, moves that count and moves that do not, what a creature does, and what it costs.
static class KickTest {
 static int checks;static void Check(bool ok,string s){System.Threading.Interlocked.Increment(ref checks);if(!ok)throw new Exception(s);}
 static readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=100000000};
 static string root="client/Assets/Resources/";
 static T Read<T>(string f){return js.Deserialize<T>(File.ReadAllText(root+f));}
 // ---------- a leg in a picture ----------
 class Scene {
    public double[] eye={0,1.45,0},toeL={-.11,0,.05},toeR={.11,0,.05};public double yaw,pitch=74;public bool upside,depth,dark;public double lift;public double[] body={0,-.12};
    public readonly byte[] mask=new byte[Sole.W*Sole.H];public readonly float[] far=new float[Sole.W*Sole.H];
    public double[] right,up,back;public const double F=98,CX=64,CY=48;
    static double[] V(double x,double y,double z){return new[]{x,y,z};}
    static double Dot(double[] a,double[] b){return a[0]*b[0]+a[1]*b[1]+a[2]*b[2];}
    static double Ball(double[] o,double[] d,double[] c,double a,double b,double l){      // an ellipsoid along z
        double ox=(o[0]-c[0])/a,oy=(o[1]-c[1])/b,oz=(o[2]-c[2])/l,dx=d[0]/a,dy=d[1]/b,dz=d[2]/l,A=dx*dx+dy*dy+dz*dz,B=ox*dx+oy*dy+oz*dz,C=ox*ox+oy*oy+oz*oz-1,D=B*B-A*C;if(D<0)return -1;double t=(-B-Math.Sqrt(D))/A;return t>0?t:-1;
    }
    public void Draw(Random random){
        double y=yaw*Math.PI/180,p=pitch*Math.PI/180;double[] look=V(Math.Sin(y)*Math.Cos(p),-Math.Sin(p),Math.Cos(y)*Math.Cos(p));up=V(Math.Sin(y)*Math.Sin(p),Math.Cos(p),Math.Cos(y)*Math.Sin(p));right=V(Math.Cos(y),0,-Math.Sin(y));back=V(-look[0],-look[1],-look[2]);
        if(upside)for(int i=0;i<3;i++){up[i]*=-1;right[i]*=-1;}
        var parts=new List<double[]>();
        foreach(var toe in new[]{toeL,toeR}){
            double h=toe[1];parts.Add(new[]{toe[0],h+.04,toe[2]-.14,.05,.045,.14,1});double hx=body[0]+(toe==toeL?-.09:.09);
            for(int i=0;i<=16;i++){double t=i/16.0;parts.Add(new[]{toe[0]+(hx-toe[0])*t,h+.08+(.9-h)*t,toe[2]-.22+(body[1]-toe[2]+.22)*t+.06*Math.Sin(t*Math.PI),.055+.03*t,.06,.055+.03*t,0});}
        }
        // Every part is asked only where it can be seen.
        var near=new List<int>[Sole.W*Sole.H/64];for(int i=0;i<near.Length;i++)near[i]=new List<int>();
        for(int k=0;k<parts.Count;k++){
            var q=parts[k];var o=V(q[0]-eye[0],q[1]-eye[1],q[2]-eye[2]);double w=-Dot(o,back),r=Math.Max(q[3],Math.Max(q[4],q[5]));int x0=0,x1=Sole.W/8-1,y0=0,y1=Sole.H/8-1;
            if(w>.35){double cu=CX+F*Dot(o,right)/w,cv=CY-F*Dot(o,up)/w,e=F*r/(w-r)*1.5+3;x0=Math.Max(0,(int)Math.Floor((cu-e)/8));x1=Math.Min(x1,(int)((cu+e)/8));y0=Math.Max(0,(int)Math.Floor((cv-e)/8));y1=Math.Min(y1,(int)((cv+e)/8));}
            for(int gy=y0;gy<=y1;gy++)for(int gx=x0;gx<=x1;gx++)near[gy*(Sole.W/8)+gx].Add(k);
        }
        for(int v=0;v<Sole.H;v++)for(int u=0;u<Sole.W;u++){
            double a=(u+.5-CX)/F,b=-(v+.5-CY)/F;var d=V(right[0]*a+up[0]*b-back[0],right[1]*a+up[1]*b-back[1],right[2]*a+up[2]*b-back[2]);
            double best=d[1]<0?-eye[1]/d[1]:99;bool leg=false,shoe=false;foreach(int k in near[v/8*(Sole.W/8)+u/8]){var q=parts[k];double t=Ball(eye,d,V(q[0],q[1],q[2]),q[3],q[4],q[5]);if(t>0&&t<best){best=t;leg=true;shoe=q[6]>0;}}
            int i=v*Sole.W+u;mask[i]=(byte)(leg&&!(dark&&shoe&&random.NextDouble()<.9)?random.Next(190,256):random.Next(0,50));far[i]=(float)(best*(1+.004*(random.NextDouble()-.5)));
        }
    }
    public int Find(Sole sole,Sight s){return sole.Find(mask,depth?far:null,F,F,CX,CY,eye,right,up,back,0,s);}
 }
 static double Off(Sight s,double[] toe){double best=9;for(int k=0;k<s.feet;k++)best=Math.Min(best,Math.Sqrt(Math.Pow(s.toe[k*3]-toe[0],2)+Math.Pow(s.toe[k*3+2]-toe[2],2)));return best;}
 static void Pictures(){
    var random=new Random(3);var sole=new Sole();var s=new Sight();double worst=0;
    foreach(bool deep in new[]{false,true})foreach(bool turned in new[]{false,true})foreach(double yaw in new[]{0,20.0,-20})foreach(double pitch in new[]{66.0,74,82})foreach(double ahead in new[]{.06,.16,.28}){
        if(pitch<70&&ahead<.1&&yaw!=0)continue;      // that foot is out of the picture
        var c=new Scene{depth=deep,upside=turned,yaw=yaw,pitch=pitch};c.toeR[2]=ahead;c.toeR[1]=ahead>.1?.03:0;c.Draw(random);int n=c.Find(sole,s);
        Check(n>0,"no foot "+deep+turned+yaw+" "+pitch+" "+ahead);double off=Off(s,c.toeR);worst=Math.Max(worst,off);Check(off<.06,"the toe is "+off.ToString("F3")+" away, "+deep+turned+yaw+" "+pitch+" "+ahead);if(ahead<.1&&yaw==0)Check(n==2&&Off(s,c.toeL)<.05,"two feet "+n);
    }
    // A dark shoe is missing in the mask, the depth gives it back.
    var dark=new Scene{dark=true,depth=true};dark.toeR[2]=.14;dark.Draw(random);Check(dark.Find(sole,s)>0&&Off(s,dark.toeR)<.07,"a dark shoe "+Off(s,dark.toeR));
    // Another person opposite: the legs come from the far side of the picture.
    var other=new Scene();other.Draw(random);for(int v=0;v<Sole.H;v++)for(int u=0;u<Sole.W;u++)other.mask[v*Sole.W+u]=(byte)(v<40&&u>50&&u<70?255:0);Check(other.Find(sole,s)==0,"somebody else's foot");
    // Looking ahead or an empty floor: nothing.
    var ahead2=new Scene{pitch=5};ahead2.Draw(random);Check(ahead2.Find(sole,s)==0,"a foot while looking ahead");Array.Clear(other.mask,0,other.mask.Length);Check(other.Find(sole,s)==0,"a foot in an empty mask");
    Console.WriteLine("  toes: the largest error "+(worst*100).ToString("F1")+" cm in a drawn picture");
 }
 // ---------- moves ----------
 static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
 // move: changes the scene for a moment of time. Returns how many moves were accepted.
 static int Play(Stride stride,int seed,double seconds,Action<Scene,double> move,bool deep=false,double rate=15){
    var random=new Random(seed);var sole=new Sole();int got=0;double shift=random.NextDouble();
    for(int i=0;i<seconds*rate;i++){
        double t=(i+.25*(random.NextDouble()-.5))/rate;var c=new Scene{depth=deep};move(c,t);
        // A hand is never quite still.
        c.eye[0]+=.006*Math.Sin(t*5+shift*9);c.eye[1]+=.005*Math.Sin(t*7+shift);c.eye[2]+=.006*Math.Cos(t*4+shift*5);c.yaw+=.8*Math.Sin(t*6+shift*3);c.pitch+=.7*Math.Sin(t*5.3+shift);
        c.Draw(random);var s=new Sight{time=t+100};c.Find(sole,s);if(stride.Push(s))got++;
    }
    return got;
 }
 static void Moves(){
    int good=0,all=0;
    foreach(bool d0 in new[]{false,true})System.Threading.Tasks.Parallel.For(0,24,seed=>{bool deep=d0;
        double far=.12+.012*(seed%12),time=.20+.02*(seed%7);
        var stride=new Stride();int n=Play(stride,seed,2.4,(c,t)=>{double k=t<1?0:t<1+time?Ease((t-1)/time):1-Ease((t-1-time-.05)/(time*1.4));c.toeR[2]+=far*k;c.toeR[0]-=(seed%3-1)*.06*k;c.toeR[1]=.04*k;},deep);
        Check(n<=1,"one move is counted "+n+" times");System.Threading.Interlocked.Increment(ref all);System.Threading.Interlocked.Add(ref good,n);
        if(n==1)Check(stride.points>1&&stride.way[(stride.points-1)*3+2]-stride.way[2]>.05,"the way of the move");
    });
    Check(good*100>=all*88,"light kicks: "+good+" of "+all);
    // Three moves, a pause between them: three answers.
    var three=new Stride();int many=Play(three,5,6,(c,t)=>{double q=t%1.8;c.toeR[2]+=q<1?0:q<1.25?.2*Ease((q-1)/.25):.2*(1-Ease((q-1.3)/.35));});Check(many==3,"three kicks: "+many);
    // What must never count.
    Action<string,Action<Scene,double>,double> never=(what,move,seconds)=>{
        foreach(bool d0 in new[]{false,true})System.Threading.Tasks.Parallel.For(0,12,seed=>{bool deep=d0;var s=new Stride();int n=Play(s,seed,seconds,move,deep);Check(n==0,what+" counts, seed "+seed+" "+deep+" x"+n+" peak "+s.best.ToString("F2"));});
    };
    never("a still foot",(c,t)=>{},4);
    foreach(double v in new[]{.35,.7,1.1}){
        double pace=v;never("walking at "+v,(c,t)=>{
            double way=Math.Max(0,t-.8)*pace,step=pace*.62;c.eye[2]+=way;c.body[1]+=way;c.eye[1]+=.015*Math.Sin(t*10);
            Func<double,double> foot=phase=>{double q=way/step*.5+phase,whole=Math.Floor(q),part=q-whole;return (whole+Ease((part-.55)/.45)-phase)*step*2;};
            c.toeL[2]+=t<.8?0:foot(0);c.toeR[2]+=t<.8?0:foot(.5)+step;},4);
    }
    never("a step forward",(c,t)=>{double k=Ease((t-1)/.5),b=Ease((t-1.0)/.6);c.toeR[2]+=.42*k;c.eye[2]+=.24*b;c.body[1]+=.24*b;},2.5);
    never("the phone turns",(c,t)=>{c.yaw+=34*Math.Sin(t*4);c.pitch+=5*Math.Sin(t*6);},4);
    never("the phone moves",(c,t)=>{c.eye[2]+=.16*Math.Sin(t*4);c.eye[0]+=.12*Math.Sin(t*5);},4);
    never("a slow foot",(c,t)=>{c.toeR[2]+=.22*Ease((t-1)/1.6);},3.5);
    never("turning on the spot",(c,t)=>{double a=Math.Max(0,t-.6)*1.2,s=Math.Sin(a),q=Math.Cos(a);foreach(var p in new[]{c.toeL,c.toeR}){double x=p[0],z=p[2];p[0]=x*q+z*s;p[2]=z*q-x*s;}c.yaw+=a*180/Math.PI;},1.8);
    // Two pictures with a hole between them, the same picture twice, an unsure one.
    var bare=new Stride();for(int i=0;i<30;i++){var s=new Sight{time=i*.07,ly=-1,rx=1,feet=1,sure=.9};s.toe[2]=i<15?0:.3;Check(!bare.Push(s),"a jump of the picture");Check(!bare.Push(s),"the same picture twice");}
    var blur=new Stride();for(int i=0;i<40;i++){var s=new Sight{time=i*.07,ly=-1,rx=1,feet=1,sure=.3};s.toe[2]=i%10*.05;Check(!blur.Push(s),"an unsure picture");}
    Console.WriteLine("  moves: "+good+" of "+all+" light kicks accepted, none of the false ones");
 }
 // ---------- creatures ----------
 static Balance n;static Story story;static Shop shop;static Life life;
 static readonly Surface floor=new Surface(Place.Floor,new[]{0,-1.45,0},new[]{3.0,0,0},new[]{0,0,3.0});
 static Mission Fight(int feet=3){
    var m=new Mission(story.quests.First(q=>q.id=="4-3"),Emitter.Arsenal(),n,null,3,n.grades[1],0);m.walls=new List<Surface>{floor};m.units.Clear();m.Bring(3,feet);return m;
 }
 static Unit Put(Match m,int breed,double x,double z,int kind=0){
    var u=new Unit(kind,n);m.Become(u,breed);u.stage=Stage.Patrol;u.age=100;u.since=0;u.on=floor;u.ux=0;u.uy=1;u.uz=0;u.hx=0;u.hy=0;u.hz=-1;u.x=x;u.y=-1.45+u.kin.rise*u.size;u.z=z;u.goalAt=9999;u.gx=x;u.gy=u.y;u.gz=z;
    if(u.kin.chain){u.trail=new Trail();u.trail.Lay(u.size*1.02,u.x,u.y,u.z,0,0,-1,0,1,0);}m.units.Add(u);return u;
 }
 static double[] Way(double x,double z,double to){return new[]{x,-1.42,z,x,-1.41,(z+to)/2,x,-1.42,to};}
 static void Creatures(){
    for(int breed=1;breed<=12;breed++){
        var m=Fight();var u=Put(m,breed,0,.6);int hp=u.hp;double z=u.z;var b=m.Kick(Way(0,.25,.52),3);
        if(u.kin.fly){Check(b==null&&m.feet==3&&u.hp==hp,"a flying one is kicked "+breed);continue;}
        Check(b!=null&&b.unit==u&&m.feet==2&&m.owedFeet==1&&m.kicks==1,"no contact with "+u.kin.id);
        if(breed==Match.Mother){Check(b.effect==Effect.Stun||b.effect==Effect.Push,"a brood mother that is no boss");continue;}
        if(breed==Match.Worm||breed==Match.Roach){Check(b.effect==Effect.Crush&&b.dead&&!m.units.Contains(u)&&m.kills==1&&b.points>0,"not destroyed "+breed);continue;}
        if(breed==Match.Spider||breed==Match.Centipede){Check(b.effect==Effect.Stun&&!b.dead&&u.hp==hp-hp*2/5&&u.stunned&&u.stage==Stage.Retreat,"no stun "+breed);int bites=m.bites;for(int i=0;i<120*2;i++)m.Update(1/120.0);Check(u.stunned&&m.bites==bites,"awake too soon "+breed);continue;}
        for(int i=0;i<90;i++)m.Update(1/120.0);
        Check(!b.dead&&u.hp==hp,"damage without a reason "+breed);if(breed==Match.Snake)Check(b.effect==Effect.Break,"the snake");else Check(b.effect==Effect.Push,"only pushed "+breed);
    }
    // How far: the snake farther than the beetle and the scorpion, all of them away from the player.
    var far=new double[13];foreach(int breed in new[]{Match.Snake,Match.Beetle,Match.Scorpion}){var m=Fight();var u=Put(m,breed,0,.6);double z=u.z;m.Kick(Way(0,.25,.52),3);double was=u.shove;Check(was>.1,"no push "+breed);for(int i=0;i<60&&u.shove>0;i++)m.Update(1/120.0);far[breed]=u.z-z;Check(u.shove==0&&far[breed]>.1&&far[breed]<.45,"pushed by "+far[breed]);}
    Check(far[Match.Snake]>far[Match.Beetle]+.1&&far[Match.Snake]>far[Match.Scorpion]+.1,"the snake goes farther");
    // The attack of a snake is broken, that of a beetle is not.
    {var m=Fight();var u=Put(m,Match.Snake,0,.6);u.stage=Stage.Warn;m.Kick(Way(0,.25,.52),3);Check(u.stage==Stage.Retreat&&m.broken==1,"the attack goes on");}
    {var m=Fight();var u=Put(m,Match.Beetle,0,.6);u.stage=Stage.Warn;m.Kick(Way(0,.25,.52),3);Check(u.stage==Stage.Warn,"a beetle is stopped");}
    // A boss hardly feels it.
    {var m=Fight();var u=Put(m,Match.Mother,0,.6,4);int hp=u.hp;u.stage=Stage.Warn;var b=m.Kick(Way(0,.25,.52),3);Check(b.effect==Effect.Boss&&hp-u.hp==u.full/50&&u.stage==Stage.Warn&&u.shove==0,"a boss "+(hp-u.hp));}
    // Misses cost nothing: beside it, above it, in a jump, on the wall, on a table, in the hatching.
    {var m=Fight();var u=Put(m,Match.Beetle,0,.6);Check(m.Kick(Way(.5,.25,.52),3)==null&&m.Kick(new[]{0,-1.0,.25,0,-1.0,.6},2)==null&&m.feet==3&&m.owedFeet==0,"a miss is paid");
     u.air=Unit.Leap;Check(m.Kick(Way(0,.25,.52),3)==null,"in the air");u.air=Unit.Feet;u.on=new Surface(Place.Table,new[]{0,-1.45,0},new[]{1.0,0,0},new[]{0,0,1.0});Check(m.Kick(Way(0,.25,.52),3)==null,"on a table");u.on=floor;u.stage=Stage.Spawn;Check(m.Kick(Way(0,.25,.52),3)==null,"not yet there");u.stage=Stage.Patrol;
     m.feet=0;Check(m.Kick(Way(0,.25,.52),3)==null&&m.owedFeet==0,"without a kick");m.feet=1;Check(m.Kick(Way(0,.25,.52),3)!=null&&m.feet==0&&!m.CanKick,"the last kick");}
    // One move meets one creature, the first on its way.
    {var m=Fight();var a=Put(m,Match.Roach,0,.45);var b=Put(m,Match.Roach,0,.75);var r=m.Kick(Way(0,.2,.75),3);Check(r.unit==a&&m.units.Contains(b)&&m.kicks==1&&m.stomps.Count==1,"two with one kick");}
    // A real thing between them: a thin board. And a push ends before a wall.
    {var m=Fight();var u=Put(m,Match.Beetle,0,.60);m.walls.Add(new Surface(Place.Wall,new[]{0,-1.2,.46},new[]{.6,0,0},new[]{0,.3,0}));Check(m.Kick(Way(0,.25,.44),3)==null&&m.feet==3,"through a board");}
    {var m=Fight();var u=Put(m,Match.Beetle,0,.60);m.walls.Add(new Surface(Place.Wall,new[]{0,-.4,.78},new[]{2.0,0,0},new[]{0,1.1,0}));Check(m.Kick(Way(0,.25,.52),3)!=null,"before a wall");for(int i=0;i<60;i++)m.Update(1/120.0);Check(u.z<.78,"pushed into the wall "+u.z);}
    // The kick is no weapon: no shot, no cartridge, no weapon in the tally of the kills.
    {var m=Fight();Put(m,Match.Worm,0,.6);int ammo=m.Ammo;m.Kick(Way(0,.25,.52),3);Check(m.shots==0&&m.hits==0&&m.Ammo==ammo&&m.onlyHand&&m.byGun.Sum()==0&&m.byBreed[Match.Worm]==1,"a kick is a shot");}
 }
 // ---------- what it costs ----------
 static Progress Fresh(){var p=new Progress();p.Settle(story,shop,life);return p;}
 static Progress Copy(Progress p){var c=js.Deserialize<Progress>(js.Serialize(p));Check(c.Sound,"a copy");c.Settle(story,shop,life);return c;}
 static void Costs(){
    var day=new DateTime(2027,3,1,12,0,0);var e=shop.economy;var p=Fresh();Check(p.kicks==3&&p.pack==3&&p.Coins==0,"the first stock "+p.kicks+" "+p.pack);
    p.kicks=1;p.pack=0;for(int i=0;i<3;i++)p=Copy(p);Check(p.kicks==1&&p.pack==0,"the first stock twice");
    foreach(int had in new[]{0,2,7,9}){var old=new Progress{version=6,pack=had};old=Copy(old);Check(old.pack==Math.Min(9,had+3)&&old.kicks==3,"an old player with "+had);}
    // Going in and out costs nothing; a hit and a real healing cost one each, at once.
    p=Fresh();var m=Fight(0);p.Equip(m);Check(p.pack==3&&p.kicks==3&&m.bag==3&&m.feet==3&&!p.Charge(m),"paid at the door");
    Put(m,Match.Roach,0,.6);Check(m.Kick(Way(.5,.25,.52),3)==null&&!p.Charge(m)&&p.kicks==3,"a miss is paid");Check(m.Kick(Way(0,.25,.52),3)!=null&&p.Charge(m)&&p.kicks==2&&!p.Charge(m)&&p.kicks==2,"a hit");
    m.kits=1;Check(!m.Heal()&&!p.Charge(m),"a medkit at full health");m.hp=20;Check(m.Heal()&&!p.Charge(m)&&p.pack==3&&m.kits==0,"the medkit of the mission comes first");m.hp=20;Check(m.Heal()&&p.Charge(m)&&p.pack==2&&m.bag==2&&m.hp==20+n.kitHeal,"a medkit of the player");
    p.Equip(m);Check(m.bag==2&&m.feet==2&&p.pack==2,"again");var next=Fight(0);p.Equip(next);Check(next.bag==2&&next.feet==2,"the next game");
    // Buying: 30 and 50 coins, nine at most, never on credit.
    p.wallet.Move(Wallet.Gift,1000,"t",null,null,false,day,1);int c=p.Coins;Check(p.Supply(shop,"kick")&&p.kicks==3&&p.Coins==c-30&&p.Supply(shop,"kit")&&p.pack==3&&p.Coins==c-80&&!p.Supply(shop,"gun"),"the prices");
    while(p.Supply(shop,"kick")){}while(p.Supply(shop,"kit")){}Check(p.kicks==9&&p.pack==9&&p.Coins==c-7*30-7*50,"nine at most "+p.kicks+" "+p.pack+" "+(c-p.Coins));
    var poor=Fresh();poor.wallet.Move(Wallet.Gift,29,"t",null,null,false,day,1);Check(!poor.Supply(shop,"kick")&&poor.kicks==3&&poor.Coins==29,"on credit");
    for(int i=0;i<200;i++){p.kicks=0;p.wallet.Move(Wallet.Gift,30,"t",null,null,false,day,1);p.Supply(shop,"kick");}Check(p.wallet.log.Count<=Wallet.Kept+5,"the history grows "+p.wallet.log.Count);
    // Videos: once for a number, twice a day, nothing for a full stock.
    p=Fresh();Check(p.Grant(e,"kick","a",0,day)&&p.kicks==4&&!p.Grant(e,"kick","a",0,day)&&p.kicks==4&&p.Grant(e,"kick","b",0,day)&&!p.Grant(e,"kick","c",0,day)&&p.kicks==5&&p.VideosLeft(e,"kick",day)==0&&p.VideosLeft(e,"kit",day)==2,"videos");
    p=Copy(p);Check(!p.Grant(e,"kick","a",0,day.AddDays(1))&&p.Grant(e,"kick","d",0,day.AddDays(1))&&p.kicks==6,"after a restart");p.kicks=9;Check(!p.Grant(e,"kick","full",0,day.AddDays(1))&&!p.Granted("full"),"a full stock loses the video");
    // Two saves: what has been used does not come back.
    var one=Fresh();var two=Copy(one);two.wallet.phone="two";m=Fight(0);two.Equip(m);Put(m,Match.Roach,0,.6);m.Kick(Way(0,.25,.52),3);two.Charge(m);
    foreach(var j in new[]{Progress.Merge(Copy(one),Copy(two)),Progress.Merge(Copy(two),Copy(one))})Check(j.kicks==2&&j.pack==3,"joined "+j.kicks);
 }
 public static void Run(){Run(null);}
 public static void Run(string part){
    n=Read<Balance>("Balance.json");story=Read<Story>("Story.json");shop=Read<Shop>("Shop.json");life=Read<Life>("Life.json");
    if(part!="rules"){Pictures();Moves();}if(part!="moves"){Creatures();Costs();}Console.WriteLine("kick: "+checks+" checks");
 }
}
