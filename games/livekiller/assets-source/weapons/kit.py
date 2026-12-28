"""Modelling kit for LiveKiller weapon props (Blender 4.5). Visual shells only: no working parts inside.
Drawing plane: x grows from the muzzle to the rear, z is up, y is the thickness; all numbers are millimetres.
Scene unit: 1 = 100 mm."""
import bpy, math, bmesh
from mathutils import Vector, Matrix
S = .01
parts = {}      # group name -> objects; a group becomes one mesh in the game (Body, Mag, Slide, Trigger ...)
group = 'Body'
Q = 0           # extra smoothness for small weapons

def use(name):
    global group
    group = name

def _add(ob, mat, g=None):
    if ob.name not in bpy.context.scene.collection.objects: bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.clear(); ob.data.materials.append(bpy.data.materials[mat]); ob['mat'] = mat
    parts.setdefault(g or group, []).append(ob)
    return ob

def _smooth(me, angle=32):
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(angle))

def _mesh(name, v, f, mat, g=None, angle=32):
    me = bpy.data.meshes.new(name); me.from_pydata([(a*S, b*S, c*S) for a, b, c in v], [], f); me.update()
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); _smooth(me, angle)
    return _add(bpy.data.objects.new(name, me), mat, g)

def fillet(pts, r, steps=5):
    """Rounds the corners of a closed polygon. A point may carry its own radius: (x, z, r)."""
    out, n = [], len(pts)
    for i in range(n):
        p = Vector(pts[i][:2]); a = Vector(pts[i-1][:2]); b = Vector(pts[(i+1) % n][:2]); q = pts[i][2] if len(pts[i]) > 2 else r
        u, w = a-p, b-p; la, lb = u.length, w.length; u.normalize(); w.normalize()
        ang = u.angle(w, math.pi)
        if q <= 0 or ang > 3.05: out.append(tuple(p)); continue
        d = min(q/math.tan(ang/2), la*.48, lb*.48); q = d*math.tan(ang/2)
        c = p+(u+w).normalized()*(q/math.sin(ang/2)); s, e = p+u*d-c, p+w*d-c
        t = s.angle_signed(e); k = max(2, min(steps*4, int(abs(t)/(.28 if q < 18 else .13))+1))
        for j in range(k+1):
            m = -t*j/k; out.append((c.x+s.x*math.cos(m)-s.y*math.sin(m), c.y+s.x*math.sin(m)+s.y*math.cos(m)))
    return out

def _inset(q, d):
    """Moves a closed outline to its left by d (inwards for the outer loop, into the body for holes).
    Edges that vanish on tight corners collapse into one point, so the result never crosses itself."""
    q = [Vector(p) for p in q]; n = len(q); keep = list(range(n)); dirs = [(q[(i+1) % n]-q[i]).normalized() for i in range(n)]
    def meet(i, j):   # common point of the shifted edges i and j
        u, w = dirs[i], dirs[j]; a = q[i]+Vector((-u.y, u.x))*d; c = q[j]+Vector((-w.y, w.x))*d; k = u.x*w.y-u.y*w.x
        if abs(k) < 1e-3: return (q[(i+1) % n]+Vector((-u.y, u.x))*d+c)/2
        return a+u*(((c.x-a.x)*w.y-(c.y-a.y)*w.x)/k)
    while len(keep) > 3:
        m = len(keep); pts = [meet(keep[k-1], keep[k]) for k in range(m)]
        bad = [((pts[(k+1) % m]-pts[k]).dot(dirs[keep[k]]), k) for k in range(m)]; worst = min(bad)
        if worst[0] >= -1e-6: break
        keep.pop(worst[1])
    m = len(keep); pts = [meet(keep[k-1], keep[k]) for k in range(m)]; out = [None]*n
    for k in range(m):    # vertices between two kept edges share their meeting point
        i = (keep[k-1]+1) % n
        while True:
            out[i] = pts[k]
            if i == keep[k]: break
            i = (i+1) % n
    return out

def plate(name, pts, w, mat, y=0, bev=1.2, r=None, holes=(), seg=2, g=None):
    """Side outline with thickness w, rounded edges and any number of holes."""
    from mathutils.geometry import tessellate_polygon
    bev = min(bev, w*.49); r = bev*1.35 if r is None else r; loops = []
    for i, l in enumerate([pts, *holes]):
        q = fillet(l, r); q = [p for j, p in enumerate(q) if (Vector(p)-Vector(q[j-1])).length > .02]
        area = sum(q[j-1][0]*q[j][1]-q[j][0]*q[j-1][1] for j in range(len(q)))
        loops.append(q if (area > 0) == (i == 0) else q[::-1])
    k = seg+1+Q   # levels run from the cap (full inset) to the side
    lev = [(bev-bev*math.sin(math.pi/2*j/k), w/2-bev+bev*math.cos(math.pi/2*j/k)) for j in range(k+1)]
    v, f, caps = [], [], [[], []]
    for q in loops:
        n = len(q); inner = _inset(q, bev); rows = [[(Vector(a).lerp(c, d/bev), h) for a, c in zip(q, inner)] for d, h in lev]; rows += [[(p, -h) for p, h in row] for row in rows[::-1]]
        o = len(v)
        for row in rows: v += [(p.x, y+h, p.y) for p, h in row]
        for a in range(len(rows)-1):
            for i in range(n): f.append((o+a*n+i, o+a*n+(i+1) % n, o+(a+1)*n+(i+1) % n, o+(a+1)*n+i))
        caps[0].append((o, rows[0])); caps[1].append((o+(len(rows)-1)*n, rows[-1]))
    for c in caps:
        idx = [o+i for o, row in c for i in range(len(row))]
        f += [tuple(idx[i] for i in t) for t in tessellate_polygon([[Vector((p.x, p.y, 0)) for p, _ in row] for _, row in c])]
    return _mesh(name, v, f, mat, g)

def both(f, y, **k):
    """The same detail on the left and right side."""
    return [f(y=y, **k), f(y=-y, **k)]

def lathe(name, prof, mat, y=0, z=0, n=40, g=None, axis='x', angle=32, x=0):
    """Solid of revolution. prof: (position along the axis, radius); the first and last radius may be 0."""
    v, f = [], []; n = int(n*(1+.5*Q))
    for a, r in prof:
        for i in range(n):
            t = 2*math.pi*i/n; c, s = r*math.cos(t), r*math.sin(t)
            v.append((a+x, y+c, z+s) if axis == 'x' else (x+c, a+y, z+s) if axis == 'y' else (x+c, y+s, a+z))
    for k in range(len(prof)-1):
        for i in range(n): f.append((k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i))
    if prof[0][1] > 0: f.append(tuple(range(n)))
    if prof[-1][1] > 0: f.append(tuple((len(prof)-1)*n+i for i in range(n)))
    return _mesh(name, v, f, mat, g, angle)

def tube(name, x0, x1, r, mat, y=0, z=0, ch=.8, bore=0, n=40, g=None):
    p = [(x0, r-ch), (x0+ch, r), (x1-ch, r), (x1, r-ch)]
    if bore: p = [(x0+min(30, (x1-x0)*.8), 0), (x0+min(30, (x1-x0)*.8), bore), (x0+.5, bore), (x0, bore+.5)]+p
    return lathe(name, p, mat, y, z, n, g)

def pin(x, z, r, w, mat='steel', y=0, slot=False, g=None, n=20):
    """Pin or screw head across the body, slightly proud on both sides."""
    o = lathe('pin', [(-w/2, 0), (-w/2, r*.8), (-w/2+r*.2, r), (w/2-r*.2, r), (w/2, r*.8), (w/2, 0)], mat, x=x, y=y, z=z, axis='y', n=n, g=g)
    if slot:
        for s in (-1, 1): cut(o, box(x-r*1.2, x+r*1.2, y+s*w/2-.7, y+s*w/2+.7, z-r*.16, z+r*.16, bev=0, tmp=True))
    return o

def bar(name, sec, x0, x1, mat, bev=.8, g=None, r=0):
    """Cross-section (y, z) pulled along x; both ends are chamfered."""
    q = fillet(sec, r) if r else [tuple(p[:2]) for p in sec]
    cy = sum(p[0] for p in q)/len(q); cz = sum(p[1] for p in q)/len(q); n = len(q)
    m = max(max(abs(p[0]-cy) for p in q), max(abs(p[1]-cz) for p in q)); k = 1-bev/m
    v = []
    for x, s in ((x0, k), (x0+bev, 1), (x1-bev, 1), (x1, k)): v += [(x, cy+(a-cy)*s, cz+(b-cz)*s) for a, b in q]
    f = [tuple(range(n)), tuple(3*n+i for i in range(n))]
    for j in range(3):
        for i in range(n): f.append((j*n+i, j*n+(i+1) % n, (j+1)*n+(i+1) % n, (j+1)*n+i))
    return _mesh(name, v, f, mat, g)

def rsec(w, z0, z1, r): return fillet([(-w/2, z0), (w/2, z0), (w/2, z1), (-w/2, z1)], r)

def box(x0, x1, y0, y1, z0, z1, mat='steel', bev=.6, tmp=False, g=None, name='box'):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for q in bm.verts: q.co = Vector(((x0+x1)/2+q.co.x*(x1-x0), (y0+y1)/2+q.co.y*(y1-y0), (z0+z1)/2+q.co.z*(z1-z0)))*S
    if bev: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bev, .45*min(abs(x1-x0), abs(y1-y0), abs(z1-z0)))*S, segments=2, affect='EDGES', profile=.6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); _smooth(me); ob = bpy.data.objects.new(name, me)
    if tmp: bpy.context.scene.collection.objects.link(ob); return ob
    return _add(ob, mat, g)

def temp(ob):
    """Turns a finished part into a cutter."""
    for l in parts.values():
        if ob in l: l.remove(ob)
    return ob

def cut(ob, cutter, op='DIFFERENCE'):
    m = ob.modifiers.new('b', 'BOOLEAN'); m.object = cutter; m.operation = op; m.solver = 'EXACT'; m.material_mode = 'INDEX'
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ob.modifiers.clear(); old = ob.data; ob.data = me; bpy.data.meshes.remove(old); _smooth(me); bpy.data.objects.remove(cutter)
    me.materials.clear(); me.materials.append(bpy.data.materials[ob['mat']])
    return ob

def turn(obs, deg, x=0, z=0, axis='Y', y=0):
    """Rotates finished parts. Positive about Y turns the rear end down."""
    p = Vector((x, y, z))*S; m = Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-p)
    for o in obs if isinstance(obs, (list, tuple)) else [obs]: o.data.transform(m)
    return obs

def around(f, count, x=0, z=0, axis='X', start=0):
    """Repeats a detail around an axis. The detail is described for an axis that passes through zero."""
    for i in range(count):
        o = turn(f(), start+360*i/count, axis=axis); o.data.transform(Matrix.Translation((x*S, 0, z*S)))

def _spline(k, s, t):
    a, b, c, d = k[max(s-1, 0)], k[s], k[s+1], k[min(s+2, len(k)-1)]
    return [.5*(2*q+(r-p)*t+(2*p-5*q+4*r-e)*t*t+(3*q-p-3*r+e)*t**3) for p, q, r, e in zip(a, b, c, d)]

def loft(name, secs, mat, n=36, steps=5, y=0, g=None, cap=.55, angle=50):
    """Soft body through sections (x, z, half length, half thickness, angle of the long axis, squareness 2..6)."""
    ks = [_spline(secs, s, j/steps) for s in range(len(secs)-1) for j in range(steps)]+[list(secs[-1])]
    if cap: ks = [[*ks[0][:2], ks[0][2]*(1-cap*.18), ks[0][3]*(1-cap*.3), *ks[0][4:]]]+ks+[[*ks[-1][:2], ks[-1][2]*(1-cap*.18), ks[-1][3]*(1-cap*.3), *ks[-1][4:]]]
    if cap:   # shift the end rings outwards so that the edge is rounded
        for i, j in ((0, 1), (-1, -2)):
            a, b = Vector(ks[j][:2]), Vector(ks[j+(1 if i == 0 else -1)][:2]); d = (a-b).normalized()*1.6; ks[i][0] += d.x; ks[i][1] += d.y
    v, f = [], []
    for x, z, a, b, ang, e in ks:
        if abs(ang) < 45: ang = -ang      # grips lean back: their sections stay square to the axis
        c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        for i in range(n):
            t = 2*math.pi*i/n; p, q = math.cos(t), math.sin(t)
            u = a*math.copysign(abs(p)**(2/e), p); w = b*math.copysign(abs(q)**(2/e), q); v.append((x+u*c, y+w, z+u*s))
    for k in range(len(ks)-1):
        for i in range(n): f.append((k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i))
    f += [tuple(range(n)), tuple((len(ks)-1)*n+i for i in range(n))]
    return _mesh(name, v, f, mat, g, angle)

def sweep(name, path, w, t, mat, y=0, r=None, closed=False, smooth=4, g=None, round_=1.2):
    """Flat strip (width w across, thickness t) along a side path: trigger guards, triggers, wire stocks (w == t)."""
    q = [Vector(p[:2]) for p in path]
    if smooth and len(q) > 2:
        k = [tuple(p) for p in q]; q = [Vector(_spline(k, s, j/smooth)) for s in range(len(k)-1) for j in range(smooth)]+[q[-1]]
    sec = fillet([(-w/2, -t/2), (w/2, -t/2), (w/2, t/2), (-w/2, t/2)], min(round_, w*.45, t*.45), 3); n = len(sec); v, f = [], []
    for i, p in enumerate(q):
        a = q[max(i-1, 0)]; b = q[min(i+1, len(q)-1)]; d = (b-a).normalized(); nrm = Vector((-d.y, d.x))
        for s, h in sec: v.append((p.x+nrm.x*h, y+s, p.y+nrm.y*h))
    for k in range(len(q)-1):
        for i in range(n): f.append((k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i))
    f += [tuple(range(n)), tuple((len(q)-1)*n+i for i in range(n))]
    return _mesh(name, v, f, mat, g, 40)

def rail(x0, x1, z, mat='alu', w=21, h=6, y=0, rot=0, cz=None, g=None):
    """Accessory rail with teeth. rot turns it around the barrel axis at height cz."""
    o = [bar('rail', [(-w*.33, z), (w*.33, z), (w*.33, z+h*.35), (-w*.33, z+h*.35)], x0, x1, mat, .3, g)]
    n = int((x1-x0)/10); s = [(-w*.33, z+h*.25), (w*.33, z+h*.25), (w/2, z+h*.55), (w/2, z+h*.72), (w*.38, z+h), (-w*.38, z+h), (-w/2, z+h*.72), (-w/2, z+h*.55)]
    a = x0+((x1-x0)-(n*10-4.6))/2
    for i in range(n): o.append(bar('tooth', s, a+i*10, a+i*10+5.4, mat, .35, g))
    if rot: turn(o, rot, z=cz or 0, axis='X')
    if y:
        for q in o: q.data.transform(Matrix.Translation((0, y*S, 0)))
    return o

def curved(name, x, z, length, depth, w, mat, lean=0, bend=0, ribs=0, g=None, base=True, basemat=None, taper=1.0, step=6):
    """Box magazine from the point (x, z) downwards. lean: tilt of the start, bend: total turn, both in degrees; forward is negative x."""
    n = 14; path = []; a = math.radians(lean); px, pz = x, z
    for i in range(n+1):
        path.append((px, pz, a)); d = length/n; a += math.radians(bend)/n; px -= math.sin(a)*d; pz -= math.cos(a)*d
    def ring(px, pz, a, dep, wid, rr): return [(px+u*math.cos(a), v, pz-u*math.sin(a)) for v, u in fillet([(-wid/2, -dep/2), (wid/2, -dep/2), (wid/2, dep/2), (-wid/2, dep/2)], rr, 4)]
    def skin(nm, rings, m):
        k = len(rings[0]); v = [p for r in rings for p in r]
        f = [(j*k+i, j*k+(i+1) % k, (j+1)*k+(i+1) % k, (j+1)*k+i) for j in range(len(rings)-1) for i in range(k)]
        return _mesh(nm, v, f+[tuple(range(k)), tuple((len(rings)-1)*k+i for i in range(k))], m, g, 40)
    o = [skin(name, [ring(*p, depth*(1+(taper-1)*i/n), w, 3) for i, p in enumerate(path)], mat)]
    for i in range(ribs):     # pressed ribs that follow the curve
        u = depth*(-.34+.68*(i/(ribs-1) if ribs > 1 else .5)); rw = depth*.062
        o.append(skin('rib', [[(px+(u+q)*math.cos(a), s, pz-(u+q)*math.sin(a)) for s, q in fillet([(-w/2-1, -rw), (w/2+1, -rw), (w/2+1, rw), (-w/2-1, rw)], .9, 3)] for px, pz, a in path[2:-1]], mat))
    if base:
        px, pz, a = path[-1]; e = [ring(px+math.sin(a)*q, pz+math.cos(a)*q, a, depth*taper+b, w+b, 3.2) for q, b in ((3, 2.4), (2.2, 4), (-3.2, 4), (-4, 2.6))]
        o.append(skin('floor', e, basemat or mat))
    return o

def slots(ob, xs, z0, z1, y, depth, w, lean=0, sides=(1, -1)):
    """Vertical grooves on the sides, for example slide serrations."""
    for x in xs:
        for s in sides:
            c = box(x, x+w, s*y-depth, s*y+depth, z0, z1, bev=0, tmp=True)
            if lean: turn(c, lean, x, z0)
            cut(ob, c)
    return ob

def trigger(x, z, h=24, mat='steel', w=7, g='Trigger', bend=5):
    return sweep('trigger', [(x+1, z+11), (x, z), (x-1, z-h*.3), (x+bend*.3, z-h*.6), (x-bend*.4, z-h*.86), (x-bend, z-h)], w, 4.2, mat, g=g)

def mirror():
    """Swaps left and right for the whole weapon."""
    for o in [o for l in parts.values() for o in l]:
        o.data.transform(Matrix.Scale(-1, 4, (0, 1, 0))); o.data.flip_normals()

def screws(pts, r, w, mat='black', y=0): return [pin(x, z, r, w, mat, y=y, slot=True) for x, z in pts]
