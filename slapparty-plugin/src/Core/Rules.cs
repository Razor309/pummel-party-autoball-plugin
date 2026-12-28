using System;

namespace SlapParty.Core
{
    /// <summary>Values that are the same for every character. Times in frames (60 per second), lengths in game units.</summary>
    public static class Rules
    {
        public const float Tick = 1f / 60f;
        public const float KH = 1.8f;                 // height of a figure in game units
        public const float HalfWidth = 0.55f;         // of the body that can be hit

        public const float LaunchBrake = 30f * KH;    // fits all measured launches between 8 and 155 percent
        public const int ChargeMax = 72;
        public const float ChargeBonus = 0.2f;        // 10 becomes 12, as in the original

        public const float ShieldMax = 100f, ShieldDrain = ShieldMax / 240f, ShieldRegen = 15f / 60f;   // breaks after 4 s
        public const float ShieldPerDamage = 2.2f;    // geschätzt
        public const int ShieldDrop = 6, BreakAir = 90, DizzyFrames = 132;

        public const int GrabHit = 5, GrabHitTo = 7, GrabTotal = 32, GrabCooldown = 36;
        public const float GrabReach = 0.9f * KH;
        public static int HoldFrames(float percent) => 102 + (int)(0.5f * Math.Min(percent, 200f));     // 1.7 s at 0, 2.1 s at 50 percent

        public const int RollFrames = 30, RollSafeFrom = 3, RollSafeTo = 19;
        public const float RollDistance = 2.2f * KH;
        public const int SpotFrames = 18, SpotSafeFrom = 2, SpotSafeTo = 14;
        public const int AirDodgeFrames = 30, AirDodgeSafeFrom = 3, AirDodgeSafeTo = 22;
        public const float AirDodgeSpeed = 14f;
        public const int DownFrames = 28, DownSafe = 21;   // from the original's change list
        public const int TumbleStun = 32;             // launches from about 12 KH/s, geschätzt
        public const int SpawnSafe = 90;
        public const int Buffer = 6;                  // a button pressed slightly too early still counts

        public static float ChargeFactor(int charge) => 1f + ChargeBonus * Math.Min(charge, ChargeMax) / ChargeMax;
        public static int StunFrames(float launch) => launch < 0.1f ? 0 : (int)(10 + 1.9f * launch);     // launch in KH/s

        /// The harder it is hit, the longer both freeze: 0.1 s for light hits, up to 0.5 s.
        public static int Freeze(Hit h, float percent) => Math.Min(30, (int)(h.Freeze * (1f + percent / 200f)));

        /// The original shortens the pause after a block when the shield is below half.
        public static int ShieldStun(float damage, float shield)
        {
            float f = shield >= 50f ? 1f : 0.5f + shield / 100f;
            return Math.Max(2, (int)((3f + damage * 0.9f) * f));
        }

        /// <summary>Launch velocity in game units. facing is +1 or -1.</summary>
        public static Vec Launch(Hit h, float percentAfter, float chargeFactor, int facing, float weight, out float speed)
        {
            speed = (h.Base * chargeFactor + h.Gain * percentAfter) / weight;
            double a = h.Angle * Math.PI / 180;
            return new Vec((float)Math.Cos(a) * facing, (float)Math.Sin(a)) * (speed * KH);
        }
    }

    public struct Platform { public float X0, X1, Y; public Platform(float x0, float x1, float y) { X0 = x0; X1 = x1; Y = y; } }

    /// <summary>Main floor with solid sides, three platforms that can be passed from below, and the border of the game.</summary>
    public sealed class Stage
    {
        public float Half = 8f, Depth = 6f, DeathX = 19f, DeathTop = 15f, DeathBottom = -9f;
        public Platform[] Platforms = { new Platform(-7f, -3.2f, 2f), new Platform(3.2f, 7f, 2f), new Platform(-2f, 2f, 4.2f) };
        public static readonly Stage Default = new Stage();
        public bool Outside(Vec p) => Math.Abs(p.X) > DeathX || p.Y > DeathTop || p.Y < DeathBottom;
        public Vec Spawn(int index, int count) => new Vec(count < 2 ? 0 : -6f + 12f * index / (count - 1), 0);

        /// <summary>Height of the floor under a falling fighter that moved from y0 to y1, or null.</summary>
        public float? Floor(float x, float y0, float y1, bool drop)
        {
            float? best = null;
            if (Math.Abs(x) <= Half && y0 >= -0.001f && y1 <= 0) best = 0;
            if (!drop)
                foreach (var p in Platforms)
                    if (x >= p.X0 && x <= p.X1 && y0 >= p.Y - 0.001f && y1 <= p.Y && (best == null || p.Y > best)) best = p.Y;
            return best;
        }

        public bool OnPlatform(Vec p) => p.Y > 0.5f && Floor(p.X, p.Y, p.Y, false) != null;
    }
}
