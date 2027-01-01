"""Packt alle Plugins der Minigames in eine ZIP zum Weitergeben.
Genommen werden die im Spiel eingespielten DLLs, denn nur die sind getestet. PummelPartyMcp bleibt immer draussen.
Aufruf: python paket-alle.py [Zusatz im Namen, z. B. Entwurf]. Ergebnis: ../../weitergabe/Minigame-Plugins-<Datum>[-Zusatz].zip"""
import datetime, hashlib, pathlib, re, sys, zipfile
here = pathlib.Path(__file__).resolve().parent
game = pathlib.Path(r'C:\Program Files (x86)\Steam\steamapps\common\Pummel Party\BepInEx\plugins')
names = {  # Plugin-Ordner hier: (Ordner im Spiel, Minigame)
    'sideswipe': ('Sideswipe', 'Autoball und Autokorb'), 'slapparty': ('SlapParty', 'Slap Party 2'), 'dodgeball': ('Dodgeball', 'Dodgeball'),
    'blobvolley': ('BlobVolley', 'Blob-Volleyball'), 'haxball': ('Scheibenkick', 'Scheibenkick'), 'pfeilhagel': ('Pfeilhagel', 'Pfeilhagel'),
    'vollschwung': ('Vollschwung', 'Vollschwung'), 'gungame': ('GunGame', 'Waffenleiter'), 'farbflucht': ('Farbflucht', 'Farbflucht'),
    'pinganzeige': ('PingAnzeige', 'Ping-Anzeige (F8)')}
day = datetime.date.today().isoformat(); files, lines = [], [f'Minigame-Plugins, Stand {day}. Alle Mitspieler brauchen dasselbe Paket.', '']
for src, (folder, title) in names.items():
    v = re.search(r'<Version>(.*?)<', next((here / f'{src}-plugin/src/Plugin').glob('*.csproj')).read_text(encoding='utf-8'))[1]
    dll = (game / folder / f'{folder}.Plugin.dll').read_bytes()
    assert v.encode('utf-16le') in dll, f'{folder}: im Spiel liegt nicht {v}'
    for word in (here.parent.parent / 'privat.txt').read_text(encoding='utf-8').split():  # keine Pfade oder Adressen vom Baurechner mitgeben, Liste ausserhalb des Repos
        assert word.encode() not in dll and word.encode('utf-16le') not in dll, f'{folder}: enthaelt {word}'
    files.append((f'BepInEx/plugins/{folder}/{folder}.Plugin.dll', dll)); lines.append(f'{title}: {v}')
info = 'BepInEx/plugins/Minigame-Plugins.txt'
lines += ['', 'Dateien:'] + [n for n, _ in files] + [info]  # danach richten sich Installer und Deinstaller
files.append((info, ('\r\n'.join(lines) + '\r\n').encode('utf-8-sig')))
out = here.parent.parent / 'weitergabe'; out.mkdir(exist_ok=True)
z = out / ('Minigame-Plugins-' + '-'.join([day] + sys.argv[1:2]) + '.zip')
with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as f:
    for n, d in files: f.writestr(n, d)
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None and all(f.read(n) == d for n, d in files); inhalt = f.namelist()
assert not any('mcp' in n.lower() or n.endswith('.cfg') for n in inhalt)
print(z.name, z.stat().st_size // 1024, 'KB', hashlib.sha256(z.read_bytes()).hexdigest()[:16]); print('\n'.join(inhalt)); print('\n'.join(lines))
