# Draws the infection of a room: four patterns of branching veins in one picture (Resources/Infection/Veins.png).
# R: when the place is reached while the pattern grows, 0 in the middle, 1 at the tips. G: height. B: dirt around the veins. A: the veins themselves.
# Everything is drawn by this script; no foreign pictures. Run: python assets-source/infection/veins.py
import math,random,sys
from PIL import Image,ImageDraw,ImageFilter,ImageChops
N=1024; S=2; M=N//2
def pattern(seed):
    r=random.Random(seed); W=M*S; c=W/2
    arrive=Image.new('L',(W,W),255); mask=Image.new('L',(W,W),0); tall=Image.new('L',(W,W),0); far=Image.new('L',(W,W),0)
    A,K,T,F=(ImageDraw.Draw(i) for i in(arrive,mask,tall,far)); lines=[]
    def dot(x,y,w,a,h):
        lines.append((a,x,y,w,h))
    def grow(x,y,turn,wide,way,depth,bend):
        steps=0
        while wide>1.3 and way<1:
            step=5.0 if wide>4 else 2.2; turn+=(r.gauss(0,.11)+bend)*(step/5)**.5; x+=math.cos(turn)*step; y+=math.sin(turn)*step; way+=step/(W*.47)
            d=math.hypot(x-c,y-c)/(W*.49)
            if d>1: return
            # Back outwards when it has turned round.
            out=math.atan2(y-c,x-c); off=math.atan2(math.sin(turn-out),math.cos(turn-out)); turn-=off*.035*(1+2*(abs(off)>1.4))
            wide*=(.9935 if depth==0 else .985)**(step/5); steps+=1
            knot=1+.55*math.exp(-((steps%37)-18)**2/14.0)*(depth==0)
            dot(x,y,wide*knot*min(1,.12+(1-d)*2.6),max(way,d*.94),1)
            if r.random()<(.055 if depth==0 else .075)*step/5 and depth<5 and steps>4:
                side=r.choice((-1,1)); grow(x,y,turn+side*r.uniform(.5,1.15),wide*r.uniform(.48,.74),way,depth+1,side*r.uniform(-.02,.012))
                turn-=side*.14
    n=r.randint(8,10); first=-math.pi/2                       # the strongest one goes up in the picture: towards the source
    for i in range(n):
        a=first+i*2*math.pi/n+(0 if i==0 else r.uniform(-.25,.25)); grow(c+math.cos(a)*18,c+math.sin(a)*18,a,(23 if i==0 else r.uniform(11,19)),.04,0,r.uniform(-.008,.008))
    # A net of thin threads between the branches: it closes late.
    pts=[l for l in lines if l[3]>2.2]
    for _ in range(330):
        p=r.choice(pts); best=None
        for q in r.sample(pts,26):
            d=math.hypot(p[1]-q[1],p[2]-q[2])
            if 38<d<150 and (best is None or d<best[0]): best=(d,q)
        if not best: continue
        q=best[1]; k=int(best[0]/1.6); ox,oy=r.uniform(-.25,.25)*best[0],r.uniform(-.25,.25)*best[0]; late=min(1,max(p[0],q[0])*.45+.52)
        for i in range(k+1):
            t=i/k; b=4*t*(1-t); lines.append((min(1,late+.1*b),p[1]+(q[1]-p[1])*t+ox*b,p[2]+(q[2]-p[2])*t+oy*b,2.1-.7*b,.5))
    # The clot in the middle and small islands.
    for _ in range(46):
        a=r.uniform(0,6.283); d=abs(r.gauss(0,.055))*W; lines.append((.02+d/W*.9,c+math.cos(a)*d,c+math.sin(a)*d,r.uniform(12,36)*(1-min(.7,d/W*3)),1))
    for _ in range(70):
        p=r.choice(pts); a=r.uniform(0,6.283); d=r.uniform(8,46); lines.append((min(1,p[0]+.1),p[1]+math.cos(a)*d,p[2]+math.sin(a)*d,r.uniform(2,7),.8))
    # The latest first, so the older and thicker ones lie over them.
    for a,x,y,w,h in sorted(lines,key=lambda l:-l[0]):
        w=max(1.4,w); e=(x-w,y-w,x+w,y+w); A.ellipse((x-w-7,y-w-7,x+w+7,y+w+7),fill=int(a*250))
    for a,x,y,w,h in lines:
        w=max(1.4,w); K.ellipse((x-w,y-w,x+w,y+w),fill=255)
    # Round backs: narrower and higher layers.
    for part,light in((1,70),(.8,120),(.58,175),(.34,225),(.14,255)):
        layer=Image.new('L',(W,W),0); D=ImageDraw.Draw(layer)
        for a,x,y,w,h in lines:
            q=w*part
            if q>=.6: D.ellipse((x-q,y-q,x+q,y+q),fill=int(light*min(1,h*(.45+w/26))))
        tall=ImageChops.lighter(tall,layer)
    small=lambda i:i.resize((M,M),Image.LANCZOS)
    arrive=small(arrive.filter(ImageFilter.GaussianBlur(4))); mask=small(mask); tall=small(tall.filter(ImageFilter.GaussianBlur(1.6)))
    dirt=ImageChops.lighter(mask.filter(ImageFilter.GaussianBlur(9)),mask.filter(ImageFilter.GaussianBlur(24)).point(lambda v:min(255,int(v*1.25))))
    spots=Image.effect_noise((M//7,M//7),90).resize((M,M),Image.BICUBIC); dirt=ImageChops.multiply(dirt,spots.point(lambda v:min(255,150+v//2)))
    return arrive,tall,dirt,mask
sheet=Image.new('RGBA',(N,N))
for i in range(4): sheet.paste(Image.merge('RGBA',pattern(41+i*7)),((i%2)*M,(i//2)*M))
out=sys.argv[1] if len(sys.argv)>1 else 'client/Assets/Resources/Infection/Veins.png'
sheet.save(out,optimize=True)
if len(sys.argv)>2:
    look=Image.new('RGB',(N,N),(150,150,146)); r,g,b,a=sheet.split(); look.paste((18,30,12),(0,0),b.point(lambda v:int(v*.7))); look.paste(Image.merge('RGB',(g.point(lambda v:int(20+v*.45)),g.point(lambda v:int(50+v*.8)),g.point(lambda v:int(12+v*.15)))),(0,0),a); look.save(sys.argv[2])
