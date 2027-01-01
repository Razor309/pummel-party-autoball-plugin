# Pummel Party: Plugins

BepInEx-Plugins für Pummel Party 1.14.1k. Jeder Mitspieler braucht dieselben Plugins in derselben Version. Ausnahme ist die Ping-Anzeige, die braucht nur, wer sie sehen will.

| Ordner | Plugin | Mod |
|---|---|---|
| `sideswipe-plugin/` | Autoball, ab 0.4.0 auch Autokorb | `MCP_Sideswipe`, `MCP_Hoops` |
| `slapparty-plugin/` | Slap Party 2 | `MCP_Slap_Party_2` |
| `dodgeball-plugin/` | TF2 Dodgeball | `MCP_Dodgeball` |
| `blobvolley-plugin/` | Blob-Volleyball (Blobby Volley) | `MCP_Blob_Volley` |
| `haxball-plugin/` | Scheibenkick (HaxBall) | `MCP_Scheibenkick` |
| `farbflucht-plugin/` | Farbflucht (Runbow) | `MCP_Farbflucht` |
| `gungame-plugin/` | Waffenleiter (Gun Game) | `MCP_Waffenleiter` |
| `pfeilhagel-plugin/` | Pfeilhagel (TowerFall) | `MCP_Pfeilhagel` |
| `vollschwung-plugin/` | Vollschwung (Lethal League) | `MCP_Vollschwung` |
| `pinganzeige-plugin/` | Ping-Anzeige (Taste F8) | keine, wirkt in jeder Lobby |

Die Mods dazu baut das Repo `pummel-party-minigames`. Dort liegt dieses Repo als Ordner `plugins/`.

## Nachrichtennummern

Online erkennt das Spiel eine Nachricht nur an ihrer Nummer, sie muss bei allen Mitspielern gleich sein. Deshalb hat jedes Plugin eine feste Nummer in `NetBridge.cs`, unabhängig davon, welche Plugins sonst geladen sind:

| Nummer | Verwendung |
|---|---|
| 0 bis 6 | das Spiel selbst (1.14.1k) |
| 40 | Autoball ab 0.3.2 |
| 41 | Slap Party ab 0.3.1 |
| 42 | TF2 Dodgeball |
| 43 | Blobby Volley |
| 44 | HaxBall |
| 45 | Pfeilhagel (TowerFall) |
| 46 | Vollschwung (Lethal League) |
| 47 | Waffenleiter (Gun Game) |
| 48 | Farbflucht (Runbow), ab 0.2.0 |

Nächste freie Nummer: 49.

Ein neues Plugin nimmt die nächste freie Nummer. Ältere Fassungen nahmen einfach den nächsten freien Platz und passen online nicht zu den neuen.

## Bauen und prüfen

Git Bash, ändert nichts im Spielordner: `bash sideswipe-plugin/pruefen.sh`, `bash slapparty-plugin/pruefen.sh`

## Versionen

- Autoball: `v0.2.0`, `v0.2.1`, `v0.3.0`, `v0.3.1` (in diesen Tags liegt Autoball noch ganz oben im Repo), `v0.3.2`, `v0.5.3` (erste Fassung mit Autokorb).
- Weitere: `dodgeball-v0.1.3`, `dodgeball-v0.2.0` (Effekte und Töne), `pinganzeige-v0.1.0`, `blobvolley-v0.5.1`, `haxball-v0.1.3`.
- Slap Party: `slapparty-v0.3.0`, `slapparty-v0.3.1`. Ältere Fassungen wurden nicht committet.

Neue Version: `<Version>` in der `.csproj` des Plugins und den Stand in seiner README anpassen, `pruefen.sh`, committen, Tag setzen (`git tag -a v0.3.2` oder `git tag -a slapparty-v0.4.0`), neu bauen. Für Autoball danach `bash sideswipe-plugin/paket.sh`.

Beim Bauen schreibt .NET die Kennung des aktuellen Commits in die Datei. Die ZIPs von Autoball bis 0.3.1 entstanden vor dem Umzug in dieses Repo und tragen deshalb alte Kennungen, der Code ist derselbe (nachgebaut und verglichen).

## An Mitspieler verteilen

`python paket-alle.py` packt die im Spiel eingespielten Plugins, `bash paket-release.sh <ZIP> --ausfuehren` veröffentlicht sie als Release `paket-<Datum>`. Der Installationsassistent aus `pummel-party-minigames` lädt immer das neueste Release. Andere Releases hier deshalb nur mit `--latest=false` anlegen.

## Lizenz

[PolyForm Noncommercial 1.0.0](LICENSE.md): Du darfst alles hier nutzen, ändern und weitergeben, aber nicht kommerziell. Gib dabei die Lizenz und die Zeile „Required Notice“ mit.

Inoffizielles Fanprojekt. Pummel Party, BepInEx und die Spiele, die als Vorbild dienten, gehören ihren jeweiligen Rechteinhabern und fallen nicht unter diese Lizenz.
