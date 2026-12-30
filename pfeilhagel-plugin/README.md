# Pfeilhagel (Arrow Hail)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus der fast leeren Minigame-Mod `MCP_Pfeilhagel` ein Bogenduell für 2 bis 8 im nächtlichen Gewächshaus. Alle Bilder, Töne, Arenen und Texte sind selbst entworfen und werden berechnet. Konzept: `Konzept TowerFall.md` im Vault.

- `src/Core/`: Bewegung, Pfeile, Ablauf, Bots, Nachrichten, Online-Abgleich, dazu Bild (`Art`, `Show`), Texte und Töne. Ohne Unity, hier testbar. 60 Schritte je Sekunde, 1 Einheit = 1 Kachel, Ränder verbunden.
- `src/Plugin/`: Anbindung ans Spiel (sechs Eingriffe, siehe `Patches.cs`), Tasten (`Controls.cs`), Zeichnen (`Painter.cs`), Haltung der Spielfiguren (`Puppet.cs`), alles zusammen in `HailGame.cs`.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.1.1: Nachrichtenversion 1, feste Nachrichtennummer 45. 0.1.0 lief im Spiel mit 4 Bots fehlerfrei (Hauptchat), 0.1.1 noch nicht. Tasten, Töne und online sind ungeprüft.

Online: Der Rechner des Getroffenen entscheidet über Treffer, Fang, Bombe und Frost, der Host über Kopfsprung, Aufheben, Kapseln, Runden und Punkte. Der Host führt über die Köcher eigene Bücher, Zustandsnachrichten ändern dort keine Pfeilzahl.

Rundenende: Die Mod hat nur die Endbedingung `Timer`. Das Plugin hält die Uhr des Spiels auf 60 s, blendet sie aus und stellt sie 3,5 s nach der Schlusstafel auf 0.

Punkteleiste: Sie verdeckt den unteren Bildrand. Die Arena endet deshalb bei 14 % der Bildhöhe (`View.cs`, einstellbar je Rechner: `Leiste` im Abschnitt „Bild“).

Fehlersuche: `Diagnose = true` in `BepInEx\config\freizeit.pfeilhagel.cfg`. Dort stehen auch alle Spielwerte und Tasten, online gelten die Spielwerte des Hosts.

## Bauen und prüfen (Git Bash, ändert nichts im Spielordner)

- `bash pruefen.sh`: alles, rund eine Minute
- `bash t.sh [teile]`: einzelne Teile des Rechenkerns
- `bash bilder.sh`: zeichnet neun Szenen nach `tests/bin/bild`, danach macht `python titelbild.py` dort einen Vorschlag für das Vorschaubild

Ergebnis: `src/Plugin/bin/Release/net472/Pfeilhagel.Plugin.dll`, gehört nach `BepInEx\plugins\Pfeilhagel\`. Jeder Mitspieler braucht dieselbe Version. Die Mod baut `node pfeilhagel.mjs` im Ordner `code` (braucht den offenen Mod-Editor).

Nach jeder Änderung an Regeln oder Nachrichten `Wire.Version` erhöhen.
