using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BlobVolley.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static partial class Tests
{
    const float Dt = BlobSim.StepTime;
    static int _failed;

    static void Check(bool ok, string what) { if (!ok) { _failed++; Console.WriteLine("    FEHLER: " + what); } }
    static void Near(float value, float want, float tolerance, string what) =>
        Check(Math.Abs(value - want) <= tolerance, $"{what}: {value:0.###} statt {want:0.###}");
    /// The concept allows 2 % between our values and the original.
    static void Like(float value, float original, string what) => Near(value, original, original * 0.02f, what);

    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "felder") return FieldStudy.Run(args.Skip(1).ToArray());
        if (args.Length > 1 && args[0] == "bild") return Preview.Run(args[1]);
        if (args.Length > 0 && args[0] == "netz") return NetStudy();
        if (args.Length > 1 && args[0] == "ton") return Listening.Run(args[1]);
        var tests = new (string, Action)[]
        {
            ("Parameter: Tabelle vollstaendig, Grenzen greifen", ParamsTable),
            ("Parameter: hin und zurueck gleich, zu kurze Daten schaden nicht", ParamsTransfer),
            ("Feld: waechst mit dem kleineren Team, das groessere hat etwas mehr Boden", FieldWidths),
            ("Blob: laeuft sofort voll und steht sofort, auch in der Luft", BlobRuns),
            ("Blob: Sprunghoehe und Dauer wie im Original", BlobJumps),
            ("Blob: gehaltene Taste springt nach der Landung wieder", BlobJumpsAgain),
            ("Blob: bleibt zwischen Wand und Netz", BlobStaysInHalf),
            ("Ball: Tempo nach jeder Beruehrung gleich, Richtung nur vom Treffpunkt", BallHit),
            ("Ball: weitester Schlag reicht 12 Einheiten", BallReach),
            ("Ball: Wand ohne Verlust, keine Decke", BallWalls),
            ("Ball: Netz haelt, Kante bremst ohne die Richtung zu verziehen", BallNet),
            ("Ball: bleibt im Feld (alle Teamgroessen, 200 Zufallsfluege)", BallStaysInside),
            ("Original: drei ganze Ballwechsel gleichen der Vergleichsrechnung", LikeReference),
            ("Aufschlag: Ball steht, faellt nach 3 s von selbst", ServeHangs),
            ("Regeln: Boden gibt dem Gegner Punkt und Aufschlag", GroundGivesPoint),
            ("Regeln: drei Beruehrungen erlaubt, die vierte ist ein Fehler", FourthTouch),
            ("Regeln: Beruehrungen zaehlen je Team, der Gegner setzt sie zurueck", TouchesPerTeam),
            ("Regeln: Sperre zaehlt schnelle Folgetreffer nicht", TouchLock),
            ("Regeln: der Gegner hebt die Sperre auf", LockEndsWithOpponent),
            ("Blob: wer gegen das Netz drueckt, trifft den Ball von weiter vorn", PushingAgainstNet),
            ("Regeln: Mitspieler stoeren einander nicht, nur einer trifft", Mates),
            ("Ablauf: Pause 0,9 s, Blobs laufen weiter, toter Ball ignoriert sie", PauseRuns),
            ("Ablauf: wer zuerst 7 hat, gewinnt", SevenWins),
            ("Ablauf: Zeitgrenze, laufender Ballwechsel und Gleichstand", TimeLimit),
            ("Tempo: steigt nach 12 s bis 120, mit dem Aufschlag wieder normal", Ramp),
            ("Tempo: Ergebnis haengt nicht von der Bildrate ab", FrameRate),
            ("Bots: sehen genau, wo der Ball landet", BotForecast),
            ("Bots: bringen den Aufschlag ueber das Netz", BotServe),
            ("Bots: warten ihre Reaktionszeit ab", BotReaction),
            ("Bots: im Team geht nur einer zum Ball", BotTeam),
            ("Bots: lassen Menschen in Ruhe, gleiche Zahl ergibt gleiches Spiel", BotMixed),
            ("Bots: stark schlaegt schwach", BotStrength),
            ("Bots: spielen jede Aufstellung zu Ende, auch ueber Update", BotMatches),
            ("Nachrichten: Einstellungen, Stand und Beruehrung kommen unveraendert an", WireRoundTrip),
            ("Nachrichten: Kaputtes und Fremdes wird verworfen", WireRejects),
            ("Netz: ein fremder Blob trifft nur ueber seine Meldung", RemoteOnlyReports),
            ("Netz: der Host uebernimmt die Beruehrung und holt die Laufzeit auf", HostAccepts),
            ("Netz: der Host lehnt Unmoegliches und Ueberholtes ab", HostRefuses),
            ("Netz: gemeldete Beruehrungen zaehlen wie eigene, auch mit Sperre", ReportedTouchesCount),
            ("Netz: am Boden wartet der Host kurz auf einen nahen Mitspieler", GroundGrace),
            ("Netz: der Mitspieler entscheidet keine Punkte", GuestNeverJudges),
            ("Netz: der Mitspieler uebernimmt den Stand, alte Staende nicht", GuestLoads),
            ("Netz: die eigene Beruehrung bleibt, bis der Host geantwortet hat", GuestPrediction),
            ("Bild: Ball und Blob laufen zwischen den Rechenschritten glatt weiter", SmoothPicture),
            ("Aussehen: Blob quillt in 0,24 s auf und zurueck, bei Sprung, harter Landung und beim Laufen", WobbleCurve),
            ("Bots: Mitspieler ruecken halb zum Ball mit", BotsFollow),
            ("Bots: warten ohne zu zittern", BotsCalm),
            ("Aussehen: Ballanzeige blinkt mit dem Spieltempo", MarkerBlinksWithSpeed),
            ("Aussehen: Anzeigen des Spiels verdecken unsere nicht", ClearOfGameDisplay),
            ("Aussehen: Umriss des Blobs passt zu den Trefferkreisen", BlobOutline),
            ("Aussehen: Kamera zeigt immer das ganze Feld, der Strand fuellt das Bild", CameraFrame),
            ("Aussehen: Schatten und Ballanzeige wie im Original", ShadowsAndMarker),
            ("Aussehen: halb durchsichtige Flaechen gleich, wie auch immer das Spiel Farben mischt", LinearColors),
            ("Aussehen: Bilder vollstaendig, Blobbild passt zum Umriss", PicturesFit),
            ("Aussehen: Ball dreht sich in Flugrichtung, schneller Ball schneller", BallTurns),
            ("Aussehen: Bild folgt dem Spiel, Tropfen nur nach Beruehrungen", StageFollows),
            ("Ton: Schlag ist kurz und dumpf mit Klick", ToneHit),
            ("Ton: Pfiff trillert wie eine Pfeife", ToneWhistle),
            ("Ton: Meer laeuft ohne Naht, Wellen kommen und gehen", ToneSea),
            ("Ton: Pfiff bei Start und Punkt, Schlag je Beruehrung, sonst still", CuesFollow),
            ("Ton: schneller Ball schlaegt lauter", CuesLoudness),
            ("Ton: eine Beruehrung zu viel gibt Schlag und Pfiff", CuesFourthTouch),
            ("Ton: eine Beruehrung zu viel ist auch beim Mitspieler nur einmal zu hoeren", CuesFourthTouchOnline),
            ("Ton: berichtigte Beruehrung nicht doppelt", CuesOnlyOnce),
            ("Ton: genau ein Pfiff zum Ende", CuesEnd),
            ("Ton: Gast hoert dasselbe wie der Host", CuesGuest),
            ("Netz: die fruehere Beruehrung gewinnt, egal wessen Meldung zuerst da ist", EarlierTouchWins),
            ("Netz: zurueckgenommene Beruehrung laesst die Sperre stehen", TakenBackKeepsLock),
            ("Netz: verpasste Zeit wird mit den eigenen Blobs nachgespielt", ReplaysOwnBlobs),
            ("Netz: ueberstimmte Beruehrung ist vergessen", OverruledIsForgotten),
            ("Netz: fremde Beruehrung ist im Bild sofort zu sehen", RemoteTouchShownAtOnce),
            ("Netz: neu gezaehlte Beruehrung ist keine zweite", RenumberedTouch),
            ("Netz: Blocks sind auch bei schlechter Leitung fair", FairBlocks),
            ("Netz: Uhrfehler, Aussetzer, Haenger, Aussteiger", Troubles),
            ("Netz: ganze Spiele mit Verzoegerung und Verlust enden ueberall gleich", OnlineMatches),
            ("Ablauf: Zufallsspiele in allen Teamgroessen laufen sauber zu Ende", RandomMatches),
        };
        if (args.Length > 0) tests = tests.Where(t => t.Item1.Contains(args[0], StringComparison.OrdinalIgnoreCase)).ToArray();     // only tests with this word
        foreach (var (name, run) in tests)
        {
            int before = _failed;
            try { if (!Task.Run(run).Wait(30000)) { Console.WriteLine($"FEHLER  {name}\n    haengt, Abbruch"); return 1; } } catch (Exception e) { _failed++; e = e.InnerException ?? e; Console.WriteLine("    AUSNAHME: " + e.GetType().Name + " " + e.Message); }
            Console.WriteLine((_failed == before ? "ok      " : "FEHLER  ") + name);
        }
        Console.WriteLine(_failed == 0 ? $"\nAlle {tests.Length} Tests bestanden." : $"\n{_failed} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    // ---- helpers

    static readonly BlobInput Idle = new BlobInput(), Jump = new BlobInput { Jump = true };
    static BlobInput Run(int move, bool jump = false) => new BlobInput { Move = move, Jump = jump };
    static BlobInput[] None(Match m) => new BlobInput[m.Blobs.Length];

    static Match Started(int left = 1, int right = 1, int server = 0, Action<Params> change = null)
    {
        var p = new Params(); change?.Invoke(p);
        var m = new Match(p, left, right); m.Start(server); return m;
    }

    /// Puts the ball in play above the given place, falling straight down.
    static void Drop(Match m, float x, float y = 5f) { m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(x, y) }; }

    static int StepUntil(Match m, Func<bool> done, int max = 2000)
    {
        int n = 0; var none = None(m);
        while (!done() && n < max) { m.Step(none); n++; }
        Check(n < max, "erwarteter Zustand kam nicht"); return n;
    }

    /// Lets the ball hit the ground on the side of the given team, far away from the blobs. Ends in the pause.
    static void Mistake(Match m, int team)
    {
        for (int i = 0; i < m.Blobs.Length; i++) m.Blobs[i].Pos = new Vec(m.Blobs[i].Team == 0 ? m.Field.Left : m.Field.Right, 0);
        Drop(m, team == 0 ? -1.5f : 1.5f, 2f);
        StepUntil(m, () => m.Phase != Phase.Rally);
    }

    // ---- tests

    static void ParamsTable()
    {
        Check(Params.Defs.Length == (int)P.Count, "Anzahl Definitionen passt nicht zum Enum");
        var d = new Params();
        Check(new Params().Sanitize().SameAs(d), "Standardwerte sollten unveraendert gueltig sein");
        d[P.BallRadius] = float.NaN; d[P.HitSpeed] = 99; d[P.Touches] = 2.6f; d[P.Rate] = 110; d[P.RampMax] = 80;
        d.Sanitize();
        Near(d[P.BallRadius], 0.63f, 0, "ungueltiger Wert"); Near(d[P.HitSpeed], 28, 0, "Obergrenze");
        Near(d[P.Touches], 3, 0, "ganze Zahl"); Near(d[P.RampMax], 110, 0, "Hoechsttempo nie unter dem Grundtempo");
    }

    static void ParamsTransfer()
    {
        var a = new Params(); a[P.RunSpeed] = 8; a[P.PointsToWin] = 11;
        Check(Params.FromArray(a.ToArray()).SameAs(a), "Werte veraendert");
        Check(Params.FromArray(new[] { 60f })[P.RunSpeed] == 6.75f, "fehlende Werte sollen Standard sein");
        Check(!a.SameAs(new Params()), "Unterschied nicht erkannt");
    }

    static void FieldWidths()
    {
        var p = new Params(); float[] half = { 8, 10, 12, 14 };
        for (int l = 1; l <= 4; l++) for (int r = 1; r <= 4; r++)
        {
            var f = new Field(p, l, r);
            float both = half[Math.Min(l, r) - 1];
            Near(f.Left, -both - (l > r ? 0.5f : 0), 0, $"links {l} gegen {r}"); Near(f.Right, both + (r > l ? 0.5f : 0), 0, $"rechts {l} gegen {r}");
        }
        var m = Started(1, 3);
        Check(m.Blobs.Count(b => b.Team == 0) == 1 && m.Blobs.Count(b => b.Team == 1) == 3, "Teams falsch besetzt");
        Near(m.Blobs[0].Pos.X, -4, 1e-4f, "Startplatz wie im Original");
        Near(m.Blobs[1].Pos.X, 8.5f / 6, 1e-4f, "Startplatz 1 von 3"); Near(m.Blobs[2].Pos.X, 4.25f, 1e-4f, "Startplatz 2 von 3"); Near(m.Blobs[3].Pos.X, 8.5f * 5 / 6, 1e-4f, "Startplatz 3 von 3");
        Check(m.Blobs.All(b => b.Grounded), "Start am Boden");
    }

    static void BlobRuns()
    {
        var p = new Params(); var b = new BlobState();
        for (int i = 0; i < 75; i++) { BlobSim.Step(p, ref b, Run(1)); if (i == 0) Like(b.Pos.X / Dt, 6.75f, "erster Schritt"); }
        Like(b.Pos.X, 337.5f / 50, "Weg nach 1 s");
        float x = b.Pos.X; BlobSim.Step(p, ref b, Idle); Near(b.Pos.X, x, 0, "steht sofort");
        BlobSim.Step(p, ref b, Run(-1, true)); Like(x - b.Pos.X, 6.75f * Dt, "Absprung mit vollem Tempo"); Check(!b.Grounded, "in der Luft");
        x = b.Pos.X; BlobSim.Step(p, ref b, Run(1, true)); Like(b.Pos.X - x, 6.75f * Dt, "Richtungswechsel in der Luft");
    }

    static void BlobJumps()
    {
        // held for n steps; height and duration of the original in its own units
        foreach (var (hold, height, steps, what) in new[] { (999, 249.12f, 66, "gehalten"), (33, 249.12f, 57, "bis zum hoechsten Punkt"), (1, 132f, 34, "getippt"), (5, 159.45f, 38, "kurz") })
        {
            var p = new Params(); var b = new BlobState(); int n = 0; float top = 0;
            do { BlobSim.Step(p, ref b, new BlobInput { Jump = n < hold }); n++; top = Math.Max(top, b.Pos.Y); } while (!b.Grounded && n < 200);
            Like(top, height / 50, "Hoehe " + what); Near(n, steps, 1, "Dauer in Schritten " + what);
        }
    }

    static void BlobJumpsAgain()
    {
        var p = new Params(); var b = new BlobState(); int landings = 0;
        for (int i = 0; i < 200; i++) { BlobSim.Step(p, ref b, Jump); if (b.Grounded) landings++; }
        Check(landings == 3, $"{landings} Landungen in 200 Schritten statt 3");
    }

    static void BlobStaysInHalf()
    {
        var m = Started(2, 1);
        for (int i = 0; i < 300; i++) { m.Ball = new BallState { Pos = new Vec(0, 30) }; m.Step(new[] { Run(-1), Run(1, true), Run(1) }); }
        Near(m.Blobs[0].Pos.X, m.Field.Left, 1e-4f, "wie im Original bis zur Koerpermitte an die Wand");
        Near(m.Blobs[1].Pos.X, -0.8f, 1e-4f, "Bauch liegt am Netz an"); Near(m.Blobs[2].Pos.X, m.Field.Right, 1e-4f, "rechte Wand");
    }

    static void BallHit()
    {
        var p = new Params();
        foreach (var (at, dir, what) in new[] {
            (new Vec(0, 2.3f), new Vec(0, 1), "Kopf mittig"),
            (new Vec(0.7f, 1.27f + 0.7f), new Vec(1, 1), "Kopf schraeg"),
            (new Vec(-1.2f, 0.63f), new Vec(-1, 0), "Bauch seitlich") })
            foreach (var speed in new[] { new Vec(), new Vec(3, -30), new Vec(-15, 9) })
            {
                var ball = new BallState { Pos = at, Vel = speed }; var blob = new BlobState { Vel = speed * -0.5f };
                Check(BallSim.Hit(p, ref ball, blob), "kein Treffer: " + what);
                Like(ball.Vel.Length, 984.2f / 50, "Tempo " + what);
                Check(Vec.Dot(ball.Vel.NormalizedOr(new Vec()), dir.NormalizedOr(new Vec())) > 0.9999f, $"Richtung {what}: {ball.Vel}");
            }
        var far = new BallState { Pos = new Vec(0, 2.5f), Vel = new Vec(1, 1) };
        Check(!BallSim.Hit(p, ref far, new BlobState()) && far.Vel.X == 1, "Treffer ohne Beruehrung");
        var inside = new BallState { Pos = new Vec(0, 0.63f) };
        Check(BallSim.Hit(p, ref inside, new BlobState()) && inside.Vel.Y > 19, "Ball genau in der Mitte geht nach oben");
    }

    static void BallReach()
    {
        var p = new Params(); float v = p[P.HitSpeed] * (float)Math.Sqrt(0.5);
        var b = new BallState { Pos = new Vec(0, 5), Vel = new Vec(v, v) }; Vec last; int n = 0;
        do { last = b.Pos; BallSim.Fly(p, ref b); } while (b.Pos.Y >= 5 && n++ < 300);
        Like(last.X, 12, "Weite auf gleicher Hoehe");
    }

    static void BallWalls()
    {
        var p = new Params(); var f = new Field(p, 1, 2);
        var b = new BallState { Pos = new Vec(-7.5f, 6), Vel = new Vec(-12, 3) };
        Check(!BallSim.Bounce(p, f, ref b), "Wand ist kein Boden"); Near(b.Vel.X, 12, 1e-4f, "links"); Near(b.Vel.Y, 3, 0, "Hoehe bleibt"); Near(b.Pos.X, -8 + 0.63f, 1e-4f, "Lage links");
        b = new BallState { Pos = new Vec(9.6f, 6), Vel = new Vec(12, 3) }; BallSim.Bounce(p, f, ref b); Near(b.Vel.X, -12, 1e-4f, "rechts");
        b = new BallState { Pos = new Vec(3, 40), Vel = new Vec(1, 9) }; BallSim.Bounce(p, f, ref b); Near(b.Vel.Y, 9, 0, "keine Decke"); Near(b.Pos.Y, 40, 0, "keine Decke");
        b = new BallState { Pos = new Vec(3, 0.5f), Vel = new Vec(4, -10) };
        Check(BallSim.Bounce(p, f, ref b), "Boden nicht gemeldet"); Near(b.Vel.Y, 9.5f, 1e-3f, "Boden"); Near(b.Vel.X, 3.8f, 1e-3f, "Boden quer"); Near(b.Pos.Y, 0.63f, 1e-4f, "Lage am Boden");
    }

    static void BallNet()
    {
        var p = new Params(); var f = new Field(p, 1, 1);
        var b = new BallState { Pos = new Vec(-0.6f, 2), Vel = new Vec(10, -2) };
        BallSim.Bounce(p, f, ref b); Near(b.Vel.X, -10, 1e-4f, "Netz von links"); Near(b.Pos.X, -0.77f, 1e-4f, "Lage am Netz");
        b = new BallState { Pos = new Vec(0.6f, 2), Vel = new Vec(-10, -2) }; BallSim.Bounce(p, f, ref b); Near(b.Vel.X, 10, 1e-4f, "Netz von rechts");
        // edge, hit from straight above: 84 % remain; grazing: 95 %; in between the direction is mirrored exactly
        float top = 4.32f;
        b = new BallState { Pos = new Vec(0, top + 0.7f), Vel = new Vec(0, -10) }; BallSim.Bounce(p, f, ref b); Near(b.Vel.Y, 8.367f, 0.01f, "Kante quer");
        b = new BallState { Pos = new Vec(0, top + 0.7f), Vel = new Vec(10, 0) }; BallSim.Bounce(p, f, ref b); Near(b.Vel.X, 9.487f, 0.01f, "Kante laengs");
        b = new BallState { Pos = new Vec(0, top + 0.7f), Vel = new Vec(6, -8) }; BallSim.Bounce(p, f, ref b);
        Near(b.Vel.Length, (float)Math.Sqrt(0.7 * 64 + 0.9 * 36), 0.01f, "Kante schraeg, Tempo"); Near(b.Vel.X / b.Vel.Y, 0.75f, 1e-3f, "Kante schraeg, Richtung");
        Near((b.Pos - new Vec(0, top)).Length, 0.77f, 1e-3f, "Lage an der Kante");
        // already leaving: must not be turned back
        b = new BallState { Pos = new Vec(0.6f, 2), Vel = new Vec(5, 0) }; BallSim.Bounce(p, f, ref b); Check(b.Vel.X > 0, "Ball wird ins Netz zurueckgeworfen");
    }

    static void BallStaysInside()
    {
        var r = new Random(3); var p = new Params();
        for (int k = 0; k < 200; k++)
        {
            var f = new Field(p, 1 + k % 4, 1 + k / 4 % 4); int side = r.Next(2) * 2 - 1;
            var b = new BallState { Pos = new Vec(side * (1f + 5f * (float)r.NextDouble()), 1 + 8 * (float)r.NextDouble()) };
            double a = r.NextDouble() * Math.PI * 2; b.Vel = new Vec((float)Math.Cos(a), (float)Math.Sin(a)) * p[P.HitSpeed];
            for (int i = 0; i < 750; i++)
            {
                Vec before = b.Pos; BallSim.Fly(p, ref b); BallSim.Bounce(p, f, ref b);
                bool inside = b.Pos.IsFinite && b.Pos.X > f.Left + 0.62f && b.Pos.X < f.Right - 0.62f && b.Pos.Y > 0.62f;
                bool through = before.X * b.Pos.X < 0 && Math.Max(before.Y, b.Pos.Y) < 4.3f;
                if (!inside || through) { Check(false, $"Flug {k}, Schritt {i}: {before} -> {b.Pos}"); return; }
            }
        }
    }

    /// Every touch magnifies the smallest rounding error many times, so after a few touches no two calculations agree.
    /// Therefore the ball is put back on the reference every 25 steps, and in between it has to match closely.
    static void LikeReference()
    {
        int points = 0; float worst = 0;
        foreach (var (server, steps, keys, wanted) in Reference.Rallies)
        {
            var m = Started(1, 1, server, p => p[P.Touches] = 5);
            var input = keys.Split(' ').Select(s => s.Split('x').Select(int.Parse).ToArray()).SelectMany(a => Enumerable.Repeat(a[1], a[0])).ToArray();
            var want = wanted.Split(' ').Select(s => s.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToDictionary(a => (int)a[0]);
            Check(input.Length == steps, "Eingaben unvollstaendig");
            for (int n = 1; n <= steps; n++)
            {
                Check(m.Phase == Phase.Serve || m.Phase == Phase.Rally, $"Ballwechsel endet zu frueh in Schritt {n}");
                int k = input[n - 1];
                m.Step(new[] { Run((k >> 1 & 1) - (k & 1), (k & 4) != 0), Run((k >> 4 & 1) - (k >> 3 & 1), (k & 32) != 0) });
                if (!want.TryGetValue(n, out var w)) continue;
                float off = new[] { (m.Ball.Pos - new Vec(w[1], w[2])).Length, (m.Ball.Vel - new Vec(w[3], w[4])).Length * Dt, (m.Blobs[0].Pos - new Vec(w[5], w[6])).Length, (m.Blobs[1].Pos - new Vec(w[7], w[8])).Length }.Max();
                points++; worst = Math.Max(worst, off);
                if (off > 0.01f) { Check(false, $"Schritt {n}: {off:0.000} daneben, Ball {m.Ball.Pos}"); break; }
                m.Ball = new BallState { Pos = new Vec(w[1], w[2]), Vel = new Vec(w[3], w[4]) };
            }
            Check(m.Phase == Phase.Pause && m.Score[0] + m.Score[1] == 1, "Bodenkontakt nicht im selben Schritt wie im Original");
        }
        Console.WriteLine($"    {points} Vergleichspunkte, groesste Abweichung {worst:0.0000} Einheiten");
    }

    static void ServeHangs()
    {
        var m = Started(1, 2, 1); Vec at = m.Ball.Pos;
        Near(at.X, 4.25f, 1e-4f, "Mitte der rechten Haelfte"); Near(at.Y, 200f / 50, 0.08f, "Hoehe");
        Check(m.Phase == Phase.Serve && m.Events.Any(e => e.Type == MatchEventType.Serve && e.Team == 1), "Aufschlag nicht gemeldet");
        int n = StepUntil(m, () => m.Phase == Phase.Rally); Near(n * Dt, 3, 0.03f, "Zeit bis zum Fallen");
        StepUntil(m, () => m.Phase != Phase.Rally); Check(m.Score[0] == 1 && m.Server == 0, "fallen gelassener Aufschlag ist ein Fehler");
        m = Started(); m.Step(new[] { Jump, Idle }); n = 1;
        while (m.Phase == Phase.Serve && n < 60) { Check(m.Ball.Pos.Y == at.Y, "Ball bewegt sich vor der Beruehrung"); m.Step(new[] { Jump, Idle }); n++; }
        Check(m.Phase == Phase.Rally && m.Touches[0] == 1 && m.Ball.Vel.Y > 15, "Aufschlag durch Beruehrung");
    }

    static void GroundGivesPoint()
    {
        foreach (int team in new[] { 0, 1 })
        {
            var m = Started(1, 1, team); m.Events.Clear(); Mistake(m, team);
            Check(m.Score[1 - team] == 1 && m.Score[team] == 0 && m.Server == 1 - team, $"Punkt nach Fehler von Team {team}");
            Check(m.Events.Count(e => e.Type == MatchEventType.Point) == 1 && m.Events.Last().Team == 1 - team, "Punkt nicht genau einmal gemeldet");
            StepUntil(m, () => m.Phase == Phase.Serve); Check(Math.Sign(m.Ball.Pos.X) == (team == 0 ? 1 : -1), "Aufschlag auf der falschen Seite");
            Check(m.Touches[0] == 0 && m.Touches[1] == 0, "Beruehrungen nicht zurueckgesetzt");
        }
    }

    /// Drops the ball on the head of the blob and waits until the lock is over.
    static void Touch(Match m, int blob)
    {
        Drop(m, m.Blobs[blob].Pos.X, 2.35f); m.Step(None(m));
        for (int i = 0; i < 12 && m.Phase == Phase.Rally; i++) m.Step(None(m));
    }

    static void FourthTouch()
    {
        var m = Started();
        for (int i = 1; i <= 3; i++) { Touch(m, 0); Check(m.Phase == Phase.Rally && m.Touches[0] == i, $"Beruehrung {i}: Phase {m.Phase}, Zaehler {m.Touches[0]}"); }
        Touch(m, 0); Check(m.Phase == Phase.Pause && m.Score[1] == 1 && m.Server == 1, "vierte Beruehrung ist kein Fehler");
    }

    static void TouchesPerTeam()
    {
        var m = Started(2, 2);
        Touch(m, 0); Touch(m, 1); Touch(m, 0); Check(m.Touches[0] == 3, "zaehlt nicht je Team");
        Touch(m, 2); Check(m.Touches[0] == 0 && m.Touches[1] == 1, "Gegner setzt nicht zurueck");
        Touch(m, 1); Check(m.Phase == Phase.Rally && m.Touches[0] == 1 && m.Touches[1] == 0, "neue Zaehlung nach dem Gegner");
        Touch(m, 0); Touch(m, 0); Touch(m, 1); Check(m.Phase == Phase.Pause && m.Score[1] == 1, "vierte Beruehrung des Teams ist kein Fehler");
    }

    static void TouchLock()
    {
        // second hit after n steps: 10 are still locked, 11 count (as in the original)
        foreach (var (gap, count) in new[] { (1, 1), (10, 1), (11, 2) })
        {
            var m = Started(); Drop(m, m.Blobs[0].Pos.X, 2.35f); m.Step(None(m));
            for (int i = 1; i < gap; i++) m.Step(None(m));
            Drop(m, m.Blobs[0].Pos.X, 2.35f); m.Step(None(m));
            Check(m.Touches[0] == count, $"{gap} Schritte danach: {m.Touches[0]} statt {count}");
            Check(m.Ball.Vel.Y > 19, "auch ein gesperrter Treffer lenkt den Ball ab");
        }
    }

    static void LockEndsWithOpponent()
    {
        var m = Started();
        foreach (int blob in new[] { 0, 1, 0 }) { Drop(m, m.Blobs[blob].Pos.X, 2.35f); m.Step(None(m)); }
        Check(m.Touches[0] == 1 && m.Touches[1] == 0, $"schneller Ballwechsel am Netz: {m.Touches[0]} und {m.Touches[1]} statt 1 und 0");
    }

    static void PushingAgainstNet()
    {
        float Side(int move)
        {
            var m = Started(); m.Blobs[0].Pos = new Vec(-0.8f, 0); Drop(m, -0.8f, 2.35f); m.Step(new[] { Run(move), Idle });
            Near(m.Blobs[0].Pos.X, -0.8f, 1e-4f, "Blob bleibt am Netz"); return m.Ball.Vel.X;
        }
        Near(Side(0), 0, 1e-3f, "stehend"); Check(Side(1) < -1, "drueckend sollte der Ball leicht nach hinten gehen");
    }

    static void Mates()
    {
        var m = Started(3, 1);
        for (int i = 0; i < 60; i++) { m.Ball = new BallState { Pos = new Vec(0, 30) }; m.Step(new[] { Run(1), Idle, Run(-1), Idle }); }
        Check(m.Blobs[0].Pos.X > m.Blobs[2].Pos.X, "Mitspieler laufen nicht durcheinander durch");
        // both overlap the ball: only the closer one hits, whatever its place in the list
        foreach (int near in new[] { 0, 1 })
        {
            m = Started(2, 1); m.Blobs[near].Pos = new Vec(-5, 0); m.Blobs[1 - near].Pos = new Vec(-5.5f, 0); m.Events.Clear();
            Drop(m, -4.9f, 2.2f); m.Step(None(m));
            var hits = m.Events.Where(e => e.Type == MatchEventType.Touch).ToList();
            Check(hits.Count == 1 && hits[0].Blob == near && m.Touches[0] == 1, $"Treffer: {string.Join(",", hits.Select(h => h.Blob))} statt {near}");
        }
    }

    static void PauseRuns()
    {
        var m = Started(1, 1, 0); Mistake(m, 0);
        float fast = m.Ball.Vel.Length; Check(fast < 8, "Ball verliert kein Tempo");
        m.Blobs[0].Pos = new Vec(m.Ball.Pos.X - 0.3f, 0); float x = m.Blobs[1].Pos.X; int touches = m.Touches[0], n = 0;
        while (m.Phase == Phase.Pause && n < 500) { m.Step(new[] { Idle, Run(-1) }); n++; if (n == 20) { Check(m.Blobs[1].Pos.X < x - 1, "Blob steht in der Pause"); Check(m.Ball.Vel.Length < 8 && m.Touches[0] == touches, "toter Ball wird noch geschlagen"); } }
        Near(n * Dt, 0.9f, 0.03f, "Dauer der Pause"); Check(m.Score[0] + m.Score[1] == 1, "in der Pause faellt ein weiterer Punkt");
    }

    static void SevenWins()
    {
        var m = Started();
        for (int i = 0; i < 6; i++) { Mistake(m, 0); Mistake(m, 1); }
        Check(m.Score[0] == 6 && m.Score[1] == 6 && m.Winner == -1 && m.Phase == Phase.Pause, $"6 zu 6 erwartet, ist {m.Score[0]} zu {m.Score[1]}");
        Mistake(m, 0); Check(m.Phase == Phase.Over && m.Winner == 1 && m.Score[1] == 7, "7 zu 6 beendet das Spiel nicht");
        Check(m.Events.Count(e => e.Type == MatchEventType.Over && e.Team == 1) == 1, "Ende nicht genau einmal gemeldet");
        for (int i = 0; i < 300; i++) m.Step(None(m)); Check(m.Phase == Phase.Over && m.Score[1] == 7, "nach dem Ende geht es weiter");
    }

    static void TimeLimit()
    {
        Match Late(int leader)
        {
            var m = Started(1, 1, 0, p => { p[P.TimeLimit] = 60; p[P.RampStep] = 0; }); if (leader >= 0) Mistake(m, 1 - leader);
            int n = 0; while (m.TimeLeft > 0 && n++ < 6000) { Drop(m, 3, 20); m.Step(None(m)); }
            return m;
        }
        var a = Late(0); Check(a.Phase == Phase.Rally, "laufender Ballwechsel wird abgebrochen");
        Mistake(a, 1); Check(a.Phase == Phase.Over && a.Winner == 0 && a.Score[0] == 2, "Ende nach dem laufenden Ballwechsel");
        var b = Late(0); Mistake(b, 0); Check(b.Phase == Phase.Pause && b.Winner == -1, "Gleichstand darf nicht enden");
        StepUntil(b, () => b.Phase == Phase.Serve); b.Step(None(b)); Check(b.Phase == Phase.Serve, "naechster Punkt entscheidet, Aufschlag fehlt");
        Mistake(b, 0); Check(b.Phase == Phase.Over && b.Winner == 1, "naechster Punkt entscheidet nicht");
        var c = Started(1, 1, 0, p => { p[P.TimeLimit] = 60; p[P.ServeHang] = 10; }); Mistake(c, 1); int k = 0;
        while (c.Phase != Phase.Over && k++ < 6000) { if (c.Phase == Phase.Rally) Drop(c, 3, 20); if (c.TimeLeft < 5) c.Phase = Phase.Serve; c.Step(None(c)); }
        Check(c.Phase == Phase.Over && c.Winner == 0 && c.Score[0] == 1, "Fuehrung bei stehendem Aufschlag beendet das Spiel nicht");
    }

    static void Ramp()
    {
        var m = Started(); Near(m.Rate, 75, 0, "Grundtempo"); float t = 0;
        var at = new System.Collections.Generic.Dictionary<int, float>();
        while (t < 40) { Drop(m, 3, 20); m.Step(None(m)); t += 1 / m.Rate; int r = (int)Math.Round(m.Rate); if (!at.ContainsKey(r)) at[r] = t; }
        Check(at.Keys.SequenceEqual(new[] { 75, 80, 85, 90, 95, 100, 105, 110, 115, 120 }), "Stufen: " + string.Join(" ", at.Keys));
        Near(at[80], 14, 0.05f, "erste Stufe"); Near(at[120], 30, 0.05f, "Hoechsttempo erreicht");
        Mistake(m, 0); StepUntil(m, () => m.Phase == Phase.Serve); Near(m.Rate, 75, 0, "Tempo nach dem Aufschlag");
    }

    static void FrameRate()
    {
        Match Play(float frame, float rate)
        {
            var m = Started(1, 1, 0, p => p[P.Rate] = rate); float t = 0;
            for (int i = 0; t < 3.9999f; i++) { m.Update(frame, new[] { Jump, Run(-1) }); t += frame; }
            return m;
        }
        Match a = Play(1 / 60f, 75), b = Play(1 / 144f, 75), c = Play(1 / 30f, 75), slow = Play(1 / 60f, 50);
        // at most one step apart: the ball moves less than 0.4 per step
        Check(a.Phase == b.Phase && (a.Ball.Pos - b.Ball.Pos).Length < 0.6f && (a.Ball.Pos - c.Ball.Pos).Length < 0.6f, $"{a.Ball.Pos} {b.Ball.Pos} {c.Ball.Pos}");
        Check((slow.Ball.Pos - a.Ball.Pos).Length > 0.01f, "anderes Tempo ohne Wirkung");
        var h = Started(); h.Update(5f, None(h)); Check(h.Phase == Phase.Serve, "nach einem Haenger wird alles nachgeholt");
    }

    static readonly BotSkill Perfect = new BotSkill(0.12f, 0.02f, 200);
    static readonly (int, int)[] Lineups = { (1, 1), (1, 2), (2, 2), (2, 3), (3, 3), (3, 4), (4, 4) };

    static void BotForecast()
    {
        for (int k = 0; k < 20; k++)
        {
            var m = Started(2, 3); var bots = new Bots(m, Perfect, k, i => false); var none = None(m);
            for (int i = 0; i < 5; i++) m.Blobs[i].Pos.Y = 5000;      // out of the way
            m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(k % 2 == 0 ? -4 : 4, 5), Vel = new Vec(k - 10, 12) };
            bots.Think(none); Vec want = bots.Landing; Vec last = m.Ball.Pos; int n = 0;
            while (m.Phase == Phase.Rally && n++ < 500) { last = m.Ball.Pos; m.Step(none); }
            Check((m.Ball.Pos - want).Length < 0.01f && m.Touches[0] + m.Touches[1] == 0, $"Flug {k}: {want} erwartet, {m.Ball.Pos} getroffen");
        }
    }

    static void BotServe()
    {
        int good = 0;
        for (int k = 0; k < 20; k++)
        {
            int side = k % 2; var m = Started(1, 1, side); var bots = new Bots(m, Perfect, k, i => i == side); var keys = None(m);
            m.Blobs[1 - side].Pos = new Vec(side == 0 ? m.Field.Right : m.Field.Left, 0);
            for (int n = 0; m.Score[0] + m.Score[1] == 0 && n < 3000; n++) { bots.Think(keys); m.Step(keys); }
            good += m.Score[side];
        }
        Check(good >= 18, $"nur {good} von 20 Aufschlaegen gegen einen stehenden Gegner gewonnen");
    }

    static void BotReaction()
    {
        var m = Started(1, 1); var bots = new Bots(m, new BotSkill(0.4f, 0, 100), 1); var keys = None(m); int n = 0;
        m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(-1, 8), Vel = new Vec(-9, 5) };
        for (; n < 100; n++) { bots.Think(keys); if (keys[0].Move != 0 || keys[0].Jump) break; m.Step(keys); }
        Near(n * Dt, 0.4f, 0.03f, "erste Bewegung nach dem Schlag"); Check(keys[0].Move == -1, "laeuft in die falsche Richtung");
    }

    static void BotTeam()
    {
        var m = Started(4, 4); var bots = new Bots(m, Perfect, 5); var keys = None(m); var start = m.Blobs.Select(b => b.Pos.X).ToArray();
        m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(-8.75f + 1.2f, 9), Vel = new Vec(0, 8) };   // comes down next to blob 2, blob 0 stands at the net
        for (int n = 0; n < 300 && m.Touches[0] == 0; n++) { bots.Think(keys); m.Step(keys); }
        Check(m.Touches[0] == 1 && m.Events.Last(e => e.Type == MatchEventType.Touch).Blob == 2, "der Naechste nimmt den Ball nicht");
        for (int i = 4; i < 8; i++) Near(m.Blobs[i].Pos.X, start[i], 0.1f, $"Blob {i} verlaesst seinen Platz");
        foreach (int i in new[] { 0, 1, 3 }) Check(Math.Abs(m.Blobs[i].Pos.X - m.Ball.Pos.X) > 1.8f, $"Mitspieler {i} draengt sich an den Ball: {m.Blobs[i].Pos.X:0.00}, Ball {m.Ball.Pos.X:0.00}");
    }

    static void BotMixed()
    {
        Match Play(int seed)
        {
            var m = Started(2, 2); var bots = new Bots(m, BotSkill.Normal, seed, i => i != 1); var keys = None(m);
            for (int n = 0; n < 1500; n++) { keys[1] = Run(-1, true); bots.Think(keys); Check(keys[1].Move == -1 && keys[1].Jump, "Eingabe eines Menschen veraendert"); m.Step(keys); }
            return m;
        }
        Match a = Play(3), b = Play(3), c = Play(4);
        Check(a.Ball.Pos.X == b.Ball.Pos.X && a.Score[0] == b.Score[0] && a.Score[1] == b.Score[1], "gleiche Zahl, anderes Spiel");
        Check(a.Ball.Pos.X != c.Ball.Pos.X, "andere Zahl, gleiches Spiel");
    }

    static void BotStrength()
    {
        int wins = 0; const int rounds = 30;
        System.Threading.Tasks.Parallel.For(0, rounds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            var m = Started(1, 1, k / 2 % 2); int strong = k % 2; var keys = None(m);
            var a = new Bots(m, Perfect, k, i => i == strong); var b = new Bots(m, BotSkill.Easy, k + 100, i => i != strong);
            for (int n = 0; m.Phase != Phase.Over && n < 40000; n++) { a.Think(keys); b.Think(keys); m.Step(keys); }
            if (m.Winner == strong) System.Threading.Interlocked.Increment(ref wins);
        });
        Check(wins >= rounds * 0.85, $"stark gewinnt nur {wins} von {rounds}");
    }

    static void BotMatches()
    {
        foreach (var (l, r) in Lineups)
        {
            var m = Started(l, r); var bots = new Bots(m, BotSkill.Normal, l * 7 + r); var keys = None(m); int frames = 0;
            while (m.Phase != Phase.Over && frames++ < 30000) m.Update(1 / 60f, keys, bots);
            int touches = m.Events.Count(e => e.Type == MatchEventType.Touch), points = m.Score[0] + m.Score[1];
            Check(m.Phase == Phase.Over && touches > points, $"{l} gegen {r}: {m.Score[0]}:{m.Score[1]}, {touches} Beruehrungen");
        }
    }

    static void RandomMatches()
    {
        for (int l = 1; l <= 4; l++) for (int r = 1; r <= 4; r++)
        {
            var rnd = new Random(l * 10 + r); var m = Started(l, r, rnd.Next(2)); var keys = new BlobInput[l + r]; int n = 0;
            for (; m.Phase != Phase.Over && n < 40000; n++)
            {
                for (int i = 0; i < keys.Length; i++) if (rnd.Next(12) == 0) keys[i] = Run(rnd.Next(3) - 1, rnd.Next(2) == 0);
                m.Step(keys);
                bool ok = m.Ball.Pos.IsFinite && m.Ball.Pos.X > m.Field.Left && m.Ball.Pos.X < m.Field.Right && m.Ball.Pos.Y > 0.6f
                    && m.Blobs.All(b => b.Team == 0 ? b.Pos.X >= m.Field.Left && b.Pos.X <= -0.79f : b.Pos.X <= m.Field.Right && b.Pos.X >= 0.79f)
                    && m.Touches[0] <= 4 && m.Touches[1] <= 4;
                if (!ok) { Check(false, $"{l} gegen {r}, Schritt {n}: Ball {m.Ball.Pos}"); break; }
            }
            Check(m.Phase == Phase.Over && m.Winner >= 0 && m.Score[m.Winner] > m.Score[1 - m.Winner], $"{l} gegen {r} endet nicht sauber ({m.Score[0]}:{m.Score[1]})");
        }
    }
}
