using System;
using System.Linq;
using BlobVolley.Core;
using BlobVolley.Look;

static partial class Tests
{
    static void WobbleCurve()
    {
        var w = new Wobble(); const float dt = 0.01f; var still = new Vec();
        for (int i = 0; i < 30; i++) w.Update(still, true, dt); Near(w.Amount, 0, 0, "steht still");
        w.Update(new Vec(0, 22), false, dt); float top = 0, at = 0, end = 0;
        for (int i = 2; i < 60; i++) { w.Update(new Vec(0, 5), false, dt); if (w.Amount > top) { top = w.Amount; at = i * dt; } if (w.Amount > 0) end = i * dt; }
        Near(top, 1, 0.1f, "groesste Verformung beim Absprung"); Near(at, 0.12f, 0.021f, "Zeit bis dahin"); Near(end, 0.24f, 0.021f, "wieder in Form");

        void Land(float speed, bool expected)
        {
            var b = new Wobble(); b.Update(new Vec(0, 1), false, dt); for (int i = 0; i < 40; i++) b.Update(new Vec(0, speed), false, dt);
            Near(b.Amount, 0, 0, "in der Luft in Form"); b.Update(still, true, dt); b.Update(still, true, dt); Check(b.Amount > 0 == expected, $"Landung mit Tempo {speed}");
        }
        Land(-20, true); Land(-2, false);

        var run = new Wobble(); int peaks = 0; float last = 0, before = 0;
        for (int i = 0; i < 200; i++) { run.Update(new Vec(6.75f, 0), true, dt); if (last > before && last > run.Amount) peaks++; before = last; last = run.Amount; }
        Check(peaks >= 7 && peaks <= 9, $"wabbelt beim Laufen {peaks}-mal in 2 s");
    }

    static void MarkerBlinksWithSpeed()
    {
        int Blinks(float rally)
        {
            var m = Started(); m.Phase = Phase.Rally; typeof(Match).GetField("_rally", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(m, rally); var s = new Stage(m, new Rgba[2]); int n = 0; float last = -1;
            for (int i = 0; i < 1000; i++) { s.Update(0.01f, 1.78f); float now = s.Pieces.Last(p => p.Pic == Pic.White).Tint.R; if (now != last && last >= 0) n++; last = now; }
            return n;
        }
        int slow = Blinks(0), fast = Blinks(60); Check(slow >= 19 && slow <= 21, $"{slow} Wechsel in 10 s"); Check(fast >= 31 && fast <= 33, $"bei hoechstem Tempo {fast} statt 32 Wechsel in 10 s");
    }

    static void ClearOfGameDisplay()
    {
        // The game draws its cards at the bottom and its clock in the top right corner (measured in pictures of the first test in the game).
        foreach (float aspect in new[] { 4f / 3, 16f / 10, 16f / 9, 21f / 9 }) foreach (int size in new[] { 1, 4 })
        {
            var m = new Match(new Params(), size, size); m.Start(0); m.Touches[0] = 1; var s = new Stage(m, new Rgba[2 * size]); s.Update(0.02f, aspect); string at = $" ({size} gegen {size}, Format {aspect:0.00})";
            float high = Stage.High(m.Field, aspect); Vec middle = Stage.Middle(m.Field, high); var dots = Of(s, Pic.Dot); Check(dots.Length == 6, "drei Kreise je Seite" + at);
            foreach (var d in dots)
            {
                float side = aspect / 2 - Math.Abs(d.At.X - middle.X) / high, top = 0.5f - (d.At.Y - middle.Y) / high, half = d.Size.X / 2 / high;      // distance from the edges, picture height = 1
                Check(top + half < 0.8f, "Karten des Spiels verdecken die Kreise" + at); Check(side - half > 0.12f, "Kreise unter der Uhr oder ausserhalb" + at);
                Check(top - half > Stage.ScoreTop + 0.053f, "Kreise liegen auf den Ziffern" + at); Check(Math.Abs(side - Stage.ScoreInset) < 0.06f, "Kreise gehoeren nicht zum Punktestand" + at);
            }
            Check(dots.Count(d => d.At.X < middle.X) == 3 && dots.Count(d => d.Tint.A == 1) == 1 && dots.Single(d => d.Tint.A == 1).At.X < middle.X, "falsche Seite" + at);
            Check(Stage.ScoreInset - 0.085f > 0.11f, "Ziffern und Ausrufezeichen laufen in die Uhr");
        }
    }

    static void BlobOutline()
    {
        // What you see is what the ball hits: the drawn edge may differ only a little from the two circles.
        float Edge(float y)
        {
            float C(float cy, float r) => Math.Abs(y - cy) < r ? MathF.Sqrt(r * r - (y - cy) * (y - cy)) : 0;
            return Math.Max(C(BlobSim.BellyY, BlobSim.BellyRadius), C(BlobSim.HeadY, BlobSim.HeadRadius));
        }
        for (float y = 0.25f; y < 1.7f; y += 0.05f) Near(BlobShape.HalfWidth(y), Edge(y), 0.07f, $"Umriss in Hoehe {y:0.00}");
        Check(BlobShape.HalfWidth(-0.01f) == 0 && BlobShape.HalfWidth(BlobSim.Height + 0.03f) == 0, "Umriss endet nicht an Sohle und Scheitel");
        Near(BlobShape.Bulged(new Vec(0, BlobSim.Height), 1).Y, BlobSim.Height * 0.8f, 0.01f, "20 % flacher");
        Near(BlobShape.Bulged(new Vec(0.66f, 0.55f), 1).X, 0.66f * 1.15f, 0.02f, "15 % breiter");
        Check(BlobShape.Bulged(new Vec(0.4f, 0), 1).Y == 0, "Sohle bleibt am Boden"); Check(BlobShape.Bulged(new Vec(0.4f, 0.9f), 0).Equals(new Vec(0.4f, 0.9f)), "ohne Verformung unveraendert");
    }

    static readonly Rgba[] Two = { new Rgba(0, 0, 0.7f), new Rgba(0.7f, 0, 0) };
    static Piece[] Of(Stage s, Pic p) => s.Pieces.Where(x => x.Pic == p).OrderBy(x => x.Order).ToArray();

    static void CameraFrame()
    {
        foreach (var (l, r, high) in new[] { (1, 1, 12f), (2, 2, 12f), (3, 3, 14.25f), (4, 4, 16.5f), (2, 3, 12.3f) })
        {
            var f = new Field(new Params(), l, r); float h = Stage.High(f, 16f / 9), w = h * 16 / 9; Vec c = Stage.Middle(f, h);
            Near(h, high, 0.06f, $"Bildhoehe {l} gegen {r}"); Near(c.Y - h / 2, -h / 6, 1e-3f, "Boden liegt auf 5/6");
            Check(c.X - w / 2 < f.Left - 0.5f && c.X + w / 2 > f.Right + 0.5f, "Waende nicht im Bild");
            foreach (float aspect in new[] { 4f / 3, 1.6f, 21f / 9, 32f / 9 })
            {
                var m = Started(l, r); var s = new Stage(m, new Rgba[l + r]); s.Update(0.02f, aspect); h = Stage.High(f, aspect); c = Stage.Middle(f, h);
                Check(h * aspect > f.Right - f.Left + 1, "Feld passt nicht ins Bild");
                var beach = Of(s, Pic.Beach); Check(beach.Length == 1 && beach[0].Size.X >= h * aspect - 0.01f && Math.Abs(beach[0].Size.Y - h) < 0.01f && (beach[0].At - c).Length < 0.01f, "Strand fuellt das Bild nicht");
            }
        }
    }

    static void ShadowsAndMarker()
    {
        var m = Started(); var s = new Stage(m, Two); Drop(m, 2f, 9f); m.Blobs[0].Pos = new Vec(-3, 4); m.Step(None(m)); m.Step(None(m)); s.Update(0.02f, 16f / 9);
        var shadows = Of(s, Pic.Shadow).Where(x => x.On).ToArray(); Check(shadows.Length == 3, "drei Schatten"); if (shadows.Length != 3) return;
        var ball = shadows.Single(x => x.Size.X < 1.5f);         // those of the blobs are wider
        Near(ball.At.X, m.ShownBall.X + (m.ShownBall.Y - 0.63f) / 4, 0.4f, "Ballschatten wandert ein Viertel der Hoehe nach rechts");
        Check(shadows.All(x => x.At.Y > -0.5f && x.At.Y < 0.8f), "Schatten liegt nicht im Sand"); Check(shadows.All(x => x.Tint.A > 0.2f && x.Tint.A < 0.7f), "Schatten nicht halb durchsichtig");
        var marker = s.Pieces.OrderByDescending(x => x.Order).First(x => x.On && x.Pic == Pic.White); float top = 10;
        Near(marker.At.X, 2, 1e-3f, "Anzeige genau ueber dem Ball"); Check(marker.At.Y < top && marker.At.Y > top - 0.5f, "Anzeige am oberen Rand");
        int changes = 0; float was = marker.Tint.R; for (int i = 0; i < 100; i++) { s.Update(0.03f, 16f / 9); if (marker.Tint.R != was) { changes++; was = marker.Tint.R; } }
        Near(changes, 6, 1, "Anzeige blinkt jede halbe Sekunde");
    }

    static void LinearColors()
    {
        // The graphics card may mix light instead of colour values. A half transparent area must look the same in both cases.
        float Shown(float below, Rgba c) => MathF.Pow(MathF.Pow(below, 2.2f) * (1 - c.A) + MathF.Pow(c.R, 2.2f) * c.A, 1 / 2.2f);
        foreach (float a in new[] { 0.2f, 0.45f, 0.7f }) Near(Shown(0.6f, new Rgba(0, 0, 0, a).ForLinear()), 0.6f * (1 - a), 0.01f, $"Schatten {a}");
        Near(Shown(0.3f, new Rgba(1, 1, 1, 0.3f).ForLinear()), 0.3f + 0.7f * 0.3f, 0.09f, "helle Flaeche");
        Check(new Rgba(0.2f, 0.4f, 0.6f).ForLinear().Equals(new Rgba(0.2f, 0.4f, 0.6f)) && new Rgba(1, 1, 1, 0).ForLinear().A == 0, "deckend und unsichtbar bleiben gleich");
    }

    static void PicturesFit()
    {
        for (int i = 0; i < (int)Pic.Count; i++) if ((Pic)i != Pic.Beach) { var p = Pictures.Paint((Pic)i); Check(p.Data.Length == p.Width * p.Height * 4, $"Bild {(Pic)i} unvollstaendig"); }
        var beach = Beach.Paint(120); for (int i = 3; i < beach.Data.Length; i += 4) if (beach.Data[i] != 255) { Check(false, "Strand hat Loecher"); break; }
        // The painted blob must fill the outline and stay inside its picture.
        var blob = Pictures.Paint(Pic.Blob); int Alpha(float x, float y) => blob.Data[4 * ((int)((y - Stage.BlobMiddle) / Stage.BlobPicHeight * blob.Height + blob.Height / 2f) * blob.Width + (int)((x / Stage.BlobPicWidth + 0.5f) * blob.Width)) + 3];
        foreach (float y in new[] { 0.3f, 0.63f, 1.27f }) { float w = BlobShape.HalfWidth(y); Check(Alpha(w - 0.04f, y) == 255 && Alpha(w + 0.04f, y) == 0, $"Blobbild passt in Hoehe {y} nicht zum Umriss"); }
    }

    static void BallTurns()
    {
        float Turned(float speed, Phase phase = Phase.Rally)
        {
            var m = Started(); var s = new Stage(m, Two); m.Phase = phase; m.Ball = new BallState { Pos = new Vec(3, 6), Vel = new Vec(speed, 0) };
            s.Update(0.01f, 1.78f); float a = Of(s, Pic.Ball)[0].Angle; for (int i = 0; i < 10; i++) s.Update(0.01f, 1.78f); return Of(s, Pic.Ball)[0].Angle - a;
        }
        Check(Turned(10) < 0 && Turned(-10) > 0, "rollt nicht in Flugrichtung"); Check(Math.Abs(Turned(20)) > 1.8f * Math.Abs(Turned(10)), "schneller Ball dreht nicht schneller"); Check(Turned(0, Phase.Serve) != 0, "steht beim Aufschlag still");
    }

    static void StageFollows()
    {
        var m = new Match(new Params(), 2, 1); var s = new Stage(m, new Rgba[3]); s.Update(0.02f, 1.78f);
        Check(Of(s, Pic.Ball).All(x => !x.On), "Ball schon vor dem Spiel sichtbar"); Check(Of(s, Pic.Blob).Count(x => x.On) == 3, "drei Blobs");
        m.Start(1); s.Update(0.02f, 1.78f); var ball = Of(s, Pic.Ball)[0]; Check(ball.On && (ball.At - m.ShownBall).Length < 1e-3f && Math.Abs(ball.Size.X - 1.26f) < 1e-3f, "Ball am falschen Ort oder falsch gross");
        Check(Of(s, Pic.Drop).All(x => !x.On), "Tropfen ohne Beruehrung");
        Drop(m, -7.5f, 2.6f); m.Blobs[0].Pos = new Vec(-7.5f, 0); StepUntil(m, () => m.Ball.Vel.Y > 0); s.Update(0.02f, 1.78f); int drops = Of(s, Pic.Drop).Count(x => x.On);
        Check(drops >= 3 && drops <= 10, $"{drops} Tropfen nach der Beruehrung"); for (int i = 0; i < 60; i++) s.Update(0.02f, 1.78f); Check(Of(s, Pic.Drop).All(x => !x.On), "Tropfen bleiben liegen");
        m.Remote[1] = true; m.Blobs[1].Pos = new Vec(0, -50); s.Update(0.02f, 1.78f); Check(Of(s, Pic.Blob).Count(x => x.On) == 2, "Blob eines gegangenen Spielers noch da");
    }
}
