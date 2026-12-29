# Scheibenkick (HaxBall-Plugin)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus der fast leeren Minigame-Mod `MCP_Scheibenkick` ein Fußballspiel mit Scheiben nach dem Vorbild von HaxBall: genau eine Schusstaste, alles andere macht die Physik. Konzept mit allen Messwerten: `Konzept HaxBall.md` im Vault.

- `src/Core/`: Physik, Ablauf, Bots, Nachrichten, Online-Abgleich. Ohne Unity, hier testbar. Rechnet in den Einheiten des Originals mit 60 Schritten je Sekunde.
- `src/Plugin/`: Anbindung ans Spiel (vier Eingriffe, siehe `Patches.cs`), Tasten (`Controls.cs`), Zeichnen (`Draw.cs`), Feld, Scheiben und Anzeige (`Scene.cs`), Töne (`Sounds.cs`), alles zusammen in `KickGame.cs`.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.1.3 (Nachrichtenversion 1, feste Nachrichtennummer 44). Im Mod-Editor lief es bis 0.1.2 mit 2, 4, 5 und 8 Bots fehlerfrei, auch mit Verlängerung und Unentschieden (Hauptchat). Tastatur und Maus geprüft (0.1.3), Controller, Töne und online noch nicht.

Online: Jeder rechnet seine eigene Scheibe und schickt seine letzten acht Schritte, der Host spielt sie Schritt für Schritt nach (`Host.Tape`). Ball, Tore und Uhr entscheidet der Host. Mitspieler setzen den Ball auf seinen Stand und rechnen die eigenen Schritte seitdem noch einmal darauf (`Guest.Again`). Schüsse und Tore haben keine eigenen Nachrichten, sie stehen im Zustand (`Kicks`, `Phase`, `Round`).

Rundenende: Die Mod hat nur die Endbedingung `Timer`. Das Plugin hält die Uhr des Spiels auf 60 s, blendet sie aus und stellt sie beim Host auf 0, sobald die Siegerschrift hinausgleitet (1,9 s). Bis zum Ergebnisbildschirm braucht das Spiel dann selbst noch 2 s.

Fallen: Alle Flächen liegen auf einer Ebene, nur `order` (sortingOrder) entscheidet, was oben liegt. Das Feld schwebt 40 Einheiten über dem Boden der Mod (`Draw.Lift`), dort stehen die unsichtbaren Spielfiguren. Legt der Host einen neuen `Host` an, muss er den alten mitgeben, sonst verwerfen Mitspieler seine Zustände als veraltet.

Farben: Die Kamera des Spiels verstärkt sie. `PlainColours` nimmt ihr nur die Farbkorrektur, damit die Werte aus dem Original ankommen (im Spiel nachgemessen). Kantenglättung hat sie keine, deshalb haben die Linien weiche Kanten (`Draw.Edge`).

Bots und Ecken: `dotnet run -c Release -- ecken` in `tests` misst, wie lange der Ball in Ecknähe liegt (2 Bots 28 %, echte Spieler in Video A 43 %).

Fehlersuche: `Diagnose = true` in `BepInEx\config\freizeit.scheibenkick.cfg`. Dort stehen auch alle Spielwerte und Tasten, online gelten die Spielwerte des Hosts.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Scheibenkick.Plugin.dll`, gehört nach `BepInEx\plugins\Scheibenkick\`. Jeder Mitspieler braucht dieselbe Version. Die Mod baut `node haxball.mjs` im Ordner `code` (braucht den offenen Mod-Editor).

Nach jeder Änderung an Physik oder Nachrichten `Wire.Version` erhöhen.
