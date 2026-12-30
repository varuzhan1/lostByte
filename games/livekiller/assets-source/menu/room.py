# The infected corridor behind the campaign card. Own scene; the flies are the approved model.
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from insect import *
clean()
def wall(name,color,rough,slime):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; N=t.nodes; L=t.links; b=N['Principled BSDF']; b.inputs['Roughness'].default_value=rough
    c=N.new('ShaderNodeTexCoord'); a=N.new('ShaderNodeTexNoise'); a.inputs['Scale'].default_value=1.3; a.inputs['Detail'].default_value=12; a.inputs['Roughness'].default_value=.7; L.new(c.outputs['Object'],a.inputs['Vector'])
    r=N.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.32; r.color_ramp.elements[0].color=(*[x*.28 for x in color],1); r.color_ramp.elements[1].position=.68; r.color_ramp.elements[1].color=(*color,1); L.new(a.outputs['Fac'],r.inputs['Fac'])
    # Streaks that run down.
    sc=N.new('ShaderNodeMapping'); sc.inputs['Scale'].default_value=(6,6,.35); L.new(c.outputs['Object'],sc.inputs['Vector']); s2=N.new('ShaderNodeTexNoise'); s2.inputs['Scale'].default_value=1.6; s2.inputs['Detail'].default_value=6; L.new(sc.outputs[0],s2.inputs['Vector'])
    r2=N.new('ShaderNodeValToRGB'); r2.color_ramp.elements[0].position=.42; r2.color_ramp.elements[0].color=(.16,.13,.09,1); r2.color_ramp.elements[1].position=.60; r2.color_ramp.elements[1].color=(1,1,1,1); L.new(s2.outputs['Fac'],r2.inputs['Fac'])
    mx=N.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs['Factor'].default_value=.75; L.new(r.outputs[0],mx.inputs['A']); L.new(r2.outputs[0],mx.inputs['B'])
    # Green infection: patches with veins.
    v=N.new('ShaderNodeTexVoronoi'); v.feature='DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value=3.2; w=N.new('ShaderNodeVectorMath'); w.operation='MULTIPLY_ADD'; w.inputs[1].default_value=(.35,.35,.35); L.new(a.outputs['Color'],w.inputs[0]); L.new(c.outputs['Object'],w.inputs[2]); L.new(w.outputs[0],v.inputs['Vector'])
    ve=N.new('ShaderNodeMapRange'); ve.inputs['From Min'].default_value=.0; ve.inputs['From Max'].default_value=.05; ve.inputs['To Min'].default_value=1; ve.inputs['To Max'].default_value=0; L.new(v.outputs['Distance'],ve.inputs['Value'])
    pa=N.new('ShaderNodeTexNoise'); pa.inputs['Scale'].default_value=.55; pa.inputs['Detail'].default_value=5; L.new(c.outputs['Object'],pa.inputs['Vector']); pr=N.new('ShaderNodeMapRange'); pr.inputs['From Min'].default_value=.56; pr.inputs['From Max'].default_value=.68; L.new(pa.outputs['Fac'],pr.inputs['Value'])
    g=N.new('ShaderNodeMath'); g.operation='MULTIPLY'; L.new(ve.outputs[0],g.inputs[0]); L.new(pr.outputs[0],g.inputs[1]); e=N.new('ShaderNodeMath'); e.operation='MULTIPLY'; e.inputs[1].default_value=slime; L.new(g.outputs[0],e.inputs[0]); L.new(e.outputs[0],b.inputs['Emission Strength']); b.inputs['Emission Color'].default_value=(.05,.55,.03,1)
    gm=N.new('ShaderNodeMix'); gm.data_type='RGBA'; L.new(pr.outputs[0],gm.inputs['Factor']); L.new(mx.outputs['Result'],gm.inputs['A']); gm.inputs['B'].default_value=(.025,.055,.02,1); L.new(gm.outputs['Result'],b.inputs['Base Color'])
    u=N.new('ShaderNodeBump'); u.inputs['Strength'].default_value=.5; u.inputs['Distance'].default_value=.03; L.new(a.outputs['Fac'],u.inputs['Height']); L.new(u.outputs[0],b.inputs['Normal']); return m
con=wall('concrete',(.21,.235,.23),.8,.7); flo=wall('floor',(.10,.115,.115),.32,.25); pan=wall('panel',(.12,.145,.145),.55,.5)
steel=metal('steel',(.09,.10,.10),.5,.8,.4,20); hole=metal('hole',(.004,.005,.005),.9,.0)
def box(at,size,m,bevel=.012):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at); o=bpy.context.object; o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); o.data.materials.append(m)
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2
    return o
L0=17
box((0,L0/2,-.1),(3.4,L0+4,.2),flo,0); box((0,L0/2,3.1),(3.4,L0+4,.2),con,0); box((-1.7,L0/2,1.5),(.2,L0+4,3.2),con,0); box((1.7,L0/2,1.5),(.2,L0+4,3.2),con,0)
for i in range(9):
    y=.9+i*2.0
    for x in (-1.6,1.6): box((x,y,1.5),(.14,.22,3),pan,.02)
    box((0,y,2.93),(3.2,.22,.14),pan,.02)
    for x in (-1.585,1.585): box((x,y+1,.55),(.05,1.6,.9),pan,.02); box((x,y+1,1.95),(.04,1.6,1.2),pan,.02)
for x,z,r in ((-1.15,2.72,.075),(-.92,2.78,.045),(1.1,2.74,.09),(1.32,2.62,.05)):
    bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=L0+4,location=(x,L0/2,z),rotation=(math.pi/2,0,0)); bpy.context.object.data.materials.append(steel); bpy.ops.object.shade_smooth()
# The vent in front, on the left.
box((-1.55,1.75,.62),(.10,1.15,.85),steel,.02); box((-1.49,1.75,.62),(.03,1.0,.70),hole,0)
for i in range(9): o=box((-1.475,1.75,.32+i*.075),(.055,1.0,.02),steel,.004); o.rotation_euler=(0,math.radians(32),0)
# Light: the end of the corridor and a few cold lamps.
lamp=metal('lamp',(1,1,1),.5,0,0,1,(.72,.92,1),9); far=metal('far',(1,1,1),.5,0,0,1,(.62,.85,.95),5)
box((0,L0+1.6,1.65),(1.0,.05,1.5),far,0)
for y in (4.9,8.9,12.9): box((.0,y,2.9),(.9,.16,.05),lamp,0); area((0,y,2.8),(0,y,0),.8,34,(.7,.9,1),.2)
area((0,L0+1,1.8),(0,0,1.2),1.6,170,(.66,.88,1)); area((-.4,-.6,2.7),(-.9,3,.8),1.2,34,(.75,.9,.95)); area((1.2,2.4,.3),(-1.6,2.6,1.4),.7,10,(.25,1,.25),None,False)
# Thin mist.
bpy.ops.mesh.primitive_cube_add(size=1,location=(0,L0/2,1.5)); v=bpy.context.object; v.scale=(3.3,L0+3,3.1); m=bpy.data.materials.new('mist'); m.use_nodes=True; t=m.node_tree; t.nodes.remove(t.nodes['Principled BSDF']); p=t.nodes.new('ShaderNodeVolumePrincipled'); p.inputs['Color'].default_value=(.72,.9,.88,1); p.inputs['Density'].default_value=.045; p.inputs['Anisotropy'].default_value=.45; t.links.new(p.outputs[0],t.nodes['Material Output'].inputs['Volume']); v.data.materials.append(m)
sk=load(False); freeze(sk,110); sk.scale=(.62,)*3; kids=[o for o in bpy.data.objects if o.parent==sk]
random.seed(4)
def fly(at,yaw,size,roll=0):
    r=sk.copy(); bpy.context.collection.objects.link(r); r.location=at; r.rotation_euler=(math.radians(random.uniform(-12,12)),math.radians(roll),math.radians(yaw)); r.scale=(size,)*3
    for o in kids:
        c=o.copy(); bpy.context.collection.objects.link(c); c.parent=r
        for mod in c.modifiers:
            if mod.type=='ARMATURE': mod.object=r
for at,yaw,size in (((.62,4.0,2.18),-120,.36),((.05,5.2,1.78),-60,.30),((.80,5.6,1.62),150,.34),((-.1,6.5,1.36),-140,.34),((.38,4.6,1.14),190,.38),((.95,4.9,.78),120,.36),((-.35,8,1.75),-80,.36),((.55,8.6,1.45),-100,.34),((.12,10,1.2),60,.36)): fly(at,yaw,size)
sk.location=(0,-30,0)
d=camera((.12,-.75,1.42),(.02,6,1.42),27)
d.data.dof.use_dof=True; d.data.dof.focus_distance=5; d.data.dof.aperture_fstop=1.8
s=cycles(int(args[2]),int(int(args[2])*.865),int(args[3]),False,.55); s.cycles.volume_step_rate=2; world((.3,.4,.4),.05)
render(OUT+'/room.png')
