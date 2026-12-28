using System;

namespace SlapParty.Core
{
    /// <summary>Order is part of the wire format: only append.</summary>
    public enum St : byte
    {
        Free, Attack, Charge, Shield, ShieldDrop, ShieldStun, Grab, Hold, Held, Roll, Spot, AirDodge, Helpless,
        Stun, Down, Broken, Dizzy, LandLag, Count
    }

    [Flags]
    public enum Btn : byte { None = 0, Jump = 1, Light = 2, Strong = 4, Grab = 8, Shield = 16, Special = 32, Clutch = 64 }

    public struct Input { public Vec Stick; public Btn Held, Pressed; }

    /// <summary>One fighter. The machine of its player computes it, everyone else only sees the result.</summary>
    public struct Fighter
    {
        public Vec Pos, Vel, Launch;       // Launch: speed from a hit, slows down on its own
        public sbyte Facing;
        public St State;
        public short Frame;                // since the state began
        public MoveId Move;
        public byte Attack;                // counts attacks, so one swing cannot hit the same victim twice
        public short Freeze, StunLeft, ChargeFrames, Safe, GrabPause;
        public float Percent, Shield;
        public bool Grounded, AirDodged, Dropping, Tumble;   // Tumble: hit so hard that it ends lying on the floor
        public byte Jumps;
        public Vec Aim;
        public Btn Buffered;
        public byte BufferAge;

        public bool Untouchable
        {
            get
            {
                if (Safe > 0) return true;
                switch (State)
                {
                    case St.Roll: return Frame >= Rules.RollSafeFrom && Frame <= Rules.RollSafeTo;
                    case St.Spot: return Frame >= Rules.SpotSafeFrom && Frame <= Rules.SpotSafeTo;
                    case St.AirDodge: return Frame >= Rules.AirDodgeSafeFrom && Frame <= Rules.AirDodgeSafeTo;
                    case St.Down: return Frame <= Rules.DownSafe;
                    case St.Broken: return true;
                    case St.Attack: return Move == MoveId.Teleport && Frame >= 18 && Frame < 30;
                    default: return false;
                }
            }
        }
        public bool Blocking => State == St.Shield || State == St.ShieldStun;
        public bool CanBeGrabbed => !Untouchable && GrabPause == 0 && State != St.Held && State != St.Hold && State != St.Broken;
        public void Go(St s) { State = s; Frame = 0; if (s != St.Attack && s != St.Charge) Move = MoveId.None; }
    }

    /// <summary>All rules for a single fighter, one step = one frame at 60 per second.</summary>
    public static class Sim
    {
        public static Fighter Spawn(Vec at, int facing, bool safe) => new Fighter
        { Pos = at, Facing = (sbyte)facing, Shield = Rules.ShieldMax, Grounded = true, Safe = (short)(safe ? Rules.SpawnSafe : 0) };

        public static void Step(ref Fighter f, Character c, Stage stage, Input i)
        {
            if (i.Pressed != 0) { f.Buffered = i.Pressed; f.BufferAge = 0; }
            else if (f.Buffered != 0 && ++f.BufferAge > Rules.Buffer) f.Buffered = 0;
            if (f.Freeze > 0) { f.Freeze--; return; }
            if (f.Safe > 0) f.Safe--;
            if (f.GrabPause > 0) f.GrabPause--;
            if (f.State != St.Shield && f.State != St.ShieldStun) f.Shield = Math.Min(Rules.ShieldMax, f.Shield + Rules.ShieldRegen);
            f.Frame++;

            switch (f.State)
            {
                case St.Free: Act(ref f, c, stage, i); break;
                case St.Charge:
                    f.ChargeFrames++;
                    if ((i.Held & Btn.Strong) == 0 || f.ChargeFrames >= Rules.ChargeMax) { f.State = St.Attack; f.Frame = (short)c[f.Move].ChargeAt; }
                    break;
                case St.Attack: StepAttack(ref f, c, stage, i); break;
                case St.Shield: StepShield(ref f, i); break;
                case St.ShieldStun: if (--f.StunLeft <= 0) f.Go(St.Shield); break;
                case St.ShieldDrop: if (f.Frame >= Rules.ShieldDrop) f.Go(St.Free); break;
                case St.Grab: if (f.Frame >= Rules.GrabTotal) f.Go(St.Free); break;
                case St.Roll: if (f.Frame >= Rules.RollFrames) f.Go(St.Free); break;
                case St.Spot: if (f.Frame >= Rules.SpotFrames) f.Go(St.Free); break;
                case St.AirDodge: if (f.Frame >= Rules.AirDodgeFrames) f.Go(St.Helpless); break;
                case St.LandLag: if (--f.StunLeft <= 0) f.Go(St.Free); break;
                case St.Stun: if (--f.StunLeft <= 0) f.Go(f.Grounded && f.Tumble ? St.Down : St.Free); break;
                case St.Down: if (f.Frame >= Rules.DownFrames) f.Go(St.Free); break;
                case St.Broken: if (f.Frame >= Rules.BreakAir && f.Grounded) f.Go(St.Dizzy); break;
                case St.Dizzy: if (f.Frame >= Rules.DizzyFrames) { f.Shield = Rules.ShieldMax * 0.5f; f.Go(St.Free); } break;
            }
            Physics(ref f, c, stage, i);
        }

        static bool Take(ref Fighter f, Btn b) { if ((f.Buffered & b) == 0) return false; f.Buffered = 0; return true; }

        static void Act(ref Fighter f, Character c, Stage stage, Input i)
        {
            float sx = i.Stick.X, sy = i.Stick.Y;
            if (f.Grounded && Math.Abs(sx) > 0.3f) f.Facing = (sbyte)Math.Sign(sx);

            if (Take(ref f, Btn.Jump)) Jump(ref f, c);
            else if (Take(ref f, Btn.Grab)) { if (f.Grounded) f.Go(St.Grab); }
            else if (Take(ref f, Btn.Special))
            {
                if (sy > 0.5f) { f.Aim = i.Stick.NormalizedOr(new Vec(0, 1)); Begin(ref f, MoveId.Teleport); }
                else if (sy < -0.5f) { f.Vel.Y = 5.5f * Rules.KH; f.Grounded = false; Begin(ref f, MoveId.Stomp); }
            }
            else if (Take(ref f, Btn.Strong)) Begin(ref f, !f.Grounded ? MoveId.AirStrong : sy > 0.5f ? MoveId.UpStrong : sy < -0.5f ? MoveId.DownStrong : MoveId.SideStrong);
            else if (Take(ref f, Btn.Light))
            {
                bool side = Math.Abs(sx) > 0.5f && Math.Abs(sx) >= Math.Abs(sy);
                MoveId m = f.Grounded
                    ? side ? MoveId.SideLight : sy > 0.5f ? MoveId.UpLight : sy < -0.5f ? MoveId.DownLight : MoveId.Jab1
                    : side ? (Math.Sign(sx) == f.Facing ? MoveId.FAir : MoveId.BAir) : sy > 0.5f ? MoveId.UAir : sy < -0.5f ? MoveId.DAir : MoveId.NAir;
                Begin(ref f, m);
            }
            else if (!f.Grounded && Take(ref f, Btn.Shield) && !f.AirDodged)
            {
                f.AirDodged = true;
                f.Vel = i.Stick.Length > 0.3f ? i.Stick.NormalizedOr(new Vec()) * Rules.AirDodgeSpeed : new Vec();
                f.Go(St.AirDodge);
            }
            else if (f.Grounded && (i.Held & Btn.Shield) != 0 && f.Shield > 1f) f.Go(St.Shield);
            else if (f.Grounded && sy < -0.7f && stage.OnPlatform(f.Pos)) { f.Dropping = true; f.Grounded = false; f.Pos.Y -= 0.05f; }
        }

        static void Jump(ref Fighter f, Character c)
        {
            if (!f.Grounded && f.Jumps == 0) f.Jumps = 1;                          // walked off an edge: only the air jump is left
            if (f.Jumps >= 2) return;
            f.Vel.Y = (f.Jumps == 0 ? c.JumpSpeed : c.DoubleJumpSpeed) * Rules.KH;
            f.Jumps++;
            f.Grounded = false;
            f.Go(St.Free);
        }

        static void Begin(ref Fighter f, MoveId m) { f.Move = m; f.State = St.Attack; f.Frame = 0; f.ChargeFrames = 0; f.Attack++; }

        static void StepAttack(ref Fighter f, Character c, Stage stage, Input i)
        {
            var m = c[f.Move];
            if (m.CanCharge && f.ChargeFrames == 0 && f.Frame == m.ChargeAt && (i.Held & Btn.Strong) != 0) { f.State = St.Charge; return; }
            if (f.Move == MoveId.Jab1 || f.Move == MoveId.Jab2)
                if (f.Frame >= 10 && Take(ref f, Btn.Light)) { Begin(ref f, f.Move == MoveId.Jab1 ? MoveId.Jab2 : MoveId.Jab3); return; }
            if (f.Move == MoveId.Teleport && f.Frame == 30)
            {
                f.Pos += f.Aim * (c.TeleportDistance * Rules.KH);
                f.Grounded = false; f.Vel = f.Aim * 3f;
                PushOut(ref f, stage);
            }
            if (f.Move == MoveId.Stomp && f.Frame == 16) f.Vel = new Vec(0, -11f * Rules.KH);
            if (f.Frame < m.Total) return;
            f.Go(f.Move == MoveId.Teleport && !f.Grounded ? St.Helpless : St.Free);
        }

        static void StepShield(ref Fighter f, Input i)
        {
            f.Shield -= Rules.ShieldDrain;
            if (f.Shield <= 0) { Break(ref f); return; }
            if (Take(ref f, Btn.Grab | Btn.Light)) { f.Go(St.Grab); return; }      // as in the original: shield + attack grabs
            if (Take(ref f, Btn.Jump)) { f.Go(St.Free); f.Buffered = Btn.Jump; return; }
            if (Math.Abs(i.Stick.X) > 0.7f) { f.Aim = new Vec(Math.Sign(i.Stick.X), 0); f.Go(St.Roll); return; }
            if (i.Stick.Y < -0.7f) { f.Go(St.Spot); return; }
            if ((i.Held & Btn.Shield) == 0) f.Go(St.ShieldDrop);
        }

        public static void Break(ref Fighter f)
        {
            f.Shield = 0; f.StunLeft = 0; f.Go(St.Broken);
            f.Vel = new Vec(0, 6.5f * Rules.KH); f.Launch = new Vec(); f.Grounded = false;
        }

        static void Physics(ref Fighter f, Character c, Stage stage, Input i)
        {
            const float dt = Rules.Tick;
            if (f.State == St.Held) { f.Vel = new Vec(); return; }                 // the holder carries us
            float want = 0, grip = 60f;
            bool steer = f.State == St.Free || f.State == St.Helpless || (f.State == St.Attack && !f.Grounded && f.Move != MoveId.Teleport && f.Move != MoveId.Stomp) || (f.State == St.Charge && !f.Grounded);
            if (steer) want = i.Stick.X * (f.Grounded ? c.RunSpeed : c.AirSpeed) * Rules.KH;
            if (f.State == St.Roll) { want = f.Aim.X * Rules.RollDistance / (Rules.RollFrames * dt); grip = 1000f; }
            if (!f.Grounded) grip = steer ? 40f : 6f;
            if (f.State == St.LandLag) grip = 22f;                                 // sliding on after an air dodge into the ground
            if (f.State != St.AirDodge) f.Vel.X = M.MoveTowards(f.Vel.X, want, grip * dt);
            else f.Vel = f.Vel * 0.95f;

            if (!f.Grounded && f.State != St.AirDodge && !(f.Move == MoveId.Teleport && f.Frame < 30))
            {
                bool fast = f.State == St.Free && f.Vel.Y < 0 && i.Stick.Y < -0.7f;
                float max = f.Move == MoveId.Stomp ? 99f : (fast ? c.FastFall : c.MaxFall) * Rules.KH;
                if (fast) f.Vel.Y = -max;
                f.Vel.Y = Math.Max(f.Vel.Y - c.Gravity * Rules.KH * dt, -max);
            }
            else if (f.Move == MoveId.Teleport && f.Frame < 30) f.Vel = new Vec();

            float l = f.Launch.Length;
            if (l > 0) f.Launch = f.Launch * (Math.Max(0, l - Rules.LaunchBrake * dt) / l);

            Vec v = f.Vel + f.Launch;
            Vec old = f.Pos;
            f.Pos += v * dt;
            if (f.Grounded)
            {
                if (stage.Floor(f.Pos.X, f.Pos.Y, f.Pos.Y, false) != null && v.Y <= 0.01f) { f.Vel.Y = 0; return; }
                if (f.Blocking || f.State == St.Roll || f.State == St.Hold || (f.State == St.Attack && Math.Abs(f.Launch.X) < 0.1f))
                { f.Pos.X = old.X; f.Vel.X = 0; return; }                          // does not slip off the edge by itself
                f.Grounded = false;
                if (f.Jumps == 0) f.Jumps = 1;
            }
            if (f.Dropping && !Near(stage, f.Pos)) f.Dropping = false;
            if (v.Y <= 0)
            {
                float? floor = stage.Floor(f.Pos.X, old.Y, f.Pos.Y, f.Dropping || (i.Stick.Y < -0.7f && f.State == St.Free));
                if (floor != null) { Land(ref f, c, floor.Value); return; }
            }
            PushOut(ref f, stage);
        }

        static bool Near(Stage s, Vec p) { foreach (var q in s.Platforms) if (p.Y <= q.Y && p.Y > q.Y - 0.6f) return true; return false; }

        static void PushOut(ref Fighter f, Stage s)
        {
            float edge = s.Half + Rules.HalfWidth * 0.5f;
            if (f.Pos.Y >= 0 || f.Pos.Y + Rules.KH < -s.Depth || Math.Abs(f.Pos.X) >= edge) return;
            if (f.Pos.Y > -0.6f && Math.Abs(f.Pos.X) < s.Half) { f.Pos.Y = 0; return; }   // just reached the top
            int side = f.Pos.X < 0 ? -1 : 1;
            f.Pos.X = side * edge;
            if (f.Vel.X * side < 0) f.Vel.X = 0;
            if (f.Launch.X * side < 0) f.Launch.X = 0;
        }

        static void Land(ref Fighter f, Character c, float y)
        {
            f.Pos.Y = y; f.Grounded = true; f.Jumps = 0; f.AirDodged = false; f.Dropping = false;
            float speed = f.Vel.Y; f.Vel.Y = 0;
            if (f.Launch.Y < 0) f.Launch.Y = 0;
            int lag = 0;
            if (f.State == St.Attack || f.State == St.Charge) lag = f.Move == MoveId.Teleport && f.Frame < 30 ? 0 : c[f.Move].LandLag;
            if (f.State == St.AirDodge) lag = 10;
            if (f.State == St.Helpless) lag = 12;
            if (f.State == St.Stun) { if (f.Tumble && (speed < -6f || f.StunLeft < 12)) f.Go(St.Down); return; }
            if (lag > 0) { f.Go(St.LandLag); f.StunLeft = (short)lag; }
        }

        // ---------------------------------------------------------------- results decided by the host

        /// <summary>The victim may bend its flight by up to 18 degrees with the stick.</summary>
        public static void TakeHit(ref Fighter f, Vec launch, int stun, int freeze, float percent, Vec stick)
        {
            f.Percent = percent; f.Freeze = (short)freeze;
            if (stun <= 0) return;                                                  // a slap while being held
            float l = launch.Length;
            if (l > 0.1f && stick.Length > 0.3f)
            {
                Vec d = launch * (1 / l);
                float turn = M.Clamp(d.X * stick.Y - d.Y * stick.X, -1, 1) * 18f * (float)Math.PI / 180f, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                launch = new Vec(launch.X * cos - launch.Y * sin, launch.X * sin + launch.Y * cos);
            }
            f.Tumble = stun >= Rules.TumbleStun;
            f.Go(St.Stun); f.StunLeft = (short)stun; f.Launch = launch; f.Vel = new Vec(); f.Buffered = 0;
            if (f.Grounded && launch.Y < -0.1f) f.Launch.Y = -launch.Y * 0.8f;        // bounces off the floor
            f.Grounded = false; if (f.Jumps == 0) f.Jumps = 1; else if (f.Jumps > 1) f.Jumps = 1; f.AirDodged = false;
        }

        public static void PlayThrow(ref Fighter f, MoveId m) { f.Move = m; f.State = St.Attack; f.Frame = 0; f.ChargeFrames = 0; f.Buffered = 0; }

        public static void TakeBlock(ref Fighter f, float damage, int freeze, int pushFrom)
        {
            f.Shield -= damage * Rules.ShieldPerDamage;
            f.Freeze = (short)freeze;
            if (f.Shield <= 0) { Break(ref f); return; }
            f.Go(St.ShieldStun); f.StunLeft = (short)Rules.ShieldStun(damage, f.Shield);
            f.Vel.X = pushFrom * (2f + damage * 0.35f);
        }
    }

    /// <summary>Looks for hits. Runs on the attacker's machine at once, and again with some tolerance on the host.</summary>
    public static class Reach
    {
        /// <summary>Index of the hit window that touches the victim right now, or -1.</summary>
        public static int Find(in Fighter a, Character c, Vec victim, float extra = 0)
        {
            if (a.State != St.Attack || a.Freeze > 0) return -1;
            var hits = c[a.Move].Hits;
            for (int n = 0; n < hits.Length; n++)
                if (a.Frame >= hits[n].From && a.Frame <= hits[n].To && Touches(a.Pos, a.Facing, hits[n], victim, extra)) return n;
            return -1;
        }

        public static bool Touches(Vec from, int facing, Hit h, Vec victim, float extra)
        {
            float a = from.X + h.X0 * facing * Rules.KH, b = from.X + h.X1 * facing * Rules.KH;
            float x0 = Math.Min(a, b) - extra, x1 = Math.Max(a, b) + extra, y0 = from.Y + h.Y0 * Rules.KH - extra, y1 = from.Y + h.Y1 * Rules.KH + extra;
            return victim.X + Rules.HalfWidth >= x0 && victim.X - Rules.HalfWidth <= x1 && victim.Y + Rules.KH >= y0 && victim.Y <= y1;
        }

        public static bool Grabs(in Fighter a, Vec victim, float extra = 0)
        {
            float d = (victim.X - a.Pos.X) * a.Facing;
            return d > -0.3f - extra && d < Rules.GrabReach + Rules.HalfWidth + extra && Math.Abs(victim.Y - a.Pos.Y) < 1f + extra;
        }
    }
}
