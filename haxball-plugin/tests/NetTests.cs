using System;
using System.Collections.Generic;
using System.Linq;
using Scheibenkick.Core;

static partial class Tests
{
    /// Two or more machines with delay, jitter and loss between them. Everything goes through the real message format.
    sealed class Net1
    {
        public readonly Host Host; public readonly List<Guest> Guests = new List<Guest>(); public int Now;
        readonly List<(int at, int to, byte[] data)> _way = new List<(int, int, byte[])>();
        readonly Dictionary<int, int> _newest = new Dictionary<int, int>();
        readonly Random _rnd; readonly int _delay, _jitter; readonly double _loss;
        public Net1(FieldKind kind, int guests, int seed, int delay = 5, int jitter = 2, double loss = 0.05, Action<Params> change = null)
        {
            var p = new Params(); change?.Invoke(p); Host = new Host(p, kind); for (int i = 0; i < guests; i++) Guests.Add(new Guest(p, kind));
            _rnd = new Random(seed); _delay = delay; _jitter = jitter; _loss = loss;
        }
        void Send(int to, byte[] d) { if (_rnd.NextDouble() >= _loss) _way.Add((Now + _delay + _rnd.Next(_jitter + 1), to, d)); }
        readonly List<Moves> _moves = new List<Moves>();

        public void Step()
        {
            Now++;
            foreach (var m in _way.Where(x => x.at <= Now).ToList())
            {
                _way.Remove(m);
                if (m.to < 0) { if (Wire.TryMoves(m.data, _moves)) foreach (var q in _moves) Host.Receive(q); }
                else if (Wire.TrySnap(m.data, out var s)) Guests[m.to].Receive(s);
            }
            Host.Step(); foreach (var g in Guests) g.Step();
            if (Now % 2 != 0) return;                         // 30 messages per second
            var snap = Wire.Snap(Host.Snapshot());
            for (int i = 0; i < Guests.Count; i++)
            {
                Send(i, snap);
                _moves.Clear(); Guests[i].Moves(_moves); if (_moves.Count > 0) Send(-1, Wire.Move(_moves));
            }
        }
    }

    static byte To(Body b, Vec to) { Vec d = to - b.Pos - b.Vel * 10; return d.Length < 4 ? (byte)0 : Input.Towards(d); }

    /// The players of a round appear one after another, each time the host starts anew. The guests must follow at once.
    static void NewHost()
    {
        var p = new Params(); var g = new Guest(p, FieldKind.Classic); g.Own(5);
        var a = new Host(p, FieldKind.Classic); a.Add(3, 0, true); a.Add(5, 1, false); a.Match.Place(a.World);
        for (int i = 0; i < 100; i++) { a.Step(); g.Receive(a.Snapshot()); g.Step(); }
        var b = new Host(p, FieldKind.Classic, a); b.Add(3, 0, true); b.Add(4, 1, true); b.Add(5, 0, false); b.Match.Place(b.World);
        b.Step(); g.Receive(b.Snapshot());
        var me = g.World.Bodies.FirstOrDefault(x => x.Id == 5);
        Check("neuer Host: Mitspieler folgt sofort", g.World.Bodies.Count == 3 && me != null && me.Team == 0);
        Check("neuer Host: eigene Scheibe steht am neuen Platz", me != null && (me.Pos - b.World.Bodies[2].Pos).Length < 0.1f, me == null ? "" : me.Pos.ToString());
        b.Match.Start(b.World); for (int i = 0; i < 4; i++) b.Step(); g.Receive(b.Snapshot()); Check("neuer Host: Anpfiff kommt an", g.Phase == Phase.Kickoff);
    }

    /// A player runs to the right, then nothing more comes from him.
    static void Leaving()
    {
        var p = new Params(); var h = new Host(p, FieldKind.Classic); h.Add(3, 1, true); var b = h.Add(5, 0, false); h.Match.Start(h.World); h.World.Ball.Vel = new Vec(0, 0.5f);
        var g = new World(p, FieldKind.Classic); var me = new Body { Id = 5, Team = 0, Live = true, Pos = b.Pos }; g.Bodies.Add(me);
        for (int i = 1; i <= 40; i++)
        {
            me.In.Dir = Input.Towards(new Vec(0, 1)); var was = new Move { Pos = me.Pos, Vel = me.Vel, Dir = me.In.Dir }; g.Step();
            h.Receive(new Moves { Id = 5, Round = h.Match.Round, Last = (ushort)i, Steps = new[] { was } }); h.Step();
        }
        Check("Funkstille: vorher laeuft die Scheibe", b.Vel.Length > 1.5f, b.Vel.ToString());
        Vec last = b.Pos; for (int i = 0; i < 120; i++) h.Step();
        Check("Funkstille: die Scheibe rollt aus und faehrt nicht fuehrerlos weiter", b.Vel.Length < 0.05f && (b.Pos - last).Length < 85, $"noch {(b.Pos - last).Length:0} Einheiten");
        h.TakeOver(5); Vec at = b.Pos; Check("Mitspieler geht: der Host steuert die Scheibe", b.Live);
        b.In.Dir = Input.Towards(new Vec(1, 0)); for (int i = 0; i < 30; i++) h.Step(); Check("Mitspieler geht: der Bot bewegt sie", b.Pos.X > at.X + 20, b.Pos.ToString());
        h.TakeOver(5); Check("noch einmal uebernehmen aendert nichts", b.In.Dir != 0 && h.World.Bodies.Count == 2);

        // ---- kickoff while a remote player is still running: he waits at his place until his first steps arrive
        h = new Host(p, FieldKind.Classic); h.Add(3, 1, true); b = h.Add(5, 0, false); b.In.Dir = Input.Towards(new Vec(1, 0)); h.Match.Start(h.World); at = b.Pos;
        for (int i = 0; i < 12; i++) h.Step(); Check("nach dem Anstoss laeuft niemand mit der alten Richtung los", (b.Pos - at).Length == 0, b.Pos.ToString());
    }

    static void Net()
    {
        NewHost(); Leaving();
        // ---- one guest runs and dribbles alone. With no delay at all as a reference, then with 80 ms each way.
        foreach (var (name, delay, jitter, loss, mean, jump) in new[] { ("sofort", 0, 0, 0.0, 1.0, 3.0), ("80 ms je Weg, 5 % Verlust", 5, 2, 0.05, 5.0, 20.0), ("150 ms je Weg, 10 % Verlust", 9, 3, 0.1, 8.0, 25.0) })
        {
            var diffs = new List<float>(); var jumps = new List<float>(); int touches = 0, tookOff = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var n = new Net1(FieldKind.Classic, 1, seed, delay, jitter, loss); var g = n.Guests[0]; n.Host.Add(5, 0, false); n.Host.Match.Start(n.Host.World);
                var seenBall = new Dictionary<ushort, Vec>(); Vec was = new Vec(); bool any = false; byte round = 0;
                for (int i = 0; i < 1500; i++)
                {
                    var me = g.Own(5);
                    if (me != null)      // small steps around the ball in a circle, always pushing it a little
                    {
                        double a = i * 0.012; Vec goal = new Vec((float)Math.Cos(a) * 170, (float)Math.Sin(a) * 90), ball = g.World.Ball.Pos;
                        Vec behind = ball - (goal - ball).NormalizedOr(new Vec(1, 0)) * 24; bool well = Vec.Dot((ball - me.Pos).NormalizedOr(new Vec()), (goal - ball).NormalizedOr(new Vec())) > 0.8f;
                        me.In.Dir = i % 5 == 4 ? (byte)0 : To(me, well ? ball : behind);
                        me.In.Kick = false;
                    }
                    n.Step();
                    if (me == null || g.Phase != Phase.Play) { any = false; continue; }
                    if ((g.World.Ball.Pos - me.Pos).Length < 27) touches++;
                    ushort step = Last(g); seenBall[step] = g.ShownBall;
                    var d = n.Host.Snapshot().Discs.First(x => x.Id == 5);
                    if (n.Host.Match.Round == g.Last.Round && seenBall.TryGetValue(d.Seen, out var then)) diffs.Add((then - n.Host.World.Ball.Pos).Length);
                    if (any && round == g.Last.Round) jumps.Add(((g.ShownBall - was) - g.World.Ball.Vel).Length);
                    was = g.ShownBall; any = true; round = g.Last.Round;
                }
                if (n.Host.World.Ball.Pos.Length > 0) tookOff++;
            }
            Check($"Dribbeln, {name}: Ball liegt beim Mitspieler richtig", tookOff == 6 && touches > 1500 && diffs.Count > 3000 && diffs.Average() < mean, $"im Mittel {Avg(diffs):0.0} Einheiten daneben, 99 % unter {Top(diffs):0.0}, {touches} Schritte am Ball");
            Check($"Dribbeln, {name}: kein sichtbarer Sprung", jumps.Count > 3000 && jumps.Max() < jump, $"groesster {(jumps.Count == 0 ? 0 : jumps.Max()):0.0}, 99 % unter {Top(jumps):0.0}");
        }

        // ---- a kick of the guest: seen at once, confirmed by the host, exactly once
        {
            int good = 0, once = 0, shown = 0; double far = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var n = new Net1(FieldKind.Classic, 1, seed); var g = n.Guests[0]; n.Host.Add(5, 0, false); n.Host.Match.Start(n.Host.World); int fired = -1;
                for (int i = 0; i < 400; i++)
                {
                    var me = g.Own(5); if (me != null) { me.In.Dir = To(me, new Vec(-27, 0)); me.In.Kick = me.Pos.X > -28 && i > 150; }
                    n.Step();
                    if (fired < 0 && me != null && me.Fired) { fired = i; if (g.World.Ball.Vel.X > 4) shown++; }
                    if (fired >= 0 && i == fired + 60) { far += (g.ShownBall - n.Host.World.Ball.Pos).Length / 20; break; }
                }
                if (n.Host.World.Ball.Pos.X > 100) good++;
                if (n.Host.World.Bodies[0].Kicks == 1) once++;
            }
            Check("Schuss des Mitspielers: sofort sichtbar", shown == 20, shown + " von 20");
            Check("Schuss des Mitspielers: kommt beim Host an, genau einmal", good == 20 && once == 20, $"{good} / {once} von 20");
        }

        // ---- two players press on the same ball, one of them the host
        {
            var diffs = new List<float>(); var jumps = new List<float>(); int press = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var n = new Net1(FieldKind.Classic, 1, seed); var g = n.Guests[0]; var rnd = new Random(seed); var h = n.Host.Add(1, 1, true); n.Host.Add(5, 0, false); n.Host.Match.Start(n.Host.World);
                Vec was = new Vec(); bool any = false; byte round = 0; var seen = new Dictionary<ushort, Vec>();
                for (int i = 0; i < 900; i++)
                {
                    var me = g.Own(5); if (me != null) { me.In.Dir = To(me, g.World.Ball.Pos + g.World.Ball.Vel * 5); me.In.Kick = i % 50 == rnd.Next(50); }
                    h.In.Dir = To(h, n.Host.World.Ball.Pos + n.Host.World.Ball.Vel * 5); h.In.Kick = i % 50 == rnd.Next(50);
                    n.Step(); if (me == null || g.Phase != Phase.Play) { any = false; continue; }
                    if ((h.Pos - n.Host.World.Ball.Pos).Length < 28 && (n.Host.World.Bodies[1].Pos - n.Host.World.Ball.Pos).Length < 28) press++;
                    seen[Last(g)] = g.ShownBall; var d = n.Host.Snapshot().Discs.First(x => x.Id == 5);
                    if (n.Host.Match.Round == g.Last.Round && seen.TryGetValue(d.Seen, out var then)) diffs.Add((then - n.Host.World.Ball.Pos).Length);
                    if (any && round == g.Last.Round) jumps.Add(((g.ShownBall - was) - g.World.Ball.Vel).Length);
                    was = g.ShownBall; any = true; round = g.Last.Round;
                }
            }
            Check("Pressball Host gegen Mitspieler: 95 % der Zeit weniger als eine Scheibenbreite daneben", press > 300 && diffs.Count > 3000 && Top(diffs, 0.95) < 30, $"im Mittel {Avg(diffs):0.0}, 95 % unter {Top(diffs, 0.95):0.0}, {press} Schritte Pressball");
            Check("Pressball: 99 % der Bilder ohne Sprung ueber 20", jumps.Count > 3000 && Top(jumps) < 20, $"99 % unter {Top(jumps):0.0}, groesster {(jumps.Count == 0 ? 0 : jumps.Max()):0.0}");
        }

        // ---- two guests press on the same ball: both see almost the same, and shoot at the same time
        {
            var apart = new List<float>(); var jumps = new List<float>(); int kicks = 0, counted = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var n = new Net1(FieldKind.Classic, 2, seed); var rnd = new Random(seed); n.Host.Add(5, 0, false); n.Host.Add(6, 1, false); n.Host.Match.Start(n.Host.World);
                var was = new Vec[2]; var ok = new bool[2]; byte round = 0; var pressed = new bool[2];
                for (int i = 0; i < 900; i++)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        var g = n.Guests[k]; var me = g.Own(5 + k); if (me == null) continue;
                        if (i % 30 == 0) pressed[k] = rnd.Next(2) == 0;
                        me.In.Dir = To(me, g.World.Ball.Pos + g.World.Ball.Vel * 5); me.In.Kick = pressed[k] && i % 30 < 20;
                    }
                    n.Step();
                    for (int k = 0; k < 2; k++)
                    {
                        var g = n.Guests[k]; var me = g.Own(5 + k); if (me != null && me.Fired) kicks++;
                        if (me == null || g.Phase != Phase.Play) { ok[k] = false; continue; }
                        if (ok[k] && round == g.Last.Round) jumps.Add((g.ShownBall - was[k] - g.World.Ball.Vel).Length);
                        was[k] = g.ShownBall; ok[k] = true; round = g.Last.Round;
                    }
                    if (ok[0] && ok[1]) apart.Add((n.Guests[0].ShownBall - n.Guests[1].ShownBall).Length);
                }
                counted += n.Host.World.Bodies.Sum(b => b.Kicks);
            }
            Check("Pressball zweier Mitspieler: 99 % der Bilder ohne Sprung ueber 20", jumps.Count > 3000 && Top(jumps) < 20, $"99 % unter {Top(jumps):0.0}; beide sehen den Ball im Mittel {Avg(apart):0.0} auseinander, 95 % unter {Top(apart, 0.95):0.0}");
            Check("Schuesse zweier Mitspieler: mindestens 85 % zaehlen auch beim Host", kicks > 50 && counted >= kicks * 0.85 && counted <= kicks * 1.02, $"{counted} von {kicks}");
        }

        // ---- whole game with 8 machines: all see the same score, everybody returns to his place, foreign discs run smoothly
        {
            var n = new Net1(FieldKind.Big, 7, 42); var bots = new List<Bot>(); var match = n.Host.Match; var g0 = n.Guests[0];
            for (int i = 0; i < 8; i++) { n.Host.Add(i, i % 2, i == 0); bots.Add(new Bot(i)); }
            match.Start(n.Host.World); int wrong = 0, steps = 0, away = 0, starts = 0; var other = new List<float>(); Vec last = new Vec(); byte round = 0; bool lastOk = false;
            while (match.Phase != Phase.Over && steps++ < 60 * 200)
            {
                n.Host.World.Bodies[0].In = bots[0].Think(n.Host.World, match, n.Host.World.Bodies[0]);
                for (int i = 1; i < 8; i++) { var g = n.Guests[i - 1]; var me = g.Own(i); if (me != null) me.In = bots[i].Think(g.World, new Match(g.World.P) { Round = g.Last.Round, Phase = g.Phase }, me); }
                n.Step();
                foreach (var b in n.Host.World.Bodies) if (!b.Pos.IsFinite) wrong++;
                if (g0.Last == null) continue;
                if (g0.Last.Round != round) { round = g0.Last.Round; starts++; if (Math.Abs(g0.Own(1).Pos.X - 350) > 3) away++; lastOk = false; }
                var o = g0.World.Bodies.FirstOrDefault(b => b.Id == 4); if (o == null) continue;
                Vec at = g0.Shown(o); if (lastOk && g0.Phase == Phase.Play) other.Add((at - last - o.Vel).Length); last = at; lastOk = true;
            }
            for (int i = 0; i < 40; i++) n.Step();
            Check("ganze Partie mit 8 Rechnern: am Ende ueberall derselbe Stand", steps < 60 * 200 && wrong == 0 && n.Guests.All(g => g.Phase == Phase.Over && g.Last.ScoreA == match.Score[0] && g.Last.ScoreB == match.Score[1] && g.Last.Team == match.Team), $"{match.Score[0]}:{match.Score[1]} nach {steps / 60} s");
            Check("nach jedem Tor steht jeder wieder am Startplatz", starts == match.Round && starts > 0 && away == 0, $"{starts} Anstoesse, {away} falsch");
            Check("fremde Scheiben laufen ruhig", other.Count > 3000 && Top(other) < 5, $"99 % unter {Top(other):0.0}");
        }

        // ---- connection breaks off for a second
        {
            var n = new Net1(FieldKind.Classic, 1, 1, 5, 2, 0); var b = n.Host.Add(5, 0, false); n.Host.Match.Start(n.Host.World); var g = n.Guests[0];
            for (int i = 0; i < 120; i++) { var me = g.Own(5); if (me != null) me.In.Dir = Up; n.Step(); }
            for (int i = 0; i < 60; i++) n.Host.Step();
            for (int i = 0; i < 60; i++) { g.Own(5).In.Dir = Left; g.Step(); }
            for (int i = 0; i < 60; i++) n.Step();
            var own = g.Own(5);
            Check("nach einer Sekunde Funkstille passt der Platz wieder", own != null && (own.Pos - b.Pos).Length < 45, own == null ? "" : $"{own.Pos} / {b.Pos}");
        }
    }

    static ushort Last(Guest g) { var l = new List<Moves>(); g.Moves(l); return l.Count == 0 ? (ushort)0 : l[0].Last; }
    static float Avg(List<float> v) => v.Count == 0 ? 0 : v.Average();
    static float Top(List<float> v, double share = 0.99) => v.Count == 0 ? 0 : v.OrderBy(x => x).ElementAt((int)(v.Count * share));
}
