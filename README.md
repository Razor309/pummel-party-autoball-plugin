# Autoball (Sideswipe-Plugin)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus einer leeren Minigame-Mod ein Rocket-League-Sideswipe mit echter Ballphysik.

- `src/Core/`: Ball, Auto, Ablauf, Nachrichten. Ohne Unity, hier testbar.
- `src/Plugin/`: Anbindung ans Spiel (vier Eingriffe, siehe `Patches.cs`), Arena, Autos, Anzeige.
- `tests/`: Tests des Rechenkerns. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an, `MonoHost` startet das in der Laufzeit des Spiels.

Stand 0.3.1 (Nachrichtenversion 5), Sideswipe 2, Fahrwerte aus dem Originalvideo (Test `AsMeasured`, Tabelle im Konzept): Autos mit Nase, Dach und Rädern fahren auch an Wand und Decke, dazu Air Roll, Flip Reset und Red, Purple, Gold und White Shot. Jeder rechnet sein eigenes Auto und erkennt seine Schüsse selbst, der Host prüft sie und gibt Lage und Schüsse an alle weiter. Mitfahrende Kamera (`Follow` in `Hud.cs`), Stadion und Autos (`Visuals.cs`), Effekte und berechnete Töne (`Effects.cs`), Material und Texturen (`Art.cs`), Zusatztasten (`Keys.cs`). Im Mod-Editor mit bis zu 8 Bots getestet, Zusatztasten und online noch nicht.

In einer Mod-Szene sind nur `Standard` und `Sprites/Default` geladen. Echtes Leuchten entsteht deshalb mit `Art.Tint` (Farbe hoch, Deckkraft runter).

Fallen: Die Position der Spielfigur ist die Körpermitte, nicht die Füße (`Height` in `SideswipeGame.cs`). Flächen, die sich verdecken sollen, brauchen Abstand, sonst mischt sie der Tiefenpuffer (Tankbalken). Fehlersuche: `Diagnose = true` in `BepInEx\config\freizeit.autoball4.cfg`.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Sideswipe.Plugin.dll`, gehört nach `BepInEx\plugins\Sideswipe\`. Jeder Mitspieler braucht dieselbe Version.

Nach jeder Änderung an Physik oder Nachrichten `Wire.Version` erhöhen.

## Versionen

Jede weitergegebene Version hat ein Tag (`v0.3.1`). Neue Version: `<Version>` in `src/Plugin/Sideswipe.Plugin.csproj` und den Stand hier anpassen, `bash pruefen.sh`, committen, `git tag -a v<Version>`, dann neu bauen und `bash paket.sh` (packt die ZIP nach `../../weitergabe`).

Beim Bauen schreibt .NET die Kennung des aktuellen Commits in die Datei. Die ZIPs bis 0.3.1 entstanden vor dem Umzug in dieses Repo und tragen deshalb alte Kennungen, der Code ist derselbe (nachgebaut und verglichen).

Die Mod für den Workshop (`MCP_Sideswipe`) baut das Repo `pummel-party-minigames`.
