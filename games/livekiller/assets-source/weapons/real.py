"""Licensed realistic models (see LICENSES.md) in the drawing space of kit.py: x from the muzzle to the rear, z up, millimetres * kit.S.
Sources are not in Git; LK_SOURCES points to the folder with W01 ... W10."""
import bpy, os, math, glob, kit
from mathutils import Vector, Matrix
SRC = os.environ.get('LK_SOURCES', 'C:/workspace/lk-sources')
# file, direction of the muzzle in the file, length in mm, turn in the side plane, objects to leave out
GUNS = {
 'W01': dict(file='source/g17_sf.fbx', fwd='-x', length=204, drop=('Bullet',)),
 'W02': dict(file='source/revolver_game.fbx', fwd='+y', length=292),
 'W03': dict(file='source/HK-MP5.fbx', fwd='+y', length=680),
 'W04': dict(file='source/P90.fbx', fwd='+y', length=505),
 'W05': dict(file='source/in/akm.fbx', fwd='-y', length=880),
 'W06': dict(file='source/Colt_m4A1.fbx', fwd='-y', length=838, tilt=10.3, drop=('ammo', 'mag_20rnd')),
 'W07': dict(file='source/FN_SCAR_17S.blend', fwd='+y', length=965, drop=('308',)),
 'W08': dict(file='source/AUG.fbx', fwd='+x', length=790),
 'W09': dict(file='source/in/model/model.dae', fwd='-y', length=980),
 'W10': dict(file='source/in/AWM/AWM.fbx', fwd='-y', length=1200),
}
T = {     # material -> base, normal, metallic, roughness, occlusion; '-' before the normal map: DirectX (Y-)
 'W01': {'G17': ('BASE', 'NORMAL', 'MET', 'ROUGH', 'AO')},
 'W02': {'M_WP_Revolver': tuple('M_WP_Revolver_'+k for k in ('albedo', 'normal', 'metallic', 'roughness', 'AO'))},
 'W03': {m: tuple(f'HK-MP5A2_Low_{m.replace(" ", "_")}_{k}' for k in ('BaseColor', 'Normal', 'Metallic', 'Roughness', 'none')) for m in ('Attachments', 'Body', 'Buttstock', 'Grip', 'Mag & Barrel')},
 'W04': {'blinn1': tuple('Low2_low2_'+k for k in ('BaseColor', 'Normal', 'Metallic', 'Roughness', 'none'))},
 'W05': {m: (m+'_BaseColor', '-'+m+'_Normal_DirectX', m+'_Metallic', m+'_Roughness', m+'_AO') for m in ('akmDc', 'akmMag', 'barrel', 'receiver', 'wHg', 'wStock')},
 'W06': {**{m: (m+'_BaseColor', '-'+m+'_Normal_DirectX', m+'_Metallic', m+'_Roughness', m+'_AO') for m in ('colt_m4_furniture', 'matech_rear_sight', 'stanag_mag')},
         'colt_m4_main': ('colt_m4_main_BaseColor_gfl', '-colt_m4_main_Normal_DirectX_gfl', 'colt_m4_main_Metallic_gfl', 'colt_m4_main_Roughness_gfl', 'colt_m4_main_AO')},
 'W08': {'01 - Default': ('Albedo-AUG', 'Normal-AUG', 'Metallic-AUG', 'Roughness-AUG.tga', 'AO-AUG'), '02 - Default': ('Albedo-Glass', '', 'Metallic-Glass', 'Roughness-Glass.tga', '')},
 'W09': {m: tuple(m+'_'+k for k in ('albedo', 'normal', 'metallic', 'roughness', 'AO')) for m in ('01___Default', '02___Default')},
 'W10': {'lambert3': ('AWM_albedo', 'AWM_normal', 'AWM_metSmooth', '~', 'AWM_AO'), 'lambert2': ('AWM_scope_albedo', 'AWM_scope_normal', 'AWM_scope_metSmooth', '~', 'AWM_scope_AO')},
}
def find(code, name):
    if not name or name == '~': return None
    edited = os.path.join(SRC, 'clean', code)      # pictures with the brand marks removed
    for d in (edited, os.path.join(SRC, code)):
        for r, _, fs in os.walk(d):
            for f in fs:
                b = f.lower()
                for e in ('.png', '.jpg', '.jpeg', '.tga'):
                    if b == name.lower()+e or b == name.lower().replace('directx', 'directx')+e: return os.path.join(r, f)
def material(m, code, spec):
    m.use_nodes = True; t = m.node_tree; t.nodes.clear(); L = t.links; o = t.nodes.new('ShaderNodeOutputMaterial'); b = t.nodes.new('ShaderNodeBsdfPrincipled'); b.name = 'Principled BSDF'; L.new(b.outputs[0], o.inputs[0])
    uv = t.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'src'
    def img(n, color=False):
        p = find(code, n)
        if not p: return None
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(p, check_existing=True); i.image.colorspace_settings.name = 'sRGB' if color else 'Non-Color'; i.image.alpha_mode = 'CHANNEL_PACKED'; L.new(uv.outputs[0], i.inputs[0]); return i
    base, nrm, met, rough, ao = spec; c = img(base, True); a = img(ao)
    if c and a:
        x = t.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = .6; L.new(c.outputs[0], x.inputs[6]); L.new(a.outputs[0], x.inputs[7]); L.new(x.outputs[2], b.inputs['Base Color'])
    elif c: L.new(c.outputs[0], b.inputs['Base Color'])
    k = img(met)
    if k: s = t.nodes.new('ShaderNodeSeparateColor'); L.new(k.outputs[0], s.inputs[0]); L.new(s.outputs[0], b.inputs['Metallic'])
    if rough == '~': v = t.nodes.new('ShaderNodeMath'); v.operation = 'SUBTRACT'; v.inputs[0].default_value = 1; L.new(k.outputs[1], v.inputs[1]); L.new(v.outputs[0], b.inputs['Roughness'])
    else:
        r = img(rough)
        if r: L.new(r.outputs[0], b.inputs['Roughness'])
    n = img(nrm.lstrip('-'))
    if n:
        q = n.outputs[0]
        if nrm[0] == '-':
            s = t.nodes.new('ShaderNodeSeparateColor'); L.new(q, s.inputs[0]); v = t.nodes.new('ShaderNodeMath'); v.operation = 'SUBTRACT'; v.inputs[0].default_value = 1; L.new(s.outputs[1], v.inputs[1]); j = t.nodes.new('ShaderNodeCombineColor'); L.new(s.outputs[0], j.inputs[0]); L.new(v.outputs[0], j.inputs[1]); L.new(s.outputs[2], j.inputs[2]); q = j.outputs[0]
        nm = t.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'src'; L.new(q, nm.inputs[1]); L.new(nm.outputs[0], b.inputs['Normal'])
    if not c: b.inputs['Base Color'].default_value = (.02, .025, .03, 1); b.inputs['Roughness'].default_value = .12
    missing = [n for n in spec if n and n != '~' and not n.endswith('none') and not find(code, n.lstrip('-'))]
    if missing: print('MISSING', code, missing)
SCAR = {'tan': 'tanmetal', 'tan lower': 'tan', 'tan grip': 'tan', 'tan stock': 'tan', 'mag fde': 'tan', 'mag base': 'tan', 'polymer': 'poly', 'plastic black': 'rubber', 'finish_black': 'black', 'white': 'tanmetal'}
def repaint(code, obs):
    """W07 comes without textures and W09 without wood: they get the materials of mats.py."""
    import mats
    if code not in ('W07', 'W09'): return
    for m in bpy.data.materials: m['own'] = m.name; m.name = 'src '+m.name
    mats.library()
    if code == 'W07':
        for m in {m for m in bpy.data.materials if m.get('metal') is not None}:      # soft edges on a simple mesh
            t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BUMP'); e = t.nodes.new('ShaderNodeBevel'); e.samples = 6; e.inputs[0].default_value = .009; t.links.new(e.outputs[0], b.inputs['Normal'])
        for o in obs:
            for i, m in enumerate(o.data.materials):
                if m and m.get('metal') is None: o.data.materials[i] = bpy.data.materials[SCAR.get(m['own'], 'steel')]
        return
    for o in obs:
        k = len(o.data.materials); src = o.data.materials[0]; o.data.materials.append(wood(src))
        for f, lo, hi in islands(o):
            if (lo.x > 5.9 and hi.x-lo.x > 2) or (WOOD_PUMP and is_pump(lo, hi)):
                for p in f: o.data.polygons[p].material_index = k
WOOD_PUMP = True
def is_pump(lo, hi): return lo.x > 1.2 and hi.x < 4.2 and 1.0 < hi.x-lo.x < 2.4 and hi.y-lo.y > .3
def wood(src):
    """Walnut colour from mats.py, relief (checkering, screws) of the source."""
    m = bpy.data.materials['walnut'].copy(); m.name = 'realwood'; t = m.node_tree; b = t.nodes['Principled BSDF']; q = src.node_tree; n = next((x for x in q.nodes if x.type == 'NORMAL_MAP'), None)
    if n:
        uv = t.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'src'; i = t.nodes.new('ShaderNodeTexImage'); i.image = n.inputs[1].links[0].from_node.image; nm = t.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'src'; t.links.new(uv.outputs[0], i.inputs[0]); t.links.new(i.outputs[0], nm.inputs[1]); bp = next(x for x in t.nodes if x.type == 'BUMP'); t.links.new(nm.outputs[0], bp.inputs['Normal'])
    return m
def islands(o):
    """Loose parts of a mesh: (faces, low corner, high corner); vertices on the same spot count as one."""
    me = o.data; up = {}; at = {}; par = list(range(len(me.vertices)))
    def root(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for v in me.vertices:
        k = tuple(round(c, 4) for c in v.co)
        if k in at: par[root(v.index)] = root(at[k])
        else: at[k] = v.index
    for e in me.edges: a, b = map(root, e.vertices); par[a] = b
    for p in me.polygons: up.setdefault(root(p.vertices[0]), []).append(p.index)
    out = []
    for f in up.values():
        c = [me.vertices[i].co for p in f for i in me.polygons[p].vertices]; out.append((f, Vector([min(q[i] for q in c) for i in range(3)]), Vector([max(q[i] for q in c) for i in range(3)])))
    return out
def load(code):
    g = GUNS[code]; f = os.path.join(SRC, code, g['file']); bpy.ops.wm.read_factory_settings(use_empty=True)
    if f.endswith('.fbx'): bpy.ops.import_scene.fbx(filepath=f)
    elif f.endswith('.dae'): bpy.ops.wm.collada_import(filepath=f)
    else: bpy.ops.wm.open_mainfile(filepath=f, load_ui=False, use_scripts=False)
    bpy.context.view_layer.update(); obs = []; sc = bpy.context.scene
    for o in list(bpy.data.objects):
        if o.type != 'MESH' or any(o.name.startswith(d) for d in g.get('drop', ())): continue
        dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); me.transform(o.matrix_world)
        if o.matrix_world.determinant() < 0: me.flip_normals()
        n = bpy.data.objects.new(o.name.replace('.', '_'), me); obs.append(n)
    for o in list(bpy.data.objects):
        if o not in obs: bpy.data.objects.remove(o)
    for o in obs:
        sc.collection.objects.link(o); u = o.data.uv_layers
        while len(u) > 1: u.remove(u[-1])
        if u: u[0].name = 'src'
    a = {'+x': 180, '-x': 0, '+y': 90, '-y': -90}[g['fwd']]; R = Matrix.Rotation(math.radians(g.get('tilt', 0)), 4, 'Y') @ Matrix.Rotation(math.radians(a), 4, 'Z')
    for o in obs: o.data.transform(R)
    def box():
        v = [q.co for o in obs for q in o.data.vertices]; return Vector([min(p[i] for p in v) for i in range(3)]), Vector([max(p[i] for p in v) for i in range(3)])
    lo, hi = box(); k = g['length']*kit.S/(hi.x-lo.x); zero = Vector((lo.x, g.get('mid', 0) or (lo.y+hi.y)/2 if g.get('centre') else 0, hi.z))
    for o in obs: o.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-zero))
    for m in {s.material for o in obs for s in o.material_slots if s.material}:
        spec = T.get(code, {}).get(m.name) or T.get(code, {}).get(m.name.split('.')[0])
        if spec: material(m, code, spec)
        elif code != 'W07': material(m, code, ('', '', '', '', ''))
    repaint(code, obs); return obs, *box()
# moving parts: group -> object name prefixes or tests of a loose part (low corner, high corner in mm)
PARTS = {
 'W01': dict(Slide=lambda a, b, m: a.z > -40 and not (b.x < 77 and a.x < 1) and not b.x < 10, Mag=lambda a, b, m: a.x > 120 and b.z < -20, Trigger=lambda a, b, m: a.x > 95 and b.x < 122 and b.z < -40),
 'W02': dict(Cylinder=('wheel_low',), Hammer=('Hammer',), Trigger=('trigger',)),
 'W03': dict(Mag=lambda a, b, m: a.z < -270, Slide=lambda a, b, m: a.y < -29 and b.x < 125, Trigger=lambda a, b, m: a.x > 320 and b.x < 337 and b.z < -120),
 'W04': dict(Mag=lambda a, b, m: a.x > 80 and b.x > 365 and b.x < 382, Slide=lambda a, b, m: a.x > 70 and b.x < 105 and b.z < -105, Trigger=lambda a, b, m: a.x > 102 and b.x < 190 and b.y < 6 and b.z < -120),
 'W05': dict(Mag=('akmMag',), Slide=('barrel_002',), Trigger=('receiver_008',)),
 'W06': dict(Mag=lambda a, b, m: m == 'stanag_mag', Slide=lambda a, b, m: 414 < a.x < 422 and 555 < b.x < 563 and b.y < 13, Trigger=lambda a, b, m: 504 < a.x and b.x < 527 and b.y < 5 and b.z < -110),
 'W07': dict(Mag=('mag_0', 'mag'), Slide=('Charging', 'bolt_carrier'), Trigger=('main_008',)),
 'W08': dict(Mag=lambda a, b, m: a.x > 495 and b.x < 603 and a.z < -110, Slide=lambda a, b, m: a.y < -50, Trigger=lambda a, b, m: a.x > 345 and b.x < 380),
 'W09': dict(Pump=lambda a, b, m: a.x > 170 and b.x < 355, Trigger=lambda a, b, m: a.x > 617 and b.x < 640),
 'W10': dict(Mag=('mag',), Slide=('bolt',), Trigger=('trigger',)),
}
def cut(o, faces, name):
    """Moves faces into an object of their own; textures and custom normals stay."""
    import bmesh
    n = o.copy(); n.data = o.data.copy(); n.name = name; bpy.context.scene.collection.objects.link(n); keep = set(faces)
    for q, inside in ((o, False), (n, True)):
        bm = bmesh.new(); bm.from_mesh(q.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f.index in keep) != inside], context='FACES'); bm.to_mesh(q.data); bm.free()
    return n
def gun(code):
    """Same answer as build.gun: fills kit.parts, returns objects and corners."""
    obs, lo, hi = load(code); kit.parts.clear(); mm = 1/kit.S
    for g, t in PARTS[code].items():
        if isinstance(t, tuple): kit.parts[g] = [o for o in obs if o.name.startswith(t) and not (g == 'Mag' and o.name.startswith('mag_eject'))]
        else:
            found = []
            for o in list(obs):
                f = [i for fs, a, b in islands(o) if t(a*mm, b*mm, o.data.materials[o.data.polygons[fs[0]].material_index].name) for i in fs]
                if f and len(f) == len(o.data.polygons): found.append(o)
                elif f: n = cut(o, f, o.name+'_'+g); obs.append(n); found.append(n)
            kit.parts[g] = found
        if not kit.parts[g]: print('EMPTY', code, g)
    used = {o for l in kit.parts.values() for o in l}; kit.parts['Body'] = [o for o in obs if o not in used]
    return obs, lo, hi
