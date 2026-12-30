using System;

namespace Vollschwung.Core
{
    /// <summary>All values that can be changed. Only those of the host count, he sends them to everyone. Lengths in units of the original (a figure is
    /// 126 high), times in frames (60 per second), speeds in units per frame. One point of ball speed is one unit per frame.</summary>
    public sealed class Tuning
    {
        // Ball
        public float StartSpeed = 8, SpeedPerHit = 1, PartialCharge = 3, ChainFactor = 0.75f, MaxSpeed = 1000000;
        public float StopPerSpeed = 0.65f, StopMax = 118, ShortStop = 0.5f, StopMin = 5, StopMinOnline = 8;
        public float WallPause = 4, Warning = 18;                 // nobody is thrown out sooner than this after a hit: matters only for slow balls, whose stop is shorter
        public float BuntUp = 9.6f, BuntGravity = 0.3f, BuntLoss = 3, BuntStop = 8, DropGravity = 0.3f, BuntFallMax = 15;
        // Figure
        public float Run = 9, RunGrip = 1.8f, AirGrip = 0.9f, Jump = 19.5f, SecondJump = 17, Gravity = 0.75f, FallMax = 20, FastFall = 24.5f;
        public float SwingActive = 20, AfterHit = 14, AfterMiss = 11, BuntActive = 17, BuntAfterHit = 8, BuntAfterMiss = 8, FullCharge = 24;
        public float ClashFrames = 3, ClashWait = 26, ClashPush = 9;                         // hits this close together count as one at the same time
        // Round
        public float RushFrom = 2400, RushSpeed = 30, RushStep = 300, RushMore = 10;         // from here on no ball is slower than this, and it keeps rising
        public float NewBallAfter = 120, SecondBallFrom = 5;                                 // living players, 0 = never a second ball

        public Tuning Copy() => (Tuning)MemberwiseClone();
    }

    /// <summary>What does not change: sizes from the original, everything the picture relies on.</summary>
    public static class Rules
    {
        public const int Rate = 60;
        public const float Tick = 1f / Rate;
        public const float U = 1.8f / 126f;             // game units per unit of the original
        public const float Height = 126, HalfWidth = 30, BallRadius = 10;
        public const int Buffer = 6;

        public static int StopFrames(Tuning t, float speed, bool shorter, bool online)
        {
            float f = Math.Min(t.StopMax, t.StopPerSpeed * speed) * (shorter ? t.ShortStop : 1);
            return (int)Math.Round(Math.Max(online ? t.StopMinOnline : t.StopMin, f));
        }

        public static float SlowestBall(Tuning t, int sinceStart)
            => sinceStart < t.RushFrom ? t.StartSpeed : t.RushSpeed + t.RushMore * (float)Math.Floor((sinceStart - t.RushFrom) / Math.Max(1, t.RushStep));
    }

    /// <summary>A flat box, floor at 0, middle at 0.</summary>
    public sealed class Arena
    {
        public readonly float Width, Height;
        public Arena(float width, float height) { Width = width; Height = height; }
        public static Arena For(int players) => players <= 4 ? new Arena(1240, 510) : players <= 6 ? new Arena(1492, 580) : new Arena(1600, 650);
        public float Half => Width / 2;
        public Vec Spawn(int i, int of) => new Vec(of < 2 ? 0 : -Half * 0.8f + Width * 0.8f * i / (of - 1), 0);
        /// The middle belongs to nobody, so the first ball is a race. Two balls start left and right of it.
        public Vec BallStart(int ball, bool two) => new Vec(!two ? 0 : (ball == 0 ? -1 : 1) * Width * 0.18f, Height * 0.62f);
    }
}
