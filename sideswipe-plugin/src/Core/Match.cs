using System.Collections.Generic;

namespace Sideswipe.Core
{
    public enum Phase : byte { Waiting, Kickoff, Play, GoalPause, Sink }

    public enum MatchEvent : byte { None, Kickoff, Goal, Burst, Save }

    /// <summary>Runs on the host only: ball, goals, score and kickoffs.</summary>
    public sealed class Match
    {
        public readonly Params P;
        public BallState Ball;
        public Phase Phase = Phase.Waiting;
        public readonly int[] Score = new int[2];
        public int LastTouch = -1;
        public int ScoringTeam = -1;
        public int Saver = -1, SavingTeam = -1;  // hoops: who has just kept the ball out of the own basket
        const float SavePause = 1.5f;
        float _sinceSave = 9; bool _saved;
        readonly ShotPause _pause = new ShotPause();
        float _timer, _acc;
        bool _backwards;
        int _lastTeam = -1, _shooter = -1;       // whose shot was on its way into the basket when a defender touched it

        public Match(Params p) { P = p; Ball.Pos = BallSim.Spawn(p); }

        public void Reset() { Score[0] = Score[1] = 0; Phase = Phase.Waiting; }

        /// <summary>Advances by one frame. running = the minigame is in its playing state.</summary>
        public MatchEvent Update(List<CarBody> cars, float frameTime, bool running)
        {
            if (!running) { Phase = Phase.Waiting; ResetBall(); return MatchEvent.None; }
            if (Phase == Phase.Waiting) return StartKickoff(0);      // the game itself has just counted down

            if (Phase == Phase.Kickoff || Phase == Phase.GoalPause)
            {
                _timer -= frameTime;
                if (_timer > 0) return MatchEvent.None;
                if (Phase == Phase.GoalPause) return StartKickoff(P[Core.P.KickoffDelay]);
                Phase = Phase.Play;
                _acc = 0;
                Ball.Vel.Y = P[Core.P.KickoffSpeed];
            }

            if (Phase == Phase.Sink) return Sink(frameTime);

            _pause.Update(frameTime); _sinceSave += frameTime;
            if (P.Hoops) _backwards = !_backwards;          // so that no team has an advantage in a duel. Per frame, because the cars move once per frame
            _acc += frameTime > 0.1f ? 0.1f : frameTime;    // after a hitch: continue instead of catching up
            while (_acc >= BallSim.StepTime)
            {
                _acc -= BallSim.StepTime;
                var before = Ball;
                int hit = BallSim.Step(P, ref Ball, cars, BallSim.StepTime, _pause, _backwards);
                if (hit >= 0) foreach (var c in cars) if (c.Id == hit) { bool wasIn = Touched(c, before); Saved(c, wasIn); break; }

                int side = BallSim.GoalSide(P, Ball);
                if (side == 0) continue;
                ScoringTeam = side < 0 ? 1 : 0;              // own goals count for the other team as well
                Score[ScoringTeam]++;
                if (_shooter >= 0 && _lastTeam != ScoringTeam) LastTouch = _shooter;
                bool sinks = P[Core.P.SinkTime] > 0;
                Phase = sinks ? Phase.Sink : Phase.GoalPause;
                _timer = P[sinks ? Core.P.SinkTime : Core.P.GoalPause];
                _saved = false;
                return MatchEvent.Goal;
            }
            if (!_saved) return MatchEvent.None;
            _saved = false; return MatchEvent.Save;
        }

        /// A defender touches a ball of the other team that would have fallen into the basket anyway: it stays the basket of the shooter.
        /// Returns whether it is a shot of the other team that was about to fall in.
        bool Touched(CarBody car, BallState before)
        {
            bool wasIn = P.Hoops && _lastTeam >= 0 && Hoop.Lands(P, before) == (car.Team == 0 ? -1 : 1);
            if (!wasIn) _shooter = -1;
            bool foreign = wasIn && _lastTeam != car.Team;
            if (foreign) _shooter = LastTouch;
            LastTouch = car.Id; _lastTeam = car.Team;
            return foreign;
        }

        /// After the touch: does the ball miss the basket now? A row of small touches counts once.
        void Saved(CarBody car, bool wasIn)
        {
            if (!wasIn || _sinceSave < SavePause || Hoop.Lands(P, Ball) == (car.Team == 0 ? -1 : 1)) return;
            Saver = car.Id; SavingTeam = car.Team; _sinceSave = 0; _saved = true;
        }

        /// The goal has been counted, the ball falls on through the net and then bursts.
        MatchEvent Sink(float frameTime)
        {
            _timer -= frameTime;
            for (_acc += frameTime > 0.1f ? 0.1f : frameTime; _acc >= BallSim.StepTime; _acc -= BallSim.StepTime) BallSim.Sink(P, ref Ball, BallSim.StepTime);
            if (_timer > 0) return MatchEvent.None;
            Phase = Phase.GoalPause;
            _timer = P[Core.P.GoalPause];
            return MatchEvent.Burst;
        }

        /// <summary>A car has shot. The owner of the car recognised it; the host only checks whether it is possible.</summary>
        /// <param name="slack">how far the car may be away, because its message was on the way for a while</param>
        public bool Shoot(CarBody car, Shot shot, Vec dir, float slack)
        {
            if (Phase != Phase.Play || shot == Shot.None || _pause.Active(car.Id)) return false;
            if (CarShape.Gap(P, car.Pos, car.Angle, Ball.Pos, out _, out _) > P[Core.P.ShotReach] + slack) return false;
            bool wasIn = Touched(car, Ball);
            Shots.Apply(P, ref Ball, shot, dir.NormalizedOr(new Vec(0, 1)));
            Saved(car, wasIn);
            _pause.Start(car.Id);
            return true;
        }

        MatchEvent StartKickoff(float delay)
        {
            ResetBall();
            Phase = Phase.Kickoff;
            _timer = delay;
            return MatchEvent.Kickoff;
        }

        void ResetBall() { Ball = new BallState { Pos = BallSim.Spawn(P) }; LastTouch = _lastTeam = _shooter = -1; _saved = false; }
    }

    /// <summary>The ball on all other machines: keeps simulating between messages and blends corrections in.</summary>
    public sealed class RemoteBall
    {
        /// <summary>After a predicted own hit, older host states are ignored for this long.</summary>
        public const float HoldAfterOwnHit = 0.15f, HoldAfterOwnShot = 0.25f;
        const float BlendPerSecond = 12f, SnapDistance = 5f;

        public BallState Sim;
        public Phase Phase = Phase.Waiting;
        public readonly int[] Score = new int[2];
        readonly ShotPause _pause = new ShotPause();
        Vec _error;
        float _acc, _hold;
        ushort _lastSeq;
        bool _any;

        public Vec Shown => Sim.Pos + _error;

        public void Receive(Snapshot s)
        {
            if (_any && (short)(s.Seq - _lastSeq) <= 0) return;   // old or duplicate
            bool phaseChanged = !_any || s.Phase != Phase;
            _any = true; _lastSeq = s.Seq; Phase = s.Phase;
            Score[0] = s.ScoreA; Score[1] = s.ScoreB;
            if (_hold > 0 && !phaseChanged) return;

            Vec shown = Shown;
            Sim = s.Ball;
            _error = shown - Sim.Pos;
            if (phaseChanged || _error.Length > SnapDistance) _error = new Vec();
        }

        /// <summary>Shows an own shot at once, the host confirms it a moment later.</summary>
        public void Shoot(Params p, int id, Shot shot, Vec dir)
        {
            if (Phase != Phase.Play) return;
            Shots.Apply(p, ref Sim, shot, dir);
            _pause.Start(id);
            _hold = HoldAfterOwnShot;
        }

        public void Update(Params p, List<CarBody> ownCars, float dt)
        {
            _hold -= dt;
            _pause.Update(dt);
            _error *= (float)System.Math.Exp(-BlendPerSecond * dt);
            if (Phase != Phase.Play && Phase != Phase.Sink) { _acc = 0; return; }
            _acc += dt > 0.1f ? 0.1f : dt;
            while (_acc >= BallSim.StepTime)
            {
                _acc -= BallSim.StepTime;
                if (Phase == Phase.Sink || BallSim.GoalSide(p, Sim) != 0)       // wait for the host to confirm the goal
                {
                    if (p.Hoops) BallSim.Sink(p, ref Sim, BallSim.StepTime);
                    continue;
                }
                if (BallSim.Step(p, ref Sim, ownCars, BallSim.StepTime, _pause) >= 0) _hold = System.Math.Max(_hold, HoldAfterOwnHit);
            }
        }
    }
}
