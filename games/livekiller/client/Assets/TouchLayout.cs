// The plan of the screen of a fight. Input, drawing and tests share it.
// It is measured in pixels of the picture approved by the owner, 1672 x 941. Every part keeps its distance to the nearest edges
// of the safe area, so a wider screen moves the parts apart and does not stretch them.
public struct TouchLayout {
    public const float Wide=1672,High=941,Usual=1.08f,Finger=63.5f;      // Finger: 44 points on the smallest phone
    public static float Scale(float width,float height){
        return System.Math.Max(.01f,System.Math.Min(width/960,height/480));
    }
    public struct Pad {
        public float x,y,w,h,look;      // what a finger touches; look: the diameter of the picture of a round button
        public bool round;
        public Pad(float a,float b,float width,float height){x=a;y=b;w=width;h=height;look=0;round=false;}
        public static Pad Disk(float a,float b,float radius){
            float r=System.Math.Max(radius,Finger/2);
            return new Pad(a-r,b-r,r*2,r*2){round=true,look=radius*2};
        }
        public float CX{get{return x+w/2;}}
        public float CY{get{return y+h/2;}}
        public bool Hit(float a,float b){
            if(!round)return a>=x&&a<x+w&&b>=y&&b<y+h;
            float u=(a-CX)/w*2,v=(b-CY)/h*2;return u*u+v*v<1;
        }
    }
    public Pad fire,aim,reload,swap,pause,stick,kit;
    public float k,x0,y0,x1,y1;      // the size of one pixel of the picture; the edges of the safe area
    // width and height: the safe area in the units of the screen, 960 x 480 or larger.
    public TouchLayout(bool left,float inset,float lift,float size,float width,float height):this(){
        k=System.Math.Min(width/Wide,height/High);
        x0=480-width/2;x1=480+width/2;y0=240-height/2;y1=240+height/2;
        float f=size/Usual,up=lift-6;
        // The movable hand: the stick, the medkit and the reload grow from one corner. The other hand: fire and aim.
        float sx=53+127*f,sy=75+127*f,fx=44+132*f,fy=70+132*f;
        stick=Corner(left,inset,up,sx,sy,127*f);
        kit=Corner(left,inset,up,sx-56*f,sy+293*f,60*f);
        reload=Corner(left,inset,up,sx+86*f,sy+243*f,60*f);
        fire=Corner(!left,inset,up,fx,fy,132*f);
        aim=Corner(!left,inset,up,fx-39*f,fy+221*f,56*f);
        swap=new Pad(X(41),Y(147),266*k,117*k);
        float pw=System.Math.Max(94*k,Finger),ph=System.Math.Max(82*k,Finger);
        // The largest buttons, raised to the very top, stop under the panel of cartridges.
        kit.y=System.Math.Max(kit.y,swap.y+swap.h+1);
        pause=new Pad(R(1588)-pw/2,Y(153)-ph/2,pw,ph);
    }
    // Pixels of the picture to the units of the screen: from the left edge, from the right one, from the middle, from the top.
    public float X(float px){return x0+px*k;}
    public float R(float px){return x1-(Wide-px)*k;}
    public float M(float px){return 480+(px-Wide/2)*k;}
    public float Y(float px){return y0+px*k;}
    Pad Corner(bool right,float inset,float up,float side,float low,float radius){
        float x=side*k+inset;
        return Pad.Disk(right?x1-x:x0+x,y1-low*k-up,radius*k);
    }
}
