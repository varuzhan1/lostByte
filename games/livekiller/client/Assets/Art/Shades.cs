using UnityEngine;

// Soft shadows of the insects on the surfaces the phone has found. One mesh for all of them, no lights and no shadow maps.
public sealed class Shades : MonoBehaviour
{
    public const int Most=260;
    readonly Vector3[] vertices=new Vector3[4*Most];
    readonly Color32[] colors=new Color32[4*Most];
    Mesh mesh; MeshRenderer view; int used;
    public int Count => used;
    public static Shades Make() => new GameObject("Shades").AddComponent<Shades>();
    void Awake()
    {
        mesh=new Mesh { name="Shades" }; mesh.MarkDynamic();
        var uv=new Vector2[4*Most]; var t=new int[6*Most];
        for(int k=0;k<Most;k++)
        {
            int i=k*4, j=k*6;
            uv[i]=new Vector2(-1,-1); uv[i+1]=new Vector2(1,-1); uv[i+2]=new Vector2(1,1); uv[i+3]=new Vector2(-1,1);
            t[j]=i; t[j+1]=i+1; t[j+2]=i+2; t[j+3]=i; t[j+4]=i+2; t[j+5]=i+3;
        }
        mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=t;
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        view=gameObject.AddComponent<MeshRenderer>(); view.sharedMaterial=Forge.Shade();
        view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; view.receiveShadows=false; view.enabled=false;
    }
    public void Begin() { used=0; }
    public void Add(Vector3 at,Vector3 up,float radius,float dark)
    {
        var a=Vector3.Cross(up,Mathf.Abs(up.y)<.9f?Vector3.up:Vector3.right).normalized*radius; Lay(at,up,a,Vector3.Cross(up,a),dark);
    }
    // A long narrow one from one point to another: the shadow of a leg.
    public void Line(Vector3 from,Vector3 to,Vector3 up,float wide,float dark)
    {
        var a=(to-from)*.5f; float half=a.magnitude; if(half<1e-4f) return; a*=(half+wide)/half; Lay((from+to)*.5f,up,a,Vector3.Cross(up,a).normalized*wide,dark);
    }
    void Lay(Vector3 at,Vector3 up,Vector3 a,Vector3 b,float dark)
    {
        if(used>=Most||dark<.01f) return;
        int i=used++*4; at+=up*(.003f+used*.0001f);      // every one has its own height, so they never flicker into each other
        vertices[i]=at-a-b; vertices[i+1]=at+a-b; vertices[i+2]=at+a+b; vertices[i+3]=at-a+b;
        var c=new Color32(14,12,10,(byte)(255*Mathf.Clamp01(dark))); for(int j=i;j<i+4;j++) colors[j]=c;
    }
    public void End()
    {
        for(int i=used*4;i<vertices.Length;i++) vertices[i]=Vector3.zero;
        view.enabled=used>0; if(used==0) return;
        mesh.vertices=vertices; mesh.colors32=colors; mesh.RecalculateBounds();
    }
    void OnDestroy() { if(mesh) Destroy(mesh); }
}
