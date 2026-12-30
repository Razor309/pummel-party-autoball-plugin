using System;

namespace GunGame.Core
{
    /// <summary>All sounds are computed, nothing is loaded and nothing comes from the original. Plain samples, so they can be measured without the game.</summary>
    public static class Tones
    {
        public const int Rate = 44100;

        static double Sin(double cycles) => Math.Sin(cycles * 2 * Math.PI);

        static float[] Make(double seconds, Func<double, double> wave)
        {
            var d = new float[(int)(seconds * Rate)];
            double most = 1e-9;
            for (int i = 0; i < d.Length; i++)
            {
                double edge = Math.Min(1, i / (0.003 * Rate)) * Math.Min(1, (d.Length - 1 - i) / (0.03 * Rate));
                d[i] = (float)(wave(i / (double)Rate) * edge);
                most = Math.Max(most, Math.Abs(d[i]));
            }
            for (int i = 0; i < d.Length; i++) d[i] = (float)(d[i] * 0.9 / most);
            return d;
        }

        static double Bell(double hz, double t, double fade) => t < 0 ? 0 : (Sin(hz * t) + 0.35 * Sin(2 * hz * t) + 0.12 * Sin(3 * hz * t)) * Math.Exp(-fade * t);

        /// Major scale: whoever listens knows how high somebody is.
        static readonly double[] Scale = { 523.25, 587.33, 659.26, 698.46, 783.99, 880, 987.77 };
        public static double UpHz(int step) => Scale[Math.Max(1, Math.Min(Scale.Length, step)) - 1];

        /// Step 1 to 7 up the ladder: a short grace note a fourth below, then the note.
        public static float[] Up(int step) { double hz = UpHz(step); return Make(0.5, t => 0.6 * Bell(hz * 0.75, t, 18) + Bell(hz, t - 0.07, 7)); }

        /// Stabbed: one low, slightly rough tone that sinks. 0.6 s around 400 Hz as in the original.
        public static float[] Down() => Make(0.6, t => { double c = 415 * t - 30 * t * t; return (Sin(c) + 0.4 * Sin(1.5 * c) + 0.25 * Sin(2 * c)) * (1 - 0.6 * t / 0.6) * (1 + 0.15 * Sin(23 * t)); });

        /// Somebody has the golden knife: three rising notes, the last one stays.
        public static float[] Golden() => Make(1.2, t => Bell(784, t, 9) + Bell(988, t - 0.14, 9) + 1.3 * Bell(1319, t - 0.28, 3.2));
    }
}
