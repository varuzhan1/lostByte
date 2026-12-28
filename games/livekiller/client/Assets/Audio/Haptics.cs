using UnityEngine;

public enum Haptic { Light, Heavy, Switch, Reload, Event, Round, Victory, Bite }

// Single taps only: they never merge into one long vibration.
public sealed class HapticFeedbackController {
    public const float Gap=.07f;
    static readonly float[] strength={.55f,.95f,.45f,.65f,.75f,.8f,1,1};
    static readonly int[] style={0,2,0,1,2,1,3,4};      // light, medium, heavy, success, sting
    static readonly float[] scale={0,.45f,.75f,1};
    public int level=2;
    public int Count {get;private set;}
    float next;
    // A bite is always felt clearly: even the weak setting gives more than half of the full power.
    static readonly float[] sting={0,.6f,.85f,1};
    public static float Power(Haptic kind,int level)=>kind==Haptic.Bite?sting[Mathf.Clamp(level,0,3)]:strength[(int)kind]*scale[Mathf.Clamp(level,0,3)];
    public bool Play(Haptic kind){
        if(level<=0||Time.unscaledTime<next&&kind!=Haptic.Bite)return false;
        next=Time.unscaledTime+Gap;Count++;
        Tap(style[(int)kind],Power(kind,level));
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
