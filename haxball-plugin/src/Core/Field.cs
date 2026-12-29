using System;

namespace Scheibenkick.Core
{
    public enum FieldKind : byte { Small, Classic, Big }

    /// <summary>Measures of one pitch. The lines stop only the ball: discs may run on for a bit.</summary>
    public sealed class Field
    {
        public const float NetDepth = 30, NetCorner = 20;
        public readonly FieldKind Kind;
        public readonly float HalfLength, HalfWidth, GoalHalf, Circle, Spawn;
        /// <summary>Outer limit for the discs.</summary>
        public readonly float OuterX, OuterY;

        public Field(Params p, FieldKind kind)
        {
            Kind = kind;
            switch (kind)
            {
                case FieldKind.Small: HalfLength = 320; HalfWidth = 130; Circle = 70; GoalHalf = p[P.GoalSmall] / 2; Spawn = p[P.SpawnSmall]; break;
                case FieldKind.Big: HalfLength = 550; HalfWidth = 240; Circle = 80; GoalHalf = p[P.GoalBig] / 2; Spawn = p[P.SpawnBig]; break;
                default: HalfLength = 370; HalfWidth = 170; Circle = 75; GoalHalf = p[P.GoalClassic] / 2; Spawn = p[P.SpawnClassic]; break;
            }
            OuterX = HalfLength + 50; OuterY = HalfWidth + 30;
        }

        public static FieldKind For(Params p, int players) => (FieldKind)(int)Math.Round(p[players <= 6 ? P.FieldFew : P.FieldMany]);

        /// <summary>Team 0 plays from left to right. Mates stand above and below each other, 55 apart: middle, up, down, further up ...</summary>
        public Vec SpawnOf(int team, int index)
        {
            int row = (index + 1) / 2;
            return new Vec(team == 0 ? -Spawn : Spawn, index % 2 == 1 ? row * 55 : -row * 55);
        }

        public Vec Post(int i) => new Vec((i & 1) == 0 ? -HalfLength : HalfLength, (i & 2) == 0 ? -GoalHalf : GoalHalf);

        /// <summary>-1 = the ball is in the left goal, 1 = in the right one. The middle of the ball counts.</summary>
        public int GoalSide(Vec ball) => Math.Abs(ball.X) <= HalfLength ? 0 : ball.X < 0 ? -1 : 1;
    }
}
