using System;

namespace Dodgeball.Core
{
    /// <summary>The camera behind the figure. The middle of the picture lies just above the head and is where the player aims.</summary>
    public static class Shoulder
    {
        const float Margin = 0.3f;          // between camera and wall

        /// <summary>Angles in degrees as the game uses them: yaw 0 looks along Z, 90 along X; a positive pitch looks down.</summary>
        public static Vec3 Aim(float yaw, float pitch)
        {
            double y = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
            return new Vec3((float)(Math.Sin(y) * Math.Cos(p)), (float)-Math.Sin(p), (float)(Math.Cos(y) * Math.Cos(p)));
        }

        /// <summary>Behind the figure, nearer if a wall or the floor is in the way. Computed, so it needs no colliders.</summary>
        public static Vec3 Place(Vec3 feet, Vec3 aim, Arena arena, Tuning t)
        {
            var middle = new Vec3(feet.X, Math.Min(feet.Y + t.CameraHeight, arena.Height - Margin), feet.Z);     // figures fall in from above the ceiling
            return middle - aim * arena.Free(middle, aim * -1, t.CameraDistance, Margin);
        }
    }
}
