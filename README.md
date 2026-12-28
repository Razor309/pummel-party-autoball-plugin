# Pummel Party: Plugins

BepInEx-Plugins für Pummel Party 1.14.1k. Jeder Mitspieler braucht dieselben Plugins in derselben Version.

| Ordner | Plugin | Mod |
|---|---|---|
| `sideswipe-plugin/` | Autoball | `MCP_Sideswipe` |
| `slapparty-plugin/` | Slap Party 2 | `MCP_Slap_Party_2` |

Die Mods dazu baut das Repo `pummel-party-minigames`. Dort liegt dieses Repo als Ordner `plugins/`.

## Bauen und prüfen

Git Bash, ändert nichts im Spielordner: `bash sideswipe-plugin/pruefen.sh`, `bash slapparty-plugin/pruefen.sh`

## Versionen

- Autoball: `v0.2.0`, `v0.2.1`, `v0.3.0`, `v0.3.1`. In diesen Tags liegt Autoball noch ganz oben im Repo.
- Slap Party: `slapparty-v0.3.0`. Ältere Fassungen wurden nicht committet.

Neue Version: `<Version>` in der `.csproj` des Plugins und den Stand in seiner README anpassen, `pruefen.sh`, committen, Tag setzen (`git tag -a v0.3.2` oder `git tag -a slapparty-v0.4.0`), neu bauen. Für Autoball danach `bash sideswipe-plugin/paket.sh`.

Beim Bauen schreibt .NET die Kennung des aktuellen Commits in die Datei. Die ZIPs von Autoball bis 0.3.1 entstanden vor dem Umzug in dieses Repo und tragen deshalb alte Kennungen, der Code ist derselbe (nachgebaut und verglichen).
