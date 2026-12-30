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
        root=new GameObject("Buzz");loops=new AudioClip[3];wings=new Wing[Size];
        for(int i=0;i<3;i++){var d=Loop(i);loops[i]=AudioClip.Create("buzz "+i,d.Length,1,Rate,false);loops[i].SetData(d,0);}
        for(int i=0;i<Size;i++){
            var o=new GameObject("Wings "+i);o.transform.SetParent(root.transform,false);var s=o.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=true;s.spatialBlend=1;s.spread=12;s.dopplerLevel=.35f;s.rolloffMode=AudioRolloffMode.Logarithmic;s.minDistance=.45f;s.maxDistance=12;
            var f=o.AddComponent<AudioLowPassFilter>();f.cutoffFrequency=22000;
            wings[i]=new Wing{source=s,place=o.transform,shade=f};
        }
    }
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
            if(u.stage==Stage.Down||u.stage==Stage.Rest&&u.kind!=Mission.Nest)continue;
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
                w.unit=u;w.volume=0;w.wall=0;w.ask=0;w.source.clip=loops[u.kind==Mission.Nest?2:u.kind==2||u.kind==4||u.kind==Mission.Queen?1:0];
            }
            var at=At(u);w.place.position=at;
            float speed=Mathf.Sqrt((float)(u.vx*u.vx+u.vy*u.vy+u.vz*u.vz)),own=1+.045f*Mathf.Sin((float)u.offset*7.3f);
            bool angry=u.stage==Stage.Attack||u.stage==Stage.Warn,scared=u.stage==Stage.Evade||u.stage==Stage.Retreat;
            float pitch=u.kind==Mission.Nest?own:tone[u.kind]*own*(.93f+.10f*Mathf.Min(1.4f,speed/1.4f))*(u.stage==Stage.Attack?1.17f:angry?1.07f:scared?1.12f:1)
                *(u.mood==Unit.Sick||mutant&&u.kind==Mission.Queen?.80f*(1+.07f*Mathf.Sin(Time.time*19)):voice[u.mood])      // the aggressive one is shrill, the infected one is low and trembles
                *(u.mood==Unit.Diver&&u.stage==Stage.Attack?1.25f:u.mood==Unit.Medic?1+.05f*Mathf.Sin(Time.time*6):1);      // a dive howls, a medic sings
            float volume=loud[u.kind]*(u.kind==Mission.Nest?1:.72f+.22f*Mathf.Min(1,speed/lunge)+(angry?.25f:0))*Mathf.Min(1,u.age/60f)*gain*.55f;
            float k=1-Mathf.Exp(-12*dt);w.pitch=fresh?pitch:Mathf.Lerp(w.pitch,pitch,k);w.volume=Mathf.Lerp(w.volume,volume,k);
            // The head hides a sound that comes from behind: it is darker there.
            var d=at-here;float front=d.magnitude>.05f?Vector3.Dot(d.normalized,ear.forward):1;
            // A found wall or a table between the fly and the ear: darker and quieter, in a fifth of a second. Asked eight times a second.
            // An attack stays clear enough to be heard in time.
            if(Time.time>=w.ask){w.ask=Time.time+.125f;w.hidden=game.Blocked(u)||screened!=null&&screened(at,here);}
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
    // Two seconds with whole periods of everything inside, so the end meets the beginning without a click.
    public const int Rate=24000;
    public static float[] Loop(int kind){
        var data=new float[Rate*2];var r=new System.Random(90+kind);
        double[] air=new double[40],hz=new double[40];
        for(int i=0;i<40;i++){air[i]=r.NextDouble()*2*Math.PI;hz[i]=(700+r.Next(5200))/2.0;}
        for(int i=0;i<data.Length;i++){
            double t=i/(double)Rate,w=2*Math.PI*t,v=0;
            if(kind==2){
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
        float peak=.001f;foreach(float x in data)peak=Mathf.Max(peak,Mathf.Abs(x));
        for(int i=0;i<data.Length;i++)data[i]*=.8f/peak;
        return data;
    }
}
