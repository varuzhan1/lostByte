using UnityEngine;
public class Foley:MonoBehaviour {
    readonly AudioClip[] clips=new AudioClip[14];
    readonly AudioSource[] channels=new AudioSource[8];
    int cursor;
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
        for(int i=0;i<8;i++)channels[i]=gameObject.AddComponent<AudioSource>();
        channels[7].clip=clips[12];channels[7].loop=true;
    }
    public void Bed(bool on,float level){
        var c=channels[7];c.volume=level;
        if(on&&!c.isPlaying)c.Play();
        if(!on&&c.isPlaying)c.Stop();
    }
    public void Play(int i,float level,float pan=0){
        AudioSource c=channels[cursor++%7];c.clip=clips[i];c.volume=level;c.panStereo=Mathf.Clamp(pan,-1,1);c.Play();
    }
    void OnDestroy(){
        foreach(var clip in clips)if(clip)Destroy(clip);
    }
}
