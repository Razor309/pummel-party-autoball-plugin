using System;

namespace Dodgeball.Core
{
    /// <summary>All sounds are computed, nothing is loaded and nothing comes from the original. Plain samples, so they can be measured without the game.</summary>
    public static class Tones
    {
        public const int Rate = 44100;

        static double Sin(double cycles) => Math.Sin(cycles * 2 * Math.PI);
        static double Clamp01(double x) => Math.Max(0, Math.Min(1, x));

        /// Noise of which only a band is left. The band may move.
        sealed class Band
        {
            readonly Random _rnd; double _low, _band;
            public Band(int seed) { _rnd = new Random(seed); }
            public double Next(double hz, double narrow = 0.7)
            {
                double f = 2 * Math.Sin(Math.PI * Math.Min(hz, Rate / 7.0) / Rate);
                _low += f * _band;
                double high = _rnd.NextDouble() * 2 - 1 - _low - narrow * _band;
                _band += f * high;
                return _band;
            }
        }

        static float[] Make(double seconds, Func<double, double> wave)
        {
            var d = new float[(int)(seconds * Rate)];
            double most = 1e-9;
            for (int i = 0; i < d.Length; i++)
            {
                double edge = Math.Min(1, i / (0.002 * Rate)) * Math.Min(1, (d.Length - 1 - i) / (0.02 * Rate));
                d[i] = (float)(wave(i / (double)Rate) * edge);
                most = Math.Max(most, Math.Abs(d[i]));
            }
            for (int i = 0; i < d.Length; i++) d[i] = (float)(d[i] * 0.9 / most);
            return d;
        }

        /// The air blast, on every press, also when it hits nothing: a broad rushing "whoosh". Course and colour as measured in the original.
        public static float[] Blast()
        {
            var air = new Band(1);
            return Make(0.45, t => air.Next(2100, 1.7) * Clamp01(t / 0.03) * (t < 0.17 ? 1 : Math.Exp(-7.5 * (t - 0.17))));
        }

        /// Rocket hit: a hard knock, a metallic ring and a rushing off.
        public static float[] Deflect()
        {
            var air = new Band(2);
            return Make(0.45, t => 0.8 * Sin(230 * t - 260 * t * t) * Math.Exp(-22 * t)
                + (0.28 * Sin(1180 * t) + 0.2 * Sin(1873 * t)) * Math.Exp(-15 * t) + air.Next(900 + 2400 * t, 0.6) * 0.5 * Math.Exp(-8 * t));
        }

        public static float[] Explosion()
        {
            var crack = new Band(3); var rumble = new Band(4);
            return Make(1.1, t => crack.Next(3200 * Math.Exp(-9 * t) + 200) * Math.Exp(-9 * t) + rumble.Next(170, 0.9) * 0.9 * Math.Exp(-4 * t)
                + 0.9 * Sin(75 * t - 26 * t * t) * Math.Exp(-6 * t));
        }

        /// The rocket leaves the middle of the hall.
        public static float[] Launch()
        {
            var fire = new Band(5);
            return Make(0.7, t => fire.Next(500 + 1300 * Math.Exp(-7 * t), 0.8) * Clamp01(t * 40) * Math.Exp(-5.5 * t) + 0.5 * Sin(95 * t - 25 * t * t) * Math.Exp(-9 * t));
        }

        /// Pitches of the alarm. The first is the one of the original, the others are far enough away to tell the players at one machine apart.
        static readonly double[] Alarms = { 523, 659, 415, 831, 330, 1047, 262, 208 };
        public static double AlarmHz(int place) => Alarms[place % Alarms.Length];

        /// The rocket has chosen this player. As measured in the original: struck like a bell, then a pure tone that falls evenly to nothing.
        public static float[] Alarm(int place)
        {
            double hz = AlarmHz(place);
            return Make(0.42, t => Sin(hz * t) * (1 - t / 0.42) + 0.2 * Sin(3490 * t) * Math.Exp(-70 * t));
        }

        /// The rocket beeps while it flies. Higher and much shorter than the alarm, so that the two cannot be mixed up.
        public static float[] Beep() => Make(0.08, t => (Sin(1250 * t) + 0.25 * Sin(2500 * t)) * Math.Exp(-38 * t));
    }
}
