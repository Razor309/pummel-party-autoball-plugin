using System;

namespace Sideswipe.Core
{
    public struct CarInput { public Vec Stick; public bool JumpPressed, JumpHeld, Boost, RollHeld, SnapPressed; }

    /// <summary>State of a car that is driven on this machine. Pos is the centre.
    /// Angle is where the nose points. Roll turns the car around its own length: at 0 the roof is to the left of the nose,
    /// at 180 degrees to the right. So a car that stands on the floor has roll 0 when it looks right and 180 when it looks left.</summary>
    public struct CarState
    {
        public Vec Pos, Vel;
        public float Angle, Roll;
        public float Boost;                 // 0..100
        public bool Grounded, Boosting;     // grounded = the wheels hold on to floor, wall or ceiling
        public Vec Normal;                  // of that surface
        public bool HasFlip;                // one more jump or flip is available
        public float FlipTime, FlipSpin;    // remaining flip, and its direction (+1 / -1). Only for the picture
        public Vec FlipDir;
        public Shot Armed;                  // Red = a flip is running, Purple = a jump without direction
        public float ArmTime;               // since that jump
        public float ShotPause, ResetPause, LoosePause;
        public float SnapLeft;              // rest of a half roll
        public float Refill;                // how much faster than normal the boost fills up, 0 = normal
        public float HoldLeft; public Vec HoldDir;   // a held jump button lifts the car for this much longer

        public Vec Nose => Vec.FromAngle(Angle);
        public Vec Up => CarShape.Up(Angle, Roll);
    }

    public enum Shot : byte { None, Purple, Gold, Red, White }

    /// <summary>What happened to a car during one frame.</summary>
    public struct CarEvents
    {
        public Shot Shot; public Vec ShotDir;
        public bool Reset, Jumped, Flipped, Landed;
        public float LandSpeed;
    }

    /// <summary>A car is a rectangle with round ends: a line along its length and a radius of half its height.</summary>
    public static class CarShape
    {
        public static float Radius(Params p) => p[P.CarHeight] / 2f;
        public static float HalfLine(Params p) => (p[P.CarLength] - p[P.CarHeight]) / 2f;

        /// <summary>Direction of the roof. While rolling, the side that is nearer to the picture plane counts.</summary>
        public static Vec Up(float angle, float roll) => Vec.FromAngle(angle).Left * (Math.Cos(roll) < 0 ? -1f : 1f);

        /// <summary>Roof or wheels really face the picture plane, the car is not on its side.</summary>
        public static bool Flat(Params p, float roll) => Math.Abs(Math.Cos(roll)) >= Math.Cos(p[P.WheelAngle] * M.Deg);

        /// <summary>Gap between car and ball (negative = overlap). dir points from the car to the ball, along = place on the car, -1 tail to +1 nose.</summary>
        public static float Gap(Params p, Vec car, float angle, Vec ball, out Vec dir, out float along)
        {
            Vec nose = Vec.FromAngle(angle);
            float half = HalfLine(p), t = M.Clamp(Vec.Dot(ball - car, nose), -half, half);
            Vec d = ball - (car + nose * t);
            dir = d.NormalizedOr(new Vec(0, 1));
            along = Vec.Dot(ball - car, nose) / (p[P.CarLength] / 2f);
            return d.Length - Radius(p) - p[P.BallRadius];
        }

        /// <summary>The ball lies on the wheels, between the axles.</summary>
        public static bool OnWheels(Params p, float angle, float roll, Vec dir, float along)
            => Flat(p, roll) && Math.Abs(along) <= 0.75f && Vec.Dot(dir, Up(angle, roll)) <= -Math.Cos(p[P.WheelAngle] * M.Deg);
    }

    /// <summary>Clear rules decide about the shots, not pure physics. That is easier to learn and stays the same online.</summary>
    public static class Shots
    {
        public const float Pause = 0.3f;

        public static float Push(Params p, Shot s) => s == Shot.Purple ? p[P.PurplePush] : s == Shot.Gold ? p[P.GoldPush] : s == Shot.None ? 0 : p[P.RedPush];

        public static Shot Check(Params p, in CarState c, Vec ball, out Vec dir)
        {
            dir = new Vec();
            if (c.Armed == Shot.None || c.ShotPause > 0) return Shot.None;
            if (CarShape.Gap(p, c.Pos, c.Angle, ball, out Vec to, out _) > p[P.ShotReach]) return Shot.None;
            Vec nose = c.Nose, up = c.Up;

            if (c.Armed == Shot.Purple)
            {
                if (c.ArmTime > p[P.PurpleWindow] || !CarShape.Flat(p, c.Roll) || Vec.Dot(to, up) > -0.7f) return Shot.None;
                dir = (to - up).NormalizedOr(to);
                return Shot.Purple;
            }

            float front = Vec.Dot(to, nose), flip = Vec.Dot(to, c.FlipDir);
            if (front > 0.5f && flip > 0.3f && c.ArmTime <= p[P.RedWindow]) { dir = (to + c.FlipDir).NormalizedOr(to); return Shot.Red; }
            if (front < -0.5f && flip < -0.3f && c.ArmTime <= p[P.GoldWindow]) { dir = (to - nose + new Vec(0, 0.5f)).NormalizedOr(to); return Shot.Gold; }
            if (front < -0.5f && flip > 0.3f && up.Y < -0.3f && c.ArmTime <= p[P.RedWindow]) { dir = (to + c.FlipDir).NormalizedOr(to); return Shot.White; }
            return Shot.None;
        }

        /// <summary>The push is added to the speed the ball already has. Only a ball that comes towards the car is stopped first.</summary>
        public static void Apply(Params p, ref BallState b, Shot s, Vec dir)
        {
            float against = Vec.Dot(b.Vel, dir);
            if (against < 0) b.Vel -= dir * against;
            b.Vel = (b.Vel + dir * Push(p, s)).ClampLength(p[P.BallMaxSpeed]);
        }
    }

    public static class CarSim
    {
        const float StickDead = 0.3f, LooseSpeed = 0.8f, HoldTime = 0.2f, TurnEase = 11f, TurnSlowest = 60f, BrakeFactor = 1.5f;

        public static CarState Spawn(Params p, int team, int indexInTeam)
        {
            float dir = team == 0 ? -1f : 1f;                // team 0 defends the left goal
            // The first two places are those of the original (3.2 and 6.7 ball diameters), the others lie between them and in front.
            float w = p[P.ArenaWidth], last = w / 2f - p[P.CornerRadius] - p[P.CarLength] / 2f;
            float near = w * 0.19f, far = Math.Min(w * 0.39f, last);
            float x = indexInTeam == 0 ? near : indexInTeam == 1 ? far : indexInTeam == 2 ? (near + far) / 2f : near / 2f;
            bool left = dir > 0;
            return new CarState
            {
                Pos = new Vec(dir * x, CarShape.Radius(p)), Angle = left ? M.Pi : 0, Roll = left ? M.Pi : 0,
                Boost = 100f, Grounded = true, Normal = new Vec(0, 1), HasFlip = true
            };
        }

        /// <summary>Advances by one frame in small steps, so the frame rate does not change how the car flies.</summary>
        /// <param name="ball">null while the ball is not in play</param>
        public static CarEvents Step(Params p, ref CarState c, CarInput inp, float frameTime, BallState? ball = null)
        {
            var ev = new CarEvents();
            frameTime = Math.Min(frameTime, 0.1f);
            int n = Math.Max(1, (int)Math.Ceiling(frameTime / BallSim.StepTime - 0.01f));
            for (int i = 0; i < n; i++)
            {
                SubStep(p, ref c, inp, frameTime / n, ball, ref ev);
                inp.JumpPressed = inp.SnapPressed = false;
            }
            return ev;
        }

        static void SubStep(Params p, ref CarState c, CarInput inp, float dt, BallState? ball, ref CarEvents ev)
        {
            inp.Stick = inp.Stick.ClampLength(1f);
            c.FlipTime = Math.Max(0f, c.FlipTime - dt);
            c.ShotPause -= dt; c.ResetPause -= dt; c.LoosePause -= dt;
            if (c.Armed != Shot.None && (c.ArmTime += dt) > 1f) c.Armed = Shot.None;

            if (inp.JumpPressed) Jump(p, ref c, inp, ref ev);
            c.Boosting = inp.Boost && c.Boost > 0f;
            if (c.Boosting) c.Boost = Math.Max(0f, c.Boost - p[P.BoostUsePerSecond] * dt);
            else if (c.Grounded) c.Boost = Math.Min(100f, c.Boost + p[P.BoostRefillPerSecond] * (c.Refill > 0 ? c.Refill : 1f) * dt);

            if (c.HoldLeft > 0 && inp.JumpHeld && !c.Grounded) { c.Vel += c.HoldDir * (p[P.JumpHold] * Math.Min(dt, c.HoldLeft)); c.HoldLeft -= dt; }
            else c.HoldLeft = 0;

            if (c.Grounded) Drive(p, ref c, inp, dt); else Fly(p, ref c, inp, dt, ref ev);
            if (ball.HasValue) TouchBall(p, ref c, ball.Value, ref ev);
        }

        static void Jump(Params p, ref CarState c, CarInput inp, ref CarEvents ev)
        {
            if (c.Grounded)
            {
                c.Vel += c.Normal * p[P.JumpSpeed];
                c.HoldDir = c.Normal; c.HoldLeft = HoldTime;
                c.Grounded = false; c.HasFlip = true; c.LoosePause = 0.1f; ev.Jumped = true;
                return;
            }
            if (!c.HasFlip) return;
            c.HasFlip = false; c.ArmTime = 0; c.HoldLeft = 0;
            if (inp.Stick.Length > StickDead)
            {
                c.FlipDir = inp.Stick.NormalizedOr(new Vec(1, 0));
                // A flip never makes the car slower: speed against the flip is taken away first.
                float along = Vec.Dot(c.Vel, c.FlipDir);
                if (along < 0) c.Vel -= c.FlipDir * along;
                if (c.FlipDir.Y > -0.3f && c.Vel.Y < 0) c.Vel.Y = 0;
                c.Vel = (c.Vel + c.FlipDir * p[P.DodgeSpeed]).ClampLength(p[P.CarMaxSpeed]);
                c.FlipTime = p[P.FlipDuration];
                bool forward = Vec.Dot(c.FlipDir, c.Nose) >= 0;
                c.FlipSpin = (Vec.Dot(c.Up, c.Nose.Left) > 0 ? -1f : 1f) * (forward ? 1f : -1f);
                c.Armed = Shot.Red; ev.Flipped = true;
            }
            else
            {
                Vec up = c.Up;                      // always away from the wheels, not always upwards
                float along = Vec.Dot(c.Vel, up);
                c.Vel += up * (Math.Max(p[P.JumpSpeed], along + p[P.JumpSpeed]) - along);
                c.Armed = Shot.Purple; ev.Jumped = true;
            }
        }

        /// The wheels hold on to a surface: floor, corner, wall or ceiling.
        static void Drive(Params p, ref CarState c, CarInput inp, float dt)
        {
            Vec along = new Vec(c.Normal.Y, -c.Normal.X), stick = inp.Stick;
            float facing = Vec.Dot(c.Nose, along) < 0 ? -1f : 1f;
            float want = 0, s = Vec.Dot(stick, along), size = stick.Length;
            if (size > StickDead)
            {
                if (Math.Abs(s) > 0.35f * size) want = Math.Sign(s) * size;
                else if (Math.Abs(c.Normal.X) > 0.4f && Vec.Dot(stick, c.Normal) < 0) want = facing * size;   // pressing against the wall: drive on
            }
            if (want * facing < 0) facing = -facing;                     // turns round on the spot

            float speed = Vec.Dot(c.Vel, along), target = want * p[P.GroundSpeed];
            bool fasterThanWanted = Math.Abs(speed) > Math.Abs(target) && speed * target > 0;
            if (c.Boosting) speed += facing * p[P.BoostAccel] * dt;
            if (!(c.Boosting && (fasterThanWanted || want == 0)))
                speed = M.MoveTowards(speed, target, p[P.GroundAccel] * dt * (want == 0 ? 0.5f : fasterThanWanted ? 0.35f : speed * target < 0 ? BrakeFactor : 1f));
            speed = M.Clamp(speed, -p[P.CarMaxSpeed], p[P.CarMaxSpeed]);

            c.Pos += along * (speed * dt);
            Hold(p, ref c, facing);
            c.Vel = new Vec(c.Normal.Y, -c.Normal.X) * speed;

            // Without gas nothing keeps the car on a wall or on the ceiling.
            if (c.Normal.Y < 0.3f && want == 0 && !c.Boosting) { c.Grounded = false; c.Vel += c.Normal * LooseSpeed; c.LoosePause = 0.25f; }
        }

        static void Hold(Params p, ref CarState c, float facing)
        {
            float gap = Arena.Surface(p, c.Pos, out Vec n);
            c.Pos += n * (CarShape.Radius(p) - gap);
            c.Normal = n;
            c.Angle = (new Vec(n.Y, -n.X) * facing).Angle;
            c.Roll = facing > 0 ? 0 : M.Pi;
            c.SnapLeft = 0;
        }

        static void Fly(Params p, ref CarState c, CarInput inp, float dt, ref CarEvents ev)
        {
            bool steering = inp.Stick.Length > StickDead, flipping = c.FlipTime > 0;
            if (steering && !flipping)
            {
                float want = inp.Stick.Angle, d = M.Wrap(want - c.Angle);
                // Turns fast and slows down shortly before the wanted direction, as measured in the original.
                float step = Math.Min(p[P.TurnRate] * M.Deg, Math.Max(TurnSlowest * M.Deg, Math.Abs(d) * TurnEase)) * dt;
                if (Math.Abs(d) > 3f) c.Angle = M.Wrap(c.Angle + (Math.Cos(c.Angle) >= 0 ? step : -step));   // half a turn: over the top
                else c.Angle = M.TurnTowards(c.Angle, want, step);
            }
            if (Math.Abs(inp.Stick.X) > 0.1f && !(c.Vel.X * inp.Stick.X > 0 && Math.Abs(c.Vel.X) > p[P.GroundSpeed]))
                c.Vel.X += inp.Stick.X * p[P.AirAccel] * dt;
            RollStep(p, ref c, inp, dt);

            if (c.Boosting) c.Vel += c.Nose * (p[P.BoostAccel] * dt);
            c.Vel.Y -= p[P.CarGravity] * dt * (flipping ? 0.4f : 1f);
            c.Vel = c.Vel.ClampLength(p[P.CarMaxSpeed]);
            c.Pos += c.Vel * dt;
            HitArena(p, ref c, inp, dt, ref ev);
        }

        static void RollStep(Params p, ref CarState c, CarInput inp, float dt)
        {
            float quick = M.Pi / p[P.SnapTime] * dt;
            if (inp.SnapPressed) c.SnapLeft += M.Pi - (c.SnapLeft > 0 ? 0 : M.Wrap(c.Roll - NearestFlat(c.Roll)));
            if (inp.RollHeld) { c.Roll = M.Wrap(c.Roll + p[P.RollRate] * M.Deg * dt); c.SnapLeft = 0; }
            else if (c.SnapLeft > 0)
            {
                float d = Math.Min(quick, c.SnapLeft);
                c.Roll = M.Wrap(c.Roll + d); c.SnapLeft -= d;
                if (c.SnapLeft <= 1e-4f) { c.SnapLeft = 0; c.Roll = NearestFlat(c.Roll); }
            }
            else c.Roll = M.TurnTowards(c.Roll, NearestFlat(c.Roll), quick);   // released: settles on the nearer side
        }

        static float NearestFlat(float roll) => Math.Cos(roll) >= 0 ? 0 : M.Pi;

        static void HitArena(Params p, ref CarState c, CarInput inp, float dt, ref CarEvents ev)
        {
            float r = CarShape.Radius(p), half = CarShape.HalfLine(p), deepest = 0;
            Vec n = new Vec();
            for (int end = -1; end <= 1; end += 2)
            {
                float inside = r - Arena.Surface(p, c.Pos + c.Nose * (half * end), out Vec m);
                if (inside > deepest) { deepest = inside; n = m; }
            }
            if (deepest <= 0) return;
            c.Pos += n * deepest;

            float into = -Vec.Dot(c.Vel, n);
            bool wheels = CarShape.Flat(p, c.Roll) && Vec.Dot(c.Up, n) > 0.55f, floor = n.Y > 0.3f;
            if (wheels && into > -0.01f)
            {
                c.HasFlip = true;
                if (c.LoosePause <= 0 && (floor || inp.Stick.Length > StickDead || c.Boosting))
                {
                    ev.Landed = true; ev.LandSpeed = Math.Max(ev.LandSpeed, into);
                    Vec along = new Vec(n.Y, -n.X);
                    float facing = Vec.Dot(c.Nose, along) < 0 ? -1f : 1f, speed = Vec.Dot(c.Vel, along);
                    c.Grounded = true; c.FlipTime = 0; c.Armed = Shot.None;
                    Hold(p, ref c, facing);
                    c.Vel = new Vec(c.Normal.Y, -c.Normal.X) * speed;
                    return;
                }
            }
            if (into > 0) c.Vel += n * into;
            if (!floor || wheels) return;

            // Lies on its roof, nose or tail: gets back on the wheels by itself.
            Vec t = new Vec(n.Y, -n.X);
            c.Vel -= t * (Vec.Dot(c.Vel, t) * Math.Min(1f, 3f * dt));
            c.FlipTime = 0;
            float side = Vec.Dot(c.Up, c.Nose.Left) > 0 ? 1f : -1f, turn = 600f * M.Deg * dt;
            float target = (t * side).Angle;
            if (Math.Abs(M.Wrap(target - c.Angle)) < 1.9f) c.Angle = M.TurnTowards(c.Angle, target, turn);
            else
            {
                float near = Vec.Dot(c.Nose, t) < 0 ? -1f : 1f;
                c.Angle = M.TurnTowards(c.Angle, (t * near).Angle, turn);
                c.Roll = M.TurnTowards(c.Roll, near > 0 ? 0 : M.Pi, turn);
                if (Math.Abs(M.Wrap(c.Roll - (near > 0 ? 0 : M.Pi))) > 1.5f) c.Roll = M.Wrap(c.Roll + Math.Sign(M.Wrap((near > 0 ? 0 : M.Pi) - c.Roll)) * M.Pi / p[P.SnapTime] * dt);
            }
        }

        static void TouchBall(Params p, ref CarState c, BallState ball, ref CarEvents ev)
        {
            var shot = Shots.Check(p, c, ball.Pos, out Vec dir);
            if (shot != Shot.None)
            {
                ev.Shot = shot; ev.ShotDir = dir;
                c.Armed = Shot.None; c.ShotPause = Shots.Pause;
                if (shot == Shot.White) Reset(p, ref c, ref ev);
                return;
            }
            if (c.Grounded || c.ResetPause > 0 || c.ShotPause > 0) return;
            if (CarShape.Gap(p, c.Pos, c.Angle, ball.Pos, out Vec to, out float along) < 0.05f && CarShape.OnWheels(p, c.Angle, c.Roll, to, along))
            {
                if (!c.HasFlip) Reset(p, ref c, ref ev);
                c.ResetPause = 0.1f;
            }
        }

        static void Reset(Params p, ref CarState c, ref CarEvents ev)
        {
            c.HasFlip = true; ev.Reset = true;
            c.Boost = Math.Min(100f, c.Boost + p[P.ResetBoost]);
        }
    }

    /// <summary>Simple opponent for goals, so the mode can be tried alone. Shoots red shots only. For baskets see HoopBot.</summary>
    public static class Bot
    {
        public static CarInput Think(Params p, CarState c, int team, BallState ball)
        {
            float attack = team == 0 ? 1f : -1f;
            Vec goal = new Vec(attack * p[P.ArenaWidth] / 2f, p[P.GoalBottom] + p[P.GoalHeight] / 2f);
            Vec ahead = ball.Pos + ball.Vel * 0.25f, d = ahead - c.Pos;
            float near = p[P.BallRadius] + p[P.CarLength];
            bool behind = d.X * attack > 0.2f;
            var inp = new CarInput { JumpHeld = true };

            if (c.Grounded)
            {
                if (c.Normal.Y < 0.5f) { inp.Stick = c.Normal; inp.JumpPressed = true; return inp; }   // off the wall
                float x = behind ? attack : -attack;                      // get behind the ball, then push it
                if (behind && d.Y > near + 1.2f && Math.Abs(d.X) < 1.2f) x = 0;   // wait below a high ball
                inp.Stick = new Vec(x, 0);
                inp.Boost = (Math.Abs(d.X) > 5f && c.Boost > 40f) || (!behind && c.Boost > 60f);
                float reach = Math.Max(2.2f, Math.Abs(c.Vel.X) * 0.35f + 1f);
                if (behind && Math.Abs(d.X) < reach && d.Y > 0.5f && d.Y < 5f) inp.JumpPressed = true;
                return inp;
            }

            Vec aim = d.NormalizedOr(new Vec(attack, 0));
            float gap = CarShape.Gap(p, c.Pos, c.Angle, ball.Pos, out Vec to, out _);
            inp.Stick = aim;
            if (behind && c.HasFlip && gap < 0.9f && Vec.Dot(to, c.Nose) > 0.6f && Vec.Dot(to, (goal - ball.Pos).NormalizedOr(aim)) > 0.2f)
            { inp.Stick = to; inp.JumpPressed = true; return inp; }
            if (behind && d.Y > 0.3f && c.Boost > 5f && Vec.Dot(c.Nose, aim) > 0.7f) inp.Boost = true;
            if (!behind) inp.Stick = new Vec(-attack, 0.2f);
            // Wheels down before the landing.
            if (c.Pos.Y < 1.6f && c.Vel.Y < 0 && c.Up.Y < -0.3f && c.SnapLeft <= 0) inp.SnapPressed = true;
            return inp;
        }
    }
}
