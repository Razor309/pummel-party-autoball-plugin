using System;
using System.Collections.Generic;

namespace Sideswipe.Core
{
    /// <summary>What the ball needs to know about a car. Pos is the centre of the car.</summary>
    public struct CarBody { public int Id; public int Team; public Vec Pos, Vel; public float Angle, Roll; }

    public struct BallState { public Vec Pos, Vel; }

    /// <summary>Remembers which cars have just shot.</summary>
    public sealed class ShotPause
    {
        readonly Dictionary<int, float> _left = new Dictionary<int, float>();
        readonly List<int> _ids = new List<int>();
        public bool Active(int id) => _left.TryGetValue(id, out float t) && t > 0;
        public void Start(int id) { if (!_left.ContainsKey(id)) _ids.Add(id); _left[id] = Shots.Pause; }
        public void Update(float dt) { foreach (int id in _ids) _left[id] -= dt; }
    }

    public static class BallSim
    {
        public const float StepTime = 1f / 120f;

        /// <summary>At kickoff the ball rests on the floor in the middle.</summary>
        public static Vec Spawn(Params p) => new Vec(0, p[P.BallRadius]);

        /// <summary>One fixed step. Returns the id of the car that hit the ball, or -1.</summary>
        /// <param name="pause">cars that have just shot do not touch the ball for a moment</param>
        /// <param name="backwards">goes through the cars from the end: between two cars the one that comes last decides where the ball goes</param>
        public static int Step(Params p, ref BallState b, List<CarBody> cars, float dt, ShotPause pause = null, bool backwards = false)
        {
            float r = p[P.BallRadius]; Vec from = b.Pos;
            b.Vel.Y -= p[P.BallGravity] * dt;
            b.Vel *= (float)Math.Exp(-p[P.BallDrag] * dt);
            b.Pos += b.Vel * dt;

            int hitBy = -1;
            if (cars != null)
                for (int k = 0; k < cars.Count; k++)
                {
                    int i = backwards ? cars.Count - 1 - k : k;
                    if ((pause == null || !pause.Active(cars[i].Id)) && HitCar(p, ref b, cars[i])) hitBy = cars[i].Id;
                }

            b.Vel = b.Vel.ClampLength(p[P.BallMaxSpeed]);
            if (p.Hoops) Hoop.Collide(p, from, ref b.Pos, ref b.Vel);
            Arena.Collide(p, ref b.Pos, ref b.Vel, r, p[P.BallBounce], !p.Hoops);
            return hitBy;
        }

        static bool HitCar(Params p, ref BallState b, CarBody car)
        {
            float gap = CarShape.Gap(p, car.Pos, car.Angle, b.Pos, out Vec n, out float along);
            if (gap >= 0) return false;

            b.Pos -= n * gap;
            float vn = Vec.Dot(b.Vel - car.Vel, n);
            if (vn >= 0) return false;                       // already separating
            // On the wheels the ball hardly bounces, that leaves time for the next jump.
            float bounce = CarShape.OnWheels(p, car.Angle, car.Roll, n, along) ? 0f : p[P.HitBounce];
            b.Vel -= n * ((1f + bounce) * vn);               // the car counts as infinitely heavy
            return true;
        }

        /// <summary>After a basket the ball sinks through the net. No car can touch it any more.</summary>
        public static void Sink(Params p, ref BallState b, float dt)
        {
            Step(p, ref b, null, dt);
            b.Vel.X *= (float)Math.Exp(-4f * dt);
            if (b.Vel.Y > 0) b.Vel.Y = 0;
        }

        /// <summary>0 = no goal, -1 = ball in the left goal, +1 = right goal. Counts once the whole ball is over the line, or below the ring.</summary>
        public static int GoalSide(Params p, BallState b)
        {
            if (p.Hoops) return Hoop.Inside(p, b.Pos);
            float line = p[P.ArenaWidth] / 2f + p[P.BallRadius];
            return b.Pos.X < -line ? -1 : b.Pos.X > line ? 1 : 0;
        }
    }
}
