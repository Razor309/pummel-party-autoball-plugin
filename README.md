# Sideswipe-Plugin

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus einer leeren Minigame-Mod ein Rocket-League-Sideswipe mit echter Ballphysik.

- `src/Core/`: Ball, Auto, Ablauf, Nachrichten. Ohne Unity, hier testbar.
- `src/Plugin/`: Anbindung ans Spiel (vier Eingriffe, siehe `Patches.cs`), Arena, Autos, Anzeige.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.2.0 (Nachrichtenversion 2): zusätzlich Boost-Pads, Rammen, Tor-Explosion, Splitter, berechnete Geräusche und ausgebaute Autos (`Extras.cs`, `Effects.cs`, `Visuals.cs`). Im Spiel geladen, aber noch nicht in einer Partie geprüft.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll`, gehört nach `BepInEx\plugins\Sideswipe\`. Jeder Mitspieler braucht dieselbe Version.

Nach jeder Änderung an Physik oder Nachrichten `Wire.Version` erhöhen.
