using System;

namespace Scheibenkick.Core
{
    /// <summary>What part of the pitch is visible.</summary>
    public struct View
    {
        public Vec Middle;
        public float Height;

        /// Room for our bar at the top and for the score of the game at the bottom, as a share of the picture.
        const float Top = 0.09f, Bottom = 0.16f;

        /// <param name="whole">several players on this machine: always the whole pitch</param>
        public static View Of(Params p, Field f, float aspect, bool whole, Vec ball, Vec me)
        {
            float all = Math.Max(2 * f.OuterY / (1 - Top - Bottom), 2 * f.OuterX / aspect);
            var v = new View { Height = f.Kind == FieldKind.Big && !whole ? Math.Min(all, p[P.ViewWidth] / aspect) : all };
            float wide = v.Height * aspect, side = Math.Max(0, f.OuterX - wide / 2);
            float low = -f.OuterY + (0.5f - Bottom) * v.Height, high = f.OuterY - (0.5f - Top) * v.Height;
            Vec mid = (ball + me) * 0.5f;
            mid.X = M.Clamp(mid.X, me.X - wide / 2 + 40, me.X + wide / 2 - 40);
            mid.Y = M.Clamp(mid.Y, me.Y - v.Height * (0.5f - Top) + 30, me.Y + v.Height * (0.5f - Bottom) - 30);
            v.Middle = new Vec(M.Clamp(mid.X, -side, side), low >= high ? (low + high) / 2 : M.Clamp(mid.Y, low, high));
            return v;
        }
    }

    /// <summary>Two words that slide in after a goal, stop in the middle and leave on the other side.</summary>
    public static class Banner
    {
        public const float Length = 2.5f;
        /// <returns>Place from -1 (outside left) over 0 (middle) to 1 (outside right)</returns>
        public static float Place(float age, bool first)
        {
            float from = first ? 0.1f : 0.2f, side = first ? -1 : 1;
            if (age <= from) return side;
            if (age < 0.75f) { float left = 1 - (age - from) / (0.75f - from); return side * left * left * left; }       // fast at first, then slowly to the middle
            if (age <= 1.9f) return 0;
            float gone = Math.Min(1, (age - 1.9f) / (Length - 1.9f)); return -side * gone * gone;
        }
    }
}
