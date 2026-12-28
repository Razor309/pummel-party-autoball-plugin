using System;

namespace Sideswipe.Core
{
    /// <summary>Collision of a circle with the arena (the ball), and its surface for the cars. Origin = middle of the floor. Computed, not taken from Unity
    /// colliders, so every machine gets the same result.</summary>
    public static class Arena
    {
        public struct Contact { public bool Hit; public Vec Normal; }

        /// <param name="goalsOpen">true for the ball, false for cars (they cannot leave through a goal)</param>
        public static Contact Collide(Params p, ref Vec pos, ref Vec vel, float r, float bounce, bool goalsOpen)
        {
            var contact = new Contact();
            float hw = p[P.ArenaWidth] / 2f, h = p[P.ArenaHeight], corner = p[P.CornerRadius];
            float side = pos.X < 0 ? -1f : 1f, ax = Math.Abs(pos.X);

            if (goalsOpen)
            {
                float gb = p[P.GoalBottom], gt = p.GoalTop;
                if (ax > hw)
                {
                    // Inside the goal: only its floor and ceiling are left.
                    if (pos.Y < gb + r) { pos.Y = gb + r; Bounce(ref vel, new Vec(0, 1), bounce, ref contact); }
                    if (pos.Y > gt - r) { pos.Y = gt - r; Bounce(ref vel, new Vec(0, -1), bounce, ref contact); }
                    return contact;
                }
                if (ax > hw - r && pos.Y > gb && pos.Y < gt)
                {
                    // In front of the opening: only the two posts can be hit.
                    HitPoint(new Vec(side * hw, gb), ref pos, ref vel, r, bounce, ref contact);
                    HitPoint(new Vec(side * hw, gt), ref pos, ref vel, r, bounce, ref contact);
                    return contact;
                }
            }

            bool low = pos.Y < corner, high = pos.Y > h - corner;
            if (corner > r && ax > hw - corner && (low || high))
            {
                var centre = new Vec(side * (hw - corner), low ? corner : h - corner);
                Vec d = pos - centre;
                if (d.Length > corner - r)
                {
                    Vec outward = d.NormalizedOr(new Vec(side, 0));
                    pos = centre + outward * (corner - r);
                    Bounce(ref vel, outward * -1f, bounce, ref contact);
                }
                return contact;
            }

            if (ax > hw - r) { pos.X = side * (hw - r); Bounce(ref vel, new Vec(-side, 0), bounce, ref contact); }
            if (pos.Y > h - r) { pos.Y = h - r; Bounce(ref vel, new Vec(0, -1), bounce, ref contact); }
            if (pos.Y < r) { pos.Y = r; Bounce(ref vel, new Vec(0, 1), bounce, ref contact); }
            return contact;
        }

        /// <summary>Nearest surface as the cars see it (goals closed). Returns the distance, negative outside. The normal points inwards.</summary>
        public static float Surface(Params p, Vec pos, out Vec normal)
        {
            float hw = p[P.ArenaWidth] / 2f, h = p[P.ArenaHeight], corner = p[P.CornerRadius];
            float side = pos.X < 0 ? -1f : 1f, ax = Math.Abs(pos.X);
            bool low = pos.Y < corner, high = pos.Y > h - corner;
            if (ax > hw - corner && (low || high))
            {
                Vec d = pos - new Vec(side * (hw - corner), low ? corner : h - corner);
                normal = d.NormalizedOr(new Vec(side, 0)) * -1f;
                return corner - d.Length;
            }
            float wall = hw - ax, floor = pos.Y, roof = h - pos.Y;
            if (floor <= wall && floor <= roof) { normal = new Vec(0, 1); return floor; }
            if (roof <= wall) { normal = new Vec(0, -1); return roof; }
            normal = new Vec(-side, 0);
            return wall;
        }

        static void HitPoint(Vec point, ref Vec pos, ref Vec vel, float r, float bounce, ref Contact c)
        {
            Vec d = pos - point;
            if (d.Length >= r) return;
            Vec n = d.NormalizedOr(new Vec(point.X < 0 ? 1 : -1, 0));
            pos = point + n * r;
            Bounce(ref vel, n, bounce, ref c);
        }

        static void Bounce(ref Vec vel, Vec n, float bounce, ref Contact c)
        {
            float vn = Vec.Dot(vel, n);
            if (vn < 0) vel -= n * ((1f + bounce) * vn);
            c.Hit = true;
            c.Normal = n;
        }
    }
}
