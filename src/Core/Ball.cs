using System;
using System.Collections.Generic;

namespace Sideswipe.Core
{
    /// <summary>What the ball needs to know about a car. Pos is the centre of the car.</summary>
    public struct CarBody { public int Id; public int Team; public Vec Pos, Vel; }

    public struct BallState { public Vec Pos, Vel; }

    public static class BallSim
    {
        public const float StepTime = 1f / 120f;

        public static Vec Spawn(Params p) => new Vec(0, p[P.ArenaHeight] * 0.5f);

        /// <summary>One fixed step. Returns the id of the car that hit the ball, or -1.</summary>
        public static int Step(Params p, ref BallState b, List<CarBody> cars, float dt)
        {
            float r = p[P.BallRadius];
            b.Vel.Y -= p[P.BallGravity] * dt;
            b.Vel *= (float)Math.Exp(-p[P.BallDrag] * dt);
            b.Pos += b.Vel * dt;

            int hitBy = -1;
            if (cars != null)
                for (int i = 0; i < cars.Count; i++)
                    if (HitCar(p, ref b, cars[i])) hitBy = cars[i].Id;

            b.Vel = b.Vel.ClampLength(p[P.BallMaxSpeed]);
            Arena.Collide(p, ref b.Pos, ref b.Vel, r, p[P.BallBounce], true);
            return hitBy;
        }

        static bool HitCar(Params p, ref BallState b, CarBody car)
        {
            float reach = p[P.BallRadius] + p[P.CarRadius];
            Vec d = b.Pos - car.Pos;
            if (d.Length >= reach) return false;

            Vec n = d.NormalizedOr(new Vec(0, 1));
            b.Pos = car.Pos + n * reach;
            float vn = Vec.Dot(b.Vel - car.Vel, n);
            if (vn >= 0) return false;                       // already separating
            b.Vel -= n * ((1f + p[P.HitBounce] + p[P.HitBonus]) * vn);  // the car counts as infinitely heavy
            return true;
        }

        /// <summary>0 = no goal, -1 = ball in the left goal, +1 = right goal. Counts once the whole ball is over the line.</summary>
        public static int GoalSide(Params p, BallState b)
        {
            float line = p[P.ArenaWidth] / 2f + p[P.BallRadius];
            return b.Pos.X < -line ? -1 : b.Pos.X > line ? 1 : 0;
        }
    }
}
