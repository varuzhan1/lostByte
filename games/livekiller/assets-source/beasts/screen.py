"""Two pictures over the screen of the fight, drawn from nothing: a torn web in the corners and the pollen of the moth.  python screen.py OUT"""
import sys, math, random, os
from PIL import Image, ImageChops, ImageDraw, ImageFilter
out = sys.argv[1]; W, H, S = 1024, 512, 3
def web():
    r = random.Random(11); im = Image.new('L', (W*S, H*S), 0); d = ImageDraw.Draw(im)
    def line(a, b, sag, w, c):
        p = []
        for i in range(17):
            t = i/16; p.append((a[0]+(b[0]-a[0])*t, a[1]+(b[1]-a[1])*t+sag*math.sin(math.pi*t)))
        d.line([(x*S, y*S) for x, y in p], fill=c, width=w, joint='curve')
    for cx, cy, reach, a0, a1 in ((-20, -20, 470, 4, 86), (W+20, -20, 430, 94, 176), (-20, H+20, 300, 278, 352), (W+20, H+20, 330, 186, 264)):
        n = 8; rays = [math.radians(a0+(a1-a0)*(i+r.uniform(-.2, .2))/(n-1)) for i in range(n)]; far = [reach*r.uniform(.72, 1.05) for _ in rays]
        for a, f in zip(rays, far): line((cx, cy), (cx+math.cos(a)*f, cy+math.sin(a)*f), r.uniform(2, 9), 5, 190)
        for k in range(2, 13):
            for i in range(n-1):
                if r.random() < .13+.02*k: continue
                q = [min(f*.97, reach*k/13*r.uniform(.96, 1.03)) for f in far[i:i+2]]
                a, b = [(cx+math.cos(rays[i+j])*q[j], cy+math.sin(rays[i+j])*q[j]) for j in (0, 1)]; line(a, b, r.uniform(3, 10)*(1 if cy < 0 else -1), 3, 150)
    im = im.resize((W, H), Image.LANCZOS); soft = im.filter(ImageFilter.GaussianBlur(3)).point(lambda v: v*.55)
    return paint((232, 240, 230), ImageChops.add(im, soft).point(lambda v: min(235, v)))
def paint(color, alpha):
    im = Image.new('RGBA', (W, H), color+(0,)); im.putalpha(alpha); return im
def dust():
    r = random.Random(4); a = Image.new('L', (W, H), 0)
    for size in (5, 9, 15):
        one = Image.new('L', (W, H), 0); d = ImageDraw.Draw(one)
        for _ in range(70):
            x, y = r.uniform(0, W), r.uniform(0, H); k = min(1, math.hypot((x-W/2)/(W*.24), (y-H/2)/(H*.30))); d.ellipse((x-size, y-size, x+size, y+size), fill=int(k*r.uniform(70, 190)))
        a = ImageChops.add(a, one.filter(ImageFilter.GaussianBlur(size*.55)))
    rim = Image.new('L', (W//4, H//4)); rim.putdata([int(255*.7*max(0, min(1, math.hypot((x*4-W/2)/(W*.62), (y*4-H/2)/(H*.66))-.45))) for y in range(H//4) for x in range(W//4)])
    return paint((196, 178, 120), ImageChops.add(a.point(lambda v: v*.8), rim.resize((W, H), Image.BICUBIC)).point(lambda v: min(230, v)))
web().save(os.path.join(out, 'Webbed.png')); dust().save(os.path.join(out, 'Pollen.png'))
