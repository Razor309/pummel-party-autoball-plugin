# Farbflucht (Rennen nach dem Vorbild von Runbow)

BepInEx-Plugin für Pummel Party 1.14.1k. Es macht aus der fast leeren Minigame-Mod `MCP_Farbflucht` ein Rennen in Seitenansicht: Alle 1,62 s fegt eine neue Farbe durch den Hintergrund, und jeder Balken in dieser Farbe ist weg. Konzept mit allen Messwerten: `Konzept Runbow.md` im Vault.

**Stand 0.4.1.** Bauschritte 1 bis 7 fertig, 0.4.0 lief im Mod-Editor ein ganzes Spiel mit 8 Bots fehlerfrei, Sprunggefühl, Schläge und Töne hat Daniel am 2026-12-30 bestätigt. Neu in 0.4.1 ist die Vorbereitung für mehrere Menschen (Schritt 8): Die Uhr der Gäste springt bei Aussetzern der Leitung nicht mehr, Hinweis und Stille, wenn der Host hängt, spät geladene Figuren, Grund für jeden Sturz im Log. **0.4.1 spielt mit 0.4.0 zusammen**, das Nachrichtenformat ist gleich. Am 2026-12-30 lief 0.4.1 im Mod-Editor ein ganzes Spiel mit 8 Bots und kurz mit einem Menschen fehlerfrei, mit echten Mitspielern noch keine Fassung.

- `src/Core/`: Rechenkern ohne Unity. `Params.cs` Werte, `Track.cs` Strecke, `Sim.cs` Farbfront, Bewegung und Bildlauf, `Bot.cs` Bots, `Race.cs` Runden und Punkte (läuft nur beim Host), `Guest.cs` das Rennen auf den anderen Rechnern, `Wire.cs` Nachrichten, `Layout.cs` Bildausschnitt und Plätze der Namen, `Pictures.cs` alle Farben und Bilder, `Look.cs` gemeinsame Maße, `Tones.cs` Musik und Geräusche, `Cues.cs` was es seit dem letzten Schritt zu hören und zu sehen gibt, `Falls.cs` warum jemand raus ist. Rechnet 60 Schritte je Sekunde.
- `src/Plugin/`: Anbindung (fünf Eingriffe, siehe `Patches.cs` und `Puppet.cs`), Nachricht (`NetBridge.cs`), Tasten (`Controls.cs`), Haltungen bei Schlag und Treffer (`Puppet.cs`, aus Slap Party), Zeichnen (`Draw.cs`, aus Scheibenkick), Bild (`Scene.cs`), Bilder als Texturen (`Art.cs`), Ton (`Sounds.cs`), Texte de/en (`Texts.cs`), alles zusammen in `RaceGame.cs`.
- `tests/`: Tests des Rechenkerns, `Slaps.cs` für die Schläge, `Looks.cs` für Bild und Ton, `Preview.cs` und `Listening.cs` für Vorschau und Hörprobe, `Online.cs` mit simuliertem Netz, `Outages.cs` für Aussetzer der Leitung, mehrere Menschen je Rechner und die Sturzgründe. `vergleich/bahnen.txt` sind 400 Bahnen aus dem Rechenskript des Konzepts (`rennen.py`), `bahnen.py` erzeugt sie neu. `PatchCheck` wendet die Eingriffe auf die echten Spieldateien an und misst die Bots, `MonoHost` startet das in der Laufzeit des Spiels.

**Farbregel:** Ein Teil ist fest, wenn seine Farbe nicht die des Hintergrunds an der Stelle der Figur ist (`Front.At`). Nichts wird an- oder ausgeschaltet. Bild und Zusammenstoß nehmen dieselbe geknickte Kante (`Front.Edge`, Knick `Kink`). Gezeichnet wird nur, was zu sehen ist: `Front.Cut` schneidet jeden Balken in jedem Bild an der Kante ab, `EdgeCut` vergleicht das mit dem Zusammenstoß. `PlainColours` schaltet die Farbkorrektur der Kamera ab, damit die Farben so aussehen wie geprüft.

**Runden:** Das Spiel sieht nur eine Runde, die vier Rennen laufen darin. Das Plugin hält die Uhr des Spiels auf 60 s und stellt sie am Schluss auf 0 (wie Scheibenkick). Wer ausscheidet, wartet unsichtbar hinter der Kamera und wird dem Spiel nicht als tot gemeldet. Den ersten Countdown zählt das Spiel, ab Runde 2 das Plugin.

**Bildausschnitt:** Unsere Kamera füllt immer das ganze Spielbild. Der Boden liegt auf 14 % der Bildhöhe (`BarShare`), darunter ist Platz für die Punkteleiste des Spiels. `Camera.rect` und `pixelRect` werden nicht benutzt, sie liefern im Editor unerwartete Werte. Der Streifen hinter der Leiste ist grau, weil Schwarz „immer fest“ heißt.

**Bild und Ton:** alles gerechnet, keine Datei geladen, nichts aus dem Original.
- Ohne das Spiel ansehen und anhören: `dotnet tests/bin/Release/net10.0/Farbflucht.Tests.dll bild <Ordner>` (sechs Szenen als PPM, Figuren sind nur Platzhalter, Texte fehlen) und `... ton <Ordner>` (jeder Ton, die Musik, ein ganzes Rennen als WAV).
- Muster: Grün Punkte, Lila Schrägstriche, Orange Dreiecke, Blau Wellen, auf Balken kräftig, im Hintergrund schwach. Schalter `Muster`. `Marks` prüft, dass sie sich auch in Grau unterscheiden.
- Kulisse: Himmel, ferne und nahe Häuser laufen mit 6, 22 und 50 % des Bilds mit. Sie sind weiße Formen, die je Farbe eingefärbt werden.
- Musik: 16 Takte, ein Takt dauert genau einen Farbwechsel. Der erste Schlag fällt auf den Beginn des Durchfegens. `Sounds.Follow` hält sie an der Rundenuhr, auch bei Gästen, und stellt sie erst ab 0,06 s Abweichung nach.
- Die Bilder rechnet ein Thread beim Start des Spiels (rund 0,4 s), die Töne beim ersten Rennen (rund 1 bis 4 s). Bis dahin fehlt nur der Ton. Klappt das Rechnen der Bilder nicht, bleibt es bei glatten Farben.
- Sprache: `auto` nimmt die Sprache des Spiels, Deutsch oder sonst Englisch. Wer das Plugin schon vor 0.4.0 hatte, behält `de` aus seiner Datei.

**Bots:** 160 zufällige Tastenfolgen zu 1,5 s, die beste gewinnt. Das Rechnen verteilt sich auf die Reaktionszeit, höchstens 12 Schritte.

**Schläge:** J, linke Maustaste oder X, dazu die Richtung. Dauer 0,3 s, danach 0,5 s Pause, getroffen wird in den ersten 0,2 s, jeder höchstens einmal.
- Zur Seite: Vorstoß, wirft Getroffene rund 2,3 E weit. Nach oben: hebt um 2 E, einmal je Flug, verbraucht keinen Sprung. Nach unten: Sturz mit vollem Tempo, am Boden wird daraus ein Schlag zur Seite.
- Getroffene können 0,15 s nicht steuern und danach 0,6 s nicht noch einmal getroffen werden. Mit 0,25 s kam man vom Rand eines unteren Balkens fast nie zurück.
- Schläge gehen durch Balken hindurch. Wie das im Original ist, ist nicht bekannt.
- Alle Zeiten der Schläge zählen in Schritten in der Figur selbst (`Runner`), nicht nach der Rundenuhr. Gestellte Gast-Uhren stören sie deshalb nicht.
- Bots schlagen, wenn jemand in Reichweite ist und sie es selbst überleben (`Bot.Strike`, sie rechnen 1 s voraus). `BotSlapPause = 0` schaltet das ab, die Rennen laufen dann genau wie in 0.2.0.

**Fallen:** Die Startboxen sind 2,0 hoch, in `rennen.py` 2,3 (`bahnen.py` gleicht das an). Der Vergleich mit `rennen.py` läuft mit Sprungtempo 22, gespielt wird mit 22,8. Mit 60 Schritten je Sekunde ist der Sprung bei 22 nur 2,37 hoch statt der gemessenen 2,55. Wer Bewegung oder Strecke ändert, muss `Escapes` und `BotRaces` ansehen. Mit `PeekOpens = 0` sieht man einen Balken beim Hervorschauen nicht, er trägt aber noch.

**Online:** Nachrichtennummer 48.
- Jeder Rechner berechnet nur seine eigenen Figuren und meldet sie 30-mal je Sekunde. Deshalb reagieren die Tasten sofort, und niemand stürzt von einem Balken, den er noch sieht. Der Host berechnet Bots, Bildstand, Runden und Sieger und schickt immer den ganzen Stand, eine verlorene Nachricht schadet also nicht.
- Die Uhr eines Gastes läuft um die Laufzeit der Nachrichten hinter der des Hosts. Was ankommt, passt so genau zu dem, was er sieht. Kleine Abweichungen holt sie schrittweise auf. Zurück läuft sie nie: Kommen nach einem Aussetzer alte Nachrichten auf einmal an, übergeht sie diese. Hing der Host, stehen alle still, bis er sie eingeholt hat (Hinweis im Bild, Musik aus). Vor springt sie nur, wenn ein Gast mehr als 30 Schritte zurückliegt, also nach einem Hänger seines Rechners oder rund 2 s ohne Leitung.
- Treffer entscheidet der Host (`Race.Judge`). Es gilt, was der Schlagende gesehen hat: Der Host vergleicht mit den Plätzen, die er dessen Rechner für diesen Schritt geschickt hat. Den Stoß rechnet der Rechner des Getroffenen, sobald er davon erfährt. Treffer sind durchgezählt und stehen in jedem Stand, eine verlorene Nachricht schadet also nicht.
- Trophäe: Es zählt der Schritt der Berührung nach der Rundenuhr, nicht die Ankunft der Meldung. Der Host wartet, bis niemand mehr früher gewesen sein kann, höchstens 0,5 s. Im selben Schritt gewinnt, wer weiter ist, bei genauem Gleichstand die obere Startbox.
- Wer 3 s nichts meldet (kein Plugin, Verbindung weg), ist für die Runde raus. Verlässt jemand das Spiel, spielt der Host die Figur als Bot weiter.
- Fremde Figuren laufen zwischen zwei Nachrichten nach den Spielregeln weiter (`Sim.Guess`), höchstens 8 Schritte.
- **Nach einem Online-Spiel ins Log sehen** (ohne `Diagnose`): Jeder Rechner schreibt für seine Menschen den Grund jedes Sturzes und je Runde, wie viele Balken unter ihren Füßen verschwanden und wie viele davon ohne Vorwarnung. „UHR GESPRUNGEN“ oder „ohne Vorwarnung“ über 0 heißt: Jemand konnte es nicht kommen sehen. Dazu die längste Pause ohne Nachricht.
- **Wer Nachrichten, Strecke oder Regeln ändert, erhöht `Wire.Version`.** Verschiedene Fassungen spielen nicht zusammen und bekommen einen Hinweis im Bild.
- Fairness mit mehr Spielen messen: `SPIELE=120 AB=1000 dotnet tests/bin/Release/net10.0/Farbflucht.Tests.dll OnlineRaces` (rund 25 s), mit `PAUSE=0` ohne Schläge. Bis 80 ms je Weg gewinnen Host und Gäste gleich oft (1455 zu 1389). Bei 150 ms und 10 % Verlust haben Gäste mit Schlägen einen kleinen Vorteil (528 zu 419).

Einstellungen: `BepInEx\config\freizeit.farbflucht.cfg`, wird vor jedem Spiel neu gelesen. `Diagnose = true` schreibt jede Sekunde Werte ins Log.

Bauen und prüfen (Git Bash, ändert nichts im Spielordner): `bash pruefen.sh`

Ergebnis: `src/Plugin/bin/Release/net472/Farbflucht.Plugin.dll`, gehört nach `BepInEx\plugins\Farbflucht\`. Die Mod baut `node farbflucht.mjs` im Ordner `code` (braucht den offenen Mod-Editor).
