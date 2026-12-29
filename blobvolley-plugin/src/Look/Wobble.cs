using System;
using BlobVolley.Core;

namespace BlobVolley.Look
{
    /// <summary>How far a blob is squashed right now, 0 to 1. Works from what can be seen, so also for blobs of other machines.</summary>
    public struct Wobble
    {
        const float There = 0.12f;          // seconds to the full bulge, the way back takes as long
        const float HardLanding = 5.25f;    // units per second

        public float Amount;
        int _way;
        bool _seen, _grounded;
        float _speedY;

        public void Update(Vec vel, bool grounded, float dt)
        {
            bool jumped = _seen && _grounded && !grounded, landed = _seen && !_grounded && grounded && _speedY < -HardLanding;
            if (_way == 0 && (jumped || landed || grounded && Math.Abs(vel.X) > 0.5f)) _way = 1;
            _seen = true; _grounded = grounded; _speedY = vel.Y;

            Amount += _way * dt / There;
            if (Amount >= 1) { Amount = 1; _way = -1; }
            else if (Amount <= 0) { Amount = 0; _way = 0; }
        }
    }

    /// <summary>The drawn outline of a blob. y is the height above the sole.</summary>
    public static class BlobShape
    {
        /// <summary>Half width at rest: the two circles the ball bounces off, softly joined and with a flat sole.</summary>
        public static float HalfWidth(float y)
        {
            float belly = 0, head = 0, d = y - BlobSim.BellyY, h = y - BlobSim.HeadY;
            if (y > 0 && d <= 0) belly = BlobSim.BellyRadius * (float)Math.Pow(1 - Math.Pow(-d / BlobSim.BellyY, 2.15), 1 / 2.15);
            else if (d > 0 && d < BlobSim.BellyRadius) belly = (float)Math.Sqrt(BlobSim.BellyRadius * BlobSim.BellyRadius - d * d);
            if (Math.Abs(h) < BlobSim.HeadRadius) head = (float)Math.Sqrt(BlobSim.HeadRadius * BlobSim.HeadRadius - h * h);
            if (belly <= 0 || head <= 0) return Math.Max(belly, head);
            const float soft = 0.26f;                       // fills the waist, the original is a smooth pear
            float mix = Math.Max(soft - Math.Abs(belly - head), 0) / soft;
            return Math.Max(belly, head) + mix * mix * soft / 4;
        }

        /// <summary>Where a point of the resting blob is while it bulges: a fifth lower, the belly 15 % wider, the head as wide as before.</summary>
        public static Vec Bulged(Vec at, float amount)
        {
            float t = M.Clamp((1.3f - at.Y) / 0.7f, 0, 1), belly = t * t * (3 - 2 * t);
            return new Vec(at.X * (1 + 0.15f * amount * belly), at.Y * (1 - 0.2f * amount));
        }
    }
}
