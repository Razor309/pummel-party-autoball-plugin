using System;
using System.Collections.Generic;

namespace Sideswipe.Core
{
    /// <summary>Computer player of the hoops mode. It looks ahead along the path of the ball, chooses the first place it can reach in time,
    /// and hits the ball there from the side that sends it in an arc into the basket. One car per team goes for the ball,
    /// the one furthest back guards its own ring, the others stay behind the ball.
    /// It keeps no memory of what it did: everything follows from the present situation. Only the path of the ball is shared by a team, that saves most of the work.</summary>
    public sealed class HoopBot
    {
        /// From further away it does not shoot straight at the basket. Decides how strong the bots are: from 11 on they score directly from the kickoff.
        const float ShotRange = 10f;
        const float Look = 1.8f, Thrust = 7f, Reaction = 0.12f;

        /// <summary>Where, when and in which direction the ball is to be hit.</summary>
        struct Plan { public Vec At, Ball, Push; public float Time, Speed; public bool Reachable; }

        readonly List<Plan>[] _plans = { new List<Plan>(), new List<Plan>() };
        readonly BallState[] _from = new BallState[2];

        /// All places along the path of the ball where a team could hit it.
        List<Plan> Path(Params p, int team, BallState ball)
        {
            var l = _plans[team]; var f = _from[team];
            if (l.Count > 0 && f.Pos.X == ball.Pos.X && f.Pos.Y == ball.Pos.Y && f.Vel.X == ball.Vel.X && f.Vel.Y == ball.Vel.Y) return l;
            _from[team] = ball; l.Clear(); float attack = team == 0 ? 1f : -1f;
            const float dt = 1f / 60f; int n = (int)(Look / dt);
            for (int i = 1; i <= n; i++)
            {
                BallSim.Step(p, ref ball, null, dt);
                if (i > 1 && Hoop.Inside(p, ball.Pos) != 0) break;
                if (i % 2 == 0 && i > 2) continue;
                var q = Aim(p, ball, attack); q.Time = i * dt; q.At.Y = Math.Max(q.At.Y, CarShape.Radius(p)); l.Add(q);
            }
            return l;
        }

        /// <param name="cars">all cars including the own one</param>
        public CarInput Think(Params p, in CarState c, int id, int team, BallState ball, List<CarBody> cars)
        {
            float attack = team == 0 ? 1f : -1f;
            var path = Path(p, team, ball); var mine = Find(p, path, c.Pos, c.Vel);

            // Who is first at the ball goes for it. The number decides between equals, so that never both go or both wait.
            int mates = 0, behindMe = 0; bool first = true; float own = Cost(mine);
            foreach (var o in cars)
            {
                if (o.Team != team || o.Id == id) continue;
                mates++;
                if (o.Pos.X * attack < c.Pos.X * attack - 0.01f || (Math.Abs(o.Pos.X - c.Pos.X) <= 0.01f && o.Id < id)) behindMe++;
                float other = Cost(Find(p, path, o.Pos, o.Vel));
                if (other < own - 0.02f || (other <= own + 0.02f && o.Id < id)) first = false;
            }
            var inp = first ? Go(p, c, mine, ball, attack) : behindMe == 0 ? Guard(p, c, ball, attack) : Follow(p, c, ball, attack, behindMe);
            return Careful(p, c, inp, id, team, ball, attack);
        }

        static float Cost(Plan q) => q.Time + (q.Reachable ? 0 : 1f);

        // ------------------------------------------------------------ choosing the hit

        static Plan Find(Params p, List<Plan> path, Vec pos, Vec vel)
        {
            var best = path[0]; float least = float.MaxValue;
            foreach (var q in path)
            {
                float free = Math.Max(0, q.Time - Reaction), way = (q.At - (pos + vel * (q.Time * 0.7f))).Length;
                float missing = way - Math.Min(0.5f * Thrust * free * free, p[P.CarMaxSpeed] * free);
                if (missing <= 0) { var hit = q; hit.Reachable = true; return hit; }
                if (missing < least) { least = missing; best = q; }
            }
            return best;
        }

        /// The push that sends the ball from here into the basket, or away from the own one.
        static Plan Aim(Params p, BallState b, float attack)
        {
            Vec want; float side = b.Pos.X * attack, tip = Hoop.Tip(p), rim = p[P.RimHeight], r = p[P.BallRadius];
            if (side < -(tip - 1.5f)) want = new Vec(attack * 9f, b.Pos.Y < rim + r ? 7f : 4f);      // near the own basket: only away
            else
            {
                Vec to = Hoop.Middle(p, attack) - b.Pos;
                if (side > tip && b.Pos.Y > rim + r) want = to.NormalizedOr(new Vec(0, -1)) * 9f;       // above the ring: slam it in
                else
                {
                    // An arc that comes down through the ring. Its top lies above ring and ball, but below the ceiling.
                    float g = p[P.BallGravity], top = Math.Min(p[P.ArenaHeight] - r - 0.4f, Math.Max(rim + 2.2f, b.Pos.Y + 0.6f));
                    float up = (float)Math.Sqrt(2 * g * Math.Max(0.1f, top - b.Pos.Y)), time = up / g + (float)Math.Sqrt(2 * Math.Max(0.1f, top - rim) / g);
                    want = new Vec(to.X / time * 1.08f, up);
                }
            }
            Vec change = want - b.Vel, push = change.NormalizedOr(new Vec(attack * 0.7f, 0.7f));
            return new Plan { Ball = b.Pos, Push = push, Speed = Math.Max(0, Vec.Dot(change, push)), At = b.Pos - push * (r + p[P.CarLength] * 0.5f) };
        }

        // ------------------------------------------------------------ going for the ball

        static CarInput Go(Params p, in CarState c, Plan q, BallState ball, float attack)
        {
            Vec to = (ball.Pos - c.Pos).NormalizedOr(q.Push);
            float gap = CarShape.Gap(p, c.Pos, c.Angle, ball.Pos, out Vec touch, out _);
            Vec target = q.At;

            // On the wrong side of the ball: around it, not through it.
            float reach = p[P.BallRadius] + p[P.CarLength];
            bool danger = ball.Pos.X * attack < -(Hoop.Tip(p) - 1f);
            // Above the own ring a hit from the wrong side is worse than none.
            if (danger && !c.Grounded && gap < 1.1f && ball.Pos.Y > p[P.RimHeight] - 0.5f && Vec.Dot(touch, new Vec(attack, 0.25f)) < 0.1f)
                return new CarInput { JumpHeld = true, Stick = touch * -1f, Boost = Vec.Dot(c.Nose, touch) < -0.3f };
            if (Vec.Dot(to, q.Push) < (danger ? 0.35f : 0.15f) && (ball.Pos - c.Pos).Length < reach + 2.5f)
            {
                Vec across = q.Push.Left; bool low = ball.Pos.Y < reach + 1f;
                if (low ? across.Y < 0 : Vec.Dot(c.Pos - ball.Pos, across) < 0) across = across * -1f;       // over a low ball, otherwise the shorter way
                target = q.Ball - q.Push * 0.6f + across * (reach + (danger ? 0.9f : 0.5f));
                target.Y = M.Clamp(target.Y, CarShape.Radius(p), p[P.ArenaHeight] - 1f);
                return Steer(p, c, target, 0.35f);
            }
            // Close and well placed: drive right through the ball.
            else if (gap < 1.2f && Vec.Dot(to, q.Push) > 0.6f) 
            {
                target = ball.Pos + ball.Vel * 0.08f + q.Push * 1.5f;
                // Without boost a jump beside a low ball leads nowhere, and two bots would hop on the spot forever: drive into it.
                if (c.Grounded && c.Boost < 30f && ball.Pos.Y < p[P.BallRadius] + 0.5f) target = new Vec(ball.Pos.X + Math.Sign(ball.Pos.X - c.Pos.X) * 1.5f, c.Pos.Y);
            }

            var inp = Steer(p, c, target, q.Time);
            // A flip into the ball gives far more speed. Good for clearing and for slamming it down, too much for a gentle arc.
            if (!c.Grounded && c.HasFlip && gap < 0.5f && Vec.Dot(touch, c.Nose) > 0.65f)
            {
                var shot = ball; Shots.Apply(p, ref shot, Shot.Red, touch); int lands = Hoop.Lands(p, shot);
                bool straight = lands * attack > 0 && (Hoop.Middle(p, attack) - ball.Pos).Length < ShotRange;
                bool away = lands * attack >= 0 && Vec.Dot(touch, q.Push) > 0.8f && q.Speed > 9f;           // never one that comes back into the own basket
                if (straight || away) { inp.Stick = touch; inp.JumpPressed = true; }
            }
            return inp;
        }

        /// Drives, jumps and flies so that the car is at the target after the given time.
        static CarInput Steer(Params p, in CarState c, Vec target, float time)
        {
            var inp = new CarInput { JumpHeld = true };
            Vec way = target - c.Pos;
            if (c.Grounded && c.Normal.Y > 0.6f)
            {
                float climb = target.Y - c.Pos.Y;
                float speed = way.X / Math.Max(0.15f, time);
                inp.Stick = Math.Abs(way.X) < 0.25f ? new Vec() : new Vec(Math.Sign(way.X), 0);
                inp.Boost = Math.Abs(speed) > p[P.GroundSpeed] && c.Boost > 45f && climb < 1f;
                float need = (float)Math.Sqrt(2 * Math.Max(0, climb) / 5.5f) + 0.1f;       // time to climb there
                if (climb > 0.35f && time <= need && Math.Abs(way.X) < 1.2f + p[P.CarMaxSpeed] * time) inp.JumpPressed = true;
                return inp;
            }
            if (c.Grounded)                                                            // on wall or ceiling: jump off once it leads there
            {
                inp.Stick = way.NormalizedOr(c.Normal);
                inp.JumpPressed = Vec.Dot(way, c.Normal) > 0.5f;
                return inp;
            }
            return Fly(p, c, target, time);
        }

        static CarInput Fly(Params p, in CarState c, Vec target, float time)
        {
            var inp = new CarInput { JumpHeld = true };
            float t = Math.Max(0.12f, time);
            if (c.Boost < 3f && c.Pos.Y < 2.2f && c.Vel.Y <= 0.5f)                       // nothing left: lands flat instead of standing on its nose
            {
                inp.Stick = c.Pos.Y < 0.8f ? new Vec() : new Vec(target.X < c.Pos.X ? -1 : 1, 0);
                if (c.Up.Y < -0.3f && c.SnapLeft <= 0) inp.SnapPressed = true;
                return inp;
            }
            Vec force = (target - c.Pos - c.Vel * t) * (2f / (t * t)) + new Vec(0, p[P.CarGravity]);
            inp.Stick = force.NormalizedOr(new Vec(0, 1));
            inp.Boost = force.Length > p[P.BoostAccel] * 0.45f && Vec.Dot(c.Nose, inp.Stick) > 0.75f;
            // Wheels down before the landing.
            if (c.Pos.Y < 1.6f && c.Vel.Y < 0 && force.Y < p[P.CarGravity] && c.Up.Y < -0.3f && c.SnapLeft <= 0) inp.SnapPressed = true;
            return inp;
        }

        readonly List<CarBody> _self = new List<CarBody> { new CarBody() };

        /// Would this input, kept for 0.4 seconds, send the ball into the own basket, while it would miss on its own?
        bool Spoils(Params p, CarState c, CarInput inp, int id, int team, BallState ball, int own)
        {
            const float dt = 1f / 60f;
            for (int i = 0; i < 24; i++)
            {
                CarSim.Step(p, ref c, inp, dt, ball);
                inp.JumpPressed = inp.SnapPressed = false;
                var before = ball;
                _self[0] = new CarBody { Id = id, Team = team, Pos = c.Pos, Vel = c.Vel, Angle = c.Angle, Roll = c.Roll };
                if (BallSim.Step(p, ref ball, _self, dt) >= 0) return Hoop.Lands(p, ball) == own && Hoop.Lands(p, before) != own;
            }
            return false;
        }

        /// About to touch the ball in a way that sends it into the own basket: takes the first way out that does not.
        CarInput Careful(Params p, in CarState c, CarInput inp, int id, int team, BallState ball, float attack)
        {
            int own = attack > 0 ? -1 : 1;
            if ((ball.Pos - c.Pos).Length > 1.8f + 0.4f * (ball.Vel - c.Vel).Length || !Spoils(p, c, inp, id, team, ball, own)) return inp;
            Vec line = (ball.Vel - c.Vel).NormalizedOr(new Vec(attack, 0)), away = (c.Pos - ball.Pos).NormalizedOr(line);
            Vec aside = (away - line * Vec.Dot(away, line)).NormalizedOr(line.Left);            // out of the line the ball comes along
            CarInput first = new CarInput();
            for (int i = 0; i < 6; i++)
            {
                Vec to = i == 0 ? aside : i == 1 ? away : i == 2 ? new Vec(-attack, 0) : i == 3 ? aside * -1f : i == 4 ? new Vec(0, 1) : new Vec(0, -1);
                var other = new CarInput { JumpHeld = inp.JumpHeld, Stick = to, Boost = !c.Grounded && Vec.Dot(c.Nose, to) > 0.3f };
                if (i == 0) first = other;
                if (!Spoils(p, c, other, id, team, ball, own)) return other;
            }
            return first;
        }

        // ------------------------------------------------------------ without the ball

        /// Waits on the own wall a little above the ring. Wheels on the wall fill up the boost.
        static CarInput Guard(Params p, in CarState c, BallState ball, float attack)
        {
            float wall = -attack * p[P.ArenaWidth] / 2f, high = p[P.RimHeight] + 1.6f;
            var inp = new CarInput { JumpHeld = true };
            if (!c.Grounded) { inp.Stick = new Vec(-attack, 0.3f); return inp; }
            if (c.Normal.X * attack > 0.8f)                                              // on the wall: slowly up and down, without gas it would fall
            {
                float y = c.Pos.Y - high, way = y > 0.8f ? -1 : y < -0.8f ? 1 : c.Vel.Y < 0 ? -1 : 1;
                inp.Stick = new Vec(0, way * 0.45f);
                return inp;
            }
            inp.Stick = c.Normal.Y > 0.9f || c.Normal.Y < 0 ? new Vec(-attack, 0) : new Vec(-attack * 0.7f, 0.7f);
            return inp;
        }

        /// Stays behind the ball on the floor, every car at its own distance.
        static CarInput Follow(Params p, in CarState c, BallState ball, float attack, int place)
        {
            var inp = new CarInput();
            if (!c.Grounded) { inp.Stick = new Vec(attack, 0); if (c.Pos.Y < 1.6f && c.Vel.Y < 0 && c.Up.Y < -0.3f && c.SnapLeft <= 0) inp.SnapPressed = true; return inp; }
            if (c.Normal.Y < 0.5f) { inp.Stick = c.Normal; inp.JumpPressed = true; return inp; }
            float room = p[P.ArenaWidth] / 2f - p[P.CornerRadius] - 0.5f;
            float x = M.Clamp(ball.Pos.X - attack * (3f + 2.5f * (place - 1)), -room, room), d = x - c.Pos.X;
            if (Math.Abs(d) > 0.8f) inp.Stick = new Vec(Math.Sign(d) * Math.Min(1f, Math.Abs(d) / 2f + 0.35f), 0);
            return inp;
        }
    }
}
