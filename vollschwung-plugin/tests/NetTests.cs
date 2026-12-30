using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Vollschwung.Core;

static partial class Tests
{
    sealed class Machine { public World W; public int Number, Offset; public Dictionary<Slot, Bot> Bots = new Dictionary<Slot, Bot>(); public Dictionary<int, double> LastArrival = new Dictionary<int, double>(); }
    sealed class Packet { public double At; public int From, To, Order; public byte[] Data; }

    sealed class NetResult
    {
        public int Frames, Same, Hits, Lost, Clashes, Outs, FalseAlarms, Refused, Corrections; public bool Agree, Finished; public List<float> Apart = new List<float>(), Jumps = new List<float>(); public float WaitLongest; public string Why = "";
    }

    /// Several machines in one program. ping: one way in ms from a guest to the host, plus random delay; unreliable messages get lost now and then.
    static NetResult Online(int players, int machines, float delay, float jitter, float loss, int seed, bool leave = false)
    {
        var rnd = new Random(seed); var all = new List<Machine>(); var wire = new List<Packet>(); double now = 0; int order = 0; var r = new NetResult();
        for (int m = 0; m < machines; m++)
        {
            var x = new Machine { Number = m, Offset = m == 0 ? 0 : rnd.Next(-1, 2) };
            x.W = new World(m == 0, 3, new Tuning(), Arena.For(players), 1000 + x.Offset);
            for (short i = 0; i < players; i++) { bool mine = (i < machines ? i : 0) == m; var s = x.W.Add(i, mine, x.W.Arena.Spawn(i, players)); if (mine) x.Bots[s] = new Bot(Skill.Hard, seed * 100 + i); }
            x.W.Send = (d, reliable) =>
            {
                for (int to = 0; to < machines; to++)
                {
                    if (to == x.Number || x.Number != 0 && to != 0) continue;
                    if (!reliable && rnd.NextDouble() < loss) continue;
                    double at = now + delay + rnd.NextDouble() * jitter + (reliable && rnd.NextDouble() < loss ? 2 * delay + 30 : 0);          // a lost reliable one is sent again
                    if (reliable) { x.LastArrival.TryGetValue(to, out double last); at = Math.Max(at, last); x.LastArrival[to] = at; }
                    wire.Add(new Packet { At = at, From = x.Number, To = to, Data = d, Order = order++ });
                }
            };
            all.Add(x);
        }
        var host = all[0].W; host.Begin();
        var revs = new List<int[]>(); var shown = new List<(short, byte, int)>(); var when = new List<int>(); var clash = new List<(short, int)>(); var counted = new HashSet<(short, byte, int)>(); int end = -1; var struck = new Dictionary<(int, int), int>();
        for (int f = 1; f < 95 * 60; f++)
        {
            now = f * 1000.0 / 60;
            foreach (var p in wire.Where(p => p.At <= now).OrderBy(p => p.At).ThenBy(p => p.Order).ToList())
            {
                wire.Remove(p);
                if (p.To < all.Count) all[p.To].W.Receive(p.Data, s => (s.Id < machines ? s.Id : 0) == p.From);
            }
            if (leave && f == 240 && machines > 2)
            {
                all.RemoveAt(machines - 1);                                                    // pulls the plug
                foreach (var x in all) x.W.Remove(x.W[machines - 1]);
            }
            foreach (var x in all)
            {
                x.W.RunTo(1000 + f + x.Offset, s => x.Bots.TryGetValue(s, out var b) ? b.Think(x.W, s) : None);
                while (x.W.Events.Count > 0)
                {
                    var e = x.W.Events.Dequeue();
                    if (e.Kind == What.Hit && x.W[e.Player]?.Mine == true && !shown.Contains((e.Player, e.State.Swing, f / 600))) { shown.Add((e.Player, e.State.Swing, f / 600)); when.Add(f); }
                    if (e.Kind == What.Clash && x.Number == 0) { r.Clashes++; foreach (var s in x.W.Slots) if ((e.State.Taken & Ball.Bit(s.Id)) != 0) clash.Add((s.Id, f)); }
                    if (e.Kind == What.Hit && x.Number == 0) for (int q = -1; q < 2; q++) counted.Add((e.Player, e.State.Swing, f / 600 + q));
                    if (e.Kind == What.Out && x.Number == 0) r.Outs++;
                    if (e.Kind == What.Struck) struck[(x.Number, e.Player)] = f;
                }
                foreach (var s in x.W.Slots) if (struck.TryGetValue((x.Number, s.Id), out int since))
                {
                    if (s.F.State != St.Struck && s.Alive) { r.FalseAlarms++; struck.Remove((x.Number, s.Id)); }
                    else if (!s.Alive) { r.WaitLongest = Math.Max(r.WaitLongest, (f - since) / 60f); struck.Remove((x.Number, s.Id)); }
                }
            }
            r.Frames++;
            bool same = all.All(x => Enumerable.Range(0, 2).All(i => (x.W.Balls[i].Last?.Id ?? 0) == (host.Balls[i].Last?.Id ?? 0)));
            if (same)
            {
                r.Same++;
                if (all.All(x => x.W.Balls.All(b => !b.Held)))
                    foreach (var x in all.Skip(1)) for (int i = 0; i < 2; i++) if (host.Balls[i].Active && x.Offset == 0 && x.W.Balls[i].Struck == null && host.Balls[i].Struck == null) r.Apart.Add((x.W.Balls[i].Now.Pos - host.Balls[i].Now.Pos).Length);
            }
            // Nobody may be left behind for good: what the host decided 1.5 s ago must have arrived.
            revs.Add(new[] { host.Balls[0].Rev, host.Balls[1].Rev });
            if (f > 90) foreach (var x in all) for (int i = 0; i < 2; i++) if (x.W.Balls[i].Rev < revs[f - 91][i] && r.Why == "") r.Why = $"Bild {f}: Rechner {x.Number} haengt hinterher";
            if (host.Alive < 2 && end < 0) { host.Stop(); end = f + 90; }
            if (f == end) break;
        }
        r.Hits = shown.Count; for (int i = 0; i < shown.Count; i++) if (!counted.Contains(shown[i]) && !clash.Any(c => c.Item1 == shown[i].Item1 && Math.Abs(c.Item2 - when[i]) < 60)) r.Lost++;
        r.Finished = host.Alive < 2;
        r.Refused = host.Refused; r.Corrections = all.Sum(x => x.W.Corrections);
        r.Agree = all.All(x => x.W.Slots.All(s => s.Alive == host[s.Id].Alive));
        return r;
    }

    static void NetTests()
    {
        var gone = new NetResult[24];
        Parallel.For(0, gone.Length, i => gone[i] = Online(5, 4, 50, 20, 0.02f, i + 500, true));
        Check("Ein Rechner verlaesst das Spiel mittendrin", gone.All(x => x.Agree && x.Why == "") && gone.Count(x => x.Finished) > 20, $"{gone.Count(x => x.Finished)} von 24 Runden beendet {gone.FirstOrDefault(x => x.Why != "")?.Why}");
        foreach (var (delay, jitter, loss) in new[] { (0f, 0f, 0f), (25f, 10f, 0.01f), (50f, 20f, 0.02f), (100f, 30f, 0.03f), (200f, 60f, 0.05f) })
            foreach (var (players, machines) in new[] { (2, 2), (4, 4), (8, 5) })
            {
                var g = new NetResult[24];
                Parallel.For(0, g.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i => g[i] = Online(players, machines, delay, jitter, loss, i + 1));
                var apart = g.SelectMany(x => x.Apart);
                float hits = g.Sum(x => x.Hits), frames = g.Sum(x => x.Frames);
                bool ok = g.All(x => x.Agree && x.Why == "") && Part(apart, .99) < 1;
                Check($"{delay:0} ms einfach, {machines} Rechner, {players} Spieler", ok,
                    $"gleiche Bahn {100 * g.Sum(x => x.Same) / frames:0} % der Zeit, Abstand dabei 99 % unter {Part(apart, .99):0.0}, Schlaege {hits:0}, am Ende verloren {100 * g.Sum(x => x.Lost) / hits:0.0} %, Zusammenstoesse {g.Sum(x => x.Clashes)}, neu gemeldet {100 * g.Sum(x => x.Refused) / hits:0} %, Fehlalarme {g.Sum(x => x.FalseAlarms)} bei {g.Sum(x => x.Outs)} Aus, laengstes Warten {g.Max(x => x.WaitLongest):0.00} s, uneinig {g.Count(x => !x.Agree)}, ohne Ende {g.Count(x => !x.Finished)} {g.FirstOrDefault(x => x.Why != "")?.Why}");
            }
    }
}
