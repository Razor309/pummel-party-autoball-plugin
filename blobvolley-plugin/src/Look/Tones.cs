using System;

namespace BlobVolley.Look
{
    public enum Tone { Hit, Whistle, Sea, Count }

    /// <summary>All sounds are computed, nothing is loaded. Knows nothing of Unity, so they can also be written to a file (tests: ton).</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        const float SeaLoop = 14f;          // seconds

        public static float[] Compute(Tone tone)
        {
            switch (tone)
            {
                case Tone.Hit: return Hit();
                case Tone.Whistle: return Whistle();
                default: return Sea();
            }
        }

        static float Sin(double cycles) => (float)Math.Sin(cycles * 2 * Math.PI);
        static float Exp(float x) => (float)Math.Exp(x);
        static float Noise(Random r) => (float)r.NextDouble() * 2 - 1;

        /// A hard click, then a short dull thump that drops to about 95 Hz. The click is noise through two narrow filters, a tone would ring.
        static float[] Hit()
        {
            var r = new Random(5);
            var x = new float[(int)(0.07f * Rate)];
            var high = new Resonance(2350, 0.0011f);
            var wood = new Resonance(560, 0.0022f);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, noise = Noise(r);
                double thump = 95 * t + 0.35 * (1 - Math.Exp(-t / 0.008));
                float strike = Exp(-t / 0.0035f) + 0.075f * Exp(-t / 0.02f);
                x[i] = 0.36f * Sin(thump) * Exp(-t / 0.024f) * Math.Min(1, t * 500)
                     + 0.75f * high.Next(noise * strike + (i == 0 ? 9 : 0)) + 0.3f * wood.Next(noise * strike) + 0.1f * noise * strike;
                x[i] *= Math.Max(0, Math.Min(1, (0.056f - t) * 90));
            }
            return Fit(x, 0.95f);
        }

        /// Lets through what is close to one frequency and swings on for a moment.
        sealed class Resonance
        {
            readonly float _a, _b, _gain;
            float _y1, _y2;
            public Resonance(float hz, float seconds)
            {
                float r = Exp(-1 / (seconds * Rate));
                _a = 2 * r * (float)Math.Cos(2 * Math.PI * hz / Rate); _b = -r * r;
                _gain = (1 - r) * 2.5f;
            }
            public float Next(float x) { float y = _gain * x + _a * _y1 + _b * _y2; _y2 = _y1; _y1 = y; return y; }
        }

        /// Two tones close to each other: they swell and fade 140 times a second, which sounds like the pea in a whistle.
        static float[] Whistle()
        {
            var r = new Random(9);
            var x = new float[(int)(0.45f * Rate)];
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, edge = Math.Min(1, t * 120) * Math.Max(0, Math.Min(1, (0.432f - t) * 90));
                double rise = -0.35 * (1 - Math.Exp(-t / 0.012));                       // starts a little lower
                float two = Sin(2520 * t + rise) + Sin(2660 * t + rise);
                x[i] = edge * ((float)Math.Tanh(1.3 * two) + 0.025f * Noise(r) + 0.3f * Noise(r) * Exp(-t / 0.006f));
            }
            return Fit(x, 0.8f);
        }

        /// Noise that becomes louder and brighter with every wave. Three waves of different length, each fits the loop a whole number of times.
        static float[] Sea()
        {
            var r = new Random(21);
            int n = (int)(SeaLoop * Rate), overlap = Rate;
            var x = new float[n + overlap];
            float slow = 0, mid = 0, low = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)n;
                float wave = 0.5f * Swell(2 * t) + 0.32f * Swell(3 * t + 0.35) + 0.18f * Swell(5 * t + 0.6);
                float noise = Noise(r), open = 0.02f + 0.16f * wave;
                slow += 0.012f * (noise - slow);
                mid += open * (noise - mid);
                low += 0.004f * (mid - low);                                            // keeps rumble out
                x[i] = 1.2f * slow + (mid - low) * (0.35f + 1.3f * wave);
            }
            // The end fades into what comes before the start, so the loop has no seam.
            var loop = new float[n];
            Array.Copy(x, overlap, loop, 0, n);
            for (int i = 0; i < overlap; i++)
            {
                double part = (i + 1) / (double)(overlap + 1) * Math.PI / 2;
                int at = n - overlap + i;
                loop[at] = (float)(loop[at] * Math.Cos(part) + x[i] * Math.Sin(part));
            }
            return Fit(loop, 0.9f);
        }

        /// 0 to 1 once per cycle: comes quickly, runs out slowly.
        static float Swell(double cycles)
        {
            double c = cycles - Math.Floor(cycles);
            double s = c < 0.3 ? c / 0.3 : (1 - c) / 0.7;
            return (float)(s * s * (3 - 2 * s));
        }

        static float[] Fit(float[] x, float peak)
        {
            float most = 1e-6f;
            foreach (float v in x) most = Math.Max(most, Math.Abs(v));
            for (int i = 0; i < x.Length; i++) x[i] *= peak / most;
            return x;
        }
    }
}
