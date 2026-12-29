using System;

namespace Dodgeball.Core
{
    public enum Flew : byte { On, Bounced, NeedsAim, Hit }

    /// <summary>State of one rocket. Whoever computes it needs nothing else, so it can be handed from machine to machine.</summary>
    public struct Rocket
    {
        public Vec3 Pos, Dir;          // Dir is not normalised on purpose: shorter than 1 means slower
        public float Speed;
        public int Deflections;
        public short Target, By;       // -1 = nobody
        public int Steer;              // steps until the view direction of the thrower counts
        public int Blind;              // steps without homing after a bounce
        public int Idle;               // steps since the last deflection
        public int Hold;               // steps the rocket still waits at its start and only points at its target
    }

    /// <summary>The blast of one player. A miss costs the same pause as a deflection.</summary>
    public struct Blaster
    {
        public int Wait;
        public void Step() { if (Wait > 0) Wait--; }
        public bool Fire(Tuning t) { if (Wait > 0) return false; Wait = Tuning.Steps(t.Cooldown); return true; }
    }

    public static class Flight
    {
        static readonly Vec3 Up = new Vec3(0, 1, 0);

        /// <summary>headStart: the rocket is as fast as if it had already been deflected this often.</summary>
        public static Rocket Spawn(Vec3 pos, short target, Vec3 targetFeet, Tuning t, int headStart = 0) => new Rocket
        {
            Pos = pos, Dir = (Eye(targetFeet, t) - pos).NormalizedOr(Up), Speed = t.SpeedAt(headStart), Deflections = headStart, Target = target, By = -1
        };

        public static Vec3 Eye(Vec3 feet, Tuning t) => feet + new Vec3(0, t.EyeHeight, 0);

        /// <summary>
        /// One step. NeedsAim: the steering time is over, now call Release with the current view direction.
        /// Without a target the rocket flies straight on and hits nobody.
        /// </summary>
        public static Flew Step(ref Rocket r, Vec3 targetFeet, Arena arena, Tuning t)
        {
            if (r.Hold > 0) { r.Hold--; r.Dir = (Eye(targetFeet, t) - r.Pos).NormalizedOr(r.Dir); return Flew.On; }
            if (++r.Idle > Tuning.Steps(t.StallAfter)) r.Speed = Math.Min(t.MaxSpeed, r.Speed + t.StallPerSecond * Tuning.Tick);
            if (r.Blind > 0) r.Blind--;
            else if (r.Target >= 0)
            {
                // Mixed and not normalised, exactly as in the original: this is what makes the rocket slow in tight curves.
                float share = Math.Min(1, t.TurnAt(r.Deflections) * Tuning.Tick / 0.1f);
                r.Dir += ((Eye(targetFeet, t) - r.Pos).NormalizedOr(r.Dir) - r.Dir) * share;
            }

            var done = Flew.On;
            float left = r.Speed * r.Dir.Length * Tuning.Tick;
            for (int i = 0; i < 8 && left > 0; i++)
            {
                var from = r.Pos;
                bool touched = arena.Move(ref r.Pos, ref r.Dir, ref left);
                if (r.Target >= 0 && Crosses(from, r.Pos, targetFeet, t)) return Flew.Hit;
                if (touched) { done = Flew.Bounced; r.Blind = Tuning.Steps(t.BounceBlind); }
            }
            return r.Steer > 0 && --r.Steer == 0 ? Flew.NeedsAim : done;
        }

        /// <summary>Would a press work right now? One single moment, there is no lasting parry.</summary>
        public static bool InReach(Vec3 rocket, Vec3 feet, Vec3 aim, Tuning t)
            => (rocket - Eye(feet, t) - aim.NormalizedOr(Up) * t.DeflectRadius).Length <= t.DeflectRadius;

        /// <summary>The player presses. True if the rocket turns round. Only its target can do that.</summary>
        public static bool Deflect(ref Rocket r, ref Blaster b, short player, Vec3 feet, Vec3 aim, bool pad, Tuning t)
            => b.Fire(t) && Turn(ref r, player, feet, aim, pad, t);

        /// <summary>The blast itself. One press can turn two rockets at once.</summary>
        public static bool Turn(ref Rocket r, short player, Vec3 feet, Vec3 aim, bool pad, Tuning t)
        {
            if (r.Target != player || r.Hold > 0 || !InReach(r.Pos, feet, aim, t)) return false;
            r.Dir = aim.NormalizedOr(Up);
            r.By = player; r.Target = -1; r.Blind = 0; r.Idle = 0;
            r.Steer = Tuning.Steps(pad ? t.SteerTimePad : t.SteerTime);
            return true;
        }

        /// <summary>The steering time is over: view direction, new target, and only now faster.</summary>
        public static void Release(ref Rocket r, Vec3 aim, short target, Tuning t)
        {
            r.Dir = aim.NormalizedOr(Up);
            r.Speed = t.SpeedAt(++r.Deflections);
            r.Target = target; r.Steer = 0; r.Blind = 0; r.Idle = 0;
        }

        /// <summary>Steps until the rocket hits if the target stands still and nobody presses, at most "limit".</summary>
        public static int Predict(Rocket r, Vec3 targetFeet, Arena arena, Tuning t, int limit = 180)
        {
            for (int i = 1; i < limit; i++) if (Step(ref r, targetFeet, arena, t) == Flew.Hit) return i;
            return limit;
        }

        /// <summary>The target is gone: a new one, everything else stays.</summary>
        public static void Retarget(ref Rocket r, short target) => r.Target = target;

        /// <summary>Does the way from a to b touch the body? Checked along the whole way, a fast rocket covers more than a body width per step.</summary>
        public static bool Crosses(Vec3 a, Vec3 b, Vec3 feet, Tuning t)
        {
            float from = 0, to = 1;
            var p = a - feet; var d = b - a;

            if (Math.Abs(d.Y) < 1e-6f) { if (p.Y < 0 || p.Y > t.BodyHeight) return false; }
            else
            {
                float low = -p.Y / d.Y, high = (t.BodyHeight - p.Y) / d.Y;
                from = Math.Max(from, Math.Min(low, high)); to = Math.Min(to, Math.Max(low, high));
            }

            float qa = d.X * d.X + d.Z * d.Z, qb = p.X * d.X + p.Z * d.Z, qc = p.X * p.X + p.Z * p.Z - t.BodyRadius * t.BodyRadius;
            if (qa < 1e-9f) return qc <= 0 && from <= to;
            float root = qb * qb - qa * qc;
            if (root < 0) return false;
            root = (float)Math.Sqrt(root);
            return Math.Max(from, (-qb - root) / qa) <= Math.Min(to, (-qb + root) / qa);
        }
    }
}
