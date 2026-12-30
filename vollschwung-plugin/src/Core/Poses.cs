using System;

namespace Vollschwung.Core
{
    /// <summary>Posture of a figure, seen from the side. Angles in degrees: 0 hangs down, 90 points forward, 180 up, -90 back. Every part has its own angle.</summary>
    public struct Pose
    {
        public float Lean, Twist, ArmR, ForeR, ArmL, ForeL, LegR, ShinR, LegL, ShinL, Wide, Bat;
        public Pose(float lean, float twist, float armR, float foreR, float armL, float foreL, float legR, float shinR, float legL, float shinL, float bat, float wide = 0.12f)
        { Lean = lean; Twist = twist; ArmR = armR; ForeR = foreR; ArmL = armL; ForeL = foreL; LegR = legR; ShinR = shinR; LegL = legL; ShinL = shinL; Bat = bat; Wide = wide; }
        public static Pose Mix(Pose a, Pose b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new Pose(L(a.Lean, b.Lean), L(a.Twist, b.Twist), L(a.ArmR, b.ArmR), L(a.ForeR, b.ForeR), L(a.ArmL, b.ArmL), L(a.ForeL, b.ForeL), L(a.LegR, b.LegR), L(a.ShinR, b.ShinR), L(a.LegL, b.LegL), L(a.ShinL, b.ShinL), L(a.Bat, b.Bat), L(a.Wide, b.Wide));
        }
    }

    public static class Poses
    {
        // lean, twist, right arm + forearm, left arm + forearm, right leg + shin, left leg + shin, bat. Drawn back / at the hit / swung through
        static readonly Pose
            Carry = new Pose(6, 0, 20, 100, 40, 95, -10, -20, 18, -6, 165),
            Charge = new Pose(-14, -55, -80, -140, 20, 150, -22, -48, 42, 8, -190),
            Struck = new Pose(-34, 0, 70, 95, 80, 100, 40, 15, 55, 20, 40, 0.5f);
        static readonly Pose[][] Moves =
        {
            null,
            new[] { new Pose(24, -40, -40, -20, 10, 20, 40, -45, 60, -30, -60), new Pose(-14, 45, 128, 138, 118, 132, -28, -40, 34, 4, 140), new Pose(-22, 60, 165, 185, 150, 175, -30, -44, 36, 4, 215) },
            new[] { new Pose(-8, -60, -95, -120, 20, 130, -18, -42, 40, 8, -150), new Pose(16, 50, 88, 90, 80, 92, -42, -56, 52, 4, 92), new Pose(20, 80, 120, 150, 95, 140, -46, -60, 54, 4, 190) },
            new[] { new Pose(-12, -40, 165, 205, 160, 200, -10, -30, 30, 0, 235), new Pose(30, 35, 62, 56, 58, 60, -40, -58, 62, -8, 52), new Pose(40, 50, 25, 10, 30, 20, -42, -60, 66, -10, -20) },
            new[] { new Pose(-24, -30, 175, 215, 170, 212, -30, -85, 20, -70, 250), new Pose(26, 30, 112, 100, 105, 100, -35, -80, 30, -60, 88), new Pose(44, 40, 40, 20, 45, 30, -40, -80, 25, -60, -10) },
            new[] { new Pose(-10, 0, 178, 200, 175, 198, 20, -70, 45, -60, 235, 0.05f), new Pose(24, 0, 30, 12, 26, 10, 30, -80, 50, -70, 0, 0.05f), new Pose(30, 0, 18, 0, 15, 0, 30, -80, 50, -70, -20, 0.05f) },
            new[] { new Pose(12, 0, 35, 95, 40, 90, 15, -35, 40, -20, 110), new Pose(4, 0, 72, 100, 78, 100, 5, -20, 28, -8, 172), new Pose(0, 0, 85, 115, 88, 112, 2, -14, 24, -6, 178) },
        };

        static float Ease(float x) { x = M.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

        /// <summary>Returns how much the posture counts. Below 1 the game's own running and jumping shows through, but the bat arm stays.</summary>
        public static float Get(in Fighter f, Tuning t, float part, out Pose p)
        {
            float n = f.Frame + (f.Frozen ? 0 : part);
            p = Carry;
            switch (f.State)
            {
                case St.Charge:
                    p = Charge; float power = Math.Min(1, f.Charge / t.FullCharge);
                    p.Lean += (float)Math.Sin(f.Charge * 2.1) * 3 * power; p.Bat += (float)Math.Sin(f.Charge * 2.6) * 8 * power;
                    return 1;
                case St.Swing:
                    var m = Moves[(int)f.Move] ?? Moves[2];
                    if (f.Frozen) { p = m[1]; p.Lean += (float)Math.Sin(n * 2.5) * 1.5f; return 1; }
                    p = n < 4 ? Pose.Mix(m[0], m[1], Ease(n / 3)) : Pose.Mix(m[1], m[2], Ease((n - 4) / 8));
                    return 1;
                case St.Recover:
                    p = f.Move == Move.None ? Carry : Moves[(int)f.Move][2];
                    return 1 - 0.8f * Ease(n / 12);
                case St.Struck: p = Struck; return 1;
                default: return 0;
            }
        }
    }
}
