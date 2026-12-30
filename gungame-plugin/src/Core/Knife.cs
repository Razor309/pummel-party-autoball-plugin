using System;

namespace GunGame.Core
{
    /// <summary>The knife from the back pocket of one player: when he may stab, how long the gun is locked, how long the blade shows.</summary>
    public sealed class Knife
    {
        float _last = float.MinValue;

        public bool MayStab(int level, float now, Tuning t) => level < Ladder.Top && !Locked(now, t);
        public void Stab(float now) => _last = now;
        public bool Locked(float now, Tuning t) => now - _last < t.StabPause;
        public void Reset() => _last = float.MinValue;
    }

    /// <summary>Bots stab too, but not every time they could.</summary>
    public sealed class BotKnife
    {
        readonly Random _rnd;
        float _next = float.MinValue;
        public BotKnife(int seed) { _rnd = new Random(seed); }

        /// distance to the nearest enemy, ahead: cosine of the angle between his look and that enemy
        public bool Wants(float distance, float ahead, float now, Tuning t)
        {
            if (distance > t.BotStabReach || ahead < 0.7f || now < _next) return false;
            _next = now + t.BotStabEvery;
            return _rnd.NextDouble() < t.BotStabChance;
        }
    }
}
