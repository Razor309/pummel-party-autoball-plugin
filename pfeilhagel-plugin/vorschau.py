"""Macht aus den gerechneten Szenen PNGs und setzt die Texte ein.  python vorschau.py <ordner>"""
import glob, os, sys
from PIL import Image, ImageDraw, ImageFont
def szene(pfad):
    im = Image.open(pfad).convert('RGBA'); lay = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    for z in open(pfad[:-4] + '.txt', encoding='utf-8'):
        x, y, s, al, r, g, b, a, t = z.rstrip('\n').split('\t'); s = float(s); f = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', max(6, round(s * 0.95)))
        d.text((float(x), float(y)), t, font=f, anchor={'0': 'mm', '-1': 'lm', '1': 'rm'}[al], fill=(int(r), int(g), int(b), int(a)), stroke_width=max(1, round(s * 0.07)), stroke_fill=(10, 14, 26, int(a)))
    return Image.alpha_composite(im, lay).convert('RGB')
if __name__ == '__main__':
    for p in glob.glob(os.path.join(sys.argv[1], '*.ppm')): szene(p).save(p[:-4] + '.png')
