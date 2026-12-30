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

def render(path):
    bpy.context.scene.render.filepath=path; bpy.ops.render.render(write_still=True)
