using System;
using System.Collections.Generic;
using System.Linq;
using Pfeilhagel.Core;

static partial class Tests
{
    static void Messages()
    {
        var p = new Params(); p[P.Run] = 11; Check("Einstellungen kommen heil an", Wire.TrySetup(Wire.Setup(p), out var q) && q.SameAs(p));
        var n = new Note { Kind = Ev.Died, Round = 7, X = 1, Y = 2, Who = 3, By = -1, Key = 0x38001, Pos = new Vec(1.5f, 2.25f), A = 12.5f }; Check("Ereignis kommt heil an", Wire.TryEvent(Wire.Event(n), out var m) && m.Equals(n));
        var s = new State { Round = 3, Phase = 2, Seq = 65000, Time = 500, Total = 90, Last = true }; s.All.Add(new ArcherState { Id = 5, Pos = new Vec(41.9f, 23.9f), Vel = new Vec(-30, 28), Flags = 0x155, AimDir = 6, Arrows = 5, Bombs = 2, Face = -1, Score = -3 });
        bool ok = Wire.TryState(Wire.Put(s), out var g); var a = ok ? g.All[0] : default; Check("Zustand kommt heil an", ok && g.Seq == 65000 && g.Last && a.Flags == 0x155 && a.Arrows == 5 && a.Bombs == 2 && a.Score == -3 && a.Face == -1 && Math.Abs(a.Pos.X - 41.9f) < 0.01f && Math.Abs(a.Vel.X + 30) < 0.01f);
        var stock = new List<Stocked> { new Stocked { Key = 77, Pos = new Vec(3, 4), Angle = 90, Bomb = true, Owner = 2 } }; var back = new List<Stocked>(); Check("Liste der Pfeile kommt heil an", Wire.TryStock(Wire.Stock(9, stock), out byte round, back) && round == 9 && back.Count == 1 && back[0].Key == 77 && back[0].Bomb);
        var all = new[] { Wire.Setup(p), Wire.Event(n), Wire.Put(s), Wire.Stock(9, stock), Wire.Hello() }; var r = new Random(1); int thrown = 0; var w = new World(false, p, 1); w.Add(5, true); w.Add(3, false); var h = new World(true, p, 1); h.Add(5, true); h.Add(3, false); h.Start();
        for (int i = 0; i < 40000; i++)
        {
            var d = (byte[])all[r.Next(all.Length)].Clone(); if (r.Next(3) == 0) Array.Resize(ref d, r.Next(d.Length + 4)); for (int k = r.Next(1, 6); k > 0 && d.Length > 2; k--) d[r.Next(2, d.Length)] = (byte)r.Next(256);
            try { Wire.ReadHeader(d, out _, out _); Wire.TrySetup(d, out _); w.Receive(d, x => true); h.Receive(d, x => true); w.Step(x => default); if (i % 50 == 0) h.Step(x => default); } catch (Exception e) { if (thrown++ == 0) Console.WriteLine(e); }
        }
        Check("40000 kaputte Nachrichten: keine Ausnahme", thrown == 0, thrown.ToString());
    }

    /// Several machines with delay, jitter and loss. Everything goes through the real message format. Reliable messages arrive late, but in order.
    sealed class Wires
    {
        public readonly World[] W; readonly List<(int at, int from, int to, byte[] d)> _way = new List<(int, int, int, byte[])>(); readonly Dictionary<(int, int), int> _last = new Dictionary<(int, int), int>(); readonly Random _r; public int Now, Bytes; readonly int[] _owner;
        public Wires(int machines, int players, int seed, int delay, double loss, Params p)
        {
            _r = new Random(seed); _owner = Enumerable.Range(0, players).Select(i => i % machines).ToArray(); W = new World[machines];
            for (int m = 0; m < machines; m++)
            {
                int me = m; W[m] = new World(m == 0, p, seed); for (int i = 0; i < players; i++) W[m].Add((short)(i + 1), _owner[i] == m);
                W[m].Send = (d, reliable) => { for (int to = 0; to < machines; to++) if (me == 0 ? to != 0 : to == 0) Post(me, to, d, reliable, delay, loss); };
            }
        }
        void Post(int from, int to, byte[] d, bool reliable, int delay, double loss)
        {
            Bytes += d.Length; int at = Now + delay + (delay == 0 ? 0 : _r.Next(3));
            if (reliable) { while (_r.NextDouble() < loss) at += 2 * delay + 6; if (_last.TryGetValue((from, to), out int l)) at = Math.Max(at, l); _last[(from, to)] = at; }
            else if (_r.NextDouble() < loss) return;
            _way.Add((at, from, to, d));
        }
        public void Step(Func<World, Slot, Input> read)
        {
            Now++; var due = _way.Where(x => x.at <= Now).ToList(); _way.RemoveAll(x => x.at <= Now);
            foreach (var x in due) W[x.to].Receive(x.d, s => _owner[s.Id - 1] == x.from);
            foreach (var w in W) w.Step(s => read(w, s));
        }
    }

    static readonly Dictionary<int, double> Quote = new Dictionary<int, double>();

    static void Net(int delay, double loss)
    {
        int ms = delay * 1000 / 60, rounds = 0, twice = 0, wrongCount = 0, apart = 0, checks = 0, scores = 0, worstLoose = 0; long bytes = 0, steps = 0;
        for (int game = 0; game < 6; game++)
        {
            var p = new Params(); p[P.Pods] = game % 2; var n = new Wires(4, 8, game, delay, loss, p); var bots = new Dictionary<(World, int), Bot>(); foreach (var w in n.W) foreach (var s in w.Slots) if (s.Mine) bots[(w, s.Id)] = new Bot(game * 50 + s.Id, 1);
            n.W[0].Start(); var dead = new HashSet<(byte, int)>(); int quiet = 0;
            for (int i = 0; i < 12000 && n.W[0].Phase != World.Phases.Over; i++)
            {
                n.Step((w, s) => bots[(w, s.Id)].Think(w, s)); steps++; var host = n.W[0];
                foreach (var w in n.W) while (w.Events.Count > 0) { var e = w.Events.Dequeue(); if (w == host && e.Kind == What.Died && !dead.Add((w.Round, e.Who))) twice++; }
                quiet = host.Phase == World.Phases.Table ? quiet + 1 : 0; if (quiet != 80) continue;
                // everything has arrived now: compare all machines
                rounds++; checks++; int real = host.Arrows.Count + host.Slots.Sum(s => s.Alive ? s.Quiver : 0);
                if (game % 2 == 0) { int start = host.Slots.Sum(s => _given.TryGetValue((game, host.Round, s.Id), out int x) ? x : 0); if (start > 0 && real != start) { wrongCount++; worstLoose = Math.Max(worstLoose, Math.Abs(real - start)); } }
                foreach (var w in n.W.Skip(1)) { if (!w.Arrows.Select(a => a.Key).OrderBy(k => k).SequenceEqual(host.Arrows.Select(a => a.Key).OrderBy(k => k)) || w.Slots.Any(s => s.Alive != host[s.Id].Alive)) { apart++; if (_where) Console.WriteLine($"   Spiel {game} Runde {host.Round}/{w.Round}: zu viel [{string.Join(" ", w.Arrows.Where(a => !host.Arrows.Any(b => b.Key == a.Key)).Select(a => $"{a.Key:X} {a.Pos} steckt {a.Stuck} lose {a.Loose} Alter {a.Age}"))}] fehlt [{string.Join(" ", host.Arrows.Where(a => !w.Arrows.Any(b => b.Key == a.Key)).Select(a => $"{a.Key:X} {a.Pos} steckt {a.Stuck} lose {a.Loose} Alter {a.Age} an {a.HeldAt}"))}] leben {string.Join(",", w.Slots.Where(s => s.Alive != host[s.Id].Alive).Select(s => s.Id))}"); } if (w.Slots.Any(s => s.Score != host[s.Id].Score)) scores++; }
            }
            bytes += n.Bytes;
        }
        Check($"{ms} ms je Weg, {loss * 100:0} % Verlust: niemand stirbt doppelt", twice == 0, $"{rounds} Runden, {twice} Mal; {bytes * 60 / steps / 1000} kB/s insgesamt"); Check($"{ms} ms: Pfeile und Lebende nach jeder Runde auf allen Rechnern gleich", apart == 0 && rounds > 20, $"{apart} von {3 * checks} Vergleichen verschieden"); Check($"{ms} ms: Punkte ueberall gleich", scores == 0, scores.ToString());
        Arrowcount(ms, delay, loss); Quota(ms, delay, loss);
    }
    static readonly Dictionary<(int, byte, short), int> _given = new Dictionary<(int, byte, short), int>();

    /// No bombs, no pods: the number of arrows must never change, whoever shoots, catches, picks up or dies.
    static void Arrowcount(int ms, int delay, double loss)
    {
        int bad = 0, seen = 0, most = 0;
        for (int game = 0; game < 4; game++)
        {
            var p = new Params(); p[P.Pods] = 0; var n = new Wires(4, 8, 90 + game, delay, loss, p); var bots = new Dictionary<(World, int), Bot>(); foreach (var w in n.W) foreach (var s in w.Slots) if (s.Mine) bots[(w, s.Id)] = new Bot(game * 70 + s.Id, 1);
            n.W[0].Start(); int start = 0, quiet = 0; byte round = 0; var host = n.W[0];
            for (int i = 0; i < 9000 && host.Phase != World.Phases.Over; i++)
            {
                if (host.Round != round) { round = host.Round; start = host.Slots.Sum(s => s.Arrows); }
                n.Step((w, s) => bots[(w, s.Id)].Think(w, s)); quiet = host.Phase == World.Phases.Table ? quiet + 1 : 0; if (quiet != 80) continue;
                int real = host.Arrows.Count + host.Slots.Sum(s => s.Alive ? s.Quiver : 0); seen++; if (real != start) { bad++; most = Math.Max(most, Math.Abs(real - start)); }
            }
        }
        Check($"{ms} ms: Zahl der Pfeile stimmt nach jeder Runde", bad == 0 && seen > 12, $"{bad} von {seen} Runden falsch, hoechstens {most} daneben");
    }

    /// The same person reacts equally fast at any ping. Does he catch equally often? 0.42 s of flight, reaction 0.25 s with some spread.
    static void Quota(int ms, int delay, double loss)
    {
        var hall = Hall(); int caught = 0, all = 400; var r = new Random(5); var p = new Params(); p[P.Pods] = 0; p[P.FrostFrom] = 120;
        for (int k = 0; k < all; k++)
        {
            var n = new Wires(3, 3, k, delay, loss, p); n.W[0].Start(); int guard = 0; while (n.W.Any(w => w.Phase != World.Phases.Fight) && guard++ < 400) n.Step((w, s) => default);
            foreach (var w in n.W) { w.Level = hall; w.Arrows.Clear(); w[2].A = Stand(hall, p, 5); w[3].A = Stand(hall, p, 14.5f); w[1].A = Stand(hall, p, 34); w[2].Shield = w[3].Shield = false; }
            int saw = -1, wait = (int)Math.Round(17 + (r.NextDouble() + r.NextDouble() - 1) * 10);
            for (int i = 0; i < 90 + 6 * delay && n.W[2][3].Alive; i++)
            {
                if (saw < 0 && n.W[2].Arrows.Any(a => a.Owner == 2)) saw = i;
                n.Step((w, s) => s.Id == 2 && w == n.W[1] ? new Input { Shoot = i < 4 } : s.Id == 3 && w == n.W[2] ? new Input { Dodge = saw >= 0 && i >= saw + wait - 1 && i < saw + wait + 3 } : default);
            }
            for (int i = 0; i < 4 * delay + 40; i++) n.Step((w, s) => default);
            if (n.W[2][3].Alive && n.W[2][3].Arrows >= 4) caught++;
        }
        double q = 100.0 * caught / all; Check($"{ms} ms: Fangquote bei gleicher Reaktion wie ohne Verzoegerung (hoechstens 3 Punkte Unterschied)", Math.Abs(q - Base()) <= 3, $"{q:0.0} %, ohne Netz {Base():0.0} %");
    }

    static double _base = -1;
    static double Base()
    {
        if (_base >= 0) return _base; var hall = Hall(); var r = new Random(5); var p = new Params(); p[P.Pods] = 0; p[P.FrostFrom] = 120; int caught = 0, all = 400;
        for (int k = 0; k < all; k++)
        {
            var w = new World(true, p, k); w.Add(2, true); w.Add(3, true); w.Start(); while (w.Phase != World.Phases.Fight) w.Step(s => default); w.Level = hall; w[2].A = Stand(hall, p, 5); w[3].A = Stand(hall, p, 14.5f);
            int saw = -1, wait = (int)Math.Round(17 + (r.NextDouble() + r.NextDouble() - 1) * 10); for (int i = 0; i < 90 && w[3].Alive; i++) { if (saw < 0 && w.Arrows.Count > 0) saw = i; w.Step(s => s.Id == 2 ? new Input { Shoot = i < 4 } : new Input { Dodge = saw >= 0 && i >= saw + wait - 1 && i < saw + wait + 3 }); }
            if (w[3].Alive && w[3].Arrows >= 4) caught++;
        }
        return _base = 100.0 * caught / all;
    }

    static void Leaving()
    {
        var p = new Params(); p[P.Pods] = 0; p[P.FrostFrom] = 5; p[P.FrostTime] = 5; var n = new Wires(2, 2, 1, 3, 0, p); n.W[0].Start(); for (int i = 0; i < 150; i++) n.Step((w, s) => default);
        var h = n.W[0]; int steps = 0; while (h.Phase == World.Phases.Fight && steps++ < 900) h.Step(s => default);
        Check("Antwortet ein Rechner nicht mehr, endet die Runde trotzdem", h.Phase != World.Phases.Fight, $"nach {steps / 60f:0.0} s");
        h.Remove(h[2]); for (int i = 0; i < 600; i++) h.Step(s => default); Check("Mitspieler geht: Spiel laeuft weiter", h.Slots.Count == 1);
    }
}
