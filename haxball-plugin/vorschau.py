"""Zeichnet das Vorschaubild mit den Massen und Farben des Plugins, scharf statt aus dem kleinen Editorfenster. Danach kommt der Titel darauf.
python vorschau.py   ->  ../../assets/out/vorschau_scheibenkick.png"""
import math, os, subprocess, sys, tempfile
from PIL import Image, ImageDraw, ImageFont
S, Z, L, T = 3, 1280 / 560, -62, 196          # Ueberabtastung, Pixel je Einheit, linker und oberer Bildrand in Einheiten
im = Image.new('RGB', (1280 * S, 720 * S), '#718C5A'); d = ImageDraw.Draw(im); k = Z * S
X = lambda x: (x - L) * k
Y = lambda y: (T - y) * k
def circle(x, y, r, c): d.ellipse([X(x) - r * k, Y(y) - r * k, X(x) + r * k, Y(y) + r * k], fill=c)
# Rasen: schraege Streifen, alle 64 Einheiten Wechsel, Spielfeld 740 x 340
for i in range(-20, 20): d.polygon([(X(i * 64 + a), Y(b)) for a, b in ((-200, -200), (-136, -200), (264, 200), (200, 200))], fill='#789B6A' if i % 2 else '#6C925C')
for box in ((370, 999, -999, 999), (-999, 999, 170, 999), (-999, 999, -999, -170)): d.rectangle([X(box[0]), Y(box[3]), X(box[1]), Y(box[2])], fill='#718C5A')
line, w = '#C7E6BD', round(3 * k)
d.line([(X(0), Y(170)), (X(0), Y(-170))], fill=line, width=w); d.line([(X(-370), Y(170)), (X(370), Y(170)), (X(370), Y(-170)), (X(-370), Y(-170))], fill=line, width=w, joint='curve')
d.ellipse([X(0) - 75 * k, Y(0) - 75 * k, X(0) + 75 * k, Y(0) + 75 * k], outline=line, width=w)
net = [(370, 64)] + [(380 + 20 * math.sin(a), 44 + 20 * math.cos(a)) for a in (i * math.pi / 40 for i in range(21))]; net += [(x, -y) for x, y in reversed(net)]
d.line([(X(x), Y(y)) for x, y in net], fill='black', width=round(2.5 * k), joint='curve')
for y in (64, -64): circle(370, y, 8.75, 'black'); circle(370, y, 6.5, '#CCCCFF')
font = lambda s: ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', round(s * k))
def disc(x, y, c, n, rim='black', ring=False):
    if ring:
        o = Image.new('L', im.size, 0); ImageDraw.Draw(o).ellipse([X(x) - 25 * k, Y(y) - 25 * k, X(x) + 25 * k, Y(y) + 25 * k], outline=150, width=round(2.5 * k)); im.paste('#FFE9A0', (0, 0), o)
    circle(x, y, 15.75, rim); circle(x, y, 13, c); d.text((X(x), Y(y)), n, font=font(17), anchor='mm', fill='white')
red, blue = '#E56E56', '#5689E5'
disc(222, 12, red, '1', 'white', True); disc(332, 34, blue, '2'); disc(120, -70, red, '3'); disc(286, -52, blue, '4'); disc(48, 62, red, '5'); disc(150, 58, blue, '6')
circle(262, 6, 10.75, 'black'); circle(262, 6, 8, 'white')
here = os.path.dirname(os.path.abspath(__file__)); code = os.path.join(here, '..', '..'); raw = os.path.join(tempfile.gettempdir(), 'scheibenkick_roh.png')
im.resize((1280, 720), Image.LANCZOS).save(raw)
subprocess.run([sys.executable, os.path.join(code, 'tools', 'titel.py'), raw, os.path.join(code, 'assets', 'out', 'vorschau_scheibenkick.png'), 'SCHEIBENKICK', 'Rot gegen Blau: eine Taste, der Rest ist Physik'], check=True); os.remove(raw)
