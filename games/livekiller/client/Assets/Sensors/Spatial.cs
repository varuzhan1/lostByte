using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.InputSystem;

#endif

public sealed partial class Feed {
    public bool AllowSpatial=true;
    public bool Spatial {get;private set;}
    public bool Tracking {get;private set;}
    public Quaternion Attitude {get;private set;}=Quaternion.identity;
    public Vector3 Moved {get;private set;}      // steps of the player from the place where the view was centred, metres
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void LKSettings();
    [DllImport("__Internal")] static extern int LKThermal();
    public int Thermal=>LKThermal();
    public void OpenSettings()=>LKSettings();
    GameObject space,sessionObject;
    ARSession session;
    ARCameraManager capture;
    ARCameraBackground backdrop;
    ARPlaneManager planes;
    ARAnchorManager anchors;
    ARAnchor centerAnchor;
    bool anchoring,haveBase;
    Quaternion basis;
    Vector3 start;
    InputAction rotation;
    InputAction position;
    int run,centerId;
    public XRCameraIntrinsics Intrinsics {get;private set;}
    public bool HasIntrinsics {get;private set;}
    public void Recenter(){
        centerId++;haveBase=false;Attitude=Quaternion.identity;Moved=Vector3.zero;
        if(centerAnchor&&anchors)anchors.TryRemoveAnchor(centerAnchor);
        centerAnchor=null;
    }
    IEnumerator OpenSpatial(){
        int id=++run;
        var manager=XRGeneralSettings.Instance?.Manager;
        if(!manager)yield break;
        // Not as a nested coroutine: an exception inside one would leave the camera waiting for ever, without the plain picture as a fallback.
        if(!manager.isInitializationComplete)try{manager.InitializeLoaderSync();}catch(System.Exception e){Debug.LogWarning("ARKit: "+e.GetType().Name);}
        if(!manager.activeLoader||id!=run||paused||!wanted)yield break;
        if(ARSession.state==ARSessionState.None)yield return ARSession.CheckAvailability();
        if(ARSession.state==ARSessionState.Unsupported||id!=run||paused||!wanted)yield break;
        try{
            if(!space){
                space=new GameObject("Arena origin");
                var offset=new GameObject("Arena offset");
                offset.transform.SetParent(space.transform,false);
                transform.SetParent(offset.transform,false);
                var origin=space.AddComponent<XROrigin>();
                origin.Camera=eye;
                origin.CameraFloorOffsetObject=offset;
                origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.NotSpecified;
                planes=space.AddComponent<ARPlaneManager>();
                planes.requestedDetectionMode=PlaneDetectionMode.Horizontal|PlaneDetectionMode.Vertical;
                anchors=space.AddComponent<ARAnchorManager>();
                capture=gameObject.AddComponent<ARCameraManager>();
                capture.requestedFacingDirection=CameraFacingDirection.World;
                capture.requestedLightEstimation=LightEstimation.AmbientIntensity;
                // No AROcclusionManager: with it a phone with LiDAR hides every fly that is farther than the real wall or curtain.
                backdrop=gameObject.AddComponent<ARCameraBackground>();
                sessionObject=new GameObject("Arena tracking");
                sessionObject.SetActive(false);
                sessionObject.AddComponent<ARInputManager>();
                session=sessionObject.AddComponent<ARSession>();
                session.matchFrameRateRequested=false;
            }
            capture.frameReceived+=OnFrame;
            sessionObject.SetActive(true);
            capture.enabled=true;backdrop.enabled=true;
            planes.enabled=true;anchors.enabled=true;searchUntil=Time.realtimeSinceStartup+45;
            rotation=new InputAction("View",InputActionType.Value,"<HandheldARInputDevice>/deviceRotation");
            position=new InputAction("Position",InputActionType.Value,"<HandheldARInputDevice>/devicePosition");
            rotation.Enable();position.Enable();haveBase=false;
            Spatial=true;
        }catch(System.Exception){CloseSpatial();}
        float timeout=Time.realtimeSinceStartup+5;
        while(id==run&&Spatial&&!Live&&Time.realtimeSinceStartup<timeout)yield return null;
        if(id==run&&!Live)CloseSpatial();
    }
    void OnFrame(ARCameraFrameEventArgs frame){
        if(!Spatial)return;
        lastFrame=Time.realtimeSinceStartup;
        if(frame.lightEstimation.averageBrightness.HasValue)
            Light=Mathf.Lerp(Light,Mathf.Clamp01(frame.lightEstimation.averageBrightness.Value),.18f);
        if(!HasIntrinsics&&capture.TryGetIntrinsics(out var lens)){Intrinsics=lens;HasIntrinsics=true;}
        Tracking=rotation!=null&&ARSession.state==ARSessionState.SessionTracking;
        if(!Tracking){haveBase=false;return;}
        Quaternion q=rotation.ReadValue<Quaternion>();
        if(Quaternion.Dot(q,q)<.5f){Tracking=false;return;}
        Vector3 at=position==null?Vector3.zero:position.ReadValue<Vector3>();
        if(!haveBase){basis=Quaternion.Inverse(q);start=at;haveBase=true;}
        Pose home=Home;
        Attitude=Quaternion.Inverse(home.rotation)*q;
        Moved=Vector3.ClampMagnitude(Quaternion.Inverse(home.rotation)*(at-home.position),1.5f);
        if(position!=null&&!anchoring&&!centerAnchor&&Time.frameCount%30==0)Pin(run,centerId,start,Quaternion.Inverse(basis));
        // The search is stopped when the room is known: it costs battery and heat.
        if(planes.enabled&&(planes.trackables.count>=10||Time.realtimeSinceStartup>searchUntil||Thermal>=2))planes.enabled=false;
    }
    float searchUntil;
    Pose Home=>centerAnchor&&centerAnchor.trackingState==TrackingState.Tracking?new Pose(centerAnchor.transform.position,centerAnchor.transform.rotation):new Pose(start,Quaternion.Inverse(basis));
    public int Surfaces=>Spatial&&planes?planes.trackables.count:0;
    // Real planes in the frame of the game. Null while the phone does not know its own place.
    public System.Collections.Generic.List<Rift.Surface> Room(){
        if(!Spatial||!Tracking||!haveBase||!planes)return null;
        Pose home=Home;var back=Quaternion.Inverse(home.rotation);
        float floor=float.MaxValue;
        foreach(var p in planes.trackables)if(p.alignment==PlaneAlignment.HorizontalUp)floor=Mathf.Min(floor,p.center.y);
        var list=new System.Collections.Generic.List<Rift.Surface>();
        foreach(var p in planes.trackables){
            if(p.subsumedBy||p.extents.x<.15f||p.extents.y<.15f)continue;
            var kind=p.alignment==PlaneAlignment.HorizontalUp?p.center.y<floor+.25f?Rift.Place.Floor:Rift.Place.Table:p.alignment==PlaneAlignment.HorizontalDown?Rift.Place.Ceiling:Rift.Place.Wall;
            Vector3 c=back*(p.center-home.position),a=back*(p.transform.right*p.extents.x),b=back*(p.transform.forward*p.extents.y);
            list.Add(new Rift.Surface(kind,new double[]{c.x,c.y,c.z},new double[]{a.x,a.y,a.z},new double[]{b.x,b.y,b.z}));
        }
        return list;
    }
    async void Pin(int id,int center,Vector3 p,Quaternion q){
        anchoring=true;
        try{
            var result=await anchors.TryAddAnchorAsync(new Pose(p,q));
            if(!this||!anchors||!result.status.IsSuccess())return;
            if(id==run&&center==centerId&&Spatial)centerAnchor=result.value;
            else if(result.value)anchors.TryRemoveAnchor(result.value);
        }catch(System.Exception){/* A device without anchors can still track rotation. */}
        finally{anchoring=false;}
    }
    void CloseSpatial(){
        run++;
        Spatial=Tracking=HasIntrinsics=false;
        if(!capture)return;
        rotation?.Dispose();position?.Dispose();rotation=position=null;
        capture.frameReceived-=OnFrame;
        Recenter();
        if(planes)planes.enabled=false;
        if(anchors)anchors.enabled=false;
        if(backdrop)backdrop.enabled=false;
        capture.enabled=false;
        if(sessionObject)sessionObject.SetActive(false);
        eye.ResetProjectionMatrix();eye.fieldOfView=60;eye.clearFlags=CameraClearFlags.SolidColor;
    }
#else
    public int Thermal=>0;
    public int Surfaces=>0;
    public System.Collections.Generic.List<Rift.Surface> Room()=>null;
    public void Recenter(){}
    void CloseSpatial(){}
    public void OpenSettings(){
#if UNITY_ANDROID && !UNITY_EDITOR
        using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
        using(var uri=new AndroidJavaClass("android.net.Uri"))
        using(var data=uri.CallStatic<AndroidJavaObject>("parse","package:"+Application.identifier))
        using(var intent=new AndroidJavaObject("android.content.Intent","android.settings.APPLICATION_DETAILS_SETTINGS",data))
            activity.Call("startActivity",intent);
#endif
    }
#endif
}
