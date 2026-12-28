using UnityEngine;
using System.Collections.Generic;

// Warm up on demand. Each pulse is one dynamic mesh, including impact glints.
public sealed class OrbitPulse : MonoBehaviour
{
    static readonly Queue<OrbitPulse> free=new Queue<OrbitPulse>();
    const int Ribbons=14;
    readonly Vector3[] vertices=new Vector3[4*Ribbons];
    readonly Color32[] colors=new Color32[4*Ribbons];
    readonly Vector3[] directions=new Vector3[Ribbons];
    Mesh mesh;
    Vector3 start, end, normal, side;
    Color tint;
    float strength, age, width;
    bool impact;
    int mode;

    internal static OrbitPulse Take()
    {
        while(free.Count>0)
        {
            var p=free.Dequeue();
            if(p) return p;
        }
        return new GameObject("Discharge").AddComponent<OrbitPulse>();
    }

    void Awake()
    {
        mesh=new Mesh { name="Ion trail" };
        mesh.MarkDynamic();
        var indices=new int[6*Ribbons];
        var uv=new Vector2[vertices.Length];
        for(int k=0;k<Ribbons;k++)
        {
            int i=k*4, j=k*6;
            indices[j]=i; indices[j+1]=i+1; indices[j+2]=i+2;
            indices[j+3]=i; indices[j+4]=i+2; indices[j+5]=i+3;
            uv[i]=new Vector2(-1,0);
            uv[i+1]=new Vector2(1,0);
            uv[i+2]=new Vector2(1,1);
            uv[i+3]=new Vector2(-1,1);
        }
        mesh.vertices=vertices;
        mesh.uv=uv;
        mesh.triangles=indices;
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=gameObject.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }

    internal void Launch(Vector3 from,Vector3 to,int weapon,float intensity,bool hit,Color color,Material mat)
    {
        start=from;
        end=to;
        age=0;
        mode=weapon;
        impact=hit;
        strength=Mathf.Clamp01(intensity);
        tint=color;
        normal=(end-start).normalized;
        side=Vector3.Cross(normal,Vector3.up).normalized;
        if(side.sqrMagnitude<.01f) side=Vector3.right;
        width=weapon==1?.038f:weapon==0?.022f:.015f;
        GetComponent<MeshRenderer>().sharedMaterial=mat;
        gameObject.SetActive(true);
        for(int i=2;i<Ribbons;i++)
            directions[i]=Quaternion.AngleAxis(137.51f*i,normal)*side*(.85f+i*.1f)-normal*.5f;
        Draw();
    }

    void Ribbon(int k,Vector3 a,Vector3 b,Vector3 halfWidth,float alpha)
    {
        int idx=k*4;
        vertices[idx]=a-halfWidth;
        vertices[idx+1]=a+halfWidth;
        vertices[idx+2]=b+halfWidth;
        vertices[idx+3]=b-halfWidth;
        tint.a=Mathf.Clamp01(alpha*strength);
        for(int i=idx;i<idx+4;i++) colors[i]=tint;
    }

    void Draw()
    {
        float travel=Mathf.Clamp01(age*19+.21f);
        Vector3 front=Vector3.Lerp(start,end,travel);
        Vector3 back=Vector3.Lerp(start,end,mode==1?0:Mathf.Clamp01(age*15-.55f));
        float fade=1-age*7;
        Ribbon(0,back,front,side*width,fade);
        Ribbon(1,back,front,Vector3.Cross(side,normal)*width,fade);
        for(int i=2;i<Ribbons;i++)
        {
            bool burst=i>5;
            float t=burst?Mathf.Max(0,age-.04f):age;
            var a=burst?end:start;
            Vector3 d=directions[i];
            var pos=a+d*t+Vector3.down*(2*t*t);
            Ribbon(i,pos,pos+d*(burst?.069f:.043f),Vector3.Cross(normal,d).normalized*width*.5f,
                burst?impact&&t>0?1-5*t:0:1-19*t);
        }
        mesh.vertices=vertices;
        mesh.colors32=colors;
        mesh.RecalculateBounds();
    }
    void Update()
    {
        age+=Time.deltaTime;
        if(age<.25f) Draw();
        else
        {
            gameObject.SetActive(false);
            if(free.Count<16) free.Enqueue(this);
            else Destroy(gameObject);
        }
    }
    void OnDestroy() { if(mesh) Destroy(mesh); }
}
