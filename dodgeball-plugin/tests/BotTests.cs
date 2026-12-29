using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dodgeball.Core;

/// Rules of a round and the opponents of the computer.
static partial class Tests
{
    // ---- start of a rocket and rules of a round

    static void HoldBeforeStart()
    {
        var w = new World(true, 1, T, Hall, 1); w.Add(0, true, V(-15, 0, 0)); w.Add(1, true, V(15, 0, 0)); var round = new Round(w); round.Step(); var b = w.Balls[0]; Check(b.Active, "keine Rakete"); if (!b.Active) return;
        var at = b.R.Pos; var hunted = w[b.R.Target]; hunted.Feet = V(0, 0, 12); int n = 0; while (n < 200 && (b.R.Pos - at).Length < 0.01f) { w.Step(s => false); n++; }
        Near(n / 60f, 1, 0.05f, "Ansage vor dem Start in Sekunden"); Check(b.R.Dir.Z > 0.9f, "zeigt nicht auf ihr Ziel: " + b.R.Dir); Check(b.R.Idle < 5, "Ansage zaehlt als Zeitschinden");
        var r = Flight.Spawn(V(0, 1.5f, 0), 1, V(1, 0, 0), T); r.Hold = 30; Check(!Flight.Turn(ref r, 1, V(1, 0, 0), V(-1, 0, 0), false, T), "schlaegt die wartende Rakete");
        Check(Flight.Step(ref r, V(0, 0, 0), Hall, T) == Flew.On, "wartende Rakete trifft"); Check(Flight.Predict(r, V(8, 0, 0), Hall, T) > 40, "Vorhersage vergisst die Wartezeit");
    }

    static (World w, Round r, List<Happened> log) Alone(int players, int seed = 1)
    {
        var w = new World(true, 1, T, Hall, seed); var ring = Ring(players); for (int i = 0; i < players; i++) w.Add((short)i, true, ring(i, 0));
        return (w, new Round(w), new List<Happened>());
    }
    static void Play(World w, Round r, List<Happened> log, int steps, Func<Slot, bool> press = null, Action each = null)
    { for (; steps > 0 && !r.Over; steps--) { r.Step(); w.Step(press ?? (s => false)); while (w.Events.Count > 0) log.Add(w.Events.Dequeue()); each?.Invoke(); } }

    static void RoundLaunches()
    {
        var (w, r, log) = Alone(4); Play(w, r, log, 3000);
        Check(r.Over && log.Count(x => x.Kind == What.Out) == 3 && w.Slots.Count(s => s.Alive) == 1, $"ohne Gegenwehr: {log.Count(x => x.Kind == What.Out)} von 3 raus, Ende {r.Over}"); Check(log.Count(x => x.Kind == What.Launched) == 3, "Zahl der Raketen " + log.Count(x => x.Kind == What.Launched)); Check(w.Balls.All(b => !b.Active), "Rakete nach dem Ende");
        var (w2, r2, l2) = Alone(3); Play(w2, r2, l2, 30); w2.Remove(w2.Slots[0]); w2.Remove(w2.Slots[0]); Play(w2, r2, l2, 10); Check(r2.Over, "Runde laeuft weiter, wenn alle anderen gehen");
    }

    static void SecondRocketRule()
    {
        var (w, r, log) = Alone(8); int two = 0, wrong = 0, before = 8; var active = new bool[2];
        Play(w, r, log, 5000, null, () => { int alive = w.Slots.Count(s => s.Alive); if (w.Balls.All(b => b.Active)) two++; for (int i = 0; i < 2; i++) { if (w.Balls[i].Active && !active[i] && w.Balls[1 - i].Active && before < 5) wrong++; active[i] = w.Balls[i].Active; } before = alive; });
        Check(two > 60, "nie zwei Raketen"); Check(wrong == 0, "zweite Rakete bei weniger als 5 Lebenden"); Check(r.Over && w.Slots.Count(s => s.Alive) == 1, "Ende");
        var (w4, r4, l4) = Alone(4); bool any = false; Play(w4, r4, l4, 3000, null, () => any |= w4.Balls.All(b => b.Active)); Check(!any, "zwei Raketen bei 4 Spielern");
    }

    static void HurryAndEnd()
    {
        var (w, r, log) = Alone(3); r.Steps = 61 * 60; Play(w, r, log, 5); Near(w.Balls[0].R.Speed / Tuning.HU, 2200, 1, "Starttempo nach 60 s");
        (w, r, log) = Alone(3); r.Steps = 90 * 60 - 20; Play(w, r, log, 60); Check(r.Over && w.Slots.Count(s => s.Alive) == 3 && w.Balls.All(b => !b.Active), "Runde endet nicht nach 90 s"); Check(log.Any(x => x.Kind == What.Gone), "Rakete verschwindet ohne Meldung");
    }

    static void RoundOnline()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            // players 0, 3 and 6 are bots of the host, all others play on their own machines
            var net = new Net(3, 7, 100, 0.05, seed, (i, t) => Ring(7)(i, 0)); var h = net.W[0]; var round = new Round(h); var bots = h.Slots.Where(s => s.Mine).ToDictionary(s => s.Id, s => new Bot(Skill.Medium, seed * 10 + s.Id)); var human = Player((s, x) => Middle(x), null); var rnd = new Random(seed);
            var play = Player((s, x) => Middle(x) + rnd.Next(-4, 5), rnd);
            net.Press = (s, w) => { if (w != h) return play(s, w); var i = bots[s.Id].Think(s, w); s.Aim = i.Aim; return i.Press; };
            while (!round.Over && net.T < 8000) { round.Step(); net.Run(1); }
            net.Run(60); Check(round.Over, "Runde haengt"); foreach (var w in net.W) Check(w.Slots.Where(s => s.Alive).Select(s => s.Id).SequenceEqual(h.Slots.Where(s => s.Alive).Select(s => s.Id)) && w.Balls.All(b => !b.Active), $"Runde {seed}: Rechner sind sich nicht einig");
        }
    }

    // ---- bots

    /// Bots alone against each other. The game does the walking later, here it is a simple stand-in.
    static (World w, Round r, List<Happened> log) Bots(int players, Func<int, Skill> skill, int seed, Action<World> each = null)
    {
        var (w, r, log) = Alone(players, seed); var bots = w.Slots.ToDictionary(s => s.Id, s => new Bot(skill(s.Id), seed * 100 + s.Id)); var press = new HashSet<short>();
        Play(w, r, log, 6000, s => press.Contains(s.Id), () =>
        {
            press.Clear();
            foreach (var s in w.Slots.Where(s => s.Alive))
            {
                var i = bots[s.Id].Think(s, w); s.Aim = i.Aim; if (i.Press) press.Add(s.Id);
                var to = s.Feet + i.Walk * (T.WalkSpeed * Tuning.Tick); float far = to.Length; s.Feet = far > T.WalkLimit ? to * (T.WalkLimit / far) : to;
            }
            each?.Invoke(w);
        });
        return (w, r, log);
    }

    static float[] Quotes(Skill skill, int from, int to)
    {
        int saved = 0, hit = 0; object gate = new object();
        Parallel.For(0, 80, k => { var log = Bots(3, _ => skill, k).log; lock (gate) { saved += log.Count(x => x.Kind == What.Deflected && x.Deflections >= from && x.Deflections < to); hit += log.Count(x => x.Kind == What.Out && x.Deflections >= from && x.Deflections < to); } });
        return new[] { saved / (float)Math.Max(1, saved + hit), saved + hit };
    }

    static void BotSkills()
    {
        var slow = new[] { Skill.Easy, Skill.Medium, Skill.Hard }.Select(s => Quotes(s, 0, 2)[0]).ToArray(); var fast = new[] { Skill.Easy, Skill.Medium, Skill.Hard }.Select(s => Quotes(s, 4, 9)[0]).ToArray();
        Console.WriteLine($"    zurueckgeschlagen leicht/mittel/schwer: langsam {slow[0]:P0} {slow[1]:P0} {slow[2]:P0}, nach 4 bis 8 Rueckschlaegen {fast[0]:P0} {fast[1]:P0} {fast[2]:P0}");
        Check(slow[0] > 0.6f && slow[0] < 0.92f, "leichter Bot trifft langsame Raketen zu selten oder zu oft"); Check(slow[1] > slow[0] + 0.03f && slow[2] >= slow[1], "Staerken unterscheiden sich bei langsamen Raketen nicht");
        Check(fast[1] > fast[0] + 0.05f && fast[2] > fast[1] + 0.05f && fast[2] < 0.97f, "Staerken unterscheiden sich bei schnellen Raketen nicht");
    }

    static void BotTurnsSlowly()
    {
        foreach (var (skill, most) in new[] { (Skill.Easy, 9.1f), (Skill.Hard, 20.1f) })
        {
            float top = 0; var old = new Dictionary<short, Vec3>();
            Bots(3, _ => skill, 5, w => { foreach (var s in w.Slots.Where(s => s.Alive)) { Check(Math.Abs(s.Aim.Length - 1) < 0.01f, "Blickrichtung hat nicht die Laenge 1"); if (old.TryGetValue(s.Id, out var o)) top = Math.Max(top, (float)(Math.Acos(Math.Min(1, Vec3.Dot(o, s.Aim))) * 180 / Math.PI)); old[s.Id] = s.Aim; } });
            Check(top > 1 && top <= most, $"{skill} dreht sich {top:0.0} Grad je Bild");
        }
    }

    /// The rocket comes straight from the only opponent. How many degrees beside him does the bot return it? (In a real round everybody walks and
    /// many rockets come round from the side, so the angles there say little about the bot.)
    static List<float> Throws(Skill skill)
    {
        var all = new List<float>();
        for (int k = 0; k < 400; k++)
        {
            var w = new World(false, 1, T, Hall, k); w.Add(0, false, V(-15, 0, 0)); w.Add(1, true, V(15, 0, 0)); w[1].Aim = V(-1, 0, 0); var bot = new Bot(skill, k); bool press = false; Note? sent = null;
            w.Send = (d, rel) => { if (Wire.TryRead(d, out var n) && n.Kind == Msg.Release) sent = n; };
            w.Receive(Wire.Write(new Note { Kind = Msg.Leg, Round = 1, Leg = 1, Player = 1, R = new Rocket { Pos = Eye(V(-15, 0, 0)), Dir = Ahead, Speed = T.SpeedAt(1), Deflections = 1, Target = 1, By = 0 } }), s => true);
            for (int i = 0; i < 300 && sent == null && w[1].Alive; i++) { w.Step(s => press); var x = bot.Think(w[1], w); w[1].Aim = x.Aim; press = x.Press; }
            if (sent != null) all.Add((float)(Math.Acos(Math.Max(-1, Math.Min(1, Vec3.Dot(sent.Value.R.Dir, V(-1, 0, 0))))) * 180 / Math.PI));
        }
        return all;
    }

    static void BotThrows()
    {
        var easy = Throws(Skill.Easy); var medium = Throws(Skill.Medium); var hard = Throws(Skill.Hard); float Curves(List<float> l) => l.Count(a => a > 25) / (float)Math.Max(1, l.Count);
        Console.WriteLine($"    Wuerfe mit Schwung: leicht {Curves(easy):P0}, mittel {Curves(medium):P0}, schwer {Curves(hard):P0}");
        Check(easy.Count > 200 && Curves(easy) == 0, "leichter Bot wirft krumm"); Near(Curves(medium), 0.35f, 0.08f, "Schwuenge mittel"); Near(Curves(hard), 0.6f, 0.08f, "Schwuenge schwer"); Check(hard.Count > 0 && hard.Max() > 75, "schwerer Bot dreht nie weit weg");
    }

    static void BotStaysInside()
    {
        float far = 0, walked = 0; Vec3 old = new Vec3(); var b = new Bot(Skill.Medium, 1); var (w, r, log) = Alone(3); var s = w.Slots[0];
        for (int i = 0; i < 3000; i++) { var x = b.Think(s, w); Check(x.Walk.Length <= 1.001f && x.Walk.Y == 0, "laeuft schneller als erlaubt oder nach oben"); old = s.Feet; s.Feet += x.Walk * (T.WalkSpeed * Tuning.Tick); far = Math.Max(far, s.Feet.Length); walked += (s.Feet - old).Length; }
        Check(far < T.WalkLimit + 0.3f, "laeuft bis " + far); Check(walked > 20, "steht nur herum: " + walked);
    }

    static void BotKeepsAway()
    {
        var all = new List<float>(); for (int k = 0; k < 20; k++) { int n = 0; Bots(2, _ => Skill.Hard, k, w => { if (++n > 240 && w.Slots.All(s => s.Alive)) all.Add((w.Slots[0].Feet - w.Slots[1].Feet).Length); }); }
        all.Sort(); Check(all.Count > 1000 && all[all.Count / 2] > 30, "Abstand im Duell nur " + (all.Count > 0 ? all[all.Count / 2] : 0)); Console.WriteLine($"    Abstand im Duell: {(all.Count > 0 ? all[all.Count / 2] : 0):0} (Median)");
    }

    /// The trick of the original: a rocket on a detour comes later than expected.
    static void BotsAreFooled()
    {
        float Early(Skill skill, double angle)
        {
            int early = 0;
            for (int k = 0; k < 400; k++)
            {
                var w = new World(false, 1, T, Hall, k); w.Add(0, false, V(-13, 0, 0)); w.Add(1, true, V(13, 0, 0)); w[1].Aim = V(-1, 0, 0); var bot = new Bot(skill, k); var dir = V((float)Math.Cos(angle), 0, (float)Math.Sin(angle)); if (k % 2 == 1) dir.Z = -dir.Z;
                w.Receive(Wire.Write(new Note { Kind = Msg.Leg, Round = 1, Leg = 1, Player = 1, R = new Rocket { Pos = Eye(V(-13, 0, 0)), Dir = dir, Speed = T.SpeedAt(4), Deflections = 4, Target = 1, By = 0 } }), s => true);
                for (int i = 0; i < 400 && w.Balls[0].Live; i++) { var x = bot.Think(w[1], w); w[1].Aim = x.Aim; if (x.Press && !Flight.InReach(w.Balls[0].R.Pos, w[1].Feet, w[1].Aim, T)) { early++; break; } if (x.Press) break; w.Step(s => false); }
            }
            return early / 400f;
        }
        float s0 = Early(Skill.Easy, 0), s1 = Early(Skill.Easy, 1.6), h1 = Early(Skill.Hard, 1.6);
        Console.WriteLine($"    zu frueh gedrueckt: leicht geradeaus {s0:P0}, leicht bei Schwung {s1:P0}, schwer bei Schwung {h1:P0}"); Check(s1 > s0 + 0.05f, "Schwung taeuscht den leichten Bot nicht"); Check(h1 < s1, "schwerer Bot faellt genauso darauf herein");
    }

    /// 1050 rounds, all numbers of players, all skills.
    static void BotRounds()
    {
        foreach (Skill skill in Enum.GetValues(typeof(Skill)))
        {
            var line = new List<string>();
            for (int players = 2; players <= 8; players++)
            {
                int n = players; var time = new float[50]; int shared = 0; float passes = 0; object gate = new object();
                Parallel.For(0, 50, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, k =>
                {
                    var (w, r, log) = Bots(n, _ => skill, 1000 * n + k); time[k] = r.Steps / 60f; int alive = w.Slots.Count(s => s.Alive);
                    lock (gate) { passes += log.Count(x => x.Kind == What.Deflected) / 50f; if (alive > 1) shared++; Check(r.Over && alive >= 1, $"{n} Bots, Runde {k} haengt"); Check(log.Count(x => x.Kind == What.Out) == n - alive, "Zahl der Treffer passt nicht"); }
                });
                Array.Sort(time); line.Add($"{n}: {time[25]:0} s ({time[45]:0}), {passes:0}x{(shared > 0 ? $", {shared} geteilt" : "")}");
                Check(time[25] >= 3 && time[25] <= 75, $"{skill}, {n} Bots: Rundendauer {time[25]:0} s"); Check(shared <= 10, $"{skill}, {n} Bots: {shared} von 50 Runden ohne Sieger");
            }
            Console.WriteLine($"    {skill,-6} Median (90 %), Rueckschlaege | " + string.Join(" | ", line));
        }
    }
}
