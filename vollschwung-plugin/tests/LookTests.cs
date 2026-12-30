using System;
using System.Linq;
using System.Reflection;
using Vollschwung.Core;

static partial class Tests
{
    static void LookTests()
    {
        // Everything in the picture, nothing behind the score bar. The slab with the board stands 0.8 in front of the figures and so appears a bit larger.
        float lowest = 1, top = 0, side = 0;
        foreach (int players in new[] { 2, 4, 6, 8 })
            foreach (float aspect in new[] { 4f / 3, 16f / 10, 16f / 9, 21f / 9, 32f / 9 })
            {
                var a = Arena.For(players); float w = a.Width * Rules.U, h = a.Height * Rules.U;
                Scenery.View(w, h, aspect, out float wide, out float middle);
                float distance = wide / 2 / (0.57735f * aspect), near = distance / (distance - 0.8f), high = wide / aspect;
                lowest = Math.Min(lowest, 0.5f + (Scenery.BoardHeight(w) - 0.85f - middle) * near / high);
                top = Math.Max(top, 0.5f + (h + 0.09f - middle) * near / high); side = Math.Max(side, (w + 0.18f) * near / wide);
            }
        Check("Tafel steht ueber der Punkteleiste (unterste 10 %)", lowest > 0.105f, $"tiefster Punkt {lowest:P1}");
        Check("Halle ist ganz im Bild", top < 0.995f && side < 0.995f, $"oben {top:P1}, Breite {side:P1}");

        var c = new Canvas(); bool good = true; int most = 0;
        bool Fine() { most = Math.Max(most, c.Triangles.Count / 3); return c.Triangles.All(i => i < c.Points.Count) && c.Points.All(p => !float.IsNaN(p.X + p.Y + p.Z + p.U + p.V) && Math.Abs(p.X) < 200 && p.C.A >= 0 && p.C.A <= 1.001f); }
        foreach (int players in new[] { 2, 6, 8 }) { c.Clear(); var a = Arena.For(players); Scenery.Backdrop(c, a.Width * Rules.U, a.Height * Rules.U, Scenery.Palette.Night); Scenery.Hall(c, a.Width * Rules.U, a.Height * Rules.U, Scenery.Palette.Red); good &= Fine(); }
        Check("Halle und Hintergrund sind heil", good, $"hoechstens {most} Dreiecke");

        // A whole round of bots through picture and trail at every speed
        most = 0; good = true;
        var sparks = new Sparks(); var ball = new BallLook(); var rnd = new Random(3);
        for (int i = 0; i < 3000; i++)
        {
            float speed = (float)Math.Pow(10, rnd.NextDouble() * 6), time = i / 60f; var at = new Vec(rnd.Next(-8, 8), rnd.Next(0, 7)); var dir = new Vec(1, 0);
            if (i % 9 == 0) sparks.Hit(at, dir, speed, Col.White, i % 2 == 0, i % 27 == 0);
            if (i % 5 == 0) sparks.Wall(at, dir, speed);
            if (i % 200 == 0) { sparks.Out(at, dir, speed, Col.White, Col.White); sparks.Struck(at, speed); sparks.NewBall(at); }
            var b = new Ball { Mode = (Mode)(i % 5), Pos = at, Dir = dir, Speed = speed, By = (short)(i % 4 - 1), Stop = (short)(i % 3 == 0 ? i % 118 : 0), StopTotal = 118 };
            c.Clear(); ball.Pass(at, speed, Col.White, time); ball.Draw(c, at, b, Col.White, i % 2 == 0, time, 0.5f); sparks.Draw(c, 1 / 60f); Scenery.Board(c, -1, (long)speed, (i % 11) / 10f, Col.White, time, i % 2, 2); good &= Fine();
        }
        Check("Ball, Spur, Tafel und Funken bis Tempo 1.000.000", good, $"hoechstens {most} Dreiecke je Bild");

        var light = new Flash(); int lit = 0, starts = 0; float before = 0, strongest = 0;
        for (int i = 0; i < 6000; i++)                                              // 100 s with a hit every quarter second, always faster
        {
            float now = i / 60f, a; if (i % 15 == 0) light.Hit(20 * (float)Math.Pow(1.03, i / 15), now);
            a = light.Alpha(now); if (a > 0) lit++; if (a > before) starts++; before = a; strongest = Math.Max(strongest, a);
        }
        Check("Blitz: schwach, kurz und selten", strongest < 0.3f && starts >= 5 && starts <= 50 && lit < 6000 * 0.06, $"{starts} in 100 s, zusammen {lit / 60f:0.0} s hell, hoechstens {strongest:P0}");
        var players8 = new[] { 0x5A2D0C, 0xFFB32E, 0x6F3FE0, 0xE00000, 0x103A9E, 0x0B5A1E, 0x202020, 0xFFFFFF, 0x000000 }.Select(x => Col.Hex(x)).ToArray();
        Check("Dunkle Spielerfarben sind lesbar", players8.All(x => Col.Contrast(x.Readable(), Col.Hex(0x232842)) >= 3.6f), $"kleinster Abstand vorher {players8.Min(x => Col.Contrast(x, Col.Hex(0x232842))):0.0}, jetzt {players8.Min(x => Col.Contrast(x.Readable(), Col.Hex(0x232842))):0.0}");
        Check("Helle Farben bleiben, wie sie sind", Col.Hex(0xFFB32E).Readable().Equals(Col.Hex(0xFFB32E)));

        good = true;
        foreach (St st in Enum.GetValues(typeof(St)).Cast<St>().Where(x => x != St.Count))
            for (int move = 0; move <= 6; move++) for (short frame = 0; frame < 60; frame++) for (int frozen = 0; frozen < 2; frozen++)
            {
                if (st == St.Swing && move == 0) continue;
                float k = Poses.Get(new Fighter { State = st, Move = (Move)move, Frame = frame, Charge = frame, Frozen = frozen == 1, Facing = 1 }, T, 0.5f, out var p);
                foreach (var f in typeof(Pose).GetFields()) good &= Math.Abs((float)f.GetValue(p)) < 400;
                good &= k >= 0 && k <= 1;
            }
        Check("Jede Haltung ist gueltig", good);

        double Loud(float[] d, double from, double to) { double s = 0; int a = (int)(from * Tones.Rate), b = Math.Min(d.Length, (int)(to * Tones.Rate)); for (int i = a; i < b; i++) s += d[i] * d[i]; return Math.Sqrt(s / (b - a)); }
        var end = Tones.Compute(Tone.Finale);
        Check("Letzter Treffer: Bass, 0,3 s Stille, Abflug", Loud(end, 0, 0.5) > 0.2 && Loud(end, 1.62, 1.88) < 0.001 && Loud(end, 1.92, 2.1) > 0.1);
        var hits = new[] { Tone.Hit1, Tone.Hit2, Tone.Hit3, Tone.Hit4 }.Select(Tones.Compute).ToArray();
        Check("Treffer werden laenger", hits[0].Length < hits[1].Length && hits[1].Length < hits[2].Length && hits[2].Length < hits[3].Length);
        var music = Tones.Music();
        Near("Musik: 8 Takte bei 120 Schlaegen (s)", music.Length / (double)Tones.Rate, 16, 0.001);
        Check("Musik laeuft ohne Knacken in sich zurueck", Math.Abs(music[0] - music[music.Length - 1]) < 0.02);

        string[] All(bool german)
        {
            Texts.German = german;
            return typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Static).Select(p => (string)p.GetValue(null)).Concat(new[] { Texts.Out("A"), Texts.OutBy("A", "B", 9), Texts.Without("A") }).ToArray();
        }
        var de = All(true); var en = All(false);
        Check("Jeder Text in beiden Sprachen", de.Zip(en, (x, y) => x != y && x.Length > 1 && y.Length > 1).All(x => x), de.Length + " Texte");
    }
}
