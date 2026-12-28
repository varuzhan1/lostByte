// Logical coordinates. In-game input and drawing share these bounds.
public struct TouchLayout {
    public static float Scale(float width,float height){
        return System.Math.Max(.01f,System.Math.Min(width/960,height/480));
    }
    public struct Pad {
        public float x,y,w,h;
        public Pad(float a,float b,float width,float height){x=a;y=b;w=width;h=height;}
        public bool Hit(float a,float b){return a>=x&&a<x+w&&b>=y&&b<y+h;}
    }
    public Pad fire,aim,center,shield,reload,swap,pause;
    public TouchLayout(bool left,float inset,float lift,float size){
        float side=left?844-inset:116+inset;
        float trigger=960-side;
        float bottom=466-lift;
        fire=new Pad(trigger-73*size,bottom-109*size,146*size,109*size);
        float h=55*size,w=145*size;
        aim=new Pad(side-w/2,bottom-h*2-6,w,h);
        center=new Pad(side-w/2,bottom-h,w,h);
        shield=new Pad(side-w/2,bottom-h*3-12,w,h);
        // One row between the thumbs keeps the blaster and both hands visible.
        reload=new Pad(480-3-w,bottom-h,w,h);
        swap=new Pad(480+3,bottom-h,w,h);
        pause=new Pad(853,13,89,62);
    }
}
