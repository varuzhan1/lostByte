// A small stand-in for the Unity API used by the client, only for checks on a computer without Unity.
// It compiles the real client files, runs their frame loop and records what they draw.
// It does not prove that Unity, the shaders, ARKit or a phone work.
#pragma warning disable
using System;using System.Collections;using System.Collections.Generic;using System.Linq;using System.Reflection;
namespace UnityEngine {
public struct Vector2 {
    public float x,y;public Vector2(float a,float b){x=a;y=b;}
    public static Vector2 zero=>new Vector2();public static Vector2 one=>new Vector2(1,1);public static Vector2 right=>new Vector2(1,0);public static Vector2 up=>new Vector2(0,1);
    public float magnitude=>MathF.Sqrt(x*x+y*y);
    public static Vector2 operator+(Vector2 a,Vector2 b)=>new Vector2(a.x+b.x,a.y+b.y);public static Vector2 operator-(Vector2 a,Vector2 b)=>new Vector2(a.x-b.x,a.y-b.y);
    public static Vector2 operator*(Vector2 a,float f)=>new Vector2(a.x*f,a.y*f);public static Vector2 operator/(Vector2 a,float f)=>new Vector2(a.x/f,a.y/f);
    public static Vector2 Lerp(Vector2 a,Vector2 b,float t){t=Mathf.Clamp01(t);return a+(b-a)*t;}
    public static Vector2 ClampMagnitude(Vector2 v,float m)=>v.magnitude>m?v*(m/v.magnitude):v;
    public static implicit operator Vector2(Vector3 v)=>new Vector2(v.x,v.y);public static implicit operator Vector3(Vector2 v)=>new Vector3(v.x,v.y,0);
}
public struct Vector3 {public static Vector3 ProjectOnPlane(Vector3 v,Vector3 n)=>v-n*(Dot(v,n)/Mathf.Max(1e-9f,Dot(n,n)));public void Normalize(){this=normalized;}public static bool operator==(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<1e-10f;public static bool operator!=(Vector3 a,Vector3 b)=>!(a==b);public override bool Equals(object o)=>o is Vector3 v&&x==v.x&&y==v.y&&z==v.z;public override int GetHashCode()=>0;
    public float x,y,z;public Vector3(float a,float b,float c=0){x=a;y=b;z=c;}
    public static Vector3 zero=>new Vector3();public static Vector3 one=>new Vector3(1,1,1);public static Vector3 up=>new Vector3(0,1,0);public static Vector3 down=>new Vector3(0,-1,0);
    public static Vector3 right=>new Vector3(1,0,0);public static Vector3 forward=>new Vector3(0,0,1);
    public float sqrMagnitude=>x*x+y*y+z*z;public float magnitude=>MathF.Sqrt(sqrMagnitude);public Vector3 normalized=>magnitude>1e-5f?this/magnitude:zero;
    public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);public static Vector3 operator-(Vector3 a)=>a*-1;
    public static Vector3 operator*(Vector3 a,float f)=>new Vector3(a.x*f,a.y*f,a.z*f);public static Vector3 operator*(float f,Vector3 a)=>a*f;public static Vector3 operator/(Vector3 a,float f)=>a*(1/f);
    public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;public static Vector3 Cross(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
    public static Vector3 ClampMagnitude(Vector3 v,float m)=>v.magnitude>m?v*(m/v.magnitude):v;
    public static Vector3 Lerp(Vector3 a,Vector3 b,float t){t=Mathf.Clamp01(t);return a+(b-a)*t;}
    public static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;public static Vector3 Scale(Vector3 a,Vector3 b)=>new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);
    // The formula Unity documents for SmoothDamp (Game Programming Gems 4, 1.10).
    public static Vector3 SmoothDamp(Vector3 c,Vector3 target,ref Vector3 v,float time,float maxSpeed,float dt){
        time=Math.Max(.0001f,time);float w=2/time,k=w*dt,e=1/(1+k+.48f*k*k+.235f*k*k*k);
        var d=c-target;float max=maxSpeed*time;if(d.magnitude>max)d=d*(max/d.magnitude);
        var goal=target;target=c-d;var tmp=(v+d*w)*dt;v=(v-tmp*w)*e;var o=target+(d+tmp)*e;
        if(Dot(goal-c,o-goal)>0){o=goal;v=(o-goal)/dt;}return o;}
}
public struct Vector4 {public float x,y,z,w;public static implicit operator Vector4(Vector3 v)=>new Vector4(v.x,v.y,v.z,0);public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}public static float Distance(Vector4 a,Vector4 b)=>(float)System.Math.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z)+(a.w-b.w)*(a.w-b.w));}
public struct Quaternion {
    public float x,y,z,w;public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
    public static Quaternion identity=>new Quaternion(0,0,0,1);public static float Angle(Quaternion a,Quaternion b){float d=MathF.Abs(a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w);return d>.999999f?0:2*MathF.Acos(MathF.Min(1,d))*Mathf.Rad2Deg;}
    public static Quaternion AngleAxis(float deg,Vector3 a){a=a.normalized;float h=deg*Mathf.Deg2Rad/2,s=MathF.Sin(h);return new Quaternion(a.x*s,a.y*s,a.z*s,MathF.Cos(h));}
    public static Quaternion Euler(float x,float y,float z)=>AngleAxis(y,Vector3.up)*AngleAxis(x,Vector3.right)*AngleAxis(z,Vector3.forward);
    public static Quaternion operator*(Quaternion a,Quaternion b)=>new Quaternion(a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y,a.w*b.y+a.y*b.w+a.z*b.x-a.x*b.z,a.w*b.z+a.z*b.w+a.x*b.y-a.y*b.x,a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z);
    public static Vector3 operator*(Quaternion q,Vector3 v){var u=new Vector3(q.x,q.y,q.z);var t=2*Vector3.Cross(u,v);return v+q.w*t+Vector3.Cross(u,t);}
    public static Quaternion Inverse(Quaternion q)=>new Quaternion(-q.x,-q.y,-q.z,q.w);public static float Dot(Quaternion a,Quaternion b)=>a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w;
    static Quaternion N(Quaternion q){float m=1/MathF.Sqrt(Dot(q,q));return new Quaternion(q.x*m,q.y*m,q.z*m,q.w*m);}
    public static Quaternion Slerp(Quaternion a,Quaternion b,float t){t=Mathf.Clamp01(t);float d=Dot(a,b);if(d<0){b=new Quaternion(-b.x,-b.y,-b.z,-b.w);d=-d;}
        float p=1-t,q=t;if(d<.9995f){float o=MathF.Acos(d),s=MathF.Sin(o);p=MathF.Sin((1-t)*o)/s;q=MathF.Sin(t*o)/s;}return N(new Quaternion(a.x*p+b.x*q,a.y*p+b.y*q,a.z*p+b.z*q,a.w*p+b.w*q));}
    public static Quaternion FromToRotation(Vector3 a,Vector3 b){a=a.normalized;b=b.normalized;float d=Vector3.Dot(a,b);if(d<-.99999f)return AngleAxis(180,Math.Abs(a.x)<.9f?Vector3.Cross(a,Vector3.right):Vector3.Cross(a,Vector3.up));
        var c=Vector3.Cross(a,b);return N(new Quaternion(c.x,c.y,c.z,1+d));}
    public static Quaternion LookRotation(Vector3 f){f=f.normalized;float yaw=MathF.Atan2(f.x,f.z)*Mathf.Rad2Deg,pitch=-MathF.Asin(f.y)*Mathf.Rad2Deg;return Euler(pitch,yaw,0);}
    public static Quaternion LookRotation(Vector3 f,Vector3 up){f=f.normalized;var r=Vector3.Cross(up,f).normalized;var u=Vector3.Cross(f,r);var a=LookRotation(f);var au=a*Vector3.up;
        return AngleAxis(MathF.Atan2(Vector3.Dot(f,Vector3.Cross(au,u)),Vector3.Dot(au,u))*Mathf.Rad2Deg,f)*a;}
    public Vector3 eulerAngles{get{var f=this*Vector3.forward;var u=this*Vector3.up;var r=this*Vector3.right;float W(float a)=>(a%360+360)%360;
        return new Vector3(W(-MathF.Asin(Math.Clamp(f.y,-1,1))*Mathf.Rad2Deg),W(MathF.Atan2(f.x,f.z)*Mathf.Rad2Deg),W(MathF.Atan2(r.y,u.y)*Mathf.Rad2Deg));}}
}
public struct Color {public float r,g,b,a;public Color(float x,float y,float z,float w=1){r=x;g=y;b=z;a=w;}public static Color operator*(Color a,float k)=>new Color(a.r*k,a.g*k,a.b*k,a.a*k);public static Color operator+(Color a,Color b)=>new Color(a.r+b.r,a.g+b.g,a.b+b.b,a.a+b.a);public static Color white=>new Color(1,1,1);public static Color yellow=>new Color(1,.92f,.016f);
    public static Color Lerp(Color a,Color b,float t)=>new Color(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t,a.a+(b.a-a.a)*t);}
public struct Color32 {public byte r,g,b,a;public Color32(byte x,byte y,byte z,byte w){r=x;g=y;b=z;a=w;}
    static byte B(float f)=>(byte)Math.Round(Math.Clamp(f,0,1)*255);public static implicit operator Color32(Color c)=>new Color32(B(c.r),B(c.g),B(c.b),B(c.a));public static implicit operator Color(Color32 c)=>new Color(c.r/255f,c.g/255f,c.b/255f,c.a/255f);}
public struct Rect {public float x,y,width,height;public float xMax=>x+width;public float yMax=>y+height;public static Rect MinMaxRect(float a,float b,float c,float d)=>new Rect(a,b,c-a,d-b);public Rect(float a,float b,float c,float d){x=a;y=b;width=c;height=d;}public Vector2 center=>new Vector2(x+width/2,y+height/2);public bool Contains(Vector2 p)=>p.x>=x&&p.x<x+width&&p.y>=y&&p.y<y+height;}
public struct Ray {public Vector3 origin,direction;public Vector3 GetPoint(float d)=>origin+direction*d;}
public struct Matrix4x4 {public Vector3 MultiplyPoint(Vector3 v)=>v;public static Matrix4x4 operator*(Matrix4x4 a,Matrix4x4 b)=>a;public float m00,m11,m23,m03;public Vector3 t,s;public Matrix4x4 inverse=>this;public Vector3 GetColumn(int i)=>new Vector3(0,0,1);public static Matrix4x4 TRS(Vector3 a,Quaternion q,Vector3 b)=>new Matrix4x4{t=a,s=b};}
public static class GUIUtility {public static string systemCopyBuffer="";}
public static class Mathf {public static float PingPong(float t,float l){t%=2*l;return l-Math.Abs(t-l);}public static float Atan(float a)=>MathF.Atan(a);public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
    public const float PI=MathF.PI,Deg2Rad=PI/180,Rad2Deg=180/PI;
    public static float Round(float v)=>MathF.Round(v);public static float Min(params float[] v)=>v.Min();public static float Max(params float[] v)=>v.Max();public static int Min(int a,int b)=>Math.Min(a,b);public static int Max(int a,int b)=>Math.Max(a,b);
    public static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));public static int Clamp(int v,int a,int b)=>Math.Max(a,Math.Min(b,v));public static float Clamp01(float v)=>Clamp(v,0,1);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return a+(b-a)*t*t*(3-2*t);}
    public static float MoveTowards(float a,float b,float d)=>Math.Abs(b-a)<=d?b:a+Math.Sign(b-a)*d;public static float Exp(float a)=>MathF.Exp(a);public static float Sin(float a)=>MathF.Sin(a);public static float Cos(float a)=>MathF.Cos(a);public static float Tan(float a)=>MathF.Tan(a);
    public static float Abs(float a)=>Math.Abs(a);public static int CeilToInt(float a)=>(int)MathF.Ceiling(a);public static int RoundToInt(float a)=>(int)MathF.Round(a);public static float Floor(float a)=>MathF.Floor(a);public static int FloorToInt(float a)=>(int)MathF.Floor(a);
    public static float Pow(float a,float b)=>MathF.Pow(a,b);public static float Sqrt(float a)=>MathF.Sqrt(a);public static float Sign(float a)=>a<0?-1:1;public static float Repeat(float a,float l)=>a-MathF.Floor(a/l)*l;
    public static float DeltaAngle(float a,float b){float d=Repeat(b-a,360);return d>180?d-360:d;}
}
public class Object {
    public string name="";internal bool dead;public static implicit operator bool(Object o)=>!ReferenceEquals(o,null)&&!o.dead;
    public static bool operator==(Object a,Object b)=>(bool)a==(bool)b&&(!(bool)a||ReferenceEquals(a,b));public static bool operator!=(Object a,Object b)=>!(a==b);public override bool Equals(object o)=>ReferenceEquals(this,o);public override int GetHashCode()=>base.GetHashCode();
    public static void Destroy(Object o){if(!o)return;o.dead=true;if(o is GameObject g){g.transform.SetParent(null,false);Stub.Kill(g);}}public static void DestroyImmediate(Object o)=>Destroy(o);public static T Instantiate<T>(T o,Transform p,bool w)=>o;
}
public class ScriptableObject:Object {public static T CreateInstance<T>() where T:new()=>new T();}
public class Component:Object {
    public GameObject gameObject;public Transform transform=>gameObject.transform;public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();
    public T[] GetComponentsInChildren<T>(bool all=false) where T:class{var r=new List<T>();void W(Transform t){r.AddRange(t.gameObject.parts.OfType<T>());foreach(var c in t.kids)W(c);}W(transform);return r.ToArray();}
}
public class Behaviour:Component {public bool enabled=true;public bool isActiveAndEnabled=>enabled&&gameObject.activeInHierarchy;}
public class Coroutine {}
public class YieldInstruction {}
public class MonoBehaviour:Behaviour {public bool useGUILayout=true;
    internal List<IEnumerator> co=new List<IEnumerator>();internal List<(float at,string n)> timers=new List<(float,string)>();
    public Coroutine StartCoroutine(IEnumerator e){if(e.MoveNext())co.Add(e);return new Coroutine();}public void StopAllCoroutines()=>co.Clear();
    public void Invoke(string n,float t)=>timers.Add((Time.time+t,n));public void CancelInvoke(string n)=>timers.RemoveAll(x=>x.n==n);
}
public class Transform:Component {public Vector3 right=>rotation*new Vector3(1,0,0);public Matrix4x4 worldToLocalMatrix=>new Matrix4x4();public Matrix4x4 localToWorldMatrix=>new Matrix4x4();public void SetPositionAndRotation(Vector3 p,Quaternion q){position=p;rotation=q;}public Transform GetChild(int i)=>kids[i];public bool IsChildOf(Transform t){for(var x=this;x!=null;x=x.parent)if(x==t)return true;return false;}public System.Collections.IEnumerator GetEnumerator()=>kids.ToArray().GetEnumerator();
    public Vector3 localPosition,localScale=Vector3.one;public Quaternion localRotation=Quaternion.identity;public Transform parent;internal List<Transform> kids=new List<Transform>();
    public void SetParent(Transform p,bool stay=true){parent?.kids.Remove(this);parent=p;p?.kids.Add(this);}
    public Vector3 World(Vector3 v){v=localRotation*Vector3.Scale(localScale,v)+localPosition;return parent?parent.World(v):v;}
    public Vector3 position{get=>parent?parent.World(localPosition):localPosition;set{if(parent&&(!parent.World(Vector3.zero).Equals(Vector3.zero)||!parent.World(Vector3.forward).Equals(Vector3.forward)))throw new Exception("world position of a child");localPosition=value;}}
    public Quaternion rotation{get=>parent?parent.rotation*localRotation:localRotation;set{localRotation=parent?Quaternion.Inverse(parent.rotation)*value:value;}}
    public Vector3 TransformPoint(Vector3 v)=>World(v);public Vector3 InverseTransformPoint(Vector3 v)=>v;public Vector3 InverseTransformVector(Vector3 v)=>v;public Vector3 TransformVector(Vector3 v)=>v;public Vector3 forward=>rotation*Vector3.forward;public Vector3 up=>rotation*Vector3.up;public void Rotate(Vector3 a,float d)=>localRotation=localRotation*Quaternion.AngleAxis(d,a);
}
public class GameObject:Object {
    internal List<Component> parts=new List<Component>();public Transform transform{get;}public bool activeSelf=true;public string tag;public bool activeInHierarchy{get{for(var t=transform;t;t=t.parent)if(!t.gameObject.activeSelf)return false;return true;}}
    public GameObject(string n="",params Type[] types){name=n;transform=new Transform{gameObject=this};parts.Add(transform);Stub.objects.Add(this);foreach(var t in types)Add(t);}
    internal Component Add(Type t){var c=(Component)Activator.CreateInstance(t);c.gameObject=this;parts.Add(c);Stub.Call(c,"Awake");return c;}
    public T GetComponentInChildren<T>() where T:class=>GetComponentsInChildren<T>(true).FirstOrDefault();    public T AddComponent<T>() where T:Component=>(T)Add(typeof(T));public T GetComponent<T>() where T:class=>parts.OfType<T>().FirstOrDefault();public void SetActive(bool a)=>activeSelf=a;public T[] GetComponentsInChildren<T>(bool all=false) where T:class=>transform.GetComponentsInChildren<T>(all);
}
[AttributeUsage(AttributeTargets.Class,AllowMultiple=true)]public class RequireComponent:Attribute {public RequireComponent(params Type[] t){}}
public class RangeAttribute:Attribute {public RangeAttribute(float a,float b){}}
public class TooltipAttribute:Attribute {public TooltipAttribute(string s){}}
public enum CameraClearFlags{SolidColor}
public class Camera:Behaviour {public int cullingMask=-1;public Vector3 WorldToViewportPoint(Vector3 p)=>new Vector3(.5f,.5f,2);public float lens;public Matrix4x4 projectionMatrix=>new Matrix4x4{m11=1/Mathf.Tan((lens>0?lens:fieldOfView)*.5f*Mathf.Deg2Rad),m00=1/Mathf.Tan((lens>0?lens:fieldOfView)*.5f*Mathf.Deg2Rad)*Screen.height/Math.Max(1,Screen.width)};
    public float fieldOfView=60,nearClipPlane=.3f,farClipPlane=1000;public Color backgroundColor;public CameraClearFlags clearFlags;public float aspect=>(float)Screen.width/Screen.height;public void ResetProjectionMatrix(){}
    public Ray ViewportPointToRay(Vector3 p){float h=MathF.Tan(fieldOfView*Mathf.Deg2Rad/2);return new Ray{origin=transform.position,direction=(transform.rotation*new Vector3((p.x*2-1)*h*aspect,(p.y*2-1)*h,1)).normalized};}
    public Vector3 WorldToScreenPoint(Vector3 w){var v=Quaternion.Inverse(transform.rotation)*(w-transform.position);float h=MathF.Tan(fieldOfView*Mathf.Deg2Rad/2)*v.z;return new Vector3((v.x/(h*aspect)+1)*Screen.width/2,(v.y/h+1)*Screen.height/2,v.z);}
}
public enum LightType{Directional}public class Light:Behaviour {public LightType type;public float intensity=1;public Color color;}
public class AudioListener:Behaviour {public static bool pause;}
public class AudioClip:Object {public float[] data;public int rate;public static AudioClip Create(string n,int len,int ch,int hz,bool s)=>new AudioClip{name=n,data=new float[len],rate=hz};public float length=>data.Length/(float)rate;public bool SetData(float[] d,int o){data=(float[])d.Clone();return true;}}
public enum AudioRolloffMode{Logarithmic}public class AudioLowPassFilter:Behaviour {public float cutoffFrequency;}public enum AudioReverbPreset{Livingroom,Auditorium,Plain}public class AudioReverbFilter:Behaviour {public AudioReverbPreset reverbPreset;}
public class AudioSource:Behaviour {public AudioClip clip;public float volume=1,panStereo,pitch=1,spatialBlend,dopplerLevel,minDistance,maxDistance,spread;public AudioRolloffMode rolloffMode;public bool bypassListenerEffects;public void PlayDelayed(float t)=>Play();public bool loop,isPlaying,playOnAwake;public float time;public void Play(){isPlaying=true;if(!loop)Stub.sounds.Add(clip.name);}public void Stop()=>isPlaying=false;}
public class Mesh:Object {public string label;public Matrix4x4[] bindposes=new Matrix4x4[0];public void Clear(){}public void SetUVs(int c,List<Vector2> v){}public void SetUVs(int c,List<Vector4> v){}public void SetTangents(List<Vector4> v){}public Bounds bounds;
    public Vector3[] vertices=new Vector3[0];public int[] triangles=new int[0];public Color32[] colors32=new Color32[0];public Vector2[] uv;public Vector3[] normals;
    public void SetVertices(List<Vector3> v)=>vertices=v.ToArray();public void SetColors(List<Color32> v)=>colors32=v.ToArray();public void SetNormals(List<Vector3> v)=>normals=v.ToArray();public void SetTriangles(List<int> v,int s)=>triangles=v.ToArray();
    public void RecalculateNormals(){}public void RecalculateBounds(){}public void MarkDynamic(){}public Rendering.IndexFormat indexFormat;public void UploadMeshData(bool b){}public int vertexCount=>vertices.Length;
}
public class MeshFilter:Component {public Mesh sharedMesh;}
public class Renderer:Component {public bool enabled=true,receiveShadows;public Material sharedMaterial;public Rendering.ShadowCastingMode shadowCastingMode;public MaterialPropertyBlock block;public void SetPropertyBlock(MaterialPropertyBlock b)=>block=b;}
public class MaterialPropertyBlock {public void SetVector(int n,Vector4 v){}public Dictionary<int,Color> colors=new Dictionary<int,Color>();public Dictionary<int,float> floats=new Dictionary<int,float>();public void SetColor(int a,Color b)=>colors[a]=b;public void SetFloat(int a,float b)=>floats[a]=b;}
public class MeshRenderer:Renderer {}
// The harness has no models: the rig then keeps its empty anchor, and only the code around it is checked.
public enum SkinQuality{Bone1,Bone2,Bone4}public struct LOD {public LOD(float h,Renderer[] r){}}public enum LODFadeMode{None,CrossFade}public class LODGroup:Component {public LODFadeMode fadeMode;public bool animateCrossFading;public Vector3 localReferencePoint;public float size;public void SetLODs(LOD[] l){}}
public class SkinnedMeshRenderer:Renderer {public Transform rootBone;public Transform[] bones=new Transform[0];public SkinQuality quality;public Bounds localBounds;public Mesh sharedMesh;public bool updateWhenOffscreen;public void BakeMesh(Mesh m,bool scale){}}
public enum WrapMode{Loop,Once,ClampForever}public enum AnimationCullingType{AlwaysAnimate}public class AnimationState {public float speed,length=1,time,weight;public bool enabled;public int layer;public WrapMode wrapMode;public void AddMixingTransform(Transform t,bool all){}}
public class Animation:Behaviour {public bool playAutomatically;public AnimationCullingType cullingType;public AnimationState this[string n]=>new AnimationState();public bool Play(string n)=>true;public void Stop(string n){}public void Stop(){}public void Sample(){}public void CrossFade(string n,float t){}public bool IsPlaying(string n)=>false;}
public struct Bounds {public Vector3 center,size;public Bounds(Vector3 c,Vector3 s){center=c;size=s;}public void Encapsulate(Vector3 p){}}
public enum TextureFormat{RGBAHalf}public enum CubemapFace{PositiveX}public class Cubemap:Texture {public Cubemap(int s,TextureFormat f,bool m){}public void SetPixels(Color[] c,CubemapFace f,int m){}public void Apply(bool a,bool b){}}
public class ResourceRequest {public bool isDone=true;public Object asset;}
public class Shader:Object {public static int PropertyToID(string s)=>s.GetHashCode();public static Color global;public static void SetGlobalColor(int id,Color c)=>global=c;}
public class Texture:Object {public int width=1,height=1;}public class Texture2D:Texture {public static Texture2D whiteTexture=new Texture2D();}
public class Material:Object {public Texture mainTexture;public Shader shader;public Material(Shader s){shader=s;}public void SetVector(string a,Vector4 b){}public void SetTexture(string a,Texture b){}public void SetFloat(string a,float b){}}
public class TextAsset:Object {public string text;}
public static class Resources {
    public static T Load<T>(string n) where T:Object{if(typeof(T)==typeof(Shader))return (T)(Object)new Shader{name=n};if(typeof(T)==typeof(TextAsset))return (T)(Object)new TextAsset{text=System.IO.File.ReadAllText("client/Assets/Resources/"+n+(System.IO.File.Exists("client/Assets/Resources/"+n+".json")?".json":".txt"))};if(typeof(T)==typeof(Font))return (T)(Object)new Font{name=System.IO.Path.GetFileName(n)};return typeof(T)==typeof(Texture2D)?(T)(Object)new Texture2D{name=n}:null;}
    public static void UnloadAsset(Object o){}public static ResourceRequest LoadAsync<T>(string n) where T:Object=>new ResourceRequest();public static object UnloadUnusedAssets()=>null;}
public static class Time {public static float time,real,deltaTime=1/60f,unscaledDeltaTime=1/60f;public static int frameCount;public static float unscaledTime=>real;public static float realtimeSinceStartup=>real;public static float timeScale=1;}
public enum ScreenOrientation{LandscapeLeft,LandscapeRight}
public static class SleepTimeout {public const int NeverSleep=-1,SystemSetting=-2;}
public static class Screen {public static int width=1920,height=960,sleepTimeout;public static Rect safeArea=new Rect(0,0,1920,960);public static ScreenOrientation orientation;}
public enum TouchPhase{Began,Moved,Stationary,Ended,Canceled}public struct Touch {public int fingerId;public Vector2 position,deltaPosition;public TouchPhase phase;}
public enum KeyCode{Escape,Space}public class Gyroscope {public bool enabled;public Quaternion attitude=Quaternion.identity;}
public static class Input { public static Vector2 mouseScrollDelta;public static List<Touch> touches=new List<Touch>();public static Vector3 mousePosition;public static bool multiTouchEnabled;public static Gyroscope gyro=new Gyroscope();public static int touchCount=>touches.Count;public static Touch GetTouch(int i)=>touches[i];
    public static bool GetMouseButton(int i)=>false;public static bool GetMouseButtonDown(int i)=>false;public static bool GetKey(KeyCode k)=>false;public static bool GetKeyDown(KeyCode k)=>false;}
public enum BatteryStatus{Unknown,Discharging}
public static class SystemInfo {public static bool supportsGyroscope;public static float batteryLevel=-1;public static BatteryStatus batteryStatus;public static string deviceModel="stub",operatingSystem="stub";}
public enum SystemLanguage{English,Russian}[Flags]public enum UserAuthorization{WebCam}
public static class Application {public static string persistentDataPath=System.IO.Path.GetFullPath("builds/harness/save-"+System.Environment.ProcessId);public static bool isMobilePlatform=true;public static SystemLanguage systemLanguage=SystemLanguage.Russian;public static string version="1.0.0",identifier="stub";public static int targetFrameRate;public delegate void LowMemoryCallback();public static event LowMemoryCallback lowMemory;public static void RaiseLowMemory()=>lowMemory?.Invoke();
    public static bool HasUserAuthorization(UserAuthorization a)=>false;public static object RequestUserAuthorization(UserAuthorization a)=>null;public static void OpenURL(string s)=>Stub.opened=s;}
public struct RaycastHit {public float distance;public Vector3 point,normal;}
public static class Physics {
    // Balls and rays against boxes: min and max corners.
    public static readonly System.Collections.Generic.List<(Vector3 a,Vector3 b)> boxes=new System.Collections.Generic.List<(Vector3,Vector3)>();
    static bool Hit(Vector3 o,Vector3 d,float most,float r,out RaycastHit h){
        h=default;float best=float.MaxValue;
        foreach(var s in boxes){float t0=0,t1=most;Vector3 n=Vector3.zero;bool miss=false,outside=false;
            for(int i=0;i<3&&!miss;i++){float lo=(i==0?s.a.x:i==1?s.a.y:s.a.z)-r,hi=(i==0?s.b.x:i==1?s.b.y:s.b.z)+r,p=i==0?o.x:i==1?o.y:o.z,q=i==0?d.x:i==1?d.y:d.z;
                if(Mathf.Abs(q)<1e-7f){if(p<=lo||p>=hi)miss=true;continue;}
                float e=(lo-p)/q,f=(hi-p)/q,sign=-1;if(e>f){var t=e;e=f;f=t;sign=1;}if(e>t0){t0=e;outside=true;n=i==0?new Vector3(sign,0,0):i==1?new Vector3(0,sign,0):new Vector3(0,0,sign);}if(f<t1)t1=f;if(t0>t1)miss=true;}
            if(miss||!outside||t0>=best)continue;best=t0;h.distance=t0;h.normal=n;h.point=o+d*t0-n*r;}
        return best<float.MaxValue;
    }
    public static bool SphereCast(Vector3 o,float r,Vector3 d,out RaycastHit h,float most,int layers)=>Hit(o,d,most,r,out h);
    public static bool Raycast(Vector3 o,Vector3 d,out RaycastHit h,float most,int layers)=>Hit(o,d,most,0,out h);
    public static bool Raycast(Vector3 o,Vector3 d,float most,int layers)=>Hit(o,d,most,0,out _);
}
public static class QualitySettings {public static float lodBias=1;public static int vSyncCount,antiAliasing;}public static class RenderSettings {public static Color ambientLight;public static Rendering.DefaultReflectionMode defaultReflectionMode;public static Texture customReflectionTexture;public static float reflectionIntensity;}
public static class PlayerPrefs {public static Dictionary<string,object> d=new Dictionary<string,object>();static T G<T>(string k,T v)=>d.TryGetValue(k,out var o)?(T)o:v;public static int GetInt(string k,int v=0)=>G(k,v);public static float GetFloat(string k,float v=0)=>G(k,v);public static string GetString(string k,string v="")=>G(k,v);public static void SetString(string k,string v)=>d[k]=v;public static void SetInt(string k,int v)=>d[k]=v;public static void SetFloat(string k,float v)=>d[k]=v;public static bool HasKey(string k)=>d.ContainsKey(k);public static void Save(){}public static void DeleteKey(string k)=>d.Remove(k);}
public static class Handheld {public static void Vibrate(){}}public static class Debug {public static void LogWarning(object o){}public static void LogError(object o){}public static void LogException(Exception e)=>throw e;public static void Log(object o){}}
public static class ColorUtility {public static bool TryParseHtmlString(string s,out Color c){int v=Convert.ToInt32(s.Substring(1),16);c=new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);return true;}}
public struct WebCamDevice {public bool isFrontFacing;public string name;}
public class WebCamTexture:Texture {public static WebCamDevice[] devices=new WebCamDevice[0];public bool isPlaying,didUpdateThisFrame,videoVerticallyMirrored;public int videoRotationAngle;public WebCamTexture(string n,int w,int h,int f){}public void Play(){}public void Stop(){}public Color32[] GetPixels32(Color32[] p)=>p;}
public static class JsonUtility {public static T FromJson<T>(string s)=>System.Text.Json.JsonSerializer.Deserialize<T>(s,new System.Text.Json.JsonSerializerOptions{IncludeFields=true});public static string ToJson(object o)=>System.Text.Json.JsonSerializer.Serialize(o,new System.Text.Json.JsonSerializerOptions{IncludeFields=true});}
public enum FontStyle{Normal,Bold}public enum TextAnchor{MiddleCenter,MiddleLeft,UpperLeft}
public class GUIStyleState {public Color textColor;}public class GUIContent {public string text;public static GUIContent none=new GUIContent("");public GUIContent(string s){text=s;}}
public class Font:Object {public static Font CreateDynamicFontFromOSFont(string[] n,int s)=>new Font{name=n[0]};}
public class GUIStyle {public static GUIStyle none=new GUIStyle();public Font font;public FontStyle fontStyle;public bool wordWrap;public int fontSize;public TextAnchor alignment;public GUIStyleState normal=new GUIStyleState();public GUIStyle(){}public GUIStyle(GUIStyle s){}public float CalcHeight(GUIContent c,float w)=>Stub.Measure(c.text,fontSize,w);}
public class GUISkin {public GUIStyle label=new GUIStyle(),textField=new GUIStyle();}public enum EventType{Layout,Repaint,MouseDown,MouseUp}public class Event {public EventType type=EventType.Repaint;public static Event current=new Event();public Vector2 mousePosition=new Vector2(-1,-1);}
public static class GUI {public static Color color=Color.white;public static GUISkin skin=new GUISkin();public static Matrix4x4 matrix;
    // Groups move what is inside and cut the buttons at the edge.
    static readonly Stack<Rect> groups=new Stack<Rect>();static Rect In(Rect r)=>groups.Count==0?r:new Rect(r.x+groups.Peek().x,r.y+groups.Peek().y,r.width,r.height);
    public static int Depth=>groups.Count;public static void BeginGroup(Rect r)=>groups.Push(In(r));public static void EndGroup()=>groups.Pop();
    static bool Out(Rect r){if(groups.Count==0)return false;var g=groups.Peek();return r.xMax<=g.x||r.x>=g.xMax||r.yMax<=g.y||r.y>=g.yMax;}
    public static void DrawTexture(Rect r,Texture t)=>DrawTextureWithTexCoords(r,t,new Rect(0,0,1,1));
    public static void Label(Rect r,string s,GUIStyle g){r=In(r);if(!Out(r))Stub.gui.Add(new Stub.Item{r=r,c=g.normal.textColor,text=s,size=g.fontSize,serif=g.font&&g.font.name.Contains("Italic"),center=g.alignment==TextAnchor.MiddleCenter});}
    public static void DrawTextureWithTexCoords(Rect r,Texture t,Rect uv){r=In(r);if(!Out(r))Stub.gui.Add(new Stub.Item{r=r,c=color,image=t.name,uv=uv});}
    public static bool Button(Rect r,GUIContent c,GUIStyle s){r=In(r);if(Out(r))return false;if(groups.Count>0){var g=groups.Peek();float x=Math.Max(r.x,g.x),y=Math.Max(r.y,g.y);r=new Rect(x,y,Math.Min(r.xMax,g.xMax)-x,Math.Min(r.yMax,g.yMax)-y);}Stub.buttons.Add(r);if(Stub.click is Vector2 p&&r.Contains(p)){Stub.click=null;return true;}return false;}
    public static string TextField(Rect r,string s,int n,GUIStyle g)=>s;public static float HorizontalSlider(Rect r,float v,float a,float b)=>v;}
public static class Stub {
    public static Action Before;      // what the phone does before a frame: a new picture of the camera
    public class Item {public Rect r;public Color c;public string text,image="";public int size;public bool center,serif;public Rect uv=new Rect(0,0,1,1);}
    public static List<GameObject> objects=new List<GameObject>();public static List<Item> gui=new List<Item>();public static List<Rect> buttons=new List<Rect>();public static List<string> sounds=new List<string>();public static Vector2? click;public static string opened;
    public static Func<string,int,float,float> Measure=(s,z,w)=>s.Split('\n').Sum(l=>MathF.Ceiling(Math.Max(1,l.Length*z*.56f/w)))*z*1.2f;
    static readonly Dictionary<(Type,string),MethodInfo> cache=new Dictionary<(Type,string),MethodInfo>();
    public static void Call(object o,string n,params object[] a){var k=(o.GetType(),n);if(!cache.TryGetValue(k,out var m))cache[k]=m=k.Item1.GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);
        if(m!=null)try{m.Invoke(o,a);}catch(TargetInvocationException e){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();}}
    internal static void Kill(GameObject g){objects.Remove(g);foreach(var c in g.parts){Call(c,"OnDestroy");c.dead=true;}foreach(var k in g.transform.kids.ToArray())Kill(k.gameObject);}
    public static void Frame(float dt){Before?.Invoke();Time.unscaledDeltaTime=dt;Time.real+=dt;Time.deltaTime=dt*Time.timeScale;Time.time+=Time.deltaTime;Time.frameCount++;
        foreach(var g in objects.ToArray())if(!g.dead&&g.activeInHierarchy)foreach(var b in g.parts.OfType<MonoBehaviour>().ToArray()){
            foreach(var e in b.co.ToArray())if(!e.MoveNext())b.co.Remove(e);
            foreach(var t in b.timers.Where(t=>t.at<=Time.time).ToArray()){b.timers.Remove(t);Call(b,t.n);}
            if(b.enabled)Call(b,"Update");}
        gui.Clear();buttons.Clear();foreach(var g in objects.ToArray())if(!g.dead&&g.activeInHierarchy)foreach(var b in g.parts.OfType<MonoBehaviour>().ToArray())Call(b,"OnGUI");}
}
}
namespace UnityEngine.Rendering {public enum DefaultReflectionMode{Skybox,Custom}public enum ShadowCastingMode{Off,On}public enum IndexFormat{UInt16,UInt32}}
namespace UnityEngine.Networking {
public class DownloadHandlerBuffer {public string text="";}public class UploadHandlerRaw {public UploadHandlerRaw(byte[] b){}}
public class UnityWebRequest:IDisposable {public enum Result{Success,Error}public Result result=Result.Error;public long responseCode;public DownloadHandlerBuffer downloadHandler;public UploadHandlerRaw uploadHandler;public int timeout,redirectLimit;public UnityWebRequest(string u,string m){}public void SetRequestHeader(string a,string b){}public object SendWebRequest()=>null;public void Dispose(){}}
}
