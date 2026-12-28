"""Gloved hands: one mesh, one rig and an automatic grasp. Fingers close until the glove touches the surface, so they do not sink into it.
Works in the drawing space of kit.py, in millimetres. A hand frame is F (fingers), N (palm normal), T (thumb side); its origin is between the knuckles."""
import bpy, math, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
FINGERS = {'index': (28.5, 0, (43, 25, 21), 9.2), 'middle': (9.5, 3, (47, 29, 22), 9.4), 'ring': (-9.5, 0, (44, 27, 22), 9.2), 'pinky': (-28, -7, (35, 21, 19), 8.4)}
THUMB = ((-62, 3, 12), (46, 33, 27), 10.5)
GAP = .4
class Hand:
    def __init__(s, side, origin, F, N, elbow):
        s.side = side; s.o = Vector(origin); s.F = Vector(F).normalized(); N = Vector(N); s.N = (N-s.F*N.dot(s.F)).normalized(); s.T = s.F.cross(s.N)*(1 if side == 'R' else -1)
        s.elbow = Vector(elbow).normalized(); s.ang = {f: [0, 0, 0] for f in FINGERS}; s.th = [(.42, .80, .30), (.93, .40, .2), (.93, .40, .12)]     # directions of the thumb bones: F, N, T
    def pt(s, f, n, t): return s.o+s.F*f+s.N*n+s.T*t
    def curl(s, d, a): return Matrix.Rotation(math.radians(a), 3, s.F.cross(s.N)) @ d      # from F towards N
    def chain(s, f):
        """Joint positions of a finger, with its radius."""
        if f == 'thumb':
            b, L, r = THUMB; p = [s.pt(*b)]
            for i in range(3): f_, n_, t_ = s.th[i]; p.append(p[-1]+(s.F*f_+s.N*n_+s.T*t_).normalized()*L[i])
            return p, r
        t, back, L, r = FINGERS[f]; p = [s.pt(back, 0, t)]; a = 0
        for i in range(3): a += s.ang[f][i]; p.append(p[-1]+s.curl(s.F, a)*L[i])
        return p, r
    def wrist(s): return s.pt(-94, 0, 0)
    def solids(s):
        """Capsules (a, b, ra, rb, bone) that describe the whole glove."""
        c = []; w = s.wrist()
        for f, (t, back, L, r) in FINGERS.items():
            c.append((s.pt(-86, 0, t*.62), s.pt(back-4, 0, t), 14, 12, 'hand')); p, r = s.chain(f)
            c += [(p[i], p[i+1], r+.6-i*.5, r-i*.5, f'{f}_{i+1}') for i in range(3)]
        p, r = s.chain('thumb'); c.append((s.pt(-84, 0, 8), p[0], 14, 13, 'hand')); c += [(p[i], p[i+1], r+(2 if i == 0 else .5)-i*.6, r-i*.6, f'thumb_{i+1}') for i in range(3)]
        c.append((w+s.F*14, w+s.elbow*30, 21, 27, 'forearm'))
        return c
RAYS = [Vector(d) for d in ((0, 1, 0), (0, -1, 0), (1, 0, 0), (0, 0, 1), (0, 0, -1))]
def dist(p, bvh, caps):
    """Signed distance to the weapon and to the other hand: negative inside."""
    hit = bvh.find_nearest(p); d = hit[3] if hit[0] is not None else 1e9
    if d < 45:
        for q in RAYS:     # the first surface seen from inside shows its back
            h = bvh.ray_cast(p, q)
            if h[0] is not None and h[1].dot(q) > .05: d = -d; break
    for a, b, ra, rb, _ in caps:
        k = max(0, min(1, (p-a).dot(b-a)/max(1e-6, (b-a).length_squared))); d = min(d, (p-a.lerp(b, k)).length-(ra+(rb-ra)*k))
    return d
def seat(h, bvh, caps, limit=60):
    """Moves the palm along its normal until it rests on the surface."""
    pts = [(a.lerp(b, k/5)-h.o, ra+(rb-ra)*k/5+GAP) for a, b, ra, rb, bone in h.solids() if bone == 'hand' for k in range(6)]; start = h.o.copy()
    for i in range(limit):
        o = start-h.N*(limit-i)
        if any(dist(o+p, bvh, caps) < r for p, r in pts): h.o = start-h.N*(limit-i+1); return
    h.o = start
def cost(p, r, bvh, caps, first):
    """Overlap is forbidden in practice; then the finger should lie on the surface."""
    over = gap = n = 0
    for i in range(first, len(p)-1):
        for k in range(1, 6):
            d = dist(p[i].lerp(p[i+1], k/5), bvh, caps)-(r-i*.5); over += max(0, GAP-d)
            if i > 0: gap += min(25, max(0, d)); n += 1
    return over*8+gap/max(1, n)
def close(h, bvh, caps, skip=()):
    for f in FINGERS:
        best = (1e9, None)
        def tryit(a, b, c):
            nonlocal best
            h.ang[f] = [a, b, c]; p, r = h.chain(f); q = cost(p, r, bvh, caps, 0)-(.035*(a+b+c) if f != 'index' else -.02*(a+b+c))
            if q < best[0]: best = (q, [a, b, c])
        for a in range(-8, 89, 8):
            for b in range(0, 105, 8): tryit(a, b, b*.65)
        a0, b0, c0 = best[1]
        for a in range(-6, 7, 3):
            for b in range(-6, 7, 3):
                for c in (-24, -12, 0, 12): tryit(max(-10, a0+a), max(0, b0+b), min(75, max(0, c0+c)))
        h.ang[f] = best[1]
    best = (1e9, None); U = lambda v: (lambda q: tuple(q))(Vector(v).normalized())
    for f in (-.3, .1, .45, .8, 1.1):
        for n in (-.1, .25, .6, .95):
            for t in (.1, .45, .8):
                d1 = U((f, n, t)); h.th = [d1, d1, d1]; p, r = h.chain('thumb'); base = sum(max(0, GAP+r+2-dist(p[0].lerp(p[1], k/4), bvh, caps)) for k in (2, 3, 4))*8
                if base > best[0]: continue
                for f2 in (.55, 1):
                    for n2 in (-.5, -.15, .2, .55, .9):
                        for t2 in (-.25, .1, .45):
                            d2 = U((f2, n2, t2))
                            if Vector(d1).angle(d2) > 1.0: continue
                            for bend in (0, 30):
                                d3 = Vector(d2); d3 = U((d3.x, d3.y-math.tan(math.radians(bend)), d3.z)); h.th = [d1, d2, d3]; p, r = h.chain('thumb'); q = base+cost(p, r, bvh, caps, 1)+Vector(d1).angle(Vector((.42, .8, .3)))*2.5+Vector(d1).angle(d2)*1.5
                                if q < best[0]: best = (q, list(h.th))
    h.th = best[1]
def depth(h, bvh):
    """The deepest overlap of the glove and the weapon, mm."""
    worst = 0
    for a, b, ra, rb, bone in h.solids():
        if bone == 'forearm': continue
        for k in range(9): p = a.lerp(b, k/8); worst = max(worst, ra+(rb-ra)*k/8-dist(p, bvh, []))
    return worst
def frames(h):
    """Bone name -> (head, tail, z axis)."""
    s = '_'+h.side; w = h.wrist(); o = {'forearm'+s: (w+h.elbow*240, w, h.N), 'hand'+s: (w, h.o, h.N)}
    for f in [*FINGERS, 'thumb']:
        p, _ = h.chain(f)
        for i in range(3): o[f'{f}_{i+1}{s}'] = (p[i], p[i+1], h.N if f != 'thumb' else h.T)
    return o
def glove(h):
    """Mesh in the pose of h, weights by distance to the bones."""
    bm = bmesh.new(); caps = h.solids()
    for a, b, ra, rb, _ in caps:
        d = b-a; m = Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4(); n, k = 18, 5; L = d.length; rings = []
        for i in range(k+1): t = math.pi/2*(1-i/k); rings.append((-ra*math.sin(t), ra*math.cos(t)))
        for i in range(k+1): t = math.pi/2*i/k; rings.append((L+rb*math.sin(t), rb*math.cos(t)))
        vs = [[bm.verts.new(m @ Vector((max(r, .01)*math.cos(2*math.pi*j/n), max(r, .01)*math.sin(2*math.pi*j/n), z))) for j in range(n)] for z, r in rings]
        for q in range(len(vs)-1):
            for j in range(n): bm.faces.new((vs[q][j], vs[q][(j+1) % n], vs[q+1][(j+1) % n], vs[q+1][j]))
        bm.faces.new(vs[0][::-1]); bm.faces.new(vs[-1])
    me = bpy.data.meshes.new('glove'); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('glove', me); bpy.context.scene.collection.objects.link(ob)
    r = ob.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = 1.7; s = ob.modifiers.new('s', 'SMOOTH'); s.factor = .5; s.iterations = 7
    d = ob.modifiers.new('d', 'DECIMATE'); d.ratio = .16
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); ob.modifiers.clear(); ob.data = new; new.shade_smooth()
    for name in ('glove', 'leather', 'fabric'): new.materials.append(bpy.data.materials[name])
    for p in new.polygons:
        q = p.center; back = p.normal.dot(h.N) < -.25; f = (q-h.o).dot(h.F); p.material_index = 2 if f < -88 else 0 if back else 1
    # sleeve, cuff and knuckle guards
    extra = []
    def add(o2, bone): extra.append((o2, bone))
    import kit
    w = h.wrist(); rot = Matrix.Translation(w) @ (h.elbow).to_track_quat('X', 'Z').to_matrix().to_4x4()
    def turned(name, prof, mat):
        o2 = kit.lathe(name, prof, mat, g='_hand', n=36); kit.temp(o2); o2.data.transform(Matrix.Scale(1/kit.S, 4)); o2.data.transform(rot); return o2
    add(turned('sleeve', [(26, 27), (27, 31), (34, 32.5), (90, 36), (150, 41), (200, 45), (238, 47), (240, 44)], 'fabric'), 'forearm'); add(turned('cuff', [(6, 26), (7, 30.5), (10, 31.8), (28, 33), (31, 32), (31.6, 29)], 'leather'), 'forearm')
    basis = Matrix((h.F, h.T, h.N)).transposed().to_4x4()
    for f, (t, back, L, r) in FINGERS.items():
        o2 = kit.box(-9, 9, -7.6, 7.6, -4, 3, 'glove', 2.4, g='_hand'); kit.temp(o2); o2.data.transform(Matrix.Scale(1/kit.S, 4)); o2.data.transform(Matrix.Translation(h.pt(back-5, -11.6, t)) @ basis); add(o2, 'hand')
    s = '_'+h.side; seg = [(a, b, n+s, max(ra, rb)) for a, b, ra, rb, n in caps]
    names = sorted({x[2] for x in seg}); vg = {n: ob.vertex_groups.new(name=n) for n in names}
    for v in new.vertices:
        best = {}
        for a, b, n, r in seg:
            k = max(0, min(1, (v.co-a).dot(b-a)/max(1e-6, (b-a).length_squared))); q = (v.co-a.lerp(b, k)).length/r; best[n] = min(best.get(n, 99), q)
        top = sorted(best.items(), key=lambda x: x[1])[:3]; ws = [(n, 1/max(q, .3)**9) for n, q in top]; tot = sum(x for _, x in ws)
        for n, x in ws:
            if x/tot > .02: vg[n].add([v.index], x/tot, 'REPLACE')
    out = [ob]
    for o2, bone in extra: o2.vertex_groups.new(name=bone+s).add(range(len(o2.data.vertices)), 1, 'REPLACE'); out.append(o2)
    return out
def join(obs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); obs[0].name = name; obs[0].data.name = name; return obs[0]
