using System;

namespace GunGame.Core
{
    /// <summary>How the points of the game (one per kill) become weapons. The first weapons of the ladder need two kills each, the rest one.
    /// How many need two comes from the mod: points to win = 7 weapons + those with a second kill. So mod and plugin cannot disagree.</summary>
    public sealed class Rungs
    {
        public const int Top = Ladder.Top;
        public readonly int Doubled;

        public Rungs(int doubled) { Doubled = Math.Max(0, Math.Min(Top - 1, doubled)); }       // never the golden knife: a hit with it wins

        public static bool Fits(int pointsToWin) => pointsToWin >= Top && pointsToWin < 2 * Top;
        public static Rungs ForMod(int pointsToWin) => new Rungs(pointsToWin - Top);

        public int ToWin => Top + Doubled;
        /// Kills this weapon needs.
        public int Need(int level) => level <= Doubled ? 2 : 1;
        /// Points at which this weapon begins.
        public int Start(int level) => level - 1 + Math.Min(level - 1, Doubled);
        public int LevelOf(int points)
        {
            int level = 1;
            while (level < Top && points >= Start(level + 1)) level++;
            return level;
        }
        /// Kills still missing with the weapon in hand.
        public int Left(int points) { int level = LevelOf(points); return Math.Max(1, Start(level) + Need(level) - points); }
    }
}
