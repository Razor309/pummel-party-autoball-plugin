using System;

namespace Dodgeball.Core
{
    /// <summary>3D vector, y = up as in Unity. No Unity dependency, so the core is testable.</summary>
    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public float Length => (float)Math.Sqrt(Dot(this, this));
        public bool IsFinite => !(float.IsNaN(X + Y + Z) || float.IsInfinity(X + Y + Z));

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, float f) => new Vec3(a.X * f, a.Y * f, a.Z * f);
        public static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public Vec3 NormalizedOr(Vec3 fallback)
        {
            float l = Length;
            return l > 1e-5f ? this * (1 / l) : fallback;
        }

        public override string ToString() => $"({X:0.00}, {Y:0.00}, {Z:0.00})";
    }
}
