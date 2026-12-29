using System;
using System.Linq;
using BlobVolley.Core;

static partial class Tests
{
    static void BotsFollow()
    {
        // The ball comes down on the left, at the place of blob 0. Its mates come half of the way, the others stay. The runner may also be a human.
        foreach (bool human in new[] { false, true })
        {
            var m = new Match(new Params(), 3, 3); m.Start(0); m.Phase = Phase.Rally; var home = m.Blobs.Select(b => b.Pos.X).ToArray(); int runner = Enumerable.Range(0, 3).OrderBy(i => home[i]).First();
            m.Ball = new BallState { Pos = new Vec(home[runner], 9), Vel = new Vec(0, 12) }; var bots = new Bots(m, new BotSkill(0.1f, 0, 60), 3, i => !human || i != runner); var keys = new BlobInput[6];
            for (int i = 0; i < 60; i++) { bots.Think(keys); m.Step(keys); }
            Check(bots.Runner == runner, "Aufbau"); string who = human ? " (Mensch am Ball)" : "";
            for (int i = 0; i < 6; i++) if (i != runner) Near(m.Blobs[i].Pos.X, i < 3 ? (home[i] + home[runner]) / 2 : home[i], 0.15f, (i < 3 ? "Mitspieler rueckt nicht mit" : "Gegner laeuft mit") + who);
        }
    }

    static void BotsCalm()
    {
        // Whoever runs one way for less than 0.2 s between two turns trembles. The runner may, it corrects its place under the ball.
        double secs = 0; int quick = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var m = new Match(new Params(), 4, 4); m.Start(seed % 2); var bots = new Bots(m, BotSkill.Normal, 700 + seed); var keys = new BlobInput[8]; var dir = new int[8]; var at = Enumerable.Repeat(-999, 8).ToArray();
            for (int n = 0; n < 75 * 60; n++)
            {
                bots.Think(keys); m.Step(keys); if (m.Phase != Phase.Rally) continue; secs += 8 * Dt;
                for (int i = 0; i < 8; i++) { int d = keys[i].Move; if (d == 0 || i == bots.Runner) continue; if (dir[i] == -d) { if (n - at[i] <= 15) quick++; at[i] = n; } dir[i] = d; }
            }
        }
        double rate = quick / secs * 60; Console.WriteLine($"    wartende Bots kehren {rate:0.00}-mal je Minute nach weniger als 0,2 s wieder um"); Check(rate < 0.5, "wartende Bots zittern");
    }
}
