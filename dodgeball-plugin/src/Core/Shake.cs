using System;

namespace Dodgeball.Core
{
    /// <summary>Short shaking of a camera after an explosion. Turns the picture only, aiming does not notice it.</summary>
    public sealed class Shake
    {
        const float Seconds = 0.4f, Degrees = 2, Far = 12;
        float _strength, _age = Seconds;

        /// Full strength next to the explosion, nothing from 12 u on.
        public static float At(float distance) => Math.Max(0, 1 - distance / Far);

        public void Hit(float strength)
        {
            if (strength <= Left) return;
            _strength = Math.Min(1, strength); _age = 0;
        }

        float Left => _age >= Seconds ? 0 : _strength * (1 - _age / Seconds) * (1 - _age / Seconds);

        /// Angles of the picture in degrees: up, sideways, tilted.
        public Vec3 Step(float seconds)
        {
            _age += seconds;
            float a = Left * Degrees, t = _age * 2 * (float)Math.PI;
            return a <= 0 ? new Vec3() : new Vec3(a * (float)Math.Cos(t * 11), a * 0.7f * (float)Math.Sin(t * 13 + 1), a * 0.8f * (float)Math.Sin(t * 9 + 2));
        }
    }
}
