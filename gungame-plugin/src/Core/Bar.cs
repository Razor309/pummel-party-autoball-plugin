using System;

namespace GunGame.Core
{
    /// <summary>The game's bar with the points covers the lowest part of the whole picture, the heads of the players stand out above it. In a split screen only the lower players lose something.</summary>
    public static class Bar
    {
        const float Share = 0.19f;              // up to the top of the heads. Measured in a round with a human, there they are larger than with bots only

        /// <summary>Lowest visible point in one part of the screen, counted from its middle in heights of this part: -0.5 = nothing covered.
        /// all: the whole picture of the game, mine: this part of it, both in pixels of the window. In the mod editor the picture does not start at the edge of the window.</summary>
        public static float Floor(float allBottom, float allHeight, float mineBottom, float mineHeight) =>
            mineHeight <= 0 ? -0.5f : Math.Max(0, Math.Min(1, (allBottom + allHeight * Share - mineBottom) / mineHeight)) - 0.5f;
    }

    /// <summary>Which health bars one camera shows. The own one would cover the crosshair, one right in front of the camera a large part of the picture.</summary>
    public static class HealthBars
    {
        public const float Nearest = 3f;        // metres from the camera
        public static bool Shown(bool own, float distance) => !own && distance >= Nearest;
    }
}
