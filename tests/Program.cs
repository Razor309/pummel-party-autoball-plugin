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

    static void KickoffPlaces()
    {
        var p = new Params();
        for (int i = 0; i < 4; i++)
        {
            float x = CarSim.Spawn(p, 0, i).Pos.X;
            Check(x < -p[P.BallRadius] - p[P.CarRadius], $"Platz {i} liegt am Ball: {x}");
            Check(CarSim.Spawn(p, 1, i).Pos.X == -x, "Teams starten nicht spiegelgleich");
            for (int j = 0; j < i; j++) Check(Math.Abs(x - CarSim.Spawn(p, 0, j).Pos.X) >= p[P.CarRadius] * 2, $"Plaetze {i} und {j} ueberlappen");
        }
    }

    static void Check(bool ok, string what) { if (!ok) { _failed++; Console.WriteLine("    FEHLER: " + what); } }

    static int Main()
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
            ("Auto: faehrt, springt, Doppelsprung, kein dritter Sprung", CarJump),
            ("Auto: Boost hebt ab, Tank leert und fuellt sich", CarBoost),
            ("Auto: Boost-Tempo bleibt in der Luft erhalten", CarKeepsSpeed),
            ("Auto: verlaesst die Arena nie, auch nicht durchs Tor", CarStaysInside),
            ("Auto: Ergebnis haengt kaum von der Bildrate ab", CarFrameRate),
            ("Pads: fuellen, verschwinden, kommen wieder", PadsWork),
            ("Rammen: nur der Langsamere fliegt, erst ab dem Mindesttempo", RamWorks),
            ("Ablauf: Anstoss, Tor, Pause, Anstoss, Eigentor", MatchFlow),
            ("Ablauf: Bots spielen und schiessen Tore", BotsScore),
            ("Nachrichten: hin und zurueck gleich", WireRoundTrip),
            ("Nachrichten: Muell wird verworfen", WireGarbage),
            ("Netz: Mitspieler sieht den Ball nah am Host (80 ms, 5 % Verlust)", NetworkFollow),
            ("Netz: eigener Treffer wirkt sofort, spaeter Einigung", NetworkOwnHit),
        };
        foreach (var (name, run) in tests)
        {
            int before = _failed;
            try { run(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME: " + e); }
            Console.WriteLine((_failed == before ? "ok      " : "FEHLER  ") + name);
        }
        Console.WriteLine(_failed == 0 ? $"\nAlle {tests.Length} Tests bestanden." : $"\n{_failed} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static Vec Rnd(Random r, float x, float y) => new Vec((float)(r.NextDouble() * 2 - 1) * x, (float)(r.NextDouble() * 2 - 1) * y);

    static void PadsWork()
    {
        var p = new Params(); var pads = new Pads(p);
        Check(pads.Pos.Length == 3, "drei Pads erwartet");
        foreach (var q in pads.Pos) Check(Math.Abs(q.X) + Pads.Radius < p[P.ArenaWidth] / 2 && q.Y + Pads.Radius < p[P.ArenaHeight], $"Pad ausserhalb: {q}");
        Check(!pads.Touch(p, new Vec(0, 1), out _), "Pad aus der Ferne genommen");
        Check(pads.Touch(p, pads.Pos[1], out int i) && i == 1, "Pad nicht genommen");
        Check(!pads.Ready(1) && !pads.Touch(p, pads.Pos[1], out _), "Pad doppelt genommen");
        pads.Update(p[P.PadRespawn] + 0.01f); Check(pads.Ready(1), "Pad kommt nicht wieder");
        p[P.PadBoost] = 0; Check(new Pads(p).Pos.Length == 0, "Pads nicht abschaltbar");
    }

    static void RamWorks()
    {
        var p = new Params(); Vec a = new Vec(0, 1), b = new Vec(1.9f, 1), v;
        Check(Ram.Hit(p, b, new Vec(), a, new Vec(20, 0), out v) && v.X > 12 && v.Y > 3, $"Rammen wirkt nicht: {v}");
        Check(!Ram.Hit(p, a, new Vec(20, 0), b, new Vec(), out _), "der Schnellere fliegt");
        Check(!Ram.Hit(p, b, new Vec(), a, new Vec(5, 0), out _), "zu langsam, wirkt trotzdem");
        Check(!Ram.Hit(p, new Vec(5, 1), new Vec(), a, new Vec(20, 0), out _), "wirkt aus der Ferne");
        Check(!Ram.Hit(p, b, new Vec(), a, new Vec(-20, 0), out _), "wegfahrendes Auto rammt");
    }

    static void ParamsTable()
    {
        Check(Params.Defs.Length == (int)P.Count, "Anzahl Definitionen passt nicht zum Enum");
        var d = new Params();
        Check(new Params().Sanitize().SameAs(d), "Standardwerte sollten unveraendert gueltig sein");
        d[P.ArenaWidth] = float.NaN; d[P.BallRadius] = 99;
        d.Sanitize();
        Check(d[P.ArenaWidth] == 28f && d[P.BallRadius] == 2.5f, "Grenzen greifen nicht");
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

    static void BallStaysInside()
    {
        var p = new Params(); var r = new Random(2);
        for (int i = 0; i < 100; i++)
        {
            var b = new BallState { Pos = new Vec(0, 6) + Rnd(r, 10, 4), Vel = Rnd(r, 32, 32) };
            for (int s = 0; s < 2400 && BallSim.GoalSide(p, b) == 0; s++)
            {
                BallSim.Step(p, ref b, NoCars, Dt);
                bool inGoal = Math.Abs(b.Pos.X) > 14f - 1f;
                Check(b.Pos.IsFinite && b.Pos.Y >= 0.99f && b.Pos.Y <= 11.01f && b.Vel.Length <= 32.01f, $"Ball ausserhalb: {b.Pos}");
                if (inGoal) Check(b.Pos.Y > p[P.GoalBottom] - 0.01f && b.Pos.Y < p.GoalTop + 0.01f, $"Ball in der Wand: {b.Pos}");
                if (_failed > 5) return;
            }
        }
    }

    static void BallSettles()
    {
        var p = new Params(); var b = new BallState { Pos = new Vec(0, 8), Vel = new Vec(1, 0) };
        for (int s = 0; s < 120 * 20; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(b.Pos.Y < 1.05f && Math.Abs(b.Vel.Y) < 0.5f, $"Ball huepft noch: {b.Pos} {b.Vel}");
    }

    static void GoalLine()
    {
        var p = new Params(); float mid = p[P.GoalBottom] + p[P.GoalHeight] / 2;
        Check(BallSim.GoalSide(p, new BallState { Pos = new Vec(14.9f, mid) }) == 0, "halber Ball darf nicht zaehlen");
        var b = new BallState { Pos = new Vec(10, mid), Vel = new Vec(25, 1) };
        for (int s = 0; s < 120 && BallSim.GoalSide(p, b) == 0; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(BallSim.GoalSide(p, b) == 1, "Schuss aufs rechte Tor zaehlt nicht");
        b = new BallState { Pos = new Vec(-10, mid), Vel = new Vec(-25, 1) };
        for (int s = 0; s < 120 && BallSim.GoalSide(p, b) == 0; s++) BallSim.Step(p, ref b, NoCars, Dt);
        Check(BallSim.GoalSide(p, b) == -1, "Schuss aufs linke Tor zaehlt nicht");
    }

    static void PostAndWall()
    {
        var p = new Params();
        foreach (float y in new[] { p[P.GoalBottom], p.GoalTop, p.GoalTop + 1.5f, 10.5f, 1.2f })
        {
            var b = new BallState { Pos = new Vec(11, y), Vel = new Vec(20, 0) };
            float maxX = 0;
            for (int s = 0; s < 60; s++) { BallSim.Step(p, ref b, NoCars, Dt); maxX = Math.Max(maxX, b.Pos.X); }
            if (Math.Abs(y - p[P.GoalBottom]) > 0.01f && Math.Abs(y - p.GoalTop) > 0.01f)
                Check(b.Vel.X < 0, $"Ball prallt bei y={y} nicht ab");
            Check(BallSim.GoalSide(p, b) == 0 || (y >= p[P.GoalBottom] && y <= p.GoalTop), $"Tor durch die Wand bei y={y}");
        }
    }

    static void NoTunnel()
    {
        var p = new Params(); p[P.BallGravity] = 0;
        var b = new BallState { Pos = new Vec(0, 6) }; var car = new CarBody { Id = 7, Pos = new Vec(-6, 6), Vel = new Vec(21, 0) };
        int hit = -1;
        for (int s = 0; s < 60; s++)
        {
            car.Pos += car.Vel * Dt;
            int h = BallSim.Step(p, ref b, new List<CarBody> { car }, Dt);
            if (h >= 0) hit = h;
        }
        Check(hit == 7, "Treffer nicht erkannt");
        Check(b.Vel.X > 21f && b.Pos.X > car.Pos.X, $"Ball muss schneller wegfliegen als das Auto: {b.Vel}");
    }

    static void Squeeze()
    {
        var p = new Params(); var b = new BallState { Pos = new Vec(0, 1) };
        var cars = new List<CarBody> { new CarBody { Id = 1, Pos = new Vec(0.05f, 2.2f), Vel = new Vec(0, -20) }, new CarBody { Id = 2, Pos = new Vec(1.2f, 0.9f), Vel = new Vec(-11, 0) } };
        for (int s = 0; s < 240; s++)
        {
            BallSim.Step(p, ref b, cars, Dt);
            Check(b.Pos.IsFinite && b.Pos.Y >= 0.99f && b.Vel.Length <= 32.01f, $"instabil: {b.Pos} {b.Vel}");
            if (_failed > 5) return;
        }
    }

    static CarState Drive(Params p, CarState c, float seconds, CarInput i, float dt = Dt)
    { for (float t = 0; t < seconds - dt / 2; t += dt) CarSim.Step(p, ref c, i, dt); return c; }

    static CarState Jump(Params p, CarState c, Vec stick) { CarSim.Step(p, ref c, new CarInput { JumpPressed = true, Stick = stick }, Dt); return c; }

    static void CarJump()
    {
        var p = new Params();
        var c = Drive(p, CarSim.Spawn(p, 0, 0), 0.5f, new CarInput { Stick = new Vec(1, 0) });
        Check(Math.Abs(c.Vel.X - 11f) < 0.1f && c.Grounded, $"Fahrtempo falsch: {c.Vel}");
        c = Jump(p, c, new Vec()); Check(!c.Grounded && c.Vel.Y > 9, "Sprung wirkt nicht");
        c = Drive(p, c, 0.3f, new CarInput());
        c = Jump(p, c, new Vec()); Check(c.Vel.Y > 9, "zweiter Sprung wirkt nicht");
        c = Drive(p, c, 0.3f, new CarInput()); float vy = c.Vel.Y;
        c = Jump(p, c, new Vec()); Check(c.Vel.Y < vy, "dritter Sprung darf nicht wirken");
        c = Drive(p, c, 2f, new CarInput()); Check(c.Grounded && c.JumpsUsed == 0, "landet nicht");
        c = Jump(p, c, new Vec()); c = Drive(p, c, 0.1f, new CarInput()); float vx = c.Vel.X;
        c = Jump(p, c, new Vec(-1, 0)); Check(c.Vel.X < vx - 10 && c.FlipTime > 0, "Flip wirkt nicht");
    }

    static void CarBoost()
    {
        var p = new Params();
        var c = Drive(p, CarSim.Spawn(p, 0, 0), 0.8f, new CarInput { Stick = new Vec(0, 1), Boost = true });
        Check(c.Pos.Y > 4f, $"Boost hebt nicht ab: {c.Pos}");
        Check(Math.Abs(c.Boost - 64f) < 1.5f, $"Verbrauch falsch: {c.Boost}");
        c = Drive(p, c, 5f, new CarInput { Stick = new Vec(0, 1), Boost = true });
        Check(c.Boost < 2f || c.Grounded, $"Tank nie leer: {c.Boost}");
        c = Drive(p, c, 5f, new CarInput()); Check(c.Boost == 100f, "Tank fuellt sich am Boden nicht");
    }

    static void CarKeepsSpeed()
    {
        var p = new Params();
        var c = new CarState { Pos = new Vec(-8, 8), Vel = new Vec(18, 0), Nose = new Vec(1, 0) };
        c = Drive(p, c, 0.4f, new CarInput { Stick = new Vec(1, 0) });
        Check(c.Vel.X > 17.9f, $"Luftsteuerung bremst den Boost: {c.Vel}");
    }

    static void CarStaysInside()
    {
        var p = new Params(); var r = new Random(3);
        for (int i = 0; i < 40; i++)
        {
            var c = CarSim.Spawn(p, i % 2, i % 4); var inp = new CarInput();
            for (int s = 0; s < 1800; s++)
            {
                if (s % 30 == 0) inp = new CarInput { Stick = Rnd(r, 1, 1), Boost = r.Next(2) == 0 };
                inp.JumpPressed = r.Next(40) == 0;
                CarSim.Step(p, ref c, inp, 1f / 60f);
                Check(c.Pos.IsFinite && Math.Abs(c.Pos.X) <= 13.11f && c.Pos.Y >= 0.89f && c.Pos.Y <= 11.11f, $"Auto draussen: {c.Pos}");
                if (_failed > 5) return;
            }
        }
    }

    static void CarFrameRate()
    {
        var p = new Params(); var ends = new List<Vec>();
        foreach (int fps in new[] { 30, 60, 144, 240 })
        {
            var c = CarSim.Spawn(p, 0, 0);
            c = Drive(p, c, 0.5f, new CarInput { Stick = new Vec(0.7f, 0.7f), Boost = true }, 1f / fps);
            ends.Add(c.Pos);
        }
        float spread = ends.Max(a => ends.Max(b => (a - b).Length));
        Check(spread < 0.6f, $"Abweichung {spread:0.00}: {string.Join(" ", ends)}");
    }

    static void MatchFlow()
    {
        var p = new Params(); var m = new Match(p); float mid = p[P.GoalBottom] + p[P.GoalHeight] / 2;
        Check(m.Update(NoCars, 0.02f, false) == MatchEvent.None && m.Phase == Phase.Waiting, "wartet nicht auf den Start");
        Check(m.Update(NoCars, 0.02f, true) == MatchEvent.Kickoff, "kein Anstoss");
        for (int i = 0; i < 70; i++) m.Update(NoCars, 0.02f, true);
        Check(m.Phase == Phase.Play, "Anstoss endet nicht");
        m.Ball = new BallState { Pos = new Vec(-12, mid), Vel = new Vec(-25, 0) };   // ball into the goal of team 0
        MatchEvent e = MatchEvent.None;
        for (int i = 0; i < 50 && e == MatchEvent.None; i++) e = m.Update(NoCars, 0.02f, true);
        Check(e == MatchEvent.Goal && m.Score[1] == 1 && m.Score[0] == 0 && m.ScoringTeam == 1, "Tor falsch gezaehlt");
        e = MatchEvent.None;
        int frames = 0; while (e == MatchEvent.None && frames++ < 500) e = m.Update(NoCars, 0.02f, true);
        Check(e == MatchEvent.Kickoff && m.Score[1] == 1, "nach dem Tor kein neuer Anstoss oder doppelt gezaehlt");
        Check(Math.Abs(frames * 0.02f - 1.8f) < 0.1f, $"Torpause dauert {frames * 0.02f}");
    }

    static void BotsScore()
    {
        var p = new Params(); int goals = 0, touches = 0;
        for (int game = 0; game < 4; game++)
        {
            var m = new Match(p); var cars = new CarState[2];
            for (int i = 0; i < 2; i++) { cars[i] = CarSim.Spawn(p, i, 0); cars[i].Pos.X += game * 0.7f; }
            for (int f = 0; f < 60 * 90; f++)
            {
                var bodies = new List<CarBody>();
                for (int i = 0; i < 2; i++)
                {
                    if (m.Phase == Phase.Play) CarSim.Step(p, ref cars[i], Bot.Think(p, cars[i], i, m.Ball), 1f / 60f);
                    bodies.Add(new CarBody { Id = i, Team = i, Pos = cars[i].Pos, Vel = cars[i].Vel });
                }
                if (m.Update(bodies, 1f / 60f, true) == MatchEvent.Kickoff) for (int i = 0; i < 2; i++) { cars[i] = CarSim.Spawn(p, i, 0); cars[i].Pos.X += game * 0.7f; }
                if (m.LastTouch >= 0) touches++;
            }
            goals += m.Score[0] + m.Score[1];
        }
        Console.WriteLine($"    {goals} Tore in 4 Spielen zu 90 s");
        Check(touches > 0 && goals >= 4, "Bots treffen nicht");
    }

    static void WireRoundTrip()
    {
        var p = new Params(); p[P.ArenaWidth] = 33;
        Check(Wire.TrySetup(Wire.Setup(p), out var q) && q.SameAs(p), "Setup");
        var s = new Snapshot { Seq = 65535, Phase = Phase.Play, Ball = new BallState { Pos = new Vec(1.5f, 2), Vel = new Vec(-3, 4) }, ScoreA = 2, ScoreB = 9 };
        Check(Wire.TrySnap(Wire.Snap(s), out var t) && t.Equals(s), "Snapshot");
        Check(Wire.TryEvent(Wire.Event(MatchEvent.Goal, 1, 6), out var e, out int team, out int by) && e == MatchEvent.Goal && team == 1 && by == 6, "Ereignis");
        Check(Wire.ReadHeader(Wire.Hello(), out var type, out var ver) && type == Msg.Hello && ver == Wire.Version, "Hello");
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
            var d = new byte[r.Next(0, 120)]; r.NextBytes(d); if (d.Length > 1) { d[0] = (byte)r.Next(1, 5); d[1] = Wire.Version; }
            Wire.TryEvent(d, out _, out _, out _); Wire.TrySnap(d, out _);
            if (Wire.TrySetup(d, out var p)) Check(p[P.ArenaWidth] >= 16, "ungepruefte Parameter");
        }
    }

    /// Host and one other machine with delay, jitter and loss. now = distance to the host ball at the same
    /// moment (contains the delay itself), late = distance to where the host ball was when the message was sent.
    static (List<float> now, List<float> late) Network(float delay, float jitter, double loss, float seconds, int seed)
    {
        var p = new Params(); var r = new Random(seed); var m = new Match(p); var remote = new RemoteBall();
        var queue = new List<(float at, Snapshot s)>(); var now = new List<float>(); var late = new List<float>();
        var history = new List<(Phase phase, Vec pos)>(); int back = (int)Math.Round((delay + jitter / 2) * 60); ushort seq = 65500; float next = 0;
        var cars = new[] { CarSim.Spawn(p, 0, 0), CarSim.Spawn(p, 1, 0) };
        for (float t = 0; t < seconds; t += 1f / 60f)
        {
            var bodies = new List<CarBody>();
            for (int i = 0; i < 2; i++)
            {
                if (m.Phase == Phase.Play) CarSim.Step(p, ref cars[i], Bot.Think(p, cars[i], i, m.Ball), 1f / 60f);
                bodies.Add(new CarBody { Id = i, Team = i, Pos = cars[i].Pos, Vel = cars[i].Vel });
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
            Console.WriteLine($"    {delay * 1000,2:0} ms: zeitgleich zum Host {At(now, .5):0.00} (95 %: {At(now, .95):0.00}), ohne die Laufzeit {At(late, .5):0.00} (95 %: {At(late, .95):0.00}); Ball ist 2,0 breit");
            Check(At(late, .5) < 0.5f && At(late, .95) < 2f, "Ball laeuft auseinander");
        }
    }

    static void NetworkOwnHit()
    {
        var p = new Params(); var remote = new RemoteBall();
        var still = new Snapshot { Seq = 1, Phase = Phase.Play, Ball = new BallState { Pos = new Vec(0, 1) } };
        remote.Receive(still);
        var car = new List<CarBody> { new CarBody { Id = 3, Pos = new Vec(-1.8f, 0.9f), Vel = new Vec(11, 0) } };
        remote.Update(p, car, 1f / 60f);
        Check(remote.Sim.Vel.X > 8, "eigener Treffer wirkt nicht sofort");
        still.Seq = 2; remote.Receive(still);
        Check(remote.Sim.Vel.X > 8, "alte Host-Nachricht macht den Treffer rueckgaengig");
        for (int i = 0; i < 12; i++) remote.Update(p, NoCars, 1f / 60f);
        still.Seq = 3; still.Ball.Pos = new Vec(2, 1); remote.Receive(still);
        for (int i = 0; i < 60; i++) { still.Seq++; remote.Receive(still); remote.Update(p, NoCars, 1f / 60f); }
        Check((remote.Shown - still.Ball.Pos).Length < 0.1f, "keine Einigung mit dem Host");
    }
}
