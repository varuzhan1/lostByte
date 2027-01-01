using UnityEngine;

// What the camera of the phone does to a picture, done to the creatures too: soft edges, noise, a smear in a quick turn, no pure black.
// Noise and shutter are those that ARKit tells about its own picture. The look of the weapon, the buttons and the pages does not change.
public static class RoomLens
{
    public struct Video { public float noise, shutter, light, wide; }      // 0..1 or below 0 when unknown; seconds; 0..1; points of the video along the screen
    public struct Look { public float noise, black, point, blur, open; }
    // Everything that needs no camera, so it can be checked: from the numbers of a video to the numbers of the shaders.
    public static Look Judge(Video v,float screen,float dt)
    {
        Look k; float dark=1-Mathf.Clamp01(v.light);
        // Without a word from the phone a dark room is a noisy one.
        k.noise=.018f+.075f*(v.noise>=0?Mathf.Clamp01(v.noise):dark*dark*.6f);
        k.black=.030f+.035f*dark;
        k.point=Mathf.Clamp(v.wide>0&&screen>0?screen/v.wide:1.3f,1,3);
        k.blur=Mathf.Clamp((float)System.Math.Log(k.point,2)*.8f+.2f,.2f,1.4f);
        float open=v.shutter>0?v.shutter:Mathf.Lerp(1/120f,1/30f,dark); k.open=dt>1e-4f?Mathf.Clamp01(open/dt):0;
        return k;
    }
#if UNITY_5_3_OR_NEWER
    static readonly int Main=Shader.PropertyToID("_Lens"), More=Shader.PropertyToID("_LensMore"), Part=Shader.PropertyToID("_LensRect");
    static MeshRenderer glass; static Mesh pane;      // one sheet over the creatures; without them it is not drawn and costs nothing
    static Matrix4x4 was; static Vector3 at; static bool known; static float show, noise; static int beat, frame=-1;
    static void Open()
    {
        var look=Resources.Load<Shader>("RoomLens"); var o=new GameObject("Lens"); glass=o.AddComponent<MeshRenderer>(); glass.sharedMaterial=new Material(look);
        glass.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; glass.receiveShadows=false;
        if(!pane) pane=new Mesh { name="Lens", vertices=new[]{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,1,0),new Vector3(0,1,0)}, triangles=new[]{0,1,2,0,2,3}, bounds=new Bounds(Vector3.zero,Vector3.one*1e4f) };
        o.AddComponent<MeshFilter>().sharedMesh=pane;
    }
    public static float Shown => show;
    // Every frame. on: a real video stands behind the creatures and the phone has strength for it; now: without a slow change, the page is another one.
    public static void Step(Camera eye,bool on,bool now,Video v,Rect seen,float dt)
    {
        if(frame==Time.frameCount) return; frame=Time.frameCount;
        show=now&&!on?0:Mathf.MoveTowards(show,on?1:0,dt*1.5f);
        if(show<=0||!eye) { known=false; if(glass) glass.enabled=false; Shader.SetGlobalVector(Main,Vector4.zero); return; }
        var k=Judge(v,Mathf.Max(Screen.width,Screen.height),dt); noise=noise<=0?k.noise:Mathf.Lerp(noise,k.noise,1-Mathf.Exp(-2*dt));
        var m=eye.projectionMatrix*eye.worldToCameraMatrix; var p=eye.transform.position;
        // The map of the room was corrected: that is a jump, not a move of the hand.
        if(!known||(p-at).sqrMagnitude>.09f||dt>.12f) was=m;
        // The slide of a thing at the usual distance; a turn moves all of them alike.
        var far=eye.transform.TransformPoint(0,0,1.5f); Vector2 way=(m.MultiplyPoint(far)-was.MultiplyPoint(far))*(.5f*k.open*show); way=Vector2.ClampMagnitude(way*.5f,.007f);      // less than a real camera: the player still has to aim
        was=m; at=p; known=true; if(!glass) Open(); glass.enabled=seen.width>0&&seen.height>0; Shader.SetGlobalVector(Part,new Vector4(seen.xMin,seen.yMin,seen.xMax,seen.yMax)); beat=(beat+1)%61;
        Shader.SetGlobalVector(Main,new Vector4(show,noise,k.black,k.point)); Shader.SetGlobalVector(More,new Vector4(k.blur,beat,way.x,way.y));
    }
#else
    public static float Shown => 0;
    public static void Step(Camera eye,bool on,bool now,Video v,Rect seen,float dt) { }
#endif
}
