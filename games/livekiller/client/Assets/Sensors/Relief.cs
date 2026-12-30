using UnityEngine;

// What the flies feel of the real room: rays and balls against the relief that a phone with LiDAR has measured. Tests give their own colliders.
public sealed partial class Feed {
    const int ReliefLayer=29;
    static RaycastHit ball,thin;
    public int touches;      // questions, for the measurements
    public double Touch(double x,double y,double z,double dx,double dy,double dz,double most,double radius,double[] across){
        touches++;
        var o=new Vector3((float)x,(float)y,(float)z);var d=new Vector3((float)dx,(float)dy,(float)dz);double best=-1;var n=Vector3.zero;
        if(radius>0&&Physics.SphereCast(o,(float)radius,d,out ball,(float)most,1<<ReliefLayer)){best=ball.distance;n=ball.normal;}
        // A ball does not notice what it touches at the start; a thin ray does.
        if(Physics.Raycast(o,d,out thin,(float)(most+radius),1<<ReliefLayer)){double t=Mathf.Max(0,thin.distance-(float)radius);if(best<0||t<best){best=t;n=thin.normal;}}
        if(best<0)return -1;
        if(Vector3.Dot(n,d)>0)n*=-1;across[0]=n.x;across[1]=n.y;across[2]=n.z;return best;
    }
    // Something real stands between the eye and a thing. Asked from the eye: the relief has only an outer side.
    public bool Screened(Vector3 eye,Vector3 thing){
        if(!Relief)return false;
        var way=thing-eye;float far=way.magnitude-.12f;return far>.1f&&Physics.Raycast(eye,way.normalized,far,1<<ReliefLayer);
    }
}
