using System;

namespace Sideswipe.Core
{
    /// <summary>2D vector in the arena plane: x = left/right, y = up. No Unity dependency, so the core is testable.</summary>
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

        public static Vec FromAngle(float a) => new Vec((float)Math.Cos(a), (float)Math.Sin(a));
        public float Angle => (float)Math.Atan2(Y, X);
        /// <summary>Turned by 90 degrees to the left.</summary>
        public Vec Left => new Vec(-Y, X);

        public Vec NormalizedOr(Vec fallback)
        {
            float l = Length;
            return l > 1e-5f ? new Vec(X / l, Y / l) : fallback;
        }

        public Vec ClampLength(float max)
        {
            float l = Length;
            return l > max ? this * (max / l) : this;
        }

        public override string ToString() => $"({X:0.00}, {Y:0.00})";
    }

    public static class M
    {
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        public const float Pi = (float)Math.PI, Deg = Pi / 180f;

        /// <summary>Same angle between -Pi and +Pi.</summary>
        public static float Wrap(float a)
        {
            a %= 2 * Pi;
            return a > Pi ? a - 2 * Pi : a < -Pi ? a + 2 * Pi : a;
        }

        public static float TurnTowards(float a, float target, float step)
        {
            float d = Wrap(target - a);
            return Math.Abs(d) <= step ? Wrap(target) : Wrap(a + Math.Sign(d) * step);
        }

        public static float MoveTowards(float v, float target, float step)
            => Math.Abs(target - v) <= step ? target : v + Math.Sign(target - v) * step;
    }
}
