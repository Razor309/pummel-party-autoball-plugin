using System;

namespace Dodgeball.Core
{
    /// <summary>
    /// All numbers of the game in our units (figure 1.75 high) and seconds. The original counts in Hammer units with a figure of 82,
    /// so 1 HU = 0.02134. Sources of the values: "Konzept TF2 Dodgeball", chapters 2 and 7.
    /// </summary>
    public sealed class Tuning
    {
        public const int Rate = 60;                         // steps per second
        public const float Tick = 1f / Rate;
        public const float HU = 1.75f / 82f;

        public float StartSpeed = 950 * HU;
        public float SpeedPerDeflection = 250 * HU;
        public float MaxSpeed = 3500 * HU;
        public float Turn = 0.28f, TurnPerDeflection = 0.022f;   // share of the direction that is replaced within 0.1 s

        public float DeflectRadius = 128 * HU;              // sphere, its centre this far in front of the eye
        public float Cooldown = 0.75f;
        public float SteerTime = 0.074f;                    // after the deflection the rocket flies on, only then the view direction counts
        public float SteerTimePad = 0.15f;                  // the same for a controller
        public float BounceBlind = 0.074f;

        public float StallAfter = 5f;                       // nobody deflected for this long: the rocket gets faster and faster
        public float StallPerSecond = 1000 * HU;            // original: 100 HU/s every 0.1 s

        public float Announce = 1;                          // a new rocket waits this long and shows whom it will hunt
        public int SecondRocketFrom = 5;                    // living players
        public float SecondRocketDelay = 1.5f;              // so that the two do not arrive together
        public float HurryAfter = 60;                       // from then on new rockets start faster ...
        public int HurryDeflections = 5;                    // ... as if they had already been deflected this often
        public float RoundEnd = 90;                         // whoever is still alive shares the place
        public float StartHeight = 3;
        public float WalkSpeed = 300 * HU, WalkLimit = 18;  // distance from the centre, 3 in front of the wall because of the camera

        public float BackSpeed = 270 * HU;
        public float CameraDistance = 7, CameraHeight = 2;  // behind the figure, and the point above its feet that is in the middle of the picture
        public float CameraView = 73.7f;                    // vertical angle, the widest the original allows

        public float EyeHeight = 68 * HU;
        public float BodyRadius = 24.5f * HU, BodyHeight = 1.75f;

        public float SpeedAt(int deflections) => Math.Min(MaxSpeed, StartSpeed + SpeedPerDeflection * deflections);
        public float TurnAt(int deflections) => Turn + TurnPerDeflection * deflections;

        /// <summary>Whole steps, rounded up: 0.074 s are 5 steps, just as many as pictures counted in the video.</summary>
        public static int Steps(float seconds) => (int)Math.Ceiling(seconds * Rate - 0.001f);
    }
}
