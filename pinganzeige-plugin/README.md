# Ping-Anzeige-Plugin

BepInEx-Plugin für Pummel Party 1.14.1k. Es zeigt oben rechts den Ping: beim Host den aller Mitspieler, bei den anderen nur den eigenen. In der Lobby an, im Spiel aus, F8 schaltet um. Es verschickt nichts, braucht keine Nachrichtennummer, und nur wer die Anzeige sehen will, muss es installieren.

- `src/Core/PingBook.cs`: Farben, schlechtester Wert, Schwankung, Sichtbarkeit. Ohne Unity, hier testbar.
- `src/Plugin/GameReader.cs`: die einzige Stelle, die ins Spiel greift (nur lesend).
- `src/Plugin/Plugin.cs`: Einstellungen und Anzeige.
- `tests/`: Tests des Rechenkerns. `PatchCheck` liest erfundene Spieler durch die echte Spielbibliothek.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`. Ergebnis: `src/Plugin/bin/Release/net472/PingAnzeige.Plugin.dll`, gehört nach `BepInEx\plugins\PingAnzeige\`. Einstellungen danach in `BepInEx\config\freizeit.pinganzeige.cfg`.

Stand 0.1.0: am 2026-12-29 allein im Spiel getestet (lokale Lobby und ein Minispiel mit Bot): Punkte 1 bis 3 unten bestanden. Zu Punkt 4: Das Feld verdeckt in der Lobby halb den Namen des vierten Spielers und den Rand der Karte. **Online noch nicht getestet**, echte Ping-Werte hat also noch niemand gesehen.

Gut zu wissen: Das Spiel misst nur alle 4 s und glättet die Werte. Eine neue Lobby braucht deshalb etwa 20 s, bis die Zahlen stimmen.

## Testauftrag für das Spiel

1. Allein eine Lobby öffnen: Feld oben rechts, eigene Zeile mit „Host“, keine Fehler im Log.
2. F8 blendet aus und wieder ein.
3. Spiel mit Bots starten: Anzeige verschwindet von selbst, F8 holt sie zurück. **Bleibt sie an, lebt das Lobby-Objekt im Spiel weiter** (`GameReader.InLobby` anpassen).
4. Verdeckt das Feld etwas Wichtiges in der Lobby? Bild machen.
5. Online zu zweit: beide sehen ähnliche Werte, auch bei Umleitung über Steam.
