# Slap-Party-Plugin

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus der Mod `MCP_Slap_Party_2` einen Plattform-Kampf nach Slap City mit eigenen Tasten für Schild, Griff, leichte und starke Schläge. Erste Figur: Ittle Dew.

- `src/Core/`: Regeln, Figurentabelle (`Moves.cs`), Schiedsrichter und Netzablauf (`World.cs`), Nachrichten, Testgegner. Ohne Unity, hier testbar.
- `src/Plugin/`: Anbindung ans Spiel. Tasten in `Controls.cs`, Figuren und Kamera in `SlapGame.cs`.
- `tests/`: Tests des Rechenkerns, auch mit simuliertem Netz (bis 80 ms je Weg, 5 % Verlust). `PatchCheck` und `MonoHost` wie beim Sideswipe-Plugin.

Stand 0.3.1: feste Nachrichtennummer 41. Seit 0.3.0 eigene Bewegungen je Schlag. `Poses.cs` beschreibt die Haltungen (ohne Unity, Zeiten aus den Trefferfenstern), `Puppet.cs` richtet die Knochen der Spielfigur danach aus. Zeichnung aller Posen: `python tests/posen_zeichnen.py ziel.png` nach `pruefen.sh`. Bewegungen mit zwei Bots im Spiel angesehen (Bilderserie: `tools/serie.mjs`, `tools/serie.py`). Effekte (`Fx.cs`) und echte Tastatur im Spiel geprüft, echter Controller und online noch nicht.

Tastentest ohne Bildschirm: `Testmodus = true` in der Konfiguration, im Mod-Editor mit zwei Bots (AI Only) starten, dann `cat tests/folgen/tastatur.txt tests/folgen/ablauf.txt` nach `BepInEx\config\slapparty-test.txt` schreiben. Ergebnis im Log (`TEST ...`). Prüft alles außer dem Gerät selbst.

Jeder Rechner rechnet seine eigenen Figuren, der Host entscheidet Treffer, Blocks und Griffe. Treffer gegen Spieler an anderen Rechnern hält er 6 Bilder (0,1 s) zurück, damit ein rechtzeitiger Schild noch zählt.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`. Ergebnis: `src/Plugin/bin/Release/net472/SlapParty.Plugin.dll`, gehört nach `BepInEx\plugins\SlapParty\`. Tasten stehen danach in `BepInEx\config\freizeit.slapparty.cfg`.

Fallen: Alle Mitspieler brauchen dieselbe Version dieses Plugins. Fassungen bis 0.3.0 vergaben die Nachrichtennummer nach Ladereihenfolge und passen online nicht zu neueren. Nach jeder Änderung an Regeln oder Nachrichten `Wire.Version` erhöhen. Die Bühnenmaße stehen in `Rules.cs` (`Stage`) und noch einmal im Generator `slapparty2.mjs`.
