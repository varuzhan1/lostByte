# Shared by the pictures of the menu. blender -b --factory-startup -P <script>.py -- WORK OUT [...]
import bpy, sys, math, os
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]
WORK,OUT=os.path.abspath(args[0]),os.path.abspath(args[1])
os.makedirs(OUT,exist_ok=True)

def clean():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)

def cycles(w,h,samples,alpha=False,exposure=0):
    s=bpy.context.scene; s.render.engine='CYCLES'
    p=bpy.context.preferences.addons['cycles'].preferences
    try:
        p.compute_device_type='OPTIX'; p.get_devices()
        for d in p.devices: d.use=d.type=='OPTIX'
        s.cycles.device='GPU'
    except Exception: s.cycles.device='CPU'
    s.cycles.samples=samples; s.cycles.use_denoising=True; s.cycles.denoiser='OPENIMAGEDENOISE'
    s.cycles.max_bounces=6; s.cycles.transparent_max_bounces=12
    s.render.resolution_x=w; s.render.resolution_y=h; s.render.resolution_percentage=100
    s.render.film_transparent=alpha; s.render.image_settings.file_format='PNG'
    s.render.image_settings.color_mode='RGBA' if alpha else 'RGB'
    s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.view_settings.exposure=exposure
    s.render.use_persistent_data=True
    return s

def world(color,strength):
    w=bpy.data.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True
    n=w.node_tree.nodes['Background']; n.inputs[0].default_value=(*color,1); n.inputs[1].default_value=strength

def area(at,to,size,power,color=(1,1,1),wide=None,glossy=True):
    d=bpy.data.lights.new('a','AREA'); d.energy=power; d.color=color; d.size=size
    if wide: d.shape='RECTANGLE'; d.size_y=wide
    o=bpy.data.objects.new('a',d); bpy.context.collection.objects.link(o); o.location=at
    o.rotation_euler=(Vector(to)-Vector(at)).to_track_quat('-Z','Y').to_euler(); o.visible_glossy=glossy; return o

def camera(at,to,lens,ortho=None):
    d=bpy.data.cameras.new('c'); d.lens=lens
    if ortho: d.type='ORTHO'; d.ortho_scale=ortho
    o=bpy.data.objects.new('c',d); bpy.context.collection.objects.link(o); o.location=at
    o.rotation_euler=(Vector(to)-Vector(at)).to_track_quat('-Z','Y').to_euler(); bpy.context.scene.camera=o; return o

def metal(name,color,rough,metallic=1,bump=0,scale=60,emit=None,power=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=(*color,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metallic
    if emit: b.inputs['Emission Color'].default_value=(*emit,1); b.inputs['Emission Strength'].default_value=power
    if bump:
        c=t.nodes.new('ShaderNodeTexCoord'); n=t.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value=scale; n.inputs['Detail'].default_value=8
        u=t.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value=bump; u.inputs['Distance'].default_value=.01
        t.links.new(c.outputs['Object'],n.inputs['Vector']); t.links.new(n.outputs['Fac'],u.inputs['Height']); t.links.new(u.outputs['Normal'],b.inputs['Normal'])
        r=t.nodes.new('ShaderNodeMapRange'); r.inputs['To Min'].default_value=max(0,rough-.12); r.inputs['To Max'].default_value=min(1,rough+.14)
        t.links.new(n.outputs['Fac'],r.inputs['Value']); t.links.new(r.outputs['Result'],b.inputs['Roughness'])
    return m

# Old concrete with streaks and green veins.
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

def render(path):
    bpy.context.scene.render.filepath=path; bpy.ops.render.render(write_still=True)
