"""blender -b --factory-startup -P build.py -- preview OUT W01 [W05 ...]"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, kit, mats
from mathutils import Vector
MODULES = ['guns_a', 'guns_b', 'guns_c']
def gun(code):
    if os.environ.get('LK_OLD') != '1': import real; return real.gun(code)
    bpy.ops.wm.read_factory_settings(use_empty=True); kit.parts.clear(); kit.use('Body'); kit.Q = {'W01': 3, 'W04': 1, 'W02': 1}.get(code, 0); mats.library()
    for m in MODULES:
        try: mod = __import__(m)
        except ModuleNotFoundError: continue
        if hasattr(mod, code.lower()): getattr(mod, code.lower())(); break
    obs = [o for l in kit.parts.values() for o in l]
    xs = [v.co for o in obs for v in o.data.vertices]
    return obs, Vector([min(v[i] for v in xs) for i in range(3)]), Vector([max(v[i] for v in xs) for i in range(3)])
def gpu(sc, samples):
    sc.render.engine = 'CYCLES'; p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'CUDA'; p.get_devices()
    for d in p.devices: d.use = d.type == 'CUDA'
    sc.cycles.device = 'GPU'; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.denoiser = 'OPENIMAGEDENOISE'; sc.cycles.max_bounces = 5
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'
def area(loc, at, size, power, color=(1, 1, 1), sy=None):
    l = bpy.data.lights.new('a', 'AREA'); l.energy = power; l.size = size; l.color = color
    if sy: l.shape = 'RECTANGLE'; l.size_y = sy
    o = bpy.data.objects.new('a', l); o.location = loc; o.rotation_euler = (Vector(at)-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.collection.objects.link(o); return o
def world(c, s):
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (*c, 1); w.node_tree.nodes['Background'].inputs[1].default_value = s
def studio(lo, hi, warm=(1, .95, .88), cool=(.86, .93, 1)):
    c = (lo+hi)/2; r = (hi-lo).length
    area(c+Vector((-.5*r, -1.1*r, 1.2*r)), c, r*.9, 46*r*r, warm, r*.5); area(c+Vector((.9*r, -1.0*r, .35*r)), c, r*.5, 20*r*r, cool, r*.9)
    area(c+Vector((.1*r, 1.0*r, .9*r)), c, r*1.1, 60*r*r, cool, r*.35); area(c+Vector((0, -.7*r, -.9*r)), c, r*1.2, 10*r*r)
    world((.55, .58, .62), .38)
def camera(at, direction, lens, size, aspect, fit=1.06):
    d = Vector(direction).normalized(); cd = bpy.data.cameras.new('c'); cd.lens = lens; cd.clip_end = 1000; o = bpy.data.objects.new('c', cd); bpy.context.scene.collection.objects.link(o); bpy.context.scene.camera = o
    dist = size*fit/2/math.tan(cd.angle/2); o.location = at+d*dist; o.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); return o
VIEWS = {'side': ((0, -1, .04), 85), 'q': ((-.62, -1, .42), 70)}
def preview(out, codes):
    for code in codes:
        t = time.time(); obs, lo, hi = gun(code); sc = bpy.context.scene; gpu(sc, 24); studio(lo, hi)
        tris = sum(len(p.vertices)-2 for o in obs for p in o.data.polygons); sc.render.resolution_x, sc.render.resolution_y = 900, 460; size = hi-lo
        for v, (d, lens) in VIEWS.items():
            need = max(size.x, size.z*900/460) if v == 'side' else max(size.x*.93, size.z*900/460*1.05)
            camera((lo+hi)/2, d, lens, need, 0, 1.1); sc.render.filepath = os.path.join(out, f'{code}-{v}.png'); bpy.ops.render.render(write_still=True)
        print('GUN', code, tris, 'tris', [round(x*100) for x in size], f'{time.time()-t:.0f}s', {k: len(l) for k, l in kit.parts.items()}, flush=True)
def cells(out, codes, w=2760, h=1200, samples=40):
    """One transparent picture per weapon for the collection: same camera angle, same light, soft shadow on the wall behind."""
    for code in codes:
        t = time.time(); obs, lo, hi = gun(code); sc = bpy.context.scene; gpu(sc, samples); size = hi-lo; c = (lo+hi)/2; need = max(size.x, size.z*w/h)
        r = need*1.05
        area(c+Vector((-.45*r, -1.1*r, 1.15*r)), c, r*.55, 60*r*r, (1, .95, .88), r*.4); area(c+Vector((.95*r, -.9*r, .3*r)), c, r*.4, 15*r*r, (.86, .93, 1), r*.9)
        area(c+Vector((.1*r, -.1*r, 1.2*r)), c, r*1.1, 34*r*r, (.92, .96, 1), r*.18); area(c+Vector((0, -.8*r, -.9*r)), c, r*1.2, 9*r*r); world((.60, .62, .66), .42)
        bpy.ops.mesh.primitive_plane_add(size=r*4, location=(c.x, hi.y+r*.05, c.z), rotation=(math.pi/2, 0, 0)); bpy.context.object.is_shadow_catcher = True
        sc.view_settings.exposure = -.35; sc.render.film_transparent = True; sc.render.image_settings.color_mode = 'RGBA'; sc.render.resolution_x, sc.render.resolution_y = w, h
        camera(c, (0, -1, .05), 105, need, 0, 1.10); sc.render.filepath = os.path.join(out, f'cell-{code}.png'); bpy.ops.render.render(write_still=True); print('CELL', code, f'{time.time()-t:.0f}s', flush=True)
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--')+1:]
    {'preview': preview, 'cells': cells}[a[0]](a[1], a[2:])
