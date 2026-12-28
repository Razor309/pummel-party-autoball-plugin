"""Zeichnet die Posen aus tests/bin/Release/net10.0/posen.csv als Strichfiguren (rechts = rot, links = blau). Aufruf: python posen_zeichnen.py <ziel.png>"""
import csv, math, os, sys
from collections import OrderedDict
from PIL import Image, ImageDraw
here = os.path.dirname(os.path.abspath(__file__)); rows = OrderedDict()
for r in csv.reader(open(os.path.join(here, 'bin/Release/net10.0/posen.csv'), encoding='utf-8'), delimiter=';'): rows.setdefault(r[0].replace('Zug ', ''), []).append([float(x) for x in r[2:]])
N, W, H, S = 7, 92, 100, 36; names = list(rows); cols = 2; per = math.ceil(len(names)/cols)
im = Image.new('RGB', (cols*(N*W+90), per*H), 'white'); d = ImageDraw.Draw(im)
for k, n in enumerate(names):
    ox, oy = (k//per)*(N*W+90), (k%per)*H; d.text((ox+4, oy+40), n, fill='black'); F = rows[n]
    for j in range(N):
        i = round(j*(min(len(F), 45)-1)/(N-1)); w, lie, lean, tw, spin, ar, fr, al, fl, lr, sr, ll, sl = F[i]
        c = lambda a, l: ((lambda t: (math.sin(t)*l, -math.cos(t)*l))(math.radians(a)))
        def rot(p): t = math.radians(-spin); return (p[0]*math.cos(t)-p[1]*math.sin(t), p[0]*math.sin(t)+p[1]*math.cos(t))
        add = lambda a, b: (a[0]+b[0], a[1]+b[1]); hip = (0, 0); neck = add(hip, c(180-lean, .85)); head = add(neck, c(180-lean*.35, .3)); segs = [(hip, neck, 'black')]
        for u, f, l1, l2, o, col in ((al, fl, .42, .45, neck, 'blue'), (ll, sl, .5, .5, hip, 'blue'), (ar, fr, .42, .45, neck, 'red'), (lr, sr, .5, .5, hip, 'red')): a = add(o, c(u, l1)); segs += [(o, a, col), (a, add(a, c(f, l2)), col)]
        cx, cy = ox+90+j*W+W/2-6, oy+H/2+4; q = lambda p: (cx+rot(p)[0]*S, cy-rot(p)[1]*S)
        for a, b, col in segs: d.line([q(a), q(b)], fill=col if w > .5 else {'black': 'silver', 'red': 'pink', 'blue': 'lightblue'}[col], width=3)
        h = q(head); d.ellipse([h[0]-7, h[1]-7, h[0]+7, h[1]+7], outline='black' if w > .5 else 'silver', width=2); d.text((cx-W/2+8, oy+2), str(i), fill='gray')
im.save(sys.argv[1])
