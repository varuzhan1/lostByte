# The approved model FLY-01 with the approved flight of FLY-02 (the same skeleton), infected: green veins on the belly.
from common import *
import random
BLEND='fly1.blend'; MOTION='FLY-02-Animated.blend'
def load(open_file=True):
    if open_file: bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK,BLEND))
    else:
        with bpy.data.libraries.load(os.path.join(WORK,BLEND)) as (f,t): t.objects=['Skeleton','Body0','Wing']
        for o in t.objects: bpy.context.collection.objects.link(o)
    for o in list(bpy.data.objects):
        if open_file and o.name not in ('Skeleton','Body0','Wing'): bpy.data.objects.remove(o,do_unlink=True)
    sk=bpy.data.objects['Skeleton']
    with bpy.data.libraries.load(os.path.join(WORK,MOTION)) as (f,t): t.actions=['GreenBottle_InPlace']
    a=t.actions[0]; sk.animation_data_create(); sk.animation_data.action=a
    if a.slots: sk.animation_data.action_slot=a.slots[0]
    infect(bpy.data.materials['FLY-01']); film(bpy.data.materials['film.001']); return sk
def infect(m):
    t=m.node_tree; N=t.nodes; L=t.links; b=N['Principled BSDF']
    c=N.new('ShaderNodeTexCoord'); w=N.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value=9; add=N.new('ShaderNodeVectorMath'); add.operation='MULTIPLY_ADD'
    add.inputs[1].default_value=(.10,.10,.10); L.new(c.outputs['Object'],add.inputs[2]); L.new(w.outputs['Color'],add.inputs[0]); L.new(c.outputs['Object'],w.inputs['Vector'])
    v=N.new('ShaderNodeTexVoronoi'); v.feature='DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value=8.5; L.new(add.outputs[0],v.inputs['Vector'])
    thin=N.new('ShaderNodeMapRange'); thin.inputs['From Min'].default_value=.012; thin.inputs['From Max'].default_value=.055; thin.inputs['To Min'].default_value=1; thin.inputs['To Max'].default_value=0; L.new(v.outputs['Distance'],thin.inputs['Value'])
    x=N.new('ShaderNodeSeparateXYZ'); L.new(c.outputs['Object'],x.inputs[0])
    where=N.new('ShaderNodeMapRange'); where.inputs['From Min'].default_value=-.10; where.inputs['From Max'].default_value=-.20; L.new(x.outputs['Y'],where.inputs['Value'])
    ab=N.new('ShaderNodeMath'); ab.operation='ABSOLUTE'; L.new(x.outputs['X'],ab.inputs[0]); near=N.new('ShaderNodeMapRange'); near.inputs['From Min'].default_value=.175; near.inputs['From Max'].default_value=.15; L.new(ab.outputs[0],near.inputs['Value'])
    zone=N.new('ShaderNodeMath'); zone.operation='MULTIPLY'; L.new(where.outputs[0],zone.inputs[0]); L.new(near.outputs[0],zone.inputs[1])
    p=N.new('ShaderNodeMath'); p.operation='MULTIPLY'; L.new(thin.outputs[0],p.inputs[0]); low=N.new('ShaderNodeMapRange'); low.inputs['From Min'].default_value=-.15; low.inputs['From Max'].default_value=-.12; L.new(x.outputs['Z'],low.inputs['Value']); up=N.new('ShaderNodeMath'); up.operation='MULTIPLY'; L.new(zone.outputs[0],up.inputs[0]); L.new(low.outputs[0],up.inputs[1]); L.new(up.outputs[0],p.inputs[1])
    e=N.new('ShaderNodeMath'); e.operation='MULTIPLY'; e.inputs[1].default_value=2.6; L.new(p.outputs[0],e.inputs[0])
    b.inputs['Emission Color'].default_value=(.07,.85,.03,1); L.new(e.outputs[0],b.inputs['Emission Strength'])
    # The belly itself is darker, with a green cast.
    old=b.inputs['Base Color'].links[0].from_socket; mix=N.new('ShaderNodeMix'); mix.data_type='RGBA'; mix.blend_type='MULTIPLY'; L.new(where.outputs[0],mix.inputs['Factor']); L.new(old,mix.inputs['A']); mix.inputs['B'].default_value=(.34,.50,.26,1); dim=N.new('ShaderNodeMix'); dim.data_type='RGBA'; dim.blend_type='MULTIPLY'; body=N.new('ShaderNodeMapRange'); body.inputs['From Min'].default_value=.20; body.inputs['From Max'].default_value=.14; L.new(x.outputs['Y'],body.inputs['Value']); L.new(body.outputs[0],dim.inputs['Factor']); dim.inputs['B'].default_value=(.42,.45,.45,1); L.new(mix.outputs['Result'],dim.inputs['A']); L.new(dim.outputs['Result'],b.inputs['Base Color'])
def film(m):
    t=m.node_tree; b=t.nodes['Principled BSDF']; l=b.inputs['Base Color'].links
    if l:
        mix=t.nodes.new('ShaderNodeMix'); mix.data_type='RGBA'; mix.blend_type='MULTIPLY'; mix.inputs['Factor'].default_value=.8; t.links.new(l[0].from_socket,mix.inputs['A']); mix.inputs['B'].default_value=(.55,.95,.45,1); t.links.new(mix.outputs['Result'],b.inputs['Base Color'])
    b.inputs['Emission Color'].default_value=(.25,.5,.2,1); b.inputs['Emission Strength'].default_value=.10
def freeze(sk,frame):
    bpy.context.scene.frame_set(frame)
    keep={p.name:(p.location.copy(),p.rotation_quaternion.copy() if p.rotation_mode=='QUATERNION' else p.rotation_euler.copy()) for p in sk.pose.bones}
    sk.animation_data.action=None
    for p in sk.pose.bones:
        p.location=keep[p.name][0]
        if p.rotation_mode=='QUATERNION': p.rotation_quaternion=keep[p.name][1]
        else: p.rotation_euler=keep[p.name][1]
    return keep
