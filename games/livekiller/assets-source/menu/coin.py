# The coin of the game: graphite body, silver bevels, a green ring of segments, a raised silver sign. Own model.
# Writes coin-512.png, the turn as frames turn-00..23.png (256 px) and coin.glb.
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from common import *
import numpy as np
clean()
graphite=metal('graphite',(.035,.038,.040),.46,1,.25,40)
matte=metal('matte',(.012,.013,.014),.72,.6,.6,90)
silver=metal('silver',(.42,.43,.44),.27,1,.10,60)
green=metal('green',(.02,.42,.012),.35,.1,0,1,(.03,.62,.015),.42)
dark=metal('dark',(.004,.004,.005),.8,.2)
def mesh(name,v,f,m,bevel=0,smooth=True):
    d=bpy.data.meshes.new(name); d.from_pydata(v,[],f); d.update(); o=bpy.data.objects.new(name,d); bpy.context.collection.objects.link(o); d.materials.append(m)
    if smooth:
        for p in d.polygons: p.use_smooth=True
        d.set_sharp_from_angle(angle=math.radians(28))
    if bevel:
        b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2; b.limit_method='ANGLE'; b.angle_limit=math.radians(35)
    o.parent=root; return o
root=bpy.data.objects.new('Coin',None); bpy.context.collection.objects.link(root)
# A profile that turns around the axis: (radius, height).
def lathe(name,prof,m,n=160,bevel=0):
    v=[];f=[];k=len(prof)
    for i in range(n):
        a=2*math.pi*i/n
        for r,z in prof: v.append((r*math.cos(a),r*math.sin(a),z))
    for i in range(n):
        for j in range(k):
            f.append((i*k+j,(i+1)%n*k+j,(i+1)%n*k+(j+1)%k,i*k+(j+1)%k))
    return mesh(name,v,f,m,bevel)
T=.085
lathe('rim',[(1,-T*.62),(1,T*.62),(.965,T),(.90,T),(.875,T*.72),(.875,-T*.72),(.90,-T),(.965,-T)],silver)
lathe('band',[(.985,-T*.3),(1.004,-T*.3),(1.004,T*.3),(.985,T*.3)],graphite)
# The milled edge: dark cuts.
v=[];f=[]
for i in range(72):
    a=2*math.pi*i/72
    for r in (.97,1.012):
        for s in (-1,1):
            for z in (-T*.42,T*.42):
                q=a+s*.011; v.append((r*math.cos(q),r*math.sin(q),z))
    b=i*8; f+=[(b,b+1,b+3,b+2),(b+4,b+6,b+7,b+5),(b,b+4,b+5,b+1),(b+2,b+3,b+7,b+6),(b,b+2,b+6,b+4),(b+1,b+5,b+7,b+3)]
mesh('cuts',v,f,dark,0,False)
def arc(name,r0,r1,a0,a1,z0,z1,m,bevel,n=28):
    v=[];f=[]
    for i in range(n+1):
        a=math.radians(a0+(a1-a0)*i/n)
        for r in (r0,r1):
            for z in (z0,z1): v.append((r*math.cos(a),r*math.sin(a),z))
    for i in range(n):
        b=i*4; c=b+4; f+=[(b+1,c+1,c+3,b+3),(b,b+2,c+2,c),(b,c,c+1,b+1),(b+2,b+3,c+3,c+2)]
    f+=[(0,1,3,2),(n*4,n*4+2,n*4+3,n*4+1)]
    return mesh(name,v,f,m,bevel)
# The outline of the sign from its picture.
im=bpy.data.images.load(os.path.join(WORK,'bio.png')); W,H=im.size; A=np.array(im.pixels[:],dtype=np.float32).reshape(H,W,4)[:,:,3]; A=np.pad(A,1)
def contours(A,level=.5):
    seg={}
    H,W=A.shape
    ys,xs=np.where((np.minimum.reduce([A[:-1,:-1],A[1:,:-1],A[:-1,1:],A[1:,1:]])<level)&(np.maximum.reduce([A[:-1,:-1],A[1:,:-1],A[:-1,1:],A[1:,1:]])>=level))
    for y,x in zip(ys,xs):
        c=[A[y,x],A[y,x+1],A[y+1,x+1],A[y+1,x]]; P=[(x,y),(x+1,y),(x+1,y+1),(x,y+1)]; cut=[]
        for i in range(4):
            a,b=c[i],c[(i+1)%4]
            if (a>=level)!=(b>=level):
                t=(level-a)/(b-a); p,q=P[i],P[(i+1)%4]
                cut.append((min(p,q),max(p,q),(p[0]+(q[0]-p[0])*t,p[1]+(q[1]-p[1])*t)))
        for i in range(0,len(cut)-1,2):
            a,b=cut[i],cut[i+1]; seg.setdefault(a[:2],[]).append((b[:2],a[2])); seg.setdefault(b[:2],[]).append((a[:2],b[2]))
    loops=[];used=set()
    for s in seg:
        if s in used: continue
        loop=[];k=s;prev=None
        while k not in used:
            used.add(k); loop.append(seg[k][0][1]); nx=[n for n,_ in seg[k] if n!=prev]; 
            if not nx: break
            prev,k=k,nx[0]
        if len(loop)>20: loops.append(np.array(loop))
    return loops
def sign(side):
    c=bpy.data.curves.new('sign','CURVE'); c.dimensions='2D'; c.fill_mode='BOTH'; c.extrude=.028; c.bevel_depth=.011; c.bevel_resolution=2
    for l in contours(A):
        l=(l-np.array([W/2+1,H/2+1]))/W*1.28
        for _ in range(3): l=(np.roll(l,1,0)+2*l+np.roll(l,-1,0))/4
        l=l[::3]; s=c.splines.new('POLY'); s.points.add(len(l)-1)
        for p,q in zip(s.points,l): p.co=(q[0],q[1],0,1)
        s.use_cyclic_u=True
    c.materials.append(silver); o=bpy.data.objects.new('Sign',c); bpy.context.collection.objects.link(o); o.parent=root
    o.location=(0,0,side*(T*.42+.02)); o.rotation_euler=(0,0 if side>0 else math.pi,0)
for side in (1,-1):
    z=lambda a,b:(side*a,side*b) if side>0 else (side*b,side*a)
    lathe('face%d'%side,[(0.0001,side*T*.30),(.70,side*T*.30),(.70,0),(.0001,0)],matte)
    lathe('step%d'%side,[(.69,0),(.69,side*T*.56),(.715,side*T*.70),(.735,side*T*.56),(.88,side*T*.56),(.88,0)],graphite)
    for a,b in ((18,72),(108,162),(198,252),(288,342)):
        for p,q in ((a,(a+b)/2-1.6),((a+b)/2+1.6,b)): arc('seg',.768,.838,p,q,*z(T*.50,T*.68),green,.006)
    for a in (0,90,180,270): arc('clamp',.735,.892,a-9.5,a+9.5,*z(T*.45,T*.96),silver if a%180 else graphite,.012,8)
    for a in (45,135,225,315):
        lathe('pin',[(0.0001,side*T*.98),(.017,side*T*.98),(.017,0),(.0001,0)],silver,16).location=(.932*math.cos(math.radians(a)),.932*math.sin(math.radians(a)),side*.006)
    sign(side)
s=cycles(512,512,96,True,.0); s.view_settings.view_transform='Standard'; s.view_settings.look='None'; world((.55,.6,.62),.16)
# Long soft lights: they draw the bevels, not the faces.
area((-2.6,2.4,3.0),(0,0,0),1.2,75,(1,1,1),3.0); area((2.8,-.6,2.2),(0,0,0),.6,46,(.85,.95,1),2.6); area((0,-3,1.6),(0,0,0),2.4,45,(.8,1,.85),.6); area((0,.6,4.5),(0,0,0),2.2,22)
camera((0,0,6),(0,0,0),50,2.10)
root.rotation_euler=(math.radians(-8),math.radians(14),0); render(OUT+'/coin-512.png')
s.render.resolution_x=s.render.resolution_y=256; s.cycles.samples=48
for i in range(24):
    root.rotation_euler=(0,2*math.pi*i/24,0); render(OUT+'/turn-%02d.png'%i)
root.rotation_euler=(0,0,0)
for o in bpy.data.objects: o.select_set(o.parent==root or o==root)
try: bpy.ops.export_scene.gltf(filepath=OUT+'/coin.glb',use_selection=True,export_apply=True)
except Exception as e: print('no glb',e)
s.render.resolution_x=1024; s.render.resolution_y=1024
