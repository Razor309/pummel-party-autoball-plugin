# Vollschwung-Plugin (englisch „Full Swing“)

Minigame nach dem Vorbild von Lethal League: Alle schlagen denselben Ball, jeder Schlag macht ihn schneller, ein fremder Ball wirft raus. Konzept, Herkunft aller Werte und Quellen: `workplace/Konzept Lethal League.md` im Vault.

**Stand 2026-12-30:** 0.2.0 hat den Test im Spiel mit 2, 4 und 8 Bots bestanden. Im Quelltext steht schon 0.2.1, nur ohne Spiel geprüft: Schläger verschwinden zwischen den Runden mit den Figuren, „VOLLTREFFER!“ steht auf dem oberen schwarzen Balken. Klang und echtes Netz hat noch niemand beurteilt.

**Neu in 0.2.0:** Ball im Stopp gesperrt, Übernahme nur beim Loslassen, niemand zweimal am selben Punkt, Zusammenstoß bei gleichzeitigen Schlägen. Bots halten Abstand. Verzerrung ohne zweite Kamera, Blitz schwächer und seltener. Tastenhilfe unter der Halle, dunkle Spielerfarben aufgehellt. Nachrichtenformat 2, also nicht mit 0.1.0 zusammen spielbar.

| Datei in `src/Core/` (ohne Unity) | Inhalt |
|---|---|
| `Rules.cs` | alle Zahlen (`Tuning`), Hallengrößen, Startplätze |
| `Ball.cs` | Flug, Abprallen, Trefferstopp, Tempo-Reihe, Richtungen |
| `Fighter.cs` | Laufen, Springen, Aufladen, Schläge, Reichweite |
| `World.cs` | Runde auf mehreren Rechnern: gemeinsamer Bildzähler, Berührungen, Rücknahme, Urteil des Hosts |
| `Wire.cs` | Nachrichtenformat, alles wird geprüft |
| `Bot.cs` | Bots in drei Stärken |
| `Canvas.cs`, `Scenery.cs` | Funken, Ringe, Halle, Kulisse, Tempotafel, Ball mit Spur, Schlussszene, Kamera-Ausschnitt |
| `Poses.cs`, `Tones.cs`, `Texts.cs` | Haltungen, berechnete Töne und Musik, alle Texte deutsch und englisch |

| Datei in `src/Plugin/` | Inhalt |
|---|---|
| `SwingGame.cs` | verbindet Spiel und Rechenkern: Spieler, Runden, Ausscheiden, Kamera, Schlussszene, Meldungen |
| `Patches.cs`, `Puppet.cs` | fünf Eingriffe ins Spiel, wirken nur in Mods, deren Name mit `MCP_Vollschwung` beginnt |
| `NetBridge.cs` | Nachricht mit der Nummer **46**, fest vergeben vom Hauptchat am 2026-12-30 |
| `Controls.cs` | Tastatur, Maus, Controller, alles einstellbar |
| `Look.cs` | zeigt die Bilder aus dem Rechenkern, Schläger, Bildverzerrung |
| `Sounds.cs`, `Hud.cs` | Töne über das Tonsystem des Spiels, Schrift |

- Längen rechnet der Kern in Einheiten des Originals (126 = eine Figur = 1,8 u), Zeiten in Bildern (60 je Sekunde).
- Halle und Kulisse zeichnet das Plugin. Die Mod (`vollschwung.mjs`) liefert nur Boden, Startplätze, Licht und Einstellungen.
- Einstellungen: `BepInEx\config\freizeit.vollschwung.cfg`. `[Bild]` schaltet weiße Blitze (auch ihre Stärke), Verzerrung, Wackeln und Nahaufnahmen, `[Werte]` gilt vom Host für alle.

## Prüfen
Git Bash, ändert nichts im Spielordner, etwa 10 s:

- `bash pruefen.sh` alles, `bash pruefen.sh netz` nur ein Teil (`ball figur nachrichten runden netz bild`)
- `dotnet tests/bin/Release/net10.0/Vollschwung.Tests.dll studie haufen` zeigt je Spielerzahl, wie dicht die Bots stehen und wie oft der Ball am selben Punkt getroffen wird
- `bash pruefen.sh --melden` legt die DLL nach bestandener Prüfung in `src/Plugin/bin/Release/net472/`
- `TROCKEN=1 node vollschwung.mjs` prüft die Mod ohne Spiel. **Ohne `TROCKEN=1` spricht der Generator das laufende Spiel an.**
- Bilder und Hörprobe ohne Spiel: in `tests/Vorschau` bauen, dann `dotnet bin/Release/net10.0/Vorschau.dll <Ordner>`. Figuren sind dort nur Strichfiguren.
