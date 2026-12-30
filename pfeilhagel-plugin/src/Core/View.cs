using System;

namespace Pfeilhagel.Core
{
    /// <summary>Where the arena stands in the picture. The bar with the points covers the lower edge, so the arena ends above it. Nothing is stretched, at the sides the dark frame gets wider.</summary>
    public static class View
    {
        /// <param name="aspect">width of the picture divided by its height</param>
        /// <param name="bar">share of the height that belongs to the bar</param>
        /// <param name="half">half the height of the picture in units</param>
        /// <param name="middle">height of the middle of the picture in the arena</param>
        public static void Of(float aspect, float bar, out float half, out float middle)
        {
            half = Math.Max(Level.H / 2f / (1 - bar), (Level.W / 2f + 0.3f) / aspect); middle = Level.H / 2f - bar * half;
        }

        /// <summary>How far a colour must go towards white (0 to 1) so that it is readable with a dark outline.</summary>
        public static float Lighten(Rgba c) { float light = 0.3f * c.R + 0.59f * c.G + 0.11f * c.B; return light >= 0.68f ? 0 : (0.68f - light) / (1 - light); }

        /// <summary>Moves names upwards until none covers another one. The lowest keeps its place.</summary>
        public static void Stack(System.Collections.Generic.List<Word> names)
        {
            names.Sort((a, b) => a.At.Y != b.At.Y ? a.At.Y.CompareTo(b.At.Y) : a.At.X.CompareTo(b.At.X));
            for (int i = 1; i < names.Count; i++)
                for (bool moved = true; moved;)
                {
                    moved = false;
                    for (int k = 0; k < i; k++)
                    {
                        Word a = names[i], b = names[k]; float high = (a.Size + b.Size) / 2;
                        if (Math.Abs(a.At.X - b.At.X) >= (Width(a) + Width(b)) / 2 || Math.Abs(a.At.Y - b.At.Y) >= high - 1e-4f) continue;
                        a.At.Y = b.At.Y + high; names[i] = a; moved = true;
                    }
                }
        }

        /// Roughly, for bold fonts.
        public static float Width(Word w) => w.Text.Length * w.Size * 0.55f;

        /// A text over an event keeps completely inside the arena.
        public static Vec Inside(Word w) { float x = Math.Min(Level.W / 2f, Width(w) / 2 + 0.4f); return new Vec(M.Clamp(w.At.X, x, Level.W - x), M.Clamp(w.At.Y, w.Size * 0.7f, Level.H - w.Size * 0.7f)); }
    }
}
