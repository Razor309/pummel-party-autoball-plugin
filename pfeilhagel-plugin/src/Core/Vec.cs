using System;

namespace Pfeilhagel.Core
{
    public struct Vec
    {
        public float X, Y;
        public Vec(float x, float y) { X = x; Y = y; }
        public static Vec operator +(Vec a, Vec b) => new Vec(a.X + b.X, a.Y + b.Y);
        public static Vec operator -(Vec a, Vec b) => new Vec(a.X - b.X, a.Y - b.Y);
        public static Vec operator *(Vec a, float f) => new Vec(a.X * f, a.Y * f);
        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        /// Degrees, 0 = right, 90 = up.
        public float Angle => (float)(Math.Atan2(Y, X) * 180 / Math.PI);
        public static Vec At(float degrees, float length = 1) => new Vec((float)Math.Cos(degrees * Math.PI / 180) * length, (float)Math.Sin(degrees * Math.PI / 180) * length);
        public Vec Turned(float degrees) { float c = (float)Math.Cos(degrees * Math.PI / 180), s = (float)Math.Sin(degrees * Math.PI / 180); return new Vec(X * c - Y * s, X * s + Y * c); }
        public bool IsFinite => !float.IsNaN(X + Y) && !float.IsInfinity(X + Y);
        public override string ToString() => $"({X:0.00} {Y:0.00})";
    }

    public static class M
    {
        public static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
        public static float Toward(float x, float to, float by) => x < to ? Math.Min(to, x + by) : Math.Max(to, x - by);
        public static float Turn(float degrees) { degrees %= 360; return degrees > 180 ? degrees - 360 : degrees < -180 ? degrees + 360 : degrees; }
        public static int Mod(int a, int n) { a %= n; return a < 0 ? a + n : a; }
        public static float Mod(float a, float n) { a %= n; return a < 0 ? a + n : a; }
        public static int Floor(float x) => (int)Math.Floor(x);
    }
}
