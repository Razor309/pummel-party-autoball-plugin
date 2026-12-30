using System;

namespace Pfeilhagel.Core
{
    public enum Tone : byte { Shot, Stick, Catch, Hit, Bang, Stomp, Jump, Land, Dodge, Pick, PodIn, PodOpen, Shield, Frost, Go, End, Empty, Count }

    /// <summary>All sounds are computed, nothing is loaded. Plain samples, so they can be measured without the game.</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        static double Sin(double cycles) => Math.Sin(cycles * 2 * Math.PI);
        static double Up(double t, double s) => Math.Min(1, t / s);

        /// Noise of which only a band is left. The band may move.
        sealed class Band
        {
            readonly Random _r; double _low, _band; public Band(int seed) { _r = new Random(seed); }
            public double Next(double hz, double narrow = 0.7)
            {
                double f = 2 * Math.Sin(Math.PI * Math.Min(hz, Rate / 7.0) / Rate); _low += f * _band; double high = _r.NextDouble() * 2 - 1 - _low - narrow * _band; _band += f * high; return _band;
            }
        }

        /// A plucked string.
        static Func<double> String(double hz, double damp, int seed)
        {
            var r = new Random(seed); var d = new double[(int)(Rate / hz)]; for (int i = 0; i < d.Length; i++) d[i] = r.NextDouble() * 2 - 1; int at = 0;
            return () => { double x = d[at]; int next = (at + 1) % d.Length; d[at] = (d[at] + d[next]) / 2 * damp; at = next; return x; };
        }

        static float[] Make(double seconds, double loud, Func<double, double> wave)
        {
            var d = new float[(int)(seconds * Rate)]; double most = 1e-9;
            for (int i = 0; i < d.Length; i++) { d[i] = (float)(wave(i / (double)Rate) * Math.Min(1, i / (0.002 * Rate)) * Math.Min(1, (d.Length - 1 - i) / (0.02 * Rate))); most = Math.Max(most, Math.Abs(d[i])); }
            for (int i = 0; i < d.Length; i++) d[i] = (float)(d[i] * loud / most); return d;
        }

        /// Bells, one after the other.
        static double Chime(double t, double apart, params double[] hz) { double x = 0; for (int i = 0; i < hz.Length; i++) { double q = t - i * apart; if (q > 0) x += (Sin(hz[i] * q) + 0.35 * Sin(hz[i] * 2.76 * q) * Math.Exp(-12 * q)) * Math.Exp(-7 * q) * Up(q, 0.003); } return x; }

        public static float[] Of(Tone tone)
        {
            var a = new Band((int)tone + 1); var b = new Band((int)tone + 50);
            switch (tone)
            {
                case Tone.Shot: { var s = String(196, 0.985, 3); return Make(0.28, 0.7, t => 0.7 * s() * Math.Exp(-16 * t) + a.Next(2600 - 5000 * t, 0.8) * Math.Exp(-15 * t)); }
                case Tone.Stick: return Make(0.2, 0.6, t => Sin(310 * t - 260 * t * t) * Math.Exp(-34 * t) + 0.5 * a.Next(1700, 0.5) * Math.Exp(-70 * t) + 0.25 * Sin(37 * t) * Sin(620 * t) * Math.Exp(-18 * t));
                case Tone.Catch: { var s = String(587, 0.996, 5); return Make(0.55, 0.85, t => 0.6 * s() * Math.Exp(-7 * t) + 0.55 * Chime(t, 0.055, 880, 1175, 1760) + 0.4 * a.Next(3500, 0.6) * Math.Exp(-45 * t)); }
                case Tone.Hit: return Make(0.6, 0.9, t => 0.9 * Sin(170 * t - 95 * t * t) * Math.Exp(-9 * t) + a.Next(900 * Math.Exp(-6 * t) + 180, 0.7) * Math.Exp(-14 * t) + (t > 0.09 ? 0.35 * Sin(440 * (t - 0.09) - 330 * (t - 0.09) * (t - 0.09)) * Math.Exp(-8 * (t - 0.09)) : 0));
                case Tone.Bang: return Make(0.95, 0.95, t => a.Next(2800 * Math.Exp(-10 * t) + 220) * Math.Exp(-8 * t) + b.Next(160, 0.9) * Math.Exp(-4.5 * t) + 0.9 * Sin(82 * t - 30 * t * t) * Math.Exp(-6 * t));
                case Tone.Stomp: return Make(0.35, 0.85, t => Sin(140 * t + 420 * t * t) * Math.Exp(-9 * t) + 0.6 * a.Next(420, 0.8) * Math.Exp(-45 * t));
                case Tone.Jump: return Make(0.14, 0.32, t => Sin(230 * t + 700 * t * t) * Math.Exp(-20 * t) + 0.3 * a.Next(1400) * Math.Exp(-35 * t));
                case Tone.Land: return Make(0.12, 0.35, t => Sin(105 * t - 160 * t * t) * Math.Exp(-32 * t) + 0.5 * a.Next(700) * Math.Exp(-50 * t));
                case Tone.Dodge: return Make(0.3, 0.45, t => a.Next(700 + 3800 * Math.Sin(Math.PI * Math.Min(1, t / 0.28)), 0.6) * Math.Sin(Math.PI * Math.Min(1, t / 0.3)));
                case Tone.Pick: return Make(0.16, 0.5, t => Chime(t, 0.045, 1047, 1397) * Math.Exp(-10 * t));
                case Tone.PodIn: return Make(0.5, 0.5, t => a.Next(500 + 900 * t, 0.4) * Math.Sin(Math.PI * Math.Min(1, t / 0.5)) + 0.5 * Chime(t, 0.09, 392, 494));
                case Tone.PodOpen: return Make(0.65, 0.75, t => a.Next(1900, 0.5) * Math.Exp(-26 * t) + 0.7 * Chime(t, 0.07, 659, 784, 988, 1319));
                case Tone.Shield: return Make(0.45, 0.8, t => a.Next(3300 - 3500 * t, 0.35) * Math.Exp(-12 * t) * (0.6 + 0.4 * Sin(31 * t)) + 0.5 * Sin(520 * t - 420 * t * t) * Math.Exp(-10 * t));
                case Tone.Frost: return Make(1.6, 0.6, t => (a.Next(5200, 0.12) * (0.4 + 0.6 * Math.Pow(Math.Abs(Sin(4.3 * t)), 6)) * 0.6 + 0.45 * Chime(t, 0.16, 2093, 1865, 1568, 1397, 1245)) * Up(t, 0.15) * Math.Exp(-1.3 * t));
                case Tone.Go: return Make(0.7, 0.7, t => Chime(t, 0.09, 523, 784, 1047));
                case Tone.End: return Make(1.1, 0.7, t => Chime(t, 0.14, 784, 659, 523, 392) * 0.9);
                case Tone.Empty: return Make(0.07, 0.35, t => Sin(820 * t) * Math.Exp(-80 * t) + 0.5 * a.Next(2400) * Math.Exp(-90 * t));
            }
            throw new ArgumentException(tone.ToString());
        }
    }
}
