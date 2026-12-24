# Sideswipe-Plugin

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus einer leeren Minigame-Mod ein Rocket-League-Sideswipe mit echter Ballphysik.

- `src/Core/`: Ball, Auto, Ablauf, Nachrichten. Ohne Unity, hier testbar.
- `src/Plugin/`: Anbindung ans Spiel (vier Eingriffe, siehe `Patches.cs`), Arena, Autos, Anzeige.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.2.1 (Nachrichtenversion 3): Boost-Pads, Rammen, Tor-Explosion, Splitter, berechnete Geräusche und ausgebaute Autos (`Extras.cs`, `Effects.cs`, `Visuals.cs`). Arena mit eigenem Licht, Spielstand, Meldungen und Tank als Objekte in der Szene (`Hud.cs`), weil `OnGUI` im Mod-Editor nicht zu sehen ist. Im Mod-Editor mit bis zu 8 Bots und mit Tastatur getestet, online noch nicht.

Fallen: Die Position der Spielfigur ist die Körpermitte, nicht die Füße (`Height` in `SideswipeGame.cs`). Flächen, die sich verdecken sollen, brauchen Abstand, sonst mischt sie der Tiefenpuffer (Tankbalken). Fehlersuche: `Diagnose = true` in `BepInEx\config\freizeit.sideswipe.cfg`.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll`, gehört nach `BepInEx\plugins\Sideswipe\`. Jeder Mitspieler braucht dieselbe Version.

Nach jeder Änderung an Physik oder Nachrichten `Wire.Version` erhöhen.
