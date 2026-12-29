#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
// Only for pictures and checks on a computer. The program of the player has no room of its own.
using UnityEngine;

public sealed class Hall : MonoBehaviour
{
    public static readonly Vector3 Size=new Vector3(6.4f,3,6.4f);
    Material paint;
    MeshRenderer view;
    Mesh box;
    float level=-1;
    public bool Shown => view.enabled;
    public static Hall Make()
    {
        return new GameObject("Hall").AddComponent<Hall>();
    }
    void Awake()
    {
        paint=new Material(Resources.Load<Shader>("ArenaHall"));
        paint.SetVector("_Size",new Vector4(Size.x,Size.y,Size.z,0));
        var points=new Vector3[24];
        var sides=new Vector3[24];
        var faces=new int[36];
        var normal=new[] { Vector3.right,Vector3.right*-1,Vector3.up,Vector3.down,Vector3.forward,Vector3.forward*-1 };
        for(int f=0;f<6;f++)
        {
            var n=normal[f];
            var u=f<2?Vector3.up:f<4?Vector3.forward:Vector3.right;
            var v=Vector3.Cross(n,u);
            for(int k=0;k<4;k++)
            {
                points[f*4+k]=(n+u*(k==1||k==2?1:-1)+v*(k>1?1:-1))*.5f;
                sides[f*4+k]=n;
            }
            int a=f*4;
            var order=new[] { a,a+1,a+2,a,a+2,a+3 };
            for(int k=0;k<6;k++) faces[f*6+k]=order[k];
        }
        box=new Mesh { name="Hall",vertices=points,normals=sides,triangles=faces };
        gameObject.AddComponent<MeshFilter>().sharedMesh=box;
        view=gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial=paint;
        view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows=false;
        transform.localScale=Size;
        transform.localPosition=new Vector3(0,Size.y*.5f-1.65f,0);      // the eye is 1.65 m above the floor; the same room as Surface.Plain
    }
    public void Show(bool on,float bright)
    {
        view.enabled=on;
        if(!on||Mathf.Abs(bright-level)<.01f) return;
        level=bright;
        paint.SetFloat("_Level",bright);
    }
    void OnDestroy() { Destroy(paint); Destroy(box); }
}
#endif
