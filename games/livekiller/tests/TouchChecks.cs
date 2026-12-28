using System;
public static class TouchChecks {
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
                var slots=new[]{p.aim,p.center,p.fire,p.shield,p.reload,p.swap,p.pause};
                foreach(var a in slots){
                    int intersections=0;
                    foreach(var b in slots){
                        if(a.x+a.w>b.x&&b.x+b.w>a.x&&a.y+a.h>b.y&&b.y+b.h>a.y)intersections++;
                    }
                    if(intersections!=1||a.x<0||a.x+a.w>960||a.y<0||a.y+a.h>480||
                       !a.Hit(a.x+a.w/2,a.y+a.h/2)||a.Hit(a.x+a.w,a.y)||a.Hit(480,240))
                        throw new Exception("control overlap or displaced hit region");
                }
                if((p.fire.x<480)!=left)throw new Exception("handedness");
                tested++;
            }
        }
        Console.WriteLine(tested+" layouts verified across eight synthetic safe areas");
        return tested;
    }
}
