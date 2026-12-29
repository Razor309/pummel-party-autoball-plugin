using System;
using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;

/// Several machines with a simulated network between them. Machine 0 is the host, all others talk only to it.
static partial class Tests
{
    sealed class Net
    {
        public readonly List<World> W = new List<World>(); public readonly int Delay; public int T; public long Bytes; public bool Ready;
        public readonly List<(int at, int world, Happened h)> Log = new List<(int, int, Happened)>();
        public Func<Slot, World, bool> Press = (s, w) => false; public Func<int, int, Vec3> Where; public readonly HashSet<int> Dead = new HashSet<int>();
        readonly Random _r; readonly double _loss; readonly int _machines; readonly bool _jitter;
        readonly List<(int at, int from, int to, byte[] d)> _q = new List<(int, int, int, byte[])>(); readonly Dictionary<(int, int), int> _last = new Dictionary<(int, int), int>();

        /// ping: there and back in milliseconds, between each client and the host
        public Net(int machines, int players, int ping, double loss, int seed, Func<int, int, Vec3> where, bool jitter = true)
        {
            _r = new Random(seed); Delay = (int)Math.Round(ping * 0.03); _loss = loss; _machines = machines; Where = where; _jitter = jitter;
            for (int m = 0; m < machines; m++)
            {
                int me = m; var w = new World(m == 0, 1, Tests.T, Hall, seed + m); W.Add(w);
                for (int i = 0; i < players; i++) w.Add((short)i, i % machines == m, where(i, 0));
                w.Send = (d, rel) => { for (int to = 0; to < machines; to++) if (to != me && (me == 0 || to == 0)) Post(me, to, d, rel); };
            }
            Run(45);                                                   // the host measures the delays
        }

        void Post(int a, int b, byte[] d, bool rel)
        {
            if (Dead.Contains(a)) return;
            Bytes += d.Length; int at = T + Delay + (_jitter ? _r.Next(2) : 0);
            if (rel) { while (_r.NextDouble() < _loss) at += 2 * Delay + 4; at = Math.Max(at, _last.TryGetValue((a, b), out int l) ? l : 0); _last[(a, b)] = at; }
            else if (_r.NextDouble() < _loss) return;
            _q.Add((at, a, b, d));
        }

        public void Inject(int from, int to, Note n) => W[to].Receive(Wire.Write(n), s => s.Id % _machines == from);

        public void Run(int steps, Action each = null)
        {
            while (steps-- > 0)
            {
                T++;
                var due = _q.Where(p => p.at <= T).ToList(); _q.RemoveAll(p => p.at <= T);      // answers written now go out with the next step
                foreach (var p in due) W[p.to].Receive(p.d, s => p.from == 0 || s.Id % _machines == p.from);
                for (int m = 0; m < _machines; m++)
                {
                    if (Dead.Contains(m)) continue;
                    // the game itself sends the positions of the others, they arrive late
                    foreach (var s in W[m].Slots) { int o = s.Id % _machines, late = o == m ? 0 : o == 0 || m == 0 ? Delay : 2 * Delay; s.Feet = Where(s.Id, Math.Max(0, T - late)); }
                    W[m].Step(s => Press(s, W[m]));
                    while (W[m].Events.Count > 0) Log.Add((T, m, W[m].Events.Dequeue()));
                }
                each?.Invoke();
            }
        }
        public int Count(What k, int world, int player = -1) => Log.Count(x => x.world == world && x.h.Kind == k && (player < 0 || x.h.Player == player));
        public int First(What k, int world) => Log.Where(x => x.world == world && x.h.Kind == k).Select(x => x.at).DefaultIfEmpty(-1).First();
    }

    static readonly Vec3 Start = new Vec3(0, 1.45f, 0);
    /// Everybody stands in a ring and looks to the middle.
    static Func<int, int, Vec3> Ring(int players, float radius = 17) => (i, t) => V(radius * (float)Math.Cos(2 * Math.PI * i / players), 0, radius * (float)Math.Sin(2 * Math.PI * i / players));

    static void LookAt(Slot s, Vec3 p) => s.Aim = (p - Eye(s.Feet)).NormalizedOr(Ahead);

    /// A player who presses "late" steps before the hit and throws at somebody else.
    static Func<Slot, World, bool> Player(Func<Slot, Rocket, int> late, Random rnd)
    {
        var plan = new Dictionary<(short, int, ushort), int>();
        return (s, w) =>
        {
            bool now = false;
            for (int i = 0; i < w.Balls.Length; i++)
            {
                var b = w.Balls[i]; if (!b.Active || !b.Live) continue;
                if (b.R.Target < 0 && b.R.By == s.Id) { var o = w.Slots.Where(x => x != s && x.Alive).ToList(); if (o.Count > 0) LookAt(s, Eye(o[(b.Leg * 7 + b.Leg / 2 + s.Id) % o.Count].Feet)); continue; }
                if (b.R.Target != s.Id) continue;
                if (!plan.TryGetValue((s.Id, i, b.Leg), out int at)) plan[(s.Id, i, b.Leg)] = at = late(s, b.R);
                if ((b.R.Pos - Eye(s.Feet)).Length > (at + 4) * b.R.Speed * Tuning.Tick) continue;      // too far away in any case
                if (Flight.Predict(b.R, s.Feet, w.Arena, w.T, 60) <= at) { LookAt(s, b.R.Pos); now = true; }
            }
            return now;
        };
    }
    static int Middle(Rocket r) => (int)Math.Round(231.5f * Tuning.HU / r.Speed * Tuning.Rate / 2) + 1;

    // ---- messages

    static void Messages()
    {
        var n = new Note { Kind = Msg.Leg, Round = 3, Ball = 1, Lag = 9, Leg = 65000, Age = 412, Player = 7, R = new Rocket { Pos = V(1, 2, 3), Dir = V(0.1f, -0.2f, 0.3f), Speed = 33, Deflections = 12, Target = 7, By = -1, Steer = 4, Blind = 5, Idle = 299, Hold = 58 } };
        var d = Wire.Write(n); Check(d.Length == Wire.Size, "Laenge " + d.Length); Check(Wire.TryRead(d, out var m) && m.Equals(n), "kommt nicht so an, wie sie abging");
        Check(!Wire.TryRead(null, out _) && !Wire.TryRead(new byte[0], out _) && !Wire.TryRead(d.Take(d.Length - 1).ToArray(), out _) && !Wire.TryRead(d.Concat(new byte[1]).ToArray(), out _), "falsche Laenge angenommen");
        if (d.Length != Wire.Size) return;
        foreach (int at in new[] { 0, 1 }) { var e = (byte[])d.Clone(); e[at] = 200; Check(!Wire.TryRead(e, out _), "falscher Kopf angenommen, Stelle " + at); }
        foreach (var bad in new Action<ByRef>[] { x => x.N.Ball = 9, x => x.N.R.Pos.X = float.NaN, x => x.N.R.Dir.Y = float.PositiveInfinity, x => x.N.R.Pos.Z = 1e6f, x => x.N.R.Speed = -1, x => x.N.R.Speed = 1e5f, x => x.N.R.Dir.X = 50 })
        { var x = new ByRef { N = n }; bad(x); Check(!Wire.TryRead(Wire.Write(x.N), out _), "unsinnige Werte angenommen"); }
        var rnd = new Random(5); for (int i = 0; i < 20000; i++) { var e = new byte[rnd.Next(60)]; rnd.NextBytes(e); Wire.TryRead(e, out _); }
    }
    sealed class ByRef { public Note N; }

    // ---- hand-over

    static void OnePlayerOneMachine()
    {
        var net = new Net(1, 2, 0, 0, 1, Ring(2)); net.Press = Player((s, r) => Middle(r), new Random(1));
        Check(net.W[0].Launch(0, Start), "Start klappt nicht"); net.Run(600);
        Check(net.Count(What.Deflected, 0) > 8 && net.Count(What.Out, 0) == 0, $"allein am Rechner: {net.Count(What.Deflected, 0)} Rueckschlaege, {net.Count(What.Out, 0)} Treffer");
        net.Press = (s, w) => false; net.Run(200); Check(net.Count(What.Out, 0) == 1 && !net.W[0].Balls[0].Active, "ohne Druck kein Treffer");
        Check(!net.W[0].Launch(0, Start), "startet, obwohl nur noch einer lebt");
    }

    /// The point of it all: in how many steps could the hunted player have saved himself, on his own screen?
    static void WindowIsTheSameAtEveryPing()
    {
        var got = new List<int>();
        foreach (int ping in new[] { 0, 50, 100, 150, 300 })
        {
            var net = new Net(2, 2, ping, 0, 1, Ring(2)); int steps = 0; bool passed = false;
            net.Press = (s, w) => { var b = w.Balls[0]; if (b.R.By == 0 && s.Id == 1 && b.Live) { LookAt(s, b.R.Pos); passed = true; if (Flight.InReach(b.R.Pos, s.Feet, s.Aim, w.T)) steps++; return false; } return Player((x, r) => Middle(r), null)(s, w); };
            while (net.T < 2000 && net.Count(What.Out, 1) == 0) { if (!net.W[0].Balls[0].Active && !passed) net.W[0].Launch(0, Start); net.Run(1); if (net.Count(What.Out, 1, 0) > 0) break; }
            got.Add(steps);
        }
        Console.WriteLine("    Fenster des Gejagten in Bildern bei 0/50/100/150/300 ms: " + string.Join(" ", got));
        Check(got[0] >= 5 && got.All(x => Math.Abs(x - got[0]) <= 1), "Fenster haengt vom Ping ab");
    }

    static void HandOver()
    {
        var net = new Net(3, 3, 100, 0, 1, Ring(3)); net.Press = Player((s, r) => Middle(r), new Random(1)); net.W[0].Launch(0, Start); int most = 0;
        net.Run(900, () => most = Math.Max(most, net.W.Count(w => w.Balls[0].Live)));
        Check(most == 1, "Rakete gehoert zeitweise " + most + " Rechnern"); net.Run(20);
        int n = net.Count(What.Deflected, 0); Check(n > 8, "nur " + n + " Rueckschlaege");
        for (int m = 1; m < 3; m++) Check(Math.Abs(net.Count(What.Deflected, m) - n) <= 1 && Math.Abs(net.Count(What.Targeted, m) - net.Count(What.Targeted, 0)) <= 1, "Rechner " + m + " hat andere Rueckschlaege gesehen");
        Check(net.Log.Where(x => x.h.Kind == What.Deflected).GroupBy(x => (x.world, x.h.Deflections)).All(g => g.Count() == 1), "Rueckschlag doppelt gemeldet");
        foreach (var x in net.Log.Where(x => x.h.Kind == What.Deflected && x.h.Player == 1 && x.world == 1 && x.at < net.T - 20)) { var o = net.Log.First(y => y.h.Kind == What.Deflected && y.h.Deflections == x.h.Deflections && y.world == 2); Check(o.at > x.at && o.at - x.at <= 2 * net.Delay + 4, "eigener Rueckschlag nicht zuerst am eigenen Rechner"); }
    }

    /// The others see the rocket a little slower instead of a rocket that waits in front of the player.
    static void SlowedForTheOthers()
    {
        foreach (int ping in new[] { 50, 100, 150 })
        {
            var net = new Net(3, 3, ping, 0, 1, Ring(3)); net.Press = Player((s, r) => Middle(r), new Random(1)); net.W[0].Launch(0, Start);
            var jumps = new List<float>(); var steps = new List<float>(); var rates = new List<float>(); var old = new Vec3[3]; var leg = new int[3]; float top = 0;
            net.Run(1500, () =>
            {
                for (int m = 0; m < 3; m++)
                {
                    var b = net.W[m].Balls[0]; float way = (b.Shown - old[m]).Length, max = b.R.Speed * Tuning.Tick;
                    if (b.Active && leg[m] > 0) { steps.Add(way / max); top = Math.Max(top, way / max); }
                    if (b.Active && !b.Live) rates.Add(b.Rate);
                    old[m] = b.Shown; leg[m] = b.Active ? 1 : 0;
                }
            });
            foreach (var x in net.Log.Where(x => x.h.Kind == What.Deflected && x.h.Deflections > 0)) { var own = net.Log.First(y => y.h.Kind == What.Deflected && y.h.Deflections == x.h.Deflections && y.world == x.h.Player); if (x.world != x.h.Player) jumps.Add((x.h.Pos - own.h.Pos).Length); }
            steps.Sort(); rates.Sort(); jumps.Sort(); float far = steps.Count == 0 ? 99 : steps[(int)(steps.Count * 0.99)];
            Console.WriteLine($"    {ping} ms: Anzeige bei den anderen {(rates.Count > 0 ? rates[rates.Count / 2] : 0):P0} des Tempos (Median), Schritt je Bild 99 %: {far:0.0}x, groesster {top:0.0}x, Rakete beim Rueckschlag daneben {(jumps.Count > 0 ? jumps[jumps.Count / 2] : 99):0.0} (90 %: {(jumps.Count > 0 ? jumps[(int)(jumps.Count * 0.9)] : 99):0.0})");
            Check(rates.Count > 100 && rates[rates.Count / 2] > 0.55f && rates[rates.Count / 2] < 1, "Tempo der Anzeige"); Check(far < 1.6f, "Anzeige springt"); Check(jumps.Count > 5 && jumps[jumps.Count / 2] < 2.5f, "Anzeige ist am Ende woanders als die Rakete");
        }
    }

    /// The thrower must not see his rocket stop while the host answers.
    static void SecondsAfterRelease()
    {
        var net = new Net(3, 3, 150, 0, 1, Ring(3)); net.Press = Player((s, r) => Middle(r), new Random(1)); net.W[0].Launch(0, Start); int slow = 0, seen = 0; Vec3 old = new Vec3();
        net.Run(900, () => { var b = net.W[1].Balls[0]; if (b.Active && !b.Live && b.R.By == 1 && b.R.Target >= 0) { seen++; if ((b.Shown - old).Length < b.R.Speed * Tuning.Tick * 0.2f) slow++; } old = b.Shown; });
        Check(seen > 50 && slow < seen * 0.05f, $"Rakete steht beim Schlaeger in {slow} von {seen} Bildern");
    }

    static void TwoRocketsOnePress()
    {
        var w = new World(false, 1, T, Hall, 1); w.Add(0, false, V(-10, 0, 0)); w.Add(1, true, V(10, 0, 0)); var sent = new List<Note>();
        w.Send = (d, rel) => { if (Wire.TryRead(d, out var n) && rel) sent.Add(n); };
        for (int i = 0; i < 2; i++) w.Receive(Wire.Write(new Note { Kind = Msg.Leg, Round = 1, Ball = (byte)i, Leg = 1, Player = 1, R = Flight.Spawn(V(7.5f, 1.5f, i * 0.5f), 1, V(10, 0, 0), T) }), s => true);
        w[1].Aim = V(-1, 0, 0); w.Step(s => true); int once = sent.Count(n => n.Kind == Msg.Deflect); for (int i = 0; i < 20; i++) w.Step(s => true);
        Check(once == 2, "ein Druck dreht " + once + " von 2 Raketen"); Check(sent.Count(n => n.Kind == Msg.Release) == 2, "nicht beide losgelassen");
    }

    // ---- somebody is missing

    static void DeadTarget()
    {
        foreach (int machines in new[] { 1, 4 })
        {
            var net = new Net(machines, 4, machines == 1 ? 0 : 100, 0, 1, Ring(4)); var h = net.W[0];
            h.Launch(0, Start); net.Run(20); h.Launch(1, Start); Check(h.Balls[0].R.Target != h.Balls[1].R.Target, "beide Raketen starten auf dasselbe Ziel");
            net.Run(400, () => { if (h.Slots.Count(s => s.Alive) > 1) for (int i = 0; i < 2; i++) if (h.Balls[i].Active && h.Balls[i].R.Target >= 0) Check(h[h.Balls[i].R.Target].Alive, "Rakete jagt einen Toten"); });
            net.Run(30); foreach (var w in net.W) Check(w.Slots.Count(s => !s.Alive) == 2, $"{machines} Rechner: {w.Slots.Count(s => !s.Alive)} statt 2 Treffer");
        }
        var two = new Net(1, 3, 0, 0, 1, Ring(3)); var x = two.W[0]; x.Launch(0, Start); short first = x.Balls[0].R.Target; x.Remove(x[first]);
        Check(x.Balls[0].Active && x.Balls[0].R.Target != first && x.Balls[0].Live, "kein neues Ziel, als das alte ging");
    }

    /// Three machines, the first rocket hunts this player.
    static Net LaunchAt(int ping, int target)
    {
        for (int seed = 1; seed < 50; seed++) { var net = new Net(3, 3, ping, 0, seed, Ring(3)); if (net.W[0].Launch(0, Start) && net.W[0].Balls[0].R.Target == target) return net; }
        throw new Exception("keine Rakete auf Spieler " + target);
    }

    static void SilentPlayer()
    {
        var net = LaunchAt(100, 1);
        int quiet = net.W[0].Balls[0].R.Target; net.Dead.Add(quiet); int from = net.T; net.Run(200);
        int at = net.First(What.Out, 0); Check(at > 0 && net.Count(What.Out, 0, quiet) == 1, "wer nicht antwortet, bleibt ewig drin"); Near((at - from) / 60f, 1.2f, 0.3f, "Frist in Sekunden");
        Check(net.Count(What.Out, 3 - quiet) == 1, "der andere Mitspieler erfaehrt es nicht");
    }

    static void PlayerLeaves()
    {
        var net = new Net(3, 3, 100, 0, 1, Ring(3)); net.Press = Player((s, r) => Middle(r), null); net.W[0].Launch(0, Start); var h = net.W[0];
        for (int i = 0; i < 2000 && !(h.Balls[0].R.By == 1 && h.Balls[0].R.Target < 0); i++) net.Run(1);        // leaves exactly while steering
        Check(h.Balls[0].R.By == 1, "Fall kam nicht vor"); net.Dead.Add(1); foreach (var w in net.W) w.Remove(w[1]);
        int n = net.Count(What.Deflected, 0); net.Run(300); Check(h.Balls[0].Active && net.Count(What.Deflected, 0) > n + 2, "Spiel geht nicht weiter, wenn der Schlaeger geht");
    }

    static void Cheating()
    {
        var net = LaunchAt(0, 1); var h = net.W[0];
        net.Run(3); var b = h.Balls[0]; ushort leg = b.Leg; var r = b.R; r.By = 1; r.Target = -1; r.Steer = 5; r.Pos = Eye(h[1].Feet) + V(-1, 0, 0); if (!Hall.Inside(r.Pos)) r.Pos = Eye(h[1].Feet);
        Note N(Msg k, short who, Rocket x, int l) => new Note { Kind = k, Round = 1, Ball = 0, Leg = (ushort)l, Player = who, R = x };
        var far = r; far.Pos = Eye(V(0, 0, 0)); var fast = r; fast.Speed = 100; fast.Deflections = 90;
        net.Inject(2, 0, N(Msg.Deflect, 1, r, leg)); Check(b.R.Target == 1, "Fremder schlaegt fuer einen anderen");
        net.Inject(2, 0, N(Msg.Deflect, 2, r, leg)); Check(b.R.Target == 1, "schlaegt, ohne Ziel zu sein");
        net.Inject(1, 0, N(Msg.Deflect, 1, r, leg + 1)); net.Inject(1, 0, N(Msg.Deflect, 1, r, leg - 1)); Check(b.R.Target == 1, "falscher Flug");
        net.Inject(1, 0, N(Msg.Deflect, 1, far, leg)); Check(b.R.Target == 1, "schlaegt aus der Ferne");
        net.Inject(1, 0, N(Msg.Release, 1, r, leg)); Check(b.R.Target == 1 && b.Leg == leg, "laesst los, ohne zu schlagen");
        net.Inject(2, 0, N(Msg.Struck, 1, r, leg)); net.Inject(2, 0, N(Msg.Out, 1, r, leg)); net.Inject(2, 0, N(Msg.Leg, 1, r, leg + 1)); Check(h[1].Alive && b.Leg == leg, "Client spielt Host");
        net.Inject(1, 0, N(Msg.Deflect, 1, fast, leg)); Check(b.R.Target == -1 && b.R.By == 1, "echter Rueckschlag abgelehnt"); Check(b.R.Speed < 25 && b.R.Deflections == 0, "Client bestimmt das Tempo");
        net.Inject(1, 0, N(Msg.Struck, 1, r, leg)); Check(h[1].Alive, "Treffer nach dem Rueckschlag");
        far.Dir = V(1, 0, 0); net.Inject(1, 0, N(Msg.Release, 1, far, leg)); Check(b.Leg == leg, "Rakete springt beim Loslassen");
        r.Dir = V(-1, 0, 0); net.Inject(1, 0, N(Msg.Release, 1, r, leg)); Check(b.Leg == leg + 1 && b.R.Deflections == 1 && b.R.Target != 1, "echtes Loslassen abgelehnt");
    }

    /// The release got lost and arrives half a second later. In the meantime the host's picture has flown on.
    static void LateRelease()
    {
        var net = LaunchAt(0, 1); var h = net.W[0]; net.Run(3); var b = h.Balls[0]; ushort leg = b.Leg; var r = b.R; r.By = 1; r.Target = -1; r.Steer = 5; r.Pos = Eye(h[1].Feet); r.Dir = (Start - r.Pos).NormalizedOr(Ahead);
        net.Dead.Add(1); net.Inject(1, 0, new Note { Kind = Msg.Deflect, Round = 1, Leg = leg, Player = 1, R = r }); net.Run(30); Check(b.R.Target == -1, "Rueckschlag nicht angekommen");
        r.Pos += r.Dir * (r.Speed * 5 * Tuning.Tick); net.Inject(1, 0, new Note { Kind = Msg.Release, Round = 1, Leg = leg, Player = 1, R = r }); Check(b.Leg == leg + 1 && b.R.Deflections == 1, "verspaetetes Loslassen abgelehnt");
    }

    static void OldRound()
    {
        var w = new World(false, 2, T, Hall, 1); w.Add(0, false, V(-10, 0, 0)); w.Add(1, true, V(10, 0, 0));
        var n = new Note { Kind = Msg.Leg, Round = 1, Leg = 1, Player = 1, R = Flight.Spawn(Start, 1, V(10, 0, 0), T) };
        w.Receive(Wire.Write(n), s => true); Check(!w.Balls[0].Active, "Nachricht aus der Runde davor zaehlt"); n.Round = 2; w.Receive(Wire.Write(n), s => true); Check(w.Balls[0].Active && w.Balls[0].Live, "Nachricht der laufenden Runde zaehlt nicht");
    }

    // ---- whole rounds

    /// Rounds with players who are off by 60 ms on average. Returns deflections and hits per number of deflections.
    static (int[] saved, int[] hit, float seconds, float bytes) Rounds(int rounds, int players, int ping, double loss, int rockets, Action<Net> check = null)
    {
        var saved = new int[60]; var hit = new int[60]; long steps = 0, bytes = 0; var gate = new object();
        System.Threading.Tasks.Parallel.For(0, rounds, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, k =>
        {
            var rnd = new Random(1000 + k); double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());
            var ring = Ring(players); Func<int, int, Vec3> walk = (i, t) => ring(i, 0) + V((float)Math.Cos(t * 0.03 + i) * 1.5f, 0, (float)Math.Sin(t * 0.03 + i) * 1.5f);
            var net = new Net(players, players, ping, loss, k, walk); net.Press = Player((s, r) => Middle(r) + (int)Math.Round(Gauss() * 3.6), rnd); var h = net.W[0]; int[] wait = { 30, 90 };
            while (net.T < 12000 && h.Slots.Count(s => s.Alive) > 1)
            {
                int alive = h.Slots.Count(s => s.Alive);
                for (int i = 0; i < rockets; i++) if (!h.Balls[i].Active && (i == 0 || alive >= 5) && --wait[i] <= 0) { h.Launch(i, Start); wait[i] = 60; }
                net.Run(1); if (check != null) lock (gate) check(net);
            }
            int end = net.T; net.Dead.Clear(); net.Run(60);
            lock (gate)
            {
                Check(end < 12000, $"Runde {k} bei {ping} ms haengt"); steps += end; bytes += net.Bytes;
                foreach (var w in net.W) { Check(w.Slots.Where(s => s.Alive).Select(s => s.Id).SequenceEqual(h.Slots.Where(s => s.Alive).Select(s => s.Id)), $"Runde {k} bei {ping} ms: nicht alle sehen denselben Sieger"); Check(w.Balls.All(b => !b.Active), "am Ende fliegt noch eine Rakete"); }
                foreach (var x in net.Log.Where(x => x.world == 0)) { if (x.h.Kind == What.Deflected) saved[Math.Min(59, x.h.Deflections)]++; if (x.h.Kind == What.Out) hit[Math.Min(59, x.h.Deflections)]++; }
            }
        });
        return (saved, hit, steps / 60f / rounds, bytes / (steps / 60f));
    }

    static void SameSkillAtEveryPing()
    {
        var all = new[] { 0, 50, 100, 150 }.Select(ping => (ping, r: Rounds(300, 4, ping, 0.05, 1))).ToList();
        float Quote(int[] s, int[] h, int from, int to) { float a = s.Skip(from).Take(to - from).Sum(), b = h.Skip(from).Take(to - from).Sum(); return a / Math.Max(1, a + b); }
        foreach (var (ping, r) in all) Console.WriteLine($"    {ping,3} ms, 5 % Verlust: zurueckgeschlagen {Quote(r.saved, r.hit, 0, 2):P0} / {Quote(r.saved, r.hit, 2, 5):P0} / {Quote(r.saved, r.hit, 5, 60):P0} (0-1 / 2-4 / ab 5 Rueckschlaegen), Runde {r.seconds:0} s, {r.bytes / 1000:0.0} kB/s zusammen");
        foreach (var (ping, r) in all) foreach (var (a, b) in new[] { (0, 2), (2, 5), (5, 60) }) Near(Quote(r.saved, r.hit, a, b), Quote(all[0].r.saved, all[0].r.hit, a, b), 0.06f, $"Quote bei {ping} ms, {a} bis {b - 1} Rueckschlaege");
    }

    /// Never two owners. And if nobody owns the rocket, it is only for as long as a message needs.
    static void NoRocketGetsLost()
    {
        var orphan = new System.Runtime.CompilerServices.ConditionalWeakTable<Net, int[]>(); int most = 0, longest = 0;
        Rounds(120, 4, 150, 0.05, 1, net =>
        {
            var o = orphan.GetValue(net, _ => new int[1]); int owners = net.W.Count(w => w.Balls[0].Live); most = Math.Max(most, owners);
            o[0] = owners == 0 && net.W[0].Balls[0].Active ? o[0] + 1 : 0; longest = Math.Max(longest, o[0]);
        });
        Console.WriteLine($"    150 ms, 5 % Verlust: hoechstens {most} Besitzer, laengstens {longest / 60f:0.00} s ohne Besitzer");
        Check(most == 1, most + " Besitzer gleichzeitig"); Check(longest > 0 && longest < 75, "Rakete zu lange herrenlos");
    }

    static void TwoRocketsOnline()
    {
        int same = 0, seen = 0;
        var r = Rounds(60, 8, 100, 0.05, 2, net => { var h = net.W[0]; if (!h.Balls[0].Active || !h.Balls[1].Active) return; seen++; if (h.Balls[0].R.Target >= 0 && h.Balls[0].R.Target == h.Balls[1].R.Target && h.Slots.Count(s => s.Alive) > 3) same++; });
        Console.WriteLine($"    8 Spieler, 100 ms: Runde {r.seconds:0} s, {r.bytes / 1000:0.0} kB/s zusammen"); Check(seen > 1000, "zwei Raketen kamen kaum vor: " + seen); Check(same == 0, "zwei Raketen auf dasselbe Ziel: " + same);
    }
}
