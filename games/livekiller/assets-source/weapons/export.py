"""Game assets: blender -b --factory-startup -P export.py -- ASSET_DIR SHOT_DIR W01 [...]   |   -- hands ASSET_DIR
Output: FBX (weapon, gloves, common rig, ten clips), BaseColor / Normal / Mask textures and control pictures."""
import sys, os, json, math, time
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, bmesh, numpy as np, kit, mats, build, hands, glove
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
SIZE = 2048; FPS = 30; VIEWS = ()      # VIEWS: only the first person and the hands
CAT = {w['id'][3:]: w for w in json.load(open(os.path.join(HERE, 'catalog.json'), encoding='utf-8'))['weapons']}
R90 = Matrix.Rotation(math.pi/2, 4, 'Z')
def space(trig):
    """Drawing millimetres -> metres: forward is -Y, up is +Z, zero in the trigger."""
    return Matrix.Scale(.001, 4) @ R90 @ Matrix.Translation((-trig[0], 0, -trig[1]))
# ---------- grasp ----------
def grasp(h, obs):
    vs, fs = [], []
    for o in obs:
        k = len(vs); vs += [v.co/kit.S for v in o.data.vertices]; fs += [tuple(k+i for i in p.vertices) for p in o.data.polygons]
    bvh = BVHTree.FromPolygons(vs, fs); (tx, tz), a = h['trigger'], math.radians(h['lean'])
    F = Vector((-math.cos(a), 0, -math.sin(a))); T = Vector((-math.sin(a), 0, math.cos(a)))
    at = h.get('palm'); r = hands.Hand('R', Vector((at[0], 30, at[1])) if at else Vector((tx, 30, tz))-F*70-T*32, Matrix.Rotation(math.radians(-9), 3, T) @ F, Matrix.Rotation(math.radians(-9), 3, T) @ Vector((0, -1, 0)), h.get('elbow', (.86, .22, -.46)))
    hands.seat(r, bvh, []); hands.close(r, bvh, []); kind, *d = h['left']
    if kind == 'under':
        F2 = Vector((-.42, .90, .02)); l = hands.Hand('L', (d[0], -8, d[1]-14), F2, (0, 0, 1), (.70, -.42, -.58)); caps = []
    elif kind == 'grip':
        l = hands.Hand('L', (d[0]+44, -34, d[1]-28), (-1, 0, -.06), (0, 1, 0), (.72, -.40, -.56)); caps = []
    else:
        caps = r.solids(); l = hands.Hand('L', Vector((tx+50, -46, tz))-T*52, Matrix.Rotation(math.radians(14), 3, T) @ F, Matrix.Rotation(math.radians(14), 3, T) @ Vector((0, 1, 0)), (.72, -.40, -.62) if 'elbow' in h else (.74, -.42, -.52))
    hands.seat(l, bvh, caps, 60); hands.close(l, bvh, caps)
    return r, l, bvh
# ---------- rig ----------
def rig(w, H, M):
    """The same skeleton for every weapon; only the pose of the hands and the attachment points differ."""
    arm = bpy.data.armatures.new('LK_Rig'); ob = bpy.data.objects.new('LK_Rig', arm); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active = ob; bpy.ops.object.mode_set(mode='EDIT')
    def bone(n, head, tail, z=None, parent=None, deform=True):
        b = arm.edit_bones.new(n); b.head = head; b.tail = tail; b.use_deform = deform
        if z is not None: b.align_roll(z)
        if parent: b.parent = arm.edit_bones[parent]
    up = Vector((0, 0, 1)); y = Vector((0, .05, 0)); bone('root', (0, 0, 0), y, up); bone('weapon', (0, 0, 0), y, up, 'root')
    P = lambda x, z, yy=0: M @ Vector((x, yy, z)); h = w['hold']; tx, tz = h['trigger']; ex, ez = h['eject']
    for n in ('mag', 'slide', 'trigger', 'cylinder', 'hammer'): bone(n, PIV[n], PIV[n]+y, up, 'weapon')
    for n, q in (('at_muzzle', P(*h['muzzle'])), ('at_sight', P(*h['sight'])), ('at_eject', P(ex, ez, 16)), ('at_mag', PIV['mag'])): bone(n, q, q+y*.4, up, 'weapon', False)
    pose = {}
    for hd in H:
        rest = REST[hd.side]; fr, fp = hands.frames(rest), hands.frames(hd)
        for n in fr:
            a, b, z = fr[n]; bone(n, a*.001, b*.001, z, 'weapon' if n.startswith('forearm') else 'forearm_'+hd.side if n.startswith('hand') else 'hand_'+hd.side if n[-3] == '1' else n[:-3]+str(int(n[-3])-1)+n[-2:])
            pose[n] = tuple(fp[n])
    bpy.ops.object.mode_set(mode='OBJECT'); return ob, pose
def rest_hand(side):
    s = 1 if side == 'R' else -1; h = hands.Hand(side, (-160*s, -120, -160), (0, -1, 0), (0, 0, -1), (0, 1, 0)); h.th = glove.thumb_rest(); return h
def frame(a, b, z):
    y = (b-a).normalized(); x = y.cross(z).normalized(); z = x.cross(y); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = a; return m
class Poser:
    def __init__(s, ob, pose, M):
        s.ob = ob; s.rest = {b.name: b.matrix_local.copy() for b in ob.data.bones}; s.par = {b.name: b.parent.name if b.parent else None for b in ob.data.bones}; rot = M.to_3x3().normalized()
        s.world = {n: frame(M @ a, M @ b, rot @ z) for n, (a, b, z) in pose.items()}
        for n, m in s.world.items():      # keep the rest roll convention of Blender
            s.world[n] = m
        for b in ob.pose.bones: b.rotation_mode = 'QUATERNION'
        s.last = {}
    def basis(s, n, m, parent): 
        p = s.par[n]; loc = s.rest[p].inverted() @ s.rest[n] if p else s.rest[n]; return loc.inverted() @ (parent.inverted() if parent else Matrix.Identity(4)) @ m
    def key(s, f, weapon=(0, 0, 0, 0, 0, 0), move={}, left=(0, 0, 0), curl=0):
        """weapon: x, y, z in metres and pitch, yaw, roll in degrees; move: bone -> (dx, dy, dz, turn about X, turn about Y); left: shift of the support arm."""
        x, y, z, p, yw, r = weapon; W = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yw), 4, 'Z') @ Matrix.Rotation(math.radians(p), 4, 'X') @ Matrix.Rotation(math.radians(r), 4, 'Y')
        b = {'weapon': W}
        for n, (dx, dy, dz, tx, ty) in move.items(): b[n] = Matrix.Translation((dx, dy, dz)) @ Matrix.Rotation(math.radians(tx), 4, 'X') @ Matrix.Rotation(math.radians(ty), 4, 'Y')
        for n in ('mag', 'slide', 'trigger', 'cylinder', 'hammer'): b.setdefault(n, Matrix.Identity(4))
        for n, m in s.world.items():
            sh = Matrix.Translation(left) if n.endswith('_L') else Matrix.Identity(4); p = s.par[n]; pm = (sh @ s.world[p]) if p in s.world else s.rest['weapon']
            q = sh @ m; b[n] = (s.rest[p].inverted() @ s.rest[n]).inverted() @ pm.inverted() @ q
            if curl and n in ('index_2_R', 'index_3_R'): b[n] = b[n] @ Matrix.Rotation(math.radians(CURL*curl), 4, 'X')
        for n, m in b.items():
            pb = s.ob.pose.bones[n]; l, q, _ = m.decompose()
            if n in s.last and s.last[n].dot(q) < 0: q.negate()
            s.last[n] = q; pb.location = l; pb.rotation_quaternion = q; pb.keyframe_insert('location', frame=f, group=n); pb.keyframe_insert('rotation_quaternion', frame=f, group=n)
CURL = 5
def clips(ps, w, M, moving):
    h = w['hold']; sight = M @ Vector((h['sight'][0], 0, h['sight'][1])); hip = Vector((-.09, -.40, -.15)); pistol = h['left'][0] == 'cup'
    if pistol: hip = Vector((-.055, -.46, -.12))
    aim = Vector((0, -.22 if not pistol else -.42, 0))-sight; aim.x = 0; H0 = (*hip, 0, 0, 0); A = (*aim, 0, 0, 0); low = (hip.x-.04, hip.y+.08, hip.z-.34, -48, 14, 0)
    def off(b, *d): return tuple(p+q for p, q in zip(b, d+(0,)*(6-len(d))))
    pump = 'Pump' in moving.values(); back = .085 if pump else .034; made = []
    def clip(name, keys):
        a = bpy.data.actions.new(name); a.use_fake_user = True; ps.ob.animation_data_create(); ps.ob.animation_data.action = a; ps.last = {}
        for f, kw in keys: ps.key(f, **kw)
        made.append(a); a['frames'] = keys[-1][0]
    clip('Idle', [(0, dict(weapon=H0)), (20, dict(weapon=off(H0, .0015, 0, -.0028, .35, .15, .2))), (42, dict(weapon=off(H0, -.001, 0, .0016, -.25, -.1, -.15))), (60, dict(weapon=H0))])
    clip('Equip', [(0, dict(weapon=low)), (10, dict(weapon=off(H0, 0, 0, .012, 5, -2, 0))), (15, dict(weapon=off(H0, 0, 0, -.003, -1.2))), (20, dict(weapon=H0))])
    clip('Unequip', [(0, dict(weapon=H0)), (4, dict(weapon=off(H0, 0, 0, .008, 3))), (14, dict(weapon=low))])
    clip('Inspect', [(0, dict(weapon=H0)), (16, dict(weapon=off(H0, .05, .02, .06, 10, 38, 22))), (40, dict(weapon=off(H0, .055, .02, .062, 11, 41, 25))), (58, dict(weapon=off(H0, .04, .0, .05, 6, -34, -38))), (80, dict(weapon=off(H0, .042, .0, .052, 7, -36, -41))), (100, dict(weapon=H0))])
    clip('AimTransition', [(0, dict(weapon=H0)), (5, dict(weapon=tuple(p*.35+q*.65 for p, q in zip(H0, A)))), (8, dict(weapon=off(A, 0, 0, .001, .3))), (10, dict(weapon=A))])
    clip('ReturnToIdle', [(0, dict(weapon=A)), (6, dict(weapon=tuple(p*.75+q*.25 for p, q in zip(H0, A)))), (12, dict(weapon=H0))])
    kick = off(H0, 0, .016, .003, 2.6, .3, .4); tr = {'trigger': (0, .002, 0, -9, 0)}
    if pump: act = [(0, dict(weapon=H0)), (2, dict(weapon=off(H0, 0, .028, .006, 5), move=tr, curl=1)), (8, dict(weapon=H0)), (13, dict(weapon=off(H0, 0, .006, -.004, -2, 0, 3), move={'slide': (0, back, 0, 0, 0)}, left=(0, back, 0))), (19, dict(weapon=off(H0, 0, -.004, 0, .8))), (24, dict(weapon=H0))]
    elif 'cylinder' in moving: act = [(0, dict(weapon=H0)), (2, dict(weapon=off(H0, 0, .02, .012, 9), move={**tr, 'cylinder': (0, 0, 0, 0, 60), 'hammer': (0, 0, 0, 0, 0)}, curl=1)), (8, dict(weapon=off(H0, 0, .004, .002, 2), move={'cylinder': (0, 0, 0, 0, 60), 'hammer': (0, 0, 0, 24, 0)})), (14, dict(weapon=H0, move={'cylinder': (0, 0, 0, 0, 60)}))]
    else: act = [(0, dict(weapon=H0)), (1, dict(weapon=kick, move={**tr, 'slide': (0, back, 0, 0, 0)}, curl=1)), (3, dict(weapon=off(H0, 0, .008, .002, 1.4), move=tr, curl=1)), (6, dict(weapon=off(H0, 0, -.002, 0, -.3))), (9, dict(weapon=H0))]
    clip('GameAction', act)
    clip('Empty', [(0, dict(weapon=H0)), (2, dict(weapon=off(H0, 0, 0, -.003, -.8, 0, .4), move=tr, curl=1)), (5, dict(weapon=off(H0, 0, 0, -.002, -.4, 0, .2), move=tr, curl=1)), (10, dict(weapon=H0))])
    tilt = off(H0, .03, .02, .03, 8, 6, -18)
    if 'mag' in moving and w['id'] != 'LK-W04':
        to = PALM['mag']-PALM['hand']; d = Vector((0, .03, -.24)); t2 = tuple(to+d)
        rs = [(0, dict(weapon=H0)), (8, dict(weapon=tilt, left=tuple(to*.6))), (13, dict(weapon=tilt, left=tuple(to))), (22, dict(weapon=off(tilt, 0, 0, .004), move={'mag': (*d, -14, 0)}, left=t2)), (32, dict(weapon=tilt, move={'mag': (*d, -14, 0)}, left=t2)), (43, dict(weapon=tilt, left=tuple(to))), (46, dict(weapon=off(tilt, 0, 0, .008, 1.5), left=tuple(to))), (52, dict(weapon=off(H0, .01, .006, .01, 3, 2, -6), left=tuple(to*.4))), (60, dict(weapon=H0))]
    elif 'mag' in moving:
        up = (0, .02, .11, 10, 0); t = tuple(Vector((.02, .16, .20)))
        rs = [(0, dict(weapon=H0)), (12, dict(weapon=tilt, left=t)), (22, dict(weapon=tilt, move={'mag': up}, left=tuple(Vector(t)+Vector((0, .02, .1))))), (32, dict(weapon=tilt, move={'mag': up}, left=tuple(Vector(t)+Vector((0, .02, .1))))), (44, dict(weapon=tilt, left=t)), (60, dict(weapon=H0))]
    else:
        side = tuple(Vector((.03, .22, -.10))); far = tuple(Vector((.06, .30, -.24)))
        rs = [(0, dict(weapon=H0)), (10, dict(weapon=tilt, left=side)), (20, dict(weapon=tilt, left=far)), (30, dict(weapon=off(tilt, 0, 0, .006, 1), left=side)), (40, dict(weapon=tilt, left=far)), (50, dict(weapon=off(tilt, 0, 0, .006, 1), left=side)), (62, dict(weapon=H0))]
    clip('ResourceRestore', rs)
    clip('Switch', [(0, dict(weapon=H0)), (10, dict(weapon=low)), (13, dict(weapon=low)), (22, dict(weapon=off(H0, 0, 0, .01, 4))), (28, dict(weapon=H0))])
    return made, H0
# ---------- textures ----------
def bake(ob, out, name, size, high=None):
    """high: a fine mesh whose look is transferred to ob."""
    sc = bpy.context.scene; sc.render.bake.margin = 8; sc.render.bake.use_clear = True; bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    im = bpy.data.images.new('bake', size, size, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; ms = [m for m in (high or ob).data.materials]; nodes = []; tg = ms
    if high:
        t = bpy.data.materials.new('target'); t.use_nodes = True; ob.data.materials.clear(); ob.data.materials.append(t); tg = [t]; high.select_set(True); b = sc.render.bake; b.use_selected_to_active = True; b.cage_extrusion = .02; b.max_ray_distance = .06
        for p in ob.data.polygons: p.material_index = 0
    for m in tg: n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = im; m.node_tree.nodes.active = n; nodes.append(n)
    px = lambda: (lambda a: (im.pixels.foreach_get(a), a.reshape(size, size, 4).copy())[1])(np.empty(size*size*4, np.float32))
    def emit(socket, value=None):
        old = []
        for m in ms:
            t = m.node_tree; b = t.nodes['Principled BSDF']; o = next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL'); e = t.nodes.new('ShaderNodeEmission'); s = b.inputs[socket] if socket else None
            if s and s.is_linked: t.links.new(s.links[0].from_socket, e.inputs[0])
            else: v = value(m) if value else s.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, '__len__') else (v, v, v, 1)
            t.links.new(e.outputs[0], o.inputs[0]); old.append((t, b, o, e))
        sc.cycles.samples = 6; bpy.ops.object.bake(type='EMIT'); r = px()
        for t, b, o, e in old: t.links.new(b.outputs[0], o.inputs[0]); t.nodes.remove(e)
        return r
    col = emit('Base Color'); rough = emit('Roughness'); metal = emit('Metallic'); det = emit(None, lambda m: 0 if m.name in ('grip', 'checker', 'woodcheck', 'glass') else 1)
    sc.cycles.samples = 12; bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT'); nrm = px()
    sc.cycles.samples = 40; sc.world = sc.world or bpy.data.worlds.new('w'); bpy.ops.object.bake(type='AO'); ao = px()
    for m, n in zip(tg, nodes): m.node_tree.nodes.remove(n)
    sc.render.bake.use_selected_to_active = False
    def save(a, kind, color):
        i = bpy.data.images.new(kind, size, size, alpha=kind == 'Mask'); i.colorspace_settings.name = 'sRGB' if color else 'Non-Color'
        if color: c = np.clip(a[..., :3], 0, 1); a = a.copy(); a[..., :3] = np.where(c <= .0031308, c*12.92, 1.055*np.power(c, 1/2.4)-.055)
        if kind != 'Mask': a = a.copy(); a[..., 3] = 1
        i.alpha_mode = 'CHANNEL_PACKED'; i.pixels.foreach_set(a.astype(np.float32).ravel()); i.filepath_raw = os.path.join(out, f'{name}_{kind}.png'); i.file_format = 'PNG'; i.save(); return i
    mask = np.stack([metal[..., 0], ao[..., 0], det[..., 0], 1-rough[..., 0]], -1); return save(col, 'BaseColor', True), save(nrm, 'Normal', False), save(mask, 'Mask', False)
def baked(name, imgs):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; L = t.links; tx = []
    for i in imgs: n = t.nodes.new('ShaderNodeTexImage'); n.image = i; tx.append(n)
    s = t.nodes.new('ShaderNodeSeparateColor'); L.new(tx[2].outputs[0], s.inputs[0]); inv = t.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; L.new(tx[2].outputs[1], inv.inputs[1])
    nm = t.nodes.new('ShaderNodeNormalMap'); L.new(tx[1].outputs[0], nm.inputs[1]); L.new(tx[0].outputs[0], b.inputs['Base Color']); L.new(s.outputs[0], b.inputs['Metallic']); L.new(inv.outputs[0], b.inputs['Roughness']); L.new(nm.outputs[0], b.inputs['Normal']); return m
def unwrap(ob, margin=.0016):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; ob.data.uv_layers.new(name='UVMap') if not ob.data.uv_layers else None
    if 'src' in ob.data.uv_layers: u = ob.data.uv_layers.get('UVMap') or ob.data.uv_layers.new(name='UVMap'); u.active = u.active_render = True      # the pictures of the licensed model stay on their own map until the bake
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=margin, area_weight=.3, correct_aspect=False); bpy.ops.object.mode_set(mode='OBJECT')
def triangulate(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
def triangulate_kept(o):
    """Triangles with the shading of the source."""
    m = o.modifiers.new('t', 'TRIANGULATE'); m.keep_custom_normals = True; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='t')
def tris(o): return sum(len(p.vertices)-2 for p in o.data.polygons)
REST, PIV, PALM = {}, {}, {}      # PALM: where the support hand meets the magazine
def gloves(folder):
    """Rest mesh of both gloves in metres. The left one mirrors the right one, so one 2048 atlas serves both."""
    kit.Q = 0      # one glove mesh for every weapon: they share one texture
    for side in 'RL': REST[side] = rest_hand(side)
    low, high = glove.make(REST['R'], kit.S); have = os.path.join(folder, 'LK_Hands_Mask.png'); triangulate(low); unwrap(low, .003)
    if os.path.exists(have):
        ims = [bpy.data.images.load(os.path.join(folder, f'LK_Hands_{k}.png')) for k in ('BaseColor', 'Normal', 'Mask')]; ims[2].alpha_mode = 'CHANNEL_PACKED'
        for i in ims[1:]: i.colorspace_settings.name = 'Non-Color'
    else: os.makedirs(folder, exist_ok=True); ims = bake(low, folder, 'LK_Hands', 2048, high)
    bpy.data.objects.remove(high); low.data.materials.clear(); low.data.materials.append(baked('LK_Hands', ims))
    for p in low.data.polygons: p.material_index = 0
    for n in ('q', 'own'): low.data.attributes.remove(low.data.attributes[n])
    g = hands.join([low, glove.mirrored(low)], 'LK_Hands'); g.data.transform(Matrix.Scale(.001/kit.S, 4)); return g
def one(code, out, shots):
    t0 = time.time(); w = CAT[code]; wid = w['id']; d = os.path.join(out, wid); os.makedirs(d, exist_ok=True); obs, lo, hi = build.gun(code); sc = bpy.context.scene; build.gpu(sc, 16); sc.render.fps = FPS
    M = space(w['hold']['trigger']); r, l, bvh = grasp(w['hold'], obs); deep = [round(hands.depth(x, bvh), 1) for x in (r, l)]; moving = w['moving']
    to = M @ Matrix.Scale(1/kit.S, 4); centre = lambda g, top=False: (lambda v: Vector((0, sum(p.y for p in v)/len(v), max(p.z for p in v) if top else sum(p.z for p in v)/len(v))))([to @ q.co for o in kit.parts.get(g, []) for q in o.data.vertices] or [Vector()])
    PIV.clear(); PIV.update(mag=centre('Mag', True), slide=centre(moving.get('slide', '')), trigger=centre('Trigger', True), cylinder=centre('Cylinder'), hammer=centre('Hammer')); PIV['hammer'].z -= .02
    if 'mag' in moving:
        v = [M @ (q.co/kit.S) for o in kit.parts['Mag'] for q in o.data.vertices]; z = min(p.z for p in v); v = [p for p in v if p.z < z+.05]; c = sum(v, Vector())/len(v); n = (M.to_3x3() @ l.N).normalized(); PALM.update(mag=c+n*(min(p.dot(n) for p in v)-c.dot(n)-.003), hand=M @ (l.o-l.F*32+l.N*14))
    back = {v: k for k, v in moving.items()}; back['Trigger'] = 'trigger'; all_obs = []
    for g, lst in kit.parts.items():
        for o in lst: o.vertex_groups.new(name=back.get(g, 'weapon')).add(range(len(o.data.vertices)), 1, 'REPLACE'); all_obs.append(o)
    body = hands.join(all_obs, wid+'_Mesh'); triangulate_kept(body); unwrap(body); imgs = bake(body, d, wid, SIZE); body.data.transform(to)     # baked in the scale the materials are made for
    if 'src' in body.data.uv_layers: body.data.uv_layers.remove(body.data.uv_layers['src'])
    body.data.materials.clear(); mat = baked(wid, imgs); body.data.materials.append(mat)
    for p in body.data.polygons: p.material_index = 0
    g = gloves(os.path.join(out, 'Hands'))
    arm, pose = rig(w, (r, l), M); skins = [body, g]
    for o in skins: o.parent = arm; m = o.modifiers.new('rig', 'ARMATURE'); m.object = arm
    ps = Poser(arm, pose, M); acts, H0 = clips(ps, w, M, moving); arm.animation_data.action = acts[0]; sc.frame_set(0)
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in [arm, *skins]]
    bpy.ops.export_scene.fbx(filepath=os.path.join(d, wid+'.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, use_armature_deform_only=False, mesh_smooth_type='FACE', use_tspace=True, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_use_all_bones=True, bake_anim_simplify_factor=.2, path_mode='STRIP')
    info = {'id': wid, 'publicName': w['publicName'], 'triangles': tris(body), 'hands': tris(g), 'bones': len(arm.data.bones), 'clips': {a.name: a['frames'] for a in acts}, 'overlapMm': deep}
    json.dump(info, open(os.path.join(d, wid+'.json'), 'w', newline='\n'), indent=1)
    if shots: control(code, shots, body, arm, g, acts)
    print('ASSET', json.dumps(info), f'{time.time()-t0:.0f}s', flush=True)
def control(code, out, body, arm, g, acts):
    """Pictures of the finished game asset (baked textures), not of the source model."""
    sc = bpy.context.scene; sc.cycles.samples = 28; sc.render.resolution_x, sc.render.resolution_y = 960, 540
    def lights(k, at, r):
        for o in [o for o in sc.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(o)
        warm, cold = (1, .62, .32), (.62, .80, 1)
        e, c, f = {'neutral': (1, (1, .97, .93), .5), 'warm': (.9, warm, .35), 'cold': (1.1, cold, .6), 'dim': (.14, cold, .07), 'back': (.08, (1, 1, 1), .12)}[k]
        build.area(at+Vector((.5*r, -.9*r, 1.2*r)), at, r*.7, 46*r*r*e, c); build.area(at+Vector((-.9*r, .5*r, .7*r)), at, r*.5, (90 if k == 'back' else 26)*r*r*(1 if k == 'back' else e), c, r); build.world((.6, .63, .68) if k != 'warm' else (.75, .6, .45), f)
    def shot(name): sc.render.filepath = os.path.join(out, f'{code}-{name}.png'); bpy.ops.render.render(write_still=True)
    # first person: the camera is the root of the rig
    arm.animation_data.action = acts[0]; sc.frame_set(0); lights('neutral', Vector((0, -.4, -.1)), 1.2); cd = bpy.data.cameras.new('c'); cd.angle = math.radians(62); cd.clip_start = .01; c = bpy.data.objects.new('c', cd); sc.collection.objects.link(c); c.rotation_euler = (math.pi/2, 0, math.pi); sc.camera = c; shot('fp')
    build.camera(Vector((-.09, -.42, -.18)), (1, -.25, .15), 60, .75, 0, 1); shot('left'); build.camera(Vector((-.09, -.42, -.18)), (-1, -.25, .15), 60, .75, 0, 1); shot('right')
    if VIEWS: return
    arm.data.pose_position = 'REST'; g.hide_render = True; vs = [v.co for v in body.data.vertices]; lo = Vector([min(v[i] for v in vs) for i in range(3)]); hi = Vector([max(v[i] for v in vs) for i in range(3)]); at = (lo+hi)/2; r = (hi-lo).length
    need = max(hi.y-lo.y, (hi.z-lo.z)*16/9)
    for k in ('neutral', 'warm', 'cold', 'dim', 'back'): lights(k, at, r); build.camera(at, (1, -.62, .42), 70, need, 0, 1.0); shot('q-'+k)
    lights('neutral', at, r); build.camera(at, (1, 0, .04), 85, need, 0, 1.08); shot('profile'); build.camera(Vector((0, .02, -.0)), (1, -.35, .3), 85, .16, 0, 1); shot('close')
    arm.data.pose_position = 'POSE'; g.hide_render = False
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--')+1:]
    if a[0] == '--quick': SIZE = 512; a = a[1:]
    if a[0] == '--fp': VIEWS = ('fp', 'left'); a = a[1:]
    for c in a[2:]: one(c, a[0], a[1])
