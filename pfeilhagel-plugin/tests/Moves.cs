using System;
using System.Collections.Generic;
using System.Linq;
using Pfeilhagel.Core;

static partial class Tests
{
    static Archer Stand(Level l, Params p, float x = 10, float y = 2) { var a = new Archer(new Vec(x, y), 1); for (int i = 0; i < 5; i++) a.Step(new Input(), l, p); return a; }

    static void Movement()
    {
        var p = new Params(); var l = Hall();
        var a = Stand(l, p); Check("Figur steht", a.Ground && a.Pos.Y == 2, a.Pos.ToString());
        int f = 0; while (a.Vel.X < 8.99f && f++ < 60) a.Step(new Input { X = 1 }, l, p); Near("Anlaufen in Sekunden", f / 60f, 0.12, 0.02); Near("Lauftempo", a.Vel.X, 9, 0.45);
        f = 0; while (a.Vel.X > 0 && f++ < 60) a.Step(new Input(), l, p); Near("Anhalten in Sekunden", f / 60f, 0.08, 0.02);

        (float high, int up, int all) Jump(int hold) { var b = Stand(l, p); float top = 0; int up = 0, n = 0; do { b.Step(new Input { Jump = n < hold }, l, p); n++; if (b.Pos.Y - 2 > top) { top = b.Pos.Y - 2; up = n; } } while (!b.Ground && n < 200); return (top, up, n); }
        var full = Jump(99); Near("Sprunghoehe, Taste gehalten", full.high, 3.5, 0.175); Near("Zeit bis zum Scheitel", full.up / 60f, 0.35, 0.03); Near("Ganzer Sprung", full.all / 60f, 0.64, 0.05);
        var tap = Jump(2); Check("Kurz getippt springt niedriger", tap.high < 2 && tap.high > 0.6, $"{tap.high:0.00}");

        float Dodge(int x, int y, bool hold, bool air) { var b = Stand(l, p, 20); if (air) { b.Pos.Y = 10; b.Step(new Input(), l, p); } var from = b.Pos; int n = 0; do { b.Step(new Input { X = (sbyte)x, Y = (sbyte)y, Dodge = n == 0 || hold }, l, p); n++; } while (b.Dodge > 0 && n < 90); _dodgeSteps = n; return Level.Delta(from, b.Pos).Length; }
        Near("Ausweichen, Weg", Dodge(1, 0, false, true), 3.5, 0.25); Near("Ausweichen, Dauer in Schritten", _dodgeSteps - 1, 20, 0); Near("Ausweichen schraeg", Dodge(1, 1, false, true), 3.5, 0.25);
        Dodge(1, 0, true, true); Near("Ausweichen gehalten, Schritte", _dodgeSteps - 1, 25, 0); Near("Ausweichen ohne Richtung bleibt am Platz", Dodge(0, 0, false, false), 0, 0.05); Near("Rutschen, Weg", Dodge(1, -1, false, false), 4.7, 0.35);

        { var b = Stand(l, p); var starts = new List<int>(); int last = 0; for (int i = 0; i < 200; i++) { b.Step(new Input { Dodge = i % 2 == 0 }, l, p); if (b.Dodge == 1) starts.Add(i); last = i; } Check("Pause zwischen zwei Schueben mindestens 45 Schritte", starts.Zip(starts.Skip(1), (x, y) => y - x).All(d => d >= 45) && starts.Count >= 4, string.Join(" ", starts)); }
        { var b = Stand(l, p); b.Step(new Input { X = 1, Y = -1, Dodge = true }, l, p); for (int i = 0; i < 4; i++) b.Step(new Input { X = 1 }, l, p); b.Step(new Input { X = 1, Jump = true }, l, p); bool c = b.Catching; b.Step(new Input { X = 1, Jump = true }, l, p); Check("Sprung bricht das Rutschen ab, faengt dann nicht mehr", !b.Catching && b.Vel.X > 16 && b.Vel.Y > 10, $"{b.Vel} {c}"); }

        // edges
        var ledge = Hall((9, "##########...........")); // the mirror image leaves a hole in the middle
        { var b = Stand(ledge, p, 9.3f, 10); int n = 0; while (b.Ground && n++ < 60) b.Step(new Input { X = 1 }, ledge, p); for (int i = 0; i < 4; i++) b.Step(new Input { X = 1 }, ledge, p); b.Step(new Input { X = 1, Jump = true }, ledge, p); Check("Springen kurz nach der Kante", b.Vel.Y > 15, b.Vel.ToString()); }
        { var b = Stand(ledge, p, 9.3f, 10); int n = 0; while (b.Ground && n++ < 60) b.Step(new Input { X = 1 }, ledge, p); for (int i = 0; i < 9; i++) b.Step(new Input { X = 1 }, ledge, p); b.Step(new Input { X = 1, Jump = true }, ledge, p); Check("Zu spaet nach der Kante springt nicht", b.Vel.Y < 0, b.Vel.ToString()); }
        { var b = Stand(l, p); b.Pos.Y = 2.9f; b.Ground = false; bool up = false; for (int i = 0; i < 30; i++) { b.Step(new Input { Jump = i < 20 && i >= 3 }, l, p); up |= b.Vel.Y > 10; } Check("Taste kurz vor der Landung zaehlt", up); }
        { var b = Stand(l, p, 41.7f); b.Step(new Input(), l, p); for (int i = 0; i < 20; i++) b.Step(new Input { X = 1 }, l, p); Check("Rechts hinaus, links herein", b.Pos.X < 5 && b.Ground, b.Pos.ToString()); }
        var hole = new Level("Loch", string.Join("\n", Enumerable.Range(0, 24).Select(r => r == 0 || r >= 22 ? "######....###########" : new string('.', 21))));
        { var b = new Archer(new Vec(8, 5), 1); float low = 99, high = 0; for (int i = 0; i < 40; i++) { b.Step(new Input(), hole, p); low = Math.Min(low, b.Pos.Y); high = Math.Max(high, b.Pos.Y); } Check("Unten hinaus, oben herein", low < 1 && high > 20, $"{low:0.0} bis {high:0.0}"); }

        // walls
        var wall = Hall(Enumerable.Range(2, 12).Select(y => (y, "...............###...")).ToArray());
        { var b = new Archer(new Vec(14.3f, 9), 1) { Ground = false }; for (int i = 0; i < 20; i++) b.Step(new Input { X = 1 }, wall, p); Check("Rutscht langsam an der Wand", b.OnWall && b.Vel.Y > -5.5f, b.Vel.ToString()); b.Step(new Input { X = 1, Jump = true }, wall, p); Check("Wandsprung stoesst ab", b.Vel.X < -8 && b.Vel.Y > 15, b.Vel.ToString()); int n = 0; while (b.Vel.X < 0 && n++ < 60) b.Step(new Input { X = 1, Jump = true }, wall, p); Check("Zwoelf Schritte keine Richtung nach dem Wandsprung", n >= 11 && n <= 20, n.ToString()); }
        { var b = new Archer(new Vec(14.3f, 13.6f), 1) { Ground = false }; for (int i = 0; i < 30 && !b.Hang; i++) b.Step(new Input { X = 1 }, wall, p); Check("Haelt sich an der Kante fest", b.Hang, b.Pos.ToString()); for (int i = 0; i < 60; i++) b.Step(new Input { X = (sbyte)(i < 14 ? 1 : 0), Jump = i > 2 }, wall, p); Check("Kommt von der Kante hinauf", b.Pos.Y == 14 && b.Ground, b.Pos.ToString()); }
        var thin = Hall((4, "-----------..........")); { var b = new Archer(new Vec(5, 2), 1); for (int i = 0; i < 60; i++) b.Step(new Input { Jump = i > 2 && i < 30 }, thin, p); Check("Springt von unten durch eine duenne Plattform", b.Pos.Y == 5 && b.Ground, b.Pos.ToString()); b.Step(new Input { Y = -1 }, thin, p); for (int i = 0; i < 40; i++) b.Step(new Input { Y = -1, Jump = i < 3 }, thin, p); Check("Faellt mit Unten und Springen hindurch", b.Pos.Y == 2, b.Pos.ToString()); }

        // never inside a block, whatever is pressed
        var r = new Random(1); int inside = 0, stuckFor = 0, worst = 0; foreach (var h in Levels.All) for (int run = 0; run < 12; run++)
        {
            var b = new Archer(h.Spawns[run % h.Spawns.Length], 1); var i = new Input(); var before = b.Pos; stuckFor = 0;
            for (int s = 0; s < 3000; s++)
            {
                if (r.Next(8) == 0) i = new Input { X = (sbyte)r.Next(-1, 2), Y = (sbyte)r.Next(-1, 2), Jump = r.Next(2) == 0, Dodge = r.Next(3) == 0, Shoot = r.Next(5) == 0 };
                b.Step(i, h, p); float hy = b.Height(p); foreach (var q in new[] { new Vec(-0.38f, 0.02f), new Vec(0.38f, 0.02f), new Vec(-0.38f, hy - 0.02f), new Vec(0.38f, hy - 0.02f), new Vec(0, hy / 2) }) if (h.Solid(b.Pos + q)) { inside++; break; }
                if (Level.Delta(before, b.Pos).Length < 0.01f) stuckFor++; else { stuckFor = 0; before = b.Pos; } worst = Math.Max(worst, stuckFor);
            }
        }
        Check("144000 zufaellige Schritte: nie in einem Block", inside == 0, inside + " Mal"); Check("und nirgends festgeklemmt", worst < 300, worst + " Schritte am selben Platz");
    }
    static int _dodgeSteps;

    static void ArrowTests()
    {
        var p = new Params(); var l = Hall();
        var a = Arrow.Shoot(1, 0, new Vec(5, 16), 0, false, p); float x22 = 0, y22 = 0; int n = 0; while (!a.Step(l, p) && n++ < 300) if (a.Age == 22) { x22 = a.Pos.X; y22 = a.Pos.Y; }
        Near("Pfeil fliegt erst gerade, Weg", x22 - 5, 8.8, 0.2); Near("und bleibt auf der Hoehe", y22, 16, 0.01); Check("faellt dann und steckt im Boden", a.Stuck && Math.Abs(a.Pos.Y - 2) < 0.15f, a.Pos.ToString());
        var wrap = Arrow.Shoot(2, 0, new Vec(40, 16), 0, false, p); for (int i = 0; i < 10; i++) wrap.Step(l, p); Check("Pfeil fliegt ueber den Rand", wrap.Pos.X < 5, wrap.Pos.ToString());
        var c = Arrow.Shoot(3, 0, new Vec(5, 16), 0, false, p); var d = Arrow.Shoot(3, 0, new Vec(5, 16), 0, false, p); c.Bend = 12; for (int i = 0; i < 30; i++) c.Step(l, p); for (int i = 0; i < 18; i++) d.Step(l, p); d.Rebend(12, l, p); for (int i = 0; i < 12; i++) d.Step(l, p); Check("Spaet gemeldete Zielhilfe endet am selben Ort", (c.Pos - d.Pos).Length < 0.001f, $"{c.Pos} {d.Pos}");
        foreach (var h in Levels.All) { bool bad = false; for (int k = 0; k < 400; k++) { var q = Arrow.Shoot(k, 0, h.Spawns[k % 8] + new Vec(0, 0.8f), (byte)(k % 8), false, p); q.Bend = k % 31 - 15; int t = 0; while (!q.Step(h, p) && t++ < 1200) { } bad |= !q.Stuck && t < 1200; } Check("Pfeile in " + h.Name + " ohne Fehler", !bad); }

        // how long does a dodge catch?
        World Two(Params q) { var w = new World(true, q, 1); w.Add(1, true); w.Add(2, true); w.Start(); while (w.Phase != World.Phases.Fight) w.Step(s => default); w.Level = l; w.Arrows.Clear(); w[1].A = Stand(l, q, 5); w[2].A = Stand(l, q, 12); w.Events.Clear(); return w; }
        p[P.Pods] = 0; p[P.AssistDegrees] = 0; int first = -1, lastOk = -1, caught = 0; int hitStep = 0;
        { var w = Two(p); int s0 = 0; bool shot = false; while (w[2].Alive && s0 < 90) { w.Step(s => s.Id == 1 && !shot ? new Input { Shoot = s0 < 3 } : default); s0++; if (w[2].A.Pos.X != 0 && hitStep == 0 && w.Arrows.Any(q => q.HeldAt == 2)) hitStep = s0; } Check("Ein Treffer toetet", !w[2].Alive && w[1].Score == 1, $"nach {s0} Schritten"); Check("Wer faellt, verliert seine Pfeile: 3 und der im Koerper", w.Arrows.Count == 4, w.Arrows.Count.ToString()); }
        for (int press = hitStep; press <= hitStep + 40; press++) { var w = Two(p); int s0 = 0; while (s0 < 110) { int now = s0; w.Step(s => s.Id == 1 ? new Input { Shoot = now < 30 } : new Input { Dodge = now >= press && now < press + 2 }); s0++; } if (w[2].Alive) { caught++; if (first < 0) first = press; lastOk = press; if (w[2].Arrows != 4) Check("Gefangener Pfeil im Koecher", false, w[2].Arrows.ToString()); } }
        Near("Fangen: Zahl der Schritte, in denen Druecken gelingt (20 und 3 Gnade)", caught, 23, 1); Check("ohne Luecke", lastOk - first + 1 == caught, $"{first} bis {lastOk}, Treffer bei {hitStep}");
        { var w = Two(p); w[2].Shield = true; for (int s0 = 0; s0 < 90; s0++) w.Step(s => s.Id == 1 ? new Input { Shoot = s0 < 3 } : default); Check("Schild haelt genau einen Treffer", w[2].Alive && !w[2].Shield && w.Arrows.Count + w[1].Quiver + w[2].Quiver == 6, $"{w.Arrows.Count} liegen, {w[2].Quiver} im Koecher"); }
        { var w = Two(p); w[1].Arrows = 0; w[1].Bombs = 1; w[2].A.Pos.X = 13.5f; w[1].A = Stand(l, p, 12); for (int s0 = 0; s0 < 90; s0++) w.Step(s => s.Id == 1 ? new Input { Shoot = s0 < 3 } : default); Check("Bombe trifft auch den Schuetzen, wenn er zu nah steht", !w[2].Alive && !w[1].Alive && w[1].Score == 0, $"{w[1].Score} {w[2].Score}"); }
        { var w = Two(p); w[1].A = new Archer(new Vec(12, 8), 1) { Ground = false }; for (int s0 = 0; s0 < 60 && w[2].Alive; s0++) w.Step(s => default); Check("Sprung auf den Kopf toetet und federt", !w[2].Alive && w[1].Alive && w[1].A.Vel.Y > 10, w[1].A.Vel.ToString()); }
        { p[P.AssistDegrees] = 15; var w = Two(p); w[1].A = Stand(l, p, 5); w[2].A = new Archer(new Vec(11.5f, 3.6f), 1) { Hang = true, Ground = false }; float bend = 0; for (int s0 = 0; s0 < 40; s0++) { w.Step(s => s.Id == 1 ? new Input { Shoot = s0 < 3 } : default); foreach (var q in w.Arrows) if (q.Bend != 0) bend = q.Bend; } Check("Zielhilfe dreht hoechstens 15 Grad", bend > 3 && bend <= 15, $"{bend:0.0}"); }
    }

    // ---------------------------------------------------------------- building rules

    static List<string> Faults(Level l)
    {
        var bad = new List<string>(); var p = new Params(); string At(Vec v) => $"({v.X:0.#} {v.Y:0})";
        if (l.Spawns.Length != 8) bad.Add(l.Spawns.Length + " Startplaetze statt 8"); if (l.Pods.Length < 4) bad.Add("nur " + l.Pods.Length + " Plaetze fuer Kapseln");
        foreach (var s in l.Spawns.Concat(l.Pods)) if (!l.Floor(M.Floor(s.X), M.Floor(s.Y))) bad.Add("kein Boden unter " + At(s));
        for (int i = 0; i < l.Spawns.Length; i++) for (int k = i + 1; k < l.Spawns.Length; k++)
        {
            var d = Level.Delta(l.Spawns[i], l.Spawns[k]); if (d.Length < 6) bad.Add($"{At(l.Spawns[i])} und {At(l.Spawns[k])} nur {d.Length:0.0} auseinander");
            float ax = Math.Abs(d.X), ay = Math.Abs(d.Y); if (d.Length < 11 && (ay < 1.2f || ax < 0.8f || Math.Abs(ax - ay) < 1) && l.Clear(l.Spawns[i] + new Vec(0, 0.8f), d)) bad.Add($"{At(l.Spawns[i])} und {At(l.Spawns[k])} in Schusslinie");
        }
        bool open = false;
        for (int y = 0; y < 24; y++) { if (l.Solid(0, y) != l.Solid(41, y)) bad.Add("Rand links und rechts verschieden, Zeile " + y); open |= !l.Solid(0, y); }
        for (int x = 0; x < 42; x++) { if (l.Solid(x, 0) != l.Solid(x, 23)) bad.Add("Rand oben und unten verschieden, Spalte " + x); open |= !l.Solid(x, 0); }
        if (!open) bad.Add("kein Durchgang am Rand");
        for (int y = 0; y < 24; y++) for (int x = 0; x < 42; x++) if (!l.Solid(x, y) && l.Solid(x, y - 1) && l.Solid(x, y + 1)) { bad.Add($"Gang nur 1 hoch bei ({x} {y})"); break; }
        var w = new Ways(l, p); var cost = new int[w.Places.Count]; var back = new int[cost.Length];
        foreach (var s in l.Spawns) { int from = w.At(s); if (from < 0) { bad.Add("Startplatz ohne Platz " + At(s)); continue; } w.Route(from, 0, cost, back); var lost = Enumerable.Range(0, cost.Length).Where(k => cost[k] == int.MaxValue).ToList(); if (lost.Count > 0) { bad.Add($"von {At(s)} nicht erreichbar: {lost.Count} Plaetze, z. B. {At(w.Places[lost[0]])}"); break; } }
        return bad;
    }

    /// Finds start places that keep the rules, for drawing new houses.
    static void Starts()
    {
        foreach (var l in Levels.All)
        {
            var w = new Ways(l, new Params()); var half = w.Places.Where(v => v.X < 21 && l.Tile(M.Floor(v.X), M.Floor(v.Y) - 1) == 1 || v.X < 21 && l.Tile(M.Floor(v.X), M.Floor(v.Y) - 1) == 2).ToList(); Vec Mir(Vec v) => new Vec(42 - v.X, v.Y);
            bool Ok(Vec a, Vec b) { var d = Level.Delta(a, b); float ax = Math.Abs(d.X), ay = Math.Abs(d.Y); return d.Length >= 6 && !(d.Length < 11 && (ay < 1.2f || ax < 0.8f || Math.Abs(ax - ay) < 1) && (l.Clear(a + new Vec(0, 0.8f), d) || l.Clear(b + new Vec(0, 0.8f), d * -1))); }
            var good = half.Where(v => Ok(v, Mir(v))).ToList(); var r = new Random(2); float best = 0; List<Vec> pick = null;
            for (int t = 0; t < 60000; t++) { var c = new List<Vec>(); float near = 99; for (int k = 0; k < 40 && c.Count < 4 && good.Count > 0; k++) { var v = good[r.Next(good.Count)]; if (c.All(o => Ok(o, v) && Ok(o, Mir(v)))) c.Add(v); } if (c.Count < 4) continue; var all = c.Concat(c.Select(Mir)).ToList(); for (int i = 0; i < 8; i++) for (int k = i + 1; k < 8; k++) near = Math.Min(near, Level.Delta(all[i], all[k]).Length); if (near > best) { best = near; pick = c; } }
            Console.WriteLine($"{l.Name}: {(pick == null ? "keine 4 gefunden" : string.Join(" ", pick.OrderByDescending(v => v.Y).Select(v => $"({M.Floor(v.X)} {v.Y:0})")))}, kleinster Abstand {best:0.0}, {good.Count} moeglich");
        }
    }

    static void Houses()
    {
        foreach (var l in Levels.All) { var t = System.Diagnostics.Stopwatch.StartNew(); var bad = Faults(l); Check("Haus " + l.Name + " haelt alle Bauregeln ein", bad.Count == 0, bad.Count == 0 ? $"{new Ways(l, new Params()).Places.Count} Plaetze, {t.ElapsedMilliseconds} ms" : string.Join("; ", bad.Take(14))); }
        var wrong = new Level("Falsch", string.Join("\n", Enumerable.Range(0, 24).Select(r => r == 0 ? Row : r == 21 ? "#S...S.........C.....".Substring(0, 21) : r >= 22 ? Full : "#" + new string('.', 20))));
        Check("Eine absichtlich falsche Arena faellt auf", Faults(wrong).Count >= 3, string.Join("; ", Faults(wrong).Take(4)));
    }
}
