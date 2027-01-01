using UnityEngine;

public enum Haptic { Light, Heavy, Switch, Reload, Event, Round, Victory, Bite, Warn, Slap, Poison, Nest, Stage, Clean, Core, Kick }

// Single taps only: they never merge into one long vibration.
public sealed class HapticFeedbackController {
    public const float Gap=.07f;
    static readonly float[] strength={.55f,.95f,.45f,.65f,.75f,.8f,1,1,.40f,.70f,.50f,.90f,.70f,1,.60f,.85f};
    static readonly int[] style={0,2,0,1,2,1,3,4,0,0,1,2,1,3,2,1};      // light, medium, heavy, success, sting
    // The end of a round over a wound, a wound over a warning, a warning over the shots, the shots over the rest.
    static readonly int[] rank={1,1,0,0,1,0,4,3,2,1,2,2,2,4,1,2};
    static readonly float[] scale={0,.45f,.75f,1};
    public int level=2;
    public int Count {get;private set;}
    float next,wound;
    int holds;
    // A bite is always felt clearly: even the weak setting gives more than half of the full power.
    static readonly float[] sting={0,.6f,.85f,1};
    public static float Power(Haptic kind,int level)=>kind==Haptic.Bite?sting[Mathf.Clamp(level,0,3)]:strength[(int)kind]*scale[Mathf.Clamp(level,0,3)];
    public bool Play(Haptic kind){
        float now=Time.unscaledTime;int own=rank[(int)kind];
        if(level<=0||now<next&&own<=holds&&kind!=Haptic.Bite)return false;
        next=now+(kind==Haptic.Bite?.32f:Gap);holds=own;Count++;
        Tap(style[(int)kind],Power(kind,level));
        return true;
    }
    // How hard a wound feels: the last health and big losses are stronger.
    public static int DamageStyle(int amount,int remaining)=>remaining<=15||amount>=20?2:amount>=10?1:0;
    public bool Damage(int before,int after){
        int amount=before-Mathf.Max(0,after);float now=Time.unscaledTime;
        if(level<=0||amount<=0||now<wound)return false;
        int style=DamageStyle(amount,after);wound=now+.11f;next=now+.32f;holds=3;Count++;
        Tap(4+style,Mathf.Min(1,sting[Mathf.Clamp(level,0,3)]*(.85f+.15f*style)));
        return true;
    }
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LKImpact(int style,float power);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LKHapticsStart();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LKHapticsState();
    // 0: no vibration motor, 1: not started, 2: ready, 3: the last pattern was played, 4: an error, the simple buzz is used
    public static int State=>LKHapticsState();
    public static void Prepare()=>LKHapticsStart();
    static void Tap(int kind,float power)=>LKImpact(kind,power);
#else
    public static int State=>0;
    public static void Prepare(){}
    static void Tap(int kind,float power){
#if UNITY_ANDROID && !UNITY_EDITOR
        if(kind>=2&&power>.5f)Handheld.Vibrate();
#endif
    }
#endif
}
