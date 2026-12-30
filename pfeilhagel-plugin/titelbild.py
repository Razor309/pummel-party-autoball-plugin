"""Vorschlag für das Vorschaubild der Mod, nach tests/bin/bild. Erst ansehen, dann von Hand nach assets/out kopieren.  python titelbild.py   (vorher: bash bilder.sh)"""
import os, subprocess, sys
from PIL import Image
hier = os.path.dirname(os.path.abspath(__file__)); code = os.path.join(hier, '..', '..')
im = Image.open(os.path.join(hier, 'tests', 'bin', 'bild', 'titel.png')).convert('RGB'); w, h = im.size
im = im.crop((int(w * .43), int(h * .23), int(w * .92), int(h * .72))); roh = os.path.join(hier, 'tests', 'bin', 'bild', 'titel_roh.png'); im.save(roh)
subprocess.run([sys.executable, os.path.join(code, 'tools', 'titel.py'), roh, os.path.join(hier, 'tests', 'bin', 'bild', 'vorschau_pfeilhagel.png'), 'PFEILHAGEL', 'Fang, was du kannst. Schieß, was du hast.'], check=True)
