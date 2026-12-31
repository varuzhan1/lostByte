# The pictures of the thirty missions of the campaign. Own scenes; the flies FLY-01...06 and the nests N01...03 are the approved models.
# blender -b --factory-startup -P missions.py -- STUDIO OUT WIDTH SAMPLES [id ...]
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from insect import *
W,SAMPLES,ONLY=int(args[2]),int(args[3]),args[4:]
R=math.radians
ACTIONS={1:('FLY-02','GreenBottle_InPlace'),2:('FLY-02','GreenBottle_InPlace'),3:('FLY-03','Horsefly_InPlace'),4:('FLY-04','BlueBottle_InPlace'),5:('FLY-05','SwarmBoss_InPlace'),6:('FLY-06','Queen_InPlace')}
kinds={}
lamp_=area
def area(*a,**k): o=lamp_(*a,**k); o.visible_camera=False; return o
def reset():
    kinds.clear(); bpy.ops.wm.read_factory_settings(use_empty=True)
    try: bpy.ops.preferences.addon_enable(module='cycles')
    except Exception: pass
def tint(m,color,part,rough=None,metallic=None,head=False):
    t=m.node_tree; b=t.nodes['Principled BSDF']; s=b.inputs['Base Color']; mix=t.nodes.new('ShaderNodeMix'); mix.data_type='RGBA'; mix.inputs['Factor'].default_value=part
    if not head:
        c=t.nodes.new('ShaderNodeTexCoord'); x=t.nodes.new('ShaderNodeSeparateXYZ'); g=t.nodes.new('ShaderNodeMapRange'); g.inputs['From Min'].default_value=.30; g.inputs['From Max'].default_value=.22; g.inputs['To Max'].default_value=part
        t.links.new(c.outputs['Object'],x.inputs[0]); t.links.new(x.outputs['Y'],g.inputs['Value']); t.links.new(g.outputs[0],mix.inputs['Factor'])
    if s.links: t.links.new(s.links[0].from_socket,mix.inputs['A'])
    mix.inputs['B'].default_value=(*color,1); t.links.new(mix.outputs['Result'],s)
    for n,v in (('Roughness',rough),('Metallic',metallic)):
        if v is not None:
            for l in list(b.inputs[n].links): t.links.remove(l)
            b.inputs[n].default_value=v
def ghost(m,part):
    t=m.node_tree; b=t.nodes['Principled BSDF']; out=[n for n in t.nodes if n.type=='OUTPUT_MATERIAL'][0]; s=out.inputs['Surface'].links[0].from_socket
    e=t.nodes.new('ShaderNodeBsdfTransparent'); x=t.nodes.new('ShaderNodeMixShader'); f=t.nodes.new('ShaderNodeLayerWeight'); f.inputs[0].default_value=.35; r=t.nodes.new('ShaderNodeMapRange'); r.inputs['To Min'].default_value=part; r.inputs['To Max'].default_value=min(1,part+.6)
    t.links.new(f.outputs['Facing'],r.inputs['Value']); t.links.new(r.outputs[0],x.inputs[0]); t.links.new(e.outputs[0],x.inputs[1]); t.links.new(s,x.inputs[2]); t.links.new(x.outputs[0],out.inputs['Surface'])
# One kind of fly: kept far away and copied. frame None: it stands on its legs.
def kind(key,n,frame=None,veins=True,look=None):
    if key in kinds: return kinds[key]
    path=os.path.join(WORK,'FLY-01-v3/FLY-01.blend') if n==1 else os.path.join(WORK,'FLY-0%d/FLY-0%d-Animated.blend'%(n,n))
    with bpy.data.libraries.load(path) as (f,t): t.objects=['Skeleton','Body0','Wing']
    sk,body,wing=t.objects
    for o in t.objects: bpy.context.collection.objects.link(o); o.hide_render=False
    for o in (body,wing):
        o.parent=sk
        for mod in o.modifiers:
            if mod.type=='ARMATURE': mod.object=sk
    if frame is not None:
        file,name=ACTIONS[n]
        with bpy.data.libraries.load(os.path.join(WORK,file,file+'-Animated.blend')) as (f,t): t.actions=[name]
        a=t.actions[0]; sk.animation_data_create(); sk.animation_data.action=a
        if a.slots: sk.animation_data.action_slot=a.slots[0]
        freeze(sk,frame)
    elif sk.animation_data:
        sk.animation_data.action=None
        for p in sk.pose.bones: p.matrix_basis.identity()
    m=body.data.materials[0]=body.data.materials[0].copy(); w=wing.data.materials[0]=wing.data.materials[0].copy()
    if veins:
        infect(m)
        for q in m.node_tree.nodes:
            if q.type=='MATH' and q.operation=='MULTIPLY' and abs(q.inputs[1].default_value-2.6)<.01: q.inputs[1].default_value=1.25
    film(w)
    if look: look(m,w)
    sk.location=(0,-90,0); kinds[key]=(sk,[body,wing]); return kinds[key]
def fly(k,at,turn,size=1,extra=None):
    sk,kids=k; r=sk.copy(); bpy.context.collection.objects.link(r); r.location=at; r.rotation_mode='XYZ'; r.rotation_euler=[R(x) for x in turn]; r.scale=(size,)*3
    for o in kids:
        c=o.copy(); bpy.context.collection.objects.link(c); c.parent=r
        for mod in c.modifiers:
            if mod.type=='ARMATURE': mod.object=r
    if extra: extra(r)
    return r
# Turns a fly so that its head looks from one point to another.
def aim(at,to,roll=0):
    e=(Vector(to)-Vector(at)).to_track_quat('Y','Z').to_euler(); return (math.degrees(e.x),math.degrees(e.y)+roll,math.degrees(e.z))
def nest(n,at,turn,size=1,power=2.4):
    key='N%d'%n
    if key not in kinds:
        with bpy.data.libraries.load(os.path.join(WORK,'Nests/N0%d/N0%d.blend'%(n,n))) as (f,t): t.objects=['Brood','Body0']
        sk,b=t.objects
        for o in t.objects: bpy.context.collection.objects.link(o); o.hide_render=False
        if sk.animation_data: sk.animation_data.action=None
        m=b.data.materials[0]=b.data.materials[0].copy(); t=m.node_tree; N=t.nodes; L=t.links; p=N['Principled BSDF']
        c=N.new('ShaderNodeTexCoord'); a=N.new('ShaderNodeTexNoise'); a.inputs['Scale'].default_value=4; L.new(c.outputs['Object'],a.inputs['Vector'])
        w=N.new('ShaderNodeVectorMath'); w.operation='MULTIPLY_ADD'; w.inputs[1].default_value=(.22,.22,.22); L.new(a.outputs['Color'],w.inputs[0]); L.new(c.outputs['Object'],w.inputs[2])
        v=N.new('ShaderNodeTexVoronoi'); v.feature='DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value=4.6; L.new(w.outputs[0],v.inputs['Vector'])
        r=N.new('ShaderNodeMapRange'); r.inputs['From Min'].default_value=.008; r.inputs['From Max'].default_value=.045; r.inputs['To Min'].default_value=1; r.inputs['To Max'].default_value=0; L.new(v.outputs['Distance'],r.inputs['Value'])
        z=N.new('ShaderNodeTexNoise'); z.inputs['Scale'].default_value=1.7; L.new(c.outputs['Object'],z.inputs['Vector']); q=N.new('ShaderNodeMapRange'); q.inputs['From Min'].default_value=.50; q.inputs['From Max'].default_value=.60; L.new(z.outputs['Fac'],q.inputs['Value'])
        e=N.new('ShaderNodeMath'); e.operation='MULTIPLY'; L.new(r.outputs[0],e.inputs[0]); L.new(q.outputs[0],e.inputs[1]); g=N.new('ShaderNodeMath'); g.operation='MULTIPLY'; g.inputs[1].default_value=power; L.new(e.outputs[0],g.inputs[0])
        p.inputs['Emission Color'].default_value=(.10,.85,.04,1); L.new(g.outputs[0],p.inputs['Emission Strength'])
        sk.location=(0,-90,0); kinds[key]=(sk,[b])
    return fly(kinds[key],at,turn,size)
def box(at,size,m,bevel=.012,turn=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at); o=bpy.context.object; o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); o.data.materials.append(m); o.rotation_euler=[R(x) for x in turn]
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2
    return o
def ball(at,size,m,turn=(0,0,0),parts=32):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=parts,ring_count=parts//2,radius=1,location=at); o=bpy.context.object; o.scale=size; o.rotation_euler=[R(x) for x in turn]; o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o
def rod(a,b,r0,r1,m):
    a,b=Vector(a),Vector(b); bpy.ops.mesh.primitive_cone_add(vertices=20,radius1=r0,radius2=r1,depth=(b-a).length,location=(a+b)/2); o=bpy.context.object; o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o
def mist(at,size,density,color=(.72,.9,.88)):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at); v=bpy.context.object; v.scale=size; m=bpy.data.materials.new('mist'); m.use_nodes=True; t=m.node_tree; t.nodes.remove(t.nodes['Principled BSDF']); p=t.nodes.new('ShaderNodeVolumePrincipled'); p.inputs['Color'].default_value=(*color,1); p.inputs['Density'].default_value=density; p.inputs['Anisotropy'].default_value=.4; t.links.new(p.outputs[0],t.nodes['Material Output'].inputs['Volume']); v.data.materials.append(m)
# Wet earth with crumbs: a rough ground under a close fly.
def ground(z,color=(.035,.038,.038),size=9,rough=.55):
    m=metal('ground',color,rough,.0,.9,14)
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=320,y_subdivisions=320,size=size,location=(0,0,z)); o=bpy.context.object; o.data.materials.append(m); bpy.ops.object.shade_smooth()
    t=bpy.data.textures.new('t','CLOUDS'); t.noise_scale=.16; t.noise_depth=4; d=o.modifiers.new('d','DISPLACE'); d.texture=t; d.strength=.10; d.mid_level=.62
    t2=bpy.data.textures.new('t2','CLOUDS'); t2.noise_scale=.035; t2.noise_depth=3; e=o.modifiers.new('e','DISPLACE'); e.texture=t2; e.strength=.035; e.mid_level=.5
    stones=[]
    for i in range(6): bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1,location=(0,-80,0)); c=bpy.context.object; c.data.materials.append(m); stones.append(c); [setattr(v,'co',v.co*random.uniform(.72,1.12)) for v in c.data.vertices]
    for i in range(420):
        a=random.uniform(0,6.28); q=random.uniform(.05,2.2); c=stones[i%6].copy(); bpy.context.collection.objects.link(c); w=random.uniform(.004,.013)+(.012 if i%23==0 else 0); c.scale=(w,w*1.3,w*.8); c.location=(math.cos(a)*q,math.sin(a)*q,z+.004); c.rotation_euler=(a,q,a)
def eggs(z,count,spread,at=(0,0),size=.075):
    m=bpy.data.materials.new('egg'); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(.58,.52,.40,1); b.inputs['Roughness'].default_value=.28; b.inputs['Subsurface Weight'].default_value=.35; b.inputs['Subsurface Radius'].default_value=(.05,.04,.02)
    for i in range(count):
        a=random.uniform(0,6.28); q=spread*math.sqrt(random.random()); h=max(0,1-q/spread)
        ball((at[0]+math.cos(a)*q,at[1]+math.sin(a)*q,z+random.uniform(0,.16)*h),(size*random.uniform(.8,1.1),size*random.uniform(1.1,1.4),size*random.uniform(.8,1)),m,(random.uniform(-40,40),random.uniform(-40,40),random.uniform(0,360)),20)
def spores(count,lo,hi,size=.006):
    m=metal('spore',(0,0,0),1,0,0,1,(.25,1,.15),2.2)
    for i in range(count): bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=size*random.uniform(.4,1.4),location=[random.uniform(a,b) for a,b in zip(lo,hi)]); bpy.context.object.data.materials.append(m)
def shot(at,to,lens,focus,stop,exposure=0,air=((.25,.33,.34),.05),steps=False):
    d=camera(at,to,lens); d.data.clip_start=.01; d.data.dof.use_dof=True; d.data.dof.focus_distance=(Vector(focus)-Vector(at)).length; d.data.dof.aperture_fstop=stop
    s=cycles(W,int(W*1.35),SAMPLES,False,exposure); s.render.use_persistent_data=False; s.cycles.volume_step_rate=3; s.cycles.texture_limit_render='1024'; world(*air)
def window(at,w,h,power,depth=.08,frame=None):
    x,y,z=at; box((x,y,z),(w,.02,h),metal('sky',(1,1,1),.5,0,0,1,(.62,.86,.95),power),0); f=frame or metal('frame',(.10,.11,.10),.7)
    for dx in (-w/2,0,w/2): box((x+dx,y-.05,z),(.07,depth,h+.1),f)
    for dz in (-h/2,h*.12,h/2): box((x,y-.05,z+dz),(w+.1,depth,.07),f)
def room(width,length,height,m,floor,slime=0):
    box((0,length/2,-.1),(width+.4,length+2,.2),floor,0); box((0,length/2,height+.1),(width+.4,length+2,.2),m,0); box((-width/2-.1,length/2,height/2),(.2,length+2,height+.2),m,0); box((width/2+.1,length/2,height/2),(.2,length+2,height+.2),m,0); box((0,length+.1,height/2),(width+.4,.2,height),m,0)

# ---------- chapter 1 ----------
def m11():      # one scout, very close
    k=kind('house',1); ground(-.27); fly(k,(0,0,0),(0,0,-132))
    area((-1.4,-1.2,1.9),(0,0,0),1.0,55,(.80,.94,1)); area((1.2,1.6,1.3),(0,0,.1),.8,75,(.75,1,.80)); area((-.5,2.2,.5),(0,0,0),.7,16,(.3,1,.3))
    mist((0,3,1),(9,7,5),.012); shot((.12,-1.78,.34),(.05,0,.07),50,(.25,-.35,.05),2.6)
def m12():      # the door of the next room
    con=wall('old',(.24,.21,.165),.85,.25); flo=wall('floor',(.07,.07,.065),.25,.2); wood=wall('wood',(.10,.075,.05),.6,.0)
    for x in (-1.55,1.55): box((x,2.2,1.5),(1.9,.18,3.4),con,0)
    box((0,2.2,2.72),(1.25,.18,1.0),con,0); box((0,1,-.05),(6,3,.1),flo,0); box((-2.2,1,1.5),(.1,3,3.4),con,0); box((2.2,1,1.5),(.1,3,3.4),con,0)
    for x in (-.62,.62): box((x,2.10,1.12),(.13,.30,2.3),wood)
    box((0,2.10,2.24),(1.37,.30,.13),wood); d=box((-.36,2.62,1.08),(.05,.98,2.14),wood,.01,(0,0,-22))
    box((0,4.4,-.05),(5,4.4,.1),flo,0); box((0,6.5,1.5),(5,.1,3.2),con,0); box((2.4,4.4,1.5),(.1,4.4,3.2),con,0); box((-2.4,4.4,1.5),(.1,4.4,3.2),con,0); box((0,4.4,3.0),(5,4.4,.1),con,0)
    window((.34,6.42,1.55),.95,1.35,7); area((.34,6.2,1.7),(.1,1.0,0),1.0,150,(.68,.90,1)); area((-1.1,-1.2,2.3),(0,2.2,1.2),.6,60,(.80,.92,1)); area((-.6,5,.3),(0,2.4,.4),.6,9,(.2,1,.2),None,False)
    k=kind('house',1,110); mist((0,4,1.5),(4.8,5,3),.075)
    for at,yaw,s in (((.05,2.9,1.42),200,.30),((.27,3.4,1.75),150,.30),((.10,3.9,1.12),70,.28),((-.10,3.6,1.86),250,.22),((.36,2.3,1.05),170,.27),((.42,.55,1.62),150,.34)): fly(k,at,(8,10,yaw),s)
    shot((.22,-1.15,1.30),(.05,2.4,1.17),33,(0,2.3,1.2),3.2,.25)
def m13():      # three nests on a wall
    con=wall('bark',(.20,.20,.185),.85,.28); box((0,0,0),(6,.2,6),con,0)
    nest(1,(.22,-.10,.70),(90,0,10),.92,1.4); nest(2,(-.25,-.10,.0),(90,0,-14),.92,1.4); nest(3,(.24,-.10,-.72),(90,0,24),.92,1.4)
    k=kind('house',1,110); g=kind('green',2,160); s=kind('sit',1)
    fly(k,(-.40,-.62,.66),(15,20,-140),.27); fly(g,(-.50,-.55,-.62),(10,-15,-70),.25); fly(k,(.52,-.70,.16),(5,-10,150),.24); fly(s,(.02,-.16,.40),(90,0,30),.20); fly(s,(-.10,-.16,-.46),(90,0,200),.19); fly(g,(.05,-1.3,1.02),(5,5,-110),.16)
    area((-1.8,-1.5,2.0),(0,0,.1),.7,85,(.86,.95,1)); area((1.8,-.9,-1.2),(0,0,0),.6,16,(.45,1,.40)); shot((-.10,-3.35,.02),(0,0,0),50,(0,-.25,0),2.8,.1)
def swarm(ks,seed,count,lo,hi,to,size,least=0):
    random.seed(seed); n=0
    while n<count:
        p=Vector([random.uniform(a,b) for a,b in zip(lo,hi)])
        a=aim(p,Vector(to)+Vector((random.uniform(-.7,.7),0,random.uniform(-.4,.4))),random.uniform(-25,25)); fly(ks[n%len(ks)],p,a,size*random.uniform(.85,1.15)); n+=1
def m14():      # a swarm comes through the hall
    con=wall('con',(.17,.19,.185),.8,.5); flo=wall('floor',(.09,.10,.10),.22,.2); room(3.4,8,3,con,flo); window((.5,7.95,1.6),1.2,1.5,3); area((.5,7.6,1.8),(0,0,.8),1.2,110,(.68,.9,1)); area((-1.2,-1.2,2.4),(0,2,1.4),1,38,(.8,.94,1))
    ks=[kind('house',1,110),kind('green',2,160),kind('blue',4,60),kind('horse',3,200)]
    for i,(at,s,r) in enumerate((((-.42,.85,1.82),.42,-12),((.40,1.0,1.55),.46,14),((-.30,.75,1.12),.44,8),((.30,1.35,.92),.44,-16),((.02,1.6,1.98),.40,6),((-.05,1.9,1.45),.40,0))): fly(ks[i%4],at,aim(at,(random.uniform(-.5,.5),-1,1.3),r),s)
    swarm(ks,5,26,(-1.2,2.6,.5),(1.2,6.4,2.5),(0,-1,1.4),.40); mist((0,4,1.5),(3.3,8,2.9),.05)
    shot((0,-.75,1.40),(0,3,1.46),34,(0,.95,1.5),2.8,.2)
def boss(n,look,floor,turn,cam,to,lens=46,stop=3.2,exposure=.05,lights=None,extra=None):
    k=kind('boss',n,None,True,look); fly(k,(0,0,0),turn,1,extra); floor()
    for a in lights or (((-1.3,-1.4,1.8),(0,0,0),.9,60,(.82,.94,1)),((1.3,1.3,1.4),(0,0,.1),.8,90,(.70,1,.72)),((-1.6,1.4,.7),(0,0,0),.6,30,(.7,.9,1))): area(*a)
    mist((0,3,1),(9,7,5),.012); shot(cam,to,lens,(to[0],to[1]-.35,to[2]),stop,exposure)
def m15(): boss(6,None,lambda:(ground(-.44),eggs(-.35,230,.72,size=.055)),(0,0,-146),(-.05,-1.62,.30),(.03,0,.0),41)
# ---------- chapter 2 ----------
def m21():      # a nest behind a grille: only a sound leads there
    con=wall('con',(.20,.22,.21),.8,.15); steel=metal('steel',(.16,.17,.17),.42,.9,.5,24); dark=metal('dark',(.006,.007,.007),.9,0)
    for x,w in ((-1.6,2.2),(1.6,2.2)): box((x,0,0),(w,.2,5),con,0)
    box((0,0,1.70),(1.1,.2,2),con,0); box((0,0,-1.70),(1.1,.2,2),con,0); box((0,.75,0),(1.4,.1,1.8),dark,0)
    for x in (-.54,.54): box((x,-.12,0),(.10,.08,1.5),steel)
    for z in (-.72,.72): box((0,-.12,z),(1.18,.08,.10),steel)
    for i in range(10):
        z=-.60+i*.133; turn=(28,0,0) if i not in (4,5,6) else ((60,-14,8),(80,20,-6),(40,9,14))[i-4]
        if i!=5: box((0,-.10,z),(1.0,.10,.016),steel,.003,turn)
    nest(2,(.02,.42,-.02),(90,0,0),.92,2.2); s=kind('sit',1); k=kind('house',1,110); fly(k,(-.02,-.85,-.18),(8,10,215),.52); fly(s,(-.40,-.18,-.66),(90,0,-60),.30)
    area((0,.25,-.55),(0,.45,0),.5,5,(.3,1,.2)); area((-1.3,-2.3,1.1),(.05,0,0),.25,90,(.90,.96,1)); mist((0,-1,0),(4,3.6,4),.05); shot((.16,-2.75,.10),(0,0,-.02),44,(.1,-.5,.05),2.8,.25)
def m22():      # flies all around: seen from above
    flo=wall('floor',(.17,.18,.178),.35,.18); box((0,0,-1.2),(8,8,.2),flo,0); ks=[kind('house',1,110),kind('horse',3,200),kind('green',2,160),kind('blue',4,60)]
    for ring,(n,q,z,s) in enumerate(((7,.60,0,.40),(11,1.06,-.35,.38))):
        for i in range(n):
            a=6.283*i/n+ring*.3+random.uniform(-.08,.08); p=(math.cos(a)*q,math.sin(a)*q*1.18,z+random.uniform(-.1,.1)); fly(ks[(i+ring)%4],p,aim(p,(0,0,z),random.uniform(-12,12)),s)
    area((0,0,2.6),(0,0,-1),.35,60,(.85,.96,1)); area((2.2,-1,.2),(0,0,-.3),.8,20,(.35,1,.35)); area((-2.2,1,.2),(0,0,-.3),.8,14,(.6,.85,1)); mist((0,0,0),(6,6,2.2),.05); shot((.0,-1.0,3.5),(0,.02,-.1),44,(0,-.5,0),3.2,.25)
def m23():      # blue bottles at full speed
    ground(-.62); ks=[kind('blue',4,60),kind('blue2',4,300)]
    s=bpy.context.scene
    def dart(k,at,to,size,roll,run):
        o=fly(k,at,aim(at,to,roll),size); d=(Vector(to)-Vector(at)).normalized()*run; b=Vector(at)
        for f,q in ((0,-1),(1,0),(2,1)): o.location=b+d*q; o.keyframe_insert('location',frame=f)
        c=o.animation_data.action
        try: fs=c.fcurves
        except Exception: fs=c.layers[0].strips[0].channelbags[0].fcurves
        for x in fs:
            for p in x.keyframe_points: p.interpolation='LINEAR'
    dart(ks[0],(.02,0,.06),(-.9,-1.1,.10),1,16,.012); dart(ks[1],(.52,1.5,.85),(-.8,.3,.7),.9,-20,.12); dart(ks[0],(-.62,2.0,.60),(-1.8,.6,.7),.9,22,.16); dart(ks[1],(.30,2.6,-.10),(-1,1.6,-.1),.9,-10,.16)
    area((-1.4,-1.3,1.7),(0,0,0),.8,55,(.70,.86,1)); area((1.3,1.4,1.2),(0,0,.1),.7,130,(.30,.55,1)); area((.6,1.9,-.4),(0,0,0),.5,12,(.35,1,.4)); mist((0,3,1),(9,7,5),.012)
    shot((-.05,-2.1,.16),(.0,0,.06),46,(-.15,-.3,.08),2.8,.15); s.frame_set(1); s.render.use_motion_blur=True; s.render.motion_blur_shutter=1
def m24():      # nests inside a broken wall, horseflies in front
    con=wall('con',(.19,.185,.165),.85,.25); wood=wall('lath',(.13,.09,.055),.7,.0); dark=metal('dark',(.012,.013,.012),.9,0); box((0,.55,0),(4,.1,5),dark,0)
    random.seed(8)
    for x,w in ((-1.72,2.1),(1.72,2.1)): box((x,0,0),(w,.16,5),con,0)
    box((0,0,1.95),(1.7,.16,1.4),con,0); box((0,0,-1.95),(1.7,.16,1.4),con,0)
    for i in range(16):
        z=-1.28+i*.17
        if i%3==1: continue
        half=random.choice((-1,1)); box((half*random.uniform(.38,.62),.03,z),(random.uniform(.4,.8),.035,.09),wood,.004,(0,random.uniform(-7,7),0))
    for i in range(95):      # broken edges
        a=6.283*i/95; q=random.uniform(.92,1.18); o=ball((math.cos(a)*.86*q,random.uniform(-.05,.02),math.sin(a)*1.34*q),(random.uniform(.05,.15),random.uniform(.05,.08),random.uniform(.05,.14)),con,(random.uniform(0,90),random.uniform(0,90),random.uniform(0,90)),7)
        for v in o.data.vertices: v.co*=random.uniform(.75,1.15)
        for f in o.data.polygons: f.use_smooth=False
    for n,at,t,s in ((1,(-.26,.22,.82),20,.62),(3,(.32,.18,.50),-30,.62),(2,(-.30,.18,.02),60,.66),(1,(.28,.20,-.36),-70,.64),(3,(-.18,.20,-.84),10,.66)): nest(n,at,(90,0,t),s*1.06,1.8)
    h=kind('horse',3,200); fly(h,(.26,-1.35,.10),(6,-12,128),.62); fly(h,(-.36,-1.1,-.62),(6,16,-125),.50); fly(h,(-.34,-.8,.92),(6,-10,-130),.36); area((-.7,-2.6,.5),(.1,-1,0),.5,22,(.9,.96,1))
    area((-1.7,-2.0,1.9),(0,0,0),.6,95,(.88,.95,1)); area((.0,.38,-.1),(0,-1,0),.7,5,(.3,1,.2)); area((1.6,-.8,-1),(0,-.4,0),.6,14,(.5,1,.45)); shot((.0,-3.7,.0),(0,0,0),46,(.1,-1.0,0),2.8,.15)
def m25():      # the mother of horseflies turns from behind
    def floor():
        ground(-.42,(.045,.036,.030)); eggs(-.37,70,.5,(.55,.5),.06); h=kind('horse',3,200); fly(h,(-.62,1.5,.72),(8,10,-150),.5); fly(h,(.62,1.9,.95),(5,-12,140),.5); fly(h,(.30,2.6,.35),(5,-12,170),.5)
    boss(5,lambda m,w:tint(m,(.42,.24,.09),.42),floor,(0,0,128),(.12,-2.0,.50),(-.02,0,-.03),44,3.0,.1,(((-1.4,-1.1,1.9),(0,0,0),.8,60,(1,.90,.76)),((1.5,1.2,1.2),(0,0,.1),.8,110,(.68,1,.70)),((-1.6,1.6,.6),(0,0,0),.6,34,(.7,.9,1))))
# ---------- chapter 3 ----------
def gold(m,w): tint(m,(1,.56,.10),.72,.24,.75); tint(w,(1,.72,.25),.4)
def m31():      # gold and ghosts
    ground(-.62); g=kind('gold',1,110,False,gold); h=kind('ghost',4,300,False,lambda m,w:(tint(m,(.55,.80,1),.75),ghost(m,.10),ghost(w,.10)))
    at=(.03,0,-.02); fly(g,at,aim(at,(-.9,-1.1,.04),16),.95); fly(h,(-.36,1.1,.66),(8,12,-150),.85); fly(h,(.52,1.4,.52),(6,-14,140),.85); fly(g,(.42,2.8,.98),(6,10,-140),.62)
    area((-1.4,-1.3,1.6),(0,0,0),.8,46,(1,.93,.80)); area((1.2,1.4,1.3),(0,0,.1),.8,105,(1,.82,.50)); area((-1.4,2,.2),(0,1,0),.8,34,(.35,1,.45)); mist((0,3,1),(9,7,5),.016); shot((-.05,-2.15,.10),(.0,0,.06),46,(-.1,-.3,.0),3.2,.15)
def armour(r):      # plates of a shell on the back and on the belly
    m=bpy.data.materials.get('plate') or metal('plate',(.20,.215,.225),.34,1,.7,22)
    for y,x,z,h in ((.09,.145,.130,.085),(-.02,.185,.125,.10),(-.14,.170,.10,.10),(-.25,.140,.075,.09)):
        o=ball((0,y,z-.05),(x,h,.115),m,(-10,0,0),32); o.parent=r; c=box((0,y,z-.55),(1,1,1.0),m,0); c.parent=r; c.hide_render=True; b=o.modifiers.new('cut','BOOLEAN'); b.operation='DIFFERENCE'; b.object=c; c.hide_viewport=True
        for x2 in (-.55,.55): t=rod((x*x2,y-.02,z+.03),(x*x2*1.35,y-.05,z+.085),.013,.001,m); t.parent=r
def m32():      # a horsefly in armour, a broken shell below
    def floor(): ground(-.28,(.040,.043,.045)); random.seed(3); p=metal('scrap',(.26,.28,.29),.35,1,.6,20); [box((random.uniform(-.7,.7),random.uniform(-.9,.1),-.245),(random.uniform(.05,.14),random.uniform(.04,.10),.012),p,.002,(random.uniform(-25,25),random.uniform(-25,25),random.uniform(0,360))) for i in range(22)]
    boss(3,lambda m,w:tint(m,(.20,.22,.24),.55),floor,(0,0,-128),(.10,-1.80,.50),(.04,0,.0),46,3.0,.15,(((-1.3,-1.4,1.8),(0,0,0),.7,70,(.88,.95,1)),((1.3,1.3,1.5),(0,0,.1),.8,110,(.72,1,.74)),((-1.6,1.4,.7),(0,0,0),.6,36,(.7,.9,1))),armour)
def cross(r):
    m=bpy.data.materials.get('cross') or metal('cross',(.9,.94,.92),.4,0,0,1,(.9,1,.95),.7)
    for s in ((.20,.064,.03),(.064,.20,.03)): o=box((0,.075,.195),s,m,.006); o.parent=r
def m33():      # medics over a nest in a hospital
    tile=metal('tile',(.30,.36,.34),.22,0,0); t=tile.node_tree; b=t.nodes['Principled BSDF']; k=t.nodes.new('ShaderNodeTexBrick'); k.inputs['Scale'].default_value=5; k.offset=0; k.inputs['Color1'].default_value=(.24,.30,.28,1); k.inputs['Color2'].default_value=(.17,.215,.20,1); k.inputs['Mortar'].default_value=(.02,.025,.022,1); k.inputs['Mortar Size'].default_value=.018; k.inputs['Brick Width'].default_value=.5; k.inputs['Row Height'].default_value=.5
    c=t.nodes.new('ShaderNodeTexCoord'); q=t.nodes.new('ShaderNodeMapping'); q.inputs['Rotation'].default_value=(R(90),0,0); t.links.new(c.outputs['Object'],q.inputs['Vector']); t.links.new(q.outputs[0],k.inputs['Vector']); t.links.new(k.outputs['Color'],b.inputs['Base Color'])
    box((0,1.6,.6),(6,.1,5),tile,0); flo=wall('floor',(.10,.12,.115),.2,.6); box((0,0,-.95),(6,6,.2),flo,0); steel=metal('steel',(.45,.48,.47),.25,1); cloth=metal('cloth',(.34,.37,.35),.9,0,.5,6)
    box((.0,1.0,-.42),(2.4,.9,.16),cloth,.05); [rod((x,.62,-.9),(x,.62,.12),.022,.022,steel) for x in (-1.05,1.05)]; [rod((-1.05,.62,z),(1.05,.62,z),.018,.018,steel) for z in (-.52,)]
    rod((.72,1.1,-.9),(.72,1.1,1.45),.014,.014,steel); rod((.50,1.1,1.42),(.94,1.1,1.42),.012,.012,steel); bag=metal('bag',(.12,.45,.16),.15,0,0,1,(.15,.9,.15),.7); ball((.55,1.1,1.18),(.10,.05,.17),bag)
    nest(3,(-.02,.72,-.24),(40,0,20),1.0,1.6); g=kind('medic',2,160,True,lambda m,w:tint(m,(.40,.72,.48),.30)); h=kind('house',1,110)
    for at,turn,s in (((-.03,-.55,.60),(58,-14,-28),.74),((-.40,.45,1.22),(50,10,30),.50),((.38,.45,1.10),(52,-8,-35),.50)): fly(g,at,turn,s,cross)
    fly(h,(.42,-.35,.02),aim((.42,-.35,.02),(-.4,-.6,.0)),.40); area((-.3,.2,2.6),(0,.3,0),.8,42,(.86,1,.96)); area((-1.5,-1.8,1.4),(0,0,.1),.7,46,(.85,.95,1)); area((1.6,-.2,-.4),(0,.5,0),.6,14,(.3,1,.3)); shot((.0,-2.7,1.0),(0,.2,.36),44,(0,-.5,.5),2.8,.05)
def sting(r):
    m=bpy.data.materials.get('sting') or metal('sting',(.10,.02,.012),.18,.5); o=rod((0,.30,-.06),(0,.86,-.13),.026,.002,m); o.parent=r
def m34():      # divers fall from the ceiling
    con=wall('con',(.16,.17,.165),.8,.5); box((0,0,3.2),(7,7,.2),con,0); lamp=metal('lamp',(1,1,1),.5,0,0,1,(.75,.93,1),3); box((.1,.9,3.06),(.9,.16,.05),lamp,0); area((.1,.9,2.95),(0,-.2,0),.8,44,(.75,.93,1))
    for x in (-.95,1.0): rod((x,-4,2.9),(x,4,2.9),.09,.09,metal('pipe',(.10,.11,.11),.45,.8,.4,18))
    d=kind('diver',3,200,True,lambda m,w:tint(m,(.42,.045,.03),.55)); h=kind('house',1,110); eye=Vector((0,-1.15,.05))
    for i,(at,s) in enumerate((((.05,-.42,.86),.62),((-.40,.05,1.50),.60),((.44,.22,1.68),.60),((-.08,.75,2.10),.60))):
        a=aim(at,eye+Vector(((-.50,.55,-.55,.3)[i],0,(-.15,.1,.1,0)[i])),(18,-24,24,0)[i]); fly(d,at,a,s,sting)
    fly(h,(.62,.9,2.45),aim((.62,.9,2.45),eye),.4); fly(h,(-.70,.8,2.40),aim((-.7,.8,2.4),eye),.4)
    area((-1.4,-1.5,.2),(0,-.2,1),.5,46,(.9,.95,1)); area((1.5,-.4,.5),(0,-.2,1),.6,16,(1,.42,.30)); area((-1.4,1,1.2),(0,0,1.4),.6,14,(.35,1,.35)); mist((0,0,1.6),(5,5,2.8),.022); shot(tuple(eye),(0,.12,1.55),32,(.02,-.45,.85),3.2,.3)
def spikes(r):
    m=bpy.data.materials.get('horn') or metal('horn',(.055,.03,.06),.28,.2,.6,30); random.seed(6)
    for y,z,s in ((.16,.12,.62),(.05,.15,.8),(-.07,.145,.85),(-.19,.12,.75),(-.30,.085,.6)):
        for x in (-.07,.07): o=rod((x,y,z-.03),(x*1.9,y-.06*s,z+.15*s),.017,.001,m); o.parent=r
def m35():      # the Mutant spits
    def floor():
        ground(-.30,(.034,.030,.038)); g=metal('acid',(.05,.45,.03),.08,0,0,1,(.16,1,.06),.9); random.seed(2)
        for at,s in (((.10,-.60,-.04),.020),((.05,-.70,-.02),.034),((-.03,-.84,.0),.046),((-.12,-.95,.05),.024),((-.17,-1.05,.09),.015)): ball(at,(s,s*1.25,s*.9),g)
        for i in range(26): ball((-.34+random.gauss(0,.16),-.72+random.gauss(0,.13),-.315),(random.uniform(.015,.06),random.uniform(.015,.05),.016),g)
        con=wall('con',(.13,.12,.14),.8,.5); box((0,3.4,1),(9,.2,6),con,0)
    boss(6,lambda m,w:(tint(m,(.13,.035,.19),.62),tint(w,(.55,.35,.75),.35,None,None,True)),floor,(0,0,-158),(-.10,-1.75,.16),(.0,0,.06),42,3.4,.15,(((-1.2,-1.5,1.7),(0,0,0),.7,52,(.86,.90,1)),((1.3,1.2,1.4),(0,0,.1),.8,115,(.60,1,.55)),((-1.6,1.2,.8),(0,0,0),.6,70,(.68,.45,1)),((-.4,-1.0,-.2),(0,-.3,.1),.2,1.2,(.2,1,.1))),spikes)

# ---------- chapters 4, 5 and 6: the infected creatures, the approved models of the specimens ----------
SPECIMENS=os.path.join(WORK,'Specimens04-08')
# frame: of the action "Move + Attack"; the length of the body becomes 1. The snake is the one of the game, laid down by its own bones.
def creature(n,frame=1,length=3.0):
    key='S%d-%d'%(n,frame)
    if key in kinds: return kinds[key]
    with bpy.data.libraries.load(os.path.join(SPECIMENS,'%02d-Motion.blend'%n)) as (f,t): t.objects=[o for o in f.objects if o!='Studio']
    got=[o for o in t.objects if o]; sk=[o for o in got if o.type=='ARMATURE'][0]; kids=[o for o in got if o.type=='MESH']
    for o in [sk]+kids: bpy.context.collection.objects.link(o); o.hide_render=False
    for o in kids:
        o.parent=sk; o.matrix_parent_inverse.identity()
        for mod in o.modifiers:
            if mod.type=='ARMATURE': mod.object=sk
    freeze(sk,frame); sk.location=(0,-90,0); kinds[key]=(sk,kids); sk['part']=1/length; return kinds[key]
def put(k,at,turn,size=1): return fly(k,at,turn,size*k[0]['part'])
def serpent(at,turn,size,bend):
    path=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../client/Assets/Resources/Beasts/SP-08')
    had=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path+'.fbx',use_anim=False); got=[o for o in bpy.data.objects if o not in had]
    m=bpy.data.materials.new('snake'); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']
    def tex(name,plain=True):
        i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(path+'_'+name+'.png'); i.image.colorspace_settings.name='Non-Color' if plain else 'sRGB'; return i
    t.links.new(tex('BaseColor',False).outputs[0],b.inputs['Base Color']); q=t.nodes.new('ShaderNodeNormalMap'); t.links.new(tex('Normal').outputs[0],q.inputs['Color']); t.links.new(q.outputs[0],b.inputs['Normal']); b.inputs['Roughness'].default_value=.36
    sk=[o for o in got if o.type=='ARMATURE'][0]
    for o in got:
        if o.type!='MESH': continue
        if o.name.split('.')[0]!='Body': o.hide_render=True; continue
        o.data.materials.clear(); o.data.materials.append(m)
    bend(sk); r=bpy.data.objects.new('hold',None); bpy.context.collection.objects.link(r); sk.parent=r; r.location=at; r.rotation_euler=[R(x) for x in turn]; r.scale=(size,)*3; return sk
KEY=((-1.3,-1.4,1.8),(0,0,0),.8,62,(.84,.94,1)); GREEN=((1.3,1.3,1.4),(0,0,.1),.8,95,(.62,1,.62)); COLD=((-1.6,1.4,.7),(0,0,0),.6,32,(.68,.88,1))
def lit(*a):
    for x in a or (KEY,GREEN,COLD): area(*x)
def m41():      # a centipede comes down the wall of a corridor
    con=wall('con',(.19,.20,.19),.85,.35); box((0,.35,0),(6,.2,6),con,0); pipe=metal('pipe',(.10,.11,.11),.45,.8,.4,18)
    for x in (-.62,.70): rod((x,.12,-3),(x,.12,3),.07,.07,pipe)
    put(creature(7,20,5.2),(.02,.06,.05),(90,180,14),1.55); s=kind('sit',1); fly(s,(-.44,.18,-.62),(90,0,40),.22); fly(s,(.40,.18,.72),(90,0,-20),.22)
    lit(((-1.7,-1.5,1.6),(0,0,0),.5,70,(.86,.95,1)),((1.7,-.9,-1.0),(0,0,0),.6,22,(.45,1,.42))); mist((0,-1,0),(4,3.6,4),.03); shot((.25,-2.5,-.55),(0,.1,.02),44,(0,.0,-.35),2.8,.2)
def m42():      # the raised sting
    ground(-.30); put(creature(6,1,3.6),(0,.15,-.27),(0,0,28),1.15); lit(); mist((0,3,1),(9,7,5),.014); shot((.10,-1.62,.10),(.0,0,.10),40,(0,-.5,-.1),3.0,.15)
def curl(way):
    def go(sk):
        chain=[b for b in sk.pose.bones if b.name.lower().startswith(('spine','trunk','body','link','neck','bone'))] or list(sk.pose.bones); print('SNAKE',[b.name for b in sk.pose.bones][:40],flush=True)
        for i,b in enumerate(chain): b.rotation_mode='XYZ'; b.rotation_euler=way(i,len(chain))
    return go
def m43(): snake_scene(False)
def m45(): snake_scene(True)
def snake_scene(big):
    ground(-.30,(.040,.040,.036)); serpent((0,.35,-.27) if not big else (0,.45,-.27),(0,0,0),4.6 if not big else 5.6,curl(lambda i,n:(0,0,R(24*math.sin(i*.75)))))
    if big: window((.2,5.5,1.5),2.2,2.6,3); area((.2,5.2,1.8),(0,0,.2),1.6,190,(.60,.80,1))
    lit(); mist((0,3,1),(9,7,5),.018 if not big else .04); shot((.16,-1.55,.18 if not big else .06),(.0,.1,-.02),38,(0,-.55,-.1),3.0,.15)
def m44():      # the guards of the nests
    con=wall('con',(.19,.185,.165),.85,.25); box((0,.12,0),(6,.2,6),con,0); wood=wall('lath',(.13,.09,.055),.7,.0)
    for i in range(7): box((0,.0,-1.35+i*.45),(3.2,.05,.07),wood,.004,(0,random.uniform(-3,3),0))
    for n,at,t,s in ((1,(-.36,-.05,.78),20,.66),(2,(.34,-.05,.30),60,.70),(3,(-.30,-.05,-.30),10,.68),(1,(.34,-.05,-.86),-70,.62)): nest(n,at,(90,0,t),s,1.8)
    put(creature(4,1),(.26,-.25,.86),(90,0,160),.52); put(creature(6,1,3.6),(-.22,-.22,.24),(90,0,205),.56); put(creature(7,20,5.2),(.02,-.2,-.62),(90,0,75),.86)
    lit(((-1.7,-2.0,1.9),(0,0,0),.6,95,(.88,.95,1)),((1.6,-.8,-1),(0,-.4,0),.6,18,(.5,1,.45))); shot((.0,-3.4,.0),(0,0,0),46,(0,-.3,0),3.2,.15)
def m51():      # small and large ones of one species
    ground(-.30,(.040,.043,.045)); k=creature(9,1); put(k,(.05,.15,-.28),(0,0,24),1.05); put(k,(-.62,1.3,-.28),(0,0,-10),.6); put(k,(.72,1.6,-.28),(0,0,45),.6)
    put(creature(5,30),(-.30,1.0,.52),(10,0,-20),.55); lit(); spores(60,(-1,-.6,-.2),(1,2,1),.006); mist((0,3,1),(9,7,5),.016); shot((.08,-1.85,.28),(.0,0,.08),42,(0,-.45,0),3.2,.15)
def m52():      # the largest scorpion before the others
    ground(-.34); k=creature(6,1,3.6); put(k,(0,.45,-.31),(0,0,-22),1.5); put(creature(2,1),(-.56,-.35,-.31),(0,0,35),.40); put(creature(5,30),(.58,1.1,.80),(10,0,20),.52)
    con=wall('con',(.13,.13,.12),.8,.5); box((0,3.6,1),(9,.2,6),con,0); lit(((-1.3,-1.4,1.8),(0,0,0),.7,55,(.88,.95,1)),((1.4,1.5,1.5),(0,0,.2),.8,150,(.60,1,.55)),COLD); mist((0,2,1),(8,5,5),.03); shot((.22,-1.95,.02),(.0,0,.22),36,(0,-.5,0),3.2,.15)
def m53():      # the Queen again, thin as a ghost
    boss(6,lambda m,w:(tint(m,(.10,.20,.12),.55),ghost(m,.45),ghost(w,.25)),lambda:(ground(-.44),eggs(-.35,150,.62,size=.055),[fly(kind('house',1,110),p,(8,10,z),.42) for p,z in (((-.72,1.2,.85),200),((.70,1.6,1.05),150),((.05,2.2,1.25),180))]),(0,0,-205),(.12,-1.72,.26),(.03,0,.04),41)
def m54():      # the mother of horseflies has grown horns
    boss(5,lambda m,w:tint(m,(.10,.16,.07),.55),lambda:ground(-.42,(.036,.040,.034)),(0,0,-138),(-.14,-1.75,-.02),(-.02,0,.04),42,3.2,.15,None,spikes)
def m55():      # the mother of the spiders on her eggs
    ground(-.36,(.036,.034,.036)); eggs(-.33,190,.85,size=.05); put(creature(10,1),(0,.35,-.28),(0,0,14),1.15); k=creature(4,1)
    for at,z,s in (((-.55,-.52,-.31),35,.26),((.52,-.38,-.31),-20,.24),((.74,.7,-.31),10,.28)): put(k,at,(0,0,z),s)
    lit(); mist((0,3,1),(9,7,5),.018); shot((.06,-1.95,.34),(.0,0,.06),40,(0,-.5,0),3.2,.15)
def roots(seed,count,z=None,wallat=None):
    m=metal('root',(.05,.075,.03),.35,0,.6,20,(.12,.9,.05),.10); random.seed(seed)
    for i in range(count):
        a=random.uniform(0,6.283); p=Vector((0,0,0)); w=random.uniform(.012,.030)
        for j in range(9):
            a+=random.uniform(-.55,.55); q=p+Vector((math.cos(a),math.sin(a),0))*.17; f=lambda v:(v.x,v.y+1.6,z) if wallat is None else (v.x,wallat,v.y)
            rod(f(p),f(q),w,w*.86,m); ball(f(q),(w,)*3,m,parts=10); p=q; w*=.86
def m61():      # a green room
    con=wall('con',(.15,.18,.15),.8,.5); flo=wall('floor',(.07,.085,.07),.22,.3); room(3.4,6,3,con,flo,1); window((.4,5.9,1.6),1.1,1.4,2.2); roots(4,16,.02); roots(9,12,None,5.86)
    for n,at,t in ((2,(0,1.6,.10),0),(1,(-1.0,3.2,.08),40),(3,(.95,3.8,.08),80)): nest(n,at,(0,0,t),.8,3.2)
    put(creature(2,1),(-.35,.75,.03),(0,0,200),.42); fly(kind('house',1,110),(.35,1.0,1.35),(8,10,160),.34); fly(kind('house',1,110),(-.42,2.1,1.7),(8,10,200),.34)
    area((.4,5.6,1.8),(0,1,.4),1.1,90,(.62,.95,.75)); area((-1.1,-.8,2.4),(0,1.6,0),.6,52,(.82,.95,1)); area((0,1.7,.55),(0,1.7,0),.4,7,(.25,1,.15)); mist((0,3,1.5),(3.3,6,2.9),.06,(.62,.95,.70)); shot((.1,-1.5,1.25),(0,1.9,.72),33,(0,1.4,.3),3.2,.25)
def m62():      # six nests on roots
    con=wall('bark',(.15,.17,.14),.85,.28); box((0,0,0),(6,.2,6),con,0); roots(3,26,None,-.12); random.seed(5)
    for i,at in enumerate(((-.38,.92),(.40,.66),(-.02,.16),(-.50,-.42),(.46,-.36),(.04,-.98))): nest(i%3+1,(at[0],-.10,at[1]),(90,0,i*50),.60,2.0)
    put(creature(9,1),(.30,-.16,.22),(90,0,150),.44); fly(kind('house',1,110),(-.30,-.8,.55),(15,20,-140),.26); fly(kind('house',1,110),(.42,-.9,-.70),(5,-10,150),.26)
    lit(((-1.8,-1.5,2.0),(0,0,.1),.7,80,(.86,.95,1)),((1.8,-.9,-1.2),(0,0,0),.6,24,(.45,1,.40))); shot((-.10,-3.35,.02),(0,0,0),48,(0,-.2,0),2.8,.1)
def m63():      # the Mutant before the source
    def floor(): ground(-.30,(.030,.036,.030)); nest(2,(.0,1.7,.42),(62,0,0),1.25,3.4); nest(3,(-.62,2.0,.10),(50,0,40),.8,3); nest(1,(.66,2.0,.12),(50,0,-30),.8,3)
    boss(6,lambda m,w:(tint(m,(.08,.10,.06),.70),tint(w,(.45,.75,.40),.35,None,None,True)),floor,(0,0,-164),(.10,-1.70,.10),(.0,0,.07),40,3.2,.15,None,spikes)
def m64():      # the first one
    ground(-.62); put(creature(12,1,2.6),(0,.15,-.95),(0,0,10),1.10); roots(6,12,-.57); spores(110,(-1,-.8,-.5),(1,2,1.2),.007); lit(); area((0,.1,.25),(0,-.6,0),.3,4,(.3,1,.2)); mist((0,3,1),(9,7,5),.022); shot((.06,-2.15,.12),(.0,0,.06),42,(0,-.4,.1),3.2,.15)
def m65():      # the source itself, in its hall
    con=wall('con',(.12,.15,.12),.8,.5); flo=wall('floor',(.06,.075,.06),.22,.3); room(4.2,8,3.4,con,flo,1); roots(8,22,.02); put(creature(12,60,2.6),(0,3.0,-.50),(0,0,0),1.8)
    for i,at in enumerate(((-1.25,2.0),(1.25,2.2),(-1.35,4.6),(1.35,4.8))): nest(i%3+1,(at[0],at[1],.10),(0,0,i*70),.85,3.4)
    area((0,6.6,2.2),(0,3,1.4),1.6,260,(.45,1,.40)); area((-1.4,-.6,3.0),(0,2.6,1.3),.7,110,(.84,.95,1)); area((0,2.6,.5),(0,3,1.5),.5,20,(.3,1,.2)); spores(150,(-1.6,.3,.2),(1.6,5,2.8),.010); mist((0,4,1.7),(4.1,8,3.3),.06,(.62,.95,.70)); shot((.15,-1.35,1.15),(0,3,1.45),34,(0,2.6,1.4),3.2,.25)

for name in ONLY or ['%d-%d'%(c,n) for c in range(1,7) for n in range(1,6)]:
    reset(); random.seed(int(name[0])*10+int(name[2]))
    try: globals()['m'+name.replace('-','')](); render(OUT+'/'+name+'.png'); print('DONE',name,flush=True)
    except Exception as e: import traceback; traceback.print_exc(); print('FAIL',name,flush=True)
