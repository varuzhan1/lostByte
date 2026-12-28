"""Procedural surface materials. They are baked to PBR textures for the game, so every look comes from one place."""
import bpy
def make(name, base, metal, rough, grain=.06, scale=9, bump=.02, wear=None, wear_amt=0, kind='', coat=0, base2=None, detail=60, vary=.2):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; N, L = t.nodes, t.links; b = N['Principled BSDF']
    def node(k, **kw):
        n = N.new(k)
        for a, v in kw.items():
            if a in n.inputs: n.inputs[a].default_value = v
            else: setattr(n, a, v)
        return n
    def mix(f, a, c, blend='MIX'):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = blend
        for s, v in ((n.inputs[0], f), (n.inputs[6], a), (n.inputs[7], c)):
            if hasattr(v, 'links'): L.new(v, s)
            else: s.default_value = v
        return n.outputs[2]
    def math(op, a, c=0):
        n = N.new('ShaderNodeMath'); n.operation = op; n.use_clamp = op not in ('SUBTRACT', 'MULTIPLY_ADD')
        for s, v in zip(n.inputs, (a, c)):
            if hasattr(v, 'links'): L.new(v, s)
            else: s.default_value = v
        return n.outputs[0]
    def ramp(f, lo, hi):
        n = N.new('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'; L.new(f, n.inputs[0]); n.inputs[1].default_value = lo; n.inputs[2].default_value = hi; return n.outputs[0]
    rgba = lambda c: (*c, 1)
    co = node('ShaderNodeTexCoord').outputs['Object']
    big = node('ShaderNodeTexNoise', Scale=scale, Detail=6, Roughness=.62); L.new(co, big.inputs['Vector'])
    fine = node('ShaderNodeTexNoise', Scale=detail*10, Detail=2); L.new(co, fine.inputs['Vector'])
    color = mix(ramp(big.outputs[0], .3, .72), rgba([c*(1-vary) for c in base]), rgba([min(1, c*(1+vary)) for c in base])); height = fine.outputs[0]
    rgh = math('ADD', rough-grain, math('MULTIPLY', big.outputs[0], grain*2))
    if kind == 'wood':       # long fibres along the weapon with a slow wave
        mp = node('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (.16, 2.6, 2.6); L.new(co, mp.inputs[0])
        wv = node('ShaderNodeTexNoise', Scale=2.6, Detail=5, Roughness=.5, Distortion=.35); L.new(mp.outputs[0], wv.inputs['Vector'])
        mp2 = node('ShaderNodeMapping'); mp2.inputs['Scale'].default_value = (.8, 30, 30); L.new(co, mp2.inputs[0])
        fb = node('ShaderNodeTexNoise', Scale=2.4, Detail=5); L.new(mp2.outputs[0], fb.inputs['Vector'])
        rings = node('ShaderNodeMath'); rings.operation = 'PINGPONG'; L.new(math('MULTIPLY', wv.outputs[0], 1), rings.inputs[0]); rings.inputs[1].default_value = .085
        color = mix(ramp(rings.outputs[0], .0, .06), rgba(base), rgba(base2))
        color = mix(math('MULTIPLY', ramp(fb.outputs[0], .5, .72), .55), color, rgba([c*.3 for c in base]))
        height = fb.outputs[0]
    if kind == 'brushed':
        mp = node('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (.6, 60, 60); L.new(co, mp.inputs[0])
        fb = node('ShaderNodeTexNoise', Scale=5, Detail=3); L.new(mp.outputs[0], fb.inputs['Vector']); height = fb.outputs[0]
        rgh = math('ADD', rough-.05, math('MULTIPLY', fb.outputs[0], .14))
    if kind == 'stipple':    # moulded grip texture
        vo = node('ShaderNodeTexVoronoi', Scale=120); L.new(co, vo.inputs['Vector']); height = math('SUBTRACT', 1, math('MULTIPLY', vo.outputs[0], 1.3))
    if kind == 'checker':    # cut diamonds
        sp = node('ShaderNodeSeparateXYZ'); L.new(co, sp.inputs[0])
        def saw(a, c):
            n = N.new('ShaderNodeMath'); n.operation = 'PINGPONG'; L.new(math_raw(a, c), n.inputs[0]); n.inputs[1].default_value = .5; return n.outputs[0]
        def math_raw(op, _):
            n = N.new('ShaderNodeMath'); n.operation = op; L.new(sp.outputs[0], n.inputs[0]); L.new(sp.outputs[2], n.inputs[1])
            k = N.new('ShaderNodeMath'); k.operation = 'MULTIPLY'; L.new(n.outputs[0], k.inputs[0]); k.inputs[1].default_value = 42; return k.outputs[0]
        height = math('MULTIPLY', saw('ADD', 0), saw('SUBTRACT', 0)); height = math('MULTIPLY', height, 3)
    # thin scratches
    mp = node('ShaderNodeMapping'); mp.inputs['Rotation'].default_value = (.3, .9, .5); mp.inputs['Scale'].default_value = (3, 46, 46); L.new(co, mp.inputs[0])
    sc = node('ShaderNodeTexNoise', Scale=2.1, Detail=1); L.new(mp.outputs[0], sc.inputs['Vector'])
    scr = math('MULTIPLY', ramp(sc.outputs[0], .69, .73), ramp(big.outputs[0], .5, .7))
    if wear:
        bv = node('ShaderNodeBevel', samples=4); bv.inputs[0].default_value = .012; ge = node('ShaderNodeNewGeometry')
        d = N.new('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'; L.new(bv.outputs[0], d.inputs[0]); L.new(ge.outputs['Normal'], d.inputs[1])
        edge = math('MULTIPLY', ramp(math('SUBTRACT', 1, d.outputs['Value']), .012, .12), ramp(big.outputs[0], .4, .66))
        w = math('MULTIPLY', math('ADD', edge, math('MULTIPLY', scr, .35)), wear_amt)
        color = mix(w, color, rgba(wear)); rgh = math('SUBTRACT', rgh, math('MULTIPLY', w, .12))
    else: rgh = math('ADD', rgh, math('MULTIPLY', scr, .05))
    bp = node('ShaderNodeBump', Strength=1, Distance=bump*.1); L.new(height, bp.inputs['Height'])
    L.new(color, b.inputs['Base Color']); L.new(rgh, b.inputs['Roughness']); L.new(bp.outputs[0], b.inputs['Normal'])
    b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .16
    m['metal'] = metal
    return m

def library():
    silver = (.42, .42, .43)
    make('steel', (.040, .043, .049), .85, .40, .07, wear=silver, wear_amt=.55, bump=.012)          # blued steel
    make('black', (.026, .028, .032), .75, .50, .06, wear=silver, wear_amt=.40, bump=.02)            # parkerized steel
    make('alu', (.034, .036, .040), .60, .52, .06, wear=(.36, .36, .37), wear_amt=.32, bump=.018)    # anodized aluminium
    make('paint', (.017, .018, .020), .15, .48, .08, wear=(.30, .30, .31), wear_amt=.45, bump=.03)   # painted sheet metal
    make('bright', (.50, .51, .53), 1, .27, .05, kind='brushed', bump=.006, wear=(.72, .72, .74), wear_amt=.4)
    make('polish', (.62, .62, .64), 1, .16, .04, bump=.004)
    make('poly', (.012, .0125, .014), 0, .56, .06, bump=.03, detail=45, wear=(.05, .05, .053), wear_amt=.4, vary=.08)
    make('grip', (.010, .0105, .012), 0, .66, .05, bump=.12, kind='stipple')
    make('checker', (.010, .0105, .012), 0, .60, .05, bump=.3, kind='checker')
    make('rubber', (.014, .014, .015), 0, .80, .05, bump=.05)
    make('green', (.036, .043, .017), 0, .55, .06, bump=.03, detail=45, wear=(.09, .105, .05), wear_amt=.4, vary=.06)
    make('tan', (.17, .110, .052), 0, .55, .06, bump=.03, detail=45, wear=(.27, .19, .11), wear_amt=.3, vary=.05)
    make('tanmetal', (.16, .102, .048), .3, .46, .06, bump=.02, wear=(.30, .23, .15), wear_amt=.4, vary=.06)
    make('wood', (.075, .017, .005), 0, .36, .05, kind='wood', base2=(.17, .043, .010), bump=.03, coat=.45)
    make('walnut', (.045, .013, .005), 0, .34, .05, kind='wood', base2=(.110, .032, .010), bump=.03, coat=.5)
    make('woodcheck', (.065, .019, .007), 0, .55, .05, bump=.3, kind='checker')
    make('brass', (.72, .46, .16), 1, .26, .06, bump=.01)
    make('smoke', (.085, .046, .012), 0, .20, .04, bump=.006, coat=.7, vary=.1)                                  # translucent-looking magazine
    make('glass', (.012, .020, .045), .0, .05, .0, bump=0, coat=1)
    make('red', (.50, .02, .012), 0, .45, .03, bump=.01)
    make('white', (.72, .72, .68), 0, .5, .03, bump=.01)
    make('dark', (.006, .006, .007), .2, .8, .02, bump=.01)
