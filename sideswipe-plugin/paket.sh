#!/bin/bash
# Packt das gebaute Plugin zum Weitergeben. Vorher: bash pruefen.sh
# Ergebnis: ../../../weitergabe/Autoball-Plugin-<Version>.zip, wird im Spielordner entpackt.
cd "$(dirname "$0")" || exit 1
python - <<'P'
import re, zipfile, hashlib, pathlib
v = re.search(r'<Version>(.*?)<', open('src/Plugin/Sideswipe.Plugin.csproj', encoding='utf-8').read())[1]
dll = pathlib.Path('src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll').read_bytes()
assert v.encode('utf-16le') in dll, 'DLL passt nicht zur Version, erst bauen'
out = pathlib.Path('../../../weitergabe'); out.mkdir(exist_ok=True); z = out / f'Autoball-Plugin-{v}.zip'
with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as f: f.writestr('BepInEx/plugins/Sideswipe/Sideswipe.Plugin.dll', dll)
print(z.resolve(), hashlib.sha256(z.read_bytes()).hexdigest().upper()); print(zipfile.ZipFile(z).namelist())
P
