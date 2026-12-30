using System;

namespace Pfeilhagel.Core
{
    /// <summary>Posture of a figure, seen from the side. Angles in degrees: 0 hangs down, 90 points forward, 180 up, -90 back.
    /// Forearm and shin have their own angle, not relative to the upper part.</summary>
    public struct Pose
    {
        public float Lean, Twist, Spin, ArmR, ForeR, ArmL, ForeL, LegR, ShinR, LegL, ShinL, Wide, Lie;
        public Pose(float lean, float twist, float armR, float foreR, float armL, float foreL, float legR, float shinR, float legL, float shinL, float wide = 0.2f, float spin = 0, float lie = 0)
        { Lean = lean; Twist = twist; Spin = spin; ArmR = armR; ForeR = foreR; ArmL = armL; ForeL = foreL; LegR = legR; ShinR = shinR; LegL = legL; ShinL = shinL; Wide = wide; Lie = lie; }

        public static Pose Mix(Pose a, Pose b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new Pose(L(a.Lean, b.Lean), L(a.Twist, b.Twist), L(a.ArmR, b.ArmR), L(a.ForeR, b.ForeR), L(a.ArmL, b.ArmL), L(a.ForeL, b.ForeL),
                L(a.LegR, b.LegR), L(a.ShinR, b.ShinR), L(a.LegL, b.LegL), L(a.ShinL, b.ShinL), L(a.Wide, b.Wide), L(a.Spin, b.Spin), L(a.Lie, b.Lie));
        }
    }

    public static class Poses
    {
        /// Of the figure's height.
        public const float Shoulder = 0.70f;

        /// <summary>Posture of this moment. Returns how much it counts, 0 = the game's own animation is good enough (standing, running, jumping).
        /// step: runs on evenly; run: way run so far, for the legs.</summary>
        public static float Get(in Archer a, float step, float run, out Pose p)
        {
            float s = (float)Math.Sin(step * 0.12f);
            if (a.Dodge > 0)
            {
                bool still = a.Vel.Length < 1; float up = a.Vel.Length < 1 ? 0 : (float)(Math.Asin(M.Clamp(a.Vel.Y / a.Vel.Length, -1, 1)) * 180 / Math.PI);
                p = a.Slide ? new Pose(-48, 20, 60, 95, -55, -30, 84, 88, 70, 20, 0.25f, 0, 1) : still ? new Pose(-6, 35, 88, 96, 60, 130, -26, -34, 34, -8, 0.15f)
                    : new Pose(62 - up * 0.5f, 25, 112 + up * 0.5f, 100 + up * 0.7f, -60, -40, -52, -78, 12, -70, 0.15f);
                return 1;
            }
            if (a.Aim)
            {
                float at = 90 + Lift(a.AimDir); float lean = (at - 90) * -0.16f;
                p = new Pose(lean, -48, at - 158 + 90 * 0, at + 4, at, at, -20, -26, 26, -6, 0.06f);
                p.ArmR = at - 62; p.ForeR = at + 78;             // drawn back: the elbow behind, the hand at the cheek
                if (!a.Ground) { p.LegR = -28; p.ShinR = -75; p.LegL = 42; p.ShinL = -25; }
                return 1;
            }
            if (a.Hang) { p = new Pose(-4, 0, 168, 172, 160, 170, 8 + 5 * s, -14 + 5 * s, -4 + 5 * s, -24 + 5 * s, 0.25f); return 1; }
            if (a.OnWall) { p = new Pose(-10, 0, 128, 105, 60, 95, 62, -30, 22, -48, 0.2f); return 1; }
            if (a.Duck) { p = new Pose(48, 0, 35, 85, 50, 95, 88, -48, 104, -40, 0.25f, 0, 0); return 1; }
            // only for pictures without the game:
            if (!a.Ground) { p = a.Vel.Y > 0 ? new Pose(6, 0, 125, 150, -35, 10, 70, -25, -20, -60) : new Pose(-4, 0, 105, 140, 95, 130, 30, -25, -12, -40, 0.4f); return 0; }
            if (Math.Abs(a.Vel.X) > 1)
            {
                float c = (float)Math.Sin(run * 1.9f), d = (float)Math.Cos(run * 1.9f);
                p = new Pose(16, 0, -48 * c, -48 * c + 65, 48 * c, 48 * c + 65, 50 * c, 50 * c - 35 - 40 * Math.Max(0, d), -50 * c, -50 * c - 35 - 40 * Math.Max(0, -d)); return 0;
            }
            p = new Pose(3 + s, 0, 8, 28, 14, 34, -8, -12, 12, 2); return 0;
        }

        /// The one who was hit whirls away.
        public static Pose Fallen(float seconds) => new Pose(-22, 0, 120, 150, 100, 140, 40, 0, 10, -30, 0.6f, -540 * seconds);

        /// How far the bow is raised, seen in the direction the figure looks: -90 to 90.
        public static float Lift(byte dir) => (float)(Math.Asin(Math.Sin(dir * Math.PI / 4)) * 180 / Math.PI);
    }
}
