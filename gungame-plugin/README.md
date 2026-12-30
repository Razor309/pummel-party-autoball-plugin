# Waffenleiter (Gun Game)

BepInEx-Plugin für Pummel Party 1.14.1k, gehört zum Mod `MCP_Waffenleiter` (Generator `gungame.mjs`). Alle Mitspieler brauchen es in derselben Version. Nachrichtennummer 47.

## Was es macht

- Kills bringen die nächste Waffe: je zwei für die Waffen 1 bis 4, danach je einer. Die siebte ist das goldene Messer. Ein Treffer damit gewinnt.
- Messer in der Tasche: rechte Maustaste, V, rechter Stick gedrückt oder RB. Ein Stich tötet und wirft das Opfer eine ganze Waffe zurück, angefangene Kills sind weg. Der Stecher steigt nicht auf und kann 1,2 s nicht schießen.
- Anzeigen, Töne, Lichtsäule beim Aufstieg.

Schießen, Schaden, Tod, Wiedereinstieg und Punktetafel bleiben beim Spiel. Das Plugin entscheidet nur beim Host, wer auf- oder absteigt.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `src/Core` | Regeln, Waffenwerte, Nachrichten, Texte, Töne. Ohne Spiel testbar |
| `src/Plugin` | Verbindung zum Spiel |
| `tests` | Tests des Rechenkerns, `PatchCheck` prüft die Eingriffe an den echten Spieldateien |

## Absprachen mit dem Mod

- Ausgabestellen heißen `Ausgabe 1` bis `Ausgabe 7` und geben ihre Waffe an `Source`.
- Jede Waffe trägt ihre Stufe als `ItemPickupPriority`. Schaden, Pause und Streuung stellt das Plugin beim Erscheinen ein.
- Ein Punkt je Kill, 10 Leben. Aus `PointsToWin` der Mod liest das Plugin, wie viele der ersten Waffen zwei Kills brauchen: 11 = 7 + 4. Eingestellt wird das nur in `gungame.params.json` (`doubleKillWeapons`, 0 bis 6). `node tools/gungame-pruefen.mjs` gleicht das ab.

## Bauen und prüfen

Git Bash, ändert nichts im Spielordner: `bash pruefen.sh`. DLL: `src/Plugin/bin/Release/net472/GunGame.Plugin.dll`.

## Konfiguration

`BepInEx/config/freizeit.waffenleiter.cfg`. Abschnitt `Werte`: alle Zahlen, es gelten die des Hosts. Abschnitt `Test`: `Startstufe` (alle beginnen mit dieser Waffe) und `Diagnose` (schreibt Tode, Stiche und Waffentausch ins Log).
