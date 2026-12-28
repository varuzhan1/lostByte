"""Fingerless tactical gloves with bare fingers and a camouflage sleeve. The anatomy is the realistic hand of the Blender Studio Human Base Meshes (CC0, hand_cc0.npz); panels, guards, strap and sleeve are made here.
Everything is built for the right hand in the rest pose of the rig, in millimetres; the left hand is its mirror and shares the texture."""
import bpy, os, math, numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import hands
O = np.array([.3, -1, -99.]); AX = np.array([[0, 0, -1.], [0, 1, 0], [1, 0, 0]])      # knuckle point of the source; its F, N, T
JOINT = {'index': ((37.3, -3, -114.6), (45, -.8, -141.6), (51.1, 7.1, -167.1)), 'middle': ((11.5, -4, -116.4), (14.1, -1.5, -149.2), (17.3, 7.8, -180)), 'ring': ((-11.3, -.4, -112.6), (-13.6, 2.4, -146.3), (-12.9, 13.2, -170.1)), 'pinky': ((-34.5, 7.7, -103.3), (-43.8, 10.9, -128.7), (-48.4, 15.9, -145.8)), 'thumb': ((43, 14.7, -55.9), (62.9, 18.7, -68.3), (75.4, 23.4, -90.9))}
SETS = {'index': (19, 16, 3), 'middle': (18, 15, 4), 'ring': (17, 14, 5), 'pinky': (13, 12, 11), 'thumb': (23, 22, 21)}
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'hand_cc0.npz'); CUT = {'index': .86, 'middle': .84, 'ring': .86, 'pinky': .84}      # the glove ends before the middle joint
ss = lambda x: (lambda t: t*t*(3-2*t))(np.clip(x, 0, 1))
nz = lambda v: v/np.maximum(1e-9, np.linalg.norm(v, axis=-1, keepdims=True))
def source():
    d = np.load(SRC); v = d['v'].astype(float)*1000; f = d['f'].astype(int); s = d['s']
    vs = np.zeros(len(v), int)
    for i in range(4): vs[f[:, i]] = s
    near = np.nonzero(np.isin(vs, [x[2] for x in SETS.values()]))[0]
    for i in np.nonzero(vs == 10)[0]: vs[i] = vs[near[np.argmin(np.linalg.norm(v[near]-v[i], axis=1))]]      # the nails belong to the last segments
    return (v-O) @ AX.T, f, vs      # columns: F, N, T
def chains(p, vs):
    """Joints of the source hand in F, N, T."""
    c = {}
    for f, js in JOINT.items():
        w, a, b = [(np.array(j)-O) @ AX.T for j in js]; L = hands.THUMB[1] if f == 'thumb' else hands.FINGERS[f][2]
        root = a+nz(w-a)*L[0]; q = p[vs == SETS[f][2]]; d = nz(b-a); tip = q[np.argmax((q-b) @ d)]; tip = b+nz(tip-b)*(np.linalg.norm(tip-b)-7.5); c[f] = [root, a, b, tip]
    return c
def thumb_rest():
    p, f, vs = source(); c = chains(p, vs)['thumb']; return [tuple(nz(c[i+1]-c[i])) for i in range(3)]
def smooth(x, f, n):
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 3]], f[:, [3, 0]]]); k = np.zeros(len(x)); np.add.at(k, e[:, 0], 1); np.add.at(k, e[:, 1], 1)
    for _ in range(n):
        s = np.zeros_like(x); np.add.at(s, e[:, 0], x[e[:, 1]]); np.add.at(s, e[:, 1], x[e[:, 0]]); x = x*.4+.6*s/np.maximum(1, k[:, None] if x.ndim > 1 else k)
    return x
def normals(p, f):
    n = np.cross(p[f[:, 2]]-p[f[:, 0]], p[f[:, 3]]-p[f[:, 1]]); o = np.zeros_like(p)
    for i in range(4): np.add.at(o, f[:, i], n)
    return nz(o)
def weights(p, f, vs, c):
    names = ['forearm', 'hand']+[f'{k}_{i}' for k in c for i in (1, 2, 3)]; w = np.zeros((len(p), len(names))); at = {n: i for i, n in enumerate(names)}
    fore = ss((-86-p[:, 0])/22); rest = np.ones(len(p)); part = {}
    for k, j in c.items():
        d = [nz(j[i+1]-j[i]) for i in range(3)]; own = np.isin(vs, SETS[k]); a = (p-j[0]) @ d[0]; lat = np.linalg.norm(p-j[0]-np.outer(a, d[0]), axis=1)
        if k == 'thumb': s = np.where(own, ss((a+2)/20), ss((a-2)/28)*ss((26-lat)/14)*(vs == 24))
        else: s = np.where(own, 1, ss((a+7)/22)*ss((17-lat)/9)*(vs == 24))
        t2 = np.where(own, ss(((p-j[1]) @ nz(d[0]+d[1])+6)/12), 0); t3 = np.where(own, ss(((p-j[2]) @ nz(d[1]+d[2])+5)/10), 0); part[k] = (s, t2, t3)
    tot = np.maximum(1, sum(x[0] for x in part.values()))
    for k, (s, t2, t3) in part.items(): s = s/tot; rest -= s; w[:, at[k+'_1']] = s*(1-t2); w[:, at[k+'_2']] = s*t2*(1-t3); w[:, at[k+'_3']] = s*t2*t3
    w[:, 1] = rest*(1-fore); w[:, 0] = rest*fore; w = smooth(w, f, 3); return names, w/w.sum(1, keepdims=True)
def pose(p, names, w, c, h):
    """Moves the source hand onto the rest bones of the rig; returns millimetres of the drawing space."""
    B = np.array([h.F, h.N, h.T]); o = np.array(h.o); q = np.zeros_like(p); at = {n: i for i, n in enumerate(names)}
    q += (w[:, 0]+w[:, 1])[:, None]*p
    for k, j in c.items():
        t, r = h.chain(k); t = [(np.array(x)-o) @ B.T for x in t]
        for i in range(3):
            a, b, a2, b2 = j[i], j[i+1], t[i], t[i+1]; d, d2 = nz(b-a), nz(b2-a2); g = np.linalg.norm(b2-a2)/np.linalg.norm(b-a); R = np.array(Vector(d).rotation_difference(Vector(d2)).to_matrix()); x = p-a; al = x @ d
            q += w[:, at[f'{k}_{i+1}']][:, None]*((x+np.outer(al*(g-1), d)) @ R.T+a2)
    return q
def grid(P, close=False):
    n, m = P.shape[:2]; f = [(i*m+j, i*m+(j+1) % m, (i+1)*m+(j+1) % m, (i+1)*m+j) for i in range(n-1) for j in range(m if close else m-1)]; return P.reshape(-1, 3), np.array(f)
def material(name, attr=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; N, L = t.nodes, t.links; b = N['Principled BSDF']
    def put(s, v):
        if hasattr(v, 'links'): L.new(v, s)
        else: s.default_value = v
    def M(op, *a):
        n = N.new('ShaderNodeMath'); n.operation = op
        for s, v in zip(n.inputs, a): put(s, v)
        return n.outputs[0]
    def mix(f, a, c):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'
        for s, v in ((n.inputs[0], f), (n.inputs[6], a if hasattr(a, 'links') else (*a, 1)), (n.inputs[7], c if hasattr(c, 'links') else (*c, 1))): put(s, v)
        return n.outputs[2]
    def at(n_, out=2): n = N.new('ShaderNodeAttribute'); n.attribute_name = n_; return n.outputs[out]
    def step(v, lo, hi): n = N.new('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'; put(n.inputs[0], v); n.inputs[1].default_value = lo; n.inputs[2].default_value = hi; return n.outputs[0]
    def tex(kind, scale, out, **k):
        n = N.new(kind); L.new(at('q', 1), n.inputs['Vector']); n.inputs['Scale'].default_value = scale
        for a, v in k.items(): n.inputs[a].default_value = v
        return n.outputs[out]
    noise = tex('ShaderNodeTexNoise', .11, 0, Detail=5); sp = N.new('ShaderNodeSeparateXYZ'); L.new(at('q', 1), sp.inputs[0]); x, y, z = sp.outputs
    wave = lambda v, per: M('SINE', M('MULTIPLY', v, 2*math.pi/per))
    warp = M('MULTIPLY', wave(M('ADD', x, M('MULTIPLY', y, .5)), 1.5), wave(M('ADD', z, M('MULTIPLY', y, .5)), 1.5)); hair = tex('ShaderNodeTexNoise', 2.2, 0, Detail=2)
    ripx = step(M('ABSOLUTE', wave(x, 11)), .10, 0); ripz = step(M('ABSOLUTE', wave(z, 11)), .10, 0); rip = M('MAXIMUM', ripx, ripz)
    fab = mix(step(noise, .3, .7), (.074, .078, .036), (.122, .126, .060)); fab = mix(M('MULTIPLY', rip, .35), fab, (.042, .045, .021)); fab = mix(M('MULTIPLY', step(warp, -.2, .8), .28), fab, (.175, .178, .096)); fabh = M('ADD', M('MULTIPLY', warp, .085), M('MULTIPLY', rip, .13)); fabr = M('ADD', .80, M('MULTIPLY', hair, .12))
    cells = tex('ShaderNodeTexVoronoi', .62, 0); lea = mix(step(noise, .32, .68), (.058, .052, .025), (.108, .096, .048)); lea = mix(M('MULTIPLY', step(hair, .52, .8), .45), lea, (.185, .160, .090)); lea = mix(M('MULTIPLY', step(cells, .55, .15), .5), lea, (.026, .023, .012)); leah = M('ADD', M('MULTIPLY', cells, -.16), M('MULTIPLY', hair, .07)); lear = M('ADD', .42, M('MULTIPLY', noise, .30))
    if name == 'nail': col, hgt, rgh = mix(step(noise, .3, .7), (.52, .290, .215), (.60, .370, .285)), M('MULTIPLY', wave(M('ADD', z, M('MULTIPLY', noise, 2)), 1.1), .012), .30
    elif name == 'guard':
        col = mix(step(noise, .35, .7), (.040, .044, .020), (.066, .070, .034)); weave = M('MULTIPLY', wave(M('ADD', x, z), 2.1), wave(M('SUBTRACT', x, z), 2.1)); col = mix(M('MULTIPLY', step(weave, 0, .8), .5), col, (.092, .096, .050)); hgt = M('ADD', M('MULTIPLY', hair, .045), M('MULTIPLY', weave, .06)); rgh = M('ADD', .34, M('MULTIPLY', noise, .26))
    elif name == 'strap': col, hgt, rgh = mix(step(noise, .3, .7), (.050, .053, .026), (.084, .087, .045)), M('ADD', M('MULTIPLY', wave(x, 1.7), .16), M('MULTIPLY', wave(z, 1.3), .06)), .80
    elif name == 'sleeve':      # an own spotted pattern: three layers of noise with sharp borders
        a1, a2, a3 = (tex('ShaderNodeTexNoise', s, 0, Detail=4, Roughness=.62, Distortion=1.1) for s in (.017, .023, .031)); col = mix(step(noise, .3, .7), (.255, .225, .128), (.315, .280, .165)); col = mix(step(a1, .475, .485), col, (.098, .138, .046)); col = mix(step(a2, .545, .555), col, (.112, .056, .030)); col = mix(step(a3, .585, .595), col, (.017, .018, .013)); col = mix(M('MULTIPLY', rip, .22), col, (.050, .050, .030)); hgt, rgh = M('ADD', M('MULTIPLY', warp, .08), M('MULTIPLY', rip, .15)), .88
    elif name == 'hem': col, hgt, rgh = mix(step(noise, .3, .7), (.052, .054, .026), (.080, .083, .042)), M('ADD', M('MULTIPLY', warp, .06), M('MULTIPLY', wave(M('ADD', z, M('MULTIPLY', y, .7)), 1.9), .16)), .82
    else:
        d = at('seam'); le = step(d, -.1, .1); col = mix(le, fab, lea); hgt = M('ADD', M('MULTIPLY', M('SUBTRACT', 1, le), fabh), M('MULTIPLY', le, M('ADD', leah, .25))); rgh = M('ADD', M('MULTIPLY', M('SUBTRACT', 1, le), fabr), M('MULTIPLY', le, lear))
        groove = step(M('ABSOLUTE', d), .75, .1); hgt = M('SUBTRACT', hgt, M('MULTIPLY', groove, .5)); col = mix(M('MULTIPLY', groove, .7), col, (.008, .008, .009))
        dash = M('MULTIPLY', step(M('ABSOLUTE', M('SUBTRACT', d, 1.7)), .42, .22), step(wave(at('along'), 3.1), -.25, .15)); hgt = M('ADD', hgt, M('MULTIPLY', dash, .3)); col = mix(dash, col, (.46, .38, .25)); rgh = M('ADD', rgh, M('MULTIPLY', dash, .08))
        pore = tex('ShaderNodeTexVoronoi', 1.5, 0); blot = tex('ShaderNodeTexNoise', .26, 0, Detail=4); jl = M('ADD', at('jal'), M('MULTIPLY', M('SUBTRACT', blot, .5), 3.2)); crease = M('MULTIPLY', step(wave(jl, 2.3), .15, .95), at('jw')); red = at('red')
        sk = mix(step(blot, .3, .7), (.43, .225, .140), (.54, .305, .200)); sk = mix(red, sk, (.50, .185, .120)); sk = mix(M('MULTIPLY', step(pore, .5, .15), .16), sk, (.34, .150, .095)); sk = mix(M('MULTIPLY', crease, .34), sk, (.31, .130, .084))
        skh = M('SUBTRACT', M('MULTIPLY', pore, .035), M('MULTIPLY', crease, .17)); skr = M('ADD', .50, M('MULTIPLY', blot, .16)); bare = step(at('bare'), -.4, .1); inv = M('SUBTRACT', 1, bare)
        col = mix(bare, col, sk); hgt = M('ADD', M('MULTIPLY', inv, hgt), M('MULTIPLY', bare, skh)); rgh = M('ADD', M('MULTIPLY', inv, rgh), M('MULTIPLY', bare, skr))
    L.new(col, b.inputs['Base Color']); put(b.inputs['Roughness'], rgh); b.inputs['Metallic'].default_value = 0
    bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 1; bp.inputs['Distance'].default_value = .01; L.new(hgt, bp.inputs['Height']); L.new(bp.outputs[0], b.inputs['Normal']); return m
def make(h, S):
    """Returns (low, high) for the right hand h, scaled by S."""
    src, f, vs = source(); c = chains(src, vs); keep = src[:, 0] > -136; fk = keep[f].all(1)
    names, w = weights(src, f, vs, c); B = np.array([h.F, h.N, h.T]); world = lambda x: x @ B+np.array(h.o); raw = pose(src, names, w, c, h); soft = pose(smooth(src, f, 1), names, w, c, h)
    bare = np.full(len(src), -20.); cuts = {}      # signed distance from the edge of the glove along the finger, positive on the skin
    for k in c:
        t = [(np.array(x)-np.array(h.o)) @ B.T for x in h.chain(k)[0]]; i = k == 'thumb'; d = nz(t[i+1]-t[i]); at0 = t[i]+d*np.linalg.norm(t[i+1]-t[i])*(.50 if i else CUT[k]); m = np.isin(vs, SETS[k]); bare[m] = np.clip((raw[m]-at0) @ d, -20, 20); cuts[k] = (at0, d, m)
    on = ss((1.2-bare)/2.4)[:, None]; q = raw*(1-on)+soft*on; n = normals(q, f); q = q+n*on*(1.1+.5*ss(n[:, 1]*2))[:, None]; nail = np.load(SRC)['s'][fk] == 10; f = f[fk]     # thickness of the glove
    bvh = BVHTree.FromPolygons([tuple(x) for x in q], [tuple(int(i) for i in x) for x in f]); parts = []
    def cast(o, d):
        r = bvh.ray_cast(Vector(o), Vector(d)); return np.array(r[0]) if r[0] is not None else None
    def plate(P, up, thick, mat, power=4):
        """A moulded plate laid on the glove: P(u, v) gives the start of a ray, up its direction outwards."""
        nu, nv = P.shape[:2]; R = np.zeros((nu, nv, 3))
        for i in range(nu):
            for j in range(nv):
                g = cast(P[i, j]+up[i, j]*40, -up[i, j]); R[i, j] = P[i, j] if g is None else g
        u, v = np.meshgrid(np.linspace(-1, 1, nu), np.linspace(-1, 1, nv), indexing='ij'); e = (abs(u)**power+abs(v)**power)**(1/power); t = np.minimum(1, np.maximum(0, (1-e)*4.2))
        R += up*((np.sqrt(np.maximum(0, 1-(1-t)**2))*(thick+.6)-.6))[..., None]; parts.append((*grid(R), mat))
    def outline(a, b, nu, nv):      # a rounded rectangle instead of a square net
        u, v = np.meshgrid(np.linspace(-1, 1, nu), np.linspace(-1, 1, nv), indexing='ij'); u = np.sign(u)*abs(u)**.8; v = np.sign(v)*abs(v)**.8; k = np.minimum(1, 1/np.maximum(1e-6, (abs(u)**5+abs(v)**5)**.2)); return u*k*a, v*k*b
    for k, j in c.items():
        t, r = h.chain(k); t = [(np.array(x)-np.array(h.o)) @ B.T for x in t]
        for i, lo, hi, ang in ((0, .40, .74, 48),) if k != 'thumb' else ():
            a, b = t[i], t[i+1]; d = nz(b-a); up = np.array([0, -1, 0]) if k != 'thumb' else np.array([.1, -.75, .65]); up = nz(up-d*(up @ d)); side = np.cross(d, up); u, v = outline(1, 1, 11, 11); al = (lo+hi)/2+u*(hi-lo)/2; th = np.radians(v*ang)
            U = np.cos(th)[..., None]*up+np.sin(th)[..., None]*side; P = a+al[..., None]*(b-a); rib = .45*np.cos(al*np.linalg.norm(b-a)*2*math.pi/5.2); plate(P, U, 1.3+rib, 'guard')
    for k, (a, d, m) in cuts.items():      # a rolled hem around every finger
        own = BVHTree.FromPolygons([tuple(x) for x in q], [tuple(int(i) for i in x) for x in f[m[f].any(1)]]); e1 = nz(np.cross(d, [0, 1, 0])); e2 = np.cross(d, e1); ax = np.mean(q[m & (abs(bare) < 4)], 0); ax = a+(ax-a)-d*((ax-a) @ d); rows = []
        for x, e in ((-6, -.5), (-5.2, .45), (-3.4, .75), (-1.6, 1.0), (-.2, .95), (.5, .3), (.6, -1.6)):
            row = []
            for g in range(20):
                u = e1*math.cos(g*math.pi/10)+e2*math.sin(g*math.pi/10); o = ax+d*min(x, -.9); hit = own.ray_cast(Vector(o+u*16), Vector(-u)); row.append((np.array(hit[0]) if hit[0] is not None else o+u*9)+u*e+d*(x-min(x, -.9)))
            rows.append(row)
        parts.append((*grid(np.array(rows), True), 'hem'))
    u, v = outline(12.5, 39, 17, 41); kn = {k: (hands.FINGERS[k][1], hands.FINGERS[k][0]) for k in hands.FINGERS}; hump = sum(2.6*np.exp(-((u-2-b)/8.5)**2-((v-t)/6.2)**2) for b, t in kn.values()); v2 = v+1.0; f0 = u-3-.0045*v**2     # the knuckle line is curved
    up = np.zeros((*u.shape, 3)); up[..., 1] = -1; up[..., 2] = v*.011; up = nz(up); P = np.stack([f0, np.zeros_like(u), v2*.93], -1); plate(P, up, 2.0+hump+.45*np.cos(u*2*math.pi/5.6)*ss((abs(u)-3)/3), 'guard', 5)
    for s, wd in ((-1, 12.5), (1, 12.5)):
        u, v = outline(17, wd, 15, 13); P = np.stack([u-41, np.zeros_like(u), v+s*14.6], -1); up = np.zeros_like(P); up[..., 1] = -1; up[..., 2] = (v+s*14.6)*.012; plate(P, nz(up), 1.3+.7*np.cos((u+s*v*.55)*2*math.pi/8.5), 'guard')
    ring = []      # wrist strap with a tab on the back
    for i, x in enumerate((-93, -92.4, -91, -86, -81, -76.6, -75.2, -74.6)):
        row = []; e = (-.4, 1.0, 1.7, 1.8, 1.8, 1.7, 1.0, -.4)[i]
        for a in range(48):
            g = 2*math.pi*a/48; d = np.array([0, math.cos(g), math.sin(g)]); hit = cast(np.array([x, 0, 0])+d*70, -d); hit = np.array([x, 0, 0])+d*24 if hit is None else hit; tab = ss((-math.cos(g)-.55)*6)*(e > 0); row.append(hit+d*(e+1.1*tab))
        ring.append(row)
    parts.append((*(lambda P: (P[0], P[1][:, ::-1]))(grid(np.array(ring), True)), 'strap'))
    el = (np.array(h.elbow)) @ B.T; el = nz(el); wr = np.array([-94., 0, 0]); s1 = nz(np.cross(el, [0, 1, 0])); s2 = np.cross(el, s1); rows = []; end = 241; prof = [(8, 20), (0, 27.5), (-3, 30.5), (-1.5, 32.6), (4, 33.2), (14, 33.2), (16.5, 31.9), (20, 32.6), (30, 33.2)]+[(x, 33.6+min(x-36, 160)*.068) for x in range(43, end, 7)]+[(end, 40)]
    for x, r in prof:
        k = ss((x-34)/30)*ss((end+5-x)/20); rows.append([wr+el*x+(s1*math.cos(g)*1.06+s2*math.sin(g)*.94)*(r+k*(.7*math.sin(x*.17+2.2*math.sin(g+1)+.8*math.sin(x*.05))+1.0*math.sin(x*.09-g*2+.6)*math.cos(g-1)+.5*math.sin(x*.31+g*3)*math.sin(x*.043+g))) for g in [2*math.pi*a/44 for a in range(44)]])
    parts.append((*(lambda P: (P[0], P[1][:, ::-1]))(grid(np.array(rows), True)), 'sleeve'))
    # one mesh: the skin first, then the added parts; weights of a part come from the skin under it
    from mathutils.kdtree import KDTree
    used = np.unique(f); kd = KDTree(len(used)); [kd.insert(tuple(q[i]), int(i)) for i in used]; kd.balance(); mats = {k: material(k) for k in ('skin', 'guard', 'strap', 'sleeve', 'nail', 'hem')}
    V, Fc, W, Mt = [q], [f], [w], [np.where(nail, 4, 0)]; k = len(q)
    for pv, pf, mt in parts:
        a = np.array([w[[i for _, i, _ in kd.find_n(tuple(x), 4)]].mean(0) for x in pv]) if mt != 'sleeve' else np.eye(len(names))[[0]*len(pv)]
        nr = normals(pv, pf); mid = pv.mean(0); ref = np.array([mid[0], 0, 0]) if mt in ('strap', 'sleeve') else None
        out = np.sum(nr*((pv-ref) if ref is not None and mt == 'strap' else (pv-(wr+np.outer((pv-wr) @ el, el)) if mt == 'sleeve' else (pv-np.array([mid[0], mid[1]+(0 if mt == 'hem' else 30), mid[2]])))), 1).mean()
        if out < 0: pf = pf[:, ::-1]
        V.append(pv); Fc.append(pf+k); W.append(a); Mt.append(np.full(len(pf), list(mats).index(mt))); k += len(pv)
    V, Fc, W, Mt = np.concatenate(V), np.concatenate(Fc), np.concatenate(W), np.concatenate(Mt)
    cloth = np.zeros(len(V), np.float32); cloth[np.unique(Fc[Mt == 3])] = 1
    def mesh(name, sub):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(x*S) for x in world(V)], [], [tuple(int(i) for i in x) for x in Fc]); a = me.attributes.new('q', 'FLOAT_VECTOR', 'POINT'); a.data.foreach_set('vector', V.astype(np.float32).ravel()); a = me.attributes.new('own', 'FLOAT', 'POINT'); a.data.foreach_set('value', (np.arange(len(V)) < len(q)).astype(np.float32)); a = me.attributes.new('slv', 'FLOAT', 'POINT'); a.data.foreach_set('value', cloth); a = me.attributes.new('bare', 'FLOAT', 'POINT'); a.data.foreach_set('value', np.concatenate([bare, np.full(len(V)-len(q), -20.)]).astype(np.float32))
        for m in mats.values(): me.materials.append(m)
        me.polygons.foreach_set('material_index', Mt); me.shade_smooth(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        if sub: m = o.modifiers.new('s', 'SUBSURF'); m.levels = m.render_levels = sub
        return o
    low, high = mesh('LK_Glove', 0), mesh('high', 2)
    for i, nm in enumerate(names):
        g = low.vertex_groups.new(name=nm+'_R')
        for j in np.nonzero(W[:, i] > .015)[0]: g.add([int(j)], float(W[j, i]), 'REPLACE')
    low.data.validate(); bm_clean(low)
    detail(high, S, B, h, c); return low, high
def bm_clean(o):
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(o.data); bm.free()
def detail(o, S, B, h, c):
    """Seam distance for the materials and folds of the fabric, on the fine mesh."""
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = me; n = len(me.vertices); q = np.empty(n*3, np.float32); me.attributes['q'].data.foreach_get('vector', q); q = q.reshape(-1, 3).astype(float); own = np.empty(n, np.float32); me.attributes['own'].data.foreach_get('value', own)
    f = np.empty(len(me.polygons)*4, np.int32); me.loops.foreach_get('vertex_index', f); f = f.reshape(-1, 4); nr = normals(q, f); co = np.empty(n*3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3).astype(float); Nw = nr @ B
    chain = {k: [(np.array(x)-np.array(h.o)) @ B.T for x in h.chain(k)[0]] for k in c}; t = chain['thumb']; d = nz(t[3]-t[0]); a = (q-t[0]) @ d; near = ss((a-4)/16)*ss((24-np.linalg.norm(q-t[0]-np.outer(a, d), axis=1))/8)[:]
    ref = nz(np.array([0, 1, 0])*(1-near[:, None])+near[:, None]*np.array([-.35, .75, -.60])); s = smooth(np.sum(nr*ref, 1)-.05, f, 14); s = np.where(q[:, 0] < -70, np.minimum(s, 1), s)
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 3]], f[:, [3, 0]]]); g = np.abs(s[e[:, 0]]-s[e[:, 1]])/np.maximum(1e-6, np.linalg.norm(q[e[:, 0]]-q[e[:, 1]], axis=1)); m = np.zeros(n); np.maximum.at(m, e[:, 0], g); np.maximum.at(m, e[:, 1], g); m = smooth(m, f, 6); dist = np.clip(s/np.maximum(m, .012), -9, 9)
    # panel border across the palm below the fingers keeps the leather patch inside the hand
    x = me.attributes.new('seam', 'FLOAT', 'POINT'); x.data.foreach_set('value', dist.astype(np.float32)); x = me.attributes.new('along', 'FLOAT', 'POINT'); x.data.foreach_set('value', (q[:, 0]+q[:, 2]*.55+q[:, 1]*.35).astype(np.float32))
    k = np.zeros(n); jal, jw, red = np.zeros(n), np.zeros(n), np.zeros(n)
    for name, j in chain.items():
        red = np.maximum(red, .45*ss((14-np.linalg.norm(q-j[3], axis=1))/10))
        for i in (1, 2):
            d = nz(j[i+1]-j[i-1]); a = (q-j[i]) @ d; l = np.linalg.norm(q-j[i]-np.outer(a, d), axis=1); near = ss((15-l)/4)*np.exp(-(a/6.5)**2); k += near*(.52*np.sin(a*2*math.pi/3.7+.5*np.sin(l*.9))); up = nr[:, 1] if name != 'thumb' else -nr[:, 2]; wr = ss((15-l)/4)*np.where(up < 0, np.exp(-(a/5.0)**2), .8*np.exp(-(a/1.5)**2)); jal = np.where(wr > jw, a, jal); red = np.maximum(red, .55*near*ss(-up*1.5)); jw = np.maximum(jw, wr)
    k += .5*np.exp(-((q[:, 0]+68)/9)**2)*np.sin(q[:, 0]*2*math.pi/5.3+np.sin(q[:, 2]*.12)*2); t = chain['thumb'][0]+np.array([22, 0, -8]); k += .35*np.exp(-np.sum((q-t)**2, 1)/300)*np.sin((q[:, 0]-q[:, 2])*2*math.pi/5)
    for name, (t0, back, L, r) in hands.FINGERS.items():      # tendons of the back of the hand under the fabric
        line = t0*(1+.0045*(q[:, 0]+20)); k += .75*np.exp(-((q[:, 2]-line)/2.6)**2)*ss((-nr[:, 1]-.2)*3)*ss((-14-q[:, 0])/10)*ss((q[:, 0]+80)/16)
    slv = np.empty(n, np.float32); me.attributes['slv'].data.foreach_get('value', slv); el = nz(np.array(h.elbow) @ B.T); r0 = q-np.array([-94., 0, 0]); u = r0 @ el; s1 = nz(np.cross(el, [0, 1, 0])); s2 = np.cross(el, s1); g = np.arctan2(r0 @ s2, r0 @ s1)
    ridge = lambda x: (1-np.abs(np.sin(x)))**2      # folds of a sleeve: narrow crests between wide valleys, denser at the wrist
    fold = 1.5*ridge(u*.085+1.1*np.sin(g*2+.4)+.6*np.sin(u*.031+g))+1.0*ridge(u*.137-1.4*np.sin(g+1.2)+.5*np.sin(g*3))*ss((150-u)/90)+.8*ridge(g*1.5+u*.021+.8*np.sin(u*.05))
    co += Nw*(fold*slv*ss((u-32)/14))[:, None]*S
    for nm, v in (('jal', jal), ('jw', jw), ('red', red)): x = me.attributes.new(nm, 'FLOAT', 'POINT'); x.data.foreach_set('value', v.astype(np.float32))
    b = np.empty(n, np.float32); me.attributes['bare'].data.foreach_get('value', b); own = own*ss(-b/1.5)
    co += Nw*(k*own)[:, None]*S; me.vertices.foreach_set('co', co.astype(np.float32).ravel()); me.shade_smooth()
def mirrored(o, S):
    """The left glove: mirrored across X with the same UV map. Its sleeve is longer, so the end stays out of sight when aiming."""
    l = o.copy(); l.data = o.data.copy(); bpy.context.scene.collection.objects.link(l); l.data.transform(Matrix.Scale(-1, 4, (1, 0, 0))); l.data.flip_normals(); far = (-26+110)*S      # the wrist of the rest hand lies at y = -26 mm, the forearm goes along +Y
    for v in l.data.vertices:
        if v.co.y > far: v.co.y += (v.co.y-far)*1.15
    for g in l.vertex_groups: g.name = g.name[:-2]+'_L'
    return l
