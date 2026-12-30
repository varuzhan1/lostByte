using System.Collections.Generic;
using UnityEngine;

// Found walls and tables hide what is behind them, on every phone. With LiDAR the relief of the room does it instead (Sensors/Spatial.cs).
public sealed class Covers : MonoBehaviour
{
    static Material nothing;
    public static Material Nothing => nothing?nothing:nothing=new Material(Resources.Load<Shader>("OrbitCover"));
    readonly List<Vector3> points=new List<Vector3>(); readonly List<int> faces=new List<int>();
    Mesh mesh; MeshRenderer view;
    public int Faces => view.enabled?faces.Count/3:0;
    public static Covers Make() => new GameObject("Covers").AddComponent<Covers>();
    void Awake()
    {
        mesh=new Mesh { name="Covers" }; mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh; view=gameObject.AddComponent<MeshRenderer>(); view.sharedMaterial=Nothing;
        view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; view.receiveShadows=false; view.enabled=false;
    }
    public void Clear() { view.enabled=false; }
    // Called when the phone tells the planes, every two seconds, not in every frame.
    public void Show(List<Rift.Surface> room)
    {
        points.Clear(); faces.Clear();
        foreach(var s in room) if(!s.guess&&!s.patch&&(s.place==Rift.Place.Wall||s.place==Rift.Place.Table)) Add(s);
        view.enabled=faces.Count>0; if(!view.enabled) return;
        mesh.Clear(); mesh.SetVertices(points); mesh.SetTriangles(faces,0); mesh.RecalculateBounds();
    }
    void Add(Rift.Surface s)
    {
        Vector3 c=new Vector3((float)s.x,(float)s.y,(float)s.z),a=new Vector3((float)s.ax,(float)s.ay,(float)s.az),b=new Vector3((float)s.bx,(float)s.by,(float)s.bz);
        int first=points.Count;
        if(s.edge==null||s.edge.Length<6)
        {
            points.Add(c-a-b); points.Add(c+a-b); points.Add(c+a+b); points.Add(c-a+b);
            faces.Add(first); faces.Add(first+1); faces.Add(first+2); faces.Add(first); faces.Add(first+2); faces.Add(first+3); return;
        }
        // The outline that has been seen, as a fan. A part that turns the other way lies outside it and is left out.
        a.Normalize(); b.Normalize(); int n=s.edge.Length/2; float turn=0;
        points.Add(c); for(int i=0;i<n;i++) points.Add(c+a*(float)s.edge[i*2]+b*(float)s.edge[i*2+1]);
        for(int i=0;i<n;i++) { int j=(i+1)%n; turn+=(float)(s.edge[i*2]*s.edge[j*2+1]-s.edge[j*2]*s.edge[i*2+1]); }
        for(int i=0;i<n;i++)
        {
            int j=(i+1)%n; if((float)(s.edge[i*2]*s.edge[j*2+1]-s.edge[j*2]*s.edge[i*2+1])*turn<=0) continue;
            faces.Add(first); faces.Add(first+1+i); faces.Add(first+1+j);
        }
    }
    void OnDestroy() { if(mesh) Destroy(mesh); }
}
