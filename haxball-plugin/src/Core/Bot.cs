using System;

namespace Scheibenkick.Core
{
    /// <summary>Plays one disc. Runs on the host only. The nearest mate goes for the ball, the others cover the way to
    /// their own goal. It sees the ball 0.1 to 0.25 seconds late, otherwise it would never miss a touch.</summary>
    public sealed class Bot
    {
        readonly Random _rnd;
        readonly Ball[] _seen = new Ball[16];
        readonly int _late;
        int _n, _since;
        byte _round;
        float _aim, _wrong;             // where in the goal it aims (-1 to 1), and by how much it misjudges the angle
        Vec _stray;
        bool _pressed;

        public Bot(int seed) { _rnd = new Random(seed); _late = 6 + _rnd.Next(10); }

        float Random(float size) => (float)(_rnd.NextDouble() * 2 - 1) * size;

        public Input Think(World w, Match m, Body me)
        {
            if (m.Round != _round) { _round = m.Round; _n = 0; }
            _seen[_n++ % _seen.Length] = w.Ball;
            Ball ball = _seen[Math.Max(0, _n - 1 - _late) % _seen.Length];
            for (int i = 0; i < Math.Min(_late, _n - 1); i++) { ball.Pos += ball.Vel; ball.Vel *= w.P[P.BallDamping]; }      // expects it to roll on
            var f = w.Field;
            ball.Pos.Y = M.Clamp(ball.Pos.Y, -f.HalfWidth + 10, f.HalfWidth - 10);
            if (_since-- <= 0) { _since = 40 + _rnd.Next(60); _aim = FreeSpot(w, me, ball.Pos); _wrong = Random(0.09f); _stray = new Vec(Random(25), Random(25)); }

            float dir = me.Team == 0 ? 1 : -1;
            Vec goal = new Vec(dir * f.HalfLength, _aim * f.GoalHalf), own = new Vec(-dir * f.HalfLength, 0);
            int rank = 0, behind = 0, index = 0, mates = 0; float mine = Way(me, ball, dir);
            foreach (var b in w.Bodies)
            {
                if (b.Team != me.Team || b == me) continue;
                mates++; if (b.Id < me.Id) index++;
                float o = Way(b, ball, dir);
                if (o < mine || (o == mine && b.Id < me.Id)) rank++;
            }
            bool first = rank == 0;
            if (w.Barrier >= 0 && w.Barrier != me.Team) first = false;            // wait for the others to kick off
            behind = rank;

            var i1 = new Input();
            if (first) i1 = Attack(w, me, ball, goal, dir);
            else
            {
                // The last one stays near the goal, the others fill the room between ball and goal, one may go forward.
                Vec line = ball.Pos - own; Vec to;
                if (behind == mates && mates > 0 || mates == 0) to = own + line * (ball.Pos.X * dir > 0 ? 0.5f : 0.3f);
                else if (behind == 1 && mates >= 2 && ball.Pos.X * dir > -f.HalfLength * 0.2f)
                    to = new Vec(M.Clamp(ball.Pos.X + dir * 110, -f.HalfLength + 60, f.HalfLength - 60), (ball.Pos.Y > 0 ? -1 : 1) * f.HalfWidth * 0.45f);
                else to = own + line * 0.6f + new Vec(0, (index % 2 == 0 ? 1 : -1) * 45);
                to += _stray;                                  // nobody stands perfectly
                foreach (var b in w.Bodies) if (b.Team == me.Team && b != me && (b.Pos - to).Length < 45) to += (to - b.Pos).NormalizedOr(new Vec(0, 1)) * 30;
                i1.Dir = Run(me, to);
                i1.Kick = Clears(w, me, ball, dir);
            }
            // The key has to be let go before it can kick again.
            i1.Kick &= !(_pressed && !me.Armed);
            _pressed = i1.Kick;
            return i1;
        }

        /// <summary>Looks for the widest gap on the way to the goal. A bit of chance keeps it from being predictable.</summary>
        float FreeSpot(World w, Body me, Vec ball)
        {
            float best = -1, spot = 0, dir = me.Team == 0 ? 1 : -1;
            for (int i = -2; i <= 2; i++)
            {
                float y = i * 0.36f; Vec way = new Vec(dir * w.Field.HalfLength, y * w.Field.GoalHalf) - ball; float length = way.Length; Vec n = way.NormalizedOr(new Vec(dir, 0));
                float room = 60;
                foreach (var b in w.Bodies)
                {
                    if (b == me) continue;
                    Vec d = b.Pos - ball; float along = Vec.Dot(d, n);
                    if (along > 0 && along < length + 20) room = Math.Min(room, Math.Abs(d.X * n.Y - d.Y * n.X));
                }
                room += (float)_rnd.NextDouble() * 15;
                if (room > best) { best = room; spot = y; }
            }
            return spot;
        }

        Input Attack(World w, Body me, Ball ball, Vec goal, float dir)
        {
            var f = w.Field; float touch = w.P[P.DiscRadius] + w.P[P.BallRadius];
            Vec shot = (goal - ball.Pos).NormalizedOr(new Vec(dir, 0));
            // The ball keeps its speed when it is kicked, so the direction has to make up for a part of it.
            Vec want = (shot * w.P[P.KickForce] - ball.Vel * 0.6f).NormalizedOr(shot);
            float c = (float)Math.Cos(_wrong), s = (float)Math.Sin(_wrong); want = new Vec(want.X * c - want.Y * s, want.X * s + want.Y * c);

            Vec d = ball.Pos - me.Pos; float far = d.Length, straight = Vec.Dot(d.NormalizedOr(want), want);
            var i = new Input();
            float meet = M.Clamp((far - touch) / 5f, 0, 25); Vec soon = ball.Pos + ball.Vel * meet;
            if (straight > 0.9f) i.Dir = Input.Towards(soon + want * 6 - me.Pos - me.Vel * 4);                 // well placed: through the ball
            else
            {
                Vec side = new Vec(-want.Y, want.X); float which = Vec.Dot(me.Pos - ball.Pos, side) >= 0 ? 1 : -1;
                Vec to = straight > 0.2f ? soon - want * (touch + 8) : soon + side * (which * (touch + 14)) - want * (straight < -0.3f ? 0 : 14);
                i.Dir = Run(me, to);
            }
            if (far - touch > w.P[P.KickReach] + 6) return i;

            Vec fly = ball.Vel + d.NormalizedOr(want) * w.P[P.KickForce];
            float left = (goal.X - ball.Pos.X) * dir;
            if (fly.X * dir > 0.5f)
            {
                float at = ball.Pos.Y + fly.Y / (fly.X * dir) * left;
                if (Math.Abs(at) < f.GoalHalf - 12 && left < 420) i.Kick = true;                              // on target
            }
            i.Kick |= Clears(w, me, ball, dir);
            return i;
        }

        /// <summary>Near the own goal anything that goes forward is good.</summary>
        static bool Clears(World w, Body me, Ball ball, float dir)
        {
            Vec d = ball.Pos - me.Pos;
            return ball.Pos.X * dir < -w.Field.HalfLength * 0.25f && d.X * dir > d.Length * 0.35f && d.Length < w.P[P.DiscRadius] + w.P[P.BallRadius] + 10;
        }

        /// <summary>How far a disc has to go to the ball. Whoever stands on the wrong side has to run around it.</summary>
        static float Way(Body b, Ball ball, float dir) => (ball.Pos + ball.Vel * 15 - b.Pos - b.Vel * 8).Length + ((ball.Pos.X - b.Pos.X) * dir < 0 ? 70 : 0);

        /// <summary>Direction to a place. Takes into account that a disc slides on for a while.</summary>
        static byte Run(Body me, Vec to)
        {
            Vec d = to - me.Pos - me.Vel * 14;
            return d.Length < 5 ? (byte)0 : Input.Towards(d);
        }
    }
}
