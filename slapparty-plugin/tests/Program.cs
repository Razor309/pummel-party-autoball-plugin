using System;
using System.Collections.Generic;
using System.Linq;
using SlapParty.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static class Tests
{
    static readonly Character Ittle = Character.IttleDew;
    static readonly Stage Stage = Stage.Default;
    static int _failed;
    static void Check(bool ok, string what) { if (!ok) { System.Threading.Interlocked.Increment(ref _failed); Console.WriteLine("    FEHLER: " + what); } }
    static void Near(float got, float want, float tol, string what) => Check(Math.Abs(got - want) <= tol, $"{what}: {got:0.00}, erwartet {want:0.00} +- {tol:0.00}");
    static Input In(Btn held = 0, float x = 0, float y = 0, Btn pressed = 0) => new Input { Stick = new Vec(x, y), Held = held | pressed, Pressed = pressed };

    static int Main()
    {
        foreach (var t in new Action[] { Movement, Attacks, Charging, Launches, ShieldAlone, Dodges, LedgeAndPlatforms, Messages, HitAndBlock, LateShield, GrabAndThrow, GrabBeatsShield, HitFreesHeld, OutAndSpawn, KeyScripts, Postures, JoinedLate, BotFight, Cheating, Camera, LongNetworkFight })
        {
            int before = _failed;
            try { t(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME " + e); }
            Console.WriteLine((_failed == before ? "ok      " : "FEHLER  ") + t.Method.Name);
        }
        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static Fighter New(float x = 0, float y = 0) { var f = Sim.Spawn(new Vec(x, y), 1, false); f.Grounded = y == 0; return f; }
    static void Run(ref Fighter f, int n, Input i) { for (int k = 0; k < n; k++) { Sim.Step(ref f, Ittle, Stage, i); i.Pressed = 0; } }

    // ---- single fighter against the measured values

    static void Movement()
    {
        var f = New(-7);
        Run(ref f, 20, In(x: 1)); float x = f.Pos.X; Run(ref f, 30, In(x: 1));
        Near((f.Pos.X - x) / 0.5f / Rules.KH, 5f, 0.1f, "Lauftempo in KH/s");
        f = New(3); float top = 0;                                 // beside the platforms
        Run(ref f, 1, In(pressed: Btn.Jump));
        for (int i = 0; i < 90; i++) { Run(ref f, 1, In()); top = Math.Max(top, f.Pos.Y); }
        Near(top / Rules.KH, 1.6f, 0.08f, "Sprunghoehe in KH"); Check(f.Grounded, "landet nach dem Sprung");
        f = New(2.6f); top = 0; Run(ref f, 1, In(pressed: Btn.Jump));
        for (int i = 0; i < 120; i++) { Run(ref f, 1, i == 27 ? In(pressed: Btn.Jump) : In()); top = Math.Max(top, f.Pos.Y); }
        Near(top / Rules.KH, 3f, 0.15f, "Doppelsprung in KH");
        f = New(2.6f, 6); f.Jumps = 2; float y = f.Pos.Y; Run(ref f, 1, In(pressed: Btn.Jump)); Check(f.Pos.Y < y, "kein dritter Sprung");
    }

    static void Attacks()
    {
        foreach (MoveId id in Enum.GetValues(typeof(MoveId)))
        {
            if (id == MoveId.None || id == MoveId.Count) continue;
            var m = Ittle[id]; Check(m != null, id + " fehlt"); if (m == null) continue;
            foreach (var h in m.Hits) Check(h.From <= h.To && h.To <= m.Total && h.X0 < h.X1 && h.Y0 < h.Y1, id + ": Trefferfenster unsinnig");
        }
        var cases = new (Input, bool, MoveId)[] { (In(pressed: Btn.Light), true, MoveId.Jab1), (In(pressed: Btn.Light, x: 1), true, MoveId.SideLight), (In(pressed: Btn.Light, y: 1), true, MoveId.UpLight), (In(pressed: Btn.Light, y: -1), true, MoveId.DownLight),
            (In(pressed: Btn.Light), false, MoveId.NAir), (In(pressed: Btn.Light, x: 1), false, MoveId.FAir), (In(pressed: Btn.Light, x: -1), false, MoveId.BAir), (In(pressed: Btn.Light, y: 1), false, MoveId.UAir), (In(pressed: Btn.Light, y: -1), false, MoveId.DAir),
            (In(pressed: Btn.Strong), true, MoveId.SideStrong), (In(pressed: Btn.Strong, y: 1), true, MoveId.UpStrong), (In(pressed: Btn.Strong, y: -1), true, MoveId.DownStrong), (In(pressed: Btn.Strong), false, MoveId.AirStrong), (In(pressed: Btn.Special, y: 1), true, MoveId.Teleport), (In(pressed: Btn.Special, y: -1), true, MoveId.Stomp) };
        foreach (var (i, ground, want) in cases) { var f = New(0, ground ? 0 : 6); Run(ref f, 1, i); Check(f.Move == want, $"{want} erwartet, {f.Move} kam"); }

        var j = New(); var seen = new List<MoveId>();                // three presses give the whole combination
        for (int n = 0; n < 60; n++) { Run(ref j, 1, n % 10 == 0 ? In(pressed: Btn.Light) : In()); if (j.Move != MoveId.None && !seen.Contains(j.Move)) seen.Add(j.Move); }
        Check(seen.Take(3).SequenceEqual(new[] { MoveId.Jab1, MoveId.Jab2, MoveId.Jab3 }), "Kombo: " + string.Join(",", seen));
    }

    static void Charging()
    {
        Near(10 * Rules.ChargeFactor(Rules.ChargeMax), 12, 0.01f, "Starker Schlag voll aufgeladen");
        var f = New(); Run(ref f, 40, In(held: Btn.Strong, pressed: Btn.Strong)); Check(f.State == St.Charge, "laedt nicht auf");
        Run(ref f, 1, In()); Check(f.State == St.Attack && f.ChargeFrames > 25, "schlaegt beim Loslassen nicht zu");
        f = New(); Run(ref f, 20, In(pressed: Btn.Strong)); f = New(); Run(ref f, 1, In(pressed: Btn.Strong)); Run(ref f, 40, In()); Check(f.State == St.Free && f.ChargeFrames == 0, "Antippen laedt auf");
    }

    static void Launches()
    {
        // measured: side light at 8 percent 1.6 KH, up strong around 28 KH/s at 155 percent
        var h = Ittle[MoveId.SideLight].Hits[0];
        var v = Rules.Launch(h, 8, 1, 1, 1, out float speed); Check(speed > 9 && speed < 12, "Seitschlag bei 8 %: " + speed);
        Rules.Launch(Ittle[MoveId.SideStrong].Hits[0], 155, 1.2f, 1, 1, out speed); Near(speed, 30, 5, "Starker Schlag bei 155 % in KH/s");
        Rules.Launch(Ittle[MoveId.UpStrong].Hits[0], 155, 1, 1, 1, out speed); Near(speed, 28, 4, "Starker Schlag nach oben bei 155 %");
        // when does a strong hit from the middle end the round?
        int Kills(MoveId m) { for (int p = 0; p < 400; p += 5) { var f = New(); var l = Rules.Launch(Ittle[m].Hits[0], p, 1, 1, 1, out float s); Sim.TakeHit(ref f, l, Rules.StunFrames(s), 0, p, new Vec()); for (int i = 0; i < 200; i++) { Run(ref f, 1, In()); if (Stage.Outside(f.Pos)) return p; if (f.Grounded || f.State == St.Free) break; } } return 999; }
        int side = Kills(MoveId.SideStrong), up = Kills(MoveId.UpStrong), light = Kills(MoveId.SideLight);
        Console.WriteLine($"    Aus der Mitte ohne Gegenwehr raus ab: starker Seitschlag {side} %, starker Schlag nach oben {up} %, leichter Seitschlag {light} %");
        Check(side >= 90 && side <= 170 && up >= 90 && up <= 170 && light > side, "Prozentzahlen fuer das Rausfliegen passen nicht zum Vorbild (100 bis 155)");
    }

    static void ShieldAlone()
    {
        var f = New(); int n = 0; Run(ref f, 1, In(held: Btn.Shield)); Check(f.State == St.Shield, "Schild geht nicht hoch");
        while (f.State == St.Shield && n < 999) { Run(ref f, 1, In(held: Btn.Shield)); n++; }
        Near(n / 60f, 4, 0.1f, "Schild haelt in Sekunden"); Check(f.State == St.Broken, "Schild bricht nicht");
        n = 0; while (f.State == St.Broken && n < 999) { Run(ref f, 1, In()); n++; } Near(n / 60f, 1.5f, 0.2f, "Hochfliegen und Liegen");
        n = 0; while (f.State == St.Dizzy && n < 999) { Run(ref f, 1, In()); n++; } Near(n / 60f, 2.2f, 0.1f, "Benommen");
        f = New(); Run(ref f, 120, In(held: Btn.Shield)); float low = f.Shield; Run(ref f, 60, In()); Check(f.State == St.Free && f.Shield > low + 10, "Schild erholt sich nicht");
        f = New(); Run(ref f, 10, In(held: Btn.Shield)); Run(ref f, 1, In(held: Btn.Shield, pressed: Btn.Light)); Check(f.State == St.Grab, "Schild + Schlag greift nicht");
    }

    static void Dodges()
    {
        var f = New(-3); Run(ref f, 5, In(held: Btn.Shield)); Run(ref f, 1, In(held: Btn.Shield, x: 1)); Check(f.State == St.Roll, "keine Rolle");
        int safe = 0; float x = f.Pos.X; for (int i = 0; i < 30; i++) { Run(ref f, 1, In()); if (f.Untouchable) safe++; }
        Check(safe >= 15 && safe <= 20 && f.Pos.X > x + 3, $"Rolle: {safe} Bilder sicher, {f.Pos.X - x:0.0} weit");
        f = New(); Run(ref f, 5, In(held: Btn.Shield)); Run(ref f, 1, In(held: Btn.Shield, y: -1)); Check(f.State == St.Spot, "kein Ausweichen auf der Stelle");
        f = New(7.5f); Run(ref f, 5, In(held: Btn.Shield)); Run(ref f, 40, In(held: Btn.Shield, x: 1)); Check(f.Grounded && f.Pos.X <= 8, "rollt von der Buehne");
        f = New(0, 7); Run(ref f, 1, In(pressed: Btn.Shield, x: 1)); Check(f.State == St.AirDodge && f.Vel.X > 5, "kein Ausweichen in der Luft");
        Run(ref f, 40, In()); Check(f.State == St.Helpless || f.Grounded, "nach dem Ausweichen in der Luft nicht hilflos");
    }

    static void LedgeAndPlatforms()
    {
        var f = New(-5, 4); Run(ref f, 60, In()); Near(f.Pos.Y, 2, 0.01f, "steht auf der Plattform");
        Run(ref f, 3, In(y: -1)); Run(ref f, 60, In()); Near(f.Pos.Y, 0, 0.01f, "faellt nach unten durch die Plattform");
        f = New(-5); Run(ref f, 1, In(pressed: Btn.Jump)); Run(ref f, 80, In()); Near(f.Pos.Y, 2, 0.01f, "springt von unten auf die Plattform");
        f = New(7.5f); Run(ref f, 60, In(x: 1)); Check(!f.Grounded && f.Pos.Y < 0, "laeuft nicht ueber die Kante hinaus");
        f = New(9.5f, -1.5f); f.Jumps = 1; Run(ref f, 15, In(x: -1)); Check(f.Pos.X > 8, "faellt durch die Seitenwand");
        f = New(10f, -2f); f.Jumps = 2; Run(ref f, 1, In(pressed: Btn.Special, x: -0.6f, y: 0.8f)); Run(ref f, 60, In(x: -1)); Check(f.Grounded && f.Pos.Y >= 0, $"Teleport zurueck auf die Buehne scheitert: {f.Pos}");
    }

    // ---- messages

    static void Messages()
    {
        var f = New(3, 2); f.Go(St.Shield); f.Shield = 40; f.Facing = -1; f.Vel = new Vec(1, 2);
        var list = new List<FighterState> { new FighterState { Id = 7, Life = 3, Seq = 900, Safe = true, F = f } };
        var d = Wire.States(list); var got = new List<FighterState>();
        Check(Wire.TryStates(d, got) && got.Count == 1 && got[0].Id == 7 && got[0].Life == 3 && got[0].Seq == 900 && got[0].Safe && got[0].F.State == St.Shield && got[0].F.Facing == -1 && got[0].F.Shield == 40 && got[0].F.Pos.X == 3, "Zustand kommt falsch an");
        for (int i = 0; i < 7; i++) list.Add(list[0]); Check(Wire.States(list).Length < 260, "Paket fuer 8 Spieler zu gross: " + Wire.States(list).Length);
        var c = new Claim { Kind = ClaimKind.Grab, By = 1, Victim = 2, Facing = 1, Pos = new Vec(1, 1) };
        var r = new Result { Kind = ResultKind.Hit, By = 1, Victim = 2, Launch = new Vec(5, 6), Percent = 20 };
        Check(Wire.TryClaim(Wire.Claim(c), out var c2) && c2.Victim == 2 && c2.Pos.X == 1, "Meldung kommt falsch an"); Check(Wire.TryResult(Wire.Result(r), out var r2) && r2.Launch.Y == 6 && r2.Percent == 20, "Entscheidung kommt falsch an");
        var rnd = new Random(1); var w = new World(true); w.Add(1, false, new Vec(), 1);
        foreach (var good in new[] { d, Wire.Claim(c), Wire.Result(r) })
            for (int n = 0; n < 20000; n++) { var bad = good.Take(rnd.Next(good.Length + 1)).ToArray(); if (n % 2 == 0) bad = (byte[])good.Clone(); for (int k = 0; k < 3 && bad.Length > 2; k++) bad[rnd.Next(bad.Length)] = (byte)rnd.Next(256); w.Receive(bad, s => true); }
        w.Receive(null, s => true); w.Receive(new byte[0], s => true);
        Check(w[1].F.Pos.IsFinite, "kaputte Nachricht hat etwas beschaedigt");
    }

    // ---- several machines with a simulated network

    sealed class Net
    {
        public readonly List<World> W = new List<World>(); readonly Random _r; readonly int _delay; readonly double _loss; int _t;
        readonly List<(int at, int from, int to, byte[] d, bool rel)> _q = new List<(int, int, int, byte[], bool)>(); readonly Dictionary<(int, int), int> _last = new Dictionary<(int, int), int>();
        public long Bytes; public readonly Dictionary<int, Func<int, Input>> Play = new Dictionary<int, Func<int, Input>>(); public readonly List<(int at, int world, Happened h)> Log = new List<(int, int, Happened)>();
        /// oneWay in milliseconds
        public Net(int machines, int oneWay, double loss, int seed, params float[] xs)
        {
            _r = new Random(seed); _delay = (int)Math.Round(oneWay * 0.06); _loss = loss;
            for (int m = 0; m < machines; m++)
            {
                int me = m; var w = new World(m == 0); W.Add(w);
                for (int i = 0; i < xs.Length; i++) w.Add((short)i, i % machines == m, new Vec(xs[i], 0), xs[i] < 0 ? 1 : -1);
                w.Send = (d, rel) => { for (int to = 0; to < machines; to++) if (to != me && (me == 0 || to == 0)) Post(me, to, d, rel); };
            }
        }
        void Post(int a, int b, byte[] d, bool rel)
        {
            Bytes += d.Length; int at = _t + _delay + _r.Next(2);
            if (rel) { while (_r.NextDouble() < _loss) at += 2 * _delay + 4; at = Math.Max(at, _last.TryGetValue((a, b), out int l) ? l : 0); _last[(a, b)] = at; } else if (_r.NextDouble() < _loss) return;
            _q.Add((at, a, b, d, rel));
        }
        public void Run(int frames)
        {
            while (frames-- > 0)
            {
                _t++;
                foreach (var p in _q.Where(p => p.at <= _t).ToList()) W[p.to].Receive(p.d, s => p.from == 0 || s.Id % W.Count == p.from);
                _q.RemoveAll(p => p.at <= _t);
                for (int m = 0; m < W.Count; m++) { W[m].Step(s => Play.TryGetValue(s.Id, out var f) ? f(_t) : new Input()); while (W[m].Events.Count > 0) Log.Add((_t, m, W[m].Events.Dequeue())); }
            }
        }
        public int T => _t;
        public int Count(ResultKind k, int world) => Log.Count(x => x.world == world && x.h.Kind == k);
    }
    static Func<int, Input> At(int t, Input i) => now => now == t ? i : new Input { Held = now > t ? i.Held & ~i.Pressed : 0 };
    static readonly (int ms, double loss, string name)[] Nets = { (0, 0, "ohne Netz"), (40, 0.05, "40 ms je Weg, 5 % Verlust"), (80, 0.05, "80 ms je Weg, 5 % Verlust") };

    static void HitAndBlock()
    {
        foreach (var (ms, loss, name) in Nets) for (int who = 0; who < 2; who++)
        {
            var n = new Net(2, ms, loss, 5, -0.5f, 0.5f); n.Play[who] = At(30, In(pressed: Btn.Light, x: who == 0 ? 1 : -1)); n.Run(25); float x0 = n.W[1 - who][1 - who].F.Pos.X; n.Run(65);
            foreach (var w in n.W) { Near(w[1 - who].F.Percent, 8, 0.01f, $"{name}, Spieler {who} schlaegt: Prozent"); Check(w[1 - who].F.Pos.X * (who == 0 ? 1 : -1) > x0 * (who == 0 ? 1 : -1) + 1, $"{name}: fliegt nicht weg"); }
            n = new Net(2, ms, loss, 6, -0.5f, 0.5f); n.Play[who] = At(40, In(pressed: Btn.Light, x: who == 0 ? 1 : -1)); n.Play[1 - who] = t => In(held: Btn.Shield); n.Run(80);
            foreach (var w in n.W) Near(w[1 - who].F.Percent, 0, 0, $"{name}, Spieler {who} schlaegt in den Schild: Prozent");
            Check(n.Count(ResultKind.Block, 0) == 1 && n.Count(ResultKind.Block, 1) == 1, $"{name}: Block nicht auf beiden Seiten"); Check(n.W[1 - who][1 - who].F.Shield < 90, "Schild wird vom Schlag nicht kleiner");
        }
    }

    static void LateShield()
    {
        // The defender sees the swing late. Leniency must cover a shield that was up when the hit was reported.
        int saved = 0; const int tries = 60;
        for (int s = 0; s < tries; s++) { var n = new Net(2, 40, 0.05, s, -0.5f, 0.5f); n.Play[0] = At(40, In(pressed: Btn.Light, x: 1)); n.Play[1] = t => t >= 45 ? In(held: Btn.Shield) : In(); n.Run(90); if (n.W[0][1].F.Percent == 0) saved++; }
        Console.WriteLine($"    Schild 1 Bild vor dem Treffer, 40 ms je Weg: {saved} von {tries} geblockt"); Check(saved >= tries * 9 / 10, "Kulanz greift nicht");
    }

    static void GrabAndThrow()
    {
        foreach (var (ms, loss, name) in Nets) for (int who = 0; who < 2; who++)
        {
            int v = 1 - who, d = who == 0 ? 1 : -1; var n = new Net(2, ms, loss, 7, -0.5f, 0.5f);
            n.Play[who] = t => t == 30 ? In(pressed: Btn.Grab) : t == 70 ? In(pressed: Btn.Light) : t >= 110 && t < 125 ? In(x: d) : In(); n.Run(68);
            foreach (var w in n.W) Check(w[who].F.State == St.Hold && w[v].F.State == St.Held, $"{name}, Spieler {who} greift: {w[who].F.State}/{w[v].F.State}");
            n.Run(150); foreach (var w in n.W) Near(w[v].F.Percent, 9, 0.01f, $"{name}, Spieler {who}: Schlag im Griff (2) und Wurf (7)");
            Check(n.W.All(w => w[v].F.Pos.X * d > 2.2f), $"{name}: Wurf fliegt nicht nach vorn ({n.W[0][v].F.Pos})");
            n = new Net(2, ms, loss, 8, -0.5f, 0.5f); n.Play[who] = At(30, In(pressed: Btn.Grab)); n.Run(300);
            foreach (var w in n.W) Check(w[who].F.State == St.Free && w[v].F.State == St.Free, $"{name}: Griff loest sich nicht ({w[who].F.State}/{w[v].F.State})");
            var hold = n.Log.First(x => x.world == 0 && x.h.Kind == ResultKind.Hold).at; var end = n.Log.First(x => x.world == 0 && x.h.Kind == ResultKind.Release).at; Near((end - hold) / 60f, 1.7f, 0.05f, "Griff haelt in Sekunden");
        }
    }

    static void GrabBeatsShield()
    {
        foreach (var (ms, loss, name) in Nets) { var n = new Net(2, ms, loss, 9, -0.5f, 0.5f); n.Play[1] = t => In(held: Btn.Shield); n.Play[0] = At(40, In(pressed: Btn.Grab)); n.Run(75); Check(n.W.All(w => w[1].F.State == St.Held), $"{name}: Griff kommt nicht durch den Schild"); }
    }

    static void HitFreesHeld()
    {
        var n = new Net(3, 40, 0.05, 10, -0.5f, 0.5f, -1.4f); n.Play[0] = At(30, In(pressed: Btn.Grab)); n.Play[2] = At(80, In(pressed: Btn.Light)); n.Run(140);
        Check(n.W[0][0].F.Percent > 0, "Dritter trifft den Greifer nicht"); foreach (var w in n.W) Check(w[1].F.State != St.Held && w[0].F.State != St.Hold, "Griff bleibt trotz Treffer bestehen");
    }

    static void OutAndSpawn()
    {
        var n = new Net(2, 80, 0.05, 11, -0.5f, 7.5f); n.Play[1] = t => t < 200 ? In(x: 1) : In(); n.Run(260);
        Check(n.Count(ResultKind.Out, 0) == 1 && n.Count(ResultKind.Out, 1) == 1 && n.W.All(w => !w[1].Alive), "Rausfallen wird nicht genau einmal gezaehlt");
        n.W[0].Spawn(n.W[0][1], new Vec(3, 0), -1); n.Run(60); Check(n.W.All(w => w[1].Alive && Math.Abs(w[1].F.Pos.X - 3) < 0.1f && w[1].F.Percent == 0), "Neustart kommt nicht an"); Check(n.Count(ResultKind.Out, 0) == 1, "alte Nachrichten werfen nach dem Neustart wieder raus");
    }

    /// Every move and state has a posture without impossible joints and without jumps between two frames. Also writes them down for a drawing.
    static void Postures()
    {
        var c = Character.IttleDew; var csv = new System.Text.StringBuilder(); var bad = new HashSet<string>(); int checkedPoses = 0;
        void Run(string name, int frames, Func<int, Fighter> at)
        {
            Pose last = default; float lastW = 0;
            for (int i = 0; i < frames; i++)
            {
                float w = Poses.Get(at(i), c, 0, out var p); checkedPoses++;
                var v = new[] { p.Lean, p.Twist, p.Spin, p.ArmR, p.ForeR, p.ArmL, p.ForeL, p.LegR, p.ShinR, p.LegL, p.ShinL };
                csv.AppendLine(name + ";" + i + ";" + string.Join(";", new[] { w, p.Lie }.Concat(v).Select(x => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))));
                if (w < 0 || w > 1 || v.Any(float.IsNaN)) bad.Add(name + " Gewicht/Zahl");
                if (p.ForeR < p.ArmR - 0.1f || p.ForeL < p.ArmL - 0.1f) bad.Add(name + " Ellbogen falsch herum bei " + i);
                if (p.ShinR > p.LegR + 0.1f || p.ShinL > p.LegL + 0.1f) bad.Add(name + " Knie falsch herum bei " + i);
                if (i > 0 && w > 0.3f && lastW > 0.3f && Math.Abs(p.Spin - last.Spin) > 60) bad.Add(name + " springt bei " + i);
                last = p; lastW = w;
            }
            if (name != "Stomp" && name != "Shield" && lastW > 0.35f && name.StartsWith("Zug")) bad.Add(name + " endet nicht weich");
        }
        for (var m = MoveId.Jab1; m < MoveId.Count; m++)
        {
            var move = m; bool any = false;
            Run((m == MoveId.Stomp ? "" : "Zug ") + m, Math.Min(c[m].Total, 60), i => new Fighter { State = St.Attack, Move = move, Frame = (short)i, Facing = 1 });
            foreach (var h in c[m].Hits) any |= Poses.Get(new Fighter { State = St.Attack, Move = move, Frame = (short)h.From, Facing = 1 }, c, 0, out _) > 0.95f;
            if (c[m].Hits.Length > 0 && !any) bad.Add(m + " ohne volle Pose im Treffer");
        }
        foreach (var (s, n) in new[] { (St.Shield, 20), (St.ShieldStun, 10), (St.Grab, Rules.GrabTotal), (St.Hold, 20), (St.Held, 20), (St.Roll, Rules.RollFrames), (St.Spot, Rules.SpotFrames), (St.AirDodge, Rules.AirDodgeFrames), (St.Helpless, 40), (St.Stun, 40), (St.Down, Rules.DownFrames), (St.Broken, 40), (St.LandLag, 12) })
            Run(s.ToString(), n, i => new Fighter { State = s, Frame = (short)i, Facing = 1, Tumble = true, Vel = new Vec(3, 0) });
        Run("Charge", 72, i => new Fighter { State = St.Charge, Move = MoveId.SideStrong, ChargeFrames = (short)i, Facing = 1 });
        System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "posen.csv"), csv.ToString());
        Check(bad.Count == 0, checkedPoses + " Posen, " + (bad.Count == 0 ? "alle möglich" : string.Join(", ", bad)));
    }

    /// The same key sequences that run inside the game, here directly against the rules.
    static void KeyScripts()
    {
        string dir = AppContext.BaseDirectory; while (!System.IO.Directory.Exists(System.IO.Path.Combine(dir, "folgen"))) dir = System.IO.Path.GetDirectoryName(dir);
        string Read(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "folgen", f));
        var keys = new (Btn, string, string)[] { (Btn.Light, "J", "pad:X"), (Btn.Strong, "K", "pad:Y"), (Btn.Grab, "L", "pad:RB"), (Btn.Shield, "LeftShift", "pad:RT"), (Btn.Special, "I", "pad:B"), (Btn.Jump, "Space", "pad:A") };
        foreach (var kind in new[] { "tastatur.txt", "controller.txt" })
        {
            var t = new TestScript(Read(kind) + "\n" + Read("ablauf.txt"), m => { if (!m.StartsWith("TEST ok")) Console.WriteLine("    " + kind + ": " + m); });
            var w = new World(true); var me = w.Add(0, true, new Vec(-4, 0), 1); var foe = w.Add(1, true, new Vec(4, 0), -1); Btn before = 0;
            for (int i = 0; i < 6000 && !t.Done; i++) w.Step(s =>
            {
                if (s != me) return t.Foe == "schild" ? In(held: Btn.Shield) : In();
                t.Advance(w, me, foe); Btn now = 0; foreach (var (b, k, p) in keys) if (t.Key(k) || t.Key(p)) now |= b;
                float A(string p, string m, string a, string b) => (t.Key(p) || t.Key(a) ? 1 : 0) - (t.Key(m) || t.Key(b) ? 1 : 0);
                var r = In(now, A("D", "A", "stick:R", "stick:L"), A("W", "S", "stick:U", "stick:D")); r.Pressed = now & ~before; before = now; return r;
            });
            Check(t.Done && t.Bad == 0 && t.Good > 25, $"{kind}: {t.Good} ok, {t.Bad} Fehler, fertig {t.Done}");
        }
    }

    static void JoinedLate()
    {
        var host = new World(true); host.Add(0, true, new Vec(-3, 0), 1); host.Add(1, false, new Vec(3, 0), -1); for (int i = 0; i < 3; i++) host.Spawn(host[1], new Vec(4, 0), -1);
        var c = new World(false); c.Add(0, false, new Vec(-3, 0), 1); c.Add(1, true, new Vec(3, 0), -1); host.Send = (d, rel) => c.Receive(d, s => true); c.Send = (d, rel) => host.Receive(d, s => s.Id == 1);
        for (int i = 0; i < 30; i++) { host.Step(s => new Input()); c.Step(s => In(x: -1)); }
        Check(c[1].Life == host[1].Life && Math.Abs(c[1].F.Pos.X - host[1].F.Pos.X) < 0.6f && c[1].F.Pos.X < 3, "wer spaeter dazukommt, wird nicht uebernommen");
    }

    static void BotFight()
    {
        int outs = 0, frames = 0; var kinds = new HashSet<ResultKind>(); var w = new World(true); var bots = new Dictionary<int, Bot>();
        for (short i = 0; i < 4; i++) { w.Add(i, true, Stage.Spawn(i, 4), 1); bots[i] = new Bot(i); }
        for (; frames < 60 * 120; frames++) { w.Step(s => bots[s.Id].Think(w, s)); while (w.Events.Count > 0) { var e = w.Events.Dequeue(); kinds.Add(e.Kind); if (e.Kind == ResultKind.Out) { outs++; w.Spawn(e.Victim, new Vec(0, 5), 1); } } }
        Console.WriteLine($"    4 Bots, 2 min: {outs} mal raus, gesehen: {string.Join(",", kinds)}"); Check(outs >= 4 && kinds.Contains(ResultKind.Block) && kinds.Contains(ResultKind.Hold), "Bots spielen nicht richtig");
    }

    static void Cheating()
    {
        var w = new World(true); w.Add(0, true, new Vec(-7, 0), 1); w.Add(1, false, new Vec(7, 0), -1); w.Add(2, false, new Vec(0, 0), 1);
        Func<Slot, bool> one = s => s.Id == 1;
        void Claim(short by, Vec pos, MoveId m) { w.Receive(Wire.Claim(new Claim { By = by, Victim = 0, Move = m, Attack = 5, Facing = -1, Pos = pos }), one); for (int i = 0; i < 20; i++) w.Step(s => new Input()); }
        Claim(1, new Vec(7, 0), MoveId.SideStrong); Claim(1, new Vec(-6.5f, 0), MoveId.SideStrong); Claim(2, new Vec(-6.5f, 0), MoveId.SideStrong); Claim(1, new Vec(7, 0), MoveId.ThrowUp);
        Near(w[0].F.Percent, 0, 0, "Treffer quer ueber die Buehne oder im Namen anderer zaehlt");
    }

    static void Camera()
    {
        var w = new World(true); w.Add(0, true, new Vec(-1, 0), 1); w.Add(1, true, new Vec(1, 0), 1); w.View(16f / 9, out _, out float a); Near(a, 15, 0.01f, "kleinster Ausschnitt");
        w[1].F.Pos = new Vec(17, 0); w[0].F.Pos = new Vec(-3, 0); w.View(16f / 9, out var c, out a); Near(a, 26, 0.01f, "Abstand plus 3 je Seite"); Near(c.X, 7, 0.01f, "Mitte");
        w[0].F.Pos = new Vec(-18, 0); w.View(16f / 9, out _, out a); Near(a, 30, 0.01f, "groesster Ausschnitt"); w[0].Alive = false; w.View(16f / 9, out _, out a); Near(a, 15, 0.01f, "Ausgeschiedene zaehlen nicht");
    }

    /// Random players for a long time. In the end everything must have settled to the same picture everywhere.
    static void LongNetworkFight()
    {
        System.Threading.Tasks.Parallel.ForEach(new[] { 2, 4, 8 }, players =>
        {
            var n = new Net(Math.Min(4, players), 60, 0.05, players, Enumerable.Range(0, players).Select(i => -6f + 12f * i / (players - 1)).ToArray());
            var r = new Random(players); var now = new Dictionary<int, (int until, Input i)>();
            for (int p = 0; p < players; p++) { int me = p; var rp = new Random(100 + p); Input cur = default; int until = 0; n.Play[p] = t => { if (t < until) { var k = cur; k.Pressed = 0; return k; } until = t + rp.Next(3, 25); var w = n.W[me % n.W.Count]; float x = w[me].F.Pos.X; bool block = rp.Next(4) == 0; var b = block ? Btn.Shield : (Btn)(1 << rp.Next(7)); if (block) until += 25;
                    var foe = w.Slots.Where(o => o.Id != me && o.Alive).OrderBy(o => Math.Abs(o.F.Pos.X - x)).FirstOrDefault(); float to = foe == null ? 0 : foe.F.Pos.X - x;
                    cur = In(held: b, pressed: b, x: block || rp.Next(4) == 0 ? 0 : x > 7 ? -1 : x < -7 ? 1 : to > 0 ? 1 : -1, y: block ? 0 : rp.Next(5) == 0 ? 1 : rp.Next(5) == 0 ? -1 : 0); return cur; }; }
            int stuck = 0;
            for (int k = 0; k < 60 * 180; k += 30)
            {
                n.Run(30); foreach (var s in n.W[0].Slots) { if (!s.Alive) n.W[0].Spawn(s, new Vec(0, 5), 1); if (!s.F.Pos.IsFinite) { Check(false, "Position kaputt"); return; } }
                foreach (var w in n.W) foreach (var s in w.Slots) if (s.Mine && s.F.State == St.Held && s.F.Frame > 60 * 4) stuck++;
            }
            Check(stuck == 0, $"{players} Spieler: jemand bleibt im Griff haengen"); n.Play.Clear(); long before = n.Bytes; int t0 = n.T; n.Run(300);
            foreach (var w in n.W.Skip(1)) foreach (var s in w.Slots) { var h = n.W[0][s.Id]; Check(Math.Abs(h.F.Percent - s.F.Percent) < 0.01f && h.Alive == s.Alive && (!h.Alive || ((h.F.Pos - s.F.Pos).Length < 0.1f && h.F.State == s.F.State)), $"{players} Spieler: Bild weicht ab bei {s.Id}: {h.F.Percent}/{s.F.Percent} {h.F.Pos}/{s.F.Pos} {h.F.State}/{s.F.State} lebt {h.Alive}/{s.Alive}"); }
            int C(ResultKind k) => n.Count(k, 0); Console.WriteLine($"    {players} Spieler, 3 min: {C(ResultKind.Hit)} Treffer, {C(ResultKind.Block)} Blocks, {C(ResultKind.Hold)} Griffe, {C(ResultKind.Out)} raus, Daten {n.Bytes / 1024.0 / (n.T / 60.0):0.0} KB/s gesamt");
            Check(C(ResultKind.Hit) >= 4 * players && C(ResultKind.Hold) >= players && C(ResultKind.Block) >= players, "zu wenig passiert, Test sagt nichts aus");
        });
    }
}
