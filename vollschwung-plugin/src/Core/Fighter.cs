using System;

namespace Vollschwung.Core
{
    /// <summary>Order is part of the wire format: only append.</summary>
    public enum St : byte { Free, Charge, Swing, Recover, Struck, Count }

    [Flags]
    public enum Btn : byte { None = 0, Jump = 1, Swing = 2, Bunt = 4 }

    public struct Input { public Vec Stick; public Btn Held, Pressed; }

    /// <summary>One figure. The machine of its player computes it, everyone else only sees the result. Pos = between the feet.</summary>
    public struct Fighter
    {
        public Vec Pos, Vel;
        public sbyte Facing;
        public St State;
        public short Frame, Charge, Wait;        // Frame: since the state began. Charge: frames held before this swing. Wait: left in Recover
        public Move Move;
        public byte Swing;                       // counts swings, one swing hits only once
        public bool Grounded, Frozen;
        public byte Jumps;
        public float StickX;                     // for spike and bunt, which also go backwards
        internal Btn Buffered;
        internal byte BufferAge;

        public void Go(St s) { State = s; Frame = 0; }
        public Rect Body => new Rect(Pos.X - Rules.HalfWidth, Pos.Y, Pos.X + Rules.HalfWidth, Pos.Y + Rules.Height);
        public bool Hitting(Tuning t) => State == St.Swing && !Frozen && Frame <= (Move == Move.Bunt ? t.BuntActive : t.SwingActive);
    }

    public static class Sim
    {
        public static Fighter Spawn(Vec at, int facing) => new Fighter { Pos = at, Facing = (sbyte)facing, Grounded = true };

        /// <summary>frozen: has just hit the ball and hangs with it.</summary>
        public static void Step(ref Fighter f, Arena a, Tuning t, Input i, bool frozen)
        {
            if (i.Pressed != 0) { f.Buffered = i.Pressed; f.BufferAge = 0; }
            else if (f.Buffered != 0 && ++f.BufferAge > Rules.Buffer) f.Buffered = 0;
            f.Frozen = frozen;
            if (frozen) return;
            if (f.State == St.Struck) { if (f.Frame < 1000) f.Frame++; return; }
            f.Frame++;
            switch (f.State)
            {
                case St.Free: Act(ref f, t, i); break;
                case St.Charge:
                    if (f.Charge < 1000) f.Charge++;
                    if (Math.Abs(i.Stick.X) > 0.3f) f.Facing = (sbyte)Math.Sign(i.Stick.X);
                    if ((i.Held & Btn.Swing) == 0) Begin(ref f, Choose(f, i.Stick), i.Stick);
                    break;
                case St.Swing:
                    if (f.Frame > (f.Move == Move.Bunt ? t.BuntActive : t.SwingActive)) { f.Go(St.Recover); f.Wait = (short)(f.Move == Move.Bunt ? t.BuntAfterMiss : t.AfterMiss); }
                    break;
                case St.Recover: if (--f.Wait <= 0) f.Go(St.Free); break;
            }
            Physics(ref f, a, t, i);
        }

        /// <summary>The ball is off, the swing that hit it ends.</summary>
        public static void AfterHit(ref Fighter f, Tuning t)
        {
            if (f.State != St.Swing) return;
            f.Frozen = false; f.Go(St.Recover); f.Wait = (short)(f.Move == Move.Bunt ? t.BuntAfterHit : t.AfterHit);
        }

        static bool Take(ref Fighter f, Btn b) { if ((f.Buffered & b) == 0) return false; f.Buffered = 0; return true; }

        static void Act(ref Fighter f, Tuning t, Input i)
        {
            if (Math.Abs(i.Stick.X) > 0.3f) f.Facing = (sbyte)Math.Sign(i.Stick.X);
            if (Take(ref f, Btn.Swing)) { f.Charge = 0; f.Go(St.Charge); }
            else if (Take(ref f, Btn.Bunt)) { f.Charge = 0; Begin(ref f, Move.Bunt, i.Stick); }
            else if (f.Jumps < 2 && Take(ref f, Btn.Jump))
            {
                f.Vel.Y = f.Grounded ? t.Jump : t.SecondJump;
                f.Jumps = (byte)(f.Grounded ? 1 : 2);
                f.Grounded = false;
            }
        }

        static Move Choose(in Fighter f, Vec stick)
        {
            if (stick.Y > 0.5f) return Move.Up;
            if (f.Grounded) return stick.Y < -0.5f ? Move.Down : Move.Straight;
            return stick.Y < -0.5f ? Move.Spike : Math.Abs(stick.X) > 0.5f ? Move.Smash : Move.Straight;
        }

        /// <summary>While the ball stands still the player may still choose the way of a plain swing or a spike. True if that changed something.</summary>
        public static bool Turn(ref Fighter f, Vec stick)
        {
            Move m = f.Move; float x = f.StickX;
            if (m == Move.Smash || m == Move.None) return false;
            if (m != Move.Spike && m != Move.Bunt) m = stick.Y > 0.5f ? Move.Up : stick.Y < -0.5f ? Move.Down : Move.Straight;
            else x = Math.Abs(stick.X) > 0.4f ? Math.Sign(stick.X) : 0;
            if (m == f.Move && x == f.StickX) return false;
            f.Move = m; f.StickX = x;
            return true;
        }

        static void Begin(ref Fighter f, Move m, Vec stick)
        {
            f.Move = m; f.StickX = Math.Abs(stick.X) > 0.4f ? Math.Sign(stick.X) : 0;
            f.State = St.Swing; f.Frame = 1; f.Swing++;
        }

        static void Physics(ref Fighter f, Arena a, Tuning t, Input i)
        {
            bool stands = f.Grounded && f.State != St.Free;                      // no walking while charging or swinging
            f.Vel.X = M.MoveTowards(f.Vel.X, stands ? 0 : i.Stick.X * t.Run, f.Grounded ? t.RunGrip : t.AirGrip);
            if (!f.Grounded)
            {
                bool fast = i.Stick.Y < -0.7f && f.Vel.Y < 0 && f.State == St.Free;
                f.Vel.Y = fast ? -t.FastFall : Math.Max(f.Vel.Y - t.Gravity, -t.FallMax);
            }
            f.Pos += f.Vel;
            float x = a.Half - Rules.HalfWidth;
            if (Math.Abs(f.Pos.X) > x) { f.Pos.X = Math.Sign(f.Pos.X) * x; f.Vel.X = 0; }
            if (f.Pos.Y > a.Height - Rules.Height) { f.Pos.Y = a.Height - Rules.Height; f.Vel.Y = Math.Min(0, f.Vel.Y); }
            if (f.Pos.Y <= 0 && f.Vel.Y <= 0) { f.Pos.Y = 0; f.Vel.Y = 0; f.Grounded = true; f.Jumps = 0; }
        }
    }

    /// <summary>What a swing covers. Sizes from the original, where exactly they sit is estimated.</summary>
    public static class Reach
    {
        /// <summary>First touch of the ball going this way with the swing, 0..1, or 2.</summary>
        public static float Enter(in Fighter f, Vec from, Vec way)
        {
            const float r = Rules.BallRadius;
            if (f.Move == Move.Spike) return Box(f, -61, -50, 61, 120).Enter(from, way, r);
            float t = Box(f, -30, 0, 94, 126).Enter(from, way, r);
            return f.Move == Move.Smash ? Math.Min(t, Box(f, -16, 126, 94, 198).Enter(from, way, r)) : t;
        }

        static Rect Box(in Fighter f, float x0, float y0, float x1, float y1)
            => f.Facing > 0 ? new Rect(f.Pos.X + x0, f.Pos.Y + y0, f.Pos.X + x1, f.Pos.Y + y1) : new Rect(f.Pos.X - x1, f.Pos.Y + y0, f.Pos.X - x0, f.Pos.Y + y1);
    }
}
