using System.Collections.Generic;

namespace SlapParty.Core
{
    /// <summary>Order is part of the wire format: only append.</summary>
    public enum MoveId : byte
    {
        None, Jab1, Jab2, Jab3, SideLight, UpLight, DownLight, NAir, FAir, BAir, UAir, DAir,
        SideStrong, UpStrong, DownStrong, AirStrong, Teleport, Stomp,
        Pummel, ThrowForward, ThrowBack, ThrowUp, ThrowDown, Count
    }

    /// <summary>One hit window of a move. Frames at 60 per second, sizes in body heights (KH) from the middle of the feet,
    /// x counts in the direction the fighter looks. Speeds in KH per second.</summary>
    public sealed class Hit
    {
        public int From, To, Freeze;
        public float X0, Y0, X1, Y1, Damage, Angle, Base, Gain;
    }

    public sealed class Move
    {
        public int Total, LandLag = 8, ChargeAt = -1;
        public Hit[] Hits = new Hit[0];
        public bool CanCharge => ChargeAt >= 0;
    }

    /// <summary>Everything that makes one character different from another. A second character is a second table.</summary>
    public sealed class Character
    {
        public string Name;
        public float Weight = 1f, RunSpeed, AirSpeed, JumpSpeed, DoubleJumpSpeed, Gravity, MaxFall, FastFall, TeleportDistance;
        public readonly Move[] Moves = new Move[(int)MoveId.Count];
        public Move this[MoveId id] => Moves[(int)id];

        /// <summary>Measured frame by frame in videos of the original, see the concept. "geschätzt" marks what could not be measured.</summary>
        public static readonly Character IttleDew = MakeIttle();
        public static readonly IReadOnlyList<Character> All = new[] { IttleDew };

        static Character MakeIttle()
        {
            // single jump 1.6 KH, with double jump 3 KH, gravity 15 KH/s²
            var c = new Character
            {
                Name = "Ittle Dew", RunSpeed = 5f, AirSpeed = 4.2f, JumpSpeed = 6.93f, DoubleJumpSpeed = 6.6f, Gravity = 15f,
                MaxFall = 8f, FastFall = 11f, TeleportDistance = 3.5f
            };
            void Set(MoveId id, int total, params Hit[] hits) => c.Moves[(int)id] = new Move { Total = total, Hits = hits };
            // from-to frame, box, damage, angle, launch speed at 0 %, extra per percent, freeze
            Hit H(int from, int to, float x0, float y0, float x1, float y1, float dmg, float angle, float b, float gain, int freeze)
                => new Hit { From = from, To = to, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Damage = dmg, Angle = angle, Base = b, Gain = gain, Freeze = freeze };

            Set(MoveId.Jab1, 20, H(4, 6, 0, .3f, 1f, .9f, 2, 60, 2, 0, 6));
            Set(MoveId.Jab2, 28, H(4, 6, 0, .3f, 1f, .9f, 2, 60, 2, 0, 6));
            Set(MoveId.Jab3, 27, H(5, 7, 0, .2f, 1f, 1f, 4, 40, 9.5f, .09f, 7));
            Set(MoveId.SideLight, 27, H(6, 9, 0, .2f, 1f, .9f, 8, 40, 9.5f, .09f, 7));
            Set(MoveId.UpLight, 22, H(4, 8, -.4f, .4f, 1f, 1.4f, 8, 82, 9.5f, .09f, 7));
            Set(MoveId.DownLight, 30, H(4, 7, 0, 0, .9f, .4f, 7, 78, 11f, 0f, 7));          // fixed distance, a combo starter
            Set(MoveId.NAir, 30, H(4, 12, -.5f, .1f, .7f, .9f, 8, 45, 9.5f, .09f, 7));
            Set(MoveId.FAir, 38, H(4, 6, 0, .2f, .9f, 1f, 3, 60, 2.5f, 0, 5), H(13, 15, 0, .2f, .9f, 1f, 3, 60, 2.5f, 0, 5), H(22, 24, 0, .2f, .9f, 1f, 3, 42, 9f, .09f, 6));
            Set(MoveId.BAir, 32, H(6, 9, -1f, .2f, 0, 1f, 10, 138, 10f, .1f, 8));
            Set(MoveId.UAir, 34, H(6, 8, -.5f, .6f, .6f, 1.5f, 2, 88, 4f, 0, 5), H(18, 21, -.5f, .6f, .6f, 1.6f, 4, 85, 9.5f, .1f, 7));
            Set(MoveId.DAir, 36, H(6, 12, -.3f, -.7f, .6f, .5f, 8, 280, 8f, .08f, 9));
            Set(MoveId.SideStrong, 33, H(13, 16, 0, .2f, 1.3f, 1f, 10, 38, 16f, .09f, 14));
            Set(MoveId.UpStrong, 36, H(12, 16, -.5f, .2f, .6f, 1.6f, 13, 86, 16f, .09f, 14));
            Set(MoveId.DownStrong, 54, H(30, 35, -1f, 0, 1f, 1f, 13, 50, 15f, .09f, 18));
            Set(MoveId.AirStrong, 44, H(12, 17, -.3f, -.8f, .9f, .8f, 12, 285, 13f, .09f, 14));
            foreach (var id in new[] { MoveId.SideStrong, MoveId.UpStrong, MoveId.DownStrong, MoveId.AirStrong }) c[id].ChargeAt = 6;
            c[MoveId.DownStrong].ChargeAt = 12;
            c[MoveId.AirStrong].LandLag = 18;
            Set(MoveId.Teleport, 44);                                                      // appears after 0.5 s
            Set(MoveId.Stomp, 300, H(16, 299, -.4f, -.2f, .4f, .8f, 10, 60, 11f, .08f, 12));  // ends on the ground
            c[MoveId.Stomp].LandLag = 16;
            Set(MoveId.Pummel, 24, H(4, 4, 0, 0, 1f, 1f, 2, 0, 0, 0, 5));
            Set(MoveId.ThrowForward, 20, H(8, 8, 0, 0, 1f, 1f, 7, 40, 11f, .07f, 5));
            Set(MoveId.ThrowBack, 20, H(8, 8, 0, 0, 1f, 1f, 7, 115, 11f, .07f, 5));
            Set(MoveId.ThrowUp, 20, H(6, 6, 0, 0, 1f, 1f, 8, 88, 12f, .06f, 5));
            Set(MoveId.ThrowDown, 28, H(16, 16, 0, 0, 1f, 1f, 10, 70, 9f, .06f, 8));
            return c;
        }
    }
}
