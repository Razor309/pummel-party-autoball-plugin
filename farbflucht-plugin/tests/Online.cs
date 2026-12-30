using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Farbflucht.Core;

/// Step 5: several machines in a simulated net with delay, jitter and loss. No game needed.
static partial class Tests
{
    /// One host and some guests. Figure i belongs to machine owner[i]; all "people" are played by a bot that only sees what its machine shows.
    sealed class Net
    {
        public readonly Race Host; public readonly Guest[] Guests; public readonly short[] Ids; public readonly int[] Owner;
        public int T; public long Bytes; public bool[] Mute, Hang; public readonly List<(int Round, Ending How, int Winner)>[] Seen;
        public int WorstBehind, Rejected; public double Drift; public int Drifts; public double WorstError, SumError; public long Errors;
        readonly Random _r; readonly int _delay; readonly double _loss; readonly int _seed; ushort _seq;
        readonly List<(int At, int From, int To, byte[] D)> _q = new List<(int, int, int, byte[])>();
        readonly Dictionary<(int, int), Bot> _people = new Dictionary<(int, int), Bot>(); readonly Dictionary<(int, int), (double X, double Y)> _track = new Dictionary<(int, int), (double, double)>();
        readonly Phase[] _last; readonly Dictionary<int, double> _lefts = new Dictionary<int, double>();
        public double WorstPicture, SumPicture; public readonly Dictionary<int, (int Tick, double X, int Who)> Earliest = new Dictionary<int, (int, double, int)>();
        /// First touch of the trophy, seen on the machine that computes the figure. Independent of what the host decides.
        public readonly Dictionary<(int, int), (int Tick, double X)> All = new Dictionary<(int, int), (int, double)>();
        void Touch(int i, IRace r, int tick) { double x = r.Runners[i].X; if (x < Course.Goal || All.ContainsKey((r.Round, i))) return; All[(r.Round, i)] = (tick, x); if (!Earliest.TryGetValue(r.Round, out var e) || tick < e.Tick || tick == e.Tick && x > e.X) Earliest[r.Round] = (tick, x, i); }

        public Net(int machines, int[] owner, int oneWayMs, double loss, int seed, params (P, double)[] par)
        {
            _r = new Random(seed); _seed = seed; _delay = (int)Math.Round(oneWayMs * .06); _loss = loss; Owner = owner; int n = owner.Length;
            Ids = Enumerable.Range(0, n).Select(i => (short)(10 + i)).ToArray(); var p = With(par);
            Host = new Race(new Sim(Course, p), n, new bool[n], seed, owner.Select(o => o != 0).ToArray()); Host.Go();
            Check(Wire.TrySetup(Wire.Setup(3, p, Ids), out byte game, out var got, out var ids) && game == 3 && ids.SequenceEqual(Ids), "Aufbau kommt nicht an");
            Guests = Enumerable.Range(1, machines - 1).Select(m => new Guest(Course, got, 3, ids, owner.Select(o => o == m).ToArray())).ToArray();
            Mute = new bool[machines]; Hang = new bool[machines]; Seen = Enumerable.Range(0, machines).Select(_ => new List<(int, Ending, int)>()).ToArray(); _last = new Phase[machines];
        }

        /// Instead of the bots: keys for figure i as its machine sees the race.
        public Func<int, IRace, Keys> Script;
        Keys Person(int machine, int i, IRace race, Sim sim)
        {
            if (Script != null) return Script(i, race);
            if (!_people.TryGetValue((race.Round, i), out var bot)) _people[(race.Round, i)] = bot = new Bot(_seed * 100 + race.Round * 10 + i, sim.Par, race.Time);
            double lead = race.Runners.Where(r => r.Alive).Max(r => r.X); bot.Think(sim, race.Runners[i], race.Time, race.Left, lead, out double dir, out bool jump); var k = new Keys { Dir = dir, Jump = jump }; k.Slap = bot.Strike(sim, race, i, k, lead); return k;
        }

        // Steps of the race a guest has missed lately: over such a gap nobody can know what the picture does.
        readonly Dictionary<int, int> _heardTick = new Dictionary<int, int>(); readonly Dictionary<int, List<(int T, int Steps)>> _gaps = new Dictionary<int, List<(int, int)>>(); public double WorstQuiet; public string WorstNote = "";
        void Gap(int m, int tick) { if (_heardTick.TryGetValue(m, out int last) && tick > last) { if (!_gaps.TryGetValue(m, out var l)) _gaps[m] = l = new List<(int, int)>(); l.Add((T, tick - last)); l.RemoveAll(g => g.T < T - 40); } _heardTick[m] = tick; }
        int Missed(int m, int now) => Math.Max(_gaps.TryGetValue(m, out var l) && l.Count > 0 ? l.Max(g => g.Steps) : 0, _heardTick.TryGetValue(m, out int h) ? now - h : 0);
        /// Nothing gets through to or from a machine for so many steps, then everything at once, in the right order.
        public void Hold(int machine, int steps) { _held[machine] = T + steps; }
        readonly Dictionary<int, int> _held = new Dictionary<int, int>();
        void Post(int from, int to, byte[] d)
        {
            Bytes += d.Length; if (Mute[from] || Mute[to] || _r.NextDouble() < _loss) return; int at = T + _delay + _r.Next(3);
            foreach (var h in _held) if (h.Key == from || h.Key == to) at = Math.Max(at, h.Value + 1);
            _q.Add((at, from, to, d));
        }

        public void Step()
        {
            T++; var due = _q.Where(x => x.At <= T).ToList(); _q.RemoveAll(x => x.At <= T);
            foreach (var x in due)
                if (x.To == 0)
                {
                    var list = new List<Report>(); if (!Wire.TryReports(x.D, out byte game, out int round, list)) { Rejected++; Console.WriteLine("    verworfen: " + BitConverter.ToString(x.D)); continue; }
                    foreach (var r in list) { int i = Array.IndexOf(Ids, r.Id); if (Owner[i] == x.From) Host.Hear(i, round, r); }
                }
                else { var s = new Snap(); if (Wire.TrySnapshot(x.D, s)) { Guests[x.To - 1].Hear(s); Gap(x.To, s.Tick); } else { Rejected++; Console.WriteLine("    verworfen: " + BitConverter.ToString(x.D)); } }

            if (!Hang[0])
            {
                var keys = new Keys[Owner.Length]; for (int i = 0; i < keys.Length; i++) if (Owner[i] == 0 && Host.Phase == Phase.Running && Host.Runners[i].Alive) keys[i] = Person(0, i, Host, Host.Sim);
                Host.Step(keys); if (T % 2 == 0) { var s = new Snap(); Host.Fill(s, 3, ++_seq, Ids); var d = Wire.Snapshot(s); for (int m = 1; m <= Guests.Length; m++) Post(0, m, d); }
            }
            if (Host.Tick > 0 && !Hang[0]) { _lefts[Host.Round * 100000 + Host.Tick] = Host.Left; for (int i = 0; i < Owner.Length; i++) if (Owner[i] == 0 && Host.Runners[i].Alive) Touch(i, Host, Host.Tick); }
            Note(0, Host);
            if (Host.Phase == Phase.Running) for (int i = 0; i < Owner.Length; i++) if (Owner[i] == 0 && Host.Runners[i].Alive) _track[(Host.Round * 100000 + Host.Tick, i)] = (Host.Runners[i].X, Host.Runners[i].Y);
            for (int m = 1; m <= Guests.Length; m++)
            {
                var g = Guests[m - 1]; if (Hang[m]) continue; int me = m;
                g.Step(i => Person(me, i, g, g.Sim)); Note(m, g);
                if (g.Phase == Phase.Running) for (int i = 0; i < Owner.Length; i++) if (Owner[i] == m && g.Runners[i].Alive) Touch(i, g, g.Tick);
                if (T % 2 == 0) { var list = new List<Report>(); g.Report(list); Post(m, 0, Wire.Reports(3, g.Round, list)); }
                if (g.Phase != Phase.Running || Host.Phase != Phase.Running || g.Round != Host.Round) continue;
                if (_lefts.TryGetValue(g.Round * 100000 + g.Tick, out double same)) { double off = Math.Abs(same - g.Left); SumPicture += off; int gap = Missed(m, g.Tick); if (gap <= 6) WorstQuiet = Math.Max(WorstQuiet, off); if (off > WorstPicture) WorstNote = $"nach Luecke von {gap} Schritten"; WorstPicture = Math.Max(WorstPicture, off); }
                Drift += Host.Tick - g.Tick; Drifts++; WorstBehind = Math.Max(WorstBehind, Math.Abs(Host.Tick - g.Tick));
                for (int i = 0; i < Owner.Length; i++)
                    if (Owner[i] == 0 && g.Runners[i].Alive && _track.TryGetValue((g.Round * 100000 + g.Tick, i), out var real)) { g.Seen(i, out double x, out double y); double e = Math.Max(Math.Abs(x - real.X), Math.Abs(y - real.Y)); SumError += e; Errors++; WorstError = Math.Max(WorstError, e); }
            }
        }
        void Note(int m, IRace r) { if (r.Phase == Phase.Result && _last[m] != Phase.Result) Seen[m].Add((r.Round, r.Ending, r.Winner)); _last[m] = r.Phase; }
        public bool Until(Func<bool> done, int seconds) { for (int n = 0; n < 60 * seconds; n++) { if (done()) return true; Step(); } return done(); }
        public bool AllOver => Host.Phase == Phase.Over && Guests.All(g => g.Phase == Phase.Over);
    }

    static void Messages()
    {
        var rnd = new Random(3); var p = With((P.Run, 9.5), (P.BarShare, .1)); var ids = new short[] { 0, 3, 7 };
        var setup = Wire.Setup(9, p, ids); Check(Wire.TrySetup(setup, out byte game, out var q, out var back) && game == 9 && back.SequenceEqual(ids) && Enumerable.Range(0, (int)P.Count).All(i => q[(P)i] == p[(P)i]), "Aufbau");
        var race = new Race(new Sim(Course, p), 3, new bool[3], 1, new[] { false, true, true }); race.Go(); for (int i = 0; i < 40; i++) race.Step(new[] { new Keys { Dir = 1 }, new Keys(), new Keys() });
        var s = new Snap(); race.Fill(s, 9, 65535, ids); var snap = Wire.Snapshot(s); var t = new Snap();
        Check(Wire.TrySnapshot(snap, t) && t.Seq == 65535 && t.Tick == race.Tick && t.Figures.Count == 3 && Math.Abs(t.Figures[0].X - race.Runners[0].X) < 1e-4 && t.Phase == Phase.Running, "Stand des Hosts");
        var rep = new List<Report> { new Report { Id = 3, Tick = 500, GoalTick = 480, GoalX = 160, Alive = true, X = 161, Y = 2, Vx = 9, Vy = -3 } }; var msg = Wire.Reports(9, 2, rep); var got = new List<Report>();
        Check(Wire.TryReports(msg, out _, out int round, got) && round == 2 && got[0].GoalTick == 480 && got[0].Alive && !got[0].Grounded && Math.Abs(got[0].Vy + 3) < 1e-6, "Meldung eines Gastes");
        Say($"Groesse: Stand {snap.Length} Byte bei 3 Figuren, Meldung {msg.Length} Byte, Aufbau {setup.Length} Byte");
        int passed = 0;
        foreach (var good in new[] { setup, snap, msg })
            for (int n = 0; n < 20000; n++)
            {
                var bad = good.Take(n % 5 == 0 ? rnd.Next(good.Length) : good.Length).ToArray(); for (int k = rnd.Next(1, 5); k > 0 && bad.Length > 2; k--) bad[rnd.Next(2, bad.Length)] = (byte)rnd.Next(256);
                if (Wire.TrySetup(bad, out _, out var x, out _)) { passed++; new Sim(Course, x); }
                if (Wire.TrySnapshot(bad, t)) { passed++; new Guest(Course, p, t.Game, ids, new bool[3]).Hear(t); }
                if (Wire.TryReports(bad, out _, out _, got)) { passed++; foreach (var r in got) Check(r.X > -1000 && r.X < 1000 && !double.IsNaN(r.Vx), "unsinniger Wert kommt durch"); }
            }
        Say($"60.000 zerstoerte Nachrichten ohne Ausnahme, {passed} davon trotz Aenderung formal gueltig");
        foreach (var none in new[] { null, new byte[0], new byte[] { 1 }, new byte[] { 3, 99 } }) Check(!Wire.TrySetup(none, out _, out _, out _) && !Wire.TrySnapshot(none, t) && !Wire.TryReports(none, out _, out _, got), "leere Nachricht");
    }

    static void OnlineRaces()
    {
        // Four people with the same skill, two of them on the host's machine: who sits far away must not win less often.
        foreach (var (ms, loss) in new[] { (0, 0.0), (40, .02), (80, .05), (150, .1) })
        {
            int games = int.Parse(Environment.GetEnvironmentVariable("SPIELE") ?? "16"), first = int.Parse(Environment.GetEnvironmentVariable("AB") ?? "40"); var all = new Net[games];
            Parallel.For(0, games, k => { var o = k % 2 == 0 ? new[] { 0, 1, 0, 2 } : new[] { 1, 0, 2, 0 }; var n = all[k] = new Net(3, o, ms, loss, first + k, (P.BotReaction, .2), (P.BotSlip, .03), (P.BotSlapPause, double.Parse(Environment.GetEnvironmentVariable("PAUSE") ?? "1.5"))); n.Until(() => n.AllOver, 400); });
            string at = $"{ms} ms je Weg, {loss * 100:0} % Verlust"; int host = 0, guest = 0, rounds = 0, finishes = 0, right = 0;
            foreach (var n in all)
            {
                Check(n.AllOver && n.Seen[0].Count == 4, at + ": Spiel wird nicht fertig"); for (int m = 1; m < 3; m++) Check(n.Seen[m].SequenceEqual(n.Seen[0]), $"{at}: Gast {m} sieht andere Sieger");
                Check(n.Rejected == 0, at + ": Nachricht verworfen"); foreach (var (r0, how, who) in n.Seen[0]) { rounds++; if (how == Ending.Trophy) { finishes++; var e = n.Earliest[r0]; var w = n.All[(r0, who)]; if (w.Tick == e.Tick && w.X > e.X - .002) right++; } if (who >= 0) if (n.Owner[who] == 0) host++; else guest++; }
            }
            double behind = all.Sum(n => n.Drift) / all.Sum(n => n.Drifts), error = all.Sum(n => n.SumError) / all.Sum(n => n.Errors);
            Say($"{at}: {rounds} Runden, Siege Host {host}, Gaeste {guest}; Gast-Uhr im Mittel {behind * 1000 / 60:0} ms hinter dem Host, hoechstens {all.Max(n => n.WorstBehind) * 1000 / 60}; fremde Figuren im Mittel {error:0.00} E daneben, hoechstens {all.Max(n => n.WorstError):0.0}; {all.Average(n => n.Bytes * 60.0 / n.T / 1024):0.0} KB/s gesamt");
            Say($"    Bildstand zur gleichen Rundenzeit im Mittel {all.Sum(n => n.SumPicture) / all.Sum(n => n.Drifts):0.00} E verschieden, hoechstens {all.Max(n => n.WorstPicture):0.00} ({all.OrderBy(n => n.WorstPicture).Last().WorstNote}), bei hoechstens 6 Schritten ohne Nachricht {all.Max(n => n.WorstQuiet):0.00}; fruehester Griff gewinnt in {right} von {finishes}");
            Check(right == finishes, at + ": nicht der frueheste gewinnt"); Check(all.Max(n => n.WorstQuiet) < 1 && all.Max(n => n.WorstPicture) < 1.8, at + ": Bild steht zu verschieden");
            Check(Math.Abs(behind - Math.Max(0, Math.Round(ms * .06) - 1)) < 1, at + ": Uhr laeuft falsch"); Check(error < .25, at + ": fremde Figuren stehen falsch"); Check(guest + host > rounds / 2 && guest > (guest + host) * .3 && host > (guest + host) * .3, at + ": Siege einseitig verteilt");
        }
    }

    static void OnlineTrouble()
    {
        Net New(params (P, double)[] p) => new Net(3, new[] { 0, 1, 2 }, 60, .05, 5, p.Concat(new[] { (P.BotReaction, .2), (P.BotSlip, 0.0) }).ToArray());
        // No plugin or connection gone: out after three seconds, the others go on.
        var n = New(); n.Mute[1] = true; Check(n.Until(() => !n.Host.Runners[1].Alive, 5) && n.Host.Tick < 60 * 3 + 5 && n.Host.Phase == Phase.Running, $"Stummer Gast bleibt im Rennen (Schritt {n.Host.Tick})"); Check(n.Until(() => n.Host.Phase == Phase.Over, 400), "Spiel haengt am stummen Gast");
        // The connection comes back: he plays along from the next round on.
        n = New(); n.Mute[1] = true; n.Step(); n.Until(() => n.Host.Round == 2, 200); n.Mute[1] = false; n.Until(() => n.Host.Phase == Phase.Running && n.Host.Tick > 200, 30); Check(n.Guests[0].Round == 2 && n.Guests[0].Phase == Phase.Running && n.Host.Runners[1].Alive == n.Guests[0].Runners[1].Alive && n.Host.Reach[1] > Track.StartX + 3, "Rueckkehrer spielt nicht mit");
        // Somebody leaves in the middle: the host plays on for him, or his place stays empty.
        n = New(); n.Until(() => n.Host.Tick > 100, 10); n.Mute[1] = true; double x = n.Host.Runners[1].X; n.Host.TakeOver(1); n.Until(() => n.Host.Tick > 260, 10); Check(!n.Host.IsRemote(1) && (n.Host.Runners[1].X > x + 2 || !n.Host.Runners[1].Alive), "Host uebernimmt die Figur nicht"); Check(n.Until(() => n.Host.Phase == Phase.Over, 400), "Uebernahme: Spiel endet nicht");
        n = New(); n.Until(() => n.Host.Tick > 100, 10); n.Mute[1] = true; n.Host.Leave(1); Check(n.Until(() => n.Host.Phase == Phase.Over && n.Guests[1].Phase == Phase.Over, 400) && n.Host.Points[1] == 0 && n.Seen[2].SequenceEqual(n.Seen[0]), "Verlassener Platz stoert die anderen");
        // Hangs of 4 s on either side. The guests wait for the host (up to 1.5 s), afterwards the clocks fit again and nobody was thrown out only because of the host's hang.
        n = New(); n.Until(() => n.Host.Tick > 60, 10); bool[] before = n.Guests.Select((g, i) => g.Runners[i + 1].Alive).ToArray(); n.Hang[0] = true; for (int i = 0; i < 240; i++) n.Step(); n.Hang[0] = false; for (int i = 0; i < 130; i++) n.Step();
        foreach (var g in n.Guests) Check(n.Host.Phase == Phase.Running && Math.Abs(n.Host.Tick - g.Tick) < 10, $"Uhr nach Haenger des Hosts: {n.Host.Tick} gegen {g.Tick}"); for (int i = 1; i < 3; i++) Check(n.Host.Runners[i].Alive == n.Guests[i - 1].Runners[i].Alive, "Haenger des Hosts: Figur nicht gleich"); Check(n.Until(() => n.AllOver, 400) && n.Seen[1].SequenceEqual(n.Seen[0]), "Haenger des Hosts: Ende ungleich");
        n = New(); n.Until(() => n.Host.Tick > 60, 10); n.Hang[1] = true; for (int i = 0; i < 100; i++) n.Step(); n.Hang[1] = false; for (int i = 0; i < 90; i++) n.Step(); Check(Math.Abs(n.Host.Tick - n.Guests[0].Tick) < 10 || n.Host.Phase != Phase.Running, "Uhr nach Haenger des Gastes"); Check(n.Until(() => n.AllOver, 400) && n.Seen[1].SequenceEqual(n.Seen[0]), "Haenger des Gastes: Ende ungleich");
        // The trophy: the earlier touch wins, even if its message comes later.
        var r = new Race(new Sim(Course, new Params()), 3, new bool[3], 1, new[] { false, true, true }); r.Go(); var none = new Keys[3]; for (int i = 0; i < 100; i++) r.Step(none); double goal = Course.Goal;
        Report At(int tick, int touched) => new Report { Tick = tick, GoalTick = touched, GoalX = goal, Alive = true, X = goal, Y = 5 };
        r.Hear(1, 1, At(98, 95)); r.Hear(2, 1, new Report { Tick = 90, GoalTick = -1, Alive = true, X = goal - 1, Y = 5 }); r.Step(none); Check(r.Phase == Phase.Running, "wartet nicht auf den Zweiten"); r.Hear(2, 1, At(96, 93)); r.Step(none); Check(r.Phase == Phase.Result && r.Winner == 2, $"frueherer Griff gewinnt nicht ({r.Winner})");
        r = new Race(new Sim(Course, new Params()), 3, new bool[3], 1, new[] { false, true, true }); r.Go(); for (int i = 0; i < 100; i++) r.Step(none); r.Hear(1, 1, At(98, 95)); int waited = 0; while (r.Phase == Phase.Running && waited < 200) { r.Step(none); waited++; } Check(r.Winner == 1 && waited <= Race.Patience + 1, $"wartet {waited} Schritte auf einen Stummen");
        // The same step: further ahead wins. Exactly level: the higher box, so not always the same one.
        int Level(int round, double ahead) { var q = new Race(new Sim(Course, new Params()), 3, new bool[3], 1, new[] { false, true, true }); q.Go(); while (q.Round < round) q.Step(none); while (q.Phase != Phase.Running || q.Tick < 100) q.Step(none); q.Hear(2, round, At(98, 95)); var o = At(98, 95); o.GoalX += ahead; q.Hear(1, round, o); q.Step(none); return q.Winner; }
        Check(Level(1, .02) == 1 && Level(1, 0) == 2 && Level(3, 0) == 1, $"Gleichstand: {Level(1, .02)} {Level(1, 0)} {Level(3, 0)}");
        r.Hear(1, 2, At(5, -1)); r.Hear(0, 1, At(300, 299)); Check(r.Runners[0].X < goal, "Gast kann eine Figur des Hosts verschieben");
    }
}
