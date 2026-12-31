using System;
using System.Collections.Generic;
using UnityEngine;
using Rift;

// The wings of the flies. Every audible fly has its own source at its place in the room, so the ear finds it behind the back.
// Six voices at most: the attackers first, then the nearest. Three seamless loops are made once at the start.
public sealed class Buzz {
    public const int Size=6;
    sealed class Wing { public AudioSource source;public AudioLowPassFilter shade;public Transform place;public Unit unit;public float volume,pitch=1,end,wall,ask;public bool hidden; }
    Wing[] wings;
    AudioClip[] loops;
    readonly List<Unit> order=new List<Unit>();
    readonly Dictionary<Unit,float> worth=new Dictionary<Unit,float>();
    GameObject root;
    public int Heard {get{int n=0;if(wings!=null)foreach(var w in wings)if(w.unit!=null)n++;return n;}}
    public bool Hears(Unit u){if(wings!=null)foreach(var w in wings)if(w.unit==u)return true;return false;}
    public Vector3 Place(Unit u){foreach(var w in wings)if(w.unit==u)return w.place.position;return Vector3.zero;}
    public Func<Vector3,Vector3,bool> screened;      // real things that are no planes, see Sensors/Spatial.cs
    public float Wall(Unit u){foreach(var w in wings)if(w.unit==u)return w.wall;return 0;}
    public float Pitch(Unit u){foreach(var w in wings)if(w.unit==u)return w.pitch;return 0;}

    void Make(){
        root=new GameObject("Buzz");loops=new AudioClip[Loops];wings=new Wing[Size];
        for(int i=0;i<Loops;i++){var d=Loop(i);loops[i]=AudioClip.Create("buzz "+i,d.Length,1,Rate,false);loops[i].SetData(d,0);}
        for(int i=0;i<Size;i++){
            var o=new GameObject("Wings "+i);o.transform.SetParent(root.transform,false);var s=o.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=true;s.spatialBlend=1;s.spread=12;s.dopplerLevel=.35f;s.rolloffMode=AudioRolloffMode.Logarithmic;s.minDistance=.45f;s.maxDistance=12;
            var f=o.AddComponent<AudioLowPassFilter>();f.cutoffFrequency=22000;
            wings[i]=new Wing{source=s,place=o.transform,shade=f};
        }
    }
    // Every species has its own voice and can be told by ear. The order is that of the species from 1; the mother is a large spider.
    public const int Loops=14;
    public static readonly int[] own={0,8,3,5,9,13,10,11,4,12,9,6,7};
    static readonly float[] height={1,1,1.25f,1,1,1,1,1,.80f,1,.62f,1,1},strong={0,.55f,.60f,.62f,.55f,.95f,.70f,.75f,.62f,.80f,.95f,.72f,.95f};
    // Feet are heard only while they go; wings and a beating body always.
    static float Moves(Unit u){return !u.Crawls||u.stage==Stage.Attack?1:Mathf.Clamp01((float)u.creep*4)*.9f+.02f;}
    static Vector3 At(Unit u)=>new Vector3((float)u.x,(float)u.y,(float)u.z);
    // The tone of the kind: house fly, green bottle, horsefly, bluebottle, boss, nest, Queen.
    static readonly float[] tone={1,1.10f,.84f,1.22f,.72f,1,.62f}, loud={.62f,.62f,.80f,.60f,1,.70f,1};
    // The voice of every mood: calm, aggressive, infected, golden, armoured, medic, ghost, diver.
    static readonly float[] voice={1,1.16f,.80f,1.34f,.74f,1.04f,.90f,1.24f};
    public void Hear(Match game,Transform ear,float lunge){
        float gain=SoundSettings.Gain(Bus.Fly);
        if(gain<=.001f||game.done){Silence();return;}
        if(wings==null)Make();
        var story=game as Mission;bool mutant=story!=null&&story.quest.mutant;
        order.Clear();worth.Clear();var here=ear.position;
        foreach(var u in game.units){
            if(u.stage==Stage.Down||u.stage==Stage.Rest&&u.kind!=Mission.Nest&&!game.Sought(u))continue;
            float far=(At(u)-here).magnitude,w=1/(.3f+far)+(u.stage==Stage.Attack?20:u.stage==Stage.Warn?8:0)+(u.kind==Mission.Nest||u.kind==4||u.kind==Mission.Queen?4:0)+(Hears(u)?.15f:0);
            worth[u]=w;order.Add(u);
        }
        order.Sort((a,b)=>worth[b].CompareTo(worth[a]));
        if(order.Count>Size)order.RemoveRange(Size,order.Count-Size);
        foreach(var w in wings)if(w.unit!=null&&!order.Contains(w.unit))Drop(w);
        float dt=Time.deltaTime;
        foreach(var u in order){
            Wing w=null;foreach(var x in wings)if(x.unit==u){w=x;break;}
            bool fresh=w==null;
            if(fresh){
                foreach(var x in wings)if(x.unit==null&&(w==null||x.end<w.end))w=x;
                w.unit=u;w.volume=0;w.wall=0;w.ask=0;w.source.clip=loops[u.breed>0?own[u.breed]:u.kind==Mission.Nest?2:u.kind==2||u.kind==4||u.kind==Mission.Queen?1:0];
            }
            var at=At(u);w.place.position=at;
            float speed=Mathf.Sqrt((float)(u.vx*u.vx+u.vy*u.vy+u.vz*u.vz)),own1=1+.045f*Mathf.Sin((float)u.offset*7.3f);
            bool angry=u.stage==Stage.Attack||u.stage==Stage.Warn,scared=u.stage==Stage.Evade||u.stage==Stage.Retreat;
            float pitch=u.breed>0?height[u.breed]*own1*(u.stage==Stage.Attack?1.15f:angry?1.06f:1)*(u.Crawls?.8f+.4f*Mathf.Min(1,(float)u.creep):.95f+.08f*Mathf.Min(1.4f,speed)):u.kind==Mission.Nest?own1:tone[u.kind]*own1*(.93f+.10f*Mathf.Min(1.4f,speed/1.4f))*(u.stage==Stage.Attack?1.17f:angry?1.07f:scared?1.12f:1)
                *(u.mood==Unit.Sick||mutant&&u.kind==Mission.Queen?.80f*(1+.07f*Mathf.Sin(Time.time*19)):voice[u.mood])      // the aggressive one is shrill, the infected one is low and trembles
                *(u.mood==Unit.Diver&&u.stage==Stage.Attack?1.25f:u.mood==Unit.Medic?1+.05f*Mathf.Sin(Time.time*6):1);      // a dive howls, a medic sings
            float volume=u.breed>0?strong[u.breed]*Moves(u)*(u.called?.6f:1)*Mathf.Min(1,u.age/60f)*gain*.55f:loud[u.kind]*(u.kind==Mission.Nest?1:.72f+.22f*Mathf.Min(1,speed/lunge)+(angry?.25f:0))*Mathf.Min(1,u.age/60f)*gain*.55f;
            if(game.Sought(u))volume=Mathf.Min(1,volume*1.6f+.06f*gain);
            float k=1-Mathf.Exp(-12*dt);w.pitch=fresh?pitch:Mathf.Lerp(w.pitch,pitch,k);w.volume=Mathf.Lerp(w.volume,volume,k);
            // The head hides a sound that comes from behind: it is darker there.
            var d=at-here;float front=d.magnitude>.05f?Vector3.Dot(d.normalized,ear.forward):1;
            // A found wall or a table between the fly and the ear: darker and quieter, in a fifth of a second. Asked eight times a second.
            // An attack stays clear enough to be heard in time.
            if(Time.time>=w.ask){w.ask=Time.time+.125f;w.hidden=game.Blocked(u)||screened!=null&&screened(here,at);}
            w.wall=Mathf.MoveTowards(w.wall,w.hidden?angry?.35f:1:0,dt*5);
            w.shade.cutoffFrequency=(front>0?22000:Mathf.Lerp(9000,3600,-front))*Mathf.Pow(front>0?.09f:.4f,w.wall);
            w.source.pitch=w.pitch;w.source.volume=w.volume*(1-.35f*w.wall);
            if(fresh){w.source.time=w.source.clip.length*Mathf.Repeat((float)u.offset*.37f+3,1);w.source.Play();}
        }
    }
    // A voice fades in a few hundredths of a second: an abrupt stop of a wave is heard as a click.
    const float Tail=.06f;
    static void Drop(Wing w){w.unit=null;w.end=Time.unscaledTime+Tail;}
    public void Tick(){
        if(wings==null)return;
        foreach(var w in wings)if(w.unit==null&&w.source.isPlaying){
            float left=(w.end-Time.unscaledTime)/Tail;
            if(left<=0){w.source.Stop();w.volume=0;}else w.source.volume=w.volume*(1-.35f*w.wall)*left;
        }
    }
    public void Silence(){if(wings!=null)foreach(var w in wings)if(w.unit!=null)Drop(w);}
    public void Release(){
        Silence();if(wings!=null)foreach(var w in wings)if(w.source)w.source.Stop();if(loops!=null)foreach(var c in loops)if(c)UnityEngine.Object.Destroy(c);
        if(root)UnityEngine.Object.Destroy(root);wings=null;loops=null;
    }
    // The sounds that go on: something wet, a dry scrape, a heavy grind, two wings that are not quite in step.
    static double Body(int kind,double w,double[] air,double[] hz){
        double v=0;double Turn(double f,double p)=>Math.Sin(f*w+p);
        if(kind==8){for(int k=0;k<12;k++)v+=Turn(60+Math.Round(hz[k]*.06)*.5,air[k]);v*=.05*Math.Pow(.5+.5*Turn(1.5,1.2*Turn(.5,0)),2);}
        else if(kind==10){for(int k=0;k<14;k++)v+=Turn(Math.Round(hz[k])*.5+900,air[k]);v*=.022*Math.Pow(.5+.5*Turn(1,.8*Turn(2,1)),5);}
        else if(kind==12){for(int k=0;k<14;k++)v+=Turn(70+k*11.5,air[k]);v*=.05*(.35+.65*Math.Pow(.5+.5*Turn(2,0),2));}
        else if(kind==13)for(int k=1;k<=10;k++)v+=.22*(Turn(k*146.5,k*k*.6+1.1*Turn(1,0))+.8*Turn(k*151,k+.7*Turn(1.5,2)))/Math.Pow(k,.62)*(1+.35*Turn(29,0));
        return v;
    }
    // Steps: a spider goes in quick light runs, a centipede in a dense wave, a scorpion clicks, a beetle stamps, a worm only bubbles.
    static void Feet(int kind,float[] data,System.Random r){
        if(kind==13)return;
        int n=kind==8?13:kind==9?40:kind==10?26:kind==11?240:9;
        for(int k=0;k<n;k++){
            double at=kind==9?k/8*.4+k%8*.024+r.NextDouble()*.006:kind==11?(k+r.NextDouble()*.5)*2/n:kind==12?k*2.0/n+(k%2)*.05:r.NextDouble()*2,power=kind==11?.06+.94*Math.Pow(Math.Sin(k*Math.PI/40),2):.4+.6*r.NextDouble();
            double f=kind==8?170+r.Next(160):kind==9?2500+r.Next(1700):kind==10?650+r.Next(700):kind==11?1000+r.Next(900):85+r.Next(70),fade=kind==8?.030:kind==9?.0008:kind==10?.0034:kind==11?.0013:.022;
            int from=(int)(at*Rate);
            for(int i=0;i<fade*7*Rate;i++){double t=i/(double)Rate;data[(from+i)%data.Length]+=(float)(power*Math.Min(1,t*2500)*Math.Exp(-t/fade)*(Math.Sin(2*Math.PI*f*t*(kind==8?1+t*9:1))*.8+(kind==8?0:(r.NextDouble()*2-1)*(kind==12?.12:.4))));}
        }
    }
    // Two seconds with whole periods of everything inside, so the end meets the beginning without a click.
    public const int Rate=24000;
    public static float[] Loop(int kind){
        var data=new float[Rate*2];var r=new System.Random(90+kind);
        double[] air=new double[40],hz=new double[40];
        for(int i=0;i<40;i++){air[i]=r.NextDouble()*2*Math.PI;hz[i]=(700+r.Next(5200))/2.0;}
        for(int i=0;i<data.Length;i++){
            double t=i/(double)Rate,w=2*Math.PI*t,v=0;
            if(kind>=8)v=Body(kind,w,air,hz);
            else if(kind>=3){
                // Whole periods only: every part repeats after two seconds.
                double Turn(double hz,double p)=>Math.Sin(hz*w+p);
                if(kind==5){for(int k=1;k<=7;k++)v+=Turn(k*441.5,k*k*.7+2.4*Turn(1.5,0)+.9*Turn(6.5,1))/Math.Pow(k,1.25);v*=.40*(1+.12*Turn(17.5,0));}
                else if(kind==6){double beat=Math.Pow(.5+.5*Turn(11.5,.4*Turn(1,0)),3);double n=0;for(int k=0;k<40;k++)n+=Math.Sin(hz[k]*w+air[k]);v=n*.030*beat+.55*beat*Turn(92,0)+.25*beat*Turn(46,1);}
                else if(kind==7){double beat=Math.Pow(.5+.5*Turn(1.5,0),4);v=(.5*Turn(82,1.2*Turn(2.5,0))+.35*Turn(123.5,1.6*Turn(3.5,1))+.2*Turn(246.5,2*Turn(4,2)))*(.35+.9*beat);double n=0;for(int k=0;k<24;k++)n+=Math.Sin(Math.Round(hz[k]*.4)*.5*w+air[k]);v+=n*.012*(.3+beat);}
                else{double n=0;for(int k=0;k<40;k++)n+=Math.Sin(hz[k]*w+air[k]);v=kind==4?n*.035*(.55+.45*Turn(2.5,.8*Turn(1,0))):n*.006;}
            }else if(kind==2){
                // A nest: many small wings behind paper.
                for(int k=0;k<9;k++){double f=92+k*13.5+k%3*4.5;v+=(Math.Sin(f*w+3*Math.Sin((k%4+1)*w*.5+k)+k)+.45*Math.Sin(2*f*w+k*2)+.2*Math.Sin(3*f*w+k))*(.55+.45*Math.Sin((k%5+1)*.5*w+k*1.7));}
                v*=.16;
            }else{
                double f=kind==0?198:131,sway=2.6*Math.Sin(w*1.5)+1.1*Math.Sin(w*4+1)+.5*Math.Sin(w*11.5);
                for(int k=1;k<=14;k++)v+=Math.Sin(k*(f*w+sway)+k*k*.7)/Math.Pow(k,kind==0?.78:.95)*(k%2==0?1:.75);
                v*=.30*(1+.16*Math.Sin(w*23)+.10*Math.Sin(w*7.5+2));
                double n=0;for(int k=0;k<40;k++)n+=Math.Sin(hz[k]*w+air[k]);v+=n*.012*(1+.6*Math.Sin(f*w));
            }
            data[i]=(float)v;
        }
        // Many small hard feet: short clicks spread over the two seconds, the tail of the last one goes on at the beginning.
        if(kind==3)for(int k=0;k<150;k++){
            int from=r.Next(data.Length);double f=1500+r.Next(2600),power=.25+.75*r.NextDouble();
            for(int i=0;i<Rate/110;i++)data[(from+i)%data.Length]+=(float)(power*Math.Exp(-i/(.0011*Rate))*(Math.Sin(2*Math.PI*f*i/Rate)*.7+(r.NextDouble()*2-1)*.5));
        }
        if(kind>=8)Feet(kind,data,r);
        float peak=.001f;foreach(float x in data)peak=Mathf.Max(peak,Mathf.Abs(x));
        for(int i=0;i<data.Length;i++)data[i]*=.8f/peak;
        return data;
    }
}
