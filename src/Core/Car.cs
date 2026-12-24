using System;

namespace Sideswipe.Core
{
    public struct CarInput { public Vec Stick; public bool JumpPressed, Boost; }

    /// <summary>State of a car that is driven on this machine. Pos is the centre.</summary>
    public struct CarState
    {
        public Vec Pos, Vel;
        public Vec Nose;          // direction the car points to
        public float Boost;       // 0..100
        public int JumpsUsed;
        public float FlipTime;    // > 0 while the flip animation runs
        public bool Grounded, Boosting;
    }

    public static class CarSim
    {
        public const float FlipDuration = 0.4f;

        public static CarState Spawn(Params p, int team, int indexInTeam)
        {
            float dir = team == 0 ? -1f : 1f;                // team 0 defends the left goal
            float step = p[P.CarRadius] * 2.4f, last = p[P.ArenaWidth] / 2f - p[P.CornerRadius] - p[P.CarRadius];
            float first = Math.Min(p[P.ArenaWidth] * 0.25f, last);
            int behind = (int)((last - first) / step);       // so many fit behind the first one, the others start in front of it
            float x = indexInTeam <= behind ? first + indexInTeam * step : Math.Max(p[P.CarRadius], first - (indexInTeam - behind) * step);
            return new CarState
            {
                Pos = new Vec(dir * x, p[P.CarRadius]), Nose = new Vec(-dir, 0), Boost = 100f, Grounded = true
            };
        }

        /// <summary>Advances by one frame in small steps, so the frame rate does not change how the car flies.</summary>
        public static void Step(Params p, ref CarState c, CarInput inp, float frameTime)
        {
            frameTime = Math.Min(frameTime, 0.1f);
            int n = Math.Max(1, (int)Math.Ceiling(frameTime / BallSim.StepTime - 0.01f));
            for (int i = 0; i < n; i++)
            {
                SubStep(p, ref c, inp, frameTime / n);
                inp.JumpPressed = false;
            }
        }

        static void SubStep(Params p, ref CarState c, CarInput inp, float dt)
        {
            Vec stick = inp.Stick.ClampLength(1f);
            bool steering = stick.Length > 0.3f;

            // Driving. In the air the stick only adds speed, it never brakes: otherwise it would eat the boost.
            float want = stick.X * p[P.GroundSpeed];
            bool fasterThanWanted = Math.Abs(c.Vel.X) > Math.Abs(want) && c.Vel.X * want > 0;
            if (c.Grounded)
            {
                if (!(inp.Boost && c.Boost > 0 && fasterThanWanted)) c.Vel.X = M.MoveTowards(c.Vel.X, want, p[P.GroundAccel] * dt);
            }
            else if (Math.Abs(stick.X) > 0.1f && !fasterThanWanted)
                c.Vel.X = M.MoveTowards(c.Vel.X, want, p[P.AirAccel] * dt);

            if (inp.JumpPressed)
            {
                if (c.Grounded)
                {
                    c.Vel.Y = p[P.JumpSpeed]; c.JumpsUsed = 1; c.Grounded = false;
                }
                else if (c.JumpsUsed < 2)
                {
                    c.JumpsUsed = 2;
                    if (steering)
                    {
                        Vec push = stick.NormalizedOr(new Vec(0, 1)) * p[P.DodgeSpeed];
                        c.Vel = new Vec(c.Vel.X + push.X, push.Y < 0 ? c.Vel.Y + push.Y : Math.Max(c.Vel.Y, push.Y));
                        c.FlipTime = FlipDuration;
                    }
                    else c.Vel.Y = p[P.JumpSpeed];
                }
            }

            float facing = c.Nose.X < 0 ? -1f : 1f;
            if (steering) c.Nose = stick.NormalizedOr(c.Nose);
            else if (c.Grounded) c.Nose = new Vec(facing, 0);

            c.Boosting = inp.Boost && c.Boost > 0f;
            if (c.Boosting)
            {
                c.Vel += c.Nose * (p[P.BoostAccel] * dt);
                c.Boost = Math.Max(0f, c.Boost - p[P.BoostUsePerSecond] * dt);
            }
            else if (c.Grounded) c.Boost = Math.Min(100f, c.Boost + p[P.BoostRefillPerSecond] * dt);

            c.Vel.Y -= p[P.CarGravity] * dt;
            c.Vel = c.Vel.ClampLength(p[P.CarMaxSpeed]);
            c.Pos += c.Vel * dt;
            c.FlipTime = Math.Max(0f, c.FlipTime - dt);

            var hit = Arena.Collide(p, ref c.Pos, ref c.Vel, p[P.CarRadius], 0f, false);
            c.Grounded = hit.Hit && hit.Normal.Y > 0.5f;
            if (c.Grounded) c.JumpsUsed = 0;
        }
    }

    /// <summary>Very simple opponent, so the mode can be tried alone.</summary>
    public static class Bot
    {
        public static CarInput Think(Params p, CarState c, int team, BallState ball)
        {
            float attack = team == 0 ? 1f : -1f;
            Vec d = ball.Pos - c.Pos;
            bool behindBall = d.X * attack > 0.3f;
            float near = p[P.BallRadius] + p[P.CarRadius] + 1.5f;

            float x = behindBall ? attack : -attack;                       // get behind the ball, then push it
            if (behindBall && d.Y > near && Math.Abs(d.X) < 1f) x = 0;     // wait below a high ball
            bool close = Math.Abs(d.X) < near && behindBall;
            var inp = new CarInput { Stick = new Vec(x, 0) };
            if (close && d.Y > 1.2f && c.Grounded) inp.JumpPressed = true;
            if (close && d.Y > 1.5f && !c.Grounded && c.Boost > 5f) { inp.Stick = d.NormalizedOr(new Vec(0, 1)); inp.Boost = true; }
            if (behindBall && c.Grounded && Math.Abs(d.X) > 6f && c.Boost > 50f) inp.Boost = true;
            return inp;
        }
    }
}
