using System;

namespace Sideswipe.Core
{
    /// <summary>The baskets of the hoops mode. The ring is seen from the side: its tip is a point in front of the wall, the net hangs from there to the floor.
    /// Ring and net exist only for the ball, cars drive through. Net and wall close the space below the ring, so the ball can only come in from above.</summary>
    public static class Hoop
    {
        /// <summary>Distance of the tip of the ring from the middle of the pitch.</summary>
        public static float Tip(Params p) => p[P.ArenaWidth] / 2f - p[P.HoopDepth];

        /// <summary>Middle of the ring opening. side = -1 left, +1 right.</summary>
        public static Vec Middle(Params p, float side) => new Vec(side * (Tip(p) + p[P.HoopDepth] / 2f), p[P.RimHeight]);

        /// <summary>-1 or +1 once the whole ball is below the ring, inside the net.</summary>
        public static int Inside(Params p, Vec ball)
            => ball.Y < p[P.RimHeight] - p[P.BallRadius] && Math.Abs(ball.X) > Tip(p) ? ball.X < 0 ? -1 : 1 : 0;

        /// <summary>In which basket the ball falls within two seconds if nobody touches it, 0 = none.</summary>
        public static int Lands(Params p, BallState b)
        {
            for (int i = 0; i < 120; i++) { BallSim.Step(p, ref b, null, 1f / 60f); int side = Inside(p, b.Pos); if (side != 0) return side; }
            return 0;
        }

        /// <param name="from">where the ball was before this step: tells on which side of the net it belongs, however hard a car pushes</param>
        public static void Collide(Params p, Vec from, ref Vec pos, ref Vec vel)
        {
            float tip = Tip(p), rim = p[P.RimHeight], r = p[P.BallRadius], side = pos.X < 0 ? -1f : 1f;
            if (pos.Y < rim)
            {
                bool wasBelow = from.Y < rim, wasInside = from.X * side > tip;
                if (wasBelow ? wasInside : pos.X * side > tip) KeepInside(side, tip + r, ref pos, ref vel);
                else KeepOutside(p, side, tip, r, ref pos, ref vel);
            }

            var ring = new Vec(side * tip, rim); Vec d = pos - ring; float reach = r + p[P.RimRadius];
            if (d.Length >= reach) return;
            Vec n = d.NormalizedOr(new Vec(-side, 0));
            pos = ring + n * reach;
            float vn = Vec.Dot(vel, n);
            if (vn < 0) vel -= n * ((1f + p[P.RimBounce]) * vn);
            if (n.Y > 0.99f) vel.X -= side * 0.03f;          // never comes to rest exactly on top of the ring
        }

        /// The net from outside: a wall that is round at the bottom, so a rolling ball climbs it.
        static void KeepOutside(Params p, float side, float tip, float r, ref Vec pos, ref Vec vel)
        {
            float curve = p[P.NetCurve]; var centre = new Vec(side * (tip - curve), curve);
            if (pos.Y < curve && pos.X * side > tip - curve)
            {
                Vec d = pos - centre;
                if (d.Length <= curve - r) return;
                Vec outward = d.NormalizedOr(new Vec(side, 0));
                pos = centre + outward * (curve - r);
                Bounce(ref vel, outward * -1f, p[P.BallBounce]);
            }
            else if (pos.X * side > tip - r) { pos.X = side * (tip - r); Bounce(ref vel, new Vec(-side, 0), p[P.BallBounce]); }
        }

        /// The net from inside swallows the speed.
        static void KeepInside(float side, float least, ref Vec pos, ref Vec vel)
        {
            if (pos.X * side >= least) return;
            pos.X = side * Math.Max(pos.X * side, least - 0.05f);      // gives way softly, the ring itself pushes the ball aside
            if (vel.X * side < 0) vel.X = 0;
            vel.X += side * 0.2f;
        }

        static void Bounce(ref Vec vel, Vec n, float bounce)
        {
            float vn = Vec.Dot(vel, n);
            if (vn < 0) vel -= n * ((1f + bounce) * vn);
        }
    }
}
