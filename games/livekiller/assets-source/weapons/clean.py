"""Removes brand marks from the source textures: python clean.py SOURCES. Results go to SOURCES/clean/Wxx, sources stay as they are.
Boxes are given on a 966 grid; 'by' is a clean place of the same surface, without it the median colour of the box is used."""
import os, sys, glob
from PIL import Image, ImageDraw, ImageFilter, ImageStat, ImageChops
Image.MAX_IMAGE_PIXELS = None
R = sys.argv[1]; ONLY = sys.argv[2:]
STICKER = [(-4, 235), (98, 205), (135, 142), (208, 118), (196, 88), (228, 55), (272, 42), (340, 56), (364, 108), (344, 160), (392, 296), (122, 341), (92, 300)]
STICKER[0] = (90, 235)
W = {
 'W01': ('textures/*', [((208, 580, 237, 609), (239, 583, 262, 606)), ((404, 634, 433, 663), (382, 636, 402, 661))]),
 'W02': ('textures/*', [((355, 661, 415, 717), (417, 668, 450, 700)), ((275, 664, 313, 707, 'relief'), None)]),
 'W03': ('textures/*Body*', [((72, 258, 84, 316), None), ((46, 350, 68, 408), None), ((80, 516, 97, 594), None), ((852, 266, 867, 350), None)]),
 'W03b': ('textures/*Buttstock*', [((458, 280, 509, 311), (412, 282, 452, 309))]),
 'W04': ('textures/*', [((758, 216, 796, 266), None), ((211, 784, 223, 902), None), ((760, 179, 797, 195), None)]),
 'W06': ('textures/colt_m4_main*', [((10, 424, 63, 513), None), ((379, 624, 403, 683), (383, 684, 399, 706)), ((321, 704, 335, 752), (323, 662, 333, 700)), ([(480+x*.2917, 490+y*.2917) for x, y in STICKER], (587, 508, 603, 560))]),
 'W08': ('textures/*AUG*', [((535, 137, 624, 165), (440, 137, 520, 165)), ((18, 76, 52, 102), None), ((434, 393, 464, 414), None)]),
}
def fix(im, box, by, k):
    m = Image.new('L', im.size, 0); d = ImageDraw.Draw(m); poly = isinstance(box, list)
    pts = [(x*k, y*k) for x, y in box] if poly else None; b = [int(min(p[0] for p in pts)), int(min(p[1] for p in pts)), int(max(p[0] for p in pts)), int(max(p[1] for p in pts))] if poly else [int(v*k) for v in box[:4]]
    d.polygon(pts, fill=255) if poly else d.ellipse(b, fill=255) if len(box) == 5 else d.rectangle(b, fill=255); pad = 12; r = (max(0, b[0]-pad), max(0, b[1]-pad), b[2]+pad, b[3]+pad); f = m.crop(r).filter(ImageFilter.GaussianBlur(3 if poly else 4)); size = f.size
    if by: patch = im.crop([int(v*k) for v in by]); t = Image.new(im.mode, size); pw, ph = patch.size; fl = [patch, patch.transpose(0), patch.transpose(1), patch.transpose(3)]; [t.paste(fl[(x % 2)+2*(y % 2)], (x*pw, y*ph)) for x in range(size[0]//pw+1) for y in range(size[1]//ph+1)]
    else: c = im.crop(b); v = ImageStat.Stat(c).median; t = Image.new(im.mode, size, tuple(int(q) for q in v) if len(v) > 1 else int(v[0]))
    im.paste(t, r[:2], f)
for code, (pat, boxes) in W.items():
    if ONLY and code not in ONLY: continue
    w = code[:3]; out = os.path.join(R, 'clean', w); os.makedirs(out, exist_ok=True)
    for f in glob.glob(os.path.join(R, w, pat.replace('[', '?'))):
        im = Image.open(f)
        if im.mode.startswith('I'): im = im.point(lambda v: v/256).convert('L')
        if im.mode == 'P': continue
        if im.width < 1024: continue
        k = im.width/966
        n = os.path.splitext(os.path.basename(f))[0]
        for box, by in boxes:
            if len(box) == 5 and 'normal' not in n.lower(): continue
            fix(im, box, by, k)
        if w == 'W08' and n == 'Albedo-AUG':       # sand -> olive, the pink magazine -> smoked brown
            r, g, b = im.convert('RGB').split(); dif = lambda p, q, a, z: ImageChops.subtract(p, q).point(lambda v: 0 if v < a else min(255, (v-a)*255//(z-a)))
            warm = dif(r, b, 10, 22); pink = dif(r, g, 12, 18); sand = ImageChops.multiply(warm, ImageChops.invert(pink)); rose = ImageChops.multiply(warm, pink)
            mul = lambda *c: Image.merge('RGB', [p.point(lambda v, q=q: int(v*q)) for p, q in zip((r, g, b), c)])
            im = Image.composite(mul(.47, .52, .38), im.convert('RGB'), sand); im = Image.composite(mul(.50, .44, .36), im, rose)
        im.save(os.path.join(out, n+'.png'), compress_level=1)
    print(code, 'ok', flush=True)
