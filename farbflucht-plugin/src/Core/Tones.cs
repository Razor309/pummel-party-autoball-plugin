using System;

namespace Farbflucht.Core
{
    public enum Tone { Peek, Sweep, Jump, Double, Side, Up, Down, Hit, Land, Out, Trophy, Nobody, Count3, Go, Count }

    /// <summary>All sounds and the music are computed, nothing is loaded and nothing comes from the original.</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        static double Sin(double cycles) => Math.Sin(cycles * 2 * Math.PI);
        static double Tri(double cycles) => 4 * Math.Abs(cycles - Math.Floor(cycles + .5)) - 1;
        static double Hz(double note) => 440 * Math.Pow(2, (note - 69) / 12);
        static double Hump(double x) => x <= 0 || x >= 1 ? 0 : Math.Sin(Math.PI * x);

        /// Noise of which only a band is left.
        sealed class Band
        {
            readonly Random _rnd; double _low, _band;
            public Band(int seed) { _rnd = new Random(seed); }
            public double Next(double hz, double narrow = .7)
            {
                double f = 2 * Math.Sin(Math.PI * Math.Min(hz, Rate / 7.0) / Rate);
                _low += f * _band; _band += f * (_rnd.NextDouble() * 2 - 1 - _low - narrow * _band);
                return _band;
            }
        }

        static float[] Make(double seconds, Func<double, double> wave)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = (float)(wave(i / (double)Rate) * Math.Min(1, i / (.001 * Rate)) * Math.Min(1, (d.Length - 1 - i) / (.015 * Rate)));
            return Fit(d, .9);
        }

        static float[] Fit(float[] d, double peak)
        {
            double most = 1e-9; foreach (float v in d) most = Math.Max(most, Math.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] = (float)(d[i] * peak / most);
            return d;
        }

        public static float[] Compute(Tone tone)
        {
            var a = new Band((int)tone + 1); var b = new Band((int)tone + 50);
            switch (tone)
            {
                // Paper: many short crackles that come out for a fifth of a second and go back again.
                case Tone.Peek: { double e = 0; var r = new Random(3); return Make(.5, t => { if (r.NextDouble() < 260.0 / Rate * (t < .22 ? 1 : .5)) e = .4 + .6 * r.NextDouble(); e *= .9965; return a.Next(t < .22 ? 2600 + 6000 * t : 3900 - 3000 * (t - .22), .6) * (.18 + e) * (Hump(t / .3) + .5 * Hump((t - .2) / .3)); }); }
                // One sheet drawn across the whole picture: 0.4 s, loudest in the middle.
                case Tone.Sweep: return Make(.5, t => a.Next(500 + 4200 * Math.Pow(Math.Min(1, t / .4), 1.5), .75) * Math.Pow(Hump(t / .5), 1.4) + .35 * b.Next(260) * Hump(t / .4) + .5 * Sin(110 * t - 40 * t * t) * Math.Exp(-18 * Math.Abs(t - .36)));
                case Tone.Jump: return Make(.16, t => (Tri(300 * t + 1100 * t * t) + .3 * Sin(600 * t + 2200 * t * t)) * Math.Exp(-14 * t));
                case Tone.Double: return Make(.19, t => (Tri(430 * t + 1700 * t * t) + .4 * Sin(1290 * t + 5100 * t * t)) * Math.Exp(-13 * t) + .3 * a.Next(3500) * Math.Exp(-40 * t));
                case Tone.Side: return Make(.2, t => a.Next(900 + 2600 * Hump(t / .2), .6) * Math.Pow(Hump(t / .2), 1.5));
                case Tone.Up: return Make(.24, t => a.Next(700 + 13000 * t, .55) * Math.Pow(Hump(t / .24), 1.3) + .25 * Sin(280 * t + 1500 * t * t) * Hump(t / .24));
                case Tone.Down: return Make(.26, t => a.Next(3400 * Math.Exp(-7 * t) + 300, .55) * Math.Pow(Hump(t / .26), 1.2) + .35 * Sin(640 * t - 1000 * t * t) * Hump(t / .26));
                case Tone.Hit: return Make(.22, t => Math.Tanh(2.2 * Sin(210 * t - 260 * t * t) * Math.Exp(-17 * t)) + 1.1 * a.Next(1900, .7) * Math.Exp(-38 * t) + .4 * b.Next(4800, .5) * Math.Exp(-90 * t));
                case Tone.Land: return Make(.09, t => Sin(130 * t - 300 * t * t) * Math.Exp(-45 * t) + .5 * a.Next(700) * Math.Exp(-55 * t));
                // Slips down, then a wooden knock.
                case Tone.Out: return Make(.55, t => (t < .32 ? (Tri(720 * t - 900 * t * t) * .7 + .2 * Sin(1440 * t - 1800 * t * t)) * Hump(.12 + t / .36) : 0) + (t > .3 ? 1.2 * Sin(150 * (t - .3) - 120 * (t - .3) * (t - .3)) * Math.Exp(-26 * (t - .3)) + a.Next(1100) * .8 * Math.Exp(-60 * (t - .3)) : 0));
                case Tone.Trophy: return Phrase(new[] { (0.0, 69), (.1, 73), (.2, 76), (.3, 81), (.3, 76), (.5, 78), (.6, 81), (.6, 85), (.6, 76) }, 1.7);
                case Tone.Nobody: return Phrase(new[] { (0.0, 64), (.22, 63), (.44, 62), (.66, 57), (.66, 60), (.66, 54) }, 1.5);
                case Tone.Count3: return Make(.14, t => (Sin(660 * t) + .4 * Sin(1980 * t)) * Math.Exp(-22 * t));
                default: return Make(.45, t => (Sin(990 * t) + .5 * Sin(1320 * t) + .3 * Sin(2970 * t)) * Math.Exp(-8 * t));
            }
        }

        static float[] Phrase((double At, int Note)[] notes, double seconds)
        {
            var d = new float[(int)(seconds * Rate)]; foreach (var (at, note) in notes) Brass(d, at, note, .3, at >= notes[notes.Length - 1].At ? 3.2 : 9, false);
            for (int i = 0; i < Rate / 50; i++) d[d.Length - 1 - i] *= i * 50f / Rate;
            return Fit(d, .85);
        }

        // ---------------------------------------------------------------- instruments, each adds itself to the track

        static void Add(float[] d, double at, double seconds, bool round, Func<double, double> wave)
        {
            int from = (int)Math.Round(at * Rate), n = (int)(seconds * Rate); if (from < 0) from += d.Length;
            for (int i = 0; i < n; i++)
            {
                int k = from + i; if (k >= d.Length) { if (!round) return; k %= d.Length; }                 // what rings beyond the end belongs to the beginning: no seam
                d[k] += (float)(wave(i / (double)Rate) * Math.Min(1, i / 60.0) * Math.Min(1, (n - 1 - i) / 300.0));
            }
        }

        static void Brass(float[] d, double at, double note, double loud, double fall, bool round)
        {
            double f = Hz(note), bright = 5; Add(d, at, Math.Min(1.2, 4.5 / fall), round, t => { double x = 0, cut = bright * (.35 + Math.Min(1, t * 40)) * Math.Exp(-fall * .5 * t); for (int h = 1; h <= 7; h++) x += Sin(f * h * t) / h * Math.Exp(-h / cut); return loud * 1.6 * x * Math.Exp(-fall * t); });
        }
        static void Bass(float[] d, double at, double note, double loud, double beat) { double f = Hz(note); Add(d, at, beat * .95, true, t => loud * (Sin(f * t) + .45 * Sin(2 * f * t) * Math.Exp(-9 * t) + .2 * Sin(3 * f * t) * Math.Exp(-16 * t)) * Math.Exp(-3.2 * t)); }
        /// A vibraphone, more or less.
        static void Vibes(float[] d, double at, double note, double loud) { double f = Hz(note); Add(d, at, .7, true, t => loud * (Sin(f * t) + .35 * Sin(3.98 * f * t) * Math.Exp(-14 * t) + .1 * Sin(9.9 * f * t) * Math.Exp(-40 * t)) * (1 + .18 * Sin(6 * t)) * Math.Exp(-6 * t)); }
        static void Organ(float[] d, double at, double note, double loud, double seconds) { double f = Hz(note); Add(d, at, seconds, true, t => loud * (Sin(f * t) + .7 * Sin(2 * f * t) + .4 * Sin(3 * f * t) + .25 * Sin(4 * f * t)) * Math.Exp(-2 * t)); }

        /// <summary>A little chase through the night in A minor, 16 bars of four beats. One bar lasts exactly as long as one colour, and the first beat of a bar is the
        /// moment in which the new colour starts to sweep across: the fill before it can be heard coming.</summary>
        public const int Bars = 16;
        public static float[] Music(double bar)
        {
            double beat = bar / 4, swing = beat * .62; var d = new float[(int)Math.Round(Bars * bar * Rate)]; var hat = new Band(91); var snare = new Band(92); var crash = new Band(93);
            int[][] chords = { new[] { 57, 60, 64, 67 }, new[] { 57, 60, 62, 66 }, new[] { 57, 60, 64, 67 }, new[] { 57, 60, 62, 66 }, new[] { 57, 60, 64, 65 }, new[] { 56, 59, 62, 64 }, new[] { 57, 60, 64, 67 }, new[] { 56, 59, 62, 64 } };
            int[][] walk = { new[] { 45, 48, 52, 49 }, new[] { 50, 54, 57, 46 }, new[] { 45, 52, 55, 51 }, new[] { 50, 48, 47, 42 }, new[] { 41, 45, 48, 53 }, new[] { 52, 50, 47, 44 }, new[] { 45, 43, 42, 41 }, new[] { 40, 44, 47, 44 } };
            // half beats, -1 = rest; the second eighth of a beat comes late
            int[][] tune =
            {
                new[] { 69, -1, 72, 74, -1, 76, -1, 74 }, new[] { 72, -1, -1, 69, -1, 66, 69, -1 }, new[] { 69, -1, 72, 74, -1, 76, -1, 79 }, new[] { 78, -1, 74, -1, 72, -1, -1, -1 },
                new[] { 77, -1, 76, 72, -1, 69, -1, 72 }, new[] { 71, -1, 68, -1, 64, -1, 68, 71 }, new[] { 69, -1, -1, 64, 67, -1, 69, -1 }, new[] { -1, -1, -1, -1, 64, 68, 71, 74 },
                new[] { 81, -1, -1, 79, -1, 76, -1, 72 }, new[] { 74, -1, 78, -1, 81, -1, 78, -1 }, new[] { 81, -1, -1, 79, -1, 76, 74, 72 }, new[] { 74, -1, -1, 69, 66, -1, -1, -1 },
                new[] { 65, 69, 72, 77, -1, 76, -1, 72 }, new[] { 71, 74, 76, 80, -1, 76, -1, 74 }, new[] { 72, -1, 69, -1, 64, -1, 63, 62 }, new[] { 64, -1, -1, -1, -1, -1, -1, -1 },
            };
            for (int b = 0; b < Bars; b++)
            {
                double at = b * bar; var c = chords[b % 8]; bool second = b >= 8;
                for (int q = 0; q < 4; q++)
                {
                    double t0 = at + q * beat; Bass(d, t0, walk[b % 8][q] - (walk[b % 8][q] > 52 ? 12 : 0), .42, beat);
                    if (q % 2 == 0) Add(d, t0, .28, true, t => .85 * Math.Tanh(1.8 * Sin(50 * t + 5.5 * (1 - Math.Exp(-32 * t)) / 1.5) * Math.Exp(-11 * t)));
                    else Add(d, t0, .2, true, t => .34 * snare.Next(2100, .8) * Math.Exp(-19 * t) + .22 * Sin(190 * t) * Math.Exp(-26 * t));
                    Add(d, t0, .12, true, t => .13 * hat.Next(6200, .4) * Math.Exp(-34 * t)); if (q % 2 == 1) Add(d, t0 + swing, .1, true, t => .11 * hat.Next(6200, .4) * Math.Exp(-46 * t));
                }
                // Chords between the beats
                foreach (double s in second ? new[] { swing, 2 * beat + swing, 3 * beat } : new[] { beat + swing, 3 * beat }) foreach (int n in c) Organ(d, at + s, n, .042, beat * .38);
                for (int e = 0; e < 8; e++) if (tune[b][e] > 0) { double when = at + e / 2 * beat + (e % 2 == 1 ? swing : 0); Vibes(d, when, tune[b][e], .2); if (second) Brass(d, when, tune[b][e] - 12, .05, 9, true); }
                // The fill: while the new colour shows itself (0.52 s before the next bar), quicker and louder
                for (int k = 0; k < 4; k++) { double when = at + bar - .4 + .1 * k, loud = .08 + .05 * k; Add(d, when, .1, true, t => loud * (snare.Next(2600, .8) + .5 * Sin(230 * t)) * Math.Exp(-36 * t)); }
                Add(d, at, .7, true, t => (b % 4 == 0 ? .2 : .1) * crash.Next(5200, .5) * Math.Exp(-6 * t));
            }
            // A soft ceiling instead of single peaks
            for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(1.15 * d[i]);
            return Fit(d, .9);
        }

        /// <summary>Place in the music (0 to 1) that belongs to a time after GO.</summary>
        public static double MusicAt(double time, Params p) { double t = (time - p[P.PeekTime] - p[P.BackTime]) / (Bars * p[P.Beat]); return t - Math.Floor(t); }
    }
}
