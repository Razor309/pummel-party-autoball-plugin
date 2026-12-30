using System;

namespace Pfeilhagel.Core
{
    /// <summary>One arrow. Pos is the tip. The flight depends only on start and bend, so it ends at the same place on every machine.</summary>
    public sealed class Arrow
    {
        public int Key; public short Owner;           // Owner: who gets the point
        public bool Bomb, Loose, Stuck, Mine;         // Loose: fallen out of a quiver, hurts nobody
        public Vec Pos, Before, Vel, Start; public byte Dir; public int Age, StuckFor, HeldFor;
        public float Bend, Angle;                     // Bend: how far the aim assist turns it, chosen by the shooter's machine
        public short HeldAt = -1; public bool Asked;  // Asked: has already waited for an answer
        const int BendFrames = 10;

        public static Arrow Shoot(int key, short owner, Vec from, byte dir, bool bomb, Params p)
            => new Arrow { Key = key, Owner = owner, Start = from, Pos = from, Before = from, Dir = dir, Bomb = bomb, Vel = Vec.At(dir * 45, p[P.ArrowSpeed]), Angle = dir * 45 };

        public static Arrow Fall(int key, short owner, Vec from, Vec vel, bool bomb)
            => new Arrow { Key = key, Owner = owner, Start = from, Pos = from, Before = from, Vel = vel, Bomb = bomb, Loose = true, Angle = vel.Angle };

        /// <summary>One step. True = it has just got stuck.</summary>
        public bool Step(Level l, Params p)
        {
            Before = Pos;
            if (Stuck) { StuckFor++; return false; }
            Age++;
            int from = (int)p[P.AssistFrom];
            if (!Loose && Bend != 0 && Age > from && Age <= from + BendFrames) Vel = Vel.Turned(Bend / BendFrames);
            if (Loose) Vel.Y = Math.Max(-20, Vel.Y - 54 * Params.Tick);
            else if (Age > p[P.ArrowStraight]) { Vel.Y = Math.Max(-28, Vel.Y - p[P.ArrowGravity] * Params.Tick); Vel.X *= 0.9965f; }
            var way = Vel * Params.Tick; const int parts = 4;
            for (int i = 0; i < parts; i++)
            {
                var next = Pos + way * (1f / parts); int row = M.Floor(next.Y);
                bool thin = way.Y < 0 && Pos.Y >= row + 1 && next.Y < row + 1 && l.Tile(M.Floor(next.X), row) == 2;
                if (l.Solid(next) || thin) { Stuck = true; Angle = Vel.Angle; Pos = Level.Wrap(Pos); return true; }
                Pos = next;
            }
            Angle = Vel.Angle; Pos = Level.Wrap(Pos);
            return false;
        }

        /// <summary>The bend was reported after the arrow has already flown on: compute again from the start.</summary>
        public void Rebend(float bend, Level l, Params p)
        {
            int age = Age; Bend = bend; Pos = Start; Vel = Vec.At(Dir * 45, p[P.ArrowSpeed]); Age = 0; Stuck = false;
            while (Age < age && !Step(l, p)) { }
        }

        /// <summary>Did the tip pass through this body during the last step?</summary>
        public bool Touches(in Archer a, Params p, float wider = 0)
        {
            float hx = p[P.BodyWidth] / 2 + 0.15f + wider, hy = a.Height(p) / 2 + 0.1f + wider;
            var from = Level.Delta(a.Middle(p), Before); var way = Level.Delta(Before, Pos);
            float t0 = 0, t1 = 1;
            return Slab(from.X, way.X, hx, ref t0, ref t1) && Slab(from.Y, way.Y, hy, ref t0, ref t1);
        }

        static bool Slab(float x, float d, float h, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-6f) return Math.Abs(x) <= h;
            float a = (-h - x) / d, b = (h - x) / d; if (a > b) { float c = a; a = b; b = c; }
            t0 = Math.Max(t0, a); t1 = Math.Min(t1, b); return t0 <= t1;
        }
    }
}
