// Logical coordinates. In-game input and drawing share these bounds.
public struct TouchLayout {
    public static float Scale(float width,float height){
        return System.Math.Max(.01f,System.Math.Min(width/960,height/480));
    }
    public struct Pad {
        public float x,y,w,h;
        public bool round;
        public Pad(float a,float b,float width,float height){x=a;y=b;w=width;h=height;round=false;}
        public static Pad Disk(float a,float b,float radius){return new Pad(a-radius,b-radius,radius*2,radius*2){round=true};}
        public float CX{get{return x+w/2;}}
        public float CY{get{return y+h/2;}}
        public bool Hit(float a,float b){
            if(!round)return a>=x&&a<x+w&&b>=y&&b<y+h;
            float u=(a-CX)/w*2,v=(b-CY)/h*2;return u*u+v*v<1;
        }
    }
    public Pad fire,aim,reload,swap,pause,stick;
    public TouchLayout(bool left,float inset,float lift,float size){
        float side=left?106+inset:854-inset,inward=left?1:-1,bottom=480-lift;
        float big=62*size,small=34*size;
        fire=Pad.Disk(side,bottom-big-22,big);
        // The two small buttons lie on an arc around the big one, under the same thumb.
        reload=Pad.Disk(side-inward*4*size,fire.CY-big-small-15,small);
        aim=Pad.Disk(side+inward*(big+small+9),fire.CY-10*size,small);
        stick=Pad.Disk(960-side,bottom-big-22,big);
        swap=new Pad(22,84,206,40);
        pause=Pad.Disk(908,46,34);
    }
}
