"""The flies of Shot Zone: blender -b --factory-startup -P insects.py -- OUT_DIR SHOT_DIR SIZE FLY-01 [FLY-02 ...]  |  -- wings OUT_DIR
Own work of LostByte: every part is a formula, the same formula gives the mesh at three levels of detail and the pictures (colour, normal, mask).
Forward is +Y, up is +Z, the length of the body is 1; the game scales it to metres. Bones and names are read by client/Assets/Art/Fly.cs."""
import sys, os, math, time
import bpy, numpy as np
from mathutils import Vector, Matrix
TAU = 2*math.pi
# ---------- noise ----------
def _hash(i, j, k, s):
    h = (i*374761393+j*668265263+k*2147483647+s*1274126177) & 0xffffffff; h = ((h ^ (h >> 13))*1274126177) & 0xffffffff; return ((h ^ (h >> 16)) & 0xffff)/65535.
def noise(p, f=1., s=0):
    q = p*f+100.; i = np.floor(q).astype(np.int64); t = q-i; t = t*t*(3-2*t); r = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): r = r+_hash(i[..., 0]+a, i[..., 1]+b, i[..., 2]+c, s)*(t[..., 0] if a else 1-t[..., 0])*(t[..., 1] if b else 1-t[..., 1])*(t[..., 2] if c else 1-t[..., 2])
    return r
def fbm(p, f, n=4, s=0): return sum(noise(p, f*2**k, s+k)*.5**(k+1) for k in range(n))/(1-.5**n)
def step(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def mix(a, b, t): t = np.asarray(t)[..., None]; return np.asarray(a)*(1-t)+np.asarray(b)*t
def curve(keys):
    """A smooth line through (t, value) without overshoot."""
    x, y = np.array([k[0] for k in keys], float), np.array([k[1] for k in keys], float); d = np.diff(y)/np.diff(x); m = np.concatenate([[d[0]], np.where(d[:-1]*d[1:] > 0, 2*d[:-1]*d[1:]/(d[:-1]+d[1:]+1e-12*np.sign(d[:-1]+d[1:]+1e-30)), 0), [d[-1]]])
    def f(t):
        t = np.clip(t, x[0], x[-1]); i = np.clip(np.searchsorted(x, t, 'right')-1, 0, len(x)-2); h = x[i+1]-x[i]; u = (t-x[i])/h
        return (2*u**3-3*u**2+1)*y[i]+(u**3-2*u**2+u)*h*m[i]+(-2*u**3+3*u**2)*y[i+1]+(u**3-u**2)*h*m[i+1]
    return f
# ---------- parts ----------
class Part:
    """pos(u, v): the surface, u goes around from the underside, v from the rear to the front; paint gives colour, roughness, metal, shift of colour and height."""
    def __init__(s, name, bone, rect, pos, paint, grid, mirror=False, weights=None): s.name, s.bone, s.rect, s.pos, s.paint, s.grid, s.mirror, s.weights = name, bone, rect, pos, paint, grid, mirror, weights
def ball(c, r, e=1.0, axis=1):
    c = np.array(c, float); r = np.array(r, float)
    def f(u, v):
        a = TAU*(u-.25); b = math.pi*np.clip(v, 0, 1); q = np.sin(b)**e
        return np.stack([c[0]+r[0]*q*np.cos(a), c[1]-r[1]*np.cos(b), c[2]+r[2]*q*np.sin(a)], -1)
    return f
def loft(y, a, top, low, z, power=1.0):
    """Cross sections along y: half width, height above and below, height of the middle."""
    y, a, top, low, z = map(curve, (y, a, top, low, z))
    def f(u, v):
        v = np.clip(v, 0, 1); g = TAU*(u-.25); c, s = np.cos(g), np.sin(g); x = np.sign(c)*np.abs(c)**power; w = np.sign(s)*np.abs(s)**power
        return np.stack([a(v)*x, y(v), z(v)+np.where(w > 0, top(v), low(v))*w], -1)
    return f
def limb(points, radii):
    """A thin tube through points."""
    P = np.array(points, float); n = len(P); X = [curve([(i/(n-1), P[i, k]) for i in range(n)]) for k in range(3)]; R = curve([(i/(len(radii)-1), r) for i, r in enumerate(radii)])
    def f(u, v):
        v = np.clip(v, 0, 1); c = np.stack([g(v) for g in X], -1); d = np.stack([g(np.clip(v+.02, 0, 1))-g(np.clip(v-.02, 0, 1)) for g in X], -1); d /= np.linalg.norm(d, axis=-1, keepdims=True)+1e-9
        h = np.broadcast_to(np.array([.13, .21, 1.]), d.shape); s = np.cross(d, h); s /= np.linalg.norm(s, axis=-1, keepdims=True); t = np.cross(s, d); g = TAU*u; e = np.minimum(1, np.minimum(v, 1-v)*28+.02)**.5
        return c+(s*np.cos(g)[..., None]+t*np.sin(g)[..., None])*(R(v)*e)[..., None]
    return f
def normals(f, u, v, flip=1):
    e = 1e-3; du = f(u+e, v)-f(u-e, v); w = np.clip(v, 2*e, 1-2*e); dv = f(u, w+e)-f(u, w-e); n = np.cross(du, dv); return n/(np.linalg.norm(n, axis=-1, keepdims=True)+1e-12)*flip
# ---------- the seven models ----------
K = dict(
 red=(.105, .014, .009), black=(.018, .017, .016), silver=(.20, .195, .175), dust=(.23, .225, .205), leg=(.026, .022, .019))
KINDS = {
 'FLY-01': dict(name='House Fly', eye=K['red'], thorax='stripes', dust=(.105, .102, .092), dark=(.013, .012, .011), belly='house', leg=K['leg'], fuzz=1, face=K['silver'], wing=''),
 'FLY-02': dict(name='Green Bottle', eye=(.10, .017, .009), thorax='metal', tint=[(.012, .125, .030), (.080, .165, .018), (.008, .105, .070)], belly='metal', leg=(.016, .015, .014), fuzz=.8, face=(.18, .185, .165), wing='', fat=1.04),
 'FLY-03': dict(name='Horsefly', eye='bands', thorax='stripes', dust=(.115, .085, .056), dark=(.026, .017, .012), belly='horse', leg=(.060, .027, .011), fuzz=1.5, face=(.19, .155, .105), wing='_Horsefly', wide=1.16, head=1.20, long=1.0),
 'FLY-04': dict(name='Blue Bottle', eye=(.105, .012, .009), thorax='bluedust', tint=[(.018, .052, .20), (.028, .095, .24), (.034, .030, .155)], dust=(.075, .090, .125), dark=(.010, .014, .028), belly='metal', leg=(.015, .015, .016), fuzz=1, face=(.17, .072, .022), wing='', fat=1.12),
 'FLY-05': dict(name='Swarm Boss', eye=(.15, .010, .006), thorax='boss', dust=(.070, .052, .048), dark=(.013, .010, .011), belly='boss', leg=(.020, .013, .012), fuzz=1.8, face=(.15, .10, .075), wing='_Horsefly', fat=1.18, wide=1.10, legs=1.35),
 'FLY-06': dict(name='Queen', eye=(.17, .080, .011), thorax='queen', dust=(.10, .060, .085), dark=(.020, .010, .020), belly='queen', leg=(.045, .020, .026), fuzz=1.3, face=(.20, .12, .07), wing='_Queen', fat=1.30, wide=1.05, legs=1.25, plates=True),
}
def model(code):
    k = KINDS[code]; fat, wide, big = k.get('fat', 1), k.get('wide', 1), k.get('head', 1); thick = k.get('legs', 1); parts = []; tint = k.get('tint')
    def metal(p, s=0): a = fbm(p, 3.2, 3, s); return mix(mix(tint[0], tint[1], step(.45, .72, a)), tint[2], step(.52, .25, a))
    pores = lambda p, f=90: noise(p, f, 5)
    # ---- chest
    def chest(u, v, p, n):
        x, y, z = p[..., 0]/wide, p[..., 1], p[..., 2]; up = step(-.02, .07, z); g = fbm(p, 14, 4, 2); fine = pores(p, 120); ax = np.abs(x+.004*(fbm(p, 20, 2, 9)-.5))
        line = lambda at, w: 1-step(w*.55, w, np.abs(ax-at)); st = np.maximum(line(.030, .016)*step(-.13, -.07, y), line(.084, .021)*(1-.8*step(.020, .005, np.abs(y-.045))))*up
        suture = np.exp(-((y-.035-.25*ax)/.006)**2)*up*step(.02, .06, ax); side = 1-up; rough = .66-.12*fine; met = np.zeros_like(x); irid = np.zeros_like(x)
        if k['thorax'] == 'metal': c = metal(p)*(.75+.5*g)[..., None]; c = mix(c, (.05, .055, .045), .55*side*fbm(p, 9, 3, 4)); rough = .30+.16*fine+.10*side; met = .82-.35*side; irid = .9*up
        else:
            c = mix(np.array(k['dust'])*(.72+.56*g)[..., None], k['dark'], np.clip(st*(.80+.35*g), 0, 1)); c = mix(c, np.array(k['dust'])*.62, side*.65)
            if k['thorax'] in ('boss', 'queen'): c = mix(c, np.array((.24, .055, .022) if k['thorax'] == 'boss' else (.30, .16, .035)), step(.58, .74, fbm(p, 7, 4, 12))*.75); rough -= .20; met = .25*up; irid = .5*up
            if k['thorax'] == 'bluedust': met = .35*st+.12; irid = .4*up; rough -= .10
        h = .0040*g+.0016*fine-.0065*suture+.0014*st; c = c*(1-.55*suture)[..., None]; return c, rough, met, irid, h
    T = 1.0 if k['thorax'] != 'queen' else 1.06
    parts.append(Part('chest', 'chest', (0, .5, .5, .5), loft([(0, -.185), (.08, -.165), (.5, .015), (.92, .185), (1, .205)], [(0, .004), (.10, .080*wide), (.30, .142*wide*T), (.55, .160*wide*T), (.80, .122*wide), (.93, .068), (1, .004)],
        [(0, .004), (.10, .075), (.32, .134*T), (.58, .143*T), (.82, .098), (.94, .055), (1, .004)], [(0, .004), (.10, .070), (.32, .124), (.6, .130), (.85, .085), (.95, .045), (1, .004)], [(0, .015), (.5, 0), (1, -.012)], .94), chest, ((44, 32), (24, 16), (12, 8))))
    def shield(u, v, p, n): c, r, m, i, h = chest(u, v, p, n); return c*.9, r, m, i, h
    parts.append(Part('shield', 'chest', (.5, .375, .125, .125), ball((0, -.178, .062), (.082*wide, .066, .046)), shield, ((20, 12), (12, 6), None)))
    # ---- belly: rings of plates; the hind edge of each covers the next one
    B = 1.0 if k['belly'] != 'queen' else 1.0; L = -.60 if k['belly'] != 'queen' else -.70
    rings = [.0, .17, .37, .58, .77, .90, 1.0]
    def belly(u, v, p, n):
        w = 1-np.clip(v, 0, 1); x, y, z = p[..., 0]/(fat*wide), p[..., 1], p[..., 2]; up = step(-.05, .03, z); g = fbm(p, 11, 4, 21); fine = pores(p, 105); seg = np.zeros_like(w); part = np.zeros_like(w)
        for i in range(6): q = (w >= rings[i]) & (w < rings[i+1]); seg = np.where(q, i, seg); part = np.where(q, (w-rings[i])/(rings[i+1]-rings[i]), part)
        edge = step(.86, .97, part); h = .010*part-.0100*step(.965, 1, part)+.0030*g+.0014*fine; ax = np.abs(x); met = np.zeros_like(x); irid = np.zeros_like(x); rough = .58-.10*fine; mid = np.exp(-(ax/.020)**2); b = k['belly']
        if b == 'house':
            c = mix(np.array((.155, .115, .058))*(.65+.7*g)[..., None], (.036, .031, .025), step(.42, .60, .55*fbm(p*np.array([1, .7, 1]), 9, 3, 30)+.45*(.5+.5*np.sin(x*62)*np.cos(part*5.5)))*up*.80); c = mix(c, (.022, .02, .018), np.clip(mid*up+.70*edge*up, 0, 1)); c = mix(c, (.22, .155, .075), (1-up)*.55*step(4.5, 2.5, seg))
        elif b == 'metal': c = metal(p, 3)*(.70+.6*g)[..., None]; c = mix(c, (.012, .014, .02), .65*edge); met = .86-.25*edge; rough = .24+.15*fine; irid = np.ones_like(x)
        elif b == 'horse':
            c = mix(np.array((.21, .074, .016))*(.7+.6*g)[..., None], (.030, .022, .018), step(.052, .034, ax)*up); c = mix(c, (.040, .028, .022), step(1.6, 3.4, seg+part)*.85); tri = step(.030, .012, ax-.034*part)*step(.30, .75, part)*up; c = mix(c, (.25, .19, .12), tri*.72); c = mix(c, (.24, .18, .105), edge*.6); rough += .04
        elif b == 'boss': c = np.array((.035, .020, .019))*(.6+.8*g)[..., None]; c = mix(c, (.52, .17, .018), step(.55, .80, part)*(1-step(.93, .99, part))*(.70+.4*g)); c = mix(c, (.20, .045, .020), (1-up)*.7); rough = .36+.2*fine; irid = .5*up; met = .18*np.ones_like(x)
        else: c = np.array((.62, .36, .10))*(.62+.7*g)[..., None]; c = mix(c, (.10, .035, .040), step(.50, .20, part)*up*.9); c = mix(c, (.86, .52, .15), step(.72, .9, part)*(1-edge)*.6); rough = .30+.15*fine
        return c*(1-.5*step(.965, 1, part))[..., None], rough, met, irid, h
    q = 1.0 if k['belly'] != 'queen' else 1.12
    parts.append(Part('belly', ('belly', 'tail'), (.5, .5, .5, .5), loft([(0, L), (.06, L+.018), (.5, (L-.125)/2+.004), (1, -.125)], [(0, .003), (.05, .034*fat), (.20, .092*fat), (.45, .146*fat*wide*q), (.68, .160*fat*wide*q), (.88, .118*fat*wide), (1, .05)],
        [(0, .003), (.05, .026), (.20, .066*fat), (.45, .100*fat*q), (.68, .108*fat*q), (.9, .092), (1, .05)], [(0, .003), (.05, .028), (.20, .070*fat), (.45, .106*fat*q), (.70, .112*fat*q), (.9, .085), (1, .045)], [(0, -.050), (.4, -.030), (1, .0)]), belly, ((44, 40), (24, 20), (12, 9)),
        weights=lambda p: step(-.30, -.40, p[..., 1])))
    # ---- head
    hy, hs = .272, big
    def head(u, v, p, n):
        x, y, z = p[..., 0]/hs, p[..., 1]-hy, p[..., 2]; g = fbm(p, 22, 3, 41); fine = pores(p, 140); ax = np.abs(x); c = np.array(k['face'])*(.65+.7*g)[..., None]; front = step(.0, .04, y); brow = step(.036, .020, ax)*step(-.015, .015, z)
        c = mix(c, (.022, .018, .016), brow*.92); c = mix(c, np.array(k['face'])*.35, (1-front)*.7); c = mix(c, np.array(k['face'])*np.array((.8, .5, .35)), step(-.02, -.07, z)*.6); lun = np.exp(-(((ax-.026)/.007)**2))*step(.03, -.03, z)*front
        return c*(1-.6*lun)[..., None], .60-.12*fine, np.zeros_like(x), .15*front, .0028*g+.001*fine-.005*lun
    parts.append(Part('head', 'head', (0, .25, .25, .25), ball((0, hy, -.008), (.122*hs, .072, .108), .92), head, ((32, 22), (18, 12), (10, 6))))
    ex, er = .074*hs, (.070*hs, .078, .098)
    def eye(u, v, p, n):
        # Rows of small lenses, seen as a fine grain; the colour sits under a clear hard surface.
        b = v*62; r = np.floor(b); a2 = u*np.maximum(3, np.round(104*np.sin(math.pi*(r+.5)/62)))+.5*(r % 2); d = np.sqrt(((a2 % 1)-.5)**2+((b % 1)-.5)**2); lens = 1-step(.30, .56, d); g = fbm(p, 12, 3, 51); z = p[..., 2]
        if k['eye'] == 'bands': w = .5+.5*np.sin((z*1.0+.10*p[..., 1])*92); c = mix((.022, .105, .040), (.12, .030, .034), step(.42, .62, w)); irid = np.ones_like(z)
        else: c = np.array(k['eye'])*(.70+.6*g)[..., None]; irid = .25*np.ones_like(z)
        rim = step(.93, .99, np.abs(v*2-1)); c = c*(.55+.55*lens)[..., None]; return mix(c, (.05, .04, .035), rim*.6), .17+.12*(1-lens), np.zeros_like(z), irid, .0011*lens
    parts.append(Part('eye', 'head', (.25, .25, .25, .25), ball((ex, hy+.004, .010), er), eye, ((26, 20), (16, 10), (8, 6)), mirror=True))
    dark = np.array(k['leg'])
    def horn(tone=1., rough=.42, f=60.):
        def g(u, v, p, n): a = fbm(p, 18, 3, 61); b = noise(p, f, 62); return dark*tone*(.55+.9*a)[..., None], rough-.1*b, np.zeros_like(a), .1*np.ones_like(a), .0022*a+.0012*b
        return g
    pale = lambda col: (lambda u, v, p, n: (np.array(col)*(.7+.6*fbm(p, 16, 3, 71))[..., None], np.full(u.shape, .5), np.zeros(u.shape), np.zeros(u.shape), .002*fbm(p, 30, 2, 72)))
    # ---- feelers, mouth, balancers
    parts.append(Part('feeler', 'head', (.5, .3125, .0625, .0625), limb([(.018*hs, hy+.060, .022), (.022*hs, hy+.088, .012), (.024*hs, hy+.092, -.030)], [.008, .0125, .0115]), horn(1.6, .55), ((10, 8), (6, 4), None), mirror=True))
    parts.append(Part('arista', 'head', (.5625, .3125, .0625, .0625), limb([(.024*hs, hy+.094, -.002), (.045*hs, hy+.128, .016), (.070*hs, hy+.150, .040)], [.0036, .0020, .0008]), horn(1), ((5, 6), None, None), mirror=True))
    parts.append(Part('trunk', 'head', (.625, .375, .0625, .125), limb([(0, hy+.030, -.090), (0, hy+.052, -.128), (0, hy+.046, -.168)], [.026, .017, .015]), horn(1.8, .5), ((14, 10), (8, 5), None)))
    parts.append(Part('lip', 'head', (.6875, .375, .0625, .125), ball((0, hy+.050, -.176), (.028, .024, .012)), horn(2.4, .38, 150), ((16, 8), (8, 5), None)))
    parts.append(Part('lobe', 'chest', (.75, .375, .125, .125), ball((.112*wide, -.105, .058), (.044, .046, .012)), pale((.30, .265, .19)), ((14, 8), (8, 4), None), mirror=True))
    parts.append(Part('knob', 'chest', (.875, .375, .0625, .0625), limb([(.110*wide, -.120, .010), (.140*wide, -.140, .004), (.156*wide, -.150, .002)], [.004, .0045, .0125]), pale((.34, .27, .14)), ((8, 8), None, None), mirror=True))
    # ---- legs: the pose of the file is a fly that stands, the feet at z = -0.25
    f = thick; S = 1+.12*(thick > 1); foot = -.25
    J = {1: ((.072, .112, -.095), (.200, .205, -.012), (.268, .300, -.165), (.318, .392, foot)), 2: ((.090, .000, -.105), (.268, .010, .012), (.362, -.012, -.160), (.452, -.040, foot)), 3: ((.082, -.092, -.100), (.236, -.205, .004), (.322, -.352, -.160), (.372, -.480, foot))}
    lp = horn(1, .40)
    for i, (a, b, c, d) in J.items():
        a, b, c, d = (np.array(q)*np.array([wide, 1, 1]) for q in (a, b, c, d)); on = lambda p, q, x: q+(q-p)/np.linalg.norm(q-p)*x*f; m = (a+b)/2+np.array([0, 0, .012]); g = ((10, 9), (6, 5), (4, 3))
        parts.append(Part(f'thigh{i}', f'hip_{i}', (.5, .1875, .125, .125), limb([a*.8, a, m, on(a, b, .010)], [.017*f, .020*f, .0205*f, .0125*f]), lp, g, mirror=True))
        parts.append(Part(f'shin{i}', f'knee_{i}', (.625, .1875, .125, .125), limb([on(c, b, .008), (b+c)/2+np.array([.006, 0, .006]), on(b, c, .007)], [.0120*f, .0112*f, .0088*f]), lp, g, mirror=True))
        toe = [on(d, c, .007)*(t == 0)+(c*(t > 0))+(d-c)*t+np.array([0, 0, -.018*math.sin(math.pi*t)]) for t in (0, .35, .7, 1)]
        parts.append(Part(f'foot{i}', f'foot_{i}', (.75, .1875, .125, .125), limb(toe, [.0082*f, .0068*f, .0060*f, .0070*f]), lp, ((7, 10), (5, 5), (3, 3)), mirror=True))
        for s in (-1, 1): parts.append(Part(f'claw{i}{s}', f'foot_{i}', (.875, .1875, .0625, .0625), limb([d, d+np.array([.010+.007*s, .014 if i < 3 else -.014, .006]), d+np.array([.017+.012*s, .024 if i < 3 else -.024, -.006])], [.0040*f, .0030*f, .0010*f]), lp, ((5, 5), None, None), mirror=True))
    if k.get('plates'):
        def plate(u, v, p, n):
            g = fbm(p, 9, 4, 81); fine = pores(p, 80); y = p[..., 1]; r = np.sin(y*95+3*g); c = mix((.050, .020, .060), (.16, .050, .12), step(.4, .7, g)); c = mix(c, (.55, .33, .06), step(.80, .98, r)*.75); return c, .26+.14*fine, np.full(g.shape, .55), np.ones(g.shape), .006*g+.004*r+.001*fine
        parts.append(Part('plate', 'plate', (0, 0, .5, .25), ball((.070, -.345, .070), (.098, .215, .068), .85), plate, ((28, 22), (16, 12), (8, 6)), mirror=True))
    return k, parts, J
# ---------- hairs ----------
def bristles(code, k, parts, level):
    """Long bristles stand in rows where real flies have them, short ones cover the rest. Each is a thin bent cone."""
    if level == 2: return []
    r = np.random.default_rng(7); out = []; by = {p.name: p for p in parts}; z = k['fuzz']; S = 1.25 if code in ('FLY-05', 'FLY-06') else 1
    def on(name, u, v, length, lean, w=.0021, bone=None, side=1):
        p = by[name]; a = p.pos(np.array(u), np.array(v)); n = normals(p.pos, np.array(u), np.array(v)); mid = np.mean([p.pos(np.array(q), np.array(v)) for q in (0, .25, .5, .75)], 0); n = n if np.dot(n, a-mid) >= 0 else -n; d = n*(1-lean)+np.array([0, -1, .10])*lean; d /= np.linalg.norm(d); b = bone or (p.bone if isinstance(p.bone, str) else p.bone[1 if a[1] < -.35 else 0])
        out.append((a*np.array([side, 1, 1]), d*np.array([side, 1, 1]), length*S, w*S**.5, b+(('_L' if side < 0 else '_R') if p.mirror else ''), n*np.array([side, 1, 1])))
    for row, (du, ls) in enumerate(((.045, .085), (.105, .10), (.165, .085), (.22, .07))):      # u = .5 is the ridge of the back
        for v in np.linspace(.16, .86, 7 if level == 0 else 4):
            for s in (-1, 1): on('chest', .5+s*du, v+r.uniform(-.02, .02), ls*r.uniform(.8, 1.15), .42)
    for a in (-.13, -.05, .05, .13): on('shield', .5+a, .16, .125*r.uniform(.9, 1.1), .62)
    for v, n in ((.13, 9), (.27, 9), (.45, 7), (.64, 5)):
        for u in np.linspace(.26, .74, n if level == 0 else n//2+1): on('belly', u, v, .062*r.uniform(.7, 1.2)*(1.35 if v < .2 else 1), .60)
    for s in (-1, 1):
        for v, u in ((.55, .60), (.62, .57), (.70, .60), (.80, .66)): on('head', .5+s*(u-.5), v, .045, .05, .0017)
        for v in (.70, .78, .86): on('head', .5+s*.30, v, .040, -.15, .0017)
    if level == 0:
        for _ in range(int(230*z)): on('chest', r.uniform(.22, .78), r.uniform(.06, .95), r.uniform(.016, .034), .35, .0012)
        for _ in range(int(250*z)): on('belly', r.uniform(.12, .88), r.uniform(.05, .93), r.uniform(.014, .032), .62, .0012)
        for _ in range(int(70*z)): on('head', r.uniform(.05, .95), r.uniform(.1, .9), r.uniform(.010, .022), .1, .0010)
        for i in (1, 2, 3):
            for part, n, ln in (('thigh', 12, .024), ('shin', 16, .026), ('foot', 8, .012)):
                for _ in range(int(n*(1+.4*(z > 1)))):
                    u, v, q = r.uniform(0, 1), r.uniform(.2, .97), ln*r.uniform(.7, 1.4)
                    for s in (-1, 1): on(f'{part}{i}', u, v, q, .22, .0013, side=s)
    if code in ('FLY-05', 'FLY-06'):
        for v in (.42, .50, .58, .66):
            for s in (-1, 1): on('head', .5+s*.09*(1+3*abs(v-.5)), v, .080 if code == 'FLY-06' else .055, -.12, .0044)
    return out
# ---------- mesh ----------
class Build:
    def __init__(s): s.v, s.n, s.uv, s.f, s.w = [], [], [], [], {}
    def add(s, v, n, uv, f, w):
        k = sum(len(a) for a in s.v); s.v.append(v); s.n.append(n); s.uv.append(uv); s.f += [tuple(k+i for i in q) for q in f]
        for b, x in w.items(): s.w.setdefault(b, []).append((k, x))
    def object(s, name, mat):
        v, n, uv = map(np.concatenate, (s.v, s.n, s.uv)); me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], s.f); L = me.uv_layers.new(name='UVMap'); idx = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', idx); L.data.foreach_set('uv', uv[idx].astype(np.float32).ravel())
        me.shade_smooth(); me.normals_split_custom_set_from_vertices(n.tolist()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat)
        for b, l in s.w.items():
            g = o.vertex_groups.new(name=b)
            for k, x in l:
                for i, q in enumerate(x):
                    if q > .003: g.add([k+i], float(q), 'REPLACE')
        return o
def rows(p, nv):
    v = np.linspace(0, 1, nv+1)
    if p.bone.startswith(('hip', 'knee', 'foot')) if isinstance(p.bone, str) else False: v = np.concatenate([[0], np.linspace(.03, .97, nv-1), [1]])
    return v
def sheet(rect, u, v, size, pad=3): p = pad/size; return np.stack([rect[0]+p+u*(rect[2]-2*p), rect[1]+p+v*(rect[3]-2*p)], -1)
def mesh(code, k, parts, level, mat, size):
    b = Build()
    for p in parts:
        g = p.grid[level]
        if not g: continue
        nu, nv = g; U, V = np.meshgrid(np.linspace(0, 1, nu+1), rows(p, nv)); u, v = U.ravel(), V.ravel(); q = p.pos(u, v); n = normals(p.pos, u, v); uv = sheet(p.rect, u, v, size); W = nu+1
        faces = [(j*W+i, j*W+i+1, (j+1)*W+i+1, (j+1)*W+i) for j in range(nv) for i in range(nu)]
        # Outward faces: one test for the whole part is enough, the normal comes from the same formula.
        c = q.mean(0); away = np.mean(np.sum((q-c)*n, 1)); n = n if away > 0 else -n; a, d, e = q[faces[len(faces)//2+nu//2][0]], q[faces[len(faces)//2+nu//2][1]], q[faces[len(faces)//2+nu//2][2]]
        if np.dot(np.cross(d-a, e-a), n[faces[len(faces)//2+nu//2][0]]) < 0: faces = [f[::-1] for f in faces]
        for s in ((1, -1) if p.mirror else (1,)):
            m = np.array([s, 1, 1]); fs = faces if s > 0 else [f[::-1] for f in faces]; tail = ('_R' if s > 0 else '_L') if p.mirror and p.bone not in ('chest', 'head') else ''
            if isinstance(p.bone, tuple): t = p.weights(q); w = {p.bone[0]: 1-t, p.bone[1]: t}
            else: w = {p.bone+tail: np.ones(len(q))}
            b.add(q*m, n*m, uv, fs, w)
    spot = np.array([.9375+.03, .3125+.03])
    for a, d, ln, w, bone, nn in bristles(code, k, parts, level):
        if bone.startswith(('chest', 'head')): bone = bone.split('_')[0]
        x = np.cross(d, [.3, .2, 1.]); x /= np.linalg.norm(x); y = np.cross(d, x); mid = a+d*ln*.5-np.array([0, 0, ln*.05]); tip = a+d*ln+np.array([0, -ln*.10, -ln*.16]); a = a-d*.004; long = ln > .036
        ring = [(x*math.cos(t)+y*math.sin(t)) for t in (0, TAU/3, 2*TAU/3)]; v = [a+q*w for q in ring]+([mid+q*w*.7 for q in ring] if long else [])+[tip]; n = ring+(ring if long else [])+[d]
        f = [(i, (i+1) % 3, (i+1) % 3+3, i+3) for i in range(3)]+[(i+3, (i+1) % 3+3, 6) for i in range(3)] if long else [(i, (i+1) % 3, 3) for i in range(3)]
        b.add(np.array(v), np.array(n), np.tile(spot, (len(v), 1)), f, {bone: np.ones(len(v))})
    return b.object(f'Body{level}', mat)
# ---------- pictures ----------
def save(path, a, color, alpha=False):
    h, w = a.shape[:2]; i = bpy.data.images.new('x', w, h, alpha=alpha); i.colorspace_settings.name = 'sRGB' if color else 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED' if not color else 'STRAIGHT'; q = np.ones((h, w, 4), np.float32); q[..., :a.shape[2]] = np.clip(a, 0, 1)
    if color: c = q[..., :3]; q[..., :3] = np.where(c <= .0031308, c*12.92, 1.055*np.power(np.maximum(c, 1e-6), 1/2.4)-.055)
    i.pixels.foreach_set(q.ravel()); i.filepath_raw = path; i.file_format = 'PNG'; i.save(); return i
def paint(parts, size, dark):
    col = np.ones((size, size, 3))*np.array(dark)*.8; nor = np.ones((size, size, 3))*np.array([.5, .5, 1]); mask = np.ones((size, size, 4))*np.array([0, 1, .1, .55]); done = set()
    for p in parts:
        if p.rect in done: continue
        done.add(p.rect); x0, y0, w, h = (int(round(c*size)) for c in p.rect); pad = 3/size; U = ((np.arange(w)+.5)/size-pad)/(p.rect[2]-2*pad); V = ((np.arange(h)+.5)/size-pad)/(p.rect[3]-2*pad); u, v = np.meshgrid(U, V); v = np.clip(v, 0, 1); q = p.pos(u, v); n = normals(p.pos, u, v)
        if np.mean(np.sum((q-q.reshape(-1, 3).mean(0))*n, -1)) < 0: n = -n
        c, rough, met, irid, ht = p.paint(u, v, q, n)
        d = lambda a, ax: np.gradient(a, axis=ax); lu = np.linalg.norm(np.gradient(q, axis=1), axis=-1)+2e-4; lv = np.linalg.norm(np.gradient(q, axis=0), axis=-1)+2e-4; N = np.stack([-d(ht, 1)/lu, -d(ht, 0)/lv, np.ones_like(ht)], -1)*np.array([1.15, 1.15, 1]); N /= np.linalg.norm(N, axis=-1, keepdims=True)
        low = ht.copy(); r = max(2, size//256)
        for ax in (0, 1): low = sum(np.roll(low, s, ax) for s in range(-r, r+1))/(2*r+1)
        ao = np.clip(1-np.maximum(0, low-ht)*170, .35, 1)*np.clip(.80+.30*n[..., 2], .55, 1); s = (slice(y0, y0+h), slice(x0, x0+w)); col[s] = np.clip(c, 0, 1); nor[s] = N*.5+.5; mask[s] = np.stack([met, ao, irid, 1-rough], -1)
    return col, nor, mask
WX = [(0, .0), (.10, .035), (.30, .050), (.60, .046), (.82, .020), (.95, -.038), (1, -.085)]; WY = [(0, -.02), (.06, -.10), (.18, -.165), (.42, -.205), (.68, -.200), (.88, -.150), (1, -.085)]
def wing_uv(x, y): return (x+.02)/.72, (y+.24)/.32
def wing_picture(out, name, size=1024):
    """Left half: the wing with its veins. Right half: the same wing as the eye sees it at two hundred beats a second."""
    h = size//2; X, Y = np.meshgrid((np.arange(h)+.5)/h*.72-.02, (np.arange(h)+.5)/h*.32-.24); p = np.stack([X, Y, X*0], -1); f, b = curve([(x*.64, y) for x, y in WX]), curve([(x*.64, y) for x, y in WY]); inside = np.minimum(f(X)-Y, Y-b(X)); inside = np.where((X < 0) | (X > .64), -1, inside); a = step(0, .004, inside)
    def dist(pts):
        d = np.full(X.shape, 9.); P = np.array(pts); t = np.linspace(0, 1, 28); C = np.stack([curve([(i/(len(P)-1), P[i, k]) for i in range(len(P))])(t) for k in (0, 1)], -1)
        for (x0, y0), (x1, y1) in zip(C[:-1], C[1:]): L = (x1-x0)**2+(y1-y0)**2+1e-12; s = np.clip(((X-x0)*(x1-x0)+(Y-y0)*(y1-y0))/L, 0, 1); d = np.minimum(d, np.hypot(X-x0-s*(x1-x0), Y-y0-s*(y1-y0)))
        return d
    lines = [([(0, 0), (.10, .028), (.22, .040), (.40, .040)], .0040), ([(0, -.005), (.14, .012), (.30, .026), (.50, .020)], .0032), ([(.02, -.012), (.20, -.012), (.40, -.004), (.60, -.028)], .0030), ([(.03, -.018), (.20, -.040), (.38, -.046), (.50, -.060), (.545, -.036), (.60, -.034)], .0028), ([(.03, -.026), (.18, -.076), (.33, -.120), (.43, -.180)], .0026), ([(.02, -.034), (.11, -.094), (.17, -.150)], .0022), ([(.255, -.010), (.262, -.041)], .0022), ([(.385, -.047), (.350, -.127)], .0022), ([(.10, -.026), (.115, -.052)], .002)]
    vein = np.zeros(X.shape)
    for pts, w in lines: vein = np.maximum(vein, 1-step(w*.35, w, dist(pts)))
    vein = np.maximum(vein, (1-step(.0015, .0060, inside))*(inside > 0)*np.where(Y > -.04, 1, .55)); g = fbm(p, 16, 4, 91); film = noise(p, 7, 92)*2.2+X*3
    tint, brown, clear = {'': ((.42, .40, .34), (.055, .036, .022), .20), '_Horsefly': ((.21, .16, .11), (.040, .025, .016), .40), '_Queen': ((.40, .22, .08), (.10, .040, .030), .38)}[name]
    shine = np.stack([.5+.5*np.cos(TAU*(film+s)) for s in (0, .33, .67)], -1); c = mix(np.array(tint)*(.75+.5*g)[..., None], np.array(tint)*.5+.5*shine, .16); o = clear*(.8+.5*g)+.16*np.exp(-X*14)
    if name == '_Horsefly': s = step(.52, .66, fbm(p, 9, 3, 95)+.10*step(.30, .42, X)); c = mix(c, (.045, .030, .022), s*.8); o = o+.30*s
    c = mix(c, brown, vein); o = np.clip(np.maximum(o, vein*.92), 0, 1)*a
    s = sum(np.roll(o, (i*size//170, j*size//256), (0, 1)) for i in range(-3, 4) for j in range(-2, 3))/35; blur = mix(np.array(tint)*.55+.12, np.array(brown), .35*np.ones(X.shape)); sheet_ = np.zeros((h, size, 4)); sheet_[:, :h] = np.dstack([c, o]); sheet_[:, h:] = np.dstack([blur, np.clip(s*.62*step(0, .10, X), 0, 1)]); return save(os.path.join(out, f'Wing{name}.png'), sheet_, True, True)
def wings(mat, wide):
    """Both wings, spread. Blur: the fan that a beating wing draws (u from 1 to 2 along the wing, v through the beat) and its soft shape from above."""
    f, b = curve(WX), curve(WY); r = []
    base = np.array([.098*wide, .030, .112])
    def one(n, m, half, roll=0.):
        T, S = np.meshgrid(np.linspace(0, 1, n+1), np.linspace(0, 1, m+1)); t, s = T.ravel(), S.ravel(); x = t*.64; y = b(t)+(f(t)-b(t))*s; z = .006*np.sin(s*13+t*2)*(1-t)*np.minimum(1, t*6)-.030*t*t; q = np.stack([x, y, z], -1); u, v = wing_uv(x, y); uv = np.stack([(u+half)*.5, v], -1)
        a, sw = math.radians(roll), math.radians(-7); R = np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]]); Q = np.array([[math.cos(sw), -math.sin(sw), 0], [math.sin(sw), math.cos(sw), 0], [0, 0, 1]]); q = q@Q.T@R.T+base; W = n+1; return q, uv, [(j*W+i, j*W+i+1, (j+1)*W+i+1, (j+1)*W+i) for j in range(m) for i in range(n)]
    for name, bone in (('Wing', 'wing'), ('Blur', None)):
        B = Build()
        for side in (1, -1):
            for roll in ((0,) if bone else (-24, 4, 32)):
                q, uv, fc = one(*((18, 8) if bone else (6, 3)), 0 if bone else 1, roll); m = np.array([side, 1, 1]); B.add(q*m, np.tile([0., 0., 1.], (len(q), 1)), uv, fc, {(bone+('_R' if side > 0 else '_L')) if bone else 'chest': np.ones(len(q))})
        if not bone:
            for side in (1, -1):
                for s in (.22, .52, .82):
                    n, m = 9, 14; T, A = np.meshgrid(np.linspace(0, 1, n+1), np.linspace(-46, 54, m+1)); t, a = T.ravel(), np.radians(A.ravel()); x = t*.64; y = b(t)+(f(t)-b(t))*s
                    q = np.stack([x*np.cos(a), y, x*np.sin(a)], -1)+base; uv = np.stack([1+t*.98+.01, (A.ravel()+46)/100], -1); W = n+1
                    B.add(q*np.array([side, 1, 1]), np.tile([0., 1., 0.], (len(q), 1)), uv, [(j*W+i, j*W+i+1, (j+1)*W+i+1, (j+1)*W+i) for j in range(m) for i in range(n)], {'chest': np.ones(len(q))})
        r.append(B.object(name, mat))
    return r, base
def skeleton(J, k, base):
    arm = bpy.data.armatures.new('Skeleton'); ob = bpy.data.objects.new('Skeleton', arm); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active = ob; bpy.ops.object.mode_set(mode='EDIT'); wide = k.get('wide', 1)
    def bone(n, a, parent=None):
        b = arm.edit_bones.new(n); b.head = Vector(a); b.tail = Vector(a)+Vector((0, .06, 0)); b.align_roll(Vector((0, 0, 1))); b.use_deform = True
        if parent: b.parent = arm.edit_bones[parent]
    bone('chest', (0, 0, 0)); bone('head', (0, .205, -.005), 'chest'); bone('belly', (0, -.15, .0), 'chest'); bone('tail', (0, -.35, -.02), 'belly')
    for s, t in ((1, '_R'), (-1, '_L')):
        for i, (a, b, c, d) in J.items():
            for n, q, p in ((f'hip_{i}', a, 'chest'), (f'knee_{i}', b, f'hip_{i}'+t), (f'foot_{i}', c, f'knee_{i}'+t)): bone(n+t, (q[0]*wide*s, q[1], q[2]), p)
        bone('wing'+t, (base[0]*s, base[1], base[2]), 'chest')
        if k.get('plates'): bone('plate'+t, (.030*s, -.15, .085), 'belly')
    bpy.ops.object.mode_set(mode='OBJECT'); return ob
# ---------- the nest ----------
def nest(size):
    r = np.random.default_rng(3); pits = []
    for i in range(26): a = i*2.39996; h = .10+.78*((i+.5)/26); q = math.sqrt(max(0, 1-(h-.05)**2)); pits.append(np.array([math.cos(a)*q, math.sin(a)*q, h])/math.hypot(q, h)*1.0)
    wide = r.uniform(.13, .24, 26)
    def holes(d): return np.max(np.stack([1-step(w*.55, w, np.linalg.norm(d-p, axis=-1)) for p, w in zip(pits, wide)], 0), 0)
    def pos(u, v):
        a = TAU*u; b = np.clip(v, 0, 1)*math.pi*.62; d = np.stack([np.cos(a)*np.sin(b), np.sin(a)*np.sin(b), np.cos(b)], -1); w = fbm(d, 2.1, 3, 5); layer = np.abs(((d[..., 2]*5.5+w*2.6) % 1)-.5)*2; R = .40+.15*w+.022*layer-.105*holes(d); q = d*R[..., None]; q[..., 2] = q[..., 2]*.92-.02; return q
    def look(u, v, p, n):
        d = p-np.array([0, 0, -.02]); d = d/np.array([1, 1, .92]); d /= np.linalg.norm(d, axis=-1, keepdims=True)+1e-9; w = fbm(d, 2.1, 3, 5); o = holes(d); layer = np.abs(((d[..., 2]*5.5+w*2.6) % 1)-.5)*2; g = fbm(d, 14, 5, 6); fib = noise(d*np.array([1, 1, 5]), 26, 7)
        c = mix((.20, .135, .078), (.44, .335, .205), np.clip(layer*.6+g*.7-.2, 0, 1)); c = mix(c, (.10, .062, .036), step(.60, .75, fbm(d, 5, 3, 8))*.6); c = mix(c, (.012, .007, .005), step(.45, .9, o)); wet = step(.15, .5, o)*(1-step(.6, .95, o)); c = mix(c, (.16, .045, .020), wet*.7); return c, .86-.45*wet, np.zeros(g.shape), np.zeros(g.shape), .010*g+.006*fib+.004*layer
    return [Part('nest', 'chest', (0, 0, 1, 1), pos, look, ((96, 60), (48, 28), (22, 13)))]
# ---------- a look in Blender ----------
def material(name, pics, film=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; L = t.links; n = [t.nodes.new('ShaderNodeTexImage') for _ in pics]
    for a, i in zip(n, pics): a.image = i
    L.new(n[0].outputs[0], b.inputs['Base Color'])
    if film: L.new(n[0].outputs[1], b.inputs['Alpha']); b.inputs['Roughness'].default_value = .16; b.inputs['Specular IOR Level'].default_value = .8; b.inputs['Thin Film Thickness'].default_value = 420; return m
    s = t.nodes.new('ShaderNodeSeparateColor'); L.new(n[2].outputs[0], s.inputs[0]); L.new(s.outputs[0], b.inputs['Metallic']); q = t.nodes.new('ShaderNodeMath'); q.operation = 'SUBTRACT'; q.inputs[0].default_value = 1; L.new(n[2].outputs[1], q.inputs[1]); L.new(q.outputs[0], b.inputs['Roughness'])
    z = t.nodes.new('ShaderNodeNormalMap'); L.new(n[1].outputs[0], z.inputs[1]); L.new(z.outputs[0], b.inputs['Normal']); o = t.nodes.new('ShaderNodeMath'); o.operation = 'MULTIPLY'; o.inputs[1].default_value = 380; L.new(s.outputs[2], o.inputs[0]); L.new(o.outputs[0], b.inputs['Thin Film Thickness']); b.inputs['Coat Weight'].default_value = .12; b.inputs['Coat Roughness'].default_value = .25; return m
def one(code, out, shots, size):
    t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); os.makedirs(out, exist_ok=True)
    if code == 'FLY-07': k, parts, J = dict(name='Nest', fuzz=0), nest(size), None
    else: k, parts, J = model(code)
    pics = [save(os.path.join(out, f'{code}_{n}.png'), a, n == 'BaseColor', n == 'Mask') for n, a in zip(('BaseColor', 'Normal', 'Mask'), paint(parts, size, k.get('leg', (.1, .1, .1))))]; mat = material(code, pics)
    global bristles; keep = bristles
    if J is None: bristles = lambda *a: []
    bodies = [mesh(code, k, parts, i, mat, size) for i in range(3)]; bristles = keep; every = list(bodies)
    if J:
        film = bpy.data.materials.new('film'); w = os.path.join(out, f"Wing{k['wing']}.png"); film = material('film', [bpy.data.images.load(w)], True); W, base = wings(film, k.get('wide', 1)); arm = skeleton(J, k, base); every += W
        for o in every: o.parent = arm; m = o.modifiers.new('rig', 'ARMATURE'); m.object = arm
        every.append(arm)
    else:
        for o in every: o.vertex_groups.clear()
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in every]
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, code+'.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, mesh_smooth_type='OFF', use_tspace=False, bake_anim=False, path_mode='STRIP')
    tri = [sum(len(p.vertices)-2 for p in o.data.polygons) for o in bodies]; print('INSECT', code, k['name'], 'triangles', tri, f'{time.time()-t0:.0f}s', flush=True)
    if shots == '-': return bodies, every
    os.makedirs(shots, exist_ok=True); sc = bpy.context.scene; sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'weapons')); import build; build.gpu(sc, 12); sc.render.resolution_x, sc.render.resolution_y = 960, 640
    for o in bodies[1:]: o.hide_render = True
    if J: W[1].hide_render = True; pose_rest(arm)
    build.area((1.2, 1.6, 2.2), (0, 0, 0), 1.4, 62, (1, .97, .93)); build.area((-2, .4, 1.2), (0, 0, 0), 1.0, 34, (.82, .9, 1)); build.area((.4, -2, 1.4), (0, 0, 0), 1.2, 46, (.9, .95, 1)); build.world((.72, .74, .77), .55)
    for n, d, s in (('q', (.75, 1, .62), 1.25), ('top', (.02, .05, 1), 1.25), ('face', (.28, 1, .12), .62)): build.camera(Vector((0, .02 if n != "face" else .22, -.02)), d, 85, s, 0, 1.0); sc.render.filepath = os.path.join(shots, f'{code}-{n}.png'); bpy.ops.render.render(write_still=True)
    print('SHOTS', code, f'{time.time()-t0:.0f}s', flush=True); return bodies, every
def pose_rest(arm):
    """Wings on the back, as Fly.cs puts them on a fly that sits."""
    for s, t in ((1, '_R'), (-1, '_L')):
        b = arm.pose.bones['wing'+t]; b.rotation_mode = 'QUATERNION'; R = Matrix.Rotation(math.radians(-64*s), 4, 'Z') @ Matrix.Rotation(math.radians(3), 4, 'X') @ Matrix.Rotation(math.radians(-6*s), 4, 'Y'); r = b.bone.matrix_local.to_3x3().to_4x4(); b.rotation_quaternion = (r.inverted() @ R @ r).to_quaternion()
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--')+1:]
    if a[0] == 'wings': bpy.ops.wm.read_factory_settings(use_empty=True); os.makedirs(a[1], exist_ok=True); [wing_picture(a[1], n) for n in ('', '_Horsefly', '_Queen')]
    else:
        for c in a[3:]: one(c, a[0], a[1], int(a[2]))
