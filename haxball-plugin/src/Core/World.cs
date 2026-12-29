using System;
using System.Collections.Generic;

namespace Scheibenkick.Core
{
    /// <summary>What a player wants in one step. Direction as a number, so that it is exactly the same on every machine:
    /// 0 = none, 1 to 240 = angle in steps of 1.5 degrees. There is no half speed, like in the original.</summary>
    public struct Input
    {
        public byte Dir;
        public bool Kick;
        /// <summary>A kick key has been pressed anew. Counts even while another one is still held, so two keys can take turns.</summary>
        public bool Again;

        public static byte Towards(Vec v)
        {
            if (v.Length < 1e-4f) return 0;
            int i = (int)Math.Round(Math.Atan2(v.Y, v.X) / Math.PI * 120);
            return (byte)((i + 240) % 240 + 1);
        }

        public static Vec Direction(byte dir)
        {
            if (dir == 0 || dir > 240) return new Vec();
            double a = (dir - 1) * Math.PI / 120;
            return new Vec((float)Math.Cos(a), (float)Math.Sin(a));
        }
    }

    public struct Ball { public Vec Pos, Vel; }

    public sealed class Body
    {
        public int Id, Team;
        public Vec Pos, Vel;
        public Input In;
        /// <summary>The kick key is held and has not kicked yet. This is when the rim turns white.</summary>
        public bool Armed;
        /// <summary>Has kicked in this step.</summary>
        public bool Fired;
        /// <summary>False for a disc that is replayed from a message: then its owner has decided about the kick.</summary>
        public bool Live = true;
        public byte Kicks;
        internal bool Held;
    }

    /// <summary>Discs, ball, boards, posts and nets. Everything is simulated the same way on every machine.</summary>
    public sealed class World
    {
        public const float StepTime = 1f / 60f, BallMax = 15f;
        /// <summary>So much further away the ball may be for a kick that was on its way for a while.</summary>
        public const float Late = 10f;
        public readonly Params P;
        public readonly Field Field;
        public readonly List<Body> Bodies = new List<Body>();
        public Ball Ball;
        /// <summary>Team that kicks off while the barrier stands, otherwise -1.</summary>
        public int Barrier = -1;

        public World(Params p, FieldKind kind) { P = p; Field = new Field(p, kind); }

        /// <summary>One step in the order of the original: kick, run, move, collide.</summary>
        public void Step()
        {
            Vec push = new Vec();                                   // all kicks see the same ball, so their order does not matter
            foreach (var b in Bodies) push += Kick(b);
            Ball.Vel += push;

            foreach (var b in Bodies)
            {
                b.Vel += Input.Direction(b.In.Dir) * P[b.Armed ? Core.P.KickAccel : Core.P.Accel];
                b.Pos += b.Vel; b.Vel *= P[Core.P.DiscDamping];
            }
            Ball.Vel = Ball.Vel.ClampLength(BallMax);
            Vec before = Ball.Pos;
            Ball.Pos += Ball.Vel; Ball.Vel *= P[Core.P.BallDamping];

            float r = P[Core.P.DiscRadius], rb = P[Core.P.BallRadius], disc = P[Core.P.DiscBounce];
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                for (int k = i + 1; k < Bodies.Count; k++)
                {
                    var o = Bodies[k];
                    Collide(ref b.Pos, ref b.Vel, 1, ref o.Pos, ref o.Vel, 1, 2 * r, disc * disc);
                }
                Collide(ref b.Pos, ref b.Vel, 1, ref Ball.Pos, ref Ball.Vel, 2, r + rb, disc * P[Core.P.BallBounce]);
            }

            for (int i = 0; i < 4; i++)
            {
                Vec post = Field.Post(i), still = new Vec();
                foreach (var b in Bodies) Collide(ref b.Pos, ref b.Vel, 1, ref post, ref still, 0, r + P[Core.P.PostRadius], disc * P[Core.P.PostBounce]);
                Collide(ref Ball.Pos, ref Ball.Vel, 1, ref post, ref still, 0, rb + P[Core.P.PostRadius], P[Core.P.BallBounce] * P[Core.P.PostBounce]);
            }
            foreach (var b in Bodies) KeepInside(b, r);
            KeepBallInside(before, rb);
            Ball.Vel = Ball.Vel.ClampLength(BallMax);
        }

        Vec Kick(Body b)
        {
            if (b.Live)
            {
                b.Armed = b.In.Kick && (b.Armed || !b.Held || b.In.Again);         // a new press; after a kick the key has to be let go first
                b.Held = b.In.Kick; b.Fired = b.Armed;
            }
            if (!b.Fired) return new Vec();
            Vec d = Ball.Pos - b.Pos;
            b.Fired = d.Length - P[Core.P.DiscRadius] - P[Core.P.BallRadius] < P[Core.P.KickReach] + (b.Live ? 0 : Late);
            if (!b.Fired) return new Vec();
            b.Armed = false; b.Kicks++;
            return d.NormalizedOr(new Vec(1, 0)) * P[Core.P.KickForce];
        }

        /// <summary>Weight as in the original: the share of the overlap and of the change of speed goes by "gives", 0 = does not move.</summary>
        static void Collide(ref Vec a, ref Vec va, float givesA, ref Vec b, ref Vec vb, float givesB, float reach, float bounce)
        {
            Vec d = a - b; float gap = d.Length;
            if (gap >= reach) return;
            Vec n = d.NormalizedOr(new Vec(0, 1));
            float share = givesA / (givesA + givesB);
            a += n * ((reach - gap) * share); b -= n * ((reach - gap) * (1 - share));
            float speed = Vec.Dot(va - vb, n);
            if (speed >= 0) return;
            speed *= 1 + bounce;
            va -= n * (speed * share); vb += n * (speed * (1 - share));
        }

        /// <summary>Discs simply stop at the outer edge. While the barrier stands, everyone also keeps to his own half,
        /// only the team that kicks off may enter the centre circle.</summary>
        void KeepInside(Body b, float r)
        {
            float x = Field.OuterX - r, y = Field.OuterY - r;
            if (Math.Abs(b.Pos.X) > x) { if (b.Pos.X * b.Vel.X > 0) b.Vel.X = 0; b.Pos.X = Math.Sign(b.Pos.X) * x; }
            if (Math.Abs(b.Pos.Y) > y) { if (b.Pos.Y * b.Vel.Y > 0) b.Vel.Y = 0; b.Pos.Y = Math.Sign(b.Pos.Y) * y; }
            if (Barrier < 0) return;

            float own = b.Team == 0 ? -1 : 1, circle = b.Pos.Length;
            Vec to = b.Pos;
            if (b.Team == Barrier)
            {
                if (b.Pos.X * own >= r || circle <= Field.Circle - r) return;
                Vec half = new Vec(own * r, b.Pos.Y), inner = b.Pos * ((Field.Circle - r) / circle);
                to = (half - b.Pos).Length < (inner - b.Pos).Length ? half : inner;
            }
            else
            {
                if (to.X * own < r) to.X = own * r;
                float l = to.Length;
                if (l < Field.Circle + r) to = to.NormalizedOr(new Vec(own, 0)) * (Field.Circle + r);
                if (to.X * own < r) to.X = own * r;
            }
            Vec n = to - b.Pos;
            if (n.Length < 1e-4f) return;
            n = n.NormalizedOr(new Vec(own, 0)); b.Pos = to;
            float into = Vec.Dot(b.Vel, n);
            if (into < 0) b.Vel -= n * into;
        }

        /// <summary>Boards around the pitch, and the net with its round corners behind each goal.</summary>
        void KeepBallInside(Vec before, float r)
        {
            float ball = P[Core.P.BallBounce], wall = ball * P[Core.P.WallBounce], net = ball * P[Core.P.NetBounce], line = Field.HalfLength;
            float side = Ball.Pos.X < 0 ? -1 : 1, x = Ball.Pos.X * side, was = before.X * side;
            bool inGoal = false;
            if (x > line)
            {
                // Which way did it cross the line? Through the goal, or through the boards beside it.
                float at = was > line ? 0 : before.Y + (Ball.Pos.Y - before.Y) * (line - was) / Math.Max(1e-4f, x - was);
                inGoal = Math.Abs(at) < Field.GoalHalf;
            }
            if (!inGoal)
            {
                Board(ref Ball.Pos.Y, ref Ball.Vel.Y, Field.HalfWidth - r, wall);
                if (Math.Abs(Ball.Pos.Y) >= Field.GoalHalf || x > line) Board(ref Ball.Pos.X, ref Ball.Vel.X, line - r, wall);
                return;
            }
            Board(ref Ball.Pos.Y, ref Ball.Vel.Y, Field.GoalHalf - r, net);
            float back = line + Field.NetDepth;
            if (x > back - r) Board(ref Ball.Pos.X, ref Ball.Vel.X, back - r, net);
            Vec corner = new Vec(side * (back - Field.NetCorner), (Ball.Pos.Y < 0 ? -1 : 1) * (Field.GoalHalf - Field.NetCorner)), d = Ball.Pos - corner;
            float room = Math.Max(0, Field.NetCorner - r);
            if (d.X * side <= 0 || d.Y * corner.Y <= 0 || d.Length <= room) return;
            Vec n = d.NormalizedOr(new Vec(side, 0)); Ball.Pos = corner + n * room;
            float into = Vec.Dot(Ball.Vel, n);
            if (into > 0) Ball.Vel -= n * (into * (1 + net));
        }

        static void Board(ref float pos, ref float vel, float limit, float bounce)
        {
            if (Math.Abs(pos) <= limit) return;
            if (pos * vel > 0) vel *= -bounce;
            pos = Math.Sign(pos) * limit;
        }
    }
}
