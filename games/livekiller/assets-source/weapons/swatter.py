"""LK-W00, the fly swatter: blender -b --factory-startup -P swatter.py -- ASSET_DIR SHOT_DIR [--keep]
Own model of LostByte: a perforated head of thin plastic with a rim and ribs, a rod and a rubber handle. The right glove and the skeleton are the common ones."""
import sys, os, json, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh, numpy as np, kit, build, hands, export as ex
from mathutils import Vector, Matrix
S = kit.S; LEN, WIDE, HIGH = 520, 112, 136      # millimetres: the head begins at x = 0, the handle ends at x = LEN
W = {'id': 'LK-W00', 'publicName': 'Fly Swatter', 'moving': {}, 'hold': {'trigger': [430, 0], 'left': ['cup'], 'sight': [430, 0], 'muzzle': [HIGH/2, 0], 'eject': [300, 0]}}
def material(name, color, rough, bump=0, scale=30, vary=.06):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; L = t.links
    co = t.nodes.new('ShaderNodeTexCoord'); n = t.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = 8; L.new(co.outputs['Object'], n.inputs['Vector'])
    big = t.nodes.new('ShaderNodeTexNoise'); big.inputs['Scale'].default_value = scale*.09; big.inputs['Detail'].default_value = 5; L.new(co.outputs['Object'], big.inputs['Vector'])
    r = t.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = .35; r.color_ramp.elements[1].position = .68
    r.color_ramp.elements[0].color = (*[c*(1-vary*2.4) for c in color], 1); r.color_ramp.elements[1].color = (*[min(1, c*(1+vary)) for c in color], 1)
    L.new(big.outputs[0], r.inputs[0]); L.new(r.outputs[0], b.inputs['Base Color'])
    q = t.nodes.new('ShaderNodeMapRange'); q.inputs[3].default_value = rough-.10; q.inputs[4].default_value = rough+.12; L.new(n.outputs[0], q.inputs[0]); L.new(q.outputs[0], b.inputs['Roughness'])
    if bump: u = t.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value = bump; u.inputs['Distance'].default_value = .02; L.new(n.outputs[0], u.inputs['Height']); L.new(u.outputs[0], b.inputs['Normal'])
    return m
def mesh(name, v, f, mat, smooth=40):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(c*S for c in p) for p in v], [], f); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.02*S); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(smooth)
    for p in bm.faces: p.smooth = True
    bm.to_mesh(me); bm.free(); return o
def tube(name, path, mat, n=20, smooth=40):
    """path: x, y, z, half width along y, half height along z, squareness."""
    v, f = [], []
    for x, y, z, a, b, e in path:
        for i in range(n):
            t = 2*math.pi*(i+.5)/n; c, s = math.cos(t), math.sin(t); v.append((x, y+a*math.copysign(abs(c)**e, c), z+b*math.copysign(abs(s)**e, s)))
    for k in range(len(path)-1):
        for i in range(n): f.append((k*n+i, k*n+(i+1) % n, (k+1)*n+(i+1) % n, (k+1)*n+i))
    f.append(tuple(range(n))); f.append(tuple(range((len(path)-1)*n, len(path)*n))); return mesh(name, v, f, mat, smooth)
def net(mat, cell=9.4, hole=3.3, thick=1.7):
    v, f = [], []; nx, ny = int(HIGH/cell), int(WIDE/cell); x0, y0 = HIGH/2-nx*cell/2, -ny*cell/2; m = 8
    square = [(-.5, 0), (-.5, -.5), (0, -.5), (.5, -.5), (.5, 0), (.5, .5), (0, .5), (-.5, .5)]
    for i in range(nx):
        for j in range(ny):
            cx, cy = x0+(i+.5)*cell, y0+(j+.5)*cell
            if i in (0, nx-1) and j in (0, ny-1): continue
            k = len(v); taper = 1-.13*(cx/HIGH)
            ring = [(cx+hole*math.cos(math.pi+t*math.pi/4), cy+hole*math.sin(math.pi+t*math.pi/4)) for t in range(m)]
            ring2 = [(cx+(hole+.55)*math.cos(math.pi+t*math.pi/4), cy+(hole+.55)*math.sin(math.pi+t*math.pi/4)) for t in range(m)]
            sq = [(cx+a*cell, cy+b*cell) for a, b in square]
            for z, r in ((thick/2, ring), (thick/2+.35, ring2), (thick/2, sq), (-thick/2, ring), (-thick/2-.35, ring2), (-thick/2, sq)): v += [(x, y*taper, z) for x, y in r]
            for t in range(m):
                u = (t+1) % m
                for a, b in ((0, 1), (1, 2), (5, 4), (4, 3), (3, 0)): f.append((k+a*m+t, k+a*m+u, k+b*m+u, k+b*m+t))
    return mesh('Net', v, f, mat, 50)
def rim(mat):
    pts = []; r = 15
    for cx, cy, a in ((r, WIDE/2-r, 90), (r, -WIDE/2+r, 180), (HIGH-r, -WIDE/2+r, 270), (HIGH-r, WIDE/2-r, 0)):
        for i in range(8): t = math.radians(a+90*i/7); x, y = cx+r*math.cos(t), cy+r*math.sin(t); pts.append((x, y*(1-.13*(x/HIGH))))
    v, f = [], []; n = len(pts); sec = [(-2.6, 1.2), (-1.7, 2.3), (1.7, 2.3), (2.6, 1.2), (2.6, -1.2), (1.7, -2.3), (-1.7, -2.3), (-2.6, -1.2)]
    for i, (x, y) in enumerate(pts):
        a, b = Vector(pts[i-1]), Vector(pts[(i+1) % n]); d = (b-a).normalized(); s = Vector((d.y, -d.x))
        for u, z in sec: v.append((x+s.x*u, y+s.y*u, z))
    for i in range(n):
        for k in range(8): f.append((i*8+k, i*8+(k+1) % 8, ((i+1) % n)*8+(k+1) % 8, ((i+1) % n)*8+k))
    return mesh('Rim', v, f, mat)
def model():
    # The palette of the game: warm red plastic, dark rubber.
    red = material('plastic', (.33, .014, .009), .40, .05, 26); rubber = material('grip', (.020, .021, .023), .74, .35, 70); obs = [net(red), rim(red)]
    # Ribs that carry the head: the middle one goes into the rod, two lean to the corners.
    obs.append(tube('Spine', [(8, 0, 1.4, 1.0, 1.4, .8), (70, 0, 1.6, 1.7, 2.2, .8), (126, 0, .8, 3.4, 3.2, .8), (150, 0, 0, 5.2, 3.6, .8), (172, 0, 0, 4.6, 3.6, .8)], red, 12))
    for s in (-1, 1): obs.append(tube('Rib', [(64, s*40, 1.3, .9, 1.2, .8), (112, s*17, 1.4, 1.4, 1.8, .8), (152, s*2.5, .4, 2.0, 2.6, .8)], red, 10))
    obs.append(tube('Neck', [(128, 0, 0, 15, 2.2, .6), (140, 0, 0, 10, 3.2, .7), (158, 0, 0, 5.8, 3.9, .8), (180, 0, 0, 4.4, 3.7, .9)], red, 20))
    obs.append(tube('Rod', [(168, 0, 0, 4.5, 3.6, .9), (260, 0, 0, 4.1, 3.4, 1), (352, 0, 0, 4.6, 3.9, 1), (372, 0, 0, 6.4, 5.6, 1)], red, 18))
    path = [(364, 0, 0, 6.8, 6.0, 1), (367, 0, 0, 9.2, 8.0, 1), (372, 0, 0, 9.9, 8.7, 1)]
    for i in range(15): x = 378+i*8; w = 9.4+1.5*math.sin(math.pi*i/14); path += [(x, 0, 0, w, w*.88, 1), (x+2, 0, 0, w+.95, w*.88+.9, 1), (x+4.4, 0, 0, w+.95, w*.88+.9, 1), (x+6, 0, 0, w, w*.88, 1)]
    path += [(500, 0, 0, 10.4, 9.0, 1), (512, 0, 0, 10.0, 8.4, 1), (518, 0, 0, 7.6, 6.2, 1), (LEN, 0, 0, 4.0, 3.2, 1)]
    obs.append(tube('Grip', path, rubber, 26))
    ring = []; v, f = [], []      # a loop for a hook
    for i in range(18):
        t = 2*math.pi*i/18; c = Vector((LEN+9+11*math.cos(t), 0, 11*math.sin(t)))
        for k in range(8): u = 2*math.pi*k/8; d = Vector((math.cos(t), 0, math.sin(t))); v.append(tuple(c+d*2.0*math.cos(u)+Vector((0, 2.0*math.sin(u), 0))))
    for i in range(18):
        for k in range(8): f.append((i*8+k, i*8+(k+1) % 8, ((i+1) % 18)*8+(k+1) % 8, ((i+1) % 18)*8+k))
    obs.append(mesh('Loop', v, f, red)); return obs
def main(out, shots, keep):
    t0 = time.time(); sc = bpy.context.scene
    for o in list(sc.objects): bpy.data.objects.remove(o)
    build.gpu(sc, 16); sc.render.fps = ex.FPS; d = os.path.join(out, W['id']); os.makedirs(d, exist_ok=True); obs = model()
    M = ex.space(W['hold']['trigger']); vs, fs = [], []
    for o in obs: k = len(vs); vs += [v.co/S for v in o.data.vertices]; fs += [tuple(k+i for i in p.vertices) for p in o.data.polygons]
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromPolygons(vs, fs)
    # The usual grasp of a pistol, turned so that its grip is the handle: the thumb looks to the head, the elbow is behind and above until the hand lifts the net.
    turn = Matrix.Rotation(math.radians(-90), 3, 'Y'); T = turn @ Vector((0, 0, 1)); F = turn @ Vector((-1, 0, 0)); N = Vector((0, -1, 0)); tilt = Matrix.Rotation(math.radians(-14), 3, T)
    r = hands.Hand('R', Vector((436, 25, 0))-F*3, tilt @ F, tilt @ N, tuple(turn @ Vector((.80, .24, -.55)))); hands.seat(r, bvh, []); hands.close(r, bvh, []); deep = round(hands.depth(r, bvh), 1)
    print('GRASP', T, F, deep, flush=True)
    ex.PIV.clear(); ex.PIV.update({n: Vector() for n in ('mag', 'slide', 'trigger', 'cylinder', 'hammer')}); ex.PALM.clear()
    for o in obs: o.vertex_groups.new(name='weapon').add(range(len(o.data.vertices)), 1, 'REPLACE')
    body = hands.join(obs, W['id']+'_Mesh'); ex.triangulate_kept(body); ex.unwrap(body); imgs = ex.made(d, W['id']) if keep else ex.bake(body, d, W['id'], 2048); body.data.transform(M @ Matrix.Scale(1/S, 4))
    body.data.materials.clear(); body.data.materials.append(ex.baked(W['id'], imgs))
    for p in body.data.polygons: p.material_index = 0
    g = ex.gloves(os.path.join(out, 'Hands')); left = {v.index for v in g.vertex_groups if v.name.endswith('_L')}; bm = bmesh.new(); bm.from_mesh(g.data); dl = bm.verts.layers.deform.active
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if sum(w for i, w in v[dl].items() if i in left) > .5], context='VERTS'); bm.to_mesh(g.data); bm.free()
    # A blow stretches the arm forward: the sleeve is long enough to leave the picture.
    rest = ex.REST['R']; w0, e = rest.wrist()*.001, rest.elbow
    for v in g.data.vertices:
        t = (v.co-w0).dot(e)
        if t > .10: v.co += e*(t-.10)*3.4
    arm, pose = ex.rig(W, (r,), M)
    for o in (body, g): o.parent = arm; m = o.modifiers.new('rig', 'ARMATURE'); m.object = arm
    ps = ex.Poser(arm, pose, M); ps.ang = r.ang; acts, H0 = ex.clips(ps, W, M, {}); arm.animation_data.action = acts[0]; sc.frame_set(0)
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in (arm, body, g)]
    bpy.ops.export_scene.fbx(filepath=os.path.join(d, W['id']+'.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, use_armature_deform_only=False, mesh_smooth_type='FACE', use_tspace=True, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_use_all_bones=True, bake_anim_simplify_factor=.2, path_mode='STRIP')
    info = {'id': W['id'], 'publicName': W['publicName'], 'triangles': ex.tris(body), 'hands': ex.tris(g), 'bones': len(arm.data.bones), 'overlapMm': deep}; json.dump(info, open(os.path.join(d, W['id']+'.json'), 'w', newline='\n'), indent=1)
    os.makedirs(shots, exist_ok=True); sc.cycles.samples = 24; sc.render.resolution_x, sc.render.resolution_y = 960, 540
    at = M @ Vector((W['hold']['trigger'][0], 0, 0))+Vector((-.055, -.46, -.12)); build.area(at+Vector((.5, -.7, 1)), at, .8, 40, (1, .97, .93)); build.area(at+Vector((-.8, .5, .6)), at, .6, 24, (.8, .9, 1)); build.world((.6, .63, .68), .5)
    for n, a, dr, s in (('hand', at, (-.75, .55, .55), .30), ('tips', at, (1, -.3, .1), .30), ('all', at+Vector((0, -.17, 0)), (1, -.5, .8), .66), ('top', at+Vector((0, -.3, 0)), (.1, .2, 1), .34)): build.camera(a, dr, 60, s, 0, 1); sc.render.filepath = os.path.join(shots, f'W00-{n}.png'); bpy.ops.render.render(write_still=True)
    print('ASSET', json.dumps(info), f'{time.time()-t0:.0f}s', flush=True)
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--')+1:]; main(a[0], a[1], '--keep' in a)
