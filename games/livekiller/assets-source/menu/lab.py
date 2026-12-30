# The dark laboratory of the shop: a round podium, shelves with green tubes and a microscope far behind. Own scene.
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from common import *
import random
clean(); random.seed(3)
steel=metal('steel',(.30,.31,.32),.28,1,.12,30); dark=metal('dark',(.018,.021,.022),.5,.6,.3,8); wall=metal('wall',(.020,.026,.026),.7,.2,.4,3); floor=metal('floor',(.012,.015,.015),.22,.4,.15,6)
ring=metal('ring',(.02,.4,.02),.4,0,0,1,(.03,.62,.02),.75); fluid=metal('fluid',(.02,.5,.02),.2,0,0,1,(.03,.60,.02),.60); plate=metal('plate',(.10,.105,.11),.36,.9,.12,24); lamp=metal('lamp',(1,1,1),.5,0,0,1,(.55,.85,.9),3)
glass=metal('glass',(.16,.22,.22),.1,.1)
def box(at,size,m,bevel=.01):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at); o=bpy.context.object; o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); o.data.materials.append(m)
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2
    return o
def rod(at,r,h,m,rot=(0,0,0),bevel=0):
    bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=h,location=at,rotation=rot,vertices=96 if r>.3 else 32); o=bpy.context.object; o.data.materials.append(m); bpy.ops.object.shade_auto_smooth()
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=3; b.limit_method='ANGLE'
    return o
box((0,0,-.05),(16,16,.1),floor,0); box((0,5.2,2),(16,.2,5),wall,0)
rod((0,0,.09),1.42,.18,dark,bevel=.02); rod((0,0,.185),1.335,.02,ring); rod((0,0,.23),1.30,.09,steel,bevel=.022); rod((0,0,.278),1.18,.008,plate); rod((0,0,.281),1.10,.006,steel); rod((0,0,.283),1.075,.006,plate)
for i in range(7): box((-6+i*2,5.05,1.9),(.10,.12,4),dark)
box((0,4.2,.92),(11,.9,.10),dark,.02); box((0,4.6,.45),(11,.1,.9),wall); box((0,4.7,2.35),(9,.5,.06),dark)
for x0 in (-3.9,2.7):
    box((x0+.45,4.0,1.02),(1.15,.26,.07),steel); box((x0+.45,4.0,1.26),(1.15,.26,.03),steel)
    for i in range(6): z=.10+random.random()*.16; z+=.06; rod((x0+i*.18,4.0,1.06+z/2),.060,z,fluid); rod((x0+i*.18,4.0,1.24),.055,.42,glass)
for i in range(12): h=.18+random.random()*.32; rod((-3.9+i*.68+random.random()*.2,4.7,2.38+h/2),.07+random.random()*.06,h,fluid if i%4==1 else dark)
# A microscope.
x=-2.0; box((x,3.9,1.02),(.55,.42,.09),steel); box((x-.16,3.9,1.38),(.10,.14,.72),dark); rod((x+.02,3.9,1.66),.085,.55,steel,(0,math.radians(-28),0)); rod((x+.14,3.9,1.38),.05,.26,steel); box((x+.06,3.9,1.18),(.38,.32,.04),dark)
box((3.9,4.3,1.35),(.95,.10,.70),dark); box((3.9,4.24,1.36),(.84,.02,.58),metal('screen',(0,0,0),.4,0,0,1,(.01,.16,.03),.35))
for x in (-3.6,0,3.6): box((x,4.95,3.35),(1.6,.05,.05),lamp,0)
area((0,-.6,4.4),(0,0,.3),1.8,260,(.95,1,1)); area((-3.4,-1.6,2.2),(0,0,.3),.8,60,(.7,.95,1),2); area((3.2,1.9,1.6),(0,0,.4),.8,55,(.4,1,.45),2,False); area((0,3.0,3.3),(0,5,1.1),5,110,(.6,.9,.95),.4); area((-3.2,2.2,2.4),(-2.6,4.2,1.1),1,30,(.8,.95,1),None,False)
c=camera((0,-6.4,1.42),(0,0,.74),45); c.data.dof.use_dof=True; c.data.dof.focus_distance=5.4; c.data.dof.aperture_fstop=.75
cycles(int(args[2]),int(int(args[2])*.5625),int(args[3]),False,.1); world((.3,.4,.4),.04); render(OUT+'/lab.png')
