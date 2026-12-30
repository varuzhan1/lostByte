using System;
using System.Collections.Generic;
using UnityEngine;
using Cue=EquipmentSound.Cue;

public enum Bus { Master, Player, Opponent, Environment, Interface, Fly, Notice, Victory, Defeat }
public enum Chamber { Neutral, SmallRoom, LargeRoom, OpenSpace }
public enum Fx { Click, Tick, Go, Hit, Hurt, Slap, Bite, Level, Warn, RoundWon, RoundLost, Draw, Victory, Defeat, Joined, Bed, Unlock, Heal, Thud, Husk, Burst, Coin }

// Volumes of the categories. The microphone is never used: the room is chosen by the player.
public static class SoundSettings {
    public const int Buses=9;
    static readonly float[] first={.8f,.9f,.9f,.45f,.5f,.8f,.8f,.8f,.8f};
    static readonly float[] level=new float[Buses];
    public static bool mute;
    public static Chamber space;
    public static float Get(Bus bus)=>level[(int)bus];
    public static void Set(Bus bus,float value)=>level[(int)bus]=Mathf.Clamp01(value);
    public static float Gain(Bus bus)=>mute?0:level[0]*(bus==Bus.Master?1:level[(int)bus]);
    static string Key(int i)=>i==0?"sound":i==(int)Bus.Interface?"ui":"bus"+i;
    public static void Load(){
        for(int i=0;i<Buses;i++)level[i]=Mathf.Clamp01(PlayerPrefs.GetFloat(Key(i),first[i]));
        mute=PlayerPrefs.GetInt("mute")==1;space=(Chamber)Mathf.Clamp(PlayerPrefs.GetInt("space"),0,3);
    }
    public static void Save(){
        for(int i=0;i<Buses;i++)PlayerPrefs.SetFloat(Key(i),level[i]);
        PlayerPrefs.SetInt("mute",mute?1:0);PlayerPrefs.SetInt("space",(int)space);
    }
}

// A fixed set of sources. The oldest quiet voice gives way; nothing is allocated during a match.
public sealed class AudioSourcePool {
    public const int Size=16;
    public sealed class Voice {
        public AudioSource source;
        public AudioLowPassFilter muffle;
        public Transform place;
        public Bus bus;
        public Cue cue;
        public bool gun;
        public float started=-99,until=-99;
        public int rank;
    }
    public readonly Voice[] voices=new Voice[Size];
    public AudioSourcePool(Transform parent){
        for(int i=0;i<Size;i++){
            var o=new GameObject("Voice "+i);o.transform.SetParent(parent,false);
            var s=o.AddComponent<AudioSource>();s.playOnAwake=false;
            s.dopplerLevel=0;s.rolloffMode=AudioRolloffMode.Logarithmic;s.minDistance=2.5f;s.maxDistance=45;s.spread=25;
            voices[i]=new Voice{source=s,muffle=o.AddComponent<AudioLowPassFilter>(),place=o.transform};
            voices[i].muffle.enabled=false;
        }
    }
    public Voice Take(int rank,float now){
        Voice best=null;
        foreach(var v in voices){
            if(now>=v.until)return v;
            if(v.rank<=rank&&(best==null||v.rank<best.rank||v.rank==best.rank&&v.started<best.started))best=v;
        }
        return best;
    }
    public void Stop(Func<Voice,bool> which){foreach(var v in voices)if(which(v)&&v.until>0){v.source.Stop();v.until=-99;}}
    public int Busy(float now){int n=0;foreach(var v in voices)if(now<v.until)n++;return n;}
}

// The sound of one weapon: three recorded shots and its own handling sounds.
public sealed class WeaponAudioProfile {
    public readonly int id;
    readonly AudioClip[] shots=new AudioClip[EquipmentSound.Variants];
    readonly ResourceRequest[] wait=new ResourceRequest[EquipmentSound.Variants];
    readonly AudioClip[] cues=new AudioClip[10];
    readonly List<AudioClip> made=new List<AudioClip>();
    int last=-1;
    public bool Recorded {get;private set;}
    public WeaponAudioProfile(int weapon){
        id=weapon;
        for(int i=0;i<wait.Length;i++)wait[i]=Resources.LoadAsync<AudioClip>("Audio/"+Rift.Story.Id(id)+"_"+(i+1));
    }
    AudioClip Make(Cue cue,int variation){
        var data=EquipmentSound.Generate(id,cue,variation);
        var clip=AudioClip.Create("W"+(id+1)+" "+cue+variation,data.Length,1,EquipmentSound.Rate,false);clip.SetData(data,0);made.Add(clip);return clip;
    }
    public AudioClip Shot(int variation){
        if(shots[variation])return shots[variation];
        var r=wait[variation];
        if(!r.isDone)return null;
        if(r.asset is AudioClip clip){Recorded=true;return shots[variation]=clip;}
        return shots[variation]=Make(Cue.Fire,variation);
    }
    // Never the same take twice in a row.
    public AudioClip Next(System.Random random){
        last=last<0?random.Next(shots.Length):(last+1+random.Next(shots.Length-1))%shots.Length;
        return Shot(last);
    }
    public AudioClip Get(Cue cue)=>cues[(int)cue]?cues[(int)cue]:cues[(int)cue]=Make(cue,0);
    public void Warm(){for(int i=1;i<cues.Length;i++)Get((Cue)i);for(int i=0;i<shots.Length;i++)Shot(i);}
    public void Release(){
        foreach(var clip in made)if(clip)UnityEngine.Object.Destroy(clip);
        foreach(var clip in shots)if(clip&&!made.Contains(clip))Resources.UnloadAsset(clip);
    }
}

// Network events have growing numbers; a repeated or late snapshot must not repeat a sound.
public sealed class AudioEventDispatcher {
    long last;
    public int Dropped {get;private set;}
    public void Begin(long id)=>last=id;
    public bool Once(long id){
        if(EquipmentSound.Accept(id,ref last))return true;
        if(id<last)Dropped++;
        return false;
    }
}

// Where a sound is, how far, and whether something hides it.
public sealed class SpatialAudioController {
    public const float Hidden=1700;
    public void Place(AudioSourcePool.Voice v,Vector3? position,bool hidden){
        v.source.spatialBlend=position.HasValue?1:0;
        v.source.panStereo=0;
        if(position.HasValue)v.place.position=position.Value;
        v.muffle.enabled=hidden;
        if(hidden)v.muffle.cutoffFrequency=Hidden;
    }
}

// The character of the room: a reverb on the listener and one early reflection of each shot.
public sealed class EnvironmentAudioController {
    readonly AudioReverbFilter reverb;
    static readonly float[] delay={0,.012f,.047f,.11f},echo={0,.22f,.26f,.13f};
    Chamber current=(Chamber)(-1);
    public EnvironmentAudioController(GameObject listener){reverb=listener.AddComponent<AudioReverbFilter>();reverb.enabled=false;}
    public void Apply(Chamber space){
        if(space==current)return;
        current=space;reverb.enabled=space!=Chamber.Neutral;
        if(!reverb.enabled)return;
        reverb.reverbPreset=space==Chamber.SmallRoom?AudioReverbPreset.Livingroom:space==Chamber.LargeRoom?AudioReverbPreset.Auditorium:AudioReverbPreset.Plain;
    }
    public float Delay=>delay[Mathf.Max(0,(int)current)];
    public float Echo=>echo[Mathf.Max(0,(int)current)];
}

// Order and timing of the sounds of one pair of hands.
public sealed class WeaponAudioController {
    public static float ReloadTime=EquipmentSound.ReloadTime;
    readonly GameAudioManager audio;
    readonly bool rival;
    float completeAt=-1;
    int weapon;
    public WeaponAudioController(GameAudioManager manager,bool opponent){audio=manager;rival=opponent;}
    public void Fire(int id,Vector3? at=null,bool hidden=false){weapon=id;audio.Weapon(id,Cue.Fire,rival,at,hidden);}
    public void Play(int id,Cue cue){weapon=id;audio.Weapon(id,cue,rival,null,false);}
    public void Reload(int id){Stop();weapon=id;completeAt=Time.time+ReloadTime;audio.Weapon(id,Cue.Reload,rival,null,false);}
    public void Switch(int id){Stop();weapon=id;audio.Weapon(id,Cue.Switch,rival,null,false);}
    // A pause, a switch or the end of a round cuts the handling sounds; shots may ring out.
    public void Stop(){completeAt=-1;audio.Silence(rival);}
    public void Tick(){if(completeAt>=0&&Time.time>=completeAt){completeAt=-1;audio.Weapon(weapon,Cue.Complete,rival,null,false);}}
}

public sealed class GameAudioManager:MonoBehaviour {
    AudioSourcePool pool;
    readonly WeaponAudioProfile[] profiles=new WeaponAudioProfile[EquipmentSound.Count];
    readonly AudioClip[][] effects=new AudioClip[Enum.GetValues(typeof(Fx)).Length][];
    readonly int[] played=new int[Enum.GetValues(typeof(Fx)).Length];
    readonly System.Random random=new System.Random(20261228);
    AudioSource bed;
    public WeaponAudioController player,opponent;
    public readonly AudioEventDispatcher events=new AudioEventDispatcher();
    public readonly SpatialAudioController spatial=new SpatialAudioController();
    public EnvironmentAudioController environment;
    public int Voices=>pool.Busy(Time.time);
    public float VolumeOf(Bus bus)=>SoundSettings.Gain(bus);
    public bool Recorded(int weapon)=>profiles[weapon].Recorded;
    void Awake(){
        SoundSettings.Load();
        var place=new GameObject("Audio");      // not under the camera: a sound keeps its place when the head turns
        pool=new AudioSourcePool(place.transform);
        environment=new EnvironmentAudioController(gameObject);
        player=new WeaponAudioController(this,false);opponent=new WeaponAudioController(this,true);
        for(int i=0;i<profiles.Length;i++)profiles[i]=new WeaponAudioProfile(i);
        for(int i=0;i<effects.Length;i++){
            effects[i]=new AudioClip[EffectSound.Takes((Fx)i)];
            for(int k=0;k<effects[i].Length;k++){var data=EffectSound.Generate((Fx)i,k);effects[i][k]=AudioClip.Create("fx "+(Fx)i,data.Length,1,EquipmentSound.Rate,false);effects[i][k].SetData(data,0);}
        }
        bed=place.AddComponent<AudioSource>();bed.playOnAwake=false;bed.loop=true;bed.clip=effects[(int)Fx.Bed][0];
        environment.Apply(SoundSettings.space);
    }
    void Update(){player.Tick();opponent.Tick();environment.Apply(SoundSettings.space);}
    public void Prepare(int weapon)=>profiles[weapon].Warm();
    void Emit(AudioClip clip,Bus bus,float gain,int rank,Vector3? at=null,bool hidden=false,float pitch=1,float wait=0,Cue cue=Cue.Fire,bool gun=false){
        float volume=gain*SoundSettings.Gain(bus);
        if(!clip||volume<=.001f)return;
        var v=pool.Take(rank,Time.time);
        if(v==null)return;
        spatial.Place(v,at,hidden);
        v.bus=bus;v.rank=rank;v.cue=cue;v.gun=gun;v.started=Time.time;v.until=Time.time+wait+clip.length/pitch;
        v.source.clip=clip;v.source.volume=volume;v.source.pitch=pitch;v.source.bypassListenerEffects=bus==Bus.Interface||bus==Bus.Notice;
        if(wait>0)v.source.PlayDelayed(wait);else v.source.Play();
    }
    public AudioClip Shot(int weapon,int variation)=>profiles[weapon].Shot(variation);
    public void Take(int weapon,int variation)=>Emit(profiles[weapon].Shot(variation),Bus.Player,.8f,3,null,false,1,0,Cue.Fire,true);
    public void Weapon(int weapon,Cue cue,bool rival,Vector3? at,bool hidden){
        var bus=rival?Bus.Opponent:Bus.Player;var profile=profiles[weapon];
        if(cue!=Cue.Fire){Emit(profile.Get(cue),bus,cue==Cue.Material?.5f:.75f,2,at,hidden,cue==Cue.Reload?EquipmentSound.ReloadTime/WeaponAudioController.ReloadTime:1,0,cue,true);return;}
        float pitch=.985f+.03f*(float)random.NextDouble(),gain=.76f+.08f*(float)random.NextDouble();
        var clip=profile.Next(random);
        Emit(clip,bus,gain,3,at,hidden,pitch,0,cue,true);
        if(weapon==EquipmentSound.Swatter)return;
        if(!rival)Emit(profile.Get(Cue.Mechanical),bus,.16f,1,null,false,1,.03f,Cue.Mechanical,true);
        if(environment.Echo>0)Emit(clip,bus,gain*environment.Echo,1,at,true,pitch*.99f,environment.Delay,cue,true);
    }
    static Bus Of(Fx fx)=>fx==Fx.Click?Bus.Interface:fx==Fx.Bite?Bus.Fly:fx==Fx.Slap||fx==Fx.Thud||fx==Fx.Husk||fx==Fx.Burst?Bus.Player:fx==Fx.Unlock||fx==Fx.Level||fx==Fx.Victory||fx==Fx.RoundWon?Bus.Victory:fx==Fx.Defeat||fx==Fx.RoundLost?Bus.Defeat:Bus.Notice;
    public void Play(Fx fx,Vector3? at=null){
        var takes=effects[(int)fx];int k=0;float pitch=1;
        if(takes.Length>1){k=played[(int)fx]=(played[(int)fx]+1+random.Next(takes.Length-1))%takes.Length;pitch=.93f+.14f*(float)random.NextDouble();}
        Emit(takes[k],Of(fx),fx==Fx.Thud?.45f:fx==Fx.Husk||fx==Fx.Burst?.9f:.8f,fx==Fx.Thud?1:4,at,false,pitch);
    }
    public void Silence(bool rival)=>pool.Stop(v=>v.gun&&v.cue!=Cue.Fire&&v.cue!=Cue.Mechanical&&v.bus==(rival?Bus.Opponent:Bus.Player));
    public void Bed(bool on){
        bed.volume=SoundSettings.Gain(Bus.Environment);
        if(on&&!bed.isPlaying)bed.Play();
        if(!on&&bed.isPlaying)bed.Stop();
    }
    void OnDestroy(){
        foreach(var takes in effects)if(takes!=null)foreach(var clip in takes)if(clip)Destroy(clip);
        foreach(var profile in profiles)if(profile!=null)profile.Release();
    }
}

// Short original signals of the game itself.
public static class EffectSound {
    // Notes: start, frequency, length, strength. Bells for good news, low soft tones for bad ones.
    static readonly Dictionary<Fx,float[][]> tunes=new Dictionary<Fx,float[][]>{
        {Fx.Click,new[]{new[]{0,1250,.035f,.5f}}},
        {Fx.Tick,new[]{new[]{0,740,.11f,.8f}}},
        {Fx.Go,new[]{new[]{0,1110,.34f,.8f},new[]{0,1665,.30f,.35f}}},
        {Fx.Hit,new[]{new[]{0,1850,.06f,.8f},new[]{.03f,2480,.07f,.5f}}},
        {Fx.Level,new[]{new[]{0,587,.20f,.6f},new[]{.10f,740,.20f,.65f},new[]{.20f,880,.24f,.7f},new[]{.32f,1175,.70f,.85f},new[]{.32f,1480,.60f,.3f}}},
        {Fx.Warn,new[]{new[]{0,494,.13f,.8f},new[]{.17f,494,.16f,.7f}}},
        {Fx.Joined,new[]{new[]{0,520,.12f,.6f},new[]{.12f,780,.22f,.6f}}},
        {Fx.RoundWon,new[]{new[]{0,660,.16f,.7f},new[]{.13f,880,.34f,.8f}}},
        {Fx.RoundLost,new[]{new[]{0,440,.18f,.7f},new[]{.15f,330,.38f,.8f}}},
        {Fx.Heal,new[]{new[]{0,440,.16f,.5f},new[]{.09f,660,.20f,.6f},new[]{.20f,990,.45f,.6f}}},
        {Fx.Coin,new[]{new[]{0,2093,.10f,.45f},new[]{.05f,3136,.22f,.55f},new[]{.05f,4710,.12f,.18f}}},
        {Fx.Draw,new[]{new[]{0,520,.16f,.7f},new[]{.18f,520,.28f,.7f}}},
        {Fx.Victory,new[]{new[]{0,523,.22f,.7f},new[]{.13f,659,.22f,.7f},new[]{.26f,784,.24f,.75f},new[]{.40f,1047,.75f,.9f},new[]{.40f,784,.70f,.4f}}},
        {Fx.Defeat,new[]{new[]{0,392,.30f,.8f},new[]{.22f,330,.32f,.75f},new[]{.46f,262,.75f,.8f}}}};
    // How many different takes a sound has: what is heard again and again must not repeat itself.
    public static int Takes(Fx fx)=>fx==Fx.Slap||fx==Fx.Husk||fx==Fx.Burst?4:1;
    // A body of an insect: the shell cracks in several tiny breaks, the light body gives a dull knock, then something wet moves and drips.
    // No held tone anywhere: a clear note is what makes such a sound electronic.
    static float[] Insect(Fx fx,System.Random random){
        const int rate=EquipmentSound.Rate;bool slap=fx==Fx.Slap,burst=fx==Fx.Burst;double Any(double a,double b)=>a+(b-a)*random.NextDouble();
        var data=new float[(int)((burst?.46:slap?.26:.22)*rate)];
        // Every small break is noise through two short resonances of a thin shell.
        void Crack(double at,double power,double low,double high){
            double f1=Any(low,high),f2=f1*Any(1.5,2.1),k1=2*Math.Cos(2*Math.PI*f1/rate),k2=2*Math.Cos(2*Math.PI*f2/rate),q=Any(.976,.986),a=0,b=0,c=0,d=0;int from=(int)(at*rate);
            for(int i=0;i<rate/60&&from+i<data.Length;i++){double hit=(random.NextDouble()*2-1)*Math.Exp(-i/(.0011*rate)),x=hit+k1*q*a-q*q*b,y=hit+k2*q*c-q*q*d;b=a;a=x;d=c;c=y;data[from+i]+=(float)(power*(x*.30+y*.16+hit*.5));}
        }
        // A bubble in something thick: a very short note that slides up and is gone.
        void Bubble(double at,double power){
            double f=Any(420,1050),up=Any(1.5,2.6),life=Any(.005,.013),phase=0;int from=(int)(at*rate);
            for(int i=0;i<life*6*rate&&from+i<data.Length;i++){double t=(double)i/rate;phase+=2*Math.PI*f*(1+(up-1)*Math.Min(1,t/(life*3)))/rate;data[from+i]+=(float)(power*Math.Sin(phase)*Math.Min(1,t/.0012)*Math.Exp(-t/life));}
        }
        int breaks=burst?9:slap?4:6;for(int i=0;i<breaks;i++)Crack(i==0?0:Any(.001,burst?.040:.018),(i==0?1:Any(.25,.7))*(slap?.55:.85),1500,3600);
        double knock=burst?210:270,fall=burst?.034:.022,body=0,smooth=0,deep=0,thick=0,wobble=Any(38,55);
        for(int i=0;i<data.Length;i++){
            double t=(double)i/rate,n=random.NextDouble()*2-1;smooth+=(n-smooth)*.34;deep+=(smooth-deep)*.07;thick+=(smooth-deep-thick)*.22;
            body+=2*Math.PI*knock*(1-.45*Math.Min(1,t/.05))/rate;
            double v=(burst?.42:.30)*Math.Sin(body)*Math.Min(1,t/.0015)*Math.Exp(-t/fall);
            // The squash: thick noise that opens after the crack and closes slowly, never evenly.
            double late=t-.006;if(late>0)v+=(burst?6.2:4.6)*thick*(1-Math.Exp(-late/.004))*Math.Exp(-late/(burst?.075:.036))*(.72+.28*Math.Sin(2*Math.PI*wobble*t));
            // The net: a slap of air and thin plastic in front of everything.
            if(slap)v+=(smooth*1.5+(n-smooth)*.35)*Math.Exp(-t/.0065)+deep*1.9*Math.Exp(-t/.016);
            data[i]+=(float)v;
        }
        int drops=burst?15:slap?4:5;for(int i=0;i<drops;i++){double at=burst&&i>9?Any(.13,.36):Any(.008,burst?.11:.06);Bubble(at,(burst&&i>9?.13:.30)*Any(.5,1)*Math.Exp(-at*4));}
        // The speaker of a phone gives nothing below 300 Hz: soft limiting keeps the quiet wet part near the crack in loudness.
        for(int i=0;i<data.Length;i++)data[i]=(float)Math.Tanh(data[i]*1.7);
        return data;
    }
    public static float[] Generate(Fx fx,int take=0){
        const int rate=EquipmentSound.Rate;var random=new System.Random(41+(int)fx+take*997);float[] data;
        if(tunes.TryGetValue(fx,out var notes)){
            float end=0;foreach(var n in notes)end=Mathf.Max(end,n[0]+n[2]);
            data=new float[(int)(end*rate)];
            foreach(var n in notes){
                int start=(int)(n[0]*rate),count=Mathf.Min((int)(n[2]*rate),data.Length-start);double step=2*Math.PI*n[1]/rate;
                for(int i=0;i<count;i++){
                    float t=(float)i/count;double p=step*i;
                    data[start+i]+=(float)(n[3]*Math.Min(1,i/70.0)*(1-t)*(1-t)*(.62*Math.Sin(p)+.20*Math.Sin(2*p)*(1-t)+.10*Math.Sin(3.01*p)*(1-t)));
                }
            }
        }else if(fx==Fx.Bed){
            // One second, whole periods of every tone: the loop has no seam.
            data=new float[rate];
            for(int i=0;i<rate;i++){double p=2*Math.PI*i/rate;data[i]=(float)(.05*Math.Sin(55*p)*(1+.3*Math.Sin(p))+.03*Math.Sin(82*p)+.012*Math.Sin(165*p)*(1+.5*Math.Sin(2*p)));}
            return data;
        }else if(fx==Fx.Slap||fx==Fx.Husk||fx==Fx.Burst){
            data=Insect(fx,random);
        }else if(fx==Fx.Thud){
            // A bullet in plaster: a short dull knock and some crumbs.
            data=new float[(int)(.30f*rate)];double low=0,dust=0;
            for(int i=0;i<data.Length;i++){
                double s=(double)i/rate,n=random.NextDouble()*2-1;low+=(n-low)*.30;dust+=(n-dust)*.62;
                data[i]=(float)(low*2.2*Math.Exp(-s*85)+.7*Math.Sin(2*Math.PI*(210-300*s)*s)*Math.Exp(-s*55)+dust*.30*Math.Exp(-Math.Max(0,s-.03)*16)*(random.NextDouble()<.16?1:.12));
            }
        }else if(fx==Fx.Unlock){
            // Two clicks of a lock, a breath of air, then an open chord that grows upwards.
            data=new float[(int)(2.1f*rate)];double air=0,soft=0;
            double[] at={.10,.16,.22,.30,.42},hz={294,440,587,740,1175};
            for(int i=0;i<data.Length;i++){
                double s=(double)i/rate,n=random.NextDouble()*2-1,v=0;air+=(n-air)*.35;soft+=(air-soft)*.08;
                foreach(double c in new[]{0,.07}){double t=s-c;if(t>=0)v+=(air*1.1+.7*Math.Sin(2*Math.PI*(c>0?1720:2350)*t)+.4*Math.Sin(2*Math.PI*(c>0?410:530)*t))*Math.Exp(-t*(c>0?75:120));}
                v+=soft*2.2*Math.Exp(-Math.Pow((s-.20)*7,2));
                for(int k=0;k<at.Length;k++){double t=s-at[k];if(t<0)continue;v+=.34*Math.Min(1,t*60)*Math.Exp(-t*(1.9+.25*k))*(Math.Sin(2*Math.PI*hz[k]*t)+.30*Math.Sin(2*Math.PI*hz[k]*2.003*t)*Math.Exp(-t*3)+.12*Math.Sin(2*Math.PI*hz[k]*3.01*t)*Math.Exp(-t*6));}
                data[i]=(float)v;
            }
        }else if(fx==Fx.Bite){
            // Wings right at the ear, then a short wet snap and a sting.
            data=new float[(int)(.40f*rate)];double wing=0,low=0,wet=0,sting=0;
            for(int i=0;i<data.Length;i++){
                double s=(double)i/rate,after=s-.13,n=random.NextDouble()*2-1;
                wing+=2*Math.PI*(255-190*s)/rate;low+=(n-low)*.42;wet+=(low-wet)*.12;
                double tone=0;for(int k=1;k<=7;k++)tone+=Math.Sin(k*wing+k*k*.6)/k;
                double buzz=tone*.40*(.7+.3*Math.Sin(2*Math.PI*33*s))*Math.Min(1,s*40)*(after<0?1:Math.Exp(-after*26));
                double snap=after<0?0:(low*1.5*Math.Exp(-after*120)+wet*5.5*Math.Exp(-after*34));
                if(after>=0)sting+=2*Math.PI*(1500-1900*after)/rate;
                data[i]=(float)(buzz+snap+(after<0?0:.20*Math.Sin(sting)*Math.Exp(-after*22)));
            }
        }else{
            // A dull hit on the player.
            const float length=.26f;data=new float[(int)(length*rate)];double phase=0,low=0;
            for(int i=0;i<data.Length;i++){
                float t=(float)i/data.Length;double hz=130*(1-.5*t);
                phase+=2*Math.PI*hz/rate;low+=((random.NextDouble()*2-1)-low)*.10;
                double tone=Math.Sin(phase)+.35*Math.Sin(phase*2.02);
                data[i]=(float)((tone*.5+low*1.6*Math.Exp(-t*9))*Math.Min(1,i/60.0)*(1-t)*(1-t));
            }
        }
        float peak=.001f;foreach(float v in data)peak=Mathf.Max(peak,Mathf.Abs(v));
        for(int i=0;i<data.Length;i++)data[i]*=.7f/peak*Mathf.Min(1,i/24f)*Mathf.Min(1,(data.Length-1-i)/90f);
        return data;
    }
}
