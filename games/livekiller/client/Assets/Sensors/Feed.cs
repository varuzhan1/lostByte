using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

[RequireComponent(typeof(Camera))]
public sealed partial class Feed : MonoBehaviour
{
    // The preview on a computer has no printed tags: PreviewStand moves one through the virtual hall.
    public bool StandVisible, StandLocked;
    // Test doubles. They do not exist in the program that the player gets: there only a working camera opens the game.
#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
    public bool Simulated { get; set; }      // a duel with a drawn tag
    public bool Stand { get; set; }          // a solo game before a still camera
#else
    public bool Simulated => false;
    public bool Stand => false;
#endif
    // The room is seen now and the phone knows its place in it. A permission alone is not enough.
    public bool Sees => Stand || Live && Spatial && Tracking;
    public bool Failed { get; private set; }      // there is a permission but no augmented reality

    public Vector2 TagPoint { get; private set; }      // place of the tag in the picture, -1..1
    public bool Live { get { return Simulated || (Spatial || stream != null && stream.isPlaying) && Time.realtimeSinceStartup - lastFrame < .6f; } }
    public bool Denied { get; private set; }
    public bool Asking { get; private set; }      // the system asks for the permission now
    public bool Calibrated { get { return Simulated ? opponent != 0 : track.Calibrated; } }
    public bool Visible { get { return Simulated ? StandVisible : Live && track.Visible(Time.realtimeSinceStartup); } }
    public bool Locked { get { return Simulated ? StandLocked : Live && track.Locked(Time.realtimeSinceStartup); } }
    public float Light { get; private set; } = .5f;
    // What the phone says about its own picture: noise from 0 to 1 (below 0: unknown), how long the shutter is open (seconds), points of the video along its long side.
    public float Noise { get; private set; } = -1;
    public float Shutter { get; private set; }
    public float VideoWide { get; private set; }
    public Color Warmth { get; private set; } = Color.white;      // the colour of the lamps in the room
    public int Opponent
    {
        get { return opponent; }
        set { if (opponent != value) { opponent = value; ResetTracking(); } }
    }

    [Range(25,160)] public int minimumContrast = 46;
    [Range(3,15)] public int scanRate = 10;
    public IMarkerProvider Provider = new SquareTags();

    bool wanted, paused, starting;
    int opponent, generation, pendingGeneration;
    float lastFrame = -1, nextScan, pendingTime;
    Camera eye;
    WebCamTexture stream;
    Material background;
    Mesh plane;
    MeshRenderer surface;
    Color32[] pixels;
    byte[] gray;
    readonly TagTrack track = new TagTrack();
    Task<Sample> pending;

    struct Sample { public TagReading Tag; public float Level; public int Width, Height; }

    void Awake()
    {
        eye = GetComponent<Camera>();
        var quad = new GameObject("Rear camera plane");
        quad.transform.SetParent(transform, false);
        plane = new Mesh {
            vertices = new[] {
                new Vector3(-.5f,-.5f,0), new Vector3(.5f,-.5f,0),
                new Vector3(.5f,.5f,0), new Vector3(-.5f,.5f,0)
            },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
            triangles = new[] { 0,2,1, 0,3,2 }
        };
        quad.AddComponent<MeshFilter>().sharedMesh = plane;
        surface = quad.AddComponent<MeshRenderer>();
        surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.enabled = false;
        background = new Material(Resources.Load<Shader>("ArenaBackdrop"));
        surface.sharedMaterial = background;
    }

    public void StartFeed()
    {
        wanted = true;
        if (Simulated) return;
        if (!paused && !starting && !Spatial && stream == null && isActiveAndEnabled)
            StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        starting = true;
        Denied = Failed = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            var callbacks = new PermissionCallbacks();
            bool done = false;
            callbacks.PermissionGranted += _ => done = true;
            callbacks.PermissionDenied += _ => done = true;
            Permission.RequestUserPermission(Permission.Camera, callbacks);
            float deadline = Time.realtimeSinceStartup + 45;
            while (!done && wanted && Time.realtimeSinceStartup < deadline) yield return null;
            Denied = !Permission.HasUserAuthorizedPermission(Permission.Camera);
        }
#else
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            { Asking = true; yield return Application.RequestUserAuthorization(UserAuthorization.WebCam); Asking = false; }
        Denied = !Application.HasUserAuthorization(UserAuthorization.WebCam);
#endif
        if (Denied || !wanted || paused) { starting=false; yield break; }
#if UNITY_IOS && !UNITY_EDITOR
        if(AllowSpatial){
            // A solo game lives only in the real room: a plain picture of the camera does not replace it.
            yield return OpenSpatial();
            starting=false;Failed=!Spatial&&wanted&&!paused;yield break;
        }
#else
        if(AllowSpatial){starting=false;Failed=true;yield break;}
#endif
        starting = false;
        foreach (var device in WebCamTexture.devices)
        {
            // Phones use only the rear camera; a computer often calls its only camera a front one.
            if (device.isFrontFacing && Application.isMobilePlatform) continue;
            stream = new WebCamTexture(device.name, 960, 540, 30);
            background.mainTexture = stream;
            stream.Play();
            yield break;
        }
        Denied = true;
    }

    void ResetTracking()
    {
        generation++;
        track.Reset();
        nextScan = -1;
    }

    public void StopFeed()
    {
        wanted = false;
        Close();
    }

    void Close()
    {
        CloseSpatial();
        ResetTracking();
        lastFrame = -1;
        if (surface != null) surface.enabled = false;
        if (background != null) background.mainTexture = null;
        if (stream != null)
        {
            stream.Stop();
            Destroy(stream);
            stream = null;
        }
        if (pending == null) pixels = null;
    }

    void OnApplicationPause(bool state)
    {
        paused = state;
        if (paused) Close();
        else if (wanted) StartFeed();
    }
    void OnDisable() { StopFeed(); StopAllCoroutines(); starting = false; }
    void OnDestroy()
    {
        if (surface != null) Destroy(surface.gameObject);
        if (plane != null) Destroy(plane);
        if (background != null) Destroy(background);
    }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (pending != null && pending.IsCompleted)
        {
            if (pending.IsFaulted)
            {
                Debug.LogWarning(pending.Exception.GetBaseException().GetType().Name);
                ResetTracking();
            }
            else if (pendingGeneration == generation && now - pendingTime < .2f)
            {
                var frame = pending.Result;
                Light = Mathf.Lerp(Light, frame.Level, .23f);
                track.Push(frame.Tag, pendingTime, now);
                if (frame.Tag.Visible) TagPoint = new Vector2(frame.Tag.X*2/frame.Width-1, frame.Tag.Y*2/frame.Height-1) * (stream != null && stream.videoRotationAngle == 180 ? -1 : 1);
            }
            pending = null;
            if (stream == null) pixels = null;
        }
        if (stream == null) return;
        if (stream.didUpdateThisFrame && stream.width > 32) lastFrame = now;
        surface.enabled = Live;
        if (!Live) return;

        int w = stream.width, h = stream.height;
        int angle = stream.videoRotationAngle;
        float radians = angle * Mathf.Deg2Rad;
        float ratio = angle % 180 == 0 ? (float)w/h : (float)h/w;
        float x = Mathf.Min(1f, eye.aspect/ratio), y = Mathf.Min(1f, ratio/eye.aspect);
        background.SetVector("_Crop", new Vector4(x,y,Mathf.Cos(radians),Mathf.Sin(radians)));
        background.SetFloat("_Flip", stream.videoVerticallyMirrored ? -1 : 1);
        float z = (eye.nearClipPlane + eye.farClipPlane) * .5f;
        float height = 2*z*Mathf.Tan(eye.fieldOfView*.5f*Mathf.Deg2Rad);
        surface.transform.localPosition = Vector3.forward*z;
        surface.transform.localScale = new Vector3(height*eye.aspect,height,1);

        // Only one worker. Never read from or mutate the same pixel buffer concurrently.
        if (!stream.didUpdateThisFrame || pending != null || now < nextScan) return;
        int id = opponent, contrast = minimumContrast;
        nextScan = now + (id == 0 ? .5f : 1f/scanRate);
        if (pixels == null || pixels.Length != w*h) pixels = new Color32[w*h];
        var source = pixels = stream.GetPixels32(pixels);
        int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(w,h)/640f));
        int nw = w/step, nh = h/step;
        if (gray == null || gray.Length != nw*nh) gray = new byte[nw*nh];
        var luma = gray;
        var provider = Provider;
        pendingTime = now;
        pendingGeneration = generation;
        pending = Task.Run(() => {
            long total = 0;
            for (int row = 0; row < nh; row++)
            for (int col = 0; col < nw; col++)
            {
                var color = source[(row*step + step/2)*w + col*step + step/2];
                int level = (color.r*77 + color.g*150 + color.b*29) >> 8;
                luma[row*nw+col] = (byte)level;
                total += level;
            }
            // Both the aspect-fill crop and the glyphs preserve the optical center.
            Array.Clear(source,0,source.Length);
            try
            {
                var tag = id == 0 ? default(TagReading) : provider.Read(luma,nw,nh,id,contrast);
                return new Sample { Tag = tag, Level = total/(255f*nw*nh), Width = nw, Height = nh };
            }
            finally { Array.Clear(luma,0,luma.Length); }
        });
    }
}
