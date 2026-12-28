using System;
public static class TouchChecks {
    static float Near(float v,float a,float b){return Math.Max(a,Math.Min(b,v));}
    static bool Touch(TouchLayout.Pad a,TouchLayout.Pad b){
        if(a.round&&b.round){float x=a.CX-b.CX,y=a.CY-b.CY,r=(a.w+b.w)/2;return x*x+y*y<r*r;}
        if(b.round)return Touch(b,a);
        if(a.round){float x=a.CX-Near(a.CX,b.x,b.x+b.w),y=a.CY-Near(a.CY,b.y,b.y+b.h);return x*x+y*y<a.w*a.w/4;}
        return a.x+a.w>b.x&&b.x+b.w>a.x&&a.y+a.h>b.y&&b.y+b.h>a.y;
    }
    public static int Main(){
        int tested=0;
        // Synthetic landscape viewports in points; dimensions exclude inset regions.
        foreach(var safe in new[]{new[]{667,375},new[]{736,414},new[]{724,354},new[]{750,369},new[]{782,372},new[]{814,407},new[]{844,419},new[]{900,400}}){
            float s=TouchLayout.Scale(safe[0],safe[1]);
            if(960*s>safe[0]+.001||480*s>safe[1]+.001)throw new Exception("unsafe frame");
            foreach(bool left in new[]{true,false})
            foreach(float size in new[]{.95f,1.08f,1.22f})
            foreach(float inset in new[]{0,35,70})
            foreach(float lift in new[]{0,10,35}){
                var p=new TouchLayout(left,inset,lift,size);
                var slots=new[]{p.aim,p.fire,p.reload,p.swap,p.pause,p.stick};
                foreach(var a in slots){
                    int intersections=0;
                    foreach(var b in slots){
                        if(Touch(a,b))intersections++;
                    }
                    if(intersections!=1||a.x<0||a.x+a.w>960||a.y<0||a.y+a.h>480||
                       !a.Hit(a.x+a.w/2,a.y+a.h/2)||a.Hit(a.x+a.w,a.y)||a.Hit(480,240))
                        throw new Exception("control overlap or displaced hit region");
                }
                if((p.fire.x<480)!=left)throw new Exception("handedness");
                // Nothing lies in the middle of the picture, where the flies are.
                foreach(var a in slots)for(float x=300;x<=660;x+=20)for(float y=130;y<=300;y+=20)if(a.Hit(x,y))throw new Exception("the middle is covered");
                tested++;
            }
        }
        Console.WriteLine(tested+" layouts verified across eight synthetic safe areas");
        return tested;
    }
}
