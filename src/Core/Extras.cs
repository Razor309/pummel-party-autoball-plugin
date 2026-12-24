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
                if (Ready(pad) && (car - Pos[pad]).Length < p[P.CarRadius] + Radius) { _wait[pad] = p[P.PadRespawn]; return true; }
            return false;
        }
    }

    /// <summary>Each machine decides for its own cars whether they were hit. The faster car wins, the slower one flies.</summary>
    public static class Ram
    {
        public const float Pause = 0.5f;

        public static bool Hit(Params p, Vec pos, Vec vel, Vec otherPos, Vec otherVel, out Vec newVel)
        {
            newVel = vel;
            Vec d = pos - otherPos;
            if (p[P.RamForce] <= 0 || d.Length > p[P.CarRadius] * 2 + 0.35f) return false;
            Vec n = d.NormalizedOr(new Vec(0, 1));
            float theirs = Vec.Dot(otherVel, n), mine = -Vec.Dot(vel, n);
            if (theirs < p[P.RamSpeed] || theirs <= mine) return false;
            newVel = (n * (theirs * p[P.RamForce]) + new Vec(0, theirs * p[P.RamForce] * 0.45f)).ClampLength(p[P.CarMaxSpeed]);
            return true;
        }
    }
}
