using System;

namespace Vollschwung.Core
{
    /// <summary>Order is part of the wire format: only append.</summary>
    public enum Mode : byte { Gone, Hang, Drop, Fly, Lob }
    public enum Move : byte { None, Up, Straight, Down, Smash, Spike, Bunt }

    /// <summary>One ball at one moment. From here every machine computes the same path, until somebody touches it.</summary>
    public struct Ball
    {
        public Mode Mode;
        public Vec Pos, Dir, Vel;               // Dir: of a flying ball, length 1. Vel: of a falling one, per frame
        public float Speed;
        public short Stop, StopTotal, Pause;    // frames left: frozen after a hit, stuck to a wall, hanging before it falls
        public short By;                        // whose colour it has, -1 nobody
        public byte Swing;                      // and which of his swings that was
        public ushort Taken;                    // who has already hit it at this spot, until it has got away from there
        public byte Chain;                      // full charges in a row by the same player
        public Move Last;
        public bool Charged;
        internal Vec From;                      // that spot
        internal ushort Spared;                 // only on this machine: who was struck, but the host said no

        public static Ball New(Vec at, float speed, int hang) => new Ball { Mode = Mode.Hang, Pos = at, Dir = new Vec(1, 0), Speed = speed, Pause = (short)hang, By = -1 };
        /// <summary>Would it throw this player out?</summary>
        public bool Deadly(short id) => Mode == Mode.Fly && Stop == 0 && By >= 0 && By != id;
        public static ushort Bit(short id) => (ushort)(1 << (id & 15));
    }

    public enum Touch : byte { None, Swing, Body }

    public struct Rect
    {
        public float X0, Y0, X1, Y1;
        public Rect(float x0, float y0, float x1, float y1) { X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; }

        /// <summary>Where a point moving from a along d (whole step) first is inside this rectangle, grown by r. 0..1, or 2 for never.
        /// This is how a ball that crosses the whole arena in one frame still cannot skip a figure.</summary>
        public float Enter(Vec a, Vec d, float r)
        {
            float t0 = 0, t1 = 1;
            return Clip(a.X, d.X, X0 - r, X1 + r, ref t0, ref t1) && Clip(a.Y, d.Y, Y0 - r, Y1 + r, ref t0, ref t1) ? t0 : 2;
        }

        static bool Clip(float a, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-6f) return a >= lo && a <= hi;
            float x = (lo - a) / d, y = (hi - a) / d;
            if (x > y) { float z = x; x = y; y = z; }
            t0 = Math.Max(t0, x); t1 = Math.Min(t1, y);
            return t0 <= t1;
        }
    }

    public static class Flight
    {
        /// <summary>One frame without anybody touching it: returns the way it wants to go. The ball itself does not move yet.
        /// Because it sticks to every wall for some frames, there is at most one straight piece per frame, however fast it is.</summary>
        public static Vec Way(in Ball b, Arena a, out int wall)
        {
            wall = 0;
            if (b.Mode == Mode.Gone || b.Stop > 0 || b.Pause > 0) return new Vec();
            const float r = Rules.BallRadius;
            Vec d = b.Mode == Mode.Fly ? b.Dir * b.Speed : b.Vel;
            float t = 1;
            Limit(b.Pos.X, d.X, -a.Half + r, a.Half - r, 1, ref t, ref wall);
            Limit(b.Pos.Y, d.Y, r, a.Height - r, 2, ref t, ref wall);
            return d * t;
        }

        static void Limit(float p, float d, float lo, float hi, int which, ref float t, ref int wall)
        {
            if (d == 0) return;
            float to = ((d > 0 ? hi : lo) - p) / d;
            if (to > t || to < 0 && d * (p - (lo + hi) / 2) < 0) return;
            t = Math.Max(0, to); wall = which;
        }

        /// So far a ball has to fly before somebody who has just hit it may do so again. A little more than a swing reaches: otherwise a few players
        /// standing together could keep the ball at one spot for ever.
        const float Away = 120;

        /// <summary>Goes that way and does what happens at its end. True if it has just met a wall.</summary>
        public static bool Go(ref Ball b, Arena a, Tuning t, Vec way, int wall)
        {
            if (b.Mode == Mode.Gone) return false;
            if (b.Stop > 0) { b.Stop--; return false; }
            if (b.Pause > 0) { if (--b.Pause == 0 && b.Mode == Mode.Hang) b.Mode = Mode.Drop; return false; }
            const float r = Rules.BallRadius;
            b.Pos = new Vec(M.Clamp(b.Pos.X + way.X, -a.Half + r, a.Half - r), M.Clamp(b.Pos.Y + way.Y, r, a.Height - r));
            if (b.Taken != 0 && (b.Pos - b.From).Length > (b.Mode == Mode.Fly ? Away : 30)) b.Taken = 0;
            if (b.Mode == Mode.Fly)
            {
                if (wall == 0) return false;
                b.Dir = wall == 1 ? new Vec(-b.Dir.X, b.Dir.Y) : new Vec(b.Dir.X, -b.Dir.Y);
                b.Pause = (short)t.WallPause;
                return true;
            }
            bool loud = false;
            if (wall == 1) { b.Vel.X *= -0.6f; loud = true; }
            if (wall == 2)
            {
                loud = Math.Abs(b.Vel.Y) > 1.5f;
                b.Vel = new Vec(b.Vel.X * 0.5f, loud ? -b.Vel.Y * 0.35f : 0);
                if (!loud && b.Pos.Y <= r + 0.01f) { b.Vel = new Vec(); return false; }             // lies there until somebody hits it
            }
            else if (b.Pos.Y > r + 0.01f || b.Vel.Y > 0) b.Vel.Y = Math.Max(b.Vel.Y - (b.Mode == Mode.Lob ? t.BuntGravity : t.DropGravity), -t.BuntFallMax);
            return loud;
        }

        public static void Step(ref Ball b, Arena a, Tuning t) { var way = Way(b, a, out int wall); Go(ref b, a, t, way, wall); }

        // ---------------------------------------------------------------- hitting it

        static Vec Angle(float degrees, int facing) { double w = degrees * Math.PI / 180; return new Vec((float)Math.Cos(w) * facing, (float)Math.Sin(w)); }

        /// <summary>Which way a hit sends the ball. Angles from the original, for its first figure.</summary>
        public static Vec Direction(Move m, int facing, bool grounded, float stickX)
        {
            switch (m)
            {
                case Move.Up: return Angle(60, facing);
                case Move.Down: return Angle(grounded ? -30 : -42, facing);
                case Move.Smash: return Angle(-42, facing);
                case Move.Spike: return stickX * facing > 0.4f ? Angle(-83, facing) : stickX * facing < -0.4f ? Angle(-97, facing) : new Vec(0, -1);
                case Move.Bunt: return stickX * facing > 0.4f ? Angle(65, facing) : stickX * facing < -0.4f ? Angle(115, facing) : new Vec(0, 1);
                default: return new Vec(facing, 0);
            }
        }

        /// <summary>Two or more hit it at the same time: it belongs to nobody, goes up softly, and all of them are pushed back. As in the original.</summary>
        public static Ball Clash(Ball b, Vec at, ushort who, Tuning t)
        {
            b.Pos = b.From = at; b.By = -1; b.Mode = Mode.Lob; b.Last = Move.None; b.Dir = new Vec(0, 1); b.Vel = b.Dir * t.BuntUp;
            b.Taken |= who; b.Stop = b.StopTotal = (short)t.BuntStop; b.Pause = 0; b.Chain = 0; b.Charged = false; b.Spared = 0;
            return b;
        }

        public static Ball Hit(Ball b, Vec at, in Fighter f, short by, Tuning t, float slowest, bool online)
        {
            bool again = b.By == by, soft = b.Mode == Mode.Lob;
            b.Pos = b.From = at; b.By = by; b.Swing = f.Swing; b.Last = f.Move; b.Pause = 0; b.Charged = false; b.Spared = 0; b.Vel = new Vec();
            b.Taken = (ushort)(b.Taken | Ball.Bit(by));
            if (!again || f.Move == Move.Spike) b.Chain = 0;
            b.Dir = Direction(f.Move, f.Facing, f.Grounded, f.StickX);
            if (f.Move == Move.Bunt)
            {
                b.Mode = Mode.Lob; b.Vel = b.Dir * t.BuntUp;
                b.Speed = Math.Max(slowest, b.Speed - t.BuntLoss);
                b.Stop = b.StopTotal = (short)t.BuntStop;
                return b;
            }
            b.Mode = Mode.Fly;
            float k = f.Move == Move.Smash ? 1 : M.Clamp(f.Charge / t.FullCharge, 0, 1);
            if (k >= 1) { b.Speed *= 1 + (float)Math.Pow(t.ChainFactor, b.Chain); if (b.Chain < 200) b.Chain++; b.Charged = true; }
            else b.Speed += t.SpeedPerHit + (float)Math.Round(t.PartialCharge * k);
            b.Speed = Math.Min(t.MaxSpeed, Math.Max(slowest, (float)Math.Round(b.Speed)));
            b.Stop = b.StopTotal = (short)Rules.StopFrames(t, b.Speed, soft || b.Charged, online);
            return b;
        }
    }
}
