using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Farbflucht.Core;

/// Step 8: what real lines do and an even one does not. Nothing arrives for a while, then everything at once.
static partial class Tests
{
    static void Outages()
    {
        foreach (var (name, from, to, every) in new[] { ("kurze Aussetzer, 0,2 bis 0,5 s", 12, 30, 240), ("lange Aussetzer, 0,5 bis 0,9 s", 30, 54, 360), ("sehr lange, 1 bis 2 s", 60, 120, 600) })
        {
            const int games = 16; var back = new int[games]; var leaps = new int[games]; var worst = new int[games]; var after = new int[games]; var outs = new int[games]; var over = new bool[games]; var same = new bool[games]; var starts = new int[games]; var one = new int[games]; var rounds = new int[games]; var unseen = new int[games]; var by = new int[games];
            Parallel.For(0, games, k =>
            {
                var n = new Net(3, new[] { 0, 1, 2 }, 40, .01, 70 + k, (P.BotReaction, .2), (P.BotSlip, .03)); var rnd = new Random(k);
                int next = 60, until = 0; var tick = new int[2]; var round = new int[2]; var jumped = new[] { -999, -999 }; var alive = new bool[2]; var falls = n.Guests.Select(g => new Falls(Course, g.Par)).ToArray();
                for (int t = 0; t < 60 * 400 && !n.AllOver; t++)
                {
                    if (t >= next) { until = t + rnd.Next(from, to + 1); next = until + rnd.Next(every / 2, every * 3 / 2); starts[k]++; n.Hold(1, until - t); }
                    n.Step();
                    for (int m = 0; m < 2; m++)
                    {
                        var g = n.Guests[m]; int d = g.Tick - tick[m]; bool now = g.Runners[m + 1].Alive;
                        if (g.Round == round[m] && g.Phase == Phase.Running && tick[m] > 0)
                        {
                            if (d < 0) { back[k]++; worst[k] = Math.Min(worst[k], d); }
                            if (d > 2) { leaps[k]++; jumped[m] = t; }
                            if (alive[m] && !now) { outs[k]++; if (m == 0) one[k]++; if (t - jumped[m] < 30) after[k]++; }
                        }
                        falls[m].Look(g, m + 1, out _);
                        tick[m] = g.Tick; round[m] = g.Round; alive[m] = now;
                    }
                }
                by[k] = falls.Sum(f => f.Taken); unseen[k] = falls.Sum(f => f.Unseen); over[k] = n.AllOver; rounds[k] = n.Seen[0].Count; same[k] = n.Seen[1].SequenceEqual(n.Seen[0]) && n.Seen[2].SequenceEqual(n.Seen[0]);
            });
            Say($"{name}: {starts.Sum()} Aussetzer; Uhr springt {back.Sum()} mal zurueck (hoechstens {-worst.Min()} Schritte) und {leaps.Sum()} mal vor; {outs.Sum()} mal raus in {rounds.Sum()} Runden (davon {one.Sum()} mal der mit Aussetzern), davon {after.Sum()} kurz nach einem Sprung; {by.Sum()} mal verschwand der Balken unter den Fuessen, {unseen.Sum()} mal ungesehen; fertig {over.Count(x => x)}, gleiche Sieger {same.Count(x => x)} von {games}");
            Check(back.Sum() == 0, name + ": die Uhr eines Gastes laeuft zurueck"); Check(leaps.Sum() == 0 && unseen.Sum() == 0, name + ": ein Balken verschwindet, ohne dass man es sehen konnte"); Check(over.All(x => x) && same.All(x => x), name + ": Spiel wird nicht fertig oder endet ungleich");
        }
    }

    /// The reasons in the log must be right, otherwise they prove nothing.
    static void FallReasons()
    {
        var par = new Params(); var sim = new Sim(Course, par);
        Fall One(Func<Race, Keys> keys, Action<Race> before = null, bool remote = false)
        {
            var race = new Race(sim, 2, new bool[2], 1, new[] { false, remote }); race.Go(); int who = remote ? 1 : 0; var falls = new Falls(Course, par); falls.Look(race, who, out _);
            for (int n = 0; n < 60 * 60; n++) { before?.Invoke(race); race.Step(new[] { keys(race), new Keys { Dir = race.Tick < 300 ? 1 : 0 } }); if (falls.Look(race, who, out var f)) return f; }
            Check(false, $"niemand raus, Figur bei {race.Runners[who].X:0.0} {race.Runners[who].Y:0.0}, Treffer {race.Runners[who].HitNo}, Runde {race.Round}"); return default;
        }
        // Puts the figure on a bar of the grid and moves the picture along.
        void On(Race r, double x, double y) { if (r.Tick == 1) { r.Runners[0].X = x; r.Runners[0].Y = y; r.Runners[0].Grounded = true; r.Runners[0].Vx = r.Runners[0].Vy = 0; } }
        var stands = One(r => new Keys(), r => On(r, 70, 2.8)); Check(stands.Why == Why.Colour && stands.Bar == Hue.Purple && stands.Skipped <= 1 && !stands.Hit, "steht auf Lila: " + stands);
        var walks = One(r => new Keys { Dir = 1 }, r => On(r, 66.5, 0)); Check(walks.Why == Why.Edge && !walks.Hit, "laeuft vom schwarzen Balken: " + walks);
        var jumps = One(r => new Keys { Dir = r.Tick > 1 && r.Runners[0].X < 69 ? 1 : 0, Jump = r.Runners[0].Grounded && r.Runners[0].X > 67.8 }, r => On(r, 66.5, 0)); Check(jumps.Why == Why.Jump, "springt daneben: " + jumps);
        var hit = One(r => new Keys(), r => { On(r, 68, 0); if (r.Tick == 330) { r.Runners[0].HitNo++; r.Runners[0].HitHow = Sim.How(Slap.Side, 1); sim.Hit(ref r.Runners[0], r.Runners[0].HitHow); } }); Check(hit.Hit && hit.Why != Why.Colour && hit.Why != Why.Silent, "getroffen: " + hit);
        // The alarm itself: the clock is put forward by force, over the moment in which the bar would have been seen to go.
        var ids = new short[] { 1 }; var guest = new Guest(Course, par, 1, ids, new[] { true }); var watch = new Falls(Course, par); var out1 = default(Fall); ushort seq = 0;
        void Hear(int tick) { var snap = new Snap { Game = 1, Round = 1, Seq = ++seq, Phase = Phase.Running, Tick = tick, Winner = -1, Left = 47 }; snap.Figures.Add(Report.Of(1, guest.Runners[0])); guest.Hear(snap); }
        // Held on the bar until the picture has caught up. The clock jumps when the bar is still there and will have been gone for a while afterwards.
        Hear(1); bool leapt = false; bool Gone(int tick) => Front.At(tick * Sim.Dt, par).At(70, 2.8, guest.Left) == Hue.Purple;
        for (int n = 0; n < 1500 && guest.Runners[0].Alive; n++)
        {
            if (!leapt) { ref var me = ref guest.Runners[0]; me.X = 70; me.Y = 2.8; me.Vx = me.Vy = 0; me.Grounded = true; watch = new Falls(Course, par); watch.Look(guest, 0, out _); }
            bool now = !leapt && guest.Left > 46.9 && !Gone(guest.Tick - 1) && !Gone(guest.Tick) && Gone(guest.Tick + 25) && Gone(guest.Tick + 45);
            Hear(guest.Tick + (now ? 45 : 0)); leapt |= now; guest.Step(i => new Keys()); if (watch.Look(guest, 0, out var f)) out1 = f;
        }
        Check(watch.Unseen == 1 && out1.Skipped > 10 && out1.ToString().Contains("UHR GESPRUNGEN"), $"Sprung der Uhr nicht bemerkt ({watch.Taken}, {watch.Unseen}): {out1}");
        Say("mit Gewalt vorgestellte Uhr: " + out1);
        var mute = One(r => new Keys(), null, true); Check(mute.Why == Why.Silent, "stumm: " + mute);
        Say($"{stands}; {walks}; {jumps}; {hit}; {mute}");
    }

    /// Several people at one machine, as host and as guests: everybody gets his own keys, and eight people on eight machines still work.
    static void SharedMachines()
    {
        foreach (var (what, owner) in new[] { ("zwei am Host, zwei beim Gast", new[] { 0, 0, 1, 1 }), ("einer am Host, drei beim Gast", new[] { 0, 1, 1, 1 }), ("vier Rechner zu zweit", new[] { 0, 1, 2, 3, 0, 1, 2, 3 }), ("acht Rechner", new[] { 0, 1, 2, 3, 4, 5, 6, 7 }) })
        {
            int machines = owner.Max() + 1; var n = new Net(machines, owner, 40, .02, 9);
            // Everybody stops somewhere else on the safe floor at the start.
            var goal = Enumerable.Range(0, owner.Length).Select(i => 8 + 2.0 * i).ToArray(); n.Script = (i, r) => new Keys { Dir = Math.Abs(r.Runners[i].X - goal[i]) < .3 ? 0 : r.Runners[i].X < goal[i] ? 1 : -1 };
            Check(n.Until(() => n.Host.Tick >= 200, 10), what + ": beginnt nicht");
            for (int i = 0; i < owner.Length; i++) { Check(Math.Abs(n.Host.Runners[i].X - goal[i]) < .8, $"{what}: Figur {i} folgt fremden Tasten ({n.Host.Runners[i].X:0.0} statt {goal[i]:0.0})"); foreach (var g in n.Guests) { g.Seen(i, out double x, out _); Check(Math.Abs(x - goal[i]) < .8, $"{what}: Figur {i} steht bei einem Gast falsch"); } }
            n.Script = null; Check(n.Until(() => n.AllOver, 400) && n.Seen.All(s => s.SequenceEqual(n.Seen[0])) && n.Seen[0].Count == 4, what + ": Spiel wird nicht fertig oder endet ungleich");
            Say($"{what}: vier Runden, alle sehen dieselben Sieger, {n.Bytes * 60.0 / n.T / 1024 / Math.Max(1, machines - 1):0.0} KB/s je Gast");
        }
    }
}
