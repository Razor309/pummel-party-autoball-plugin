using System;

namespace SlapParty.Core
{
    /// <summary>Posture of a figure, seen from the side. Angles in degrees: 0 hangs down, 90 points forward, 180 up, -90 back.
    /// Forearm and shin have their own angle, not relative to the upper part.</summary>
    public struct Pose
    {
        public float Lean, Twist, Spin;          // torso forward; right shoulder forward; whole body rolling forward
        public float ArmR, ForeR, ArmL, ForeL;
        public float LegR, ShinR, LegL, ShinL;
        public float Wide;                       // arms to the side, 0..1
        public float Lie;                        // 1 = hips close to the floor

        public Pose(float lean, float twist, float armR, float foreR, float armL, float foreL, float legR, float shinR, float legL, float shinL, float wide = 0.2f, float spin = 0, float lie = 0)
        { Lean = lean; Twist = twist; Spin = spin; ArmR = armR; ForeR = foreR; ArmL = armL; ForeL = foreL; LegR = legR; ShinR = shinR; LegL = legL; ShinL = shinL; Wide = wide; Lie = lie; }

        public static Pose Mix(Pose a, Pose b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new Pose(L(a.Lean, b.Lean), L(a.Twist, b.Twist), L(a.ArmR, b.ArmR), L(a.ForeR, b.ForeR), L(a.ArmL, b.ArmL), L(a.ForeL, b.ForeL),
                L(a.LegR, b.LegR), L(a.ShinR, b.ShinR), L(a.LegL, b.LegL), L(a.ShinL, b.ShinL), L(a.Wide, b.Wide), L(a.Spin, b.Spin), L(a.Lie, b.Lie));
        }

        public Pose Rolled(float spin) { var p = this; p.Spin += spin; return p; }
    }

    /// <summary>Which posture belongs to which moment. The times come from the hit windows, so picture and hit always fit together.</summary>
    public static class Poses
    {
        // lean, twist, right arm + forearm, left arm + forearm, right leg + shin, left leg + shin, arms wide
        static readonly Pose
            Guard = new Pose(10, 0, 25, 110, 45, 120, -18, -30, 24, -4),
            Crouch = new Pose(35, 0, 10, 80, 30, 100, 50, -45, 75, -30),
            Tuck = new Pose(45, 0, 60, 120, 60, 120, 110, -20, 110, -20),
            Star = new Pose(0, 0, 95, 95, -90, -85, 60, 20, -30, -70, 0.5f),
            Block = new Pose(12, 0, 70, 150, 75, 155, 22, -25, 38, -12, 0.05f),
            LooseBack = new Pose(-28, 0, 60, 85, 75, 100, 30, 0, 45, 10, 0.4f),
            Limp = new Pose(-12, 0, 8, 25, 14, 30, 12, -20, 22, -10, 0.25f),
            OnBack = new Pose(0, 0, 160, 165, 150, 160, 15, -5, 35, -25, 0.6f, -88, 1),
            Reach = new Pose(28, 0, 88, 92, 84, 90, -40, -52, 48, 2, 0.12f),
            Holding = new Pose(5, 0, 88, 112, 84, 110, -18, -28, 26, 0, 0.12f);

        /// Two postures per hit window: drawing back and striking.
        static readonly Pose[][] Moves = MakeMoves();

        static Pose[][] MakeMoves()
        {
            var m = new Pose[(int)MoveId.Count][];
            void Set(MoveId id, params Pose[] p) => m[(int)id] = p;
            Set(MoveId.Jab1, new Pose(5, 20, 20, 115, 0, 110, -20, -32, 24, -4), new Pose(16, -32, 15, 115, 88, 90, -28, -38, 32, 0));
            Set(MoveId.Jab2, new Pose(8, -20, -10, 105, 40, 120, -22, -34, 28, -2), new Pose(20, 38, 88, 90, 20, 115, -32, -42, 36, 0));
            Set(MoveId.Jab3, new Pose(-5, -45, -60, 40, 55, 110, -10, -30, 20, -10), new Pose(28, 52, 98, 98, -35, 20, -42, -55, 48, 2));
            Set(MoveId.SideLight, new Pose(5, 0, 30, 110, 20, 110, 70, -40, -5, -15), new Pose(-24, 20, -35, 10, 50, 110, 94, 92, -8, -14));
            Set(MoveId.UpLight, new Pose(32, -25, -30, 40, 35, 110, 45, -45, 62, -30), new Pose(-8, 30, 172, 176, -10, 60, -8, -14, 10, 4));
            Set(MoveId.DownLight, new Pose(30, 0, 20, 100, 30, 110, 60, -45, 80, -40), new Pose(12, -15, -45, -20, 50, 110, 78, 76, 98, -38));
            Set(MoveId.NAir, Tuck, Star.Rolled(400));
            Set(MoveId.FAir, new Pose(5, -20, -20, 100, 60, 110, 20, -50, 45, -30), new Pose(20, 40, 92, 94, 10, 100, -20, -70, 40, -30),
                new Pose(10, 20, 10, 110, -20, 100, 0, -60, 45, -30), new Pose(22, -40, 10, 100, 92, 94, -10, -65, 40, -30),
                new Pose(0, 0, 10, 100, 30, 110, 85, -20, 10, -50), new Pose(-20, 10, -30, 10, 40, 100, 98, 96, -10, -60));
            Set(MoveId.BAir, new Pose(25, 0, 40, 120, 50, 125, 70, -40, 40, -40), new Pose(62, 0, 60, 110, 70, 120, -88, -90, 30, -50));
            Set(MoveId.UAir, new Pose(20, 0, 0, 80, 10, 90, 40, -40, 55, -30), new Pose(-5, 0, 172, 178, 165, 176, -10, -40, 20, -30),
                new Pose(-10, 0, 40, 100, 40, 100, 70, -30, 80, -40), new Pose(-55, 0, -30, -10, -20, 0, 150, 150, 60, -10));
            Set(MoveId.DAir, new Pose(15, 0, 60, 110, 70, 120, 105, -15, 100, -20), new Pose(-6, 0, 150, 170, -150, -140, 6, 2, -4, -8, 0.4f));
            Set(MoveId.SideStrong, new Pose(-16, -60, -100, -55, 60, 115, -5, -35, 28, 6), new Pose(34, 62, 94, 94, -45, 0, -50, -62, 62, 4));
            Set(MoveId.UpStrong, new Pose(48, 0, -40, 20, -35, 25, 70, -50, 80, -45), new Pose(-8, 0, 174, 178, 170, 178, -6, -12, 8, 2));
            Set(MoveId.DownStrong, new Pose(-14, 0, 170, 190, 168, 188, -8, -16, 14, 4), new Pose(40, 0, 62, 62, -62, -62, 80, -40, 85, -45, 0.35f));
            Set(MoveId.AirStrong, new Pose(-32, 0, 178, 215, 175, 212, -20, -80, 10, -70), new Pose(62, 0, 45, 45, 38, 42, -35, -75, -10, -70, 0.05f));
            Set(MoveId.Teleport, new Pose(20, 0, 30, 100, 30, 100, 55, -40, 65, -35), new Pose(-6, 0, 172, 176, 168, 176, -4, -10, 6, 0));
            Set(MoveId.Stomp, Tuck, new Pose(-4, 0, 150, 165, -150, -135, 2, 0, 80, -25, 0.4f));
            Set(MoveId.Pummel, new Pose(5, -30, -40, 80, 84, 108, -18, -28, 26, 0), new Pose(20, 30, 80, 86, 84, 108, -24, -34, 32, 0));
            Set(MoveId.ThrowForward, new Pose(-15, -20, 40, 120, 40, 120, -5, -30, 20, -5), new Pose(36, 20, 94, 96, 90, 94, -45, -58, 55, 2, 0.12f));
            Set(MoveId.ThrowBack, new Pose(20, 0, 80, 105, 80, 105, 20, -20, 35, -10), new Pose(-48, 0, 200, 215, 195, 212, -10, -40, 40, -5, 0.12f));
            Set(MoveId.ThrowUp, new Pose(38, 0, 50, 90, 50, 90, 55, -45, 68, -35), new Pose(-10, 0, 172, 177, 170, 177, -6, -12, 8, 2, 0.12f));
            Set(MoveId.ThrowDown, new Pose(-18, 0, 172, 190, 170, 188, -8, -20, 16, 2, 0.12f), new Pose(62, 0, 40, 42, 38, 40, 40, -30, 55, -25, 0.12f));
            return m;
        }

        /// <summary>Posture for this moment. Returns how much it counts, 0 = the game's own animation (standing, running, jumping).</summary>
        public static float Get(in Fighter f, Character c, float part, out Pose p)
        {
            float t = f.Frame + (f.Freeze > 0 ? 0 : part);
            p = Guard;
            switch (f.State)
            {
                case St.Attack: return Attack(f.Move, c[f.Move], t, out p);
                case St.Charge:
                    p = Moves[(int)f.Move][0];
                    float power = Math.Min(1f, f.ChargeFrames / (float)Rules.ChargeMax);
                    p.Lean += (float)Math.Sin(f.ChargeFrames * 2.1) * 2.5f * power; p.ArmR += (float)Math.Sin(f.ChargeFrames * 2.6) * 4f * power;
                    return 1;
                case St.Shield: case St.ShieldDrop: p = Block; return f.State == St.Shield ? 1 : Fall(t, Rules.ShieldDrop);
                case St.ShieldStun: p = Block; p.Lean = -12; p.LegR = -32; p.ShinR = -40; return 1;
                case St.Grab:
                    p = t < Rules.GrabHit ? Pose.Mix(new Pose(0, 0, -30, 60, -25, 65, -10, -30, 20, -5), Reach, Snap(t / Rules.GrabHit)) : Reach;
                    return Ease(t / 3) * Fall(t - 18, Rules.GrabTotal - 18);
                case St.Hold: p = Holding; return 1;
                case St.Held: p = Limp; p.LegR += (float)Math.Sin(t * 0.35) * 14; p.LegL -= (float)Math.Sin(t * 0.35) * 14; return 1;
                case St.Roll:
                    p = Tuck.Rolled(360 * Ease(t / Rules.RollFrames) * (f.Vel.X * f.Facing < 0 ? -1 : 1));
                    return Ease(t / 4) * Fall(t - Rules.RollFrames + 5, 5);
                case St.Spot: p = new Pose(-22, 70, -20, 40, 40, 100, -25, -35, 15, -10); return Ease(t / 4) * Fall(t - Rules.SpotFrames + 6, 6);
                case St.AirDodge: p = Tuck.Rolled(360 * Ease(t / 22)); return Ease(t / 3) * Fall(t - 22, 8);
                case St.Helpless:
                    float s = (float)Math.Sin(t * 0.45);
                    p = new Pose(-8, 0, 150 + 25 * s, 165 + 25 * s, 150 - 25 * s, 165 - 25 * s, 20 + 15 * s, -20, 20 - 15 * s, -30, 0.6f); return Ease(t / 8);
                case St.Stun: case St.Broken:
                    if (f.State == St.Broken || f.Tumble)
                    {
                        float w = (float)Math.Sin(t * 0.5) * 18;
                        p = new Pose(-20, 0, 95 + w, 120 + w, 110 - w, 135 - w, 40 - w, 5 - w, 25 + w, -15 + w, 0.6f);
                        p.Spin = f.Freeze > 0 ? -12 : -12 - 11 * t;                   // whirls backwards through the air
                        return 1;
                    }
                    p = LooseBack; return Fall(t - 4, 14);
                case St.Down:
                    p = OnBack;
                    if (t > Rules.DownFrames - 12) p = Pose.Mix(OnBack, Crouch, Ease((t - Rules.DownFrames + 12) / 9f));
                    return Fall(t - Rules.DownFrames + 3, 3);
                case St.LandLag: p = Crouch; return Fall(t - 2, 8);
                default: return 0;
            }
        }

        static float Attack(MoveId id, Move m, float t, out Pose p)
        {
            var poses = Moves[(int)id];
            p = Guard;
            if (poses == null) return 0;
            float from = 0, end = 0;
            p = poses[0];
            for (int i = 0; i * 2 + 1 < poses.Length; i++)
            {
                Pose back = poses[i * 2], hit = poses[i * 2 + 1];
                float a = m.Hits.Length > i ? m.Hits[i].From : 6, b = m.Hits.Length > i ? m.Hits[i].To : 22;
                float swing = Math.Min(3.5f, (a - from) * 0.5f);                       // the strike itself takes at most 4 frames
                if (id == MoveId.NAir) { swing = 2; }
                if (t < from) break;
                if (i > 0 && t < a - swing) p = Pose.Mix(poses[i * 2 - 1], back, Ease((t - from) / Math.Max(1, a - swing - from)));
                else if (t < a - swing) p = back;
                else if (id == MoveId.NAir) p = Pose.Mix(back, hit, Ease((t - a + swing) / (b - a + swing + 4)));    // turns while it hits
                else p = Pose.Mix(back, hit, Snap((t - a + swing) / swing));
                from = b + 1; end = b + 4;
            }
            float rest = Math.Max(3, m.Total - end);
            return Ease(t / 3f) * Fall(t - end - rest * 0.25f, rest * 0.75f);
        }

        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Ease(float x) { x = Clamp(x); return x * x * (3 - 2 * x); }
        static float Snap(float x) { x = 1 - Clamp(x); return 1 - x * x; }
        static float Fall(float t, float over) => 1 - Ease(t / over);
    }
}
