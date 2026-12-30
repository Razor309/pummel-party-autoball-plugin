using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Pfeilhagel.Core;

static partial class Tests
{
    static void Flow()
    {
        var p = new Params(); p[P.PlaySeconds] = 30; p[P.LastRoundFrom] = 20; var w = new World(true, p, 3); for (short i = 1; i <= 4; i++) w.Add(i, true); w.Start();
        Check("Start: alle leben, drei Pfeile", w.Slots.All(s => s.Alive && s.Arrows == 3)); Check("Startplaetze verschieden", w.Slots.Select(s => s.A.Pos.ToString()).Distinct().Count() == 4);
        int steps = 0, longest = 0, inRound = 0; while (w.Phase != World.Phases.Over && steps++ < 20000) { w.Step(s => default); if (w.Phase == World.Phases.Fight) longest = Math.Max(longest, ++inRound); else inRound = 0; }
        Check("Niemand tut etwas: Der Frost beendet jede Runde", w.Phase == World.Phases.Over && longest <= 25 * 60 + 2, $"{w.Round} Runden, laengste {longest / 60f:0.0} s"); Check("Tod im Frost kostet einen Punkt", w.Slots.Sum(s => s.Score) < 0);
        var net = new Wires(2, 2, 1, 3, 0, new Params()); net.W[0].Start(); var last = new float[2]; var kept = new float[2]; var full = new int[2]; var seen = new float[2];
        for (int i = 0; i < 1700; i++) { net.Step((w2, s) => default); for (int k = 0; k < 2; k++) { var g = net.W[k]; if (g.Phase == World.Phases.Fight) last[k] = g.Frost; if (g.Phase == World.Phases.Outro) { full[k]++; seen[k] = g.Frost; if (last[k] > 1 && Math.Abs(g.Frost - last[k]) < 0.2f) kept[k]++; } } }
        Check("Der Frost bleibt im Ausklang stehen, beim Host und beim Mitspieler", full[0] > 60 && full[1] > 60 && kept[0] == full[0] && kept[1] == full[1], $"{seen[0]:0.0} und {seen[1]:0.0} Kacheln, {kept[0]}/{full[0]} und {kept[1]}/{full[1]} Schritte");
        var v = new World(true, new Params(), 3); for (short i = 1; i <= 3; i++) v.Add(i, true); v.Start(); v[1].Score = 5; v[2].Score = 4; v[3].Score = 1; while (v.Round < 2) { if (v.Phase == World.Phases.Fight) { v[2].Alive = v[3].Alive = false; } v.Step(s => default); }
        Check("Ausgleich: Wer fuehrt, hat zwei Pfeile, wer drei zurueckliegt, einen Schild", v[1].Arrows == 2 && v[2].Arrows == 3 && !v[2].Shield && v[3].Shield && v[3].Arrows == 3);
    }

    static bool _where;
    static void BotGames(int n)
    {
        {
            var t = Stopwatch.StartNew(); var length = new List<float>(); int frozen = 0, still = 0, deaths = 0, shots = 0, catches = 0, stomps = 0, own = 0, picked = 0; long steps = 0;
            for (int game = 0; length.Count < (n == 2 ? 800 : 200); game++)
            {
                var p = new Params(); var w = new World(true, p, game); for (short i = 1; i <= n; i++) w.Add(i, true); var bots = w.Slots.ToDictionary(s => s, s => new Bot(game * 100 + s.Id, 1)); w.Start();
                var last = w.Slots.ToDictionary(s => s, s => (s.A.Pos, 0)); int from = 0;
                for (int k = 0; k < 20000 && w.Phase != World.Phases.Over; k++)
                {
                    var before = w.Phase; w.Step(s => bots[s].Think(w, s)); steps++;
                    if (w.Phase == World.Phases.Fight) { from = before != w.Phase ? 0 : from + 1; foreach (var s in w.Slots) { var (at, since) = last[s]; since = !s.Alive || Level.Delta(at, s.A.Pos).Length > 0.5f ? 0 : since + 1; last[s] = (since == 0 ? s.A.Pos : at, since); if (since == 300) { still++; if (_where) Console.WriteLine($"   haengt: {w.Level.Name} {s.A.Pos} {s.A.Vel} Boden {s.A.Ground} Kante {s.A.Hang} Pfeile {s.Quiver} leben {w.Alive} Zeit {w.Time / 60} {bots[s].Plan}"); } } }
                    if (before == World.Phases.Fight && w.Phase == World.Phases.Outro) length.Add(from / 60f);
                    while (w.Events.Count > 0) { var e = w.Events.Dequeue(); if (e.Kind == What.Died) { deaths++; if (e.Cause == Cause.Frost) frozen++; else if (e.By == e.Who) own++; if (e.Cause == Cause.Stomp) stomps++; } if (e.Kind == What.Shot) shots++; if (e.Kind == What.Caught) catches++; if (e.Kind == What.Picked) picked++; }
                }
            }
            length.Sort(); string info = $"{length.Count} Runden, Mittel {length.Average():0.0} s, Median {length[length.Count / 2]:0.0} s, laengste {length.Last():0.0} s; Tode {deaths}, Frost {100 * frozen / deaths} %, Kopf {100 * stomps / deaths} %, selbst {own}; Schuesse {shots}, gefangen {catches}, aufgehoben {picked}; {t.ElapsedMilliseconds * 1000.0 / steps:0} us je Schritt";
            Check($"{n} Bots: keine Runde ueber 25 s", length.Last() <= 25.1f, info); Check($"{n} Bots: mittlere Dauer 8 bis 18 s", length.Average() >= 8 && length.Average() <= 18); Check($"{n} Bots: niemand haengt 5 s fest", still <= 2, still + " Mal"); Check($"{n} Bots: hoechstens jeder vierte Tod im Frost", frozen * 4 <= deaths, $"{frozen} von {deaths}");
        }
    }

    /// How long do the last two circle each other? Pause = time in which both could shoot at each other (close, armed, nothing in between) and nobody does.
    static void Duels(int n)
    {
        var duel = new List<float>(); var idle = new List<float>(); int shots = 0; double seconds = 0;
        for (int game = 0; duel.Count < 300; game++)
        {
            var w = new World(true, new Params(), 7000 + game); for (short i = 1; i <= n; i++) w.Add(i, true); var bots = w.Slots.ToDictionary(s => s, s => new Bot(game * 100 + s.Id, 1)); w.Start(); int since = 0, quiet = 0, worst = 0;
            for (int k = 0; k < 20000 && w.Phase != World.Phases.Over; k++)
            {
                var before = w.Phase; w.Step(s => bots[s].Think(w, s)); bool shot = false; while (w.Events.Count > 0) if (w.Events.Dequeue().Kind == What.Shot) shot = true;
                if (w.Phase == World.Phases.Fight && w.Alive == 2)
                {
                    since++; if (shot) shots++; var two = w.Slots.Where(s => s.Alive).ToArray(); var d = Level.Delta(two[0].A.Pos, two[1].A.Pos);
                    if (shot) quiet = 0; else if (d.Length < 10 && two.All(s => s.Quiver > 0) && w.Level.Clear(two[0].A.Middle(w.P), d)) worst = Math.Max(worst, ++quiet);
                }
                if (before == World.Phases.Fight && w.Phase != before) { if (since > 0) { duel.Add(since / 60f); idle.Add(worst / 60f); seconds += since / 60.0; } since = quiet = worst = 0; }
            }
        }
        duel.Sort(); idle.Sort(); float Part(List<float> l, double p) => l[(int)(l.Count * p)];
        string info = $"{duel.Count} Zweikaempfe, Mittel {duel.Average():0.0} s, jeder zehnte ueber {Part(duel, 0.9):0.0} s, laengster {duel.Last():0.0} s; {shots / seconds:0.00} Schuesse je s; untaetig jeder zehnte ueber {Part(idle, 0.9):0.0} s, laengster {idle.Last():0.0} s, ueber 4 s: {100 * idle.Count(x => x > 4) / idle.Count} %";
        Check($"{n} Bots: Die letzten zwei zoegern nicht", Part(idle, 0.9) < (n == 2 ? 4.5f : 2.5f) && Part(duel, 0.9) < (n == 2 ? 16 : 12), info);
    }
}
