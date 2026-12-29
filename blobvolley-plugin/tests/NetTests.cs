using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlobVolley.Core;

static partial class Tests
{
    static MatchState SampleState() => new MatchState
    {
        Seq = 65000, Turn = 777, Phase = Phase.Rally, Server = 1, Winner = -1, LastBlob = 3, ScoreA = 4, ScoreB = 6, TouchesA = 2, TouchesB = 0,
        Ball = new BallState { Pos = new Vec(-3.25f, 7.5f), Vel = new Vec(11.5f, -2.25f) }, Clock = 61.5f, Rally = 8.25f, Since = 0.5f
    };

    static void WireRoundTrip()
    {
        var p = new Params(); p[P.RunSpeed] = 8; p[P.PointsToWin] = 11;
        Check(Wire.TrySetup(Wire.Setup(p), out var q) && q.SameAs(p), "Einstellungen");
        Check(Wire.TryState(Wire.State(SampleState(), 12.5f), out var s, out float time) && s.Equals(SampleState()) && time == 12.5f, "Stand");
        var c = new Contact { Turn = 65535, Blob = 7, Ball = SampleState().Ball };
        Check(Wire.TryContact(Wire.Contact(c, 3.25f), out var d, out time) && d.Equals(c) && time == 3.25f, "Beruehrung");
        Check(Wire.ReadHeader(Wire.Hello(), out var type, out byte version) && type == Msg.Hello && version == Wire.Version, "Meldung des Mitspielers");
    }

    static void WireRejects()
    {
        byte[][] good = { Wire.Setup(new Params()), Wire.Hello(), Wire.State(SampleState(), 1), Wire.Contact(new Contact { Turn = 1 }, 1) };
        Check(good.All(g => g.Length >= 2), "Nachrichten sind leer");
        foreach (var g in good.Where(g => g.Length >= 2))
            for (int n = 0; n < g.Length; n++)
            {
                var cut = g.Take(n).ToArray();
                Check(!Wire.TrySetup(cut, out _) && !Wire.TryState(cut, out _, out _) && !Wire.TryContact(cut, out _, out _), "abgeschnittene Nachricht angenommen");
            }
        Check(!Wire.ReadHeader(null, out _, out _) && !Wire.ReadHeader(new byte[] { 99, 1 }, out _, out _), "fremde Nachricht erkannt");
        var other = Wire.State(SampleState(), 1); if (other.Length > 1) other[1]++;
        Check(!Wire.TryState(other, out _, out _), "andere Version angenommen");
        foreach (var bad in new Func<MatchState, MatchState>[]
        {
            s => { s.Ball.Pos.X = float.NaN; return s; }, s => { s.Ball.Vel.Y = float.PositiveInfinity; return s; }, s => { s.Phase = (Phase)9; return s; },
            s => { s.Server = 2; return s; }, s => { s.Winner = 2; return s; }, s => { s.Rally = float.NaN; return s; }, s => { s.Clock = float.NaN; return s; }, s => { s.Since = float.NaN; return s; }, s => { s.Since = -1; return s; }
        }) Check(!Wire.TryState(Wire.State(bad(SampleState()), 1), out _, out _), "unmoeglicher Stand angenommen");
        Check(!Wire.TryState(Wire.State(SampleState(), float.NaN), out _, out _), "ungueltige Zeit angenommen");
        Check(!Wire.TryContact(Wire.Contact(new Contact { Ball = new BallState { Pos = new Vec(float.NaN, 0) } }, 1), out _, out _), "ungueltige Beruehrung angenommen");
        // Random bytes must never throw.
        var r = new Random(5);
        for (int i = 0; i < 20000; i++)
        {
            var d = new byte[r.Next(130)]; r.NextBytes(d); if (d.Length > 1) { d[0] = (byte)r.Next(6); d[1] = Wire.Version; }
            Wire.ReadHeader(d, out _, out _); Wire.TrySetup(d, out _); Wire.TryState(d, out _, out _); Wire.TryContact(d, out _, out _);
        }
    }

    /// Host with one own blob on the left and one driven elsewhere on the right. The ball falls onto the remote one.
    static Match HostWithRemote(float ballY = 5f)
    {
        var m = Started(); m.Remote[1] = true;
        Drop(m, 4f, ballY); m.Blobs[1].Pos = new Vec(4f, 0);
        return m;
    }

    /// What the machine of the remote player would report now.
    static Contact Report(Match m, int blob = 1)
    {
        var ball = m.Ball; ball.Pos = m.Blobs[blob].Pos + new Vec(-0.5f, 2.2f);
        BallSim.Hit(m.P, ref ball, m.Blobs[blob]);
        return new Contact { Turn = (ushort)(m.Turn + 1), Blob = blob, Ball = ball };
    }

    static void RemoteOnlyReports()
    {
        var m = HostWithRemote(); int turn = m.Turn;
        for (int i = 0; i < 20; i++) m.Step(None(m));
        Check(m.Ball.Vel.Y < 0, "Ball prallt ohne Meldung ab"); Check(m.Turn == turn, "Zaehler steigt ohne Beruehrung");
        var held = m.Blobs[1].Pos = new Vec(5, 2); m.Step(new[] { Idle, Run(1, true) });
        Check(m.Blobs[1].Pos.Equals(held), "fremder Blob wird hier bewegt");
        var own = Started(); turn = own.Turn; Drop(own, -4f, 3f);
        StepUntil(own, () => own.Ball.Vel.Y > 0);
        Check(own.Turn == (ushort)(turn + 1) && own.LastBlob == 0, "eigene Beruehrung zaehlt den Zaehler nicht weiter");
    }

    static void HostAccepts()
    {
        var m = HostWithRemote(2.9f); var c = Report(m);
        Check(m.Accept(c, 0), "gueltige Beruehrung abgelehnt");
        Check(m.Ball.Equals(c.Ball) && m.Turn == c.Turn && m.LastBlob == 1, "Beruehrung nicht uebernommen");
        Check(m.Touches[1] == 1 && m.Events.Any(e => e.Type == MatchEventType.Touch && e.Blob == 1), "Beruehrung nicht gezaehlt");

        var late = HostWithRemote(2.9f); c = Report(late); var expected = c.Ball;
        for (int i = 0; i < 6; i++) { BallSim.Fly(late.P, ref expected); BallSim.Bounce(late.P, late.Field, ref expected); }
        Check(late.Accept(c, 6 * Dt), "Beruehrung mit Laufzeit abgelehnt");
        Near((late.Ball.Pos - expected.Pos).Length, 0, 1e-3f, "Laufzeit nicht aufgeholt");

        var serve = Started(1, 1, 1); serve.Remote[1] = true; serve.Blobs[1].Pos = new Vec(4, 1);
        Check(serve.Accept(Report(serve), 0) && serve.Phase == Phase.Rally, "Aufschlag durch Mitspieler");
    }

    static void HostRefuses()
    {
        void Refused(string what, Func<Contact, Contact> change, Action<Match> before = null)
        {
            var m = HostWithRemote(2.9f); var c = change(Report(m)); before?.Invoke(m); var ball = m.Ball; int turn = m.Turn;
            Check(!m.Accept(c, 0.03f) && m.Ball.Equals(ball) && m.Turn == turn, what);
        }
        Refused("schon ueberholt", c => { c.Turn--; return c; });
        Refused("aus der Zukunft", c => { c.Turn++; return c; });
        Refused("fuer einen eigenen Blob des Hosts", c => { c.Blob = 0; return c; }, m => m.Blobs[0].Pos = m.Blobs[1].Pos);
        Refused("Blob gibt es nicht", c => { c.Blob = 9; return c; });
        Refused("negativer Blob", c => { c.Blob = -1; return c; });
        Refused("Ball viel zu schnell", c => { c.Ball.Vel *= 1.5f; return c; });
        Refused("Ball woanders", c => c, m => m.Ball.Pos = new Vec(-6, 9));
        Refused("Blob woanders", c => c, m => m.Blobs[1].Pos = new Vec(8, 0) + new Vec(5, 0));
        Refused("Ballwechsel vorbei", c => c, m => m.Phase = Phase.Pause);
        Refused("Ball ausserhalb", c => { c.Ball.Pos = new Vec(8.5f, 2.9f); return c; }, m => { m.Blobs[1].Pos = new Vec(8, 0); m.Ball.Pos = new Vec(7.3f, 2.9f); });
    }

    static void ReportedTouchesCount()
    {
        var m = HostWithRemote(2.9f);
        m.Accept(Report(m), 0); Check(m.Accept(Report(m), 0), "Folgetreffer abgelehnt");
        Check(m.Touches[1] == 1, "Folgetreffer in der Sperre gezaehlt");
        for (int n = 2; n <= 4; n++)
        {
            for (int i = 0; i < 12; i++) { m.Step(None(m)); m.Ball = new BallState { Pos = new Vec(4, 2.9f) }; }
            m.Accept(Report(m), 0);
            if (n < 4) Check(m.Touches[1] == n && m.Phase == Phase.Rally, $"Beruehrung {n}");
        }
        Check(m.Phase == Phase.Pause && m.Score[0] == 1, "vierte Beruehrung ist kein Fehler");
    }

    static void GroundGrace()
    {
        int UntilPoint(float blobX, bool remote)
        {
            var m = HostWithRemote(1f); m.Remote[1] = remote; m.Blobs[1].Pos = new Vec(blobX, 0);
            StepUntil(m, () => m.Ball.Vel.Y > 0);
            int n = 0; while (m.Phase == Phase.Rally && n < 100) { m.Step(None(m)); n++; }
            Check(m.Score[0] == 1, "Punkt fehlt"); return n;
        }
        Check(UntilPoint(7.9f, true) == 0, "ohne nahen Mitspieler sofort Punkt"); Check(UntilPoint(7.9f, false) == 0, "eigener Blob braucht keine Frist");
        Near(UntilPoint(5f, true) * Dt, 0.2f, 1.5f * Dt, "Frist");

        var saved = HostWithRemote(1f); saved.Blobs[1].Pos = new Vec(4.5f, 0);
        StepUntil(saved, () => saved.Ball.Vel.Y > 0); saved.Step(None(saved));
        Check(saved.Accept(Report(saved), 0.05f), "Rettung in der Frist abgelehnt");
        for (int i = 0; i < 15; i++) saved.Step(None(saved));
        Check(saved.Phase == Phase.Rally && saved.Score[0] == 0, "Rettung zaehlt nicht");
    }

    static Match GuestMatch() { var g = new Match(new Params(), 1, 1) { Guest = true }; g.Remote[0] = true; return g; }

    static void GuestNeverJudges()
    {
        var g = GuestMatch(); g.Load(Started(1, 1, 1).Save(), 0);
        Drop(g, 2f, 2f); g.Blobs[1].Pos = new Vec(7.5f, 0);
        for (int i = 0; i < 100; i++) g.Step(None(g));
        Check(g.Score[0] == 0 && g.Phase == Phase.Rally, "Mitspieler hat selbst entschieden");
        var many = GuestMatch(); many.Load(Started(1, 1, 1).Save(), 0);
        for (int n = 0; n < 5; n++) { Drop(many, 4f, 2.7f); for (int i = 0; i < 15; i++) many.Step(None(many)); }
        Check(many.Contacts.Count == 5 && many.Touches[1] > 3 && many.Phase == Phase.Rally && many.Score[0] == 0, "Mitspieler pfeift die vierte Beruehrung selbst ab");
        g.Phase = Phase.Pause; for (int i = 0; i < 200; i++) g.Step(None(g));
        Check(g.Phase == Phase.Pause, "Mitspieler schlaegt selbst auf");
        Drop(g, 4f, 1f); g.Blobs[1].Pos = new Vec(7f, 0);
        for (int i = 0; i < 12; i++) g.Step(None(g));
        g.Blobs[1].Pos = new Vec(g.Ball.Pos.X, 0); g.Contacts.Clear(); g.Step(None(g));
        Check(g.Contacts.Count == 0, "Ball lag schon am Boden und wird trotzdem getroffen");
    }

    static void GuestLoads()
    {
        var host = Started(1, 1, 1); var g = GuestMatch();
        g.Load(host.Save(), 0);
        Check(g.Phase == Phase.Serve && g.Server == 1 && g.Ball.Equals(host.Ball) && g.Turn == host.Turn, "Aufschlag nicht uebernommen");
        Check(g.Events.Count == 1 && g.Events.Dequeue().Type == MatchEventType.Serve, "Aufschlag nicht gemeldet");
        var old = host.Save();
        Mistake(host, 0); g.Load(host.Save(), 0);
        Check(g.Score[1] == 1 && g.Phase == Phase.Pause && Math.Abs(g.TimeLeft - host.TimeLeft) < 1e-3f, "Punkt nicht uebernommen");
        Check(g.Events.Count == 1 && g.Events.Peek().Type == MatchEventType.Point && g.Events.Dequeue().Team == 1, "Punkt nicht gemeldet");
        g.Load(old, 0); Check(g.Score[1] == 1 && g.Phase == Phase.Pause, "alter Stand uebernommen");

        StepUntil(host, () => host.Phase == Phase.Serve); host.Blobs[0].Pos = new Vec(-7.5f, 0);
        host.Phase = Phase.Rally; host.Ball = new BallState { Pos = new Vec(3, 8), Vel = new Vec(5, 6) }; host.Turn++;
        g.Load(host.Save(), 5 * Dt); for (int i = 0; i < 5; i++) host.Step(None(host));
        Near((g.Ball.Pos - host.Ball.Pos).Length, 0, 1e-3f, "Laufzeit nicht aufgeholt");
        var before = g.Ball; g.Load(host.Save(), 0.4f * Dt);
        Check(g.Ball.Equals(before), "gleiche Bahn: Ball darf nicht zittern");
        g.Ball.Pos.X -= 2; g.Load(host.Save(), 0); Near((g.Ball.Pos - host.Ball.Pos).Length, 0, 1e-3f, "falsche Bahn nicht berichtigt");
        host.Phase = Phase.Over; host.Winner = 1; g.Events.Clear(); g.Load(host.Save(), 0);
        Check(g.Winner == 1 && g.Events.Any(e => e.Type == MatchEventType.Over && e.Team == 1), "Ende nicht gemeldet");
    }

    static void GuestPrediction()
    {
        Match host = null, g = null;
        void Setup()
        {
            host = Started(1, 1, 1); host.Remote[1] = true; Drop(host, 4.3f, 3.2f); host.Turn++;
            g = GuestMatch(); g.Load(host.Save(), 0); g.Contacts.Clear();
            for (int i = 0; i < 100 && g.Contacts.Count == 0; i++) g.Step(None(g));
        }
        Setup(); Check(g.Contacts.Count == 1, "keine Beruehrung gemeldet"); if (g.Contacts.Count == 0) return;
        var c = g.Contacts.Dequeue();
        Check(c.Blob == 1 && c.Ball.Equals(g.Ball) && c.Turn == g.Turn && c.Turn == (ushort)(host.Turn + 1), "Meldung passt nicht zum Ball");
        var mine = g.Ball; g.Load(host.Save(), 0); Check(g.Ball.Equals(mine), "Stand von vor der Beruehrung nimmt sie zurueck");
        Check(host.Accept(c, 0), "Host lehnt die Meldung ab"); g.Load(host.Save(), 0); Check(g.Ball.Equals(mine), "Bestaetigung veraendert die Bahn");

        Setup(); for (int i = 0; i < 40; i++) g.Step(None(g));       // the host never answers to the contact
        g.Load(host.Save(), 0); Check(g.Turn == host.Turn && g.Ball.Equals(host.Ball), "abgelehnte Beruehrung bleibt fuer immer");

        Setup(); host.Remote[1] = false; host.Turn++; host.LastBlob = 0; host.Ball.Pos = new Vec(-2, 6);     // somebody else was faster
        g.Load(host.Save(), 0); Check(g.Ball.Equals(host.Ball) && g.LastBlob == 0, "schnellerer Gegner nicht uebernommen");
        Setup(); host.Turn++; host.LastBlob = 0; host.Ball = g.Ball; host.Ball.Vel.X *= -1;                    // same place, but another direction
        g.Load(host.Save(), 0); Check(g.Ball.Equals(host.Ball) && g.LastBlob == 0, "schnellerer Gegner am selben Ort nicht uebernommen");
    }

    static void SmoothPicture()
    {
        var m = Started(); Drop(m, 2f, 9f); m.Blobs[1].Pos = new Vec(7, 0);
        var keys = new[] { Run(1), Idle }; m.Update(0.05f, keys);
        float ball = m.ShownBall.Y, blob = m.ShownBlob(0).X, worst = 0, least = 1;
        for (int i = 0; i < 60; i++)
        {
            m.Update(1 / 240f, keys); float now = m.ShownBlob(0).X;
            if (now < -1.2f) { worst = Math.Max(worst, now - blob); least = Math.Min(least, now - blob); }
            Check(m.ShownBall.Y < ball, "Ball steht zwischen zwei Bildern"); ball = m.ShownBall.Y; blob = now;
        }
        Near(worst, 6.75f / 240, 1e-3f, "schnellstes Bild"); Near(least, 6.75f / 240, 1e-3f, "langsamstes Bild");

        var g = GuestMatch(); var host = Started(1, 1, 1); g.Load(host.Save(), 0); var was = g.ShownBall;
        host.Phase = Phase.Rally; host.Turn++; host.Ball.Pos += new Vec(-1.5f, 1); g.Load(host.Save(), 0);
        Near((g.ShownBall - was).Length, 0, 0.05f, "Ball springt bei einer Berichtigung"); g.Phase = Phase.Rally;
        g.Update(0.09f, None(g)); g.Update(0.09f, None(g)); g.Update(0.09f, None(g)); Near((g.ShownBall - g.Ball.Pos).Length, 0, 0.6f, "Ball holt die Berichtigung nicht auf");
        host.Turn++; host.Phase = Phase.Serve; host.Ball = new BallState { Pos = g.Ball.Pos + new Vec(-2, 1) }; g.Load(host.Save(), 0);
        Near((g.ShownBall - g.Ball.Pos).Length, 0, 1e-3f, "zum neuen Aufschlag soll der Ball springen");
    }

    // ---- whole matches over a simulated line

    sealed class Line
    {
        readonly List<(float at, int order, Action run)> _wait = new List<(float, int, Action)>(); readonly Random _r; readonly float _delay, _jitter, _loss; float _lastReliable; int _n;
        /// Nothing comes through before this time. What must arrive comes afterwards, the rest is lost.
        public float CutUntil; public bool Muddle;
        public Line(int seed, float delay, float jitter, float loss) { _r = new Random(seed); _delay = delay; _jitter = jitter; _loss = loss; }
        public void Send(float now, bool reliable, Action run)
        {
            float at = now + _delay + _jitter * (float)_r.NextDouble(); if (now < CutUntil) { if (!reliable) return; at += CutUntil - now; }
            if (Muddle && !reliable) { at += 0.15f * (float)_r.NextDouble(); if (_r.Next(5) == 0) _wait.Add((at + 0.1f, _n++, run)); }
            if (reliable) { if (_r.NextDouble() < _loss) at += 2 * _delay; at = _lastReliable = Math.Max(at, _lastReliable); }
            else if (_r.NextDouble() < _loss) return;
            _wait.Add((at, _n++, run));
        }
        public void Deliver(float now)
        {
            foreach (var x in _wait.Where(x => x.at <= now).OrderBy(x => x.at).ThenBy(x => x.order).ToList()) { _wait.Remove(x); x.run(); }
        }
    }

    sealed class Count { public int Contacts, Refused, Apart, Samples, Shared, HitsHost, HitsGuests, Guests; public float Seconds; public string Error = ""; public readonly List<float> Jumps = new List<float>(); }

    static void OnlineMatches()
    {
        // Rounds do not depend on each other, so some run at the same time. The second line is a bad one: 160 to 240 ms there and back.
        // Two mates close together can both touch the ball within a few steps, then one report has to give way. That is most of what is refused.
        // All bots of a real round run at the host, and there the mates come along to the ball. The bots of the other machines stand for humans.
        Play(4, 0.03f, 0.03f, 0.05f, 5f, 1.5f); Play(2, 0.08f, 0.05f, 0.11f, 15f, 2.6f);
        Console.WriteLine("    Gedraenge, alle ruecken zum Ball mit:"); Play(4, 0.03f, 0.03f, 0.12f, 5f, 1.5f, true); Play(2, 0.08f, 0.05f, 0.2f, 15f, 2.6f, true);
    }

    static void Play(int seeds, float delay, float loss, float mostRefused, float mostApart, float widest, bool crowd = false)
    {
        var rounds = (from size in new[] { (1, 1, 2), (2, 2, 3), (2, 3, 4), (4, 4, 8) } from seed in Enumerable.Range(0, seeds) select (size, seed)).ToArray();
        var all = new Count[rounds.Length];
        Parallel.For(0, rounds.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = OnlineMatch(rounds[i].size.Item1, rounds[i].size.Item2, rounds[i].size.Item3, rounds[i].seed, delay, loss, null, crowd));
        foreach (var c in all) Check(c.Error == "", c.Error);
        int contacts = all.Sum(c => c.Contacts), refused = all.Sum(c => c.Refused), shared = all.Sum(c => c.Shared); float apart = 100f * all.Sum(c => c.Apart) / Math.Max(1, all.Sum(c => c.Samples));
        Console.WriteLine($"    Laufzeit {delay * 1000:0} ms, Verlust {loss * 100:0} %: {all.Length} Runden, {contacts} gemeldete Kontakte, {refused} abgelehnt, Ball in {apart:0.0} % der Bilder mehr als 1 Einheit auseinander, Spruenge {Spread(all.SelectMany(c => c.Jumps))}");
        float heard = 100f * all.Sum(c => c.HitsGuests) / all.Sum(c => c.HitsHost * c.Guests); Console.WriteLine($"        Schlaege bei Mitspielern: {heard:0} % von denen beim Host"); Check(heard > 90 && heard < 110, "Mitspieler hoeren andere Schlaege als der Host");
        Check(shared > 20 * seeds, "Mitspieler beruehren den Ball kaum");
        Check(refused < contacts * mostRefused, "zu viele Beruehrungen abgelehnt");
        Check(apart < mostApart, "Baelle laufen auseinander"); var jumps = all.SelectMany(c => c.Jumps).OrderBy(x => x).ToArray(); Check(jumps[jumps.Length / 2] < widest, $"Ball springt sichtbar: {jumps[jumps.Length / 2]:0.0} Einheiten");
    }

    /// Several machines in one match, connected by simulated lines. Machine 0 is the host, owner tells who drives which blob.
    sealed class Session
    {
        public readonly Match[] Games; public readonly BlobInput[][] Keys; public float Now; public Action<int, Contact, bool> Judged = (machine, contact, accepted) => { };
        public readonly Line[] _up, _down; public readonly int[] Owner; public readonly bool[] Gone; public readonly float[] Clock, Hang; readonly float[] _updated; float _next;
        public Match Host => Games[0];
        public Session(Params p, int left, int right, int machines, Func<int, int> owner, int seed, float delay, float loss)
        {
            _updated = new float[machines]; Owner = Enumerable.Range(0, left + right).Select(owner).ToArray(); Gone = new bool[machines]; Clock = new float[machines]; Hang = new float[machines]; Games = Enumerable.Range(0, machines).Select(i => new Match(p, left, right) { Guest = i > 0 }).ToArray(); Keys = Games.Select(g => new BlobInput[left + right]).ToArray();
            for (int i = 0; i < machines; i++) for (int b = 0; b < left + right; b++) Games[i].Remote[b] = owner(b) != i;
            _up = new Line[machines]; _down = new Line[machines];
            for (int i = 1; i < machines; i++) { _up[i] = new Line(seed * 100 + i, delay, delay / 2, loss); _down[i] = new Line(seed * 100 + 50 + i, delay, delay / 2, loss); }
        }
        public void Frame(float dt, Bots[] bots = null)
        {
            Now += dt; int machines = Games.Length;
            for (int i = 0; i < machines; i++)
            {
                if (Gone[i]) continue; Hang[i] += dt; if (Hang[i] < 0) continue;       // a machine that hangs makes up for it in one long frame
                float mine = Now + Clock[i], frame = Hang[i]; Hang[i] = 0;
                if (i > 0) { _up[i].Deliver(Now); _down[i].Deliver(Now); }
                Games[i].Update(frame, Keys[i], bots?[i]); _updated[i] = mine;
                while (Games[i].Contacts.Count > 0)
                {
                    int from = i; var c = Games[i].Contacts.Dequeue(); var data = Wire.Contact(c, mine - c.Ago);
                    _up[i].Send(Now, true, () => { if (Wire.TryContact(data, out var got, out float t)) Judged(from, got, Host.Accept(got, _updated[0] - t)); });
                }
                // The game itself transfers the places of the blobs.
                for (int b = 0; b < Keys[i].Length; b++) if (Owner[b] == i)
                {
                    var at = Games[i].Blobs[b]; int blob = b;
                    if (i > 0) _up[i].Send(Now, false, () => Host.Blobs[blob] = at);
                    for (int j = 1; j < machines; j++) if (j != i) { int k = j; _down[k].Send(Now + (i == 0 ? 0 : 0.035f), false, () => Games[k].Blobs[blob] = at); }
                }
            }
            if (Hang[0] != 0) return; bool news = Host.TakeNews();
            if (!news && Now < _next) return;
            _next = Now + 0.1f; var state = Wire.State(Host.Save(), Now - Host.Behind);
            for (int i = 1; i < machines; i++) if (!Gone[i]) { int k = i; _down[k].Send(Now, news, () => { if (Wire.TryState(state, out var got, out float t)) Games[k].Load(got, _updated[k] - t); }); }
        }
    }

    static Count OnlineMatch(int left, int right, int machines, int seed, float delay, float loss, Action<Session, Bots[]> trouble = null, bool crowd = false)
    {
        var n = new Count(); string name = $"{left} gegen {right}, Zahl {seed}: ";
        var s = new Session(new Params(), left, right, machines, b => b % machines, seed, delay, loss); var games = s.Games; var host = s.Host;
        s.Judged = (from, c, accepted) => { n.Contacts++; if (!accepted) n.Refused++; };
        var bots = games.Select((g, i) => new Bots(g, BotSkill.Normal, seed * 10 + i, b => b % machines == i) { Follow = i == 0 || crowd ? 0.5f : 0 }).ToArray(); host.Start(seed % 2);
        var seen = new int[machines];
        while (s.Now < 300 && !games.All(g => g.Phase == Phase.Over))
        {
            trouble?.Invoke(s, bots); s.Frame(1 / 60f, bots); if (trouble != null && Enumerable.Range(0, machines).All(i => s.Gone[i] || games[i].Phase == Phase.Over)) break;
            for (int i = 0; i < machines; i++) if (games[i].Corrections != seen[i]) { seen[i] = games[i].Corrections; n.Jumps.Add(games[i].LastCorrection); }
            if (host.Phase == Phase.Rally) for (int i = 1; i < machines; i++) if (!s.Gone[i]) { n.Samples++; if ((games[i].Ball.Pos - host.Ball.Pos).Length > 1f) n.Apart++; }
            while (host.Events.Count > 0) { var e = host.Events.Dequeue(); if (e.Type == MatchEventType.Touch && e.Blob % machines != 0) n.Shared++; }
        }
        n.Seconds = s.Now; n.HitsHost = host.Hits; n.HitsGuests = games.Skip(1).Sum(g => g.Hits); n.Guests = machines - 1;
        if (host.Phase != Phase.Over) n.Error = name + $"Host kommt nicht zum Ende ({host.Phase}, {host.Score[0]}:{host.Score[1]}, noch {host.TimeLeft:0} s)";
        foreach (var g in games.Where((g, i) => !s.Gone[i])) if (g.Phase != Phase.Over || g.Winner != host.Winner || g.Score[0] != host.Score[0] || g.Score[1] != host.Score[1]) n.Error += name + "Rechner sind sich uneinig ";
        return n;
    }
}

static partial class Tests
{
    /// Host drives the left blob, a guest the right one. Both stand at the net, the ball comes down between them.
    static Match AtNet(Vec ball, Vec vel)
    {
        var m = Started(); m.Remote[1] = true; m.Phase = Phase.Rally; m.Ball = new BallState { Pos = ball, Vel = vel };
        m.Blobs[0].Pos = new Vec(-1.5f, 3); m.Blobs[1].Pos = new Vec(1.5f, 3); return m;
    }

    static void EarlierTouchWins()
    {
        // The host's blob has touched the ball, then the message comes in that the guest was there before.
        (Match m, Contact c) Contested()
        {
            var m = AtNet(new Vec(-0.9f, 5.6f), new Vec(-3, -9)); var c = Report(m); c.Ball.Pos = new Vec(0.2f, 5.9f);
            StepUntil(m, () => m.LastBlob == 0); m.TakeNews(); return (m, c);
        }
        var (a, first) = Contested(); Check(first.Turn == a.Turn, "Aufbau"); Check(!a.TakeNews(), "Neuigkeit ohne Anlass");
        Check(a.Accept(first, 0.1f), "fruehere Beruehrung abgelehnt"); Check(a.Touches[0] == 0 || a.LastBlob == 0, "zurueckgenommene Beruehrung zaehlt weiter"); Check(a.TakeNews(), "Rechner erfahren nichts davon");
        var (b, late) = Contested(); for (int i = 0; i < 5; i++) b.Step(None(b)); var ball = b.Ball; Check(!b.Accept(late, 0.01f) && b.Ball.Equals(ball), "spaetere Beruehrung verdraengt die fruehere");
        var (d, over) = Contested(); Mistake(d, 0); int score = d.Score[1]; Check(!d.Accept(over, 0.1f) && d.Score[1] == score && d.Phase == Phase.Pause, "gepfiffener Punkt wieder offen");
        var (e, own) = Contested(); own.Blob = 0; Check(!e.Accept(own, 0.1f), "Meldung fuer den Blob des Hosts angenommen");
    }

    static void TakenBackKeepsLock()
    {
        // The guest touches twice in quick succession, that is one touch. In between the host's blob seemed to be faster.
        // If it touches only once, that one has to count.
        foreach (bool twice in new[] { true, false })
        {
        var m = AtNet(new Vec(1.2f, 5.6f), new Vec(0, -5)); m.Blobs[0].Pos = new Vec(-9, 0); m.Blobs[1].Pos = new Vec(1.5f, 3);
        Contact By1() { var ball = new BallState { Pos = new Vec(1.2f, 5.6f), Vel = new Vec(-1, 10) }; return new Contact { Turn = (ushort)(m.Turn + 1), Blob = 1, Ball = ball }; }
        if (twice) Check(m.Accept(By1(), 0) && m.Touches[1] == 1, "Aufbau"); for (int i = 0; i < 3; i++) m.Step(None(m)); var again = By1(); again.Ball.Vel = new Vec(-3, 9);
        m.Ball = new BallState { Pos = new Vec(-1f, 5.4f), Vel = new Vec(-1, -9) }; m.Blobs[0].Pos = new Vec(-1.2f, 2.6f); StepUntil(m, () => m.LastBlob == 0); Check(m.Touches[0] == 1 && m.Turn == again.Turn, "Aufbau 2");
        m.Blobs[0].Pos = new Vec(-9, 0); for (int i = 0; i < 2; i++) m.Step(None(m)); Check(m.Accept(again, 5 * Dt), "fruehere Beruehrung abgelehnt"); Check(m.Touches[1] == 1 && m.Touches[0] == 0, $"zaehlt {m.Touches[0]} und {m.Touches[1]} statt 0 und 1");
        }
    }

    static void ReplaysOwnBlobs()
    {
        // The guest blocks the ball right onto the host's blob. The message is late, meanwhile the ball would have passed through it.
        var m = AtNet(new Vec(0.6f, 7f), new Vec(0, -3)); m.Blobs[0].Pos = new Vec(-2.2f, 0); for (int i = 0; i < 8; i++) { m.Blobs[1].Pos = new Vec(1.6f, 3); m.Step(None(m)); }
        var c = new Contact { Turn = (ushort)(m.Turn + 1), Blob = 1, Ball = new BallState { Pos = new Vec(-1.5f, 2.9f), Vel = new Vec(-3, -14) } }; m.Ball.Pos = new Vec(-1.2f, 3);
        Check(m.Accept(c, 8 * Dt), "Block abgelehnt"); Check(m.LastBlob == 0 && m.Touches[0] == 1 && m.Ball.Vel.Y > 0, $"{m.LastBlob} {m.Touches[0]} {m.Ball.Vel} {m.Ball.Pos}: Ball fliegt durch den Blob des Hosts");

        // The same for a guest: its contact happened a moment ago and says so.
        var g = new Match(new Params(), 1, 1) { Guest = true }; g.Remote[0] = true; var host = Started(); g.Load(host.Save(), 0); g.Blobs[1].Pos = new Vec(2.2f, 0); for (int i = 0; i < 8; i++) g.Step(None(g));
        host.Phase = Phase.Rally; host.Turn++; host.LastBlob = 0; host.Ball = new BallState { Pos = new Vec(1.5f, 2.9f), Vel = new Vec(3, -14) }; g.Load(host.Save(), 8 * Dt);
        Check(g.Contacts.Count == 1 && g.LastBlob == 1, "Gast laesst den Ball durch seinen Blob"); if (g.Contacts.Count == 0) return; var own = g.Contacts.Dequeue(); Check(own.Ago > 2 * Dt && own.Ago < 8 * Dt && own.Turn == g.Turn, $"Zeitpunkt fehlt: {own.Ago}");
    }

    static void OverruledIsForgotten()
    {
        // The host was first. After that the guest touches the ball again under the same number as before, an older state must not undo that.
        var host = Started(); var g = GuestMatch(); g.Load(host.Save(), 0); Drop(g, 4f, 2.8f); StepUntil(g, () => g.LastBlob == 1); g.Step(None(g)); g.Step(None(g)); ushort mine = g.Turn; g.Contacts.Clear();
        host.Phase = Phase.Rally; host.Turn = (ushort)(mine - 1); host.LastBlob = 0; host.Ball = new BallState { Pos = new Vec(4, 3.2f), Vel = new Vec(0, -9) }; for (int i = 0; i < 3; i++) host.Turn++; host.Turn = mine;
        g.Load(host.Save(), 0); Check(g.LastBlob == 0, "Host nicht uebernommen"); var state = host.Save(); StepUntil(g, () => g.LastBlob == 1); Check(g.Turn == (ushort)(mine + 1), "Aufbau"); g.Load(state, 2 * Dt); state.Seq++; g.Load(state, 2 * Dt);
        Check(g.LastBlob == 1, "alter Stand nimmt die neue Beruehrung zurueck");
    }

    static void RemoteTouchShownAtOnce()
    {
        // The ball falls onto a blob of another machine. Its report is on the way, the picture already shows the ball bouncing off.
        var real = new BallState(); Match Fall() { var m = HostWithRemote(4f); m.Blobs[1].Pos = new Vec(3.8f, 0); for (int i = 0; i < 200 && m.Hits == 0; i++) { m.Step(None(m)); real = m.Ball; } BallSim.Hit(m.P, ref real, m.Blobs[1]); for (int i = 0; i < 5; i++) m.Update(Dt, None(m)); return m; }
        var a = Fall(); Check(a.ShownBall.Y > a.Ball.Pos.Y + 1, "Bild laesst den Ball durch den fremden Blob fallen"); Check(a.Ball.Vel.Y < 0 && a.LastBlob == -1 && a.Touches[1] == 0, "Vorschau veraendert das Spiel"); Check(a.Hits == 1 && a.HitBlob == 1, "kein Schlag zu hoeren");
        real = new BallState(); a = Fall(); var shown = a.ShownBall;
        Check(a.Accept(new Contact { Turn = (ushort)(a.Turn + 1), Blob = 1, Ball = real }, 5 * Dt), "Meldung abgelehnt"); Check(a.Hits == 1, "bestaetigte Beruehrung ein zweites Mal zu hoeren"); Near((a.ShownBall - shown).Length, 0, 0.05f, "Ball springt bei der Bestaetigung"); Check(a.LastCorrection < 1, $"Vorschau war weit daneben: {a.LastCorrection}");

        for (int i = 0; i < 8; i++) { a.Blobs[1].Pos = a.Ball.Pos - new Vec(0, 1.5f); a.Update(Dt, None(a)); } Check(a.Hits == 1, "Blob folgt dem Ball und trifft ihn im Bild staendig neu");
        var b = Fall(); b.Blobs[1].Pos = new Vec(7.9f, 0); b.Ball = new BallState { Pos = new Vec(2, 9) }; for (int i = 0; i < 60; i++) b.Update(Dt, None(b));        // nobody confirms
        Near((b.ShownBall - b.Ball.Pos).Length, 0, 0.3f, "Bild kehrt nicht zum wahren Ball zurueck");
        var c = Started(); Drop(c, 4f, 2.6f); c.Blobs[1].Pos = new Vec(3.8f, 0); StepUntil(c, () => c.LastBlob == 1); c.Update(Dt, None(c)); Near((c.ShownBall - c.Ball.Pos).Length, 0, 0.3f, "eigene Beruehrung braucht keine Vorschau"); Check(c.Hits == 1 && c.HitBlob == 1, "eigene Beruehrung");
    }

    static void Troubles()
    {
        // What goes wrong in real rounds. Nobody may get stuck, and in the end all agree.
        var kinds = new (string what, float mostApart, Action<Session, Bots[]> trouble)[]
        {
            ("Uhren 40 ms falsch", 25, (s, b) => { for (int i = 1; i < s.Clock.Length; i++) s.Clock[i] = i % 2 == 0 ? 0.04f : -0.04f; }),
            ("Leitung 2 s weg", 20, (s, b) => { if (At(s, 10)) { s._up[1].CutUntil = s._down[1].CutUntil = s.Now + 2; } }),
            ("nur Hinweg weg", 20, (s, b) => { if (At(s, 10)) s._up[1].CutUntil = s.Now + 1; }),
            ("Mitspieler haengt 0,8 s", 20, (s, b) => { if (At(s, 7)) s.Hang[1] = -0.8f; }),
            ("Host haengt 0,8 s", 20, (s, b) => { if (At(s, 7)) s.Hang[0] = -0.8f; }),
            ("vertauscht und doppelt", 25, (s, b) => { foreach (var l in s._up.Concat(s._down)) if (l != null) l.Muddle = true; }),
            ("Aussteiger, Bot des Hosts springt ein", 20, (s, b) => { int last = s.Games.Length - 1; if (s.Now > 20 && !s.Gone[last]) { s.Gone[last] = true; for (int i = 0; i < s.Owner.Length; i++) if (s.Owner[i] == last) s.Owner[i] = -1; }
                if (s.Now > 21 && s.Owner.Contains(-1)) { for (int i = 0; i < s.Owner.Length; i++) if (s.Owner[i] == -1) { s.Owner[i] = 0; s.Host.Remote[i] = false; } b[0] = new Bots(s.Host, BotSkill.Normal, 5, i => s.Owner[i] == 0); } }),
            ("Aussteiger, niemand springt ein", 20, (s, b) => { int last = s.Games.Length - 1; if (s.Now > 20) { s.Gone[last] = true; for (int i = 0; i < s.Owner.Length; i++) if (s.Owner[i] == last || s.Owner[i] == -1) { s.Owner[i] = -1; foreach (var g in s.Games) { g.Remote[i] = true; g.Blobs[i].Pos = new Vec(0, -50); g.Blobs[i].Vel = new Vec(); } } } })
        };
        var rounds = (from kind in kinds from size in new[] { (2, 2, 3), (1, 1, 3) } from seed in new[] { 0, 1 } select (kind, size, seed)).ToArray(); var all = new Count[rounds.Length];
        Parallel.For(0, rounds.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { var r = rounds[i]; int machines = r.size.Item1 == 1 ? 2 : r.size.Item3; all[i] = OnlineMatch(r.size.Item1, r.size.Item2, machines, r.seed, 0.05f, 0.03f, r.kind.trouble); });
        foreach (var kind in kinds)
        {
            var mine = all.Where((c, i) => rounds[i].kind.what == kind.what).ToArray(); float apart = 100f * mine.Sum(c => c.Apart) / Math.Max(1, mine.Sum(c => c.Samples));
            Console.WriteLine($"    {kind.what}: {mine.Sum(c => c.Refused)} von {mine.Sum(c => c.Contacts)} abgelehnt, {apart:0.0} % auseinander, Spruenge {Spread(mine.SelectMany(c => c.Jumps))}");
            foreach (var c in mine) Check(c.Error == "", kind.what + ": " + c.Error); Check(apart < kind.mostApart, kind.what + ": Baelle laufen auseinander");
        }
    }

    /// True once every so many seconds.
    static bool At(Session s, float every) => s.Now > 5 && (int)(s.Now / every) != (int)((s.Now - 1 / 60f) / every);

    static void RenumberedTouch()
    {
        var g = GuestMatch(); var host = Started(1, 1, 1); g.Load(host.Save(), 0); Drop(g, 4f, 2.8f); StepUntil(g, () => g.LastBlob == 1); int hits = g.Hits; var ball = g.Ball;
        host.Phase = Phase.Rally; host.Ball = g.Ball; host.LastBlob = 1; host.Turn = (ushort)(g.Turn + 1); g.Load(host.Save(), 0);
        Check(hits > 0 && g.Hits == hits && g.Ball.Equals(ball) && g.Turn == host.Turn, "nur neu gezaehlt, aber wie eine zweite Beruehrung behandelt");
        host.Turn++; host.Ball.Vel.X += 9; g.Load(host.Save(), 0); Check(g.Hits == hits + 1, "neue Beruehrung nicht bemerkt");
    }

    static void FairBlocks()
    {
        foreach (bool hostPlays in new[] { true, false })
        {
            var all = new Duel[40000]; Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = NetDuel(i, 0.08f, 0.05f, hostPlays)); var close = all.Where(x => x.Block && x.OnlineFirst >= 0).ToArray();
            // Within two or three steps it is chance who was first, in the original as well. What counts: a clear lead wins, and no side gets more balls than without a line.
            var clear = close.Where(x => x.Lead > 0.04f).ToArray(); float left = Lost(clear, 0), right = Lost(clear, 1), agree = 100f * close.Count(x => x.Agree) / close.Length, shift = 100f * (close.Count(x => x.OnlineSide > 0) - close.Count(x => x.Side > 0)) / close.Length;
            Console.WriteLine($"    {(hostPlays ? "Host gegen Gast" : "Gast gegen Gast")}: {close.Length} Blocks, bei klarem Vorsprung ({clear.Length}) verliert der Fruehere links {left:0} %, rechts {right:0} %, Ball {shift:+0;-0;0} Punkte oefter beim rechten, einig {agree:0} %");
            Check(close.Length > 400, "zu wenige Blocks"); Check(left < 5 && right < 5, "der Fruehere verliert"); Check(Math.Abs(shift) < 8, "eine Seite im Vorteil"); Check(agree > 80, "Rechner sehen nach 1,2 s verschiedene Baelle");
        }
    }
}
