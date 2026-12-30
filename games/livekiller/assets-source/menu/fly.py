# The fly of the menu: 16 frames that repeat, wings and legs move a little. Transparent background.
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from insect import *
from mathutils import Euler,Quaternion
sk=load(); base=freeze(sk,int(args[2]) if len(args)>2 else 110)
s=cycles(576,480,64,True,.25); world((.5,.6,.6),.35)
area((2.2,1.4,2.4),(0,0,0),1.4,95,(1,.98,.94)); area((-1.6,-1.2,1.8),(0,-.1,0),1.0,120,(.55,1,.6)); area((1.6,-1.8,.2),(0,0,0),1,26,(.6,.8,1)); area((.4,2.4,-.6),(0,0,0),1.4,14,(.7,1,.8))
camera((2.42,.42,.78),(.0,-.03,.085),66)
n=16; only=args[3:] and [int(x) for x in args[3].split(',')] or range(n)
def turn(name,x,y,z):
    p=sk.pose.bones.get(name)
    if not p: return
    r=base[name][1]; q=r if isinstance(r,Quaternion) else r.to_quaternion()
    q=q@Euler((math.radians(x),math.radians(y),math.radians(z))).to_quaternion()
    if p.rotation_mode=='QUATERNION': p.rotation_quaternion=q
    else: p.rotation_euler=q.to_euler(p.rotation_mode)
for i in only:
    a=2*math.pi*i/n; S=lambda k=1,f=0: math.sin(a*k+f)
    turn('wing_R',5*S(4),0,7*S(2)); turn('wing_L',5*S(4),0,-7*S(2)); turn('head',2*S(1),0,2.5*S(1,1)); turn('belly',2.5*S(1,.6),0,0); turn('tail',3*S(1,.2),0,0)
    for k in (1,2,3):
        for j,side in enumerate('RL'): turn('hip_%d_%s'%(k,side),3*S(1,k+j*2),0,2*S(1,k*2+j)); turn('knee_%d_%s'%(k,side),4*S(1,k*1.7+j),0,0); turn('foot_%d_%s'%(k,side),5*S(2,k+j),0,0)
    render(OUT+'/fly-%02d.png'%i)
