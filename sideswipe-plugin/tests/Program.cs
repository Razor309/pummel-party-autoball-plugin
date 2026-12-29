using System;
using System.Collections.Generic;
using System.Linq;
using Sideswipe.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static class Tests
{
    const float Dt = BallSim.StepTime;
    static readonly List<CarBody> NoCars = new List<CarBody>();
    static int _failed;

    static void Check(bool ok, string what) { if (!ok) { _failed++; Console.WriteLine("    FEHLER: " + what); } }

    /// <param name="args">"nur=Text" runs only tests with this text in the name, "ohne=Text" all others</param>
    static int Main(string[] args)
    {
        var tests = new (string, Action)[]
        {
            ("Parameter: Tabelle vollstaendig, Grenzen greifen", ParamsTable),
            ("Parameter: Zufallswerte ergeben immer eine spielbare Arena", ParamsFuzz),
            ("Ball: bleibt in der Arena (100 Zufallsstarts, je 20 s)", BallStaysInside),
            ("Ball: kommt am Boden zur Ruhe", BallSettles),
            ("Ball: Tor nur, wenn der ganze Ball drin ist", GoalLine),
            ("Ball: Pfosten und Wand neben dem Tor halten", PostAndWall),
            ("Ball: schnelles Auto tunnelt nicht durch den Ball", NoTunnel),
            ("Ball: eingeklemmt zwischen Auto und Boden bleibt stabil", Squeeze),
            ("Auto: vier je Team starten ohne Ueberlappung", KickoffPlaces),
            ("Auto: faehrt, wendet, springt, Doppelsprung, kein dritter Sprung", CarJump),
            ("Auto: Fahrwerte wie im Originalvideo gemessen", AsMeasured),
            ("Auto: Boost hebt ab, Tank leert und fuellt sich", CarBoost),
            ("Auto: Nase dreht mit begrenztem Tempo", CarTurns),
            ("Auto: verlaesst die Arena nie (40 Zufallsfahrten, je 30 s)", CarStaysInside),
            ("Auto: Ergebnis haengt kaum von der Bildrate ab", CarFrameRate),
            ("Auto: faehrt Wand und Decke hoch, faellt ohne Gas herunter", WallAndCeiling),
            ("Auto: kommt vom Dach und von der Nase wieder auf die Raeder", RightsItself),
            ("Air Roll: halbe Drehung und gehalten", AirRoll),
            ("Flip Reset: Raeder am Ball und an der Decke, Dach zaehlt nicht", FlipReset),
            ("Schuesse: Purple, Red, Gold und White nach Regel", ShotRules),
            ("Schuesse: je Flip nur einer, nicht aus der Ferne, nicht zu spaet", ShotLimits),
            ("Schuesse: Tempo im Verhaeltnis wie gemessen", ShotSpeed),
            ("Kugeln: aus wie im Original, einschaltbar", PadsWork),
            ("Rammen: nur der Langsamere fliegt, erst ab dem Mindesttempo", RamWorks),
            ("Ablauf: Anstoss, Tor, Pause, Anstoss, Eigentor", MatchFlow),
            ("Ablauf: Bots spielen, schiessen Tore und Red Shots", BotsScore),
            ("Nachrichten: hin und zurueck gleich", WireRoundTrip),
            ("Nachrichten: Muell wird verworfen", WireGarbage),
            ("Netz: Mitspieler sieht den Ball nah am Host (80 ms, 5 % Verlust)", NetworkFollow),
            ("Korb: Zufallswerte ergeben immer eine spielbare Halle", HoopFuzz),
            ("Korb: Hochball zum Anstoss wie im Original gemessen", HoopKickoff),
            ("Korb: von aussen und unten nie (100.000 Schuesse)", HoopFromOutside),
            ("Korb: von oben durch den Ring immer (100.000 Baelle)", HoopFromAbove),
            ("Korb: kein Auto drueckt den Ball durch das Netz", HoopPushed),
            ("Korb: der Ball bleibt nirgends haengen", HoopNoRest),
            ("Korb: Ring, Netz und Brett prallen ab", HoopBounces),
            ("Korb: Punkt, Sinken, Explosion, Pause, Anstoss", HoopFlow),
            ("Korb: Bots, 800 Partien 2 gegen 2 und je 80 mit 1, 4 und 2 gegen 1", HoopBots),
            ("Korb: Bots kommen mit jeder Einstellung zurecht", HoopBotsFuzz),
            ("Korb: abgefaelschter Schuss bleibt beim Schuetzen", HoopDeflected),
            ("Korb: gehalten zaehlt nur fuer den Verteidiger und nur einmal", HoopSave),
            ("Korb: Mitspieler sieht den Ball nah am Host, kein Korb verschwindet", HoopNetwork),
            ("Korb: kleineres Team laedt schneller", HoopRefill),
            ("Netz: eigener Treffer wirkt sofort, spaeter Einigung", NetworkOwnHit),
            ("Netz: Schuss eines Mitspielers kommt beim Host an (80 ms, 5 % Verlust)", NetworkShot),
        };
        int ran = 0;
        foreach (var (name, run) in tests)
        {
            if (args.Length > 0 && name.Contains(args[0].Substring(args[0].IndexOf('=') + 1)) != args[0].StartsWith("nur=")) continue;
            ran++;
            int before = _failed;
            try { run(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME: " + e); }
            Console.WriteLine((_failed == before ? "ok      " : "FEHLER  ") + name);
        }
        Console.WriteLine(_failed == 0 ? $"\nAlle {ran} Tests bestanden." : $"\n{_failed} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static Vec Rnd(Random r, float x, float y) => new Vec((float)(r.NextDouble() * 2 - 1) * x, (float)(r.NextDouble() * 2 - 1) * y);

    static void ParamsTable()
    {
        Check(Params.Defs.Length == (int)P.Count, "Anzahl Definitionen passt nicht zum Enum");
        var d = new Params();
        Check(new Params().Sanitize().SameAs(d), "Standardwerte sollten unveraendert gueltig sein");
        d[P.ArenaWidth] = float.NaN; d[P.BallRadius] = 99;
        d.Sanitize();
        Check(d[P.ArenaWidth] == Params.Defs[(int)P.ArenaWidth].Default && d[P.BallRadius] == 2.5f, "Grenzen greifen nicht");
    }

    static void ParamsFuzz()
    {
        var r = new Random(1);
        for (int i = 0; i < 5000; i++)
        {
            var v = new float[(int)P.Count];
            for (int k = 0; k < v.Length; k++) v[k] = (float)(r.NextDouble() * 300 - 100);
            var p = Params.FromArray(v);
            Check(p[P.GoalHeight] >= p[P.BallRadius] * 2.5f, "Tor zu klein fuer den Ball");
            Check(p[P.GoalBottom] >= p[P.CornerRadius] - 1e-3f && p.GoalTop <= p[P.ArenaHeight] - p[P.CornerRadius] + 1e-3f, "Tor ragt in die Ecke");
            float drift = Params.FromArray(p.ToArray()).ToArray().Zip(p.ToArray(), (a, b) => Math.Abs(a - b)).Max();
            Check(drift < 1e-4f, $"Sanitize ist nicht stabil, Abweichung {drift}");   // rounding only
            if (_failed > 5) return;
        }
    }

    static void MatchFlow()
    {
        var p = new Params(); var m = new Match(p); float mid = p[P.GoalBottom] + p[P.GoalHeight] / 2;
        Check(m.Update(NoCars, 0.02f, false) == MatchEvent.None && m.Phase == Phase.Waiting, "wartet nicht auf den Start");
        Check(m.Update(NoCars, 0.02f, true) == MatchEvent.Kickoff, "kein Anstoss");
        for (int i = 0; i < 3; i++) m.Update(NoCars, 0.02f, true);
        Check(m.Phase == Phase.Play, "erster Anstoss wartet noch einmal");
        m.Ball = new BallState { Pos = new Vec(-7, mid), Vel = new Vec(-25, 0) };   // ball into the goal of team 0
        MatchEvent e = MatchEvent.None;
        for (int i = 0; i < 50 && e == MatchEvent.None; i++) e = m.Update(NoCars, 0.02f, true);
        Check(e == MatchEvent.Goal && m.Score[1] == 1 && m.Score[0] == 0 && m.ScoringTeam == 1, "Tor falsch gezaehlt");
        e = MatchEvent.None;
        int frames = 0; while (e == MatchEvent.None && frames++ < 500) e = m.Update(NoCars, 0.02f, true);
        Check(e == MatchEvent.Kickoff && m.Score[1] == 1, "nach dem Tor kein neuer Anstoss oder doppelt gezaehlt");
        Check(Math.Abs(frames * 0.02f - 1.8f) < 0.1f, $"Torpause dauert {frames * 0.02f}");
        frames = 0; while (m.Phase == Phase.Kickoff && frames++ < 500) m.Update(NoCars, 0.02f, true);
        Check(Math.Abs(frames * 0.02f - p[P.KickoffDelay]) < 0.1f, $"Countdown dauert {frames * 0.02f}");
    }

    static void WireRoundTrip()
    {
        var p = new Params(); p[P.ArenaWidth] = 33;
        Check(Wire.TrySetup(Wire.Setup(p), out var q) && q.SameAs(p), "Setup");
        var s = new Snapshot { Seq = 65535, Phase = Phase.Play, Ball = new BallState { Pos = new Vec(1.5f, 2), Vel = new Vec(-3, 4) }, ScoreA = 2, ScoreB = 9 };
        Check(Wire.TrySnap(Wire.Snap(s), out var t) && t.Equals(s), "Snapshot");
        Check(Wire.TryEvent(Wire.Event(MatchEvent.Goal, 1, 6), out var e, out int team, out int by) && e == MatchEvent.Goal && team == 1 && by == 6, "Ereignis");
        Check(Wire.ReadHeader(Wire.Hello(), out var type, out var ver) && type == Msg.Hello && ver == Wire.Version, "Hello");
        var poses = new List<Pose> { new Pose { Id = 3, Angle = 1.2f, Roll = -3f, Flip = 0.5f, FlipSpin = -1, Boosting = true, HasFlip = true }, new Pose { Id = 7, Angle = -3.1f, Grounded = true, FlipSpin = 1 } };
        var back = new List<Pose>();
        Check(Wire.TryPoses(Wire.Poses(true, poses), back, out bool host) && host && back.Count == 2 && back[0].Id == 3 && Math.Abs(back[0].Angle - 1.2f) < 0.001f && Math.Abs(back[0].Roll + 3f) < 0.001f
            && back[0].Boosting && !back[0].Grounded && back[0].HasFlip && back[0].FlipSpin < 0 && back[1].Grounded, "Lage");
        Check(Wire.TryShot(Wire.ShotFired(false, 5, Shot.Gold, new Vec(0, 1), new Vec(2, 3)), out host, out int car, out var shot, out var dir, out var at) && !host && car == 5 && shot == Shot.Gold && dir.Y == 1 && at.X == 2, "Schuss");
        Console.WriteLine($"    Lage von 8 Autos: {Wire.Poses(true, Enumerable.Repeat(new Pose(), 8).ToList()).Length} Byte");
        Console.WriteLine($"    Ballnachricht: {Wire.Snap(s).Length} Byte");
    }

    static void WireGarbage()
    {
        var r = new Random(4);
        Check(!Wire.TrySnap(null, out _) && !Wire.TrySetup(new byte[0], out _) && !Wire.ReadHeader(new byte[1], out _, out _), "leer");
        var nan = Wire.Snap(new Snapshot { Ball = new BallState { Pos = new Vec(float.NaN, 0) } });
        Check(!Wire.TrySnap(nan, out _), "NaN angenommen");
        var old = Wire.Snap(new Snapshot()); old[1] = 99; Check(!Wire.TrySnap(old, out _), "fremde Version angenommen");
        for (int i = 0; i < 20000; i++)
        {
            var d = new byte[r.Next(0, 120)]; r.NextBytes(d); if (d.Length > 1) { d[0] = (byte)r.Next(1, 7); d[1] = Wire.Version; }
            Wire.TryEvent(d, out _, out _, out _); Wire.TrySnap(d, out _); Wire.TryPoses(d, new List<Pose>(), out _); Wire.TryShot(d, out _, out _, out _, out _, out _);
            if (Wire.TrySetup(d, out var p)) Check(p[P.ArenaWidth] >= 16, "ungepruefte Parameter");
        }
    }

    /// Host and one other machine with delay, jitter and loss. now = distance to the host ball at the same
    /// moment (contains the delay itself), late = distance to where the host ball was when the message was sent.
    static (List<float> now, List<float> late) Network(float delay, float jitter, double loss, float seconds, int seed, Params p = null)
    {
        p = p ?? new Params(); var r = new Random(seed); var m = new Match(p); var remote = new RemoteBall();
        var queue = new List<(float at, Snapshot s)>(); var now = new List<float>(); var late = new List<float>();
        var history = new List<(Phase phase, Vec pos)>(); int back = (int)Math.Round((delay + jitter / 2) * 60); ushort seq = 65500; float next = 0;
        var cars = new[] { CarSim.Spawn(p, 0, 0), CarSim.Spawn(p, 1, 0) }; var bot = new HoopBot();
        for (float t = 0; t < seconds; t += 1f / 60f)
        {
            var bodies = new List<CarBody>(); var seen = cars.Select((c, i) => Body(c, i)).ToList();
            for (int i = 0; i < 2; i++)
            {
                if (m.Phase == Phase.Play) CarSim.Step(p, ref cars[i], p.Hoops ? bot.Think(p, cars[i], i, i, m.Ball, seen) : Bot.Think(p, cars[i], i, m.Ball), 1f / 60f);
                bodies.Add(new CarBody { Id = i, Team = i, Pos = cars[i].Pos, Vel = cars[i].Vel, Angle = cars[i].Angle, Roll = cars[i].Roll });
            }
            if (m.Update(bodies, 1f / 60f, true) == MatchEvent.Kickoff) for (int i = 0; i < 2; i++) cars[i] = CarSim.Spawn(p, i, 0);
            if (t >= next)
            {
                next += 1f / 30f; seq++;
                if (r.NextDouble() >= loss)
                    queue.Add((t + delay + (float)r.NextDouble() * jitter, new Snapshot { Seq = seq, Phase = m.Phase, Ball = m.Ball, ScoreA = (byte)m.Score[0], ScoreB = (byte)m.Score[1] }));
            }
            foreach (var q in queue.Where(q => q.at <= t).OrderBy(q => q.at)) remote.Receive(q.s);
            queue.RemoveAll(q => q.at <= t);
            remote.Update(p, NoCars, 1f / 60f);
            history.Add((m.Phase, m.Ball.Pos));
            if (remote.Phase != Phase.Play) continue;
            if (m.Phase == Phase.Play) now.Add((remote.Shown - m.Ball.Pos).Length);
            var then = history[Math.Max(0, history.Count - 1 - back)];
            if (then.phase == Phase.Play) late.Add((remote.Shown - then.pos).Length);
        }
        Check(remote.Score[0] + remote.Score[1] > 0, "Spielstand kommt nicht an");
        now.Sort(); late.Sort();
        return (now, late);
    }

    static void NetworkFollow()
    {
        foreach (var (delay, jitter, loss) in new[] { (0.01f, 0.005f, 0.0), (0.04f, 0.02f, 0.02), (0.08f, 0.03f, 0.05) })
        {
            var (now, late) = Network(delay, jitter, loss, 120, 5);
            float At(List<float> d, double q) => d[(int)(d.Count * q)];
            Console.WriteLine($"    {delay * 1000,2:0} ms: zeitgleich zum Host {At(now, .5):0.00} (95 %: {At(now, .95):0.00}), ohne die Laufzeit {At(late, .5):0.00} (95 %: {At(late, .95):0.00}); Ball ist 1,3 breit");
            Check(At(late, .5) < 0.5f && At(late, .95) < 2f, "Ball laeuft auseinander");
        }
    }

    // ---------------------------------------------------------------- hoops

    static void HoopFuzz()
    {
        var d = Params.ForHoops(); Check(Params.ForHoops().Sanitize().SameAs(d), "Startwerte sollten unveraendert gueltig sein");
        Check(!new Params().Hoops && d.Hoops, "Spielart falsch");
        var r = new Random(3);
        for (int i = 0; i < 5000 && _failed < 5; i++)
        {
            var v = new float[(int)P.Count];
            for (int k = 0; k < v.Length; k++) v[k] = (float)(r.NextDouble() * (i % 2 == 0 ? 300 : 30) - (i % 2 == 0 ? 100 : 5));
            v[(int)P.Mode] = 1; var p = Params.FromArray(v); float rad = p[P.BallRadius];
            Check(p[P.HoopDepth] > 2.9f * rad && Hoop.Tip(p) > 1.9f * rad, $"Ring {p[P.HoopDepth]} oder Mitte {Hoop.Tip(p)} zu eng fuer Radius {rad}");
            Check(p[P.RimHeight] > 2 * rad && p[P.RimHeight] < p[P.ArenaHeight] - 2.9f * rad, "Ring zu tief oder zu hoch");
            Check(p[P.NetCurve] > rad && p[P.NetCurve] <= p[P.RimHeight] + 1e-4f, "Netz falsch gerundet");
            Check(Params.FromArray(p.ToArray()).ToArray().Zip(p.ToArray(), (a, b) => Math.Abs(a - b)).Max() < 1e-4f, "Sanitize ist nicht stabil");
        }
    }

    static void HoopKickoff()
    {
        var p = Params.ForHoops(); var m = new Match(p); float D = 2 * p[P.BallRadius];
        m.Update(NoCars, Dt, true); float t = 0, top = 0, when = 0;
        while (t < 2.5f) { m.Update(NoCars, Dt, true); t += Dt; if (m.Ball.Pos.Y > top) { top = m.Ball.Pos.Y; when = t; } }
        top = (top - p[P.BallRadius]) / D;
        Console.WriteLine($"    steigt {top:0.00} D in {when:0.00} s, im Original 3,3 bis 3,5 D in etwa 1,3 s");
        Check(Math.Abs(top * D - 4.8f) < 0.3f && Math.Abs(when - 1.4f) < 0.1f && Math.Abs(m.Ball.Pos.X) < 1e-4f, "Hochball falsch");
    }

    /// Flies until a basket, or until the time is over.
    static int Fly(Params p, ref BallState b, float seconds, Action<BallState> each = null)
    {
        for (float t = 0; t < seconds; t += Dt)
        {
            BallSim.Step(p, ref b, NoCars, Dt); each?.Invoke(b);
            int s = BallSim.GoalSide(p, b); if (s != 0) return s;
        }
        return 0;
    }

    /// The ball stays below the ring: hard shots against net and ring, none of them may count.
    static void HoopFromOutside()
    {
        var p = Params.ForHoops(); var r = new Random(11); float rim = p[P.RimHeight], rad = p[P.BallRadius], tip = Hoop.Tip(p); int wrong = 0, ring = 0;
        for (int i = 0; i < 100000; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            var b = new BallState { Pos = new Vec(side * (tip - rad - (float)r.NextDouble() * 3), rad + (float)r.NextDouble() * (rim - rad)), Vel = new Vec(side * (float)r.NextDouble() * 30, (float)(r.NextDouble() * 2 - 1) * 30).ClampLength(30) };
            bool above = false;
            for (int s = 0; s < 40; s++)
            {
                Vec was = b.Vel; BallSim.Step(p, ref b, NoCars, Dt);
                if ((b.Vel - was).Length > 1 && b.Pos.Y > rim - rad) ring++;
                if (b.Pos.Y >= rim) { above = true; break; }           // flew over the ring: may count from here on
                if (BallSim.GoalSide(p, b) != 0) { wrong++; break; }
            }
            if (!above && Math.Abs(b.Pos.X) > tip) wrong++;
        }
        Console.WriteLine($"    {ring} Mal den Ring von unten oder von der Seite getroffen");
        Check(wrong == 0, $"{wrong} Koerbe von aussen oder unten"); Check(ring > 1000, "Ring kaum getroffen, Test sagt nichts aus");
    }

    static void HoopFromAbove()
    {
        var p = Params.ForHoops(); var r = new Random(12); float reach = p[P.BallRadius] + p[P.RimRadius], tip = Hoop.Tip(p), hw = p[P.ArenaWidth] / 2; int missed = 0;
        for (int i = 0; i < 100000; i++)
        {
            float side = i % 2 == 0 ? 1 : -1, x = tip + reach + (float)r.NextDouble() * (hw - tip - reach - p[P.BallRadius]);
            var b = new BallState { Pos = new Vec(side * x, p[P.RimHeight] + 0.05f), Vel = new Vec(0, -(float)r.NextDouble() * 20) };
            if (Fly(p, ref b, 1.5f) != side) missed++;
        }
        Check(missed == 0, $"{missed} Baelle von oben zaehlen nicht");
        foreach (float side in new[] { -1f, 1f })
        {
            Vec mid = Hoop.Middle(p, side); float rad = p[P.BallRadius];
            foreach (float y in new[] { 1f, 0.01f, -0.5f * rad, -0.95f * rad }) Check(BallSim.GoalSide(p, new BallState { Pos = mid + new Vec(0, y) }) == 0, $"zaehlt zu frueh, {y} neben der Ringebene");
            Check(BallSim.GoalSide(p, new BallState { Pos = mid - new Vec(0, rad * 1.05f) }) == side, "ganzer Ball unter dem Ring zaehlt nicht");
            Check(BallSim.GoalSide(p, new BallState { Pos = new Vec(side * (tip - 0.1f), rad) }) == 0, "Ball vor dem Netz zaehlt");
        }
    }

    static void HoopPushed()
    {
        var p = Params.ForHoops(); var r = new Random(13); float rim = p[P.RimHeight], rad = p[P.BallRadius], tip = Hoop.Tip(p); int wrong = 0, hits = 0;
        for (int i = 0; i < 4000; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            var b = new BallState { Pos = new Vec(side * (tip - rad), rad + (float)r.NextDouble() * (rim - rad - 0.3f)) };
            Vec at = b.Pos + new Vec(-side * 1.6f, (float)(r.NextDouble() * 1.6 - 0.8)); float max = p[P.CarMaxSpeed];
            var car = new CarBody { Id = 1, Angle = (float)r.NextDouble() * 6.28f, Pos = at, Vel = (b.Pos - at).NormalizedOr(new Vec(side, 0)) * max };
            for (int f = 0; f < 60; f++)
            {
                car.Pos += car.Vel * (1f / 60f);                             // the host moves the cars once per frame, not per step
                bool above = false;
                for (int s = 0; s < 2; s++) { if (BallSim.Step(p, ref b, new List<CarBody> { car }, Dt) >= 0) hits++; if (b.Pos.Y >= rim) above = true; }
                if (above) break;
                if (Math.Abs(b.Pos.X) > tip) { wrong++; break; }
            }
        }
        Check(wrong == 0, $"{wrong} Mal durch das Netz gedrueckt"); Check(hits > 4000, "Auto trifft den Ball nicht");
    }

    static void HoopNoRest()
    {
        var p = Params.ForHoops(); var r = new Random(14); float rad = p[P.BallRadius], tip = Hoop.Tip(p);
        for (int i = 0; i < 400 && _failed < 5; i++)
        {
            // i = 0 lands exactly on top of the ring
            var b = new BallState { Pos = new Vec(i == 0 ? tip : Rnd(r, tip + 1, 0).X, 4.5f + (float)r.NextDouble() * 5), Vel = i == 0 ? new Vec() : Rnd(r, 12, 12) };
            int side = Fly(p, ref b, 40, q => Check(q.Pos.IsFinite && q.Pos.Y >= rad - 0.02f && q.Pos.Y <= p[P.ArenaHeight] - rad + 0.02f && Math.Abs(q.Pos.X) <= p[P.ArenaWidth] / 2 - rad + 0.02f, $"ausserhalb {q.Pos}"));
            Check(side != 0 || b.Pos.Y < rad + 0.4f, $"haengt bei {b.Pos}, Start {i}");
        }
    }

    static void HoopBounces()
    {
        var p = Params.ForHoops(); float tip = Hoop.Tip(p), rim = p[P.RimHeight], hw = p[P.ArenaWidth] / 2, rad = p[P.BallRadius];
        var b = new BallState { Pos = new Vec(tip - 0.3f, rim + 2), Vel = new Vec(0, -6) }; for (int s = 0; s < 45; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(b.Vel.X < -1f && b.Pos.X < tip, $"prallt nicht vom Ring ins Feld: {b.Vel}");
        b = new BallState { Pos = new Vec(tip - 3, 2.2f), Vel = new Vec(12, 0) }; for (int s = 0; s < 40; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(b.Vel.X < -5f, $"prallt nicht vom Netz: {b.Vel}");
        b = new BallState { Pos = new Vec(hw - 3, 7), Vel = new Vec(12, 0) }; for (int s = 0; s < 40; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(b.Vel.X < -5f, $"prallt nicht vom Brett: {b.Vel}");
        b = new BallState { Pos = new Vec(0, rad), Vel = new Vec(12, 0) }; float top = 0; Fly(p, ref b, 3, q => top = Math.Max(top, q.Pos.Y));
        Check(top > rim, $"rollender Ball springt am Netz nur auf {top}");
    }

    static void HoopFlow()
    {
        foreach (float side in new[] { -1f, 1f })
        {
            var p = Params.ForHoops(); var m = new Match(p); const float f = 1f / 60f; m.Update(NoCars, f, true); m.Update(NoCars, f, true);
            Check(m.Phase == Phase.Play && m.Ball.Vel.Y > 6, "Hochball startet nicht");
            m.Ball = new BallState { Pos = Hoop.Middle(p, side) + new Vec(0, 2), Vel = new Vec(0, -5) };
            MatchEvent Next(out float took) { took = 0; for (int i = 0; i < 600; i++) { took += f; var e = m.Update(NoCars, f, true); if (e != MatchEvent.None) return e; } return MatchEvent.None; }
            Check(Next(out _) == MatchEvent.Goal && m.Phase == Phase.Sink, "kein Korb"); int team = side > 0 ? 0 : 1;
            Check(m.ScoringTeam == team && m.Score[team] == 1 && m.Score[1 - team] == 0, "falsches Team bekommt den Punkt");
            float y = m.Ball.Pos.Y; Check(!m.Shoot(new CarBody { Pos = m.Ball.Pos }, Shot.Red, new Vec(0, 1), 9), "Schuss im Netz moeglich");
            Check(Next(out float sink) == MatchEvent.Burst && m.Phase == Phase.GoalPause && Math.Abs(sink - p[P.SinkTime]) < 0.03f, $"Sinken dauert {sink}");
            Check(m.Ball.Pos.Y < y && Math.Abs(m.Ball.Pos.X) > Hoop.Tip(p), "Ball sinkt nicht im Netz");
            Check(Next(out float pause) == MatchEvent.Kickoff && Math.Abs(pause - p[P.GoalPause]) < 0.03f, $"Pause dauert {pause}");
            Check(m.Score[team] == 1 && m.Ball.Pos.X == 0 && m.Ball.Vel.Length == 0, "Anstoss falsch oder doppelt gezaehlt");
            Check(Wire.TryEvent(Wire.Event(MatchEvent.Burst, team, 3), out var e2, out int t2, out _) && e2 == MatchEvent.Burst && t2 == team, "Ereignis Burst");
            Check(Wire.TrySnap(Wire.Snap(new Snapshot { Phase = Phase.Sink }), out var s2) && s2.Phase == Phase.Sink, "Phase Sink");
        }
    }

    /// A whole game as the plugin runs it: cars, ramming, ball. Bots react a little late after each kickoff.
    static (int left, int right, int own, float idle) BotGame(Params p, int left, int right, int seed, float seconds)
    {
        var r = new Random(seed); var m = new Match(p); var bot = new HoopBot(); int n = left + right, own = 0; float idle = 0;
        var team = new int[n]; var place = new int[n]; int a = 0, b = 0;
        for (int i = 0; i < n; i++) { bool l = b >= right || (a < left && i % 2 == 0); team[i] = l ? 0 : 1; place[i] = l ? a++ : b++; }
        var cars = new CarState[n]; var from = new float[n]; var pause = new float[n];
        List<CarBody> All() { var l = new List<CarBody>(); for (int i = 0; i < n; i++) { var q = Body(cars[i], i); q.Team = team[i]; l.Add(q); } return l; }
        void Place(float free) { for (int i = 0; i < n; i++) { cars[i] = CarSim.Spawn(p, team[i], place[i]); cars[i].Refill = n - 2 * (team[i] == 0 ? left : right) > 0 ? p[P.ShortTeamBoost] : 1; from[i] = free + 0.05f + (float)r.NextDouble() * 0.35f; } }
        Place(0);
        for (float t = 0; t < seconds; t += 1f / 60f)
        {
            if (m.Phase == Phase.Play)
            {
                var seen = All(); var ball = m.Ball;       // as in the game: all bots of a frame see the same ball
                for (int i = 0; i < n; i++)
                {
                    var e = CarSim.Step(p, ref cars[i], t >= from[i] ? bot.Think(p, cars[i], i, team[i], ball, seen) : new CarInput(), 1f / 60f, m.Ball);
                    if (e.Shot != Shot.None) { var q = Body(cars[i], i); q.Team = team[i]; m.Shoot(q, e.Shot, e.ShotDir, 0.3f); }
                }
                var now = All();
                for (int i = 0; i < n; i++) { pause[i] -= 1f / 60f; for (int k = 0; k < n; k++) if (k != i && Bump.Solve(p, ref cars[i], i, now[k], pause[i] <= 0, out _)) { pause[i] = Bump.RamPause; break; } }
                if (m.Ball.Vel.Length < 0.6f && m.Ball.Pos.Y < p[P.BallRadius] + 0.2f) idle += 1f / 60f;
            }
            var ev = m.Update(All(), 1f / 60f, true);
            if (ev == MatchEvent.Goal && m.LastTouch >= 0 && team[m.LastTouch] != m.ScoringTeam) own++;
            if (ev == MatchEvent.Kickoff) Place(t + p[P.KickoffDelay]);
            if (!m.Ball.Pos.IsFinite || cars.Any(c => !c.Pos.IsFinite)) throw new Exception("Rechenfehler: " + m.Ball.Pos);
        }
        return (m.Score[0], m.Score[1], own, idle);
    }

    static void HoopBots()
    {
        // 800, because with 200 the share of wins still varies by about 4 points from chance alone
        foreach (var (left, right, games) in new[] { (2, 2, 800), (1, 1, 80), (4, 4, 80), (2, 1, 80) })
        {
            var g = new (int left, int right, int own, float idle)[games];
            System.Threading.Tasks.Parallel.For(0, games, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i => g[i] = BotGame(Params.ForHoops(), left, right, i + 1, 150));
            int all = g.Sum(x => x.left + x.right), wins = g.Count(x => x.left > x.right), lost = g.Count(x => x.left < x.right), within = g.Count(x => x.left + x.right >= 3 && x.left + x.right <= 10);
            float share = 100f * wins / Math.Max(1, wins + lost), own = 100f * g.Sum(x => x.own) / Math.Max(1, all);
            Console.WriteLine($"    {left} gegen {right}: {all / (float)games:0.0} Koerbe je Partie, {100f * within / games:0} % der Partien mit 3 bis 10, Eigenkoerbe {own:0} %, links gewinnt {share:0} %, Ball liegt {g.Average(x => x.idle):0.0} s");
            Check(g.Max(x => x.idle) < 10, "Ball bleibt liegen");
            if (left != 2 || right != 2) continue;
            Check(within >= 0.9f * games, "zu viele oder zu wenige Koerbe"); Check(own < 10, "zu viele Eigenkoerbe"); Check(share >= 45 && share <= 55, "eine Seite ist im Vorteil");
        }
    }

    static void HoopBotsFuzz()
    {
        System.Threading.Tasks.Parallel.For(0, 60, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var r = new Random(i); var v = new float[(int)P.Count];
            for (int k = 0; k < v.Length; k++) { var d = Params.Defs[k]; v[k] = d.Min + (float)r.NextDouble() * (d.Max - d.Min); }
            v[(int)P.Mode] = 1; BotGame(Params.FromArray(v), 2, 2, i, 15);       // throws on NaN
        });
    }

    static void HoopSave()
    {
        // A shot of team 0 falls into the right basket. A car next to it knocks it out: a save for team 1, nothing for the own team.
        foreach (int keeper in new[] { 1, 0 })
        {
            var p = Params.ForHoops(); var m = new Match(p); m.Update(NoCars, 0.02f, true); m.Update(NoCars, 0.02f, true);
            var fall = new BallState { Pos = new Vec(Hoop.Tip(p) + 0.9f, p[P.RimHeight] + 2.5f), Vel = new Vec(0, -2) };
            int saves = 0, goals = 0;
            for (int again = 0; again < 2; again++)     // the second time comes too soon to be shown again
            {
                Check(m.Shoot(new CarBody { Id = 0, Team = 0, Pos = m.Ball.Pos }, Shot.Red, new Vec(0, 1), 9), "Schuss abgelehnt"); m.Ball = fall;
                Check(Hoop.Lands(p, m.Ball) == 1, "Ausgangslage falsch");
                var car = new CarBody { Id = keeper + 2, Team = keeper, Pos = fall.Pos + new Vec(1.6f, 0), Vel = new Vec(-14, 0) };
                for (int i = 0; i < 30; i++)
                {
                    var e = m.Update(new List<CarBody> { car }, 1f / 60f, true); if (i < 8) car.Pos += car.Vel * (1f / 60f); else car.Pos = new Vec(0, 0.3f);
                    if (e == MatchEvent.Goal) goals++;
                    if (e == MatchEvent.Save) { saves++; Check(m.Saver == keeper + 2 && m.SavingTeam == keeper, "falscher Retter"); }
                }
                Check(m.LastTouch == keeper + 2, "Ball nicht getroffen");
            }
            Check(goals == 0 && saves == (keeper == 1 ? 1 : 0), $"Team {keeper}: {saves} mal gehalten, {goals} Koerbe");
        }
        Check(Wire.TryEvent(Wire.Event(MatchEvent.Save, 1, 5), out var s, out int team, out int by) && s == MatchEvent.Save && team == 1 && by == 5, "Ereignis Save");
        Check(!Wire.TryEvent(Wire.Event((MatchEvent)5, 1, 5), out _, out _, out _), "unbekanntes Ereignis angenommen");
    }

    static void HoopDeflected()
    {
        // Team 0 has shot, the ball falls into the right basket. Car 1 (team 1) touches it: only if it would have missed it is an own basket.
        foreach (bool misses in new[] { false, true })
        {
            var p = Params.ForHoops(); var m = new Match(p); m.Update(NoCars, 0.02f, true); m.Update(NoCars, 0.02f, true);
            float x = misses ? Hoop.Tip(p) - 1.6f : Hoop.Tip(p) + 2f, y = p[P.RimHeight] + 2.5f;
            m.Shoot(new CarBody { Id = 0, Team = 0, Pos = m.Ball.Pos }, Shot.Red, new Vec(0, 1), 9); m.Ball = new BallState { Pos = new Vec(x, y), Vel = new Vec(0, -2) };
            Check((Hoop.Lands(p, m.Ball) == 1) == !misses, "Ausgangslage falsch");
            var cars = new List<CarBody> { new CarBody { Id = 0, Team = 0, Pos = new Vec(-5, 0.3f) }, new CarBody { Id = 1, Team = 1, Pos = new Vec(x - 1.25f, y), Vel = new Vec(misses ? 4 : 1, 0) } };
            var e = MatchEvent.None; for (int i = 0; i < 200 && e == MatchEvent.None; i++) { e = m.Update(cars, 1f / 60f, true); var c = cars[1]; if (i < 6) c.Pos += c.Vel * (1f / 60f); else c.Pos = new Vec(0, 0.3f); cars[1] = c; }
            Check(e == MatchEvent.Goal && m.ScoringTeam == 0 && m.LastTouch == (misses ? 1 : 0), $"falscher Torschuetze {m.LastTouch}, Ereignis {e}");
        }
    }

    static void HoopNetwork()
    {
        foreach (var (delay, jitter, loss) in new[] { (0.01f, 0.005f, 0.0), (0.04f, 0.02f, 0.02), (0.08f, 0.03f, 0.05) })
        {
            var (now, late) = Network(delay, jitter, loss, 120, 5, Params.ForHoops());
            float At(List<float> d, double q) => d[(int)(d.Count * q)];
            Console.WriteLine($"    {delay * 1000,2:0} ms: zeitgleich zum Host {At(now, .5):0.00} (95 %: {At(now, .95):0.00}), ohne die Laufzeit {At(late, .5):0.00} (95 %: {At(late, .95):0.00}); Ball ist 1,4 breit");
            Check(At(late, .5) < 0.5f && At(late, .95) < 2f, "Ball laeuft auseinander");
        }
        // The own prediction runs into the basket: the score still comes from the host alone.
        var p = Params.ForHoops(); var remote = new RemoteBall();
        remote.Receive(new Snapshot { Seq = 1, Phase = Phase.Play, Ball = new BallState { Pos = Hoop.Middle(p, 1) + new Vec(0, 0.5f), Vel = new Vec(0, -6) } });
        for (int i = 0; i < 12; i++) remote.Update(p, NoCars, 1f / 60f);
        Check(remote.Score[0] == 0 && BallSim.GoalSide(p, remote.Sim) == 1 && remote.Sim.Pos.Y >= p[P.BallRadius] - 0.01f, "Mitspieler zaehlt selbst oder Ball faellt durch den Boden");

        // A basket on another machine: 80 ms late, 5 % of the messages lost, phases in the right order, the ball stays in the net.
        for (int seed = 0; seed < 20; seed++)
        {
            var m = new Match(p); remote = new RemoteBall(); var r = new Random(seed); var queue = new List<(float at, Snapshot s)>(); var seen = new List<Phase>(); ushort seq = 0;
            m.Update(NoCars, 1f / 60f, true); m.Update(NoCars, 1f / 60f, true); m.Ball = new BallState { Pos = Hoop.Middle(p, -1) + new Vec(0, 3), Vel = new Vec(-1, 0) };
            for (int f = 0; f < 60 * 7; f++)
            {
                float t = f / 60f; m.Update(NoCars, 1f / 60f, true);
                if (f % 2 == 0 && r.NextDouble() > 0.05) queue.Add((t + 0.08f + (float)r.NextDouble() * 0.03f, new Snapshot { Seq = ++seq, Phase = m.Phase, Ball = m.Ball, ScoreA = (byte)m.Score[0], ScoreB = (byte)m.Score[1] }));
                foreach (var q in queue.Where(q => q.at <= t).OrderBy(q => q.at)) remote.Receive(q.s); queue.RemoveAll(q => q.at <= t);
                remote.Update(p, NoCars, 1f / 60f);
                if (seq > 0 && remote.Phase != Phase.Waiting && (seen.Count == 0 || seen[seen.Count - 1] != remote.Phase)) seen.Add(remote.Phase);
                if (remote.Phase == Phase.Sink) Check(remote.Shown.X < -Hoop.Tip(p) && remote.Shown.Y < p[P.RimHeight] && remote.Shown.Y > p[P.BallRadius] - 0.05f && remote.Score[0] + remote.Score[1] == 1, $"Ball im Korb beim Mitspieler: {remote.Shown}");
            }
            Check(string.Join(" ", seen) == "Play Sink GoalPause Kickoff Play", "Reihenfolge beim Mitspieler: " + string.Join(" ", seen));
        }
    }

    static void HoopRefill()
    {
        var p = Params.ForHoops(); var a = CarSim.Spawn(p, 0, 0); var b = a; a.Boost = b.Boost = 0; b.Refill = p[P.ShortTeamBoost];
        a = Drive(p, a, 1, new CarInput()); b = Drive(p, b, 1, new CarInput());
        Check(Math.Abs(b.Boost / a.Boost - 1.5f) < 0.02f, $"{a.Boost} gegen {b.Boost}");
    }

    // ---------------------------------------------------------------- ball

    static CarBody Body(CarState c, int id) => new CarBody { Id = id, Team = id % 2, Pos = c.Pos, Vel = c.Vel, Angle = c.Angle, Roll = c.Roll };

    static void BallStaysInside()
    {
        var p = new Params(); var r = new Random(2); float rad = p[P.BallRadius], h = p[P.ArenaHeight], hw = p[P.ArenaWidth] / 2, max = p[P.BallMaxSpeed];
        for (int i = 0; i < 100; i++)
        {
            var b = new BallState { Pos = new Vec(0, h / 2) + Rnd(r, hw * 0.7f, h * 0.3f), Vel = Rnd(r, max, max) };
            for (int s = 0; s < 2400 && BallSim.GoalSide(p, b) == 0; s++)
            {
                BallSim.Step(p, ref b, NoCars, Dt);
                Check(b.Pos.IsFinite && b.Pos.Y >= rad - 0.01f && b.Pos.Y <= h - rad + 0.01f && b.Vel.Length <= max + 0.01f, $"Ball ausserhalb: {b.Pos}");
                if (Math.Abs(b.Pos.X) > hw - rad) Check(b.Pos.Y > p[P.GoalBottom] - 0.01f && b.Pos.Y < p.GoalTop + 0.01f, $"Ball in der Wand: {b.Pos}");
                if (_failed > 5) return;
            }
        }
    }

    static void BallSettles()
    {
        var p = new Params(); var b = new BallState { Pos = new Vec(0, 8), Vel = new Vec(1, 0) };
        for (int s = 0; s < 120 * 25; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(b.Pos.Y < p[P.BallRadius] + 0.05f && Math.Abs(b.Vel.Y) < 0.5f, $"Ball huepft noch: {b.Pos} {b.Vel}");
    }

    static void GoalLine()
    {
        var p = new Params(); float mid = p[P.GoalBottom] + p[P.GoalHeight] / 2, hw = p[P.ArenaWidth] / 2;
        Check(BallSim.GoalSide(p, new BallState { Pos = new Vec(hw + p[P.BallRadius] * 0.9f, mid) }) == 0, "halber Ball darf nicht zaehlen");
        foreach (int side in new[] { -1, 1 })
        {
            var b = new BallState { Pos = new Vec(side * (hw - 4), mid), Vel = new Vec(side * 25, 1) };
            for (int s = 0; s < 120 && BallSim.GoalSide(p, b) == 0; s++) BallSim.Step(p, ref b, NoCars, Dt);
            Check(BallSim.GoalSide(p, b) == side, $"Schuss aufs Tor {side} zaehlt nicht");
        }
    }

    static void PostAndWall()
    {
        var p = new Params(); float hw = p[P.ArenaWidth] / 2;
        foreach (float y in new[] { p[P.GoalBottom], p.GoalTop, p.GoalTop + 1f, p[P.ArenaHeight] - 0.8f, 0.8f, 2.4f })
        {
            var b = new BallState { Pos = new Vec(hw - 3, y), Vel = new Vec(20, 0) };
            for (int s = 0; s < 60; s++) BallSim.Step(p, ref b, NoCars, Dt);
            if (Math.Abs(y - p[P.GoalBottom]) > 0.01f && Math.Abs(y - p.GoalTop) > 0.01f) Check(b.Vel.X < 0, $"Ball prallt bei y={y} nicht ab");
            Check(BallSim.GoalSide(p, b) == 0 || (y >= p[P.GoalBottom] && y <= p.GoalTop), $"Tor durch die Wand bei y={y}");
        }
    }

    static void NoTunnel()
    {
        var p = new Params(); p[P.BallGravity] = 0;
        foreach (float angle in new[] { 0f, 1.57f, 3.14f, 0.7f })
            foreach (float off in new[] { 0f, 0.4f, -0.6f })
            {
                var b = new BallState { Pos = new Vec(0, 6) }; var car = new CarBody { Id = 7, Pos = new Vec(-6, 6 + off), Vel = new Vec(25, 0), Angle = angle };
                int hit = -1;
                for (int s = 0; s < 60; s++)
                {
                    car.Pos += car.Vel * Dt;
                    int h = BallSim.Step(p, ref b, new List<CarBody> { car }, Dt);
                    if (h >= 0) hit = h;
                }
                Check(hit == 7, $"Treffer nicht erkannt, Winkel {angle}, Versatz {off}");
                if (off == 0) Check(b.Vel.X > 24f && b.Pos.X > car.Pos.X, $"Ball muss vor dem Auto wegfliegen: {b.Vel}");
            }
    }

    static void Squeeze()
    {
        var p = new Params(); var b = new BallState { Pos = new Vec(0, p[P.BallRadius]) };
        var cars = new List<CarBody> { new CarBody { Id = 1, Pos = new Vec(0.05f, 1.4f), Vel = new Vec(0, -13) }, new CarBody { Id = 2, Pos = new Vec(1f, 0.225f), Vel = new Vec(-13, 0), Angle = 3.14f, Roll = 3.14f } };
        for (int s = 0; s < 240; s++)
        {
            BallSim.Step(p, ref b, cars, Dt);
            Check(b.Pos.IsFinite && b.Pos.Y >= p[P.BallRadius] - 0.01f && b.Vel.Length <= p[P.BallMaxSpeed] + 0.01f, $"instabil: {b.Pos} {b.Vel}");
            if (_failed > 5) return;
        }
    }

    // ---------------------------------------------------------------- car

    static CarState Drive(Params p, CarState c, float seconds, CarInput i, float dt = Dt)
    { for (float t = 0; t < seconds - dt / 2; t += dt) { CarSim.Step(p, ref c, i, dt); i.JumpPressed = i.SnapPressed = false; } return c; }

    static CarState Jump(Params p, CarState c, Vec stick) { CarSim.Step(p, ref c, new CarInput { JumpPressed = true, Stick = stick }, Dt); return c; }
    static CarInput Stick(float x, float y, bool boost = false) => new CarInput { Stick = new Vec(x, y), Boost = boost };
    static CarState InAir(Vec pos, float angle, float roll) => new CarState { Pos = pos, Angle = angle, Roll = roll, HasFlip = true, Boost = 100 };

    static void KickoffPlaces()
    {
        var p = new Params();
        for (int i = 0; i < 4; i++)
        {
            float x = CarSim.Spawn(p, 0, i).Pos.X;
            Check(x < -p[P.BallRadius] - p[P.CarLength] && x > -p[P.ArenaWidth] / 2 + 1, $"Platz {i} schlecht: {x}");
            var right = CarSim.Spawn(p, 1, i);
            Check(right.Pos.X == -x && right.Nose.X < 0 && right.Up.Y > 0.99f, "Teams starten nicht spiegelgleich");
            for (int j = 0; j < i; j++) Check(Math.Abs(x - CarSim.Spawn(p, 0, j).Pos.X) >= p[P.CarLength] * 1.2f, $"Plaetze {i} und {j} ueberlappen");
        }
    }

    static void CarJump()
    {
        var p = new Params();
        var c = Drive(p, CarSim.Spawn(p, 0, 0), 1f, Stick(1, 0));
        Check(Math.Abs(c.Vel.X - p[P.GroundSpeed]) < 0.1f && c.Grounded, $"Fahrtempo falsch: {c.Vel}");
        c = Drive(p, c, 1.4f, Stick(-1, 0));
        Check(Math.Abs(c.Vel.X + p[P.GroundSpeed]) < 0.1f && c.Nose.X < -0.99f && c.Up.Y > 0.99f, $"wendet nicht: {c.Vel} {c.Nose} {c.Up}");
        float floor = c.Pos.Y;
        c = Jump(p, c, new Vec()); Check(!c.Grounded && c.Vel.Y > p[P.JumpSpeed] * 0.9f, "Sprung wirkt nicht");
        float top = 0; var one = c; for (int i = 0; i < 120; i++) { CarSim.Step(p, ref one, new CarInput(), Dt); top = Math.Max(top, one.Pos.Y - floor); }
        Console.WriteLine($"    ein Sprung {top:0.0} hoch, Tor beginnt bei {p[P.GoalBottom]:0.0}");
        c = Drive(p, c, 0.3f, new CarInput());
        c = Jump(p, c, new Vec()); Check(c.Vel.Y > p[P.JumpSpeed] * 0.9f, "zweiter Sprung wirkt nicht");
        c = Drive(p, c, 0.3f, new CarInput()); float vy = c.Vel.Y;
        c = Jump(p, c, new Vec()); Check(c.Vel.Y < vy, "dritter Sprung darf nicht wirken");
        c = Drive(p, c, 2.5f, new CarInput()); Check(c.Grounded && c.HasFlip, "landet nicht");
        c = Drive(p, CarSim.Spawn(p, 0, 0), 0.3f, new CarInput()); c = Jump(p, c, new Vec()); c = Drive(p, c, 0.1f, new CarInput());
        c = Jump(p, c, new Vec(1, 0)); Check(c.Vel.X > p[P.DodgeSpeed] * 0.95f && c.FlipTime > 0 && !c.HasFlip, "Flip wirkt nicht");
        c = Drive(p, c, 3f, new CarInput());
        // No time limit: the second jump stays available as long as the car flies.
        p[P.CarGravity] = 2; c = Jump(p, c, new Vec()); c = Drive(p, c, 2f, new CarInput()); Check(!c.Grounded && c.HasFlip, "zweiter Sprung verfaellt");
    }

    /// Lengths in ball diameters (D), taken from the videos frame by frame. See the concept for the places.
    static void AsMeasured()
    {
        var p = new Params(); float d = p[P.BallRadius] * 2;
        void Is(string what, float v, float lo, float hi, string unit) { Console.WriteLine($"    {what}: {v:0.00} {unit}, im Original {lo:0.0#} bis {hi:0.0#}"); Check(v >= lo && v <= hi, what); }
        Is("Arena breit", p[P.ArenaWidth] / d, 16.8f, 17.4f, "D"); Is("Arena hoch", p[P.ArenaHeight] / d, 8.9f, 9.3f, "D");
        (float top, float time) Hop(bool hold)
        {
            var c = CarSim.Spawn(p, 0, 0); float y = c.Pos.Y, top = 0, t = 0; CarSim.Step(p, ref c, new CarInput { JumpPressed = true, JumpHeld = hold }, Dt);
            while (!c.Grounded && t < 5) { CarSim.Step(p, ref c, new CarInput { JumpHeld = hold }, Dt); top = Math.Max(top, c.Pos.Y - y); t += Dt; }
            return (top / d, t);
        }
        Is("Sprung angetippt", Hop(false).top, 0.45f, 0.6f, "D"); Is("Sprung gehalten", Hop(true).top, 1.2f, 1.7f, "D");
        var drive = Drive(p, CarSim.Spawn(p, 0, 0), 1.5f, Stick(1, 0)); Is("Fahrtempo", drive.Vel.X / d, 5f, 5.4f, "D/s");
        var boost = Drive(p, CarSim.Spawn(p, 0, 0), 0.1f, Stick(1, 0, true)); Is("Anfahren mit Boost", boost.Vel.X / d / 0.1f, 14f, 19f, "D/s2");
        boost = Drive(p, CarSim.Spawn(p, 0, 0), 1f, Stick(1, 0, true)); Is("Tempo mit Boost", boost.Vel.X / d, 5.8f, 6.7f, "D/s"); Is("Verbrauch", 100 - boost.Boost, 35f, 37f, "%/s");
        boost.Boost = 10; Is("Nachladen", Drive(p, boost, 1f, new CarInput()).Boost - 10, 35f, 39f, "%/s");
        var turn = Drive(p, InAir(new Vec(0, 6), 0, 0), 0.2f, Stick(0, 1)); Is("Nase nach 0,2 s", turn.Angle / M.Deg, 72f, 90f, "Grad von 90");
        var b = new BallState { Pos = new Vec(0, 8) }; for (int i = 0; i < 60; i++) BallSim.Step(p, ref b, NoCars, Dt); Is("Ball faellt", -b.Vel.Y / d / 0.5f, 3.1f, 4.5f, "D/s2");
        Check(BallSim.Spawn(p).Y == p[P.BallRadius], "Ball liegt beim Anstoss nicht am Boden");
        Is("Anstossplatz vorn", -CarSim.Spawn(p, 0, 0).Pos.X / d, 3.1f, 3.4f, "D"); Is("Anstossplatz hinten", -CarSim.Spawn(p, 0, 1).Pos.X / d, 6.4f, 6.8f, "D");
    }

    static void CarBoost()
    {
        var p = new Params();
        var c = Jump(p, CarSim.Spawn(p, 0, 0), new Vec(0, 1));
        c = Drive(p, c, 1f, Stick(0, 1, true));
        Check(c.Pos.Y > 6f && c.Nose.Y > 0.99f, $"Boost hebt nicht ab: {c.Pos}");
        Check(Math.Abs(c.Boost - (100 - p[P.BoostUsePerSecond])) < 1.5f, $"Verbrauch falsch: {c.Boost}");
        c = Drive(p, CarSim.Spawn(p, 0, 0), 1f, Stick(1, 0, true)); Check(c.Vel.X > p[P.CarMaxSpeed] - 0.1f, $"Boost am Boden zu langsam: {c.Vel}");
        c.Boost = 0; c = Drive(p, c, 5f, new CarInput()); Check(c.Boost == 100f, "Tank fuellt sich am Boden nicht");
    }

    static void CarTurns()
    {
        var p = new Params(); p[P.CarGravity] = 2;
        var c = Drive(p, InAir(new Vec(0, 6), 0, 0), 0.05f, Stick(0, 1));
        Check(Math.Abs(c.Angle - 36 * M.Deg) < 0.05f, $"dreht falsch: {c.Angle / M.Deg:0}");
        c = Drive(p, InAir(new Vec(0, 6), 0, 0), 0.12f, Stick(-1, 0)); Check(c.Nose.Y > 0.5f, "halbe Drehung geht nicht oben herum");
        c = Drive(p, InAir(new Vec(0, 6), M.Pi, M.Pi), 0.12f, Stick(1, 0)); Check(c.Nose.Y > 0.5f, "halbe Drehung geht nicht oben herum (links)");
        c = Drive(p, InAir(new Vec(0, 6), 0, 0), 0.6f, Stick(-1, 0)); Check(c.Nose.X < -0.99f && c.Up.Y < -0.99f, "nach der halben Drehung muss das Dach unten sein");
        c = Drive(p, InAir(new Vec(0, 6), 1, 0), 0.3f, new CarInput()); Check(Math.Abs(c.Angle - 1) < 0.001f, "ohne Stick muss die Nase stehen bleiben");
    }

    static void CarStaysInside()
    {
        var p = new Params(); var r = new Random(3); float hw = p[P.ArenaWidth] / 2, h = p[P.ArenaHeight], rad = CarShape.Radius(p); int air = 0, wall = 0;
        for (int i = 0; i < 40; i++)
        {
            var c = CarSim.Spawn(p, i % 2, i % 4); var inp = new CarInput();
            for (int s = 0; s < 1800; s++)
            {
                if (s % 30 == 0) inp = new CarInput { Stick = Rnd(r, 1, 1), Boost = r.Next(2) == 0, RollHeld = r.Next(4) == 0 };
                inp.JumpPressed = r.Next(40) == 0; inp.SnapPressed = r.Next(60) == 0;
                CarSim.Step(p, ref c, inp, 1f / 60f);
                Check(c.Pos.IsFinite && c.Vel.IsFinite && !float.IsNaN(c.Angle) && !float.IsNaN(c.Roll), "keine Zahl");
                Check(Arena.Surface(p, c.Pos, out _) > rad - 0.02f && Math.Abs(c.Pos.X) < hw && c.Pos.Y > 0 && c.Pos.Y < h && c.Vel.Length < p[P.CarMaxSpeed] + 0.01f, $"Auto draussen: {c.Pos} {c.Vel}");
                if (!c.Grounded) air++; else if (c.Normal.Y < 0.3f) wall++;
                if (_failed > 5) return;
            }
        }
        Check(air > 1000 && wall > 100, $"Test deckt zu wenig ab: Luft {air}, Wand {wall}");
    }

    static void CarFrameRate()
    {
        var p = new Params(); var ends = new List<Vec>();
        foreach (int fps in new[] { 30, 60, 144, 240 })
        {
            var c = Jump(p, CarSim.Spawn(p, 0, 0), new Vec());
            c = Drive(p, c, 0.5f, Stick(0.7f, 0.7f, true), 1f / fps);
            ends.Add(c.Pos);
        }
        float spread = ends.Max(a => ends.Max(b => (a - b).Length));
        Check(spread < 0.4f, $"Abweichung {spread:0.00}: {string.Join(" ", ends)}");
    }

    static void WallAndCeiling()
    {
        var p = new Params();
        var c = Drive(p, CarSim.Spawn(p, 1, 0), 0.1f, Stick(1, 0));
        c = Drive(p, c, 1.75f, Stick(1, 0));
        Check(c.Grounded && c.Normal.X < -0.9f && c.Pos.Y > 1.5f, $"faehrt mit gedruecktem Stick nicht die Wand hoch: {c.Pos} {c.Normal}");
        c.Boost = 10; var up = Drive(p, c, 0.3f, Stick(0, 1)); Check(up.Boost > 20, "Tank fuellt sich an der Wand nicht");
        up = Drive(p, up, 1.6f, Stick(-0.6f, 1)); up = Drive(p, up, 0.5f, Stick(-1, 0));
        Check(up.Grounded && up.Normal.Y < -0.9f && up.Up.Y < -0.9f && up.Vel.X < -5, $"faehrt nicht an der Decke: {up.Pos} {up.Normal} {up.Vel}");
        var fall = Drive(p, up, 4f, new CarInput()); Check(fall.Pos.Y < 1f, $"faellt ohne Gas nicht von der Decke: {fall.Pos}");
        Check(fall.Grounded && fall.Up.Y > 0.99f, "steht nach dem Fall nicht auf den Raedern");
        var jump = Jump(p, Drive(p, c, 0.3f, Stick(0, 1)), new Vec()); Check(jump.Vel.X < -p[P.JumpSpeed] * 0.9f, "springt nicht von der Wand weg");
    }

    static void RightsItself()
    {
        var p = new Params();
        foreach (float angle in new[] { 0f, 0.5f, 1.57f, 2.5f, 3.14f, -2.5f, -1.57f, -0.5f })
            foreach (float roll in new[] { 0f, M.Pi })
            {
                var c = Drive(p, InAir(new Vec(0, 2), angle, roll), 2.2f, new CarInput());
                Check(c.Grounded && c.Up.Y > 0.99f, $"liegt noch: Winkel {angle}, Rolle {roll}, {c.Pos} {c.Up}");
            }
    }

    static void AirRoll()
    {
        var p = new Params(); p[P.CarGravity] = 2;
        var start = InAir(new Vec(0, 6), 0, 0);
        var c = Drive(p, start, 0.2f, new CarInput { SnapPressed = true }); Check(c.Up.Y < -0.99f && CarShape.Flat(p, c.Roll), $"halbe Rolle: {c.Roll}");
        c = Drive(p, c, 0.2f, new CarInput { SnapPressed = true }); Check(c.Up.Y > 0.99f, "zweite halbe Rolle");
        c = Drive(p, start, 1f / 3, new CarInput { RollHeld = true }); Check(Math.Abs(M.Wrap(c.Roll - M.Pi)) < 0.1f, $"gehalten: {c.Roll}");
        c = Drive(p, c, 0.1f, new CarInput { RollHeld = true }); Check(!CarShape.Flat(p, c.Roll), "waehrend der Rolle darf nichts flach sein");
        c = Drive(p, c, 0.2f, new CarInput()); Check(CarShape.Flat(p, c.Roll), "rastet nach dem Loslassen nicht ein");
    }

    /// One frame of a car next to a ball that does not move.
    static CarEvents Touch(Params p, ref CarState c, Vec ball, CarInput inp, int steps = 1)
    {
        var sum = new CarEvents();
        for (int i = 0; i < steps; i++)
        {
            var e = CarSim.Step(p, ref c, inp, Dt, new BallState { Pos = ball }); inp.JumpPressed = false;
            sum.Reset |= e.Reset; if (e.Shot != Shot.None) { sum.Shot = e.Shot; sum.ShotDir = e.ShotDir; }
        }
        return sum;
    }

    static void FlipReset()
    {
        var p = new Params(); float reach = p[P.BallRadius] + CarShape.Radius(p);
        var c = InAir(new Vec(0, 6), 0, M.Pi); c.HasFlip = false; c.Boost = 10; c.Vel = new Vec(0, 2);   // upside down below the ball
        var e = Touch(p, ref c, new Vec(0, 6 + reach + 0.02f), new CarInput(), 4);
        Check(e.Reset && c.HasFlip && c.Boost > 39, "Raeder am Ball geben den Flip nicht zurueck");
        c = InAir(new Vec(0, 6), 0, 0); c.HasFlip = false; c.Vel = new Vec(0, 2);
        e = Touch(p, ref c, new Vec(0, 6 + reach + 0.02f), new CarInput(), 4); Check(!e.Reset && !c.HasFlip, "das Dach zaehlt als Rad");
        c = InAir(new Vec(0, 6), 0, M.Pi); c.HasFlip = false;
        e = Touch(p, ref c, new Vec(reach + 0.3f, 6), new CarInput(), 4); Check(!e.Reset, "die Nase zaehlt als Rad");
        c = InAir(new Vec(0, 11), 0, M.Pi); c.HasFlip = false; c.Vel = new Vec(0, 6);
        c = Drive(p, c, 0.4f, new CarInput()); Check(c.HasFlip && !c.Grounded, "Raeder an der Decke geben den Flip nicht zurueck");
        // The ball stays on the wheels, but bounces off the roof.
        var b = new BallState { Pos = new Vec(0, 6 + reach - 0.01f) };
        BallSim.Step(p, ref b, new List<CarBody> { new CarBody { Pos = new Vec(0, 6), Vel = new Vec(0, 5), Roll = M.Pi } }, Dt); float soft = b.Vel.Y;
        b = new BallState { Pos = new Vec(0, 6 + reach - 0.01f) };
        BallSim.Step(p, ref b, new List<CarBody> { new CarBody { Pos = new Vec(0, 6), Vel = new Vec(0, 5) } }, Dt);
        Check(Math.Abs(soft - 5) < 0.1f && b.Vel.Y > 5.8f, $"Raeder {soft}, Dach {b.Vel.Y}");
    }

    static CarEvents Fire(Params p, Vec ballFromCar, float angle, float roll, Vec stick, out CarState c)
    {
        c = InAir(new Vec(0, 6), angle, roll);
        return Touch(p, ref c, c.Pos + ballFromCar, new CarInput { Stick = stick, JumpPressed = true }, 3);
    }

    static void ShotRules()
    {
        var p = new Params(); float side = p[P.BallRadius] + CarShape.Radius(p) + 0.1f, front = p[P.BallRadius] + p[P.CarLength] / 2 + 0.1f;
        var e = Fire(p, new Vec(0, side), 0, M.Pi, new Vec(), out var c);
        Check(e.Shot == Shot.Purple && e.ShotDir.Y > 0.99f && c.Vel.Y < -p[P.JumpSpeed] * 0.9f, $"Purple: {e.Shot} {e.ShotDir} Auto {c.Vel}");
        e = Fire(p, new Vec(front, 0), 0, 0, new Vec(1, 0), out _); Check(e.Shot == Shot.Red && e.ShotDir.X > 0.99f, $"Red: {e.Shot} {e.ShotDir}");
        e = Fire(p, new Vec(-front, 0), 0, 0, new Vec(1, 0), out c); Check(e.Shot == Shot.Gold && e.ShotDir.X < -0.7f && e.ShotDir.Y > 0.1f && !c.HasFlip, $"Gold: {e.Shot} {e.ShotDir}");
        e = Fire(p, new Vec(-front, 0), 0, M.Pi, new Vec(-1, 0), out c); Check(e.Shot == Shot.White && e.ShotDir.X < -0.99f && c.HasFlip && e.Reset, $"White: {e.Shot} {e.ShotDir}");
        e = Fire(p, new Vec(-front, 0), 0, 0, new Vec(-1, 0), out _); Check(e.Shot == Shot.None, $"Heck voran, Raeder unten: {e.Shot}");
        e = Fire(p, new Vec(0, side), 0, 0, new Vec(), out _); Check(e.Shot == Shot.None, $"Sprung mit dem Dach am Ball: {e.Shot}");
        e = Fire(p, new Vec(front, 0), 0, 0, new Vec(), out _); Check(e.Shot == Shot.None, $"Sprung mit der Nase am Ball: {e.Shot}");
        // Mirrored: everything must work to the left as well.
        e = Fire(p, new Vec(-front, 0), M.Pi, M.Pi, new Vec(-1, 0), out _); Check(e.Shot == Shot.Red && e.ShotDir.X < -0.99f, $"Red nach links: {e.Shot}");
        e = Fire(p, new Vec(front, 0), M.Pi, M.Pi, new Vec(-1, 0), out _); Check(e.Shot == Shot.Gold && e.ShotDir.X > 0.7f, $"Gold nach rechts: {e.Shot}");
        e = Fire(p, new Vec(front, 0), M.Pi, 0, new Vec(1, 0), out _); Check(e.Shot == Shot.White, $"White nach rechts: {e.Shot}");
    }

    static void ShotLimits()
    {
        var p = new Params(); p[P.CarGravity] = 2; float front = p[P.BallRadius] + p[P.CarLength] / 2 + 0.1f;
        var e = Fire(p, new Vec(front + 1.5f, 0), 0, 0, new Vec(1, 0), out var c); Check(e.Shot == Shot.None, "Schuss aus der Ferne");
        e = Touch(p, ref c, c.Pos + new Vec(front, 0), Stick(1, 0)); Check(e.Shot == Shot.Red, "Red im Zeitfenster nicht erkannt");
        int more = 0; for (int i = 0; i < 100; i++) if (Touch(p, ref c, c.Pos + new Vec(front, 0), Stick(1, 0)).Shot != Shot.None) more++;
        Check(more == 0, "zweiter Schuss mit demselben Flip");
        Fire(p, new Vec(5, 0), 0, 0, new Vec(1, 0), out c); c = Drive(p, c, p[P.RedWindow] + 0.02f, Stick(1, 0));
        Check(Touch(p, ref c, c.Pos + new Vec(front, 0), Stick(1, 0)).Shot == Shot.None, "Schuss nach dem Zeitfenster");
        var rolling = InAir(new Vec(0, 6), 0, 1.6f);
        Check(Touch(p, ref rolling, new Vec(0, 6 - front), new CarInput { JumpPressed = true, RollHeld = true }).Shot == Shot.None, "Purple waehrend der Rolle");
    }

    static void ShotSpeed()
    {
        var p = new Params(); float d = p[P.BallRadius] * 2;
        foreach (var (shot, lo, hi) in new[] { (Shot.Purple, 4.5f, 5f), (Shot.Gold, 5f, 9f), (Shot.Red, 10.5f, 11.5f) })
        {
            var b = new BallState(); Shots.Apply(p, ref b, shot, new Vec(1, 0)); float v = b.Vel.Length / d;
            Console.WriteLine($"    {shot}: {v:0.0} Balldurchmesser pro Sekunde, im Original {lo:0.0} bis {hi:0.0}");
            Check(v > lo - 0.3f && v < hi + 0.3f, $"{shot} zu schnell oder zu langsam");
        }
        var fast = new BallState { Vel = new Vec(8, 0) }; Shots.Apply(p, ref fast, Shot.Red, new Vec(1, 0)); Check(Math.Abs(fast.Vel.X - 22) < 0.01f, "vorhandenes Tempo zaehlt nicht mit");
        var against = new BallState { Vel = new Vec(-20, 3) }; Shots.Apply(p, ref against, Shot.Purple, new Vec(1, 0)); Check(Math.Abs(against.Vel.X - 6) < 0.01f && against.Vel.Y == 3, "entgegenkommender Ball wird nicht gedreht");
    }

    static void PadsWork()
    {
        var p = new Params(); Check(new Pads(p).Pos.Length == 0, "Kugeln muessen im Standard aus sein");
        p[P.PadBoost] = 60; var pads = new Pads(p);
        Check(pads.Pos.Length == 3, "drei Kugeln erwartet");
        foreach (var q in pads.Pos) Check(Math.Abs(q.X) + Pads.Radius < p[P.ArenaWidth] / 2 && q.Y + Pads.Radius < p[P.ArenaHeight], $"Kugel ausserhalb: {q}");
        Check(!pads.Touch(p, new Vec(0, 1), out _), "Kugel aus der Ferne genommen");
        Check(pads.Touch(p, pads.Pos[1], out int i) && i == 1, "Kugel nicht genommen");
        Check(!pads.Ready(1) && !pads.Touch(p, pads.Pos[1], out _), "Kugel doppelt genommen");
        pads.Update(p[P.PadRespawn] + 0.01f); Check(pads.Ready(1), "Kugel kommt nicht wieder");
    }

    static void RamWorks()
    {
        var p = new Params();
        CarState At(float x, float v) { var c = InAir(new Vec(x, 3), 0, 0); c.Vel = new Vec(v, 0); return c; }
        var me = At(0.9f, 0); Check(Bump.Solve(p, ref me, 9, Body(At(0, 13), 1), true, out _) && me.Vel.X > 6 && me.Vel.Y > 2, $"Rammen wirkt nicht: {me.Vel}");
        me = At(0, 13); Check(!Bump.Solve(p, ref me, 9, Body(At(0.9f, 0), 1), true, out bool touched) && touched, "der Schnellere fliegt");
        me = At(0.9f, 0); Check(!Bump.Solve(p, ref me, 9, Body(At(0, 5), 1), true, out _) && me.Pos.X > 0.9f, "zu langsam: soll nur schieben");
        me = At(5, 0); Check(!Bump.Solve(p, ref me, 9, Body(At(0, 13), 1), true, out touched) && !touched, "wirkt aus der Ferne");
        me = At(0.9f, 0); Check(!Bump.Solve(p, ref me, 9, Body(At(0, -13), 1), true, out _), "wegfahrendes Auto rammt");
        // Two cars in the same place come apart when each side moves only its own.
        var a = At(0, 0); var b = At(0.1f, 0);
        for (int i = 0; i < 60; i++) { var ba = Body(a, 0); Bump.Solve(p, ref a, 0, Body(b, 1), false, out _); Bump.Solve(p, ref b, 1, ba, false, out _); }
        Check(Math.Abs(a.Pos.X - b.Pos.X) > 0.9f || Math.Abs(a.Pos.Y - b.Pos.Y) > 0.45f, $"Autos stecken ineinander: {a.Pos} {b.Pos}");
    }

    static void BotsScore()
    {
        var p = new Params(); int goals = 0, shots = 0; float air = 0;
        for (int game = 0; game < 6; game++)
        {
            var m = new Match(p); var cars = new CarState[2];
            void Place() { for (int i = 0; i < 2; i++) { cars[i] = CarSim.Spawn(p, i, 0); cars[i].Pos.X += game * 0.37f * (i + 1); } }
            Place();
            for (int f = 0; f < 60 * 90; f++)
            {
                var bodies = new List<CarBody>();
                for (int i = 0; i < 2; i++)
                {
                    if (m.Phase == Phase.Play)
                    {
                        var e = CarSim.Step(p, ref cars[i], Bot.Think(p, cars[i], i, m.Ball), 1f / 60f, m.Ball);
                        if (e.Shot != Shot.None && m.Shoot(Body(cars[i], i), e.Shot, e.ShotDir, 0.3f)) shots++;
                        if (!cars[i].Grounded) air++;
                    }
                    bodies.Add(Body(cars[i], i));
                }
                if (m.Update(bodies, 1f / 60f, true) == MatchEvent.Kickoff) Place();
            }
            goals += m.Score[0] + m.Score[1];
        }
        Console.WriteLine($"    {goals} Tore und {shots} Schuesse in 6 Spielen zu 90 s, {air / (6 * 2 * 60 * 90) * 100:0} % der Zeit in der Luft");
        Check(goals >= 6, "Bots treffen nicht"); Check(shots >= 6, "Bots schiessen keine Red Shots");
    }

    static void NetworkOwnHit()
    {
        var p = new Params(); var remote = new RemoteBall(); float r = p[P.BallRadius];
        var still = new Snapshot { Seq = 1, Phase = Phase.Play, Ball = new BallState { Pos = new Vec(0, r) } };
        remote.Receive(still);
        var car = new List<CarBody> { new CarBody { Id = 3, Pos = new Vec(-1.05f, 0.4f), Vel = new Vec(11, 0) } };
        remote.Update(p, car, 1f / 60f);
        Check(remote.Sim.Vel.X > 8, "eigener Treffer wirkt nicht sofort");
        still.Seq = 2; remote.Receive(still);
        Check(remote.Sim.Vel.X > 8, "alte Host-Nachricht macht den Treffer rueckgaengig");
        for (int i = 0; i < 12; i++) remote.Update(p, NoCars, 1f / 60f);
        still.Seq = 3; still.Ball.Pos = new Vec(2, r); remote.Receive(still);
        for (int i = 0; i < 60; i++) { still.Seq++; remote.Receive(still); remote.Update(p, NoCars, 1f / 60f); }
        Check((remote.Shown - still.Ball.Pos).Length < 0.1f, "keine Einigung mit dem Host");
    }

    /// A car on another machine shoots a ball. Position, pose and shot reach the host late, the ball comes back late.
    static void NetworkShot()
    {
        var p = new Params(); var r = new Random(8); const float delay = 0.08f; int accepted = 0, tries = 60; var jumps = new List<float>();
        for (int k = 0; k < tries; k++)
        {
            var m = new Match(p); m.Update(NoCars, 0.02f, true); for (int i = 0; i < p[P.KickoffDelay] / 0.02f + 5; i++) m.Update(NoCars, 0.02f, true);
            var remote = new RemoteBall(); ushort seq = 0; float x = (float)r.NextDouble() * 10 - 5;
            m.Ball = new BallState { Pos = new Vec(x, 5), Vel = Rnd(r, 4, 4) }; remote.Receive(new Snapshot { Seq = ++seq, Phase = Phase.Play, Ball = m.Ball });
            var c = InAir(new Vec(x - 2.2f, 5), 0, 0); c.Vel = new Vec(6, 3); bool flipped = false, fired = false;
            var up = new List<(float at, Action run)>(); var down = new List<(float at, Snapshot s)>(); var seen = new List<CarBody>(); float worst = 0;
            for (float t = 0; t < 1f; t += 1f / 60f)
            {
                var ball = remote.Sim; Vec d = (ball.Pos - c.Pos).NormalizedOr(new Vec(1, 0));
                var inp = new CarInput { Stick = d }; if (!flipped && CarShape.Gap(p, c.Pos, c.Angle, ball.Pos, out _, out _) < 0.5f) { inp.JumpPressed = true; flipped = true; }
                var e = CarSim.Step(p, ref c, inp, 1f / 60f, ball);
                var body = Body(c, 4); up.Add((t + delay, () => { seen.Clear(); seen.Add(body); }));
                if (e.Shot != Shot.None && !fired) { fired = true; remote.Shoot(p, 4, e.Shot, e.ShotDir); up.Add((t + delay, () => { if (m.Shoot(seen[0], e.Shot, e.ShotDir, 2.5f)) accepted++; })); }
                foreach (var u in up.Where(u => u.at <= t).ToList()) u.run(); up.RemoveAll(u => u.at <= t);
                m.Update(new List<CarBody>(seen), 1f / 60f, true);
                if ((int)(t * 60) % 2 == 0 && r.NextDouble() > 0.05) down.Add((t + delay, new Snapshot { Seq = ++seq, Phase = m.Phase, Ball = m.Ball }));
                Vec before = remote.Shown;
                foreach (var q in down.Where(q => q.at <= t).ToList()) remote.Receive(q.s); down.RemoveAll(q => q.at <= t);
                worst = Math.Max(worst, (remote.Shown - before).Length);
                remote.Update(p, new List<CarBody> { body }, 1f / 60f);
            }
            if (!fired) tries--; else jumps.Add(worst);
        }
        jumps.Sort();
        Console.WriteLine($"    {accepted} von {tries} Schuessen angenommen, sichtbarer Sprung des Balls hoechstens {jumps.Last():0.00}");
        Check(tries >= 40, $"zu wenig Schuesse im Test: {tries}"); Check(accepted >= tries * 0.95f, "Host lehnt gueltige Schuesse ab");
    }
}
