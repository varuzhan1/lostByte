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
        foreach(var safe in new[]{new[]{667,375},new[]{736,414},new[]{724,354},new[]{750,369},new[]{782,372},new[]{814,407},new[]{844,419},new[]{900,400},new[]{836,470},new[]{1024,748}}){
            float s=TouchLayout.Scale(safe[0],safe[1]);
            if(960*s>safe[0]+.001||480*s>safe[1]+.001)throw new Exception("unsafe frame");
            foreach(bool tilt in new[]{false,true})
            foreach(bool left in new[]{true,false})
            foreach(float size in new[]{.95f,1.08f,1.22f})
            foreach(float inset in new[]{0,35,70})
            foreach(float lift in new[]{0,10,35}){
                float wide=safe[0]/s,high=safe[1]/s;
                var p=new TouchLayout(left,inset,lift,size,wide,high,tilt);
                var slots=tilt?new[]{p.aim,p.fire,p.reload,p.swap,p.pause,p.stick,p.kit,p.change}:new[]{p.aim,p.fire,p.reload,p.swap,p.pause,p.kit,p.change};
                foreach(var a in slots){
                    int intersections=0;
                    foreach(var b in slots){
                        if(Touch(a,b))intersections++;
                    }
                    if(intersections!=1||a.x<p.x0||a.x+a.w>p.x1+.01||a.y<p.y0||a.y+a.h>p.y1+.01||a.w*s<43.9||a.h*s<43.9||
                       !a.Hit(a.x+a.w/2,a.y+a.h/2)||a.Hit(a.x+a.w,a.y)||a.Hit(480,240))
                        throw new Exception("control overlap or displaced hit region: "+string.Join(" ",new[]{safe[0],safe[1],size,inset,lift,Array.IndexOf(slots,a),intersections,a.x-p.x0,p.x1-a.x-a.w,a.y-p.y0,p.y1-a.y-a.h,a.w*s,a.h*s}));
                }
                if((p.fire.x<480)!=left||(p.change.x<480)!=left||(p.reload.x>480)!=left||(p.kit.x>480)!=left||(p.aim.x>480)!=(tilt?!left:left)||tilt&&(p.stick.x>480)!=left)throw new Exception("handedness");
                // Nothing lies in the middle of the picture, where the flies are.
                foreach(var a in slots)for(float x=300;x<=660;x+=20)for(float y=130;y<=300;y+=20)if(a.Hit(x,y))throw new Exception("the middle is covered");
                if(!tilt){
                    // The rules of the owner for build 22: three equal large buttons, the aim in the lower corner of the other thumb, the medkit on top, the reload between them and further in.
                    if(Math.Abs(p.kit.look-p.fire.look)>.01||Math.Abs(p.reload.look-p.fire.look)>.01)throw new Exception("the medkit and the reload are not as large as the fire");
                    if(p.kit.w<=p.kit.look||p.reload.w<=p.reload.look||p.aim.look*s<60||p.fire.look*s<80)throw new Exception("small for a thumb "+p.aim.look*s+" "+p.fire.look*s);
                    if(!(p.kit.CY<p.reload.CY&&p.reload.CY<p.aim.CY)||p.aim.CY<240)throw new Exception("the order of the group");
                    float edge=left?p.x1-p.aim.CX:p.aim.CX-p.x0,inner=left?p.x1-p.reload.CX:p.reload.CX-p.x0;if(edge>p.aim.w/2+90+inset||inner<edge+20)throw new Exception("the aim is not in the corner");
                }
                tested++;
            }
        }
        // The view without ARKit, with a stick. The picture approved by the owner, 1672 x 941: the centre of every button and its size, at most 2 % of the screen away.
        {
            float s=TouchLayout.Scale(1672,941);var p=new TouchLayout(false,0,6,1.08f,1672/s,941/s,true);
            var want=new[]{180,739,254,124,446,120,266,496,120,1496,739,264,1535,518,112};var have=new[]{p.stick,p.kit,p.reload,p.fire,p.aim};
            for(int i=0;i<have.Length;i++){
                float x=(have[i].CX-p.x0)*s,y=(have[i].CY-p.y0)*s,d=have[i].look*s;
                if(Math.Abs(x-want[i*3])>1||Math.Abs(y-want[i*3+1])>1||Math.Abs(d-want[i*3+2])>1)throw new Exception("not the approved place: "+i+" "+x+" "+y+" "+d);
            }
            if(Math.Abs((p.pause.CX-p.x0)*s-1588)>1||Math.Abs((p.pause.CY-p.y0)*s-153)>1)throw new Exception("not the approved place of the pause");
        }
        Console.WriteLine(tested+" layouts verified across ten synthetic safe areas, and the approved picture");
        return tested;
    }
}
