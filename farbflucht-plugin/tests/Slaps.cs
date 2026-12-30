using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Farbflucht.Core;

/// Step 6: the three slaps.
static partial class Tests
{
    static readonly Front Blue = new Front { Old = Hue.Blue, New = Hue.Blue };
    static Runner At(double x, double y, bool grounded = true) => new Runner { X = x, Y = y, Grounded = grounded, Alive = true, Wanted = -9, LastGround = grounded ? 0 : -9, Face = 1 };

    /// Highest point with keys in the given steps, straight up from the safe floor.
    static double High(Sim sim, int[] jumps, params int[] ups)
    {
        var r = At(9, 0); double top = 0;
        for (int q = 0; q < 150; q++) { sim.Step(ref r, 0, jumps.Contains(q), q / 60.0, Front.Waiting, 0, ups.Contains(q) ? Slap.Up : Slap.None); top = Math.Max(top, r.Y); }
        Check(r.Grounded && r.Y == 0 && !r.Lifted, "landet nach dem Schlag nicht"); return top;
    }

    static void SlapMoves()
    {
        var sim = new Sim(Course, new Params()); var none = new int[0]; var two = new[] { 0, 14 };
        double alone = High(sim, none, 0), all = High(sim, two, 28);
        Near(alone, 2, .03, "Schlag nach oben allein"); Near(all, 7.1, .15, "zwei Spruenge und Schlag"); Near(High(sim, two, 28, 80), all, 1e-9, "hebt nur einmal je Flug"); Near(High(sim, none, 0, 3, 30), alone, 1e-9, "zu frueher zweiter Schlag");
        foreach (double lift in new[] { 1.0, 3, 5 }) Near(High(new Sim(Course, With((P.SlapLift, lift))), none, 0), lift, .05, "Hoehe folgt dem Wert"); Say($"Schlag nach oben {alone:0.00} E, nach zwei Spruengen {all:0.00} E");

        // To the side: a lunge, further than running. Button held down in every step: one slap each 0.8 s.
        double Far(bool slap, double dir) { var r = At(9, 0); for (int q = 0; q < 18; q++) sim.Step(ref r, dir, false, q / 60.0, Front.Waiting, 0, slap && q == 0 ? Slap.Side : Slap.None); return r.X - 9; }
        Say($"Vorstoss aus dem Stand {Far(true, 0):0.0} E, im Lauf {Far(true, 1):0.0} statt {Far(false, 1):0.0} E in 0,3 s"); Check(Far(true, 0) > 1.8 && Far(true, 1) > Far(false, 1) + .4 && Far(true, 1) < Far(false, 1) + 1.5, "Vorstoss");
        var h = At(9, 0); var starts = new List<int>(); for (int q = 0; q < 200; q++) { int no = h.SlapNo; sim.Step(ref h, 0, false, q / 60.0, Front.Waiting, 0, Slap.Side); if (h.SlapNo != no) starts.Add(q); }
        Check(starts.Count == 5 && starts.Zip(starts.Skip(1), (a, b) => b - a).All(d => Math.Abs(d - 48) <= 1), "Pause: Schlaege bei " + string.Join(" ", starts));
        // Pressed a little too early it still counts, much too early it does not.
        foreach (var (early, counts) in new[] { (5, true), (9, false) }) { h = At(9, 0); for (int q = 0; q < 70; q++) sim.Step(ref h, 0, false, q / 60.0, Front.Waiting, 0, q == 0 || q == starts[1] - early ? Slap.Side : Slap.None); Check(h.SlapNo == (counts ? 2 : 1), $"{early} Schritte zu frueh: {h.SlapNo} Schlaege"); }

        // Downwards: at once at full speed. On the floor it becomes one to the side.
        var d = At(9, 6, false); sim.Step(ref d, 0, false, 0, Front.Waiting, 0, Slap.Down); Near(d.Vy, -45, 1e-9, "Sturz"); d = At(9, 0); sim.Step(ref d, 0, false, 0, Front.Waiting, 0, Slap.Down); Check(d.Slap == Slap.Side, "nach unten am Boden");
        // Nobody slaps himself through a pillar or out of the picture.
        d = At(33, 0); for (int q = 0; q < 60; q++) sim.Step(ref d, 1, false, q / 60.0, new Front { Old = Hue.Orange, New = Hue.Orange }, 20, Slap.Side); Check(d.X < 35 - Sim.Half + 1e-9, $"durch die Tuer: {d.X:0.0}");
        d = At(33, 0); for (int q = 0; q < 60; q++) sim.Step(ref d, 1, false, q / 60.0, Front.Waiting, 0, Slap.Side); Check(d.X <= Sim.Width - Sim.RightEdge + 1e-9, "rechts aus dem Bild");
    }

    /// A race of people without keys, placed where the test needs them. The clock stands in a part of the beat that suits the bars.
    static Race Placed(params Runner[] r) { var race = new Race(new Sim(Course, new Params()), r.Length, new bool[r.Length], 1); race.Go(); for (int i = 0; i < r.Length; i++) race.Runners[i] = r[i]; typeof(Race).GetProperty("Left").SetValue(race, Math.Max(0, r[0].X - 20)); return race; }
    static void Run(Race race, int steps, params (int Who, int Step, Slap How)[] slaps) { for (int q = 0; q < steps; q++) { var k = new Keys[race.Count]; foreach (var s in slaps) if (s.Step == q) k[s.Who].Slap = s.How; race.Step(k); } }

    static void SlapHits()
    {
        // On the floor: thrown two to three units, once per slap.
        var race = Placed(At(9, 0), At(10, 0)); Run(race, 45, (0, 0, Slap.Side)); double thrown = race.Runners[1].X - 10; Say($"Treffer zur Seite wirft {thrown:0.0} E weit"); Check(thrown > 2 && thrown < 3.2 && race.Runners[1].HitNo == 1 && race.Runners[0].HitNo == 0 && race.Runners[1].Grounded, "Rueckstoss " + race.Runners[1].HitNo);
        // Who does not look there does not hit, neither does who is too far away or one storey below.
        var back = At(10, 0); back.Face = 1; race = Placed(back, At(9, 0)); Run(race, 30, (0, 0, Slap.Side)); Check(race.Runners[1].HitNo == 0, "trifft nach hinten"); race = Placed(At(9, 0), At(14, 0)); Run(race, 30, (0, 0, Slap.Side)); Check(race.Runners[1].HitNo == 0, "trifft zu weit"); race = Placed(At(14, 0), At(14.5, 2.8)); Run(race, 8, (0, 0, Slap.Side)); Check(race.Runners[1].HitNo == 0, "trifft in die naechste Reihe");
        // The check of the concept: somebody at the edge of a bar over the abyss is thrown off it. Black bar at 66.5, wide 4.2.
        race = Placed(At(66.6, 0), At(68, 0)); int off = 0; for (int q = 0; q < 60 && race.Runners[1].Alive; q++) { race.Step(new[] { new Keys { Slap = q == 0 ? Slap.Side : Slap.None }, new Keys() }); if (off == 0 && !race.Runners[1].Grounded && race.Runners[1].X > 68.6 + Sim.Half) off = q; }
        Check(off > 0 && !race.Runners[1].Alive && race.Runners[0].Alive, $"Treffer am Rand wirft nicht vom Balken (x {race.Runners[1].X:0.0})"); Say($"Am Rand getroffen: nach {off / 60.0:0.00} s neben dem Balken");
        // He can still save himself: one jump is left.
        var saved = new List<int>(); for (int press = 3; press < 40; press++) { race = Placed(At(66.6, 0), At(68, 0)); int at = -1; for (int q = 0; q < 70 && race.Runners[1].Alive; q++) { race.Step(new[] { new Keys { Slap = q == 0 ? Slap.Side : Slap.None }, new Keys { Dir = at >= 0 ? 1 : 0, Jump = at >= 0 && q == at + press } }); if (at < 0 && race.Runners[1].HitNo > 0) at = q; if (race.Runners[1].Grounded && race.Runners[1].X > 71) { saved.Add(press); break; } } }
        Say($"Rettung durch Sprung nach vorn, wenn man {(saved.Count == 0 ? "nie" : $"{saved[0] / 60.0:0.00} bis {saved[^1] / 60.0:0.00} s")} nach dem Treffer drueckt"); Check(saved.Count >= 6 && saved[^1] >= 14, "Getroffener kann sich kaum retten");
        // Two at each other in the same step: both feel it.
        var left = At(10, 0); left.Face = -1; race = Placed(At(9, 0), left); Run(race, 30, (0, 0, Slap.Side), (1, 0, Slap.Side)); Check(race.Runners[0].HitNo == 1 && race.Runners[1].HitNo == 1 && race.Runners[0].X < 8 && race.Runners[1].X > 11, "gleichzeitig");
        // Upwards and downwards.
        race = Placed(At(9, 0), At(9.4, 1.2, false)); Run(race, 3, (0, 0, Slap.Up)); Check(race.Runners[1].HitNo == 1 && race.Runners[1].Vy > 12, $"nach oben {race.Runners[1].Vy:0}"); race = Placed(At(9, 6.5, false), At(9.4, 5, false)); Run(race, 4, (0, 0, Slap.Down)); Check(race.Runners[1].HitNo == 1 && race.Runners[1].Vy < -40, $"nach unten {race.Runners[1].Vy:0}");
        // Seven around one: spared for a while, so he is never held for good.
        race = Placed(Enumerable.Range(0, 8).Select(i => At(9 + .1 * i, 0)).ToArray()); int hits = 0, free = 0; for (int q = 0; q < 300; q++) { race.Step(Enumerable.Range(0, 8).Select(i => new Keys { Slap = i == 7 ? Slap.None : (Slap)(1 + (q / 5 + i) % 3) }).ToArray()); if (race.Runners[7].Stun == 0) free++; } hits = race.Runners[7].HitNo; Check(hits >= 1 && hits <= 300 / Race.Spared + 1 && free > 150, $"im Pulk {hits} Treffer, frei {free} von 300 Schritten");
        // Nothing carries over into the next round.
        race = Placed(At(9, 0), At(10, 0)); Run(race, 20, (0, 0, Slap.Side)); while (race.Round == 1) race.Step(new Keys[2]); Check(race.Runners.All(r => r.HitNo == 0 && r.SlapNo == 0 && r.Stun == 0 && r.Slap == Slap.None), "Treffer bleiben in der naechsten Runde");
    }

    static void SlapBots()
    {
        // Without slaps the bots run exactly as before.
        var before = Fights(60, 0); var now = Fights(60, 1.5); Say($"60 Rennen mit 8 mittleren: ohne Schlaege {before.Wins} mit Sieger und {before.Left:0.0} am Ende dabei, mit Schlaegen {now.Wins} und {now.Left:0.0}; je Rennen {now.Slaps:0.0} Schlaege, {now.Hits:0.0} Treffer, {now.Lost:0.0} fallen binnen 1,5 s nach einem Treffer");
        Check(before.Wins == 59 && before.Slaps == 0, $"ohne Schlaege {before.Wins} Sieger statt 59"); Check(now.Wins >= 48 && now.Slaps > 8 && now.Hits > 5, "Schlaege der Bots");
    }

    static (int Wins, double Left, double Slaps, double Hits, double Lost) Fights(int races, double pause)
    {
        var got = new (bool Won, int Left, int Slaps, int Hits, int Lost)[races];
        Parallel.For(0, races, k =>
        {
            var race = new Race(new Sim(Course, With((P.BotSlapPause, pause), (P.Kink, pause == 0 ? 0 : 1.6))), 8, Enumerable.Repeat(true, 8).ToArray(), 100 * k + 7); var hit = new int[8]; var no = new int[8]; int lost = 0; var alive = Enumerable.Repeat(true, 8).ToArray();
            while (race.Phase != Phase.Result) { race.Step(Nothing); for (int i = 0; i < 8; i++) { if (race.Runners[i].HitNo != no[i]) { no[i] = race.Runners[i].HitNo; hit[i] = race.Tick; } if (alive[i] && !race.Runners[i].Alive) { alive[i] = false; if (hit[i] > 0 && race.Tick - hit[i] < 90) lost++; } } }
            got[k] = (race.Ending == Ending.Trophy, race.Runners.Count(r => r.Alive), race.Runners.Sum(r => r.SlapNo), race.Runners.Sum(r => r.HitNo), lost);
        });
        return (got.Count(g => g.Won), got.Average(g => g.Left), got.Average(g => g.Slaps), got.Average(g => g.Hits), got.Average(g => g.Lost));
    }

    /// The same slap at the same moment, once on the host's machine and once far away.
    static void SlapOnline()
    {
        foreach (int ms in new[] { 0, 40, 80, 150 }) foreach (var (attacker, victim) in new[] { (0, 1), (1, 0), (1, 2) })
        {
            int hits = 0, felt = 0, worst = 0; const int tries = 20;
            for (int k = 0; k < tries; k++)
            {
                var n = new Net(3, new[] { attacker, victim }, ms, .05, 900 + k);
                // Both run side by side. The attacker slaps as soon as he sees the other one within reach on his own screen.
                bool done = false; n.Script = (who, race) =>
                {
                    var key = new Keys { Dir = who == 1 ? (race.Time > .35 ? 1 : 0) : race.Time > .1 ? 1 : 0 }; if (who == 1) { if (race.Runners[1].X > 20) key.Dir = 0; return key; }
                    race.Seen(1, out double x, out double y); var me = race.Runners[0]; if (!done && race.Time > 1 && Sim.Reaches(Slap.Side, 1, me.X, me.Y, x, y) && x - me.X > .2) { key.Slap = Slap.Side; done = true; }
                    if (me.X > 18.6 && !done) key.Dir = x - me.X > 1.2 ? 1 : 0; return key;
                };
                int hitAt = -1, feltAt = -1; IRace home = victim == 0 ? (IRace)n.Host : n.Guests[victim - 1];
                for (int q = 0; q < 60 * 6 && feltAt < 0; q++) { n.Step(); if (hitAt < 0 && n.Host.Runners[1].HitNo > 0) hitAt = q; if (hitAt >= 0 && home.Runners[1].Stun > 0) feltAt = q; }
                if (hitAt >= 0) hits++; if (feltAt >= 0) { felt++; worst = Math.Max(worst, feltAt - hitAt); }
            }
            Say($"{ms} ms, Rechner {attacker} schlaegt Rechner {victim}: {hits} von {tries} treffen, beim Getroffenen hoechstens {worst * 1000 / 60} ms spaeter"); Check(hits == tries && felt == tries, "gesehener Treffer zaehlt nicht"); Check(worst <= ms * .06 + 12, "Treffer kommt zu spaet an");
        }
    }
}
