"""Collection picture from the rendered cells: python sheet.py CELL_DIR OUT.png"""
import json, sys, os
from PIL import Image, ImageDraw, ImageFont, ImageChops, ImageFilter
Image.MAX_IMAGE_PIXELS = None
src, out = sys.argv[1:3]; W, H = 6000, 7500; HEAD, FOOT, M = 860, 130, 150
cat = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'catalog.json'), encoding='utf-8'))['weapons']
g = Image.radial_gradient('L').resize((W, H), Image.BICUBIC).point(lambda v: 214-v*52//255)
g = ImageChops.add(g, Image.effect_noise((W, H), 5).point(lambda v: max(0, min(8, (v-124)//2))))      # fine grain against banding
sheet = Image.merge('RGB', (g.point(lambda v: v-2), g, g.point(lambda v: min(255, v+3)))); dr = ImageDraw.Draw(sheet)
F = lambda n, s: ImageFont.truetype('C:/Windows/Fonts/'+n, s); INK, SOFT, RED = (24, 27, 31), (92, 98, 106), (176, 40, 32)
def spaced(xy, text, font, fill, gap, anchor='l'):
    w = sum(dr.textlength(c, font)+gap for c in text)-gap; px = xy[0]-(w/2 if anchor == 'm' else w if anchor == 'r' else 0)
    for c in text: dr.text((px, xy[1]), c, font=font, fill=fill, anchor='ls'); px += dr.textlength(c, font)+gap
spaced((W/2, 400), 'LIVEKILLER', F('bahnschrift.ttf', 330), INK, 62, 'm'); spaced((W/2, 580), 'WEAPON COLLECTION', F('bahnschrift.ttf', 118), SOFT, 44, 'm'); spaced((W/2, 730), 'LOSTBYTE', F('bahnschrift.ttf', 84), RED, 40, 'm')
cw, ch = (W-2*M)/2, (H-HEAD-FOOT)/5
for i, w in enumerate(cat):
    cx, cy = M+cw*(i % 2), HEAD+ch*(i//2); im = Image.open(os.path.join(src, f"cell-{w['id'][3:]}.png")).convert('RGBA'); e = Image.new('L', im.size, 0); e.paste(255, (62, 62, im.width-62, im.height-62)); a = im.getchannel('A'); im.putalpha(ImageChops.lighter(ImageChops.multiply(a, e.filter(ImageFilter.BoxBlur(60))), a.point(lambda v: 0 if v < 245 else (v-245)*255//10))); k = min((cw-150)/im.width, (ch-300)/im.height); im = im.resize((int(im.width*k), int(im.height*k)), Image.LANCZOS)
    sheet.paste(im, (int(cx+(cw-im.width)/2), int(cy+40+(ch-300-im.height)/2)), im); by = cy+ch-95
    dr.line((cx+80, by-135, cx+cw-80, by-135), fill=(150, 155, 161), width=4); dr.text((cx+80, by), f'{i+1:02d}', font=F('bahnschrift.ttf', 118), fill=RED, anchor='ls')
    spaced((cx+270, by), w['reference'].upper(), F('bahnschrift.ttf', 74), INK, 5); spaced((cx+cw-80, by), f"{w['id']}  {w['publicName'].upper()}", F('bahnschrift.ttf', 60), SOFT, 6, 'r')
sheet.save(out, dpi=(300, 300)); print(sheet.size, os.path.getsize(out)//2**20, 'MB')
