using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using UnityEngine.Apple.ReplayKit;
#endif

// The screen recorder of iOS (ReplayKit). On other systems there is none, and the game shows no button for it.
public static class Recorder {
#if UNITY_IOS && !UNITY_EDITOR
    public static bool Able=>ReplayKit.APIAvailable;
    public static bool On=>ReplayKit.isRecording;
    public static bool Ready=>ReplayKit.recordingAvailable;
    public static void Start(){if(!On)ReplayKit.StartRecording(false,false);}
    public static void Stop(){if(On)ReplayKit.StopRecording();}
    public static void Preview(){if(Ready)ReplayKit.Preview();}
    public static void Discard(){if(Ready)ReplayKit.Discard();}
#else
    public static bool Able=>false;
    public static bool On=>false;
    public static bool Ready=>false;
    public static void Start(){}
    public static void Stop(){}
    public static void Preview(){}
    public static void Discard(){}
#endif
}
