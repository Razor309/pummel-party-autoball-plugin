using System;

namespace Dodgeball.Core
{
    /// <summary>Red edge of the picture of a hunted player: lights up when the rocket chooses him and stays until he has hit it back.
    /// It does not get stronger as the rocket comes nearer: judging the right moment is the game.</summary>
    public sealed class Edge
    {
        const float Stays = 0.5f, FlashSeconds = 0.35f, FadeSeconds = 0.15f;
        float _now;

        public void Flash() => _now = 1 + 1e-3f;

        /// Strength 0 to 1.
        public float Step(bool hunted, float seconds)
        {
            if (!hunted) _now = Math.Max(0, Math.Min(1, _now) - seconds / FadeSeconds);
            else if (_now <= Stays) _now = Stays;
            else _now = Math.Max(Stays, _now - seconds * (1 - Stays) / FlashSeconds);
            return Math.Min(1, _now);
        }
    }

    /// <summary>Points at a rocket outside the picture. Lengths in half heights of the picture, 0,0 is its middle; angle in degrees, 0 = right, 90 = up.</summary>
    public struct Arrow
    {
        const float Side = 0.16f, Top = 0.14f, Bottom = 0.34f;     // distance from the edges, at the bottom there is the line with the speed

        public bool Shown;
        public float X, Y, Angle;

        /// <summary>rocket: seen from the camera, X right, Y up, Z ahead. tan: half the height of the picture at distance 1. floor: lowest visible Y.</summary>
        public static Arrow To(Vec3 rocket, float tan, float aspect, float floor)
        {
            if (InPicture(rocket, tan, aspect, floor, out _, out _)) return default;

            // Behind the camera counts as below, the more the farther behind. So the arrow wanders along the edge without a jump.
            var way = rocket.NormalizedOr(new Vec3(0, 0, -1));
            float x = way.X, y = way.Y - 1.4f * Math.Max(0, -way.Z);
            if (Math.Abs(x) + Math.Abs(y) < 1e-4f) y = -1;
            float toSide = (aspect - Side) / Math.Max(Math.Abs(x), 1e-6f), toEnd = (y > 0 ? 1 - Top : -floor - Bottom) / Math.Max(Math.Abs(y), 1e-6f);
            float far = Math.Min(toSide, toEnd);
            return new Arrow { Shown = true, X = x * far, Y = y * far, Angle = (float)(Math.Atan2(y, x) * 180 / Math.PI) };
        }

        /// <summary>Where a point seen from the camera appears, if it does.</summary>
        public static bool InPicture(Vec3 p, float tan, float aspect, float floor, out float x, out float y)
        {
            x = y = 0;
            if (p.Z <= 0) return false;
            x = p.X / (p.Z * tan); y = p.Y / (p.Z * tan);
            return Math.Abs(x) < aspect && y < 1 && y > floor;
        }

        const float Bar = 0.1f;                                     // the game's bar with the points covers this part of the whole screen, at the bottom

        /// <summary>Lowest point of a picture that is not behind the game's bar, -1 to 1. All in pixels: lower edge and height of what the game takes
        /// for the whole screen (in the mod editor only a part of the window), then the same of this player's picture. With several players the game mostly ends the pictures above its bar, then nothing is hidden.</summary>
        public static float Floor(float screenBottom, float screenHeight, float bottom, float height) => 2 * Math.Max(0, Math.Min(1, (screenBottom + Bar * screenHeight - bottom) / Math.Max(1, height))) - 1;

        /// <summary>The nearer the rocket, the larger.</summary>
        public static float Size(float distance) => 0.2f - 0.12f * Math.Max(0, Math.Min(1, (distance - 3) / 27));
    }
}
