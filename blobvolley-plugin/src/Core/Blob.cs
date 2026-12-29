namespace BlobVolley.Core
{
    /// <summary>Move is -1, 0 or 1: there is no slow walking.</summary>
    public struct BlobInput
    {
        public int Move;
        public bool Jump;
    }

    /// <summary>Pos is the middle of the sole: y = 0 on the ground.</summary>
    public struct BlobState
    {
        public Vec Pos, Vel;
        public int Team;
        public bool Grounded => Pos.Y <= 0f;
    }

    public static class BlobSim
    {
        /// <summary>Always this step, whatever the game speed is. Another step would change jump height and ball paths.</summary>
        public const float StepTime = 1f / 75f;

        /// <summary>For the ball a blob consists of two circles, given by their height above the sole and their radius.</summary>
        public const float Height = 1.78f, BellyY = 0.63f, BellyRadius = 0.66f, HeadY = 1.27f, HeadRadius = 0.5f;

        /// <summary>Runs and jumps. No acceleration, no braking. Holding the key makes the jump higher and longer.</summary>
        public static void Step(Params p, ref BlobState b, BlobInput input)
        {
            if (input.Jump && b.Grounded) b.Vel.Y = p[P.JumpSpeed];
            float gravity = p[P.BlobGravity] * (input.Jump ? p[P.HoldGravity] : 1f);

            b.Vel.X = input.Move * p[P.RunSpeed];
            b.Pos += b.Vel * StepTime;
            b.Pos.Y -= gravity * StepTime * StepTime / 2f;
            b.Vel.Y -= gravity * StepTime;

            if (b.Pos.Y < 0f) { b.Pos.Y = 0f; b.Vel.Y = 0f; }
        }

        /// <summary>Keeps the blob in its half. As in the original it may go half into the outer wall, but not into the net.</summary>
        public static void Keep(Field f, ref BlobState b)
        {
            const float net = Field.NetRadius + BellyRadius;
            b.Pos.X = b.Team == 0 ? M.Clamp(b.Pos.X, f.Left, -net) : M.Clamp(b.Pos.X, net, f.Right);
        }
    }
}
