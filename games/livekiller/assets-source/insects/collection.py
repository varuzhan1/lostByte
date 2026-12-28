"""The collection sheet: blender -b --factory-startup -P collection.py -- MODELS_DIR OUT.png WIDTH SAMPLES
The files of the game (FBX and pictures) are loaded as they are and lit in a neutral studio. Nothing is painted over the render."""
import sys, os, math
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'weapons')]
import bpy, build, insects
from mathutils import Vector, Matrix
src, out, width, samples = sys.argv[sys.argv.index('--')+1:]; width, samples = int(width), int(samples)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; build.gpu(sc, samples); sc.render.resolution_x, sc.render.resolution_y = width, width*9//16
W, H = 4.8, 2.7; font = bpy.data.fonts.load('C:/Windows/Fonts/segoeuib.ttf'); light = bpy.data.fonts.load('C:/Windows/Fonts/segoeui.ttf')
def plain(name, c, r=.8):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = r; return m
ink, grey = plain('ink', (.012, .012, .013)), plain('grey', (.10, .10, .105))
def text(s, x, y, size, mat, f=font, align='CENTER'):
    c = bpy.data.curves.new(s, 'FONT'); c.body = s; c.size = size; c.font = f; c.align_x = align; c.materials.append(mat); o = bpy.data.objects.new(s, c); o.location = (x, y, .002); sc.collection.objects.link(o)
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0)); bpy.context.object.data.materials.append(plain('ground', (.56, .565, .57), .9))
SIZES = {'FLY-01': '5–12 cm', 'FLY-02': '6–13 cm', 'FLY-03': '13–18 cm', 'FLY-04': '6–13 cm', 'FLY-05': '36 cm', 'FLY-06': '42 cm'}
text('SHOT ZONE AR  ·  INSECT COLLECTION 01', 0, H/2-.21, .125, ink); text('Renders of the game models  ·  LostByte', 0, H/2-.335, .062, grey, light)
for i, code in enumerate(SIZES):
    k = insects.KINDS[code]; col, row = i % 3, i//3; x, y = (col-1)*1.55, .42-row*1.16; old = set(sc.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(src, code+'.fbx')); new = [o for o in sc.objects if o not in old]; arm = next(o for o in new if o.type == 'ARMATURE')
    pics = [bpy.data.images.load(os.path.join(src, f'{code}_{n}.png')) for n in ('BaseColor', 'Normal', 'Mask')]; pics[2].alpha_mode = 'CHANNEL_PACKED'
    for p in pics[1:]: p.colorspace_settings.name = 'Non-Color'
    skin, film = insects.material(code, pics), insects.material(code+' film', [bpy.data.images.load(os.path.join(src, f"Wing{k['wing']}.png"))], True)
    for o in new:
        if o.type != 'MESH': continue
        o.data.materials.clear(); o.data.materials.append(film if o.name.startswith(('Wing', 'Blur')) else skin); o.hide_render = o.name.startswith(('Blur', 'Body1', 'Body2'))
    insects.pose_rest(arm); s = .76 if code not in ('FLY-05', 'FLY-06') else .80; back = arm.matrix_world.copy(); R = Matrix.Rotation(math.radians(-38), 4, 'Z')
    arm.matrix_world = Matrix.Translation((x+.02, y+.09, .25*s)) @ R @ Matrix.Scale(s, 4) @ back
    text(code, x, y-.505, .088, ink); text(f"{k['name']}  ·  {SIZES[code]}", x, y-.59, .058, grey, light)
c = Vector((0, 0, 0)); build.area((-2.6, 2.6, 4.2), c, 2.2, 250, (1, .97, .93)); build.area((3.6, .4, 3.0), c, 1.8, 95, (.85, .92, 1)); build.area((0, -3.4, 2.4), c, 2.4, 90, (.95, .97, 1)); build.world((.78, .80, .83), .55)
cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = W; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (0, 0, 9); sc.render.image_settings.compression = 60; sc.render.filepath = out; bpy.ops.render.render(write_still=True); print('SHEET', out)
