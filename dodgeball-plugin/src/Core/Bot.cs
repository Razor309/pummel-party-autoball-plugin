using System;
using System.Linq;

namespace Dodgeball.Core
{
    public enum Skill : byte { Easy, Medium, Hard }

    /// <summary>What a bot does in this step. Aim is a direction of length 1, Walk lies flat and is 1 long at full speed.</summary>
    public struct BotInput { public Vec3 Aim, Walk; public bool Press; }

    /// <summary>
    /// Plays by the same rules as a human: he presses with a scatter, turns only so fast and sometimes falls for a swing. One per bot and round, on the host.
    /// Call Think once per step, set the slot's Aim to the result and pass Press to World.Step.
    /// </summary>
    public sealed class Bot
    {
        readonly float _scatter;      // steps the press is off by, standard deviation
        readonly float _turn;         // radians per step
        readonly float _gullible;     // how often he presses in the rhythm of a straight rocket, whatever it really does
        readonly float _curves;       // how often he does not return it straight
        readonly int _care;           // how many places he compares before he walks somewhere
        readonly Random _random;

        struct Plan { public bool Known, Fooled; public ushort Leg; public float Off; public int Rhythm, Seen; }
        readonly Plan[] _plans = new Plan[World.MaxBalls];
        Vec3 _throw, _goal;
        int _stay;

        public Bot(Skill skill, int seed)
        {
            _random = new Random(seed);
            switch (skill)
            {
                case Skill.Easy: _scatter = 0.090f; _turn = 540; _gullible = 0.35f; _curves = 0; _care = 1; break;
                case Skill.Medium: _scatter = 0.060f; _turn = 720; _gullible = 0.15f; _curves = 0.35f; _care = 4; break;
                default: _scatter = 0.035f; _turn = 1200; _gullible = 0.03f; _curves = 0.6f; _care = 20; break;
            }
            _scatter *= Tuning.Rate;
            _turn *= (float)Math.PI / 180 / Tuning.Rate;
        }

        public BotInput Think(Slot me, World w)
        {
            var eye = me.Feet + new Vec3(0, w.T.EyeHeight, 0);
            var look = new Vec3(-me.Feet.X, 0, -me.Feet.Z);                  // nothing to do: look to the middle
            float nearest = float.MaxValue; bool press = false, steering = false;

            for (int i = 0; i < World.MaxBalls; i++)
            {
                var b = w.Balls[i];
                if (!b.Active) continue;
                var way = b.Shown - eye;
                if (b.Live && b.R.Target < 0 && b.R.By == me.Id) { look = _throw; steering = true; continue; }
                bool hunted = b.Live && b.R.Target == me.Id;
                float far = way.Length + (hunted ? 0 : 1000);                 // rather watch the one that comes for me
                if (!steering && far < nearest) { nearest = far; look = way; }
                if (hunted && me.Blaster.Wait == 0 && Now(i, b, me, w)) press = true;
            }
            if (press) _throw = Throw(me, eye, w);
            return new BotInput { Aim = TurnTo(me.Aim, look), Walk = Walk(me, w), Press = press };
        }

        bool Now(int i, Ball b, Slot me, World w)
        {
            var t = w.T;
            float perStep = b.R.Speed * Tuning.Tick, far = (b.R.Pos - me.Feet - new Vec3(0, t.EyeHeight, 0)).Length - t.BodyRadius;
            int straight = b.R.Hold + (int)(far / perStep);
            var p = _plans[i];
            if (!p.Known || p.Leg != b.Leg)
                p = new Plan { Known = true, Leg = b.Leg, Off = Gauss() * _scatter, Fooled = _random.NextDouble() < _gullible, Rhythm = straight };
            p.Seen++;
            _plans[i] = p;

            float at = (2 * t.DeflectRadius - t.BodyRadius) / perStep / 2 + p.Off;         // the middle of the window
            if (p.Fooled && p.Rhythm - p.Seen <= at && far < 3.5f * t.DeflectRadius) return true;
            return straight <= at && Flight.Predict(b.R, me.Feet, w.Arena, t, 60) <= at;    // the rocket is never faster than straight
        }

        /// To another player, straight or with a swing: sideways, up or against the floor.
        Vec3 Throw(Slot me, Vec3 eye, World w)
        {
            var others = w.Slots.Where(s => s != me && s.Alive).ToList();
            if (others.Count == 0) return me.Aim;
            Vec3 To(Slot s) => (s.Feet + new Vec3(0, w.T.EyeHeight, 0) - eye).NormalizedOr(me.Aim);
            // Who cannot swing simply gives it back to whoever is in front of him, he would not get round to anybody else in time.
            var to = To(_curves > 0 ? others[_random.Next(others.Count)] : others.OrderByDescending(s => Vec3.Dot(To(s), me.Aim)).First());
            if (_random.NextDouble() >= _curves) return to;

            double kind = _random.NextDouble();
            if (kind < 0.6)
            {
                double a = (45 + 85 * _random.NextDouble()) * Math.PI / 180 * (_random.Next(2) * 2 - 1);
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                return new Vec3(to.X * c - to.Z * s, to.Y, to.X * s + to.Z * c);
            }
            double up = (kind < 0.85 ? 40 + 35 * _random.NextDouble() : -38 - 15 * _random.NextDouble()) * Math.PI / 180;
            return new Vec3(to.X * (float)Math.Cos(up), (float)Math.Sin(up), to.Z * (float)Math.Cos(up));
        }

        Vec3 TurnTo(Vec3 from, Vec3 goal)
        {
            from = from.NormalizedOr(new Vec3(1, 0, 0)); goal = goal.NormalizedOr(from);
            float dot = Math.Max(-1, Math.Min(1, Vec3.Dot(from, goal)));
            if (Math.Acos(dot) <= _turn) return goal;
            var side = (goal - from * dot).NormalizedOr(new Vec3(from.Z, 0, -from.X).NormalizedOr(new Vec3(1, 0, 0)));      // exactly behind: turn round sideways
            return (from * (float)Math.Cos(_turn) + side * (float)Math.Sin(_turn)).NormalizedOr(goal);
        }

        /// From time to time to a new place, better bots stay as far away from the others as they can: a longer way is more time.
        Vec3 Walk(Slot me, World w)
        {
            if (--_stay < 0)
            {
                _stay = _random.Next(60, 150);
                float best = -1;
                for (int i = 0; i < _care; i++)
                {
                    double a = _random.NextDouble() * 2 * Math.PI; float r = w.T.WalkLimit * (0.7f + 0.28f * (float)_random.NextDouble());
                    var p = new Vec3(r * (float)Math.Cos(a), 0, r * (float)Math.Sin(a)); float near = 1000;
                    foreach (var s in w.Slots) if (s != me && s.Alive) near = Math.Min(near, new Vec3(s.Feet.X - p.X, 0, s.Feet.Z - p.Z).Length);
                    if (near > best) { best = near; _goal = p; }
                }
            }
            var way = _goal - new Vec3(me.Feet.X, 0, me.Feet.Z);
            return way.Length < 0.3f ? new Vec3() : way.NormalizedOr(new Vec3());
        }

        float Gauss() => (float)(Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble()));
    }
}
