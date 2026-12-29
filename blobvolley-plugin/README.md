# Blob-Volleyball (Plugin im Bau)

BepInEx-Plugin für Pummel Party 1.14.1k: Volleyball mit springenden Blobs, zwei Teams, 2 bis 8 Spieler. Konzept: `Konzept Blobby Volley.md` im Vault.

**Stand 2026-12-29:** Version 0.5.1 (Bots laufen beim Mitrücken nicht mehr hin und her) ist gebaut, aber noch nicht im Spiel getestet. 0.5.0 (Bots rücken zum Ball mit, Ballanzeige blinkt mit dem Tempo) hat den Test im Spiel mit 2 und 8 Bots bestanden. **Noch nicht von Hand gespielt, Töne noch nicht angehört, noch nie wirklich online.** Der Netzabgleich ist nur simuliert geprüft (Bauschritt 6). Der Testablauf zu zweit steht im Konzept. Vorgänger liegen unter `fertig/`: 0.1.0 mit Grundformen, 0.2.0 ohne Ton, 0.3.0 mit altem Netzabgleich, 0.4.0 mit alten Anzeigen, 0.4.1 vor dem Feinschliff, 0.5.0 mit unruhigen Mitspielern. Versionen ab 0.4.0 spielen nicht mit älteren zusammen (`Wire.Version` 2).

DLL zum Testen: `src/Plugin/bin/Release/net472/BlobVolley.Plugin.dll`. `pruefen.sh` baut nach `src/Plugin/bin/pruefen/` und legt die DLL erst mit `bash pruefen.sh --melden` dorthin, und nur, wenn alles bestanden ist. Mod: `node blobvolley.mjs` im Ordner `code` baut `MCP_Blob_Volley` (steuert das Spiel, macht nur der Hauptchat). Das Plugin greift in Mods ein, deren Name mit `MCP_Blob` beginnt.

**Nachrichtennummer: 43** (fest, vom Hauptchat am 2026-12-29 vergeben). Steht in `NetBridge.cs`. Lücken in der Nummerntabelle füllt das Plugin wie Autoball 0.3.2 mit `PluginLuecke`.

- `src/Core/`: Parameter, Feld, Blob, Ball, Ablauf, Bots, Netzabgleich (`Sync.cs`), Nachrichten (`Wire.cs`). Ohne Unity, hier testbar.
- `src/Look/`: alles Sichtbare außer den Texten und alle Töne, ohne Unity. `Cues.cs` = wann etwas zu hören ist, `Tones.cs` berechnet die Töne. `Stage.cs` = welches Bild wo liegt, `Beach.cs` und `Pictures.cs` malen, `Wobble.cs` = Verformung und Umriss der Blobs.
- `src/Plugin/`: Anbindung ans Spiel. `BlobGame.cs` verbindet Spiel und Rechenkern, `View.cs` bringt die Bilder aus `Stage` in die Szene und schreibt die Texte, `Controls.cs` liest Tasten.
- `tests/`: Tests des Rechenkerns. `Reference.cs` enthält drei Ballwechsel einer unabhängigen Vergleichsrechnung, `NetTests.cs` spielt ganze Runden über simulierte Leitungen. `PatchCheck` und `MonoHost` prüfen die Eingriffe an den echten Spieldateien, ohne das Spiel zu starten.

Prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`, nur bestimmte Tests: `bash pruefen.sh Netz`

Netz messen (Blocks, Rettungen, Ablehnungsgründe): `dotnet tests/bin/Release/net10.0/BlobVolley.Tests.dll netz`

Aussehen ansehen, ohne das Spiel: `dotnet tests/bin/Release/net10.0/BlobVolley.Tests.dll bild <Ordner>` schreibt vier Szenen als PPM (ohne Texte), die vierte ist die Vorlage fürs Vorschaubild. `bash vorschau.sh` macht daraus mit Titel `assets/out/vorschau_blobvolley.png`. Mit `ton <Ordner>` entstehen die Töne und 30 s Spiel zweier Bots als WAV.

Feldbreiten messen: `bash felder.sh runden=300 nur=3-4 ExtraHalf=1`. Bots spielen alle Aufstellungen, jeder Parameter lässt sich mit seinem Namen setzen. Botstärke: `reaktion=`, `fehler=`, `ideen=`.

## Gut zu wissen

- 50 Punkte des Originals = 1 Einheit. Das Netz steht bei x = 0, der Boden bei y = 0, `Pos` eines Blobs ist die Mitte seiner Sohle.
- Ein Rechenschritt ist immer 1/75 s Physik. Das Spieltempo ändert nur, wie viele Schritte pro Sekunde laufen (`Match.Rate`). Flugbahnen bleiben dadurch gleich.
- Bots probieren zufällige Züge mit der echten Physik durch und führen den besten leicht ungenau aus. `Normal` ist so eingestellt, dass 1 gegen 1 etwa so lange Ballwechsel hat wie in den Originalvideos.
- Eine breite Hälfte ist ein Nachteil für das eigene Team, weil der Ball nur 12 Einheiten weit fliegt.
- Der Ball verlässt einen Blob immer gleich schnell. Kleinste Unterschiede im Treffpunkt wachsen mit jeder Berührung stark an. Zwei Rechner kommen deshalb nie von selbst auf dieselbe Bahn: Online muss jede Berührung mit Ort und Richtung übertragen werden.
- `Match.Turn` zählt jede neue Ballbahn (Aufschlag, Berührung, Fehler). Der Host nimmt die Berührung mit der nächsten Nummer an. Eine schon vergebene Nummer nimmt er nur an, wenn diese Berührung früher war als seine. Dann nimmt er alles seither zurück (`TakeBack`), aber nie über einen Punkt hinweg.
- Nachrichten tragen die gemeinsame Netzzeit des Spiels. Der Empfänger rechnet den Ball um die Laufzeit voraus und prüft dabei, ob eigene Blobs damals im Weg standen (`Forward`, `_trail`).
- Bis 0,35 s nach einer Berührung schickt der Host den Ball vom Moment der Berührung, nicht den von jetzt. Sonst fliegt er beim Host schon durch Blobs, von deren Berührung er noch nichts weiß.
- `Match.Hits` zählt für Bild und Ton jede Berührung einmal, auch die Vorschau (`Preview`). `Turn` taugt dafür nicht, denn dieselbe Berührung kann eine neue Nummer bekommen.
- Die Vorschau ist ein zweiter Ball nur fürs Bild. `ShownBall` zeigt sie, `Ball` bleibt unberührt.
- Die Uhr des Spiels zeigt die Zeit des Plugins und bleibt bei 1 stehen, solange der letzte Ballwechsel läuft. Danach beendet der Host die Runde mit `EndRound`.
- Alle Bilder malt das Plugin selbst, einmal im Hintergrund beim ersten Rundenstart (rund 1 s). Solange der Strand fehlt, ist der Hintergrund einfarbig blau.
- Das Spiel zeigt unten in der Mitte seine Karten (untere 16 % des Bildes) und rechts oben die Uhr (rund 11 % der Bildhöhe). `Stage.ScoreInset` hält unsere Punkte davon weg.
- Alles liegt flach in z = 0 mit `Sprites/Default`, `sortingOrder` entscheidet, was vorn ist. Licht im Mod spielt keine Rolle.
- Schlag und Pfiff laufen über `AudioSystem.PlayOneShot`, das Meer über eine eigene Tonquelle am Mischer des Spiels, damit sie mit der Runde verschwindet. `Cues` vergleicht nur den Spielstand von Bild zu Bild und nutzt keine Ereignisse, sonst hörten Gäste fremde Berührungen nicht.
- Mischt das Spiel im linearen Farbraum, passt `Rgba.ForLinear` die Deckkraft an. Welcher Farbraum läuft, fragt das Plugin zur Laufzeit ab.
- Bei Fehlern `Diagnose` in `freizeit.blobvolley.cfg` einschalten. Punkte, Rundenende und abgelehnte Berührungen stehen immer im Log, nach einer Online-Runde auch eine Zeile „Netz als …“ mit Laufzeit und Sprüngen.

Vom Vorbild (Blobby Volley 2, GPL) sind nur Zahlen und Regeln übernommen, kein Quelltext, keine Bilder, keine Töne.
