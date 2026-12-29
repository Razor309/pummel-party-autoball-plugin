using System;

namespace BlobVolley.Core
{
    /// <summary>Small 2D vector, so that the core does not need Unity.</summary>
    public struct Vec
    {
        public float X, Y;
        public Vec(float x, float y) { X = x; Y = y; }

        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public bool IsFinite => !(float.IsNaN(X) || float.IsInfinity(X) || float.IsNaN(Y) || float.IsInfinity(Y));

        public static Vec operator +(Vec a, Vec b) => new Vec(a.X + b.X, a.Y + b.Y);
        public static Vec operator -(Vec a, Vec b) => new Vec(a.X - b.X, a.Y - b.Y);
        public static Vec operator *(Vec a, float f) => new Vec(a.X * f, a.Y * f);
        public static float Dot(Vec a, Vec b) => a.X * b.X + a.Y * b.Y;

        public Vec NormalizedOr(Vec fallback)
        {
            float l = Length;
            return l > 1e-5f ? new Vec(X / l, Y / l) : fallback;
        }

        public override string ToString() => $"({X:0.00}, {Y:0.00})";
    }

    public static class M
    {
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
