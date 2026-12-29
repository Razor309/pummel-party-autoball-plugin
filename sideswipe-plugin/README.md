# Autoball und Autokorb (Sideswipe-Plugin)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus einer leeren Minigame-Mod ein Rocket-League-Sideswipe mit echter Ballphysik. Der Name der Mod bestimmt die Spielart: `MCP_Sideswipe` = Autoball (Tore), `MCP_Hoops` = Autokorb (Körbe).

- `src/Core/`: Ball, Auto, Ablauf, Nachrichten. Ohne Unity, hier testbar.
- `src/Plugin/`: Anbindung ans Spiel (vier Eingriffe, siehe `Patches.cs`), Arena, Autos, Anzeige.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.5.3 (Nachrichtenversion 6, feste Nachrichtennummer 40 statt der nächsten freien), Sideswipe 2, Fahrwerte aus dem Originalvideo (Test `AsMeasured`, Tabelle im Konzept): Autos mit Nase, Dach und Rädern fahren auch an Wand und Decke, dazu Air Roll, Flip Reset und Red, Purple, Gold und White Shot. Jeder rechnet sein eigenes Auto und erkennt seine Schüsse selbst, der Host prüft sie und gibt Lage und Schüsse an alle weiter. Mitfahrende Kamera (`Follow` in `Hud.cs`), Stadion und Autos (`Visuals.cs`), Effekte und berechnete Töne (`Effects.cs`), Material und Texturen (`Art.cs`), Zusatztasten (`Keys.cs`). Im Mod-Editor mit bis zu 8 Bots getestet, Zusatztasten und online noch nicht.

Autokorb (Bauschritte 1 bis 6 aus „Konzept Rocket League Hoops“): Ring, Netz und Zählen stehen in `src/Core/Hoop.cs`, die Startwerte in `Params.ForHoops`, die Halle mit Rängen, Banden und Körben in `src/Plugin/Court.cs`. Netz und Ring gibt es nur für den Ball, Autos fahren hindurch. Nach einem Korb sinkt der Ball erst durch das Netz (Phase `Sink`), dann explodiert er (Ereignis `Burst`). Die Bots stehen in `src/Core/HoopBot.cs`: Einer je Team geht zum Ball, der hinterste wartet an der eigenen Wand über dem Ring, die übrigen bleiben hinter dem Ball. Wie stark sie sind, bestimmt dort vor allem `ShotRange`. Schlägt ein Verteidiger einen Ball weg, der sonst im Korb gelandet wäre, meldet der Host `Save` („GEHALTEN!“, ohne Punkte). Die Kamera zeigt im Korbmodus immer den Boden und lässt darunter Platz für die Punktekarten des Spiels.

Reihenfolge der Autos: Wer in der Liste vorn steht, darf keinen Vorteil haben. Deshalb rammen alle Autos mit dem Stand vom Bildanfang (`UpdateRams`), im Korbmodus wechselt die Reihenfolge am Ball je Bild, und alle Autos des Hosts sehen in einem Bild denselben Ball (`_seenBall`), auch wenn eines davon gerade schießt.

In einer Mod-Szene sind nur `Standard` und `Sprites/Default` geladen. Echtes Leuchten entsteht deshalb mit `Art.Tint` (Farbe hoch, Deckkraft runter).

Tests einzeln: `Sideswipe.Tests.dll "nur=Korb"` oder `"ohne=Partien"` (Text aus dem Testnamen).

Fallen: In der Mod-Szene gibt es nur die Shader `Standard` und `Sprites/Default`. `Art.Flat`, `Blend` und `Add` laufen deshalb alle über den Sprite-Shader. Der schreibt keine Tiefe und beachtet weder Kachelung noch Versatz der Textur. Was sich verdecken soll, braucht eine feste Zeichenreihenfolge (`sortingOrder`, in der Halle über `Layers` in `Court.cs`). Die Position der Spielfigur ist die Körpermitte, nicht die Füße (`Height` in `SideswipeGame.cs`). Flächen, die sich verdecken sollen, brauchen Abstand, sonst mischt sie der Tiefenpuffer (Tankbalken). Fehlersuche: `Diagnose = true` in `BepInEx\config\freizeit.autoball4.cfg`. Diese Datei hält auch Tasten und Schalter für Autokorb, nur dessen Spielwerte stehen in `freizeit.autokorb1.cfg`.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll`, gehört nach `BepInEx\plugins\Sideswipe\`. Jeder Mitspieler braucht dieselbe Version.

Nach jeder Änderung an Physik oder Nachrichten `Wire.Version` erhöhen.

Weitergeben: `bash paket.sh` packt die ZIP nach `../../../weitergabe`.
