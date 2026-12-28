# Blender: renders frames exported by the harness. blender -b --factory-startup -P tests/harness/render.py -- FOLDER NAME...
# The material repeats the finish rules of OrbitAlloy.shader; it is a preview, not a screenshot of the game.
import bpy, sys, os
from mathutils import Matrix, Vector
folder, names = sys.argv[sys.argv.index('--')+1], sys.argv[sys.argv.index('--')+2:]
for name in names:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    mat = bpy.data.materials.new('alloy'); mat.use_nodes = True
    nt = mat.node_tree; bs = nt.nodes['Principled BSDF']
    col = nt.nodes.new('ShaderNodeVertexColor'); col.layer_name = 'c'
    def math(op, a, b):
        n = nt.nodes.new('ShaderNodeMath'); n.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: nt.links.new(v, n.inputs[i])
        return n.outputs[0]
    a = col.outputs['Alpha']; lum = math('GREATER_THAN', a, .9)
    nt.links.new(col.outputs['Color'], bs.inputs['Base Color'])
    met = math('MULTIPLY', math('SUBTRACT', math('MULTIPLY', a, 1.9), .41), math('SUBTRACT', 1, lum)); nt.links.new(met, bs.inputs['Metallic'])
    nt.links.new(math('SUBTRACT', .72, math('MULTIPLY', a, .55)), bs.inputs['Roughness'])
    nt.links.new(col.outputs['Color'], bs.inputs['Emission Color']); nt.links.new(math('MULTIPLY', lum, 1.6), bs.inputs['Emission Strength'])
    cur = None; parts = []
    for line in open(os.path.join(folder, name+'.txt')):
        p = line.split()
        if p[0] == 'm': cur = (p[1], p[2], [], [], [], []); parts.append(cur)
        elif p[0] == 'v': cur[2].append((float(p[1]), float(p[3]), float(p[2]))); cur[3].append([int(x)/255 for x in p[4:8]]); cur[5].append((float(p[8]), float(p[10]), float(p[9])))
        elif p[0] == 'f': cur[4].append((int(p[1]), int(p[3]), int(p[2])))
        else: cam = [float(x) for x in p[1:]]
    for n, sh, v, c, f, nn in parts:
        if sh != 'OrbitAlloy' or not f: continue
        me = bpy.data.meshes.new(n); me.from_pydata(v, [], f); me.update()   # swapping Y and Z mirrors the space, so the winding is reversed when read
        ca = me.color_attributes.new('c', 'BYTE_COLOR', 'POINT')
        for i, q in enumerate(c): ca.data[i].color_srgb = q
        me.shade_smooth(); me.normals_split_custom_set_from_vertices(nn); me.materials.append(mat)
        sc.collection.objects.link(bpy.data.objects.new(n, me))
    f = Vector((cam[0], cam[2], cam[1])); u = Vector((cam[3], cam[5], cam[4])); r = f.cross(u)
    cd = bpy.data.cameras.new('c'); cd.sensor_fit = 'VERTICAL'; cd.angle = cam[6]*3.14159265/180; cd.clip_start = .02
    co = bpy.data.objects.new('c', cd); co.matrix_world = Matrix((r, u, -f)).transposed().to_4x4(); sc.collection.objects.link(co); sc.camera = co
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.32, .4, .5, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .55
    for rot, e in (((.7, -.5, 0), 3.2), ((-.6, .9, 0), 1.1)):
        l = bpy.data.lights.new('l', 'SUN'); l.energy = e; o = bpy.data.objects.new('l', l); o.rotation_euler = rot; sc.collection.objects.link(o)
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 6; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3
    sc.render.resolution_x, sc.render.resolution_y = 960, 480; sc.render.threads_mode = 'FIXED'; sc.render.threads = 3
    sc.view_settings.view_transform = 'Standard'; sc.render.filepath = os.path.join(os.path.abspath(folder), name+'-3d.png')
    bpy.ops.render.render(write_still=True)
