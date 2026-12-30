using System;
using System.Linq;
using Dodgeball.Core;

/// The sounds are computed. Nobody hears them here, but silence, clipping, clicks and mix-ups can be measured.
static partial class Tests
{
    static double Loud(float[] d, double from, double to) { int a = (int)(from * d.Length), b = (int)(to * d.Length); double s = 0; for (int i = a; i < b; i++) s += d[i] * d[i]; return Math.Sqrt(s / (b - a)); }

    /// Strength of one frequency.
    static double Part(float[] d, double hz) { double x = 0, y = 0; for (int i = 0; i < d.Length; i++) { double w = 2 * Math.PI * hz * i / Tones.Rate; x += d[i] * Math.Cos(w); y += d[i] * Math.Sin(w); } return Math.Sqrt(x * x + y * y) / d.Length; }

    static void Sounds()
    {
        foreach (var (name, d, seconds) in new[] { ("Stoss", Tones.Blast(), 0.45), ("Rueckschlag", Tones.Deflect(), 0.45), ("Explosion", Tones.Explosion(), 1.1), ("Start", Tones.Launch(), 0.7), ("Piep", Tones.Beep(), 0.08), ("Alarm", Tones.Alarm(0), 0.42) })
        {
            Near(d.Length / (float)Tones.Rate, (float)seconds, 0.01f, name + ": Laenge");
            Check(d.All(x => !float.IsNaN(x) && Math.Abs(x) <= 1), name + ": uebersteuert"); Near(d.Max(x => Math.Abs(x)), 0.9f, 0.01f, name + ": lauteste Stelle");
            Check(Math.Abs(d[0]) < 0.05f && Math.Abs(d[d.Length - 1]) < 0.01f, name + ": knackt am Anfang oder Ende");
            Check(Loud(d, 0.75, 1) < 0.5 * Loud(d, 0, 0.5), name + ": klingt nicht aus");
            double mean = d.Average(); Check(Math.Abs(mean) < 0.03, name + ": verschoben " + mean);
        }
        var beep = Tones.Beep(); Check(Part(beep, 1250) > 4 * Part(beep, 523), "Piepen der Rakete ist mit dem Alarm zu verwechseln");
        // Measured in V1 at 40.23 s: full after 0.03 s, holds for 0.17 s, a quarter after another 0.18 s; even between 0.6 and 5 kHz.
        var b = Tones.Blast(); double At(double t) => Loud(b, (t - 0.02) / 0.45, (t + 0.02) / 0.45);
        Check(At(0.16) > 0.7 * At(0.06), "Stoss haelt nicht: " + At(0.16) / At(0.06)); double end = At(0.36) / At(0.1); Check(end > 0.12 && end < 0.4, "Stoss klingt falsch aus: " + end);
        double Over(double from, double to) { double s = 0; int n = 0; for (double f = from; f < to; f += 23) { s += Math.Pow(Part(b, f), 2); n++; } return 10 * Math.Log10(s / n); }
        double low = Over(600, 1200), mid = Over(1200, 2400), high = Over(2400, 4800); Check(Math.Max(low, Math.Max(mid, high)) - Math.Min(low, Math.Min(mid, high)) < 7, $"Stoss klingt zu eng: {low:0} {mid:0} {high:0} dB");
        Check(Tones.Blast().SequenceEqual(Tones.Blast()), "Ton ist jedes Mal anders");
    }

    /// To listen to them without the game: Dodgeball.Tests.dll Toene <folder>
    static void WriteSounds(string folder)
    {
        System.IO.Directory.CreateDirectory(folder);
        foreach (var (name, d) in new[] { ("Stoss", Tones.Blast()), ("Rueckschlag", Tones.Deflect()), ("Explosion", Tones.Explosion()), ("Start", Tones.Launch()), ("Piep", Tones.Beep()), ("Alarm1", Tones.Alarm(0)), ("Alarm2", Tones.Alarm(1)), ("Alarm3", Tones.Alarm(2)), ("Alarm4", Tones.Alarm(3)) })
        {
            using var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder, name + ".wav")));
            void Text(string s) => w.Write(System.Text.Encoding.ASCII.GetBytes(s));
            Text("RIFF"); w.Write(36 + d.Length * 2); Text("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Tones.Rate); w.Write(Tones.Rate * 2); w.Write((short)2); w.Write((short)16);
            Text("data"); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(x * 32000));
        }
    }

    static void ShakeOfTheCamera()
    {
        var s = new Shake(); Check(s.Step(0.016f).Length == 0, "wackelt ohne Treffer");
        s.Hit(1); s.Hit(1);                                                    // two at once must not be twice as strong
        float most = 0, late = 0;
        for (int i = 1; i <= 60; i++) { float a = s.Step(1 / 60f).Length; most = Math.Max(most, a); if (i > 27) late = Math.Max(late, a); }
        Check(most > 0.8f && most < 3.5f, "Ausschlag " + most + " Grad"); Check(late == 0, "wackelt nach 0,45 s noch");
        s.Hit(0.3f); float weak = 0; for (int i = 0; i < 30; i++) weak = Math.Max(weak, s.Step(1 / 60f).Length);
        Check(weak > 0 && weak < most * 0.5f, "schwacher Treffer wackelt zu stark: " + weak);
        Near(Shake.At(0), 1, 0.001f, "am Treffpunkt"); Near(Shake.At(6), 0.5f, 0.001f, "halbe Entfernung"); Near(Shake.At(30), 0, 0, "weit weg");
    }

    /// The effects need to know where the rocket came from: the body flies off in that direction.
    static void EventsKnowTheWay()
    {
        var w = new World(true, 0, new Tuning(), new Arena(), 5);
        w.Add(1, true, new Vec3(-8, 0, 0)); w.Add(2, true, new Vec3(8, 0, 0));
        w.Launch(0, new Vec3(0, 3, 0)); Happened? hit = null;
        for (int i = 0; i < 1200 && hit == null; i++) { w.Step(s => false); while (w.Events.Count > 0) { var e = w.Events.Dequeue(); if (e.Kind == What.Out) hit = e; } }
        Check(hit != null, "niemand getroffen");
        var way = hit.Value.Dir; Near(way.Length, 1, 0.01f, "Richtung fehlt");
        Check(way.X * (hit.Value.Player == 1 ? -1 : 1) > 0.5f, "Richtung zeigt nicht zum Getroffenen: " + way);
    }
}
