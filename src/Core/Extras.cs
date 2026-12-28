using System;
using System.Collections.Generic;

namespace Sideswipe.Core
{
    /// <summary>Boost pads floating in the arena. Every machine watches all cars itself, so no messages are needed:
    /// a pad only matters to the car that touches it, and that car is driven on one machine.</summary>
    public sealed class Pads
    {
        public const float Radius = 0.7f;
        public readonly Vec[] Pos;
        readonly float[] _wait;

        public Pads(Params p)
        {
            float w = p[P.ArenaWidth], h = p[P.ArenaHeight];
            Pos = p[P.PadBoost] <= 0 ? new Vec[0] : new[] { new Vec(-w * 0.3f, h * 0.62f), new Vec(0, h * 0.86f), new Vec(w * 0.3f, h * 0.62f) };
            _wait = new float[Pos.Length];
        }

        public bool Ready(int i) => _wait[i] <= 0;
        public void Reset() { for (int i = 0; i < _wait.Length; i++) _wait[i] = 0; }
        public void Update(float dt) { for (int i = 0; i < _wait.Length; i++) _wait[i] -= dt; }

        /// <summary>Returns true if the car takes a pad right now.</summary>
        public bool Touch(Params p, Vec car, out int pad)
        {
            for (pad = 0; pad < Pos.Length; pad++)
                if (Ready(pad) && (car - Pos[pad]).Length < p[P.CarLength] / 2 + Radius) { _wait[pad] = p[P.PadRespawn]; return true; }
            return false;
        }
    }

    /// <summary>Cars push each other. Each machine moves only its own cars, so every car gives way by half.</summary>
    public static class Bump
    {
        public const float RamPause = 0.5f;

        /// <returns>true if the own car was rammed away: the faster car wins, the slower one flies</returns>
        public static bool Solve(Params p, ref CarState c, int ownId, CarBody other, bool mayRam, out bool touched)
        {
            float r = CarShape.Radius(p) * 1.15f, half = CarShape.HalfLine(p), best = 2 * r;
            touched = false;
            Vec n = new Vec();
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    Vec d = c.Pos + c.Nose * (half * i) - (other.Pos + Vec.FromAngle(other.Angle) * (half * k));
                    if (d.Length < best) { best = d.Length; n = d.NormalizedOr(new Vec(0, 1)); touched = true; }
                }
            if (!touched) return false;
            if (best < r * 0.5f)                         // deep inside each other: apart along the line between the middles
            {
                Vec d = c.Pos - other.Pos;
                n = d.Length > 0.01f ? d.NormalizedOr(n) : new Vec(ownId < other.Id ? -1 : 1, 0);
            }

            float theirs = Vec.Dot(other.Vel, n), mine = -Vec.Dot(c.Vel, n);
            if (mayRam && p[P.RamForce] > 0 && theirs + mine >= p[P.RamSpeed] && theirs > mine)
            {
                float push = Math.Min(theirs + mine, p[P.CarMaxSpeed]) * p[P.RamForce];
                c.Vel = (n * push + new Vec(0, push * 0.45f)).ClampLength(p[P.CarMaxSpeed]);
                c.Grounded = false; c.LoosePause = 0.15f;
                return true;
            }
            c.Pos += n * ((2 * r - best) * 0.5f);
            if (theirs + mine > 0) c.Vel += n * ((theirs + mine) * 0.5f);
            if (!c.Grounded && n.Y > 0.6f && c.Up.Y > 0.6f) c.HasFlip = true;      // landed on another car
            return false;
        }
    }
}
