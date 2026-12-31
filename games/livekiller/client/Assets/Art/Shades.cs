using UnityEngine;

// Soft shadows of the insects on the surfaces the phone has found. One mesh for all of them, no lights and no shadow maps.
public sealed class Shades : MonoBehaviour
{
    public const int Most=120;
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
        if(used>=Most||dark<.01f) return;
        var a=Vector3.Cross(up,Mathf.Abs(up.y)<.9f?Vector3.up:Vector3.right).normalized*radius; var b=Vector3.Cross(up,a);
        int i=used++*4; at+=up*(.003f+used*.0002f);      // every one has its own height, so they never flicker into each other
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
