using System;

namespace Vollschwung.Core
{
    public enum Tone { Swing, Hit1, Hit2, Hit3, Hit4, Charged, Bunt, Wall, Rise, Struck, Out, Finale, NewBall, Count }

    /// <summary>All sounds and the music are computed, nothing is loaded and nothing comes from the original.</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        static double Sin(double cycles) => Math.Sin(cycles * 2 * Math.PI);
        static double Saw(double cycles) => 2 * (cycles - Math.Floor(cycles + 0.5));

        /// Noise of which only a band is left.
        sealed class Band
        {
            readonly Random _rnd; double _low, _band;
            public Band(int seed) { _rnd = new Random(seed); }
            public double Next(double hz, double narrow = 0.7)
            {
                double f = 2 * Math.Sin(Math.PI * Math.Min(hz, Rate / 7.0) / Rate);
                _low += f * _band;
                _band += f * (_rnd.NextDouble() * 2 - 1 - _low - narrow * _band);
                return _band;
            }
        }

        static float[] Make(double seconds, Func<double, double> wave, bool loop = false)
        {
            var d = new float[(int)(seconds * Rate)]; double most = 1e-9;
            for (int i = 0; i < d.Length; i++)
            {
                double edge = loop ? 1 : Math.Min(1, i / (0.001 * Rate)) * Math.Min(1, (d.Length - 1 - i) / (0.02 * Rate));
                d[i] = (float)(wave(i / (double)Rate) * edge); most = Math.Max(most, Math.Abs(d[i]));
            }
            for (int i = 0; i < d.Length; i++) d[i] = (float)(d[i] * 0.9 / most);
            return d;
        }

        public static float[] Compute(Tone tone)
        {
            var a = new Band((int)tone + 1); var b = new Band((int)tone + 50);
            switch (tone)
            {
                case Tone.Swing: return Make(0.2, t => a.Next(700 + 2600 * Math.Sin(Math.PI * t / 0.2), 0.8) * Math.Pow(Math.Sin(Math.PI * t / 0.2), 2));
                // The faster the ball, the deeper and longer
                case Tone.Hit1: return Hit(a, 0.16, 330, 22);
                case Tone.Hit2: return Hit(a, 0.3, 230, 13);
                case Tone.Hit3: return Hit(a, 0.6, 150, 7);
                case Tone.Hit4: return Make(1.3, t => Math.Tanh(2.4 * Sin(88 * t - 26 * t * t) * Math.Exp(-3.2 * t)) + a.Next(3800 * Math.Exp(-7 * t) + 200, 0.8) * 1.1 * Math.Exp(-6 * t) + 0.3 * Sin(1320 * t) * Math.Exp(-18 * t));
                case Tone.Charged: return Make(0.5, t => (Sin(660 * t) + Sin(990 * t) + 0.6 * Sin(1320 * t)) * Math.Exp(-9 * t) + a.Next(5000, 0.5) * 0.3 * Math.Exp(-12 * t));
                case Tone.Bunt: return Make(0.22, t => Sin(420 * t + 500 * t * t) * Math.Exp(-16 * t) + 0.2 * a.Next(1800) * Math.Exp(-60 * t));
                case Tone.Wall: return Make(0.18, t => a.Next(1500, 0.9) * Math.Exp(-38 * t) + 0.8 * Sin(180 * t - 150 * t * t) * Math.Exp(-28 * t));
                // Ends exactly when the ball flies off
                case Tone.Rise: return Make(0.5, t => (Sin(220 * t + 660 * t * t) + 0.35 * Sin(440 * t + 1320 * t * t)) * Math.Pow(t / 0.5, 1.6));
                case Tone.Struck: return Make(0.35, t => a.Next(2600 * Math.Exp(-8 * t) + 300, 0.6) * Math.Exp(-14 * t) + 1.1 * Sin(120 * t - 90 * t * t) * Math.Exp(-9 * t));
                case Tone.Out: return Make(1.0, t => a.Next(1200 * Math.Exp(-3 * t) + 150) * Math.Exp(-4.5 * t) + 0.8 * Sin(300 * t - 130 * t * t) * Math.Exp(-4 * t));
                // A push of bass, then 0.3 seconds of silence before the figure flies off
                case Tone.Finale: return Make(2.6, t => t < 1.6 ? Math.Tanh(2 * Sin(52 * t)) * Math.Exp(-1.3 * t) + a.Next(900, 0.7) * 0.5 * Math.Exp(-4 * t) : t < 1.9 ? 0 : 1.3 * Sin(95 * (t - 1.9) - 35 * (t - 1.9) * (t - 1.9)) * Math.Exp(-6 * (t - 1.9)) + b.Next(3000 * Math.Exp(-6 * (t - 1.9)) + 200) * Math.Exp(-5 * (t - 1.9)));
                default: return Make(0.6, t => (Sin(523 * t) * Math.Exp(-8 * t) + (t > 0.12 ? Sin(784 * t) * Math.Exp(-7 * (t - 0.12)) : 0)) * 0.7);
            }
        }

        static float[] Hit(Band noise, double seconds, double hz, double fall)
            => Make(seconds, t => Math.Tanh(1.8 * Sin(hz * t - hz * 0.4 * t * t) * Math.Exp(-fall * t)) + noise.Next(2600, 0.6) * 0.8 * Math.Exp(-fall * 2.4 * t) + 0.25 * Sin(hz * 6.1 * t) * Math.Exp(-fall * 3 * t));

        /// 120 beats per minute, 8 bars, runs into itself without a gap.
        public static float[] Music()
        {
            const double beat = 0.5; var hat = new Band(91); var clap = new Band(92);
            int[] roots = { 45, 45, 41, 43, 45, 45, 48, 43 }; int[] bass = { 0, -99, 0, 12, -99, 0, 7, 12 }, tune = { 12, -99, 15, 19, -99, 17, 15, -99, 12, -99, 10, 12, -99, 7, 10, -99 };
            double Hz(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);
            return Make(16, t =>
            {
                int bar = (int)(t / 2) % 8; double b = t / beat, inBeat = b - Math.Floor(b), s = inBeat * beat;
                double kick = Math.Tanh(2.2 * Sin(48 * s + 7 * (1 - Math.Exp(-30 * s)) / 1.4) * Math.Exp(-7 * s)), duck = Math.Min(1, 0.25 + inBeat * 1.6);
                int eighth = (int)(t / 0.25); double e = t - eighth * 0.25;
                double low = bass[eighth % 8] < -50 ? 0 : (Saw(Hz(roots[bar] + bass[eighth % 8] - 12) * t) * 0.5 + Sin(Hz(roots[bar] + bass[eighth % 8] - 12) * t)) * Math.Exp(-7 * e) * duck;
                int six = (int)(t / 0.125); double q = t - six * 0.125; int n = tune[six % 16];
                double lead = bar % 4 == 3 || n < -50 ? 0 : (Saw(Hz(roots[bar] + n + 12) * t) + Saw(Hz(roots[bar] + n + 12) * 1.006 * t)) * Math.Exp(-16 * q) * 0.22;
                double noise = hat.Next(6000, 0.5), h = noise * 0.28 * Math.Exp(-45 * (six % 2 == 0 && eighth % 2 == 1 ? q : 0.1 + q));
                double c = ((int)b % 2 == 1 ? clap.Next(1700, 0.9) * Math.Exp(-17 * s) : clap.Next(1700, 0.9) * 0) * 0.75;
                double chord = 0; foreach (int k in new[] { 0, 3, 7 }) chord += Saw(Hz(roots[bar] + k + (k == 3 && roots[bar] != 45 ? 1 : 0) + 12) * t); chord *= 0.07 * duck;
                double edge = Math.Min(1, Math.Min(t, 16 - t) / 0.004);
                return (kick * 0.95 + low * 0.45 + lead + h + c + chord) * edge;
            }, true);
        }
    }
}
