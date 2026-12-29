"""Rechnet das Vorschaubild: die Halle mit den Massen des Plugins, einfache Figuren aus Kapseln, Rakete mit Spur. Danach kommt der Titel darauf.
python vorschau.py [1 = schnell und grob]   ->  ../../assets/out/vorschau_dodgeball.png"""
import math, os, subprocess, sys, tempfile, numpy as np
from PIL import Image, ImageDraw, ImageFilter
S = int(sys.argv[1]) if len(sys.argv) > 1 else 2; W, H = 1280 * S, 720 * S; HALF, HIGH = 21., 12.
hexa = lambda c: np.array([int(c[i:i + 2], 16) for i in (1, 3, 5)]) / 255
v = lambda *a: np.array(a, float); unit = lambda a: a / np.linalg.norm(a, axis=-1, keepdims=True)
CAM, LOOK = v(1.0, 2.7, -14.2), unit(v(-.02, .045, 1)); RIGHT = unit(np.cross(v(0, 1, 0), LOOK)); UP = np.cross(LOOK, RIGHT); F = H / 2 / math.tan(math.radians(33))
def screen(p): q = v(*p) - CAM; z = q @ LOOK; return W / 2 + q @ RIGHT / z * F, H / 2 - q @ UP / z * F, F / z

# Figuren: (Anfang, Ende, Radius, Farbe), Blick entlang yaw
parts = []
def man(x, z, yaw, color, dark, run=.35, arms=((.42, .75, .3), (-.42, .75, .3)), size=1.):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); P = lambda a, b, d: v(x + (a * c + d * s) * size, b * size, z + (-a * s + d * c) * size)
    A = lambda p, q, r, col: parts.append((P(*p), P(*q), r * size, hexa(col)))
    A((0, .68, 0), (0, .98, 0), .23, color); A((0, 1.42, 0), (0, 1.5, .02), .27, color)
    for k in (-1, 1): A((k * .12, .55, 0), (k * .15, .1, k * run), .1, color); A((k * .15, .07, k * run), (k * .15, .07, k * run + .14), .085, dark); A((k * .25, 1.03, 0), arms[k > 0], .085, color); A(arms[k > 0], arms[k > 0], .12, dark)
    A((0, 1.6, 0), (0, 1.66, 0), .272, dark); A((0, 1.62, .2), (0, 1.62, .34), .1, dark)            # Muetze mit Schirm
man(-.95, -8.6, 14, '#3f8fe8', '#1c3f78', .3, ((-.42, .8, .1), (.33, 1.28, .52)), 1.12)
man(4.6, 3.5, 200, '#e8622c', '#7c2c12', .3, ((-.4, 1.5, .35), (.4, 1.45, .4))); man(-7.2, 1.5, 120, '#54b83f', '#1f5a1c'); man(-2.2, 10, 175, '#b04fe0', '#4d1f6b', .2); man(9.6, 9.5, 230, '#e8c93a', '#7a6210')
ROCKET = v(1.75, 2.75, -7.2); path = [v(4.4, 1.6, 3.0), v(7.6, 3.2, .5), v(5.6, 4.0, -4.4), ROCKET]      # Bezier: vom orangen Schlaeger im Bogen auf die blaue Figur zu
def bez(t): u = 1 - t; return u**3 * path[0] + 3 * u * u * t * path[1] + 3 * u * t * t * path[2] + t**3 * path[3]
HEAD = unit(path[3] - path[2]); parts.append((ROCKET - HEAD * .2, ROCKET + HEAD * .2, .1, hexa('#202024')))
LAMPS = [(0, 0, 1.5, 1.5, 0)] + [(11 * math.sin(a), 11 * math.cos(a), 2.5, .25, a) for a in (math.pi / 4 + i * math.pi / 2 for i in range(4))]
LIGHTS = [(v(0, 9.5, 0), 34, .9)] + [(v(x, 9.5, z), 24, .8) for x, z, *_ in LAMPS[1:]]; GLOW = (ROCKET, 11., 1.8)

def hit(o, d):
    """Naechste Kapsel je Strahl: Abstand und Nummer. Erst grob mit einer Huellkugel, genau nur die wenigen Strahlen, die sie treffen."""
    best = np.full(len(d), 1e9); who = np.full(len(d), -1)
    for i, (a, b, r, _) in enumerate(parts):
        ab = b - a; L = ab @ ab; to = (a + b) / 2 - o; along = np.einsum('ij,ij->i', to, d)
        near = np.nonzero((np.einsum('ij,ij->i', to, to) - along * along < (r + math.sqrt(L) / 2)**2) & (along > -1))[0]
        if not len(near): continue
        e, q = d[near], o[near]; t = np.full(len(near), 1e9)
        for kind in (0, 1, 2):
            oc = q - (b if kind == 2 else a); k = m = 0; A = 1.; B = (oc * e).sum(-1); C = (oc * oc).sum(-1) - r * r
            if kind == 0:
                if L < 1e-9: continue
                k = e @ ab; m = oc @ ab; A = L - k * k; B = L * B - m * k; C = L * C - m * m
            D = B * B - A * C; s = (-B - np.sqrt(np.maximum(D, 0))) / np.maximum(A, 1e-9); ok = (D > 0) & (s > 1e-3) & (s < t)
            if kind == 0: y = m + s * k; ok &= (y > 0) & (y < L)
            t[ok] = s[ok]
        ok = t < best[near]; best[near[ok]] = t[ok]; who[near[ok]] = i
    return best, who

def shade(o, d):
    t, who = hit(o, d); n = np.zeros_like(d); col = np.zeros_like(d); body = who >= 0; p = o + d * t[:, None]
    for i, (a, b, r, c) in enumerate(parts):
        m = who == i
        if m.any(): ab = b - a; h = np.clip((p[m] - a) @ ab / max(ab @ ab, 1e-9), 0, 1); n[m] = unit(p[m] - a - h[:, None] * ab); col[m] = c
    tw = np.full(len(d), 1e9); side = np.zeros(len(d), int)
    planes = [(v(0, -1, 0), 0.), (v(0, 1, 0), HIGH)] + [(v(math.sin(i * math.pi / 4), 0, math.cos(i * math.pi / 4)), HALF) for i in range(8)]
    for i, (q, e) in enumerate(planes): k = d @ q; s = np.where(k > 1e-6, (e - o @ q) / np.maximum(k, 1e-6), 1e9); m = s < tw; tw[m] = s[m]; side[m] = i
    wall = tw < t; body &= ~wall; p[wall] = o[wall] + d[wall] * tw[wall][:, None]; lamp = np.zeros(len(d), bool); line = lamp.copy()
    for i, (q, e) in enumerate(planes): n[wall & (side == i)] = -q
    x, y, z = p.T; r = np.hypot(x, z); octo = np.max([np.abs(x * math.sin(a) + z * math.cos(a)) for a in (i * math.pi / 4 for i in range(4))], axis=0)
    f = wall & (side == 0); col[f] = hexa('#474746'); seam = np.minimum(np.abs((x + 1.5) % 3 - 1.5), np.abs((z + 1.5) % 3 - 1.5)) < .045; col[f & seam] = hexa('#383838'); line = f & ((np.abs(r - 3) < .125) | (r < .5) | (np.abs(octo - 18) < .125)); col[line] = hexa('#8f979c')
    c = wall & (side == 1); col[c] = hexa('#4c5054')
    for a, b, w, h, g in LAMPS: u, q = (x - a) * math.cos(g) - (z - b) * math.sin(g), (x - a) * math.sin(g) + (z - b) * math.cos(g); lamp |= c & (np.abs(u) < w) & (np.abs(q) < h)
    s = wall & (side > 1); col[s] = hexa('#656a6e'); ang = (np.arctan2(x, z) + math.pi / 8) % (math.pi / 4); post = np.minimum(ang, math.pi / 4 - ang) * r < .25
    col[s & (post | (np.min([np.abs(y - k) for k in (.15, 4, 8, HIGH - .15)], axis=0) < .15))] = hexa('#484b4f')
    light = np.ones_like(d) * hexa('#7c7f86') * (.72 + .28 * n[:, 1:2]); start = p + n * .01
    for at, reach, power in LIGHTS + [GLOW]:
        way = at - start; dist = np.linalg.norm(way, axis=1); w = way / dist[:, None]; k = np.maximum((w * n).sum(1), 0) * power * np.maximum(1 - (dist / reach)**2, 0)**2
        if at is ROCKET: k *= 1 / (1 + dist * .5)
        else: k[hit(start, w)[0] < dist] *= .25
        light += k[:, None] * hexa('#e6eeff')
    out = col * light; out[~body] *= .62; out[body] += (np.maximum(1 + (d[body] * n[body]).sum(1), 0)**3 * .35)[:, None]         # heller Rand, damit sich die Figuren abheben
    out[lamp] = 1; return out

xs, ys = np.meshgrid(np.arange(W) + .5, np.arange(H) + .5); rows = []
for a in range(0, H, 60):
    d = unit(LOOK * F + (xs[a:a + 60].ravel() - W / 2)[:, None] * RIGHT + (H / 2 - ys[a:a + 60].ravel())[:, None] * UP); rows.append(shade(np.broadcast_to(CAM, d.shape), d).reshape(-1, W, 3))
im = np.concatenate(rows)

def layer(draw, blur=0):
    o = Image.new('L', (W, H), 0); draw(ImageDraw.Draw(o)); return np.asarray(o.filter(ImageFilter.GaussianBlur(blur * S)) if blur else o)[..., None] / 255
pts = [bez(i / 260) for i in range(261)]
def trail(width, alpha):
    def go(g):
        for i, p in enumerate(pts): x, y, k = screen(p); r = width * k * (.35 + .65 * i / 260); g.ellipse([x - r, y - r, x + r, y + r], fill=int(255 * alpha * (i / 260)**.6))
    return go
def ball(r, a): x, y, k = screen(ROCKET); return lambda g: g.ellipse([x - r * k, y - r * k, x + r * k, y + r * k], fill=int(255 * a))
orange = hexa('#ff7a2a'); im = im + layer(trail(.34, .8), 14) * orange * .7; a = layer(trail(.2, .9), 1); im = im * (1 - a) + a * orange; a = layer(trail(.07, .9), 2); im = im * (1 - a) + a
im += layer(ball(.95, .55), 26); a = layer(ball(.55, .3), 1); im = im * (1 - a) + a; a = layer(ball(.31, .8), 1); im = im * (1 - a) + a
x, y, k = screen(ROCKET); q = [(screen(ROCKET + HEAD * s), .1 if s < .16 else .1 - (s - .16) * .55) for s in np.linspace(-.3, .32, 60)]      # dunkler Koerper mit Spitze im Leuchten
a = layer(lambda g: [g.ellipse([c[0] - e * k, c[1] - e * k, c[0] + e * k, c[1] + e * k], fill=255) for c, e in q], .6); im = im * (1 - a) + a * hexa('#202024')
here = os.path.dirname(os.path.abspath(__file__)); code = os.path.join(here, '..', '..'); raw = os.path.join(tempfile.gettempdir(), 'dodgeball_roh.png')
Image.fromarray((np.clip(im, 0, 1) * 255).astype('uint8')).resize((1280, 720), Image.LANCZOS).save(raw)
subprocess.run([sys.executable, os.path.join(code, 'tools', 'titel.py'), raw, os.path.join(code, 'assets', 'out', 'vorschau_dodgeball.png'), 'DODGEBALL', 'Schlag die Rakete zurück. Sie wird immer schneller.', '#ff8a2a'], check=True); os.remove(raw)
