"""The twelve infected creatures of Shot Zone: blender -b --factory-startup -P beasts.py -- SOURCE_DIR OUT_DIR 01 [02 ...]
SOURCE_DIR holds NN-Motion.blend, the approved models of LostByte; they are only read. For each one this writes a copy for the phone:
SP-NN.fbx (four levels of detail, a skeleton with parents, clips Idle Move Alert Attack Death) and SP-NN_BaseColor/_Normal/_Mask.png.
Hairs, scales, pores and veins of the source become pictures; a part of the hairs stays as thin blades, so the outline keeps its fur.
In the source the head looks along -Y. In the game file forward is +Y, up +Z, the body has the length 1 and its middle is the origin."""
import sys, os, math, time, re
import bpy, numpy as np
from mathutils import Matrix, Vector, Quaternion
# unit: units of the source in one length of the body; mid: the middle of the body in the source (y, z); tris: levels of detail without hairs; hair: blades
S = {
 '01': dict(name='Worm', unit=4.7, mid=(0, .40), tris=(9000, 4200, 1800, 700), line='Ring', size=1024),
 '02': dict(name='Cockroach', unit=3.1, mid=(.15, .52), tris=(24000, 10000, 3600, 1100), body='Core'),
 '03': dict(name='Mosquito', unit=2.6, mid=(.35, 2.32), tris=(17000, 8000, 3200, 1500), hair=(1500, 500, 0, 0), body='Flight'),
 '04': dict(name='Spider', unit=2.9, mid=(.15, 1.02), tris=(20000, 8500, 3200, 1500), hair=(11000, 4200, 1300, 260), body='Thorax'),
 '05': dict(name='Wasp', unit=2.9, mid=(.35, 2.25), tris=(17000, 8000, 3200, 1500), hair=(2600, 800, 0, 0), body='Flight'),
 '06': dict(name='Scorpion', unit=3.7, mid=(.0, .54), tris=(28000, 12000, 4200, 1300), body='Core'),
 '07': dict(name='Centipede', unit=3.9, mid=(.1, .33), tris=(30000, 13000, 6200, 3400), body='Core', line='Tergite'),
 '08': dict(name='Snake', unit=16.6, mid=(0, .36), tris=(26000, 11000, 4200, 1300), line='Spine', size=2048),
 '09': dict(name='Rhinoceros beetle', unit=3.5, mid=(-.1, .72), tris=(24000, 10000, 3600, 1100), hair=(900, 250, 0, 0), body='Thorax'),
 '10': dict(name='Mother spider', unit=3.2, mid=(.1, 1.0), tris=(30000, 13000, 4800, 1500), hair=(9000, 3200, 900, 0), body='Thorax', size=2048),
 '11': dict(name='Moth', unit=2.9, mid=(.35, 2.25), tris=(20000, 9000, 3400, 1000), hair=(9000, 3400, 1000, 0), body='Flight'),
 '12': dict(name='Parasite', unit=2.8, mid=(0, 1.75), tris=(30000, 13000, 4600, 1500), body='Mantle', size=2048)}
# Models after real animals, with their own clean meshes (LostByte-OS/animation-studio/Spider-Real and Snake-Real).
if os.environ.get('BEAST_REAL'):
    S['08'].update(own=True, straight=True, far=.0042, size=2048); S['04'].update(hair=(30000, 12000, 3600, 500), own=True, size=2048)
DETAIL = {'Virus', 'Striae', 'Capillary', 'Stripes', 'Venation', 'Veins', 'Cords', 'Scutes', 'Shields', 'Nares', 'Rostral'}      # only pictures
CLEAR = {'Film', 'Membrane'}; GLOW = {'Virus', 'Blisters'}; STRIP = .035
def log(*a): print('BEAST', *a, flush=True)
def smooth(t): t = min(1, max(0, t)); return t*t*(3-2*t)
def R(p, axis, a): p = Vector(p); return Matrix.Translation(p) @ Matrix.Rotation(a, 4, Vector(axis)) @ Matrix.Translation(-p)
def frame(t, up):
    """The turn whose columns are side, along, up."""
    t = t.normalized(); s = t.cross(up).normalized(); return Matrix((s, t, s.cross(t))).transposed().to_4x4()
# ---------- reading ----------
class Piece:
    def __init__(s, o, index):
        m = o.data; m.calc_loop_triangles(); n = len(m.vertices); s.name = o.name.split('.')[0]; s.co = np.empty(n*3, 'f'); m.vertices.foreach_get('co', s.co); s.co = s.co.reshape(-1, 3).astype('d')
        s.tri = np.empty(len(m.loop_triangles)*3, 'i'); m.loop_triangles.foreach_get('vertices', s.tri); s.tri = s.tri.reshape(-1, 3)
        s.col = np.empty(n*4, 'f'); m.color_attributes['Pigment'].data.foreach_get('color', s.col); s.col = s.col.reshape(-1, 4)[:, :3]
        s.b = np.zeros((n, 2), 'i'); s.w = np.zeros((n, 2)); names = [index.get(g.name, 0) for g in o.vertex_groups]
        for i, v in enumerate(m.vertices):
            for k, g in enumerate(list(v.groups)[:2]): s.b[i, k] = names[g.group]; s.w[i, k] = g.weight
        s.w[s.w.sum(1) == 0, 0] = 1; s.w /= s.w.sum(1, keepdims=True); b = o.active_material.node_tree.nodes['Principled BSDF']; s.rough = b.inputs['Roughness'].default_value; s.alpha = b.inputs['Alpha'].default_value
        # Glow, alpha and roughness of every point, when the source has them.
        s.surf = None; q = m.color_attributes.get('Surface')
        if q: s.surf = np.empty(n*4, 'f'); q.data.foreach_get('color', s.surf); s.surf = s.surf.reshape(-1, 4)
        # Every part was added in one go: its vertices follow each other.
        reach = np.arange(n); np.maximum.at(reach, s.tri.min(1), s.tri.max(1)); top = np.maximum.accumulate(reach); ends = np.flatnonzero(top == np.arange(n)); s.isle = np.searchsorted(ends, np.arange(n))
    def cut(s, keep):
        """The same piece with only these islands."""
        q = object.__new__(Piece); q.__dict__.update(s.__dict__); v = keep[s.isle]; new = np.cumsum(v)-1; t = s.tri[v[s.tri[:, 0]]]
        q.surf = None if s.surf is None else s.surf[v]; q.co, q.col, q.b, q.w, q.isle, q.tri = s.co[v], s.col[v], s.b[v], s.w[v], s.isle[v], new[t]; return q
    def span(s):
        n = s.isle.max()+1; lo = np.full((n, 3), 1e9); hi = -lo; np.minimum.at(lo, s.isle, s.co); np.maximum.at(hi, s.isle, s.co); return np.linalg.norm(hi-lo, axis=1)
def bend(p, mats):
    M = np.array([np.array(m) for m in mats]); h = np.c_[p.co, np.ones(len(p.co))]; return sum(np.einsum('nij,nj->ni', M[p.b[:, k]], h)[:, :3]*p.w[:, k:k+1] for k in (0, 1))
def solid(name, pieces, names, extra=True):
    pieces = [p for p in pieces if len(p.tri)]; at = np.cumsum([0]+[len(p.co) for p in pieces]); m = bpy.data.meshes.new(name); co = np.concatenate([p.co for p in pieces]); tri = np.concatenate([p.tri+a for p, a in zip(pieces, at)])
    m.vertices.add(len(co)); m.vertices.foreach_set('co', co.astype('f').ravel()); m.loops.add(tri.size); m.loops.foreach_set('vertex_index', tri.ravel()); m.polygons.add(len(tri)); m.polygons.foreach_set('loop_start', np.arange(len(tri), dtype='i')*3); m.polygons.foreach_set('loop_total', np.full(len(tri), 3, 'i')); m.update(calc_edges=True); m.shade_smooth()
    o = bpy.data.objects.new(name, m); bpy.context.scene.collection.objects.link(o)
    if extra:
        a = m.color_attributes.new('Paint', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.c_[np.concatenate([p.col for p in pieces]), np.ones(len(co))].astype('f').ravel())
        a = m.color_attributes.new('Data', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.concatenate([p.surf if getattr(p, 'surf', None) is not None else np.tile([1. if p.name in GLOW else .0 if p.name != 'Brood' else .55, p.alpha, p.rough, 1], (len(p.co), 1)) for p in pieces]).astype('f').ravel())
    if names:
        b, w = np.concatenate([p.b for p in pieces]), np.concatenate([p.w for p in pieces])
        for i, n in enumerate(names):
            for k in (0, 1):
                ix = np.flatnonzero((b[:, k] == i) & (w[:, k] > .004))
                if len(ix):
                    g = o.vertex_groups.get(n) or o.vertex_groups.new(name=n); ws = np.round(w[ix, k], 2)
                    for q in np.unique(ws): g.add(ix[ws == q].tolist(), float(q), 'ADD')
    return o
def only(*obs):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in obs]; bpy.context.view_layer.objects.active = obs[-1]
def count(o): return sum(len(p.vertices)-2 for p in o.data.polygons)
def fewer(o, want):
    n = count(o)
    if n <= want: return
    only(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = want/n; d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
# ---------- the skeleton ----------
def parent(n, names, sp):
    m = re.match(r'(Tibia|Shank)(.*)', n)
    if m: return ('Femur' if m[1] == 'Tibia' else 'Leg')+m[2]
    if n.endswith('.Lower'): return n[:-5]+'Upper'
    if n == 'Telson': return 'Tail.5'
    if n.startswith('Pincer'): return 'Pedipalp'+n[6:]
    m = re.match(r'(Tail\.|Antenna-?1\.|Feeler-?1\.|Tendril\d+\.|Gaster)(\d+)$', n)
    if m and m[1]+str(int(m[2])-1) in names: return m[1]+str(int(m[2])-1)
    if n.startswith('Gaster'): return 'Abdomen'
    if sp == '07':
        m = re.match(r'Femur-?1\.(\d+)$', n)
        if m: return 'Tergite.%02d' % int(m[1])
    if sp == '08' and n in ('Mandible', 'Tongue', 'Fangs'): return 'Spine.40'
    if sp == '09' and n.startswith('Fangs'): return 'Horn'
    b = S[sp].get('body'); return None if n == b or re.match(r'(Ring|Spine|Tergite)\.', n) else b
def clean(n): return n.replace('-1', 'L').replace('.', '_')
def straight(sp, names, heads):
    """Worm, centipede and snake lie bent in the source. Their rest pose in the game is a straight line, so the game can lead them along any way."""
    T = [Matrix.Identity(4) for _ in names]; line = [i for i, n in enumerate(names) if n.startswith(S[sp]['line'])]
    if sp == '07': line = [names.index('Core')]+line
    if sp == '08': line = line[::-1]
    p = [heads[i] for i in line]; h = S[sp]['mid'][1]; at = [0]
    for a, b in zip(p, p[1:]): at.append(at[-1]+(b-a).length)
    for k, i in enumerate(line):
        t = p[min(k+1, len(p)-1)]-p[max(k-1, 0)]; up = Vector((0, 0, 1)); t.normalize(); z = p[k].z if sp == '07' else h
        T[i] = Matrix.Translation((0, at[k]-at[-1]/2, z)) @ frame(Vector((0, 1, 0)), up) @ frame(t, up).inverted() @ Matrix.Translation(-p[k])
    for i, n in enumerate(names):
        q = parent(n, names, sp)
        while q and names.index(q) not in line: q = parent(q, names, sp)
        if q and i not in line: T[i] = T[names.index(q)]
    return T, [names[i] for i in line], at[-1]
# ---------- motion ----------
def reach(p, k, e, hip, tip):
    """Two bones from the hip to the tip, bent as they were."""
    a, d = (k-p).length, (e-k).length; ray = tip-hip; dist = min(ray.length, a+d-1e-4); ray.normalize(); pole = k-p+Vector((0, 0, .1)); pole = (pole-ray*pole.dot(ray)).normalized(); x = (a*a-d*d+dist*dist)/(2*dist); j = hip+ray*x+pole*math.sqrt(max(0, a*a-x*x)); end = hip+ray*dist
    go = lambda u, v, q, r: Matrix.Translation(q) @ (v-u).rotation_difference(r-q).to_matrix().to_4x4() @ Matrix.Translation(-u); return go(p, k, hip, j), go(k, e, j, end)
def clips(sp, names, heads, tails, frames, cutat, fps):
    """name -> list of frames, each a list of matrices in the space of the source."""
    step = 2 if fps == 60 else 1; move = frames[:cutat][::step]; attack = frames[cutat:][::step]; out = {'Move': move, 'Attack': attack}; body = S[sp].get('body'); I = Matrix.Identity(4); ix = {n: i for i, n in enumerate(names)}
    legs = [(ix[n], ix[q]) for n in names for q in [n.replace('Femur', 'Tibia').replace('Leg-', 'Shank-').replace('Leg1.', 'Shank1.').replace('.Upper', '.Lower')] if q != n and q in ix and not n.startswith('Palp')]
    front = {a for a, _ in legs if re.search(r'(1\.0|Leg1\.[LR]\.Upper)$', names[a])}; floor = sp in ('02', '04', '06', '09', '10', '07')
    def free(f):
        """Feelers, jaws and the like as they are in this frame of the walk, seen from their own body."""
        v = [I]*len(names)
        for i, n in enumerate(names):
            q = parent(n, names, sp)
            if q is None or n.startswith('Wing') or n.startswith('Tegmen'): continue
            if any(i in l for l in legs) or not floor and n in ('Brood sac',): continue
            v[i] = v[ix[q]] @ (move[f][ix[q]].inverted() @ move[f][i])
        return v
    def under(v, core):
        for i, n in enumerate(names):
            q = n
            while q and q != body: q = parent(q, names, sp)
            if q and not any(i in l for l in legs): v[i] = core @ v[i]
        return v
    n = 45; c = heads[ix[body]] if body else Vector((0, 0, 0))
    idle, alert, death = [], [], []
    for f in range(n+1):
        t = f/n; w = 2*math.pi*t; v = free(round(t*(len(move)-1)))
        if sp != '07': v = under(v, Matrix.Translation((0, 0, .022*math.sin(w))) @ R(c, (1, 0, 0), .012*math.sin(w)))
        for a, b in legs:
            if sp == '07': v[a] = v[b] = v[ix[parent(names[a], names, sp)]]
            else: v[a], v[b] = reach(heads[a], heads[b], tails[b], v[ix[body]] @ heads[a], tails[b])
        idle.append(v)
    for f in range(31):
        t = f/30; w = 2*math.pi*t; v = free(round(t*(len(move)-1)))
        if sp != '07': v = under(v, Matrix.Translation((0, .10, .05+.015*math.sin(2*w))) @ R(c, (1, 0, 0), {'09': .16, '02': -.10}.get(sp, -.20)+.02*math.sin(w)))
        for i, m in enumerate(names):
            s = -1 if '-1' in m else 1
            if m.startswith('Pedipalp'): v[i] = v[i] @ R(heads[i], (0, 0, 1), s*(.16+.05*math.sin(w))) @ R(heads[i], (1, 0, 0), -.22)
            if m.startswith('Pincer'): v[i] = v[ix[parent(m, names, sp)]] @ R(heads[i], (0, 0, 1), s*(.38+.10*math.sin(2*w)))
            if m.startswith('Horn'): v[i] = v[i] @ R(heads[i], (1, 0, 0), .20)
        for a, b in legs:
            if sp == '07': v[a] = v[b] = v[ix[parent(names[a], names, sp)]]; continue
            e = tails[b].copy()
            if a in front and sp in ('04', '10', '02'): e += Vector((0, -.18, (.95 if sp != '02' else .16)+.10*math.sin(w+heads[a].x)))
            v[a], v[b] = reach(heads[a], heads[b], tails[b], v[ix[body]] @ heads[a], e)
        alert.append(v)
    for f in range(19):
        # The legs close over the belly, tails and feelers curl.
        k = smooth(f/18); v = [I]*len(names)
        for i, m in enumerate(names):
            q = parent(m, names, sp); v[i] = v[ix[q]] if q else I; pair = next((l for l in legs if i in l), None); s = -1 if heads[i].x < 0 else 1
            if pair:
                a, b = pair; axis = (heads[b]-heads[a]).cross(tails[b]-heads[b]); axis = axis.normalized() if axis.length > 1e-4 else Vector((0, s, 0)); v[i] = v[i] @ R(heads[i], axis, k*(.55 if i == a else 1.15))
            elif m.startswith('Tendril'): d = Vector((heads[i].x-c.x, heads[i].y-c.y, 0)).normalized(); v[i] = v[i] @ R(heads[i], Vector((0, 0, 1)).cross(d), k*.24)
            elif m.startswith(('Tail', 'Telson')): v[i] = v[i] @ R(heads[i], (1, 0, 0), k*.22)
            elif m.startswith(('Antenna', 'Feeler')): v[i] = v[i] @ R(heads[i], (1, 0, 0), k*.25)
            elif m.startswith('Pedipalp'): v[i] = v[i] @ R(heads[i], (0, 0, 1), -s*k*.5)
        death.append(v)
    if body: out.update(Idle=idle, Alert=alert, Death=death)
    else: out['Idle'] = [free(round(f/n*(len(move)-1))) for f in range(n+1)]
    return out
def stride(sp, names, tails, move):
    """Lengths of the body that the ground goes back in one round of the legs, so the feet do not slide."""
    out = []
    for i, n in enumerate(names):
        if not (n.startswith('Tibia') or n.endswith('.Lower') and n.startswith('Leg')): continue
        q = np.array([(m[i] @ tails[i])[:] for m in move]); low = q[:, 2] < q[:, 2].min()+.3*np.ptp(q[:, 2]); v = np.diff(q[:, 1]); ok = low[1:] & low[:-1]
        if ok.sum(): out.append(np.median(v[ok])*(len(move)-1)/S[sp]['unit'])
    return round(float(np.median(out)), 3) if out else 0
def rig(sp, names, heads, T, K, moves):
    arm = bpy.data.armatures.new('Skeleton'); ob = bpy.data.objects.new('Skeleton', arm); bpy.context.scene.collection.objects.link(ob); only(ob); bpy.ops.object.mode_set(mode='EDIT'); rest = []
    for i, n in enumerate(names):
        b = arm.edit_bones.new(clean(n)); b.head = K @ (T[i] @ heads[i]); b.tail = b.head+Vector((0, .05, 0)); b.align_roll(Vector((0, 0, 1)))
    for n in names:
        q = parent(n, names, sp)
        if q: arm.edit_bones[clean(n)].parent = arm.edit_bones[clean(q)]
    bpy.ops.object.mode_set(mode='OBJECT'); rest = [arm.bones[clean(n)].matrix_local.copy() for n in names]; back = [t.inverted() for t in T]; Ki = K.inverted(); ob.animation_data_create()
    up = [names.index(q) if q else -1 for q in (parent(n, names, sp) for n in names)]
    for clip, frames in moves.items():
        act = bpy.data.actions.new(clip); act.use_fake_user = True; ob.animation_data.action = act; loc = np.zeros((len(frames), len(names), 3)); rot = np.zeros((len(frames), len(names), 4)); prev = [None]*len(names)
        for f, mats in enumerate(frames):
            world = [K @ m @ b @ Ki @ r for m, b, r in zip(mats, back, rest)]
            for i in range(len(names)):
                if names[i].startswith(('Wing', 'Tegmen')) and clip != 'Attack' or names[i].startswith('Wing'): l = Matrix.Identity(4)
                elif up[i] < 0: l = rest[i].inverted() @ world[i]
                else: j = up[i]; l = (rest[j].inverted() @ rest[i]).inverted() @ world[j].inverted() @ world[i]
                p, q, _ = l.decompose()
                if prev[i]: q.make_compatible(prev[i])
                prev[i] = q; loc[f, i] = p; rot[f, i] = q
        for i, n in enumerate(names):
            for path, data, m in (('location', loc, 3), ('rotation_quaternion', rot, 4)):
                if np.ptp(data[:, i], axis=0).max() < 1e-5 and len(frames) > 2 and np.abs(data[0, i]-([1, 0, 0, 0] if m == 4 else [0, 0, 0])).max() < 1e-5: sel = [0, len(frames)-1]
                else: sel = range(len(frames))
                for k in range(m):
                    c = act.fcurves.new(f'pose.bones["{clean(n)}"].{path}', index=k); c.keyframe_points.add(len(sel)); c.keyframe_points.foreach_set('co', np.array([[f+1, data[f, i, k]] for f in sel]).ravel()); [setattr(q, 'interpolation', 'LINEAR') for q in c.keyframe_points]
    return ob
# ---------- pictures ----------
def bake(sp, low, high, size, out):
    far = S[sp].get('far', .030)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'CUDA'; pr.get_devices(); sc.cycles.device = 'GPU' if any(d.type == 'CUDA' for d in pr.devices) else 'CPU'
    for d in pr.devices: d.use = d.type == 'CUDA'
    m = bpy.data.materials.new('source'); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); at = t.nodes.new('ShaderNodeAttribute'); em = t.nodes.new('ShaderNodeEmission'); ou = t.nodes.new('ShaderNodeOutputMaterial'); t.links.new(at.outputs['Color'], em.inputs[0]); t.links.new(em.outputs[0], ou.inputs[0])
    for h in high:
        if h: h.data.materials.append(m)
    images = {}; lm = bpy.data.materials.new('low'); lm.use_nodes = True; node = lm.node_tree.nodes.new('ShaderNodeTexImage'); lm.node_tree.nodes.active = node
    for l in low:
        if l: l.data.materials.clear(); l.data.materials.append(lm)
    b = sc.render.bake; b.use_selected_to_active = True; b.margin = 10; b.normal_space = 'TANGENT'
    for name, kind, samples in (('Paint', 'EMIT', 6), ('Data', 'EMIT', 4), ('Normal', 'NORMAL', 4), ('Shade', 'AO', 24)):
        i = images[name] = bpy.data.images.new(name, size, size, float_buffer=True); i.colorspace_settings.name = 'Non-Color'; node.image = i; at.attribute_name = name if kind == 'EMIT' else 'Paint'; sc.cycles.samples = samples
        i.generated_color = dict(Paint=(.05, .04, .03, 1), Data=(0, 1, .5, 1), Normal=(.5, .5, 1, 1), Shade=(1, 1, 1, 1))[name]; first = True
        for l, h in zip(low, high):
            if not l: continue
            for o in bpy.context.scene.objects: o.hide_render = o not in (l, h)
            only(h, l); bpy.ops.object.bake(type=kind, use_clear=False, cage_extrusion=far, max_ray_distance=far*2.6, margin=10); first = False
    px = {k: np.array(i.pixels[:], 'f').reshape(size, size, 4) for k, i in images.items()}; return px
def save(path, a, color, alpha):
    h, w = a.shape[:2]; i = bpy.data.images.new('x', w, h, alpha=alpha); i.colorspace_settings.name = 'sRGB' if color else 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; q = np.ones((h, w, 4), 'f'); q[..., :a.shape[2]] = np.clip(a, 0, 1)
    if color: c = q[..., :3]; q[..., :3] = np.where(c <= .0031308, c*12.92, 1.055*np.power(np.maximum(c, 1e-6), 1/2.4)-.055)
    i.pixels.foreach_set(q.ravel()); i.filepath_raw = path; i.file_format = 'PNG'; i.save()
SW = 32      # colours of the hairs in the strip below the picture
def one(sp, src, out):
    t0 = time.time(); k = S[sp]; bpy.ops.wm.open_mainfile(filepath=os.path.join(src, f'{sp}-Motion.blend')); sc = bpy.context.scene; old = bpy.data.objects['Motion']; names = [b.name for b in old.data.bones]; index = {n: i for i, n in enumerate(names)}
    heads = [b.head_local.copy() for b in old.data.bones]; tails = [b.tail_local.copy() for b in old.data.bones]; rest = [b.matrix_local.inverted() for b in old.data.bones]
    pieces = [Piece(o, index) for o in bpy.data.objects if o.type == 'MESH' and o.name != 'Studio']; frames = []; cutat = [m.frame for m in sc.timeline_markers if m.name == 'Attack'][0]-1; fps = sc.render.fps
    for f in range(sc.frame_start, sc.frame_end+1): sc.frame_set(f); frames.append([old.pose.bones[n].matrix @ r for n, r in zip(names, rest)])
    T, line, length = straight(sp, names, heads) if k.get('line') else ([Matrix.Identity(4)]*len(names), None, 0)
    moves = clips(sp, names, heads, tails, frames, cutat, fps)
    # Only now everything goes to the frame of the game.
    y, z = k['mid']; K = Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Scale(1/k['unit'], 4) @ Matrix.Translation((0, -y, -z)); KT = [K @ t for t in T]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.fps = 30
    KN = np.array(K); hair = None
    # A source that was built straight needs no straightening.
    if k.get('straight'): KT = [K]*len(names)
    for p in pieces: p.co = bend(p, KT)
    # Feelers as thin as a hair vanish between the pixels of a phone: a little thicker they stay.
    for p in pieces:
        if p.name in ('Feeler', 'Palp') and sp in ('03', '05', '11'):
            f = p.co[p.tri]; g = np.cross(f[:, 1]-f[:, 0], f[:, 2]-f[:, 0]); v = np.zeros_like(p.co); [np.add.at(v, p.tri[:, i], g) for i in range(3)]; v /= np.linalg.norm(v, axis=1, keepdims=True)+1e-12; c = np.sign((v*(p.co-p.co.mean(0))).sum())
            p.co = p.co+v*.0035
    solids, clears, bases, films = [], [], [], []
    for p in pieces:
        span = p.span()*k['unit']; film = sp in ('10', '12') and p.name in ('Virus', 'Ribs') or sp in ('03', '05') and p.name == 'Venation'
        if p.name == 'Setae': hair = p
        if p.name in CLEAR: clears.append(p); films.append(p); continue
        (clears if film else solids).append(p)
        if film or p.name in DETAIL or p.name == 'Setae': continue
        keep = span > (.10 if p.name not in ('Spurs', 'Teeth', 'Claw', 'Tarsus') else .05)
        if keep.any(): bases.append(p.cut(keep))
    if sp == '08': bases = [p for p in bases if p.name not in ('Orbit',)]
    # A source that brings its own clean meshes and its own layout of the picture.
    own = np.load(os.path.join(src, f'{sp}-Motion-low.npz')) if k.get('own') else None; ready = []
    def made(level):
        p = object.__new__(Piece); p.co, p.tri, p.b, p.w = (own[q+str(level)] for q in ('co', 'tri', 'b', 'w')); p.co = p.co.astype('f'); p.tri = p.tri.astype('i'); p.co = bend(p, KT); return p
    # Parts that touch each other, like the jaws of a shut mouth, stand apart while the pictures are made.
    apart = own is not None and 'g0' in own.files
    if apart:
        for p in pieces: p.home = p.co; p.co = p.co+np.c_[p.surf[:, 3]*.25, np.zeros((len(p.co), 2))].astype('f')
    if own is not None: bases = [made(0)]
    N = [clean(n) for n in names]; high = solid('High', solids, None); highc = solid('HighC', clears, None) if clears else None
    body = solid('Body', bases, N, False); film = solid('Film', films, N, False) if films else None; full = count(high)+(count(highc) if highc else 0); raw = count(body); own is None and fewer(body, k['tris'][0])
    if film: fewer(film, 2600 if sp in ('03', '05') else 1500)
    both = [o for o in (film, body) if o]; only(*both)
    def lay(o, level): o.data.uv_layers.new(name='UVMap').data.foreach_set('uv', own[f'uv{level}'].astype('f').ravel())
    if own is not None: lay(body, 0)
    else: bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=.0022, area_weight=.2, scale_to_bounds=False); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.0022, rotate=True); bpy.ops.object.mode_set(mode='OBJECT')
    for o in both:
        uv = o.data.uv_layers[0]; uv.name = 'UVMap'; a = np.empty(len(uv.data)*2, 'f'); uv.data.foreach_get('uv', a); a = a.reshape(-1, 2); a[:, 1] = STRIP+a[:, 1]*(1-STRIP); a = np.clip(a, 0, 1); uv.data.foreach_set('uv', a.ravel())
    def move(s):
        c = np.empty(len(body.data.vertices)*3, 'f'); body.data.vertices.foreach_get('co', c); c[::3] += s*.25*own['g0']; body.data.vertices.foreach_set('co', c); body.data.update()
    if apart: move(1)
    size = k.get('size', 1024); px = bake(sp, (body, film), (high, highc), size, out)
    if apart: move(-1)
    base = px['Paint'][..., :3]; data = px['Data']; shade = px['Shade'][..., 0]; nor = px['Normal'][..., :3]
    # Hairs: swatches of their colours, dark at the root.
    rows = int(size*STRIP); r = np.random.default_rng(5)
    if hair is not None:
        c = hair.col[::7]; order = np.argsort(c.sum(1)); q = c[order[np.linspace(0, len(order)-1, SW).astype(int)]]
        for i in range(SW):
            x0, x1 = i*size//SW, (i+1)*size//SW
            for y_ in range(rows): g = y_/rows; base[y_, x0:x1] = q[i]*(.45+.75*g); data[y_, x0:x1, :3] = (0, 1, .62 if own is None else .80); shade[y_, x0:x1] = .55+.45*g; nor[y_, x0:x1] = (.5, .5, 1)
    mask = np.stack([np.zeros_like(shade), np.clip(shade*1.05, 0, 1), data[..., 0], 1-data[..., 2]], -1); code = f'SP-{sp}'
    save(os.path.join(out, code+'_BaseColor.png'), np.dstack([base, data[..., 1]]), True, True); save(os.path.join(out, code+'_Normal.png'), nor, False, False); save(os.path.join(out, code+'_Mask.png'), mask, False, True)
    # Levels of detail with their blades.
    levels = [body]
    if own is not None:
        for i in (1, 2, 3): c = solid(f'Body{i}', [made(i)], N, False); lay(c, i); c.data.materials.append(body.data.materials[0]); levels.append(c)
    for i, want in enumerate(k['tris'][1:] if own is None else (), 1):
        c = body.copy(); c.data = body.data.copy(); sc.collection.objects.link(c); c.name = c.data.name = f'Body{i}'; fewer(c, want); levels.append(c)
    if hair is not None:
        v = hair.co.reshape(-1, 7, 3); root = v[:, :3].mean(1); tip = v[:, 6]; ln = np.linalg.norm(tip-root, axis=1); lum = hair.col[::7].sum(1); rank = np.searchsorted(np.sort(lum), lum)/len(lum); b0 = hair.b[::7, 0]; tot = len(root)
        from mathutils.kdtree import KDTree
        me = body.data; kd = KDTree(len(me.vertices)); [kd.insert(q.co, i) for i, q in enumerate(me.vertices)]; kd.balance(); score = r.random(tot)**(1/np.maximum(ln, 1e-6)**(1.2 if own is None else .6)); pick = np.argsort(-score)
        for o, n in zip(levels, k['hair']):
            if n == 0: continue
            s = pick[:n]; n = len(s); d = tip[s]-root[s]; axis = np.cross(d, r.normal(size=(len(s), 3))); axis /= np.linalg.norm(axis, axis=1, keepdims=True); wide = np.minimum(.0085, .0016*math.sqrt(tot/n))*(1 if sp != '11' else .8)
            if own is not None: wide = (np.clip(ln[s]*.055, .0009, .0020)*(k['hair'][0]/n)**.4)[:, None]
            a, b_, c = root[s]-d*.10-axis*wide/2, root[s]-d*.10+axis*wide/2, tip[s]+d*.06
            co = np.stack([a, b_, c], 1).reshape(-1, 3); p = object.__new__(Piece); p.co = co; p.tri = np.arange(len(co)).reshape(-1, 3); p.b = np.c_[np.repeat(b0[s], 3), np.zeros(len(co), 'i')]; p.w = np.tile([1., 0.], (len(co), 1)); h = solid('h', [p], N, False)
            u = h.data.uv_layers.new(name='UVMap'); x = (np.minimum(SW-1, (rank[s]*SW).astype(int))+.5)/SW; e = STRIP/rows; u.data.foreach_set('uv', np.stack([np.stack([x-.004, np.full(n, 1.5*e)], 1), np.stack([x+.004, np.full(n, 1.5*e)], 1), np.stack([x, np.full(n, STRIP-3*e)], 1)], 1).astype('f').ravel()); h.data.materials.append(o.data.materials[0])
            nn = np.array([me.vertices[kd.find(q)[1]].normal for q in root[s]]); dn = d/np.linalg.norm(d, axis=1, keepdims=True); nn = nn*.8+dn*.35; nn /= np.linalg.norm(nn, axis=1, keepdims=True)
            # Joined with the normals of the skin below: fur is lit as one soft surface.
            m = o.data; m.calc_loop_triangles(); cn = np.empty(len(m.loops)*3, 'f'); m.corner_normals.foreach_get('vector', cn); only(h, o); bpy.ops.object.join(); m = o.data; m.normals_split_custom_set(np.concatenate([cn.reshape(-1, 3), np.repeat(nn, 3, 0)]).tolist())
    for o in (high, highc):
        if o: bpy.data.objects.remove(o)
    arm = rig(sp, names, heads, T, K, moves); every = levels+([film] if film else [])
    for o in every:
        for a in list(o.data.color_attributes): o.data.color_attributes.remove(a)
        o.hide_render = False; o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm; only(o); bpy.ops.object.vertex_group_limit_total(limit=2); bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    arm.animation_data.action = bpy.data.actions['Idle']; sc.frame_start = 1; only(*every, arm)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, code+'.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, mesh_smooth_type='OFF', use_tspace=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.15, path_mode='STRIP')
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, code+'.blend'), compress=True)
    lo, hi = np.min([np.array(o.bound_box).min(0) for o in levels[:1]], 0), np.max([np.array(o.bound_box).max(0) for o in levels[:1]], 0)
    log(sp, k['name'], 'source', full, 'kept', raw, 'levels', [count(o) for o in levels], 'film', count(film) if film else 0, 'bones', len(names), 'line', round(length/k['unit'], 3), 'box', lo.round(3).tolist(), hi.round(3).tolist(), 'stride', stride(sp, names, tails, moves['Move']), 'clips', {n: len(f) for n, f in moves.items()}, f'{time.time()-t0:.0f}s')
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--')+1:]; WORK = os.environ.get('BEAST_WORK', a[1]); os.makedirs(a[1], exist_ok=True); os.makedirs(WORK, exist_ok=True)
    for s in a[2:]: one(s, a[0], a[1])
