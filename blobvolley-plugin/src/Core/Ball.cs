using System;

namespace BlobVolley.Core
{
    public struct BallState { public Vec Pos, Vel; }

    public static class BallSim
    {
        const float GroundLoss = 0.95f, EdgeHead = 0.7f, EdgeAlong = 0.9f;   // the edge values are shares of the energy

        public static void Fly(Params p, ref BallState ball)
        {
            const float dt = BlobSim.StepTime;
            ball.Pos += ball.Vel * dt;
            ball.Pos.Y -= p[P.BallGravity] * dt * dt / 2f;
            ball.Vel.Y -= p[P.BallGravity] * dt;
        }

        /// <summary>How deep the ball is in the blob, 0 or less without contact. center = the circle that is hit.</summary>
        public static float Depth(Params p, BallState ball, BlobState blob, out Vec center)
        {
            center = blob.Pos + new Vec(0, BlobSim.BellyY);
            float belly = p[P.BallRadius] + BlobSim.BellyRadius - (ball.Pos - center).Length;
            if (belly > 0) return belly;
            center = blob.Pos + new Vec(0, BlobSim.HeadY);
            return p[P.BallRadius] + BlobSim.HeadRadius - (ball.Pos - center).Length;
        }

        /// <summary>The heart of the game: the ball always leaves with the same speed, only the point of contact sets the direction.</summary>
        public static bool Hit(Params p, ref BallState ball, BlobState blob)
        {
            if (Depth(p, ball, blob, out Vec center) <= 0) return false;
            ball.Vel = (ball.Pos - center).NormalizedOr(new Vec(0, 1)) * p[P.HitSpeed];
            ball.Pos += ball.Vel * BlobSim.StepTime;
            return true;
        }

        /// <summary>Ground, walls and net. There is no ceiling. True if the ball touched the ground.</summary>
        public static bool Bounce(Params p, Field f, ref BallState ball)
        {
            float r = p[P.BallRadius];
            bool ground = ball.Pos.Y < r;
            if (ground)
            {
                ball.Pos.Y = r;
                ball.Vel = new Vec(ball.Vel.X, Math.Abs(ball.Vel.Y)) * GroundLoss;
            }

            if (ball.Pos.X <= f.Left + r) { ball.Pos.X = f.Left + r; ball.Vel.X = Math.Abs(ball.Vel.X); }
            else if (ball.Pos.X >= f.Right - r) { ball.Pos.X = f.Right - r; ball.Vel.X = -Math.Abs(ball.Vel.X); }
            else BounceNet(p, ref ball, r + Field.NetRadius);
            return ground;
        }

        static void BounceNet(Params p, ref BallState ball, float reach)
        {
            var edge = new Vec(0, p[P.NetHeight] - Field.NetRadius);
            if (ball.Pos.Y < edge.Y)
            {
                if (Math.Abs(ball.Pos.X) >= reach) return;
                float side = ball.Pos.X > 0 ? 1f : -1f;
                ball.Pos.X = side * reach;
                ball.Vel.X = side * Math.Abs(ball.Vel.X);
                return;
            }

            Vec away = ball.Pos - edge;
            if (away.Length >= reach) return;
            Vec n = away.NormalizedOr(new Vec(0, 1));
            ball.Pos = edge + n * reach;
            float into = Vec.Dot(ball.Vel, n);
            if (into > 0) return;                                   // already leaving

            // The direction is mirrored exactly, only the speed drops: more in a direct hit than in a grazing one.
            float all = ball.Vel.X * ball.Vel.X + ball.Vel.Y * ball.Vel.Y, head = into * into;
            float keep = (float)Math.Sqrt((EdgeHead * head + EdgeAlong * (all - head)) / all);
            ball.Vel = (ball.Vel - n * (2f * into)) * keep;
        }
    }
}
