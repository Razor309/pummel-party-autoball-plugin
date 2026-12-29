using System;

namespace Dodgeball.Core
{
    /// <summary>Eight-sided hall with floor and ceiling, its centre on the floor at 0/0/0. The generator of the mod has to use the same size.</summary>
    public sealed class Arena
    {
        /// 42 wide: players stand up to 36 apart, below 33 a straight duel at top speed cannot be survived because of the 0.75 s pause.
        public float HalfWidth = 21, Height = 12;

        const int Planes = 10;
        const float Diagonal = 0.70710678f;

        /// Outward normal of a plane and its distance from the origin.
        void Plane(int i, out Vec3 n, out float d)
        {
            d = HalfWidth;
            switch (i)
            {
                case 0: n = new Vec3(0, -1, 0); d = 0; break;
                case 1: n = new Vec3(0, 1, 0); d = Height; break;
                case 2: n = new Vec3(1, 0, 0); break;
                case 3: n = new Vec3(-1, 0, 0); break;
                case 4: n = new Vec3(0, 0, 1); break;
                case 5: n = new Vec3(0, 0, -1); break;
                default: n = new Vec3((i & 1) == 0 ? Diagonal : -Diagonal, 0, i < 8 ? Diagonal : -Diagonal); break;
            }
        }

        public bool Inside(Vec3 p, float slack = 0)
        {
            for (int i = 0; i < Planes; i++) { Plane(i, out var n, out float d); if (Vec3.Dot(n, p) > d + slack) return false; }
            return true;
        }

        /// <summary>How far one can go from here in this direction (length 1) and still keep this distance from all walls. At most "max".</summary>
        public float Free(Vec3 pos, Vec3 dir, float max, float margin)
        {
            for (int i = 0; i < Planes; i++)
            {
                Plane(i, out var n, out float d);
                float towards = Vec3.Dot(n, dir);
                if (towards > 1e-6f) max = Math.Min(max, Math.Max(0, (d - margin - Vec3.Dot(n, pos)) / towards));
            }
            return max;
        }

        /// <summary>
        /// Moves a point along its direction, at most as far as the next wall. There it is reflected and "left" keeps what remains of the way.
        /// True if it touched a wall.
        /// </summary>
        public bool Move(ref Vec3 pos, ref Vec3 dir, ref float left)
        {
            float length = dir.Length;
            if (length < 1e-6f || left <= 0) { left = 0; return false; }
            var way = dir * (1 / length);
            float free = left; var wall = new Vec3(); bool touched = false;
            for (int i = 0; i < Planes; i++)
            {
                Plane(i, out var n, out float d);
                float towards = Vec3.Dot(n, way);
                if (towards <= 0) continue;
                float reach = Math.Max(0, (d - Vec3.Dot(n, pos)) / towards);       // a hair outside through rounding: turns back at once
                if (reach < free) { free = reach; wall = n; touched = true; }
            }
            pos += way * free;
            left -= free;
            if (touched) dir -= wall * (2 * Vec3.Dot(wall, dir));
            return touched;
        }
    }
}
