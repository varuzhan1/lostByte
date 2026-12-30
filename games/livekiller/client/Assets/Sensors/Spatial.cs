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
    // Why the phone does not know its place: 1 it starts or finds the room again, 2 too fast, 3 nothing to hold on to, 4 dark.
    public int Trouble {get;private set;}
    float trackedAt=-99;
    // A short loss is not shown: the picture of the last moment is still right. A fast turn of the head is not a loss at once.
    // Only phones with LiDAR and only when GameConfig.relief is on: a net of the real room, furniture included. It stays in the memory of this phone
    // while the game runs, is never drawn, saved or sent. Everything works without it on the found planes.
    public bool relief;
    public bool Lost=>Spatial&&!Tracking&&Time.realtimeSinceStartup-trackedAt>(Trouble==2?1.2f:.35f);
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void LKSettings();
    [DllImport("__Internal")] static extern int LKThermal();
    public int Thermal=>LKThermal();
    public void OpenSettings()=>LKSettings();
    GameObject space,sessionObject;
    ARSession session;
    XROrigin origin;
    ARCameraManager capture;
    ARCameraBackground backdrop;
    ARPlaneManager planes;
    ARAnchorManager anchors;
    ARRaycastManager rays;
    const int ReliefLayer=29;
    ARMeshManager net;
    bool Relief=>net&&net.enabled&&net.meshes.Count>0;
    void OpenRelief(){
        if(!relief||net)return;
        try{
            var o=new GameObject("Relief");o.SetActive(false);o.transform.SetParent(space.transform,false);
            var piece=new GameObject("Relief piece"){layer=ReliefLayer};piece.transform.SetParent(o.transform,false);
            net=o.AddComponent<ARMeshManager>();net.meshPrefab=piece.AddComponent<MeshFilter>();piece.AddComponent<MeshCollider>();
            net.density=.25f;net.normals=net.tangents=net.textureCoordinates=net.colors=false;net.concurrentQueueSize=2;o.SetActive(true);      // without LiDAR it switches itself off
        }catch(System.Exception e){Debug.LogWarning("Relief: "+e.GetType().Name);if(net)Destroy(net.gameObject);net=null;}
    }
    // Something real stands between two points.
    public bool Screened(Vector3 from,Vector3 to)=>Relief&&Physics.Linecast(from,to,1<<ReliefLayer);
    static readonly System.Collections.Generic.List<ARRaycastHit> touched=new System.Collections.Generic.List<ARRaycastHit>();
    ARAnchor centerAnchor;
    Pose pin,link;      // where the anchor stands, and the middle of the game seen from it
    bool anchoring,haveBase;
    Pose start;      // where the game began, in the coordinates of ARKit: only the direction, never the tilt, so the floor stays level
    InputAction rotation;
    InputAction position;
    int run,centerId;
    public XRCameraIntrinsics Intrinsics {get;private set;}
    public bool HasIntrinsics {get;private set;}
    // The place and the direction of the player become the middle of the game. Called only for a new game or by the button of the player.
    public void Recenter(){
        centerId++;haveBase=false;known=0;
        if(centerAnchor&&anchors)anchors.TryRemoveAnchor(centerAnchor);
        centerAnchor=null;
    }
    // The next room: the middle of the game stays where it is, but from now on an anchor beside the player holds it.
    public void Hold(){
        if(!haveBase||!Read(out var now))return;
        start=Home;centerId++;if(centerAnchor&&anchors)anchors.TryRemoveAnchor(centerAnchor);centerAnchor=null;
        pin=new Pose(now.position,start.rotation);
        if(planes){known=planes.trackables.count;planes.enabled=Thermal<2;searchUntil=Time.realtimeSinceStartup+90;}
    }
    int known;
    // The surface behind the middle of the screen: only inside the outline that ARKit has really found.
    public bool Behind(Ray ray,out Vector3 at,out Vector3 across,out Rift.Place place){
        at=across=Vector3.zero;place=Rift.Place.Wall;
        if(!Sees)return false;
        // The relief also knows a sofa and a curtain, where no plane has been found.
        if(Relief&&Physics.Raycast(ray,out var solid,7,1<<ReliefLayer)){
            at=solid.point;across=solid.normal;if(Vector3.Dot(across,ray.direction)>0)across*=-1;
            place=across.y>.8f?Rift.Place.Floor:across.y<-.8f?Rift.Place.Ceiling:Rift.Place.Wall;return true;
        }
        if(!rays||!rays.Raycast(new Vector2(Screen.width*.5f,Screen.height*.5f),touched,TrackableType.PlaneWithinPolygon)||touched.Count==0)return false;
        var h=touched[0];if(h.distance>7||!(h.trackable is ARPlane p))return false;
        at=h.pose.position;across=p.normal;if(Vector3.Dot(across,ray.direction)>0)across*=-1;
        place=p.alignment==PlaneAlignment.HorizontalUp?Rift.Place.Floor:p.alignment==PlaneAlignment.HorizontalDown?Rift.Place.Ceiling:Rift.Place.Wall;return true;
    }
    // The room could not be recognised after a pause: start with a new map.
    public void Relearn(){if(Spatial&&session&&!Tracking)session.Reset();Recenter();}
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
                origin=space.AddComponent<XROrigin>();origin.CameraYOffset=0;
                origin.Camera=eye;
                origin.CameraFloorOffsetObject=offset;
                origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.NotSpecified;
                planes=space.AddComponent<ARPlaneManager>();
                planes.requestedDetectionMode=PlaneDetectionMode.Horizontal|PlaneDetectionMode.Vertical;
                anchors=space.AddComponent<ARAnchorManager>();rays=space.AddComponent<ARRaycastManager>();
                capture=gameObject.AddComponent<ARCameraManager>();
                capture.requestedFacingDirection=CameraFacingDirection.World;
                capture.requestedLightEstimation=LightEstimation.AmbientIntensity|LightEstimation.AmbientColor;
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
            planes.enabled=true;anchors.enabled=true;OpenRelief();if(net)net.enabled=true;searchUntil=Time.realtimeSinceStartup+90;
            rotation=new InputAction("View",InputActionType.Value,"<HandheldARInputDevice>/deviceRotation");
            position=new InputAction("Position",InputActionType.Value,"<HandheldARInputDevice>/devicePosition");
            rotation.Enable();position.Enable();trackedAt=Time.realtimeSinceStartup;
            Spatial=true;Application.onBeforeRender-=Late;Application.onBeforeRender+=Late;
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
        if(frame.lightEstimation.averageColorTemperature.HasValue){
            var c=Mathf.CorrelatedColorTemperatureToRGB(Mathf.Clamp(frame.lightEstimation.averageColorTemperature.Value,2500,9000));
            Warmth=Color.Lerp(Warmth,c/Mathf.Max(.01f,c.maxColorComponent),.1f);
        }
        if(!HasIntrinsics&&capture.TryGetIntrinsics(out var lens)){Intrinsics=lens;HasIntrinsics=true;}
        Tracking=rotation!=null&&ARSession.state==ARSessionState.SessionTracking;
        if(Tracking)trackedAt=Time.realtimeSinceStartup;
        var why=ARSession.notTrackingReason;
        Trouble=Tracking?0:why==NotTrackingReason.ExcessiveMotion?2:why==NotTrackingReason.InsufficientFeatures?3:why==NotTrackingReason.InsufficientLight?4:1;
        if(!Tracking||!Read(out var now))return;
        if(!haveBase){
            Vector3 ahead=now.rotation*Vector3.forward;
            if(Mathf.Abs(ahead.y)>.9f)ahead=now.rotation*Vector3.up*(ahead.y<0?1:-1);      // the phone looks at the floor or at the ceiling
            ahead.y=0;start=new Pose(now.position,Quaternion.LookRotation(ahead.normalized,Vector3.up));haveBase=true;pin=start;
        }
        if(!anchoring&&!centerAnchor&&Time.frameCount%30==0)Pin(run,centerId,pin);
        // The search is stopped when the room is known: it costs battery and heat.
        if(planes.enabled&&(planes.trackables.count>=known+24||Time.realtimeSinceStartup>searchUntil||Thermal>=2))planes.enabled=false;
        if(net&&net.enabled&&Thermal>=2)net.enabled=false;
    }
    float searchUntil;
    bool Read(out Pose pose){
        pose=new Pose(Vector3.zero,Quaternion.identity);
        if(rotation==null||position==null)return false;
        var q=rotation.ReadValue<Quaternion>();if(Quaternion.Dot(q,q)<.5f)return false;
        pose=new Pose(position.ReadValue<Vector3>(),q);return true;
    }
    // The anchor is a child of the origin, so its local pose is its place on the map of ARKit. The map gets better during the game:
    // the anchor moves with it and holds the flies where they are in the room.
    Pose Home=>centerAnchor&&centerAnchor.trackingState==TrackingState.Tracking?new Pose(centerAnchor.transform.localPosition+centerAnchor.transform.localRotation*link.position,centerAnchor.transform.localRotation*link.rotation):start;
    // The world of the game is the room: the origin of ARKit is moved once, then only the camera moves, exactly as the phone does.
    // No smoothing, no limits, nothing is added to the pose.
    public bool Drive(){
        if(!Spatial||!haveBase||!space||!Read(out var now))return false;
        Pose home=Home;var back=Quaternion.Inverse(Quaternion.Euler(0,home.rotation.eulerAngles.y,0));
        space.transform.SetPositionAndRotation(back*-home.position,back);
        transform.localPosition=now.position;transform.localRotation=now.rotation;
        return true;
    }
    void Late(){if(driven)Drive();}
    public bool driven;      // the game shows the room now
    public int Surfaces=>Spatial&&planes?planes.trackables.count:0;
    // Real planes in the frame of the game. Null while the phone does not know its own place.
    public System.Collections.Generic.List<Rift.Surface> Room(){
        if(!Spatial||!Tracking||!haveBase||!planes)return null;
        float floor=float.MaxValue;
        foreach(var p in planes.trackables)if(p.alignment==PlaneAlignment.HorizontalUp)floor=Mathf.Min(floor,p.transform.position.y);
        var list=new System.Collections.Generic.List<Rift.Surface>();
        foreach(var p in planes.trackables){
            if(p.subsumedBy||p.extents.x<.15f||p.extents.y<.15f)continue;
            Vector3 c=p.transform.TransformPoint(new Vector3(p.centerInPlaneSpace.x,0,p.centerInPlaneSpace.y)),a=p.transform.right*p.extents.x,b=p.transform.forward*p.extents.y;
            var kind=p.alignment==PlaneAlignment.HorizontalUp?c.y<floor+.25f?Rift.Place.Floor:Rift.Place.Table:p.alignment==PlaneAlignment.HorizontalDown?Rift.Place.Ceiling:Rift.Place.Wall;
            var piece=new Rift.Surface(kind,new double[]{c.x,c.y,c.z},new double[]{a.x,a.y,a.z},new double[]{b.x,b.y,b.z});
            var line=p.boundary;if(line.IsCreated&&line.Length>2){piece.edge=new double[line.Length*2];for(int i=0;i<line.Length;i++){piece.edge[i*2]=line[i].x-p.centerInPlaneSpace.x;piece.edge[i*2+1]=line[i].y-p.centerInPlaneSpace.y;}}
            list.Add(piece);
        }
        return list;
    }
    async void Pin(int id,int center,Pose at){
        anchoring=true;
        try{
            // AR Foundation takes the pose in the world of the game and turns it back by the origin.
            var o=origin.TrackablesParent;var result=await anchors.TryAddAnchorAsync(new Pose(o.TransformPoint(at.position),o.rotation*at.rotation));
            if(!this||!anchors||!result.status.IsSuccess())return;
            if(id==run&&center==centerId&&Spatial){var back=Quaternion.Inverse(at.rotation);link=new Pose(back*(start.position-at.position),back*start.rotation);centerAnchor=result.value;}
            else if(result.value)anchors.TryRemoveAnchor(result.value);
        }catch(System.Exception){/* A device without anchors can still track rotation. */}
        finally{anchoring=false;}
    }
    void CloseSpatial(){
        run++;Application.onBeforeRender-=Late;
        Spatial=Tracking=HasIntrinsics=false;
        if(!capture)return;
        rotation?.Dispose();position?.Dispose();rotation=position=null;
        capture.frameReceived-=OnFrame;
        if(planes)planes.enabled=false;
        if(net){net.DestroyAllMeshes();net.enabled=false;}
        if(anchors)anchors.enabled=false;
        if(backdrop)backdrop.enabled=false;
        capture.enabled=false;
        if(sessionObject)sessionObject.SetActive(false);
        // The place in the room is kept for a return to the same game.
        if(space){space.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);transform.localPosition=Vector3.zero;transform.localRotation=Quaternion.identity;}
        eye.ResetProjectionMatrix();eye.fieldOfView=60;eye.clearFlags=CameraClearFlags.SolidColor;
    }
#else
    public int Thermal=>0;
    public bool Screened(Vector3 from,Vector3 to)=>false;
    public int Surfaces=>stand==null?0:stand.Count;
    // Without a phone the tests move the camera and give the walls themselves.
    public System.Collections.Generic.List<Rift.Surface> stand;
    public System.Collections.Generic.List<Rift.Surface> Room()=>stand;
    public void Recenter(){}
    public void Relearn(){}
    public void Hold(){}
    public bool Behind(Ray ray,out Vector3 at,out Vector3 across,out Rift.Place place){
        at=across=Vector3.zero;place=Rift.Place.Wall;if(stand==null)return false;
        double best=7;Rift.Surface on=null;Vector3 o=ray.origin,d=ray.direction;
        foreach(var s in stand){double t=s.Hit(o.x,o.y,o.z,d.x,d.y,d.z);if(t>0&&t<best){best=t;on=s;}}
        if(on==null)return false;
        at=o+d*(float)best;across=new Vector3((float)on.nx,(float)on.ny,(float)on.nz);if(Vector3.Dot(across,d)>0)across*=-1;place=on.place;return true;
    }
    public bool driven;
    public bool Drive()=>Spatial;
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
