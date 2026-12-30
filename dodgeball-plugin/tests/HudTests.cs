using System;
using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;

/// What tells a player that he is hunted: alarm, red edge, arrow.
static partial class Tests
{
    /// Measured in V1, nine alarms between 13.3 and 20.6 s: 523 Hz, struck like a bell, falls evenly to nothing within 0.42 s, a short 3490 Hz at the start.
    static void AlarmSound()
    {
        var d = Tones.Alarm(0);
        Near(d.Length / (float)Tones.Rate, 0.42f, 0.01f, "Laenge");
        double best = 0, at = 0; for (double f = 300; f < 1200; f += 3) { double p = Part(d, f); if (p > best) { best = p; at = f; } }
        Near((float)at, 523, 6, "Tonhoehe");
        double Level(double t) => Loud(d, (t - 0.02) / 0.42, (t + 0.02) / 0.42);
        Near((float)(Level(0.2) / Level(0.05)), 0.6f, 0.1f, "nach 0,2 s"); Near((float)(Level(0.35) / Level(0.05)), 0.19f, 0.08f, "nach 0,35 s");
        var head = d.Take(d.Length / 10).ToArray(); var tail = d.Skip(d.Length / 2).ToArray();
        Check(Part(head, 3490) > 0.05 * Part(head, 523), "Anschlag fehlt"); Check(Part(tail, 3490) < 0.01 * Part(tail, 523), "Anschlag klingt zu lange");
    }

    /// Several players hear the same speakers.
    static void AlarmPerPlayer()
    {
        var hz = Enumerable.Range(0, 8).Select(Tones.AlarmHz).ToList();
        Near((float)hz[0], 523, 1, "der erste Spieler hoert das Original");
        foreach (var (a, b) in hz.SelectMany((a, i) => hz.Skip(i + 1).Select(b => (a, b)))) Check(Math.Max(a, b) / Math.Min(a, b) > 1.2, $"{a:0} und {b:0} Hz sind zu aehnlich");
        foreach (double a in hz) Check(Math.Max(a, 1250) / Math.Min(a, 1250) > 1.15, $"{a:0} Hz ist mit dem Piepen der Rakete zu verwechseln");
        for (int i = 0; i < 8; i++) { var d = Tones.Alarm(i); Check(Part(d, hz[i]) > 5 * hz.Where(x => x != hz[i]).Max(x => Part(d, x)), "Alarm " + i + " klingt nach einem anderen"); }
        Check(Tones.AlarmHz(8) == Tones.AlarmHz(0), "mehr als acht Spieler");
    }

    /// The alarm hangs on this event: exactly once for each new target, for him only, and never for somebody who is out.
    static void AlarmOncePerTarget()
    {
        var w = new World(true, 0, new Tuning(), new Arena(), 7);
        for (short i = 0; i < 4; i++) { double a = i * Math.PI / 2; w.Add(i, true, V(12 * (float)Math.Cos(a), 0, 12 * (float)Math.Sin(a))); }
        w.Launch(0, V(0, 3, 0));
        int alarms = 0, legs = 0; short hunted = -1; ushort leg = 0; var seen = new HashSet<short>();
        for (int i = 0; i < 1800 && w.Balls[0].Active; i++)
        {
            w.Step(s => { var b = w.Balls[0]; s.Aim = ((b.Active && b.R.Target < 0 ? w[(s.Id + 1) % 4].Feet : V(0, 0, 0)) - s.Feet).NormalizedOr(Ahead); return i < 1200 && b.R.Target == s.Id && Flight.InReach(b.R.Pos, s.Feet, s.Aim, w.T); });
            if (w.Balls[0].Leg != leg && w.Balls[0].Active) { leg = w.Balls[0].Leg; legs++; }
            while (w.Events.Count > 0)
            {
                var e = w.Events.Dequeue();
                if (e.Kind != What.Targeted) continue;
                alarms++; seen.Add(e.Player); Check(e.Player != hunted, "Alarm zweimal fuer denselben"); hunted = e.Player;
                Check(w[e.Player].Alive && w.Balls[0].R.Target == e.Player, "Alarm fuer den Falschen");
            }
        }
        Check(legs > 5, "nur " + legs + " Ziele"); Check(alarms == legs, $"{alarms} Alarme bei {legs} Zielen"); Check(seen.Count > 2, "immer dieselben");
    }

    static void RedEdge()
    {
        var e = new Edge(); Check(e.Step(false, 0.016f) == 0, "roter Rand ohne Rakete");
        e.Flash(); float first = e.Step(true, 1 / 60f), before = first; Check(first > 0.9f, "blitzt nicht auf");
        for (int i = 0; i < 60; i++) { float x = e.Step(true, 1 / 60f); Check(x <= before + 1e-5f, "flackert"); before = x; }
        Near(before, 0.5f, 0.02f, "bleibt, solange man gejagt wird");
        e.Flash(); Check(e.Step(true, 1 / 60f) > 0.9f, "zweites Ziel in Folge blitzt nicht");
        float gone = 1; for (int i = 0; i < 12; i++) gone = e.Step(false, 1 / 60f); Check(gone == 0, "bleibt nach dem Rueckschlag stehen: " + gone);
    }

    /// Picture 16:9, its lowest tenth covered by the game's bar.
    static void ArrowToTheRocket()
    {
        const float tan = 0.75f, wide = 16 / 9f, floor = -0.8f;
        Arrow P(float x, float y, float z) => Arrow.To(V(x, y, z), tan, wide, floor);
        Check(!P(0, 0, 10).Shown && !P(12, 5, 10).Shown, "Pfeil auf eine sichtbare Rakete");
        Check(P(0, -7, 10).Shown, "Rakete hinter der Leiste gilt als sichtbar");
        var right = P(20, 0, 5); Check(right.Shown && right.X > 1.4f && Math.Abs(right.Y) < 0.01f, "rechts"); Near(right.Angle, 0, 1, "Winkel rechts");
        var left = P(-20, 0, 5); Check(left.X < -1.4f, "links"); Near(Math.Abs(left.Angle), 180, 1, "Winkel links");
        var up = P(0, 20, 5); Check(up.Y > 0.7f && Math.Abs(up.X) < 0.01f, "oben"); Near(up.Angle, 90, 1, "Winkel oben");
        var back = P(0, 0, -10); Check(back.Shown && back.Y < -0.3f && Math.Abs(back.X) < 0.01f, "hinten zeigt nach unten"); Near(back.Angle, -90, 1, "Winkel hinten");
        Check(P(5, 0, -10).X > 0 && P(-5, 0, -10).X < 0, "hinten seitenverkehrt");
        // Never over the edge, over the bar or over the line with the speed, and without a jump while the rocket flies round behind the camera.
        Arrow last = P(-10, 0, 0.01f);
        for (int i = 1; i <= 360; i++)
        {
            double a = Math.PI * i / 360; var p = P(-10 * (float)Math.Cos(a), 0.3f, -10 * (float)Math.Sin(a));
            Check(p.Shown && Math.Abs(p.X) <= wide - 0.1f && p.Y <= 0.9f && p.Y >= floor + 0.25f, $"ausserhalb: {p.X} {p.Y}");
            Check(Math.Abs(p.X - last.X) + Math.Abs(p.Y - last.Y) < 0.12f, $"springt bei {i}: {last.X:0.00} {last.Y:0.00} nach {p.X:0.00} {p.Y:0.00}"); last = p;
        }
        Check(!float.IsNaN(P(0, 0, 0).X + P(0, 0, 0).Angle), "Rakete genau in der Kamera");
        Near(Arrow.Size(3), 0.2f, 0.01f, "nah"); Near(Arrow.Size(40), 0.08f, 0.01f, "fern"); Check(Arrow.Size(8) > Arrow.Size(16), "nicht groesser, je naeher");
    }
}

/// The mark over whoever the rocket will probably hunt next, and the lines about who is out.
static partial class Tests
{
    static World Four(out Slot me)
    {
        var w = new World(true, 0, new Tuning(), new Arena(), 3);
        me = w.Add(1, true, V(-10, 0, 0)); w.Add(2, true, V(10, 0, 0)); w.Add(3, true, V(0, 0, 10)); w.Add(4, true, V(0, 0, -10));
        return w;
    }

    static void LikelyTarget()
    {
        var w = Four(out var me); w.Launch(0, V(0, 3, 0)); var b = w.Balls[0];
        me.Aim = V(1, 0, 0); Check(w.Likely(b, me) == 2, "geradeaus");
        me.Aim = V(0.3f, 0, 1).NormalizedOr(Ahead); Check(w.Likely(b, me) == 3, "nach links");
        me.Aim = V(0.3f, 0, -1).NormalizedOr(Ahead); Check(w.Likely(b, me) == 4, "nach rechts");
        w[2].Alive = false; me.Aim = V(1, 0, 0.1f); Check(w.Likely(b, me) == 3, "Toter markiert");
        w[3].Alive = w[4].Alive = false; Check(w.Likely(b, me) == -1, "sich selbst markiert");
        // Whoever the other rocket already hunts comes last, just as when it really chooses.
        w = Four(out me); w.Launch(0, V(0, 3, 0)); w.Launch(1, V(0, 3, 0)); me.Aim = V(1, 0, 0.05f);
        w.Balls[1].R.Target = 2; Check(w.Likely(w.Balls[0], me) == 3, "Ziel der anderen Rakete markiert");
        w.Balls[1].R.Target = 3; Check(w.Likely(w.Balls[0], me) == 2, "freies Ziel nicht markiert");
    }

    /// The preview has to be right, otherwise it does harm. Exceptions only where luck decides between equals.
    static void LikelyIsRight()
    {
        var rnd = new Random(11); int right = 0, all = 2000;
        for (int i = 0; i < all; i++)
        {
            var w = new World(true, 0, new Tuning(), new Arena(), i);
            for (short k = 0; k < 8; k++) w.Add(k, true, V((float)rnd.NextDouble() * 30 - 15, 0, (float)rnd.NextDouble() * 30 - 15));
            var me = w[0]; me.Aim = V((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 0.4f, (float)rnd.NextDouble() - 0.5f).NormalizedOr(Ahead);
            w.Launch(0, V(0, 3, 0));
            var living = w.Slots.Select(s => new Candidate { Id = s.Id, Feet = s.Feet }).ToList();
            if (w.Likely(w.Balls[0], me) == Targeting.Pick(me.Feet, me.Aim, me.Id, living, new short[0], rnd, w.T)) right++;
        }
        Check(right > all * 0.98, $"Vorschau stimmt nur in {100.0 * right / all:0.0} %");
    }

    /// 0.3.0 had the line with the speed and the lower red edge behind the bar.
    static void AboveTheBar()
    {
        // The mod editor shows the game in a part of its window. The log of 0.4.1 said "von 1111": height of the window, not of the game.
        Near(Arrow.Floor(433, 566, 433, 566), -0.8f, 0.001f, "Mod-Editor, ein Bild"); Near(Arrow.Floor(433, 566, 490, 255), -1, 0.01f, "Mod-Editor, geteilt");
        Near(Arrow.Floor(0, 1080, 0, 1080), -0.8f, 0.001f, "ganzes Bild");
        Near(Arrow.Floor(0, 1080, 108, 486), -1, 0.001f, "geteiltes Bild, unten, das Spiel laesst Platz"); Near(Arrow.Floor(0, 1080, 594, 486), -1, 0.001f, "geteiltes Bild, oben");
        Near(Arrow.Floor(0, 1080, 0, 540), -0.6f, 0.001f, "geteiltes Bild, unten, das Spiel laesst keinen Platz"); Near(Arrow.Floor(0, 1080, 540, 540), -1, 0.001f, "darueber");
    }

    /// Names in the colour of the player, on a dark floor.
    static void ReadableColors()
    {
        double Light(Vec3 c) => 0.2126 * c.X + 0.7152 * c.Y + 0.0722 * c.Z;
        foreach (var c in new[] { V(0, 0, 0), V(0.15f, 0.15f, 0.16f), V(0.4f, 0.2f, 0.08f), V(0.1f, 0.2f, 0.9f), V(0.9f, 0.1f, 0.1f) }) { var r = News.Readable(c); Check(Light(r) > 0.54, $"{c} bleibt zu dunkel: {r}"); Check(r.X <= 1 && r.Y <= 1 && r.Z <= 1, "zu hell " + r); }
        var blue = News.Readable(V(0.1f, 0.2f, 0.9f)); Check(blue.Z > blue.X + 0.25f, "Blau ist nicht mehr blau: " + blue);
        Check((News.Readable(V(1, 0.85f, 0.2f)) - V(1, 0.85f, 0.2f)).Length < 1e-5f, "helle Farbe veraendert");
    }

    /// Where the mark stands in the picture.
    static void MarkInThePicture()
    {
        const float tan = 0.75f, wide = 16 / 9f, floor = -0.8f;
        Check(Arrow.InPicture(V(0, 0, 10), tan, wide, floor, out float x, out float y) && Math.Abs(x) + Math.Abs(y) < 1e-5f, "Mitte");
        Check(Arrow.InPicture(V(7.5f, 3.75f, 10), tan, wide, floor, out x, out y), "rechts oben"); Near(x, 1, 0.001f, "x"); Near(y, 0.5f, 0.001f, "y");
        foreach (var p in new[] { V(0, 0, -10), V(14, 0, 10), V(0, 8, 10), V(0, -7, 10), V(0, 0, 0) }) Check(!Arrow.InPicture(p, tan, wide, floor, out _, out _), "ausserhalb: " + p);
    }

    static void NewsLines()
    {
        var n = new News(); Check(n.Text == "", "leer");
        n.Add("a"); n.Step(3); n.Add("b"); Check(n.Text == "a\nb", "neueste unten: " + n.Text);
        n.Step(3.1f); Check(n.Text == "b", "alte Zeile bleibt stehen: " + n.Text);
        n.Step(3); Check(n.Text == "", "verschwindet nicht");
        foreach (var s in "12345") n.Add(s.ToString()); Check(n.Text == "3\n4\n5", "zu viele Zeilen: " + n.Text);
    }
}
