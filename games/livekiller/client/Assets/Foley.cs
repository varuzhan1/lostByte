using UnityEngine;
public class Foley:MonoBehaviour {
    readonly AudioClip[] clips=new AudioClip[14];
    readonly AudioSource[] channels=new AudioSource[8];
    int cursor;
    // Length in seconds, depth of the thump in Hz, brightness of the crack and share of the tail; a sound for each kind of weapon.
    static readonly float[][] Voices={new[]{.28f,150,.55f,.25f},new[]{.50f,95,.60f,.42f},new[]{.20f,170,.50f,.18f},new[]{.32f,110,.62f,.30f},new[]{.62f,70,.42f,.50f},new[]{.90f,60,.70f,.55f}};
    static readonly int[] Voice={0,1,2,2,3,3,3,3,4,5};
    readonly AudioClip[] guns=new AudioClip[6];
    void Awake(){
        int[] pitch={780,490,220,950,160,1230,98,390,870,125,640,520,70,150};
        var rng=new System.Random(34);
        for(int k=0;k<clips.Length;k++){
            int n=k==12?22050:k==0?1300:k==1||k==3?3000:k==13?2200:8200;
            float[] data=new float[n];
            double phase=0;
            for(int j=0;j<n;j++){
                float t=(float)j/n;
                float f=pitch[k]*(1+(k==4||k==8?2:-.78f)*t);
                if(k==12) f=70;
                phase+=6.283185*f/22050;
                float a=k==12?.04f:Mathf.Min(1,j/110f)*(1-t)*(1-t);
                data[j]=a*(float)(.42*System.Math.Sin(phase)+.14*System.Math.Sin(phase*2)+(k==6||k==9?.38:.05)*(rng.NextDouble()-.5));
            }
            clips[k]=AudioClip.Create("fx"+k,n,1,22050,false);clips[k].SetData(data,0);
        }
        for(int k=0;k<guns.Length;k++)guns[k]=Shot("gun"+k,Voices[k],rng);
        for(int i=0;i<8;i++)channels[i]=gameObject.AddComponent<AudioSource>();
        channels[7].clip=clips[12];channels[7].loop=true;
    }
    static AudioClip Shot(string name,float[] v,System.Random rng){
        const int rate=22050;int n=(int)(v[0]*rate);var data=new float[n];double phase=0;float low=0,slow=0,peak=.001f;
        for(int j=0;j<n;j++){
            float t=(float)j/rate,end=1-(float)j/n;
            float noise=(float)rng.NextDouble()*2-1;
            low+=(noise-low)*Mathf.Lerp(.08f,v[2],Mathf.Exp(-t*38));      // the crack loses its brightness first
            slow+=(low-slow)*.12f;
            phase+=6.283185*v[1]*(.45+.55*System.Math.Exp(-t*22))/rate;
            float body=(float)System.Math.Sin(phase)*Mathf.Exp(-t*17)*.75f;
            data[j]=(low*Mathf.Exp(-t*30)*1.5f+slow*Mathf.Exp(-t*7)*v[3]*2.4f+body)*Mathf.Min(1,j/12f)*end;
            data[j]=data[j]/(1+Mathf.Abs(data[j]));
            peak=Mathf.Max(peak,Mathf.Abs(data[j]));
        }
        for(int j=0;j<n;j++)data[j]*=.8f/peak;
        var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(data,0);return clip;
    }
    public void Gun(int weapon,float level){Emit(guns[Voice[weapon]],level,0);}
    public void Bed(bool on,float level){
        var c=channels[7];c.volume=level;
        if(on&&!c.isPlaying)c.Play();
        if(!on&&c.isPlaying)c.Stop();
    }
    public void Play(int i,float level,float pan=0){
        Emit(clips[i],level,pan);
    }
    void Emit(AudioClip clip,float level,float pan){
        AudioSource c=channels[cursor++%7];c.clip=clip;c.volume=level;c.panStereo=Mathf.Clamp(pan,-1,1);c.Play();
    }
    void OnDestroy(){
        foreach(var clip in clips)if(clip)Destroy(clip);
        foreach(var clip in guns)if(clip)Destroy(clip);
    }
}
