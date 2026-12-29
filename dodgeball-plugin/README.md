# Dodgeball-Plugin (im Bau)

Minigame nach TF2 Dodgeball: Eine zielsuchende Rakete jagt einen Spieler, er schlägt sie zurück, sie wird schneller. Konzept und Herkunft aller Werte: `workplace/Konzept TF2 Dodgeball.md` im Vault.

**Stand 2026-12-29:** 0.2.0, Bauschritte 1 bis 5: Rechenkern, Übergabe zwischen den Rechnern, Bots, dazu Plugin, Halle, Schulterkamera, Effekte und Töne. Lief am 2026-12-29 im Mod-Editor mit 8 und mit 2 Bots fehlerfrei, Effekte auf Bildern geprüft. Klang und Lautstärke hat noch niemand beurteilt. 0.1.3 lief im Mod-Editor mit Bots und mit einem Menschen, Zurückschlagen mit der linken Maustaste ist belegt. Rechte Maustaste, Springen und Controller sind noch nicht belegt. Mit geteiltem Bild und echtem Netz lief noch nichts. Es fehlen Alarmton, roter Rand, Pfeil, Tempoanzeige und Teams.

| Datei in `src/Core/` | Inhalt |
|---|---|
| `Tuning.cs` | alle Zahlen, einstellbar |
| `Arena.cs` | achteckige Halle, 42 breit, 12 hoch, Abprallen |
| `Rocket.cs` | Zustand der Rakete, Flug, Rückschlag, Lenkzeit, Treffer, Strafe fürs Zeitschinden |
| `Targeting.cs` | Zielwahl nach der Formel des Originals |
| `World.cs` | bis zu zwei Raketen auf mehreren Rechnern: Besitz, Prüfung durch den Host, Bild für die anderen |
| `Wire.cs` | das Nachrichtenformat (50 Byte), alles wird geprüft |
| `Round.cs` | nur beim Host: wann eine Rakete startet, zweite Rakete, Ende der Runde |
| `Bot.cs` | Bots in drei Stärken |
| `Shoulder.cs` | Ort der Schulterkamera |
| `Setup.cs` | Werte des Hosts an alle, Gruß der Mitspieler |
| `Tones.cs` | alle Töne, berechnet |
| `Shake.cs` | kurzes Wackeln der Kamera nach einer Explosion |

## Plugin

| Datei in `src/Plugin/` | Inhalt |
|---|---|
| `DodgeballGame.cs` | verbindet Spiel und Rechenkern: Spieler, Runden, Ausscheiden, Bots, Kamera, Warnungen |
| `Patches.cs` | fünf Eingriffe ins Spiel, wirken nur in einer Mod, deren Name mit `MCP_Dodgeball` beginnt |
| `NetBridge.cs` | Nachricht mit der festen Nummer |
| `Controls.cs` | Taste zum Zurückschlagen |
| `RocketLook.cs`, `View.cs` | Rakete mit Spur, Fadenkreuz und Hinweise je Teilbild |
| `Effects.cs` | Dunst, Ring und Zacken, Explosion, dazu alle Materialien (`Paint`) |
| `Sounds.cs` | spielt die Töne über das Tonsystem des Spiels ab |

- Laufen, Springen, Umsehen, Runden, Punkte und Zuschauen macht das Spiel selbst.
- Je Runde entsteht ein neues `World` mit der Rundennummer des Spiels. Nachrichten der Runde davor zählen dann nicht mehr.
- Der Host schickt jede Sekunde seine Werte an alle (`Setup.cs`). Sie stehen unter `[Werte]` in `BepInEx\config\freizeit.dodgeball.cfg`.
- Die Halle baut `dodgeball.mjs` im Repo `pummel-party-minigames` (Modelle: `assets/make_dodgeball.py`). `TROCKEN=1 node dodgeball.mjs` prüft ohne Spiel. Ihre Maße müssen zu `Arena.cs` passen.

- Das Vorschaubild rechnet `python vorschau.py` (etwa 70 s, mit `1` dahinter grob in 15 s), Ergebnis `assets/out/vorschau_dodgeball.png`.

## Nachrichtennummer

**42**, fest vergeben vom Hauptchat am 2026-12-29. Lücken in der Nummerntabelle füllt `NetBridge.cs` wie Autoball 0.3.2 mit dem Eintrag `PluginLuecke`.

## Wer entscheidet

- **Der Rechner des Gejagten.** Er rechnet die Rakete gegen die eigene, genaue Position. Sein Fenster ist deshalb bei jedem Ping gleich.
- **Der Host prüft** Besitzer, Flugnummer, Abstand und Abklingzeit, wählt das nächste Ziel und meldet es. Tempo und Zahl der Rückschläge bestimmt nur er.
- **Alle anderen** sehen ein Bild, das gerade so viel langsamer fliegt, dass es mit der Nachricht ankommt.
- Wer 1 s plus zweimal Ping nichts von sich hören lässt, gilt als getroffen.

## Prüfen

Git Bash, ändert nichts im Spielordner: `bash pruefen.sh`, einzelne Tests mit ihrem Namen dahinter.

Töne ohne Spiel anhören: `dotnet tests/bin/Release/net10.0/Dodgeball.Tests.dll Toene tests/bin/toene` schreibt sie als WAV-Dateien.

## Fallen

- In der Mod-Szene gibt es nur die Shader `Standard` und `Sprites/Default`. Aufhellen geht über den Sprite-Shader mit Farbe mal 16 und Deckkraft durch 16 (`Paint.Bright`).
- `m_cameraShake` des Spiels gehört zur gemeinsamen Kamera der Spielsteuerung, nicht zur Schulterkamera. Darum rechnet `Shake.cs` selbst. Es dreht nur das Bild, die Zielrichtung merkt nichts davon, und es beachtet die Einstellung „Kamerawackeln“ des Spiels.
- Das Spiel hat nur einen Zuhörer. `Sounds.cs` legt jeden Ton so um ihn herum, wie ihn der nächste Mensch an diesem Rechner hört.
- Der Mod-Editor setzt im Testspiel jede Bildfolge alle Kameras auf volle Größe und hängt alle Anzeigen an seine eigene Kamera. Darum stellt `View.Show` die Kamera jedes Mal neu ein, und darum ist das geteilte Bild im Editor nicht prüfbar.
- Das Spiel rechnet Licht einfach: Bildfarbe = Materialfarbe mal Licht. Damit lässt sich die Helligkeit der Halle vorher ausrechnen.

- `Rocket.Dir` ist absichtlich nicht auf Länge 1 gebracht. Daraus entsteht das Abbremsen in Kurven.
- Die Halle darf nicht kleiner werden: Unter 33 Einheiten Abstand ist ein gerades Duell bei Höchsttempo wegen der Abklingzeit von 0,75 s nicht zu überleben (Test `DuelNeedsRoom`). Der Generator der Mod muss dieselben Maße benutzen.
- Nach jeder Änderung an Regeln oder Nachrichten `Wire.Version` erhöhen.
- Endet die Runde nach 90 s genau in dem Moment, in dem ein Mitspieler getroffen wird, kann sein Rechner ihn für tot halten, der Host aber nicht. Es gilt der Host: im Plugin erst mit dessen Ergebnis abrechnen.
- Ein neues Feld in `Tuning.cs` ändert die Nachricht mit den Werten, also auch dann `Wire.Version` erhöhen.
