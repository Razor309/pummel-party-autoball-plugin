# Farbflucht (Rennen nach dem Vorbild von Runbow)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus der fast leeren Minigame-Mod `MCP_Farbflucht` ein Rennen in Seitenansicht: Alle 1,62 s fegt eine neue Farbe durch den Hintergrund, und jeder Balken in dieser Farbe ist weg. Konzept mit allen Messwerten: `Konzept Runbow.md` im Vault.

**Stand 0.1.1.** Bauschritte 1 bis 4 gebaut. 0.1.0 lief im Mod-Editor ein ganzes Spiel mit 8 Bots fehlerfrei (Hauptchat, 2026-12-30). 0.1.1 ändert nur Darstellung und Höhe der Startboxen und ist im Spiel noch ungeprüft, ebenso Tasten und Sprunggefühl. Es fehlen: Online-Spiel (5), Schläge (6), Muster, Kulisse und Töne (7). Schwarz ist Boden, die vier Farben sind einfache Flächen.

- `src/Core/`: Rechenkern ohne Unity. `Params.cs` Werte, `Track.cs` Strecke, `Sim.cs` Farbfront, Bewegung und Bildlauf, `Bot.cs` Bots, `Race.cs` Runden und Punkte, `Layout.cs` Bildausschnitt und Plätze der Namen. Rechnet 60 Schritte je Sekunde.
- `src/Plugin/`: Anbindung (drei Eingriffe, siehe `Patches.cs`), Tasten (`Controls.cs`), Zeichnen (`Draw.cs`, aus Scheibenkick), Bild (`Scene.cs`), Texte de/en (`Texts.cs`), alles zusammen in `RaceGame.cs`.
- `tests/`: Tests des Rechenkerns. `vergleich/bahnen.txt` sind 400 Bahnen aus dem Rechenskript des Konzepts (`rennen.py`), `bahnen.py` erzeugt sie neu. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an und misst die Bots, `MonoHost` startet das in der Laufzeit des Spiels.

**Farbregel:** Ein Teil ist fest, wenn seine Farbe nicht die des Hintergrunds an der Stelle der Figur ist (`Front.At`). Nichts wird an- oder ausgeschaltet. Bild und Zusammenstoß nehmen dieselbe Kante. Im Bild verschwindet ein Balken von selbst, weil er genau den Farbton des Hintergrunds hat. Dafür schaltet `PlainColours` die Farbkorrektur der Kamera ab.

**Runden:** Das Spiel sieht nur eine Runde, die vier Rennen laufen darin. Das Plugin hält die Uhr des Spiels auf 60 s und stellt sie am Schluss auf 0 (wie Scheibenkick). Wer ausscheidet, wartet unsichtbar hinter der Kamera und wird dem Spiel nicht als tot gemeldet. Den ersten Countdown zählt das Spiel, ab Runde 2 das Plugin.

**Bildausschnitt:** Unsere Kamera füllt immer das ganze Spielbild. Der Boden liegt auf 14 % der Bildhöhe (`BarShare`), darunter ist Platz für die Punkteleiste des Spiels. `Camera.rect` und `pixelRect` werden nicht benutzt, sie liefern im Editor unerwartete Werte. Der Streifen hinter der Leiste ist grau, weil Schwarz „immer fest“ heißt.

**Bots:** 160 zufällige Tastenfolgen zu 1,5 s, die beste gewinnt. Das Rechnen verteilt sich auf die Reaktionszeit, höchstens 12 Schritte.

**Fallen:** Die Startboxen sind 2,0 hoch, in `rennen.py` 2,3 (`bahnen.py` gleicht das an). Der Vergleich mit `rennen.py` läuft mit Sprungtempo 22, gespielt wird mit 22,8. Mit 60 Schritten je Sekunde ist der Sprung bei 22 nur 2,37 hoch statt der gemessenen 2,55. Wer Bewegung oder Strecke ändert, muss `Escapes` und `BotRaces` ansehen. Mit `PeekOpens = 0` sieht man einen Balken beim Hervorschauen nicht, er trägt aber noch.

Eine Nachrichtennummer hat das Plugin noch nicht, es schickt nichts. Sie wird vor Bauschritt 5 vom Hauptchat vergeben.

Einstellungen: `BepInEx\config\freizeit.farbflucht.cfg`, wird vor jedem Spiel neu gelesen. `Diagnose = true` schreibt jede Sekunde Werte ins Log.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Farbflucht.Plugin.dll`, gehört nach `BepInEx\plugins\Farbflucht\`. Die Mod baut `node farbflucht.mjs` im Ordner `code` (braucht den offenen Mod-Editor).
