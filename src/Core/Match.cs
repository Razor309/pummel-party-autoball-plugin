using System.Collections.Generic;

namespace Sideswipe.Core
{
    public enum Phase : byte { Waiting, Kickoff, Play, GoalPause }

    public enum MatchEvent : byte { None, Kickoff, Goal }

    /// <summary>Runs on the host only: ball, goals, score and kickoffs.</summary>
    public sealed class Match
    {
        public readonly Params P;
        public BallState Ball;
        public Phase Phase = Phase.Waiting;
        public readonly int[] Score = new int[2];
        public int LastTouch = -1;
        public int ScoringTeam = -1;
        float _timer, _acc;

        public Match(Params p) { P = p; Ball.Pos = BallSim.Spawn(p); }

        public void Reset() { Score[0] = Score[1] = 0; Phase = Phase.Waiting; }

        /// <summary>Advances by one frame. running = the minigame is in its playing state.</summary>
        public MatchEvent Update(List<CarBody> cars, float frameTime, bool running)
        {
            if (!running) { Phase = Phase.Waiting; ResetBall(); return MatchEvent.None; }
            if (Phase == Phase.Waiting) return StartKickoff();

            if (Phase == Phase.Kickoff || Phase == Phase.GoalPause)
            {
                _timer -= frameTime;
                if (_timer > 0) return MatchEvent.None;
                if (Phase == Phase.GoalPause) return StartKickoff();
                Phase = Phase.Play;
                _acc = 0;
            }

            _acc += frameTime > 0.1f ? 0.1f : frameTime;    // after a hitch: continue instead of catching up
            while (_acc >= BallSim.StepTime)
            {
                _acc -= BallSim.StepTime;
                int hit = BallSim.Step(P, ref Ball, cars, BallSim.StepTime);
                if (hit >= 0) LastTouch = hit;

                int side = BallSim.GoalSide(P, Ball);
                if (side == 0) continue;
                ScoringTeam = side < 0 ? 1 : 0;              // own goals count for the other team as well
                Score[ScoringTeam]++;
                Phase = Phase.GoalPause;
                _timer = P[Core.P.GoalPause];
                return MatchEvent.Goal;
            }
            return MatchEvent.None;
        }

        MatchEvent StartKickoff()
        {
            ResetBall();
            Phase = Phase.Kickoff;
            _timer = P[Core.P.KickoffDelay];
            return MatchEvent.Kickoff;
        }

        void ResetBall() { Ball = new BallState { Pos = BallSim.Spawn(P) }; LastTouch = -1; }
    }

    /// <summary>The ball on all other machines: keeps simulating between messages and blends corrections in.</summary>
    public sealed class RemoteBall
    {
        /// <summary>After a predicted own hit, older host states are ignored for this long.</summary>
        public const float HoldAfterOwnHit = 0.15f;
        const float BlendPerSecond = 12f, SnapDistance = 5f;

        public BallState Sim;
        public Phase Phase = Phase.Waiting;
        public readonly int[] Score = new int[2];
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

        public void Update(Params p, List<CarBody> ownCars, float dt)
        {
            _hold -= dt;
            _error *= (float)System.Math.Exp(-BlendPerSecond * dt);
            if (Phase != Phase.Play) { _acc = 0; return; }
            _acc += dt > 0.1f ? 0.1f : dt;
            while (_acc >= BallSim.StepTime)
            {
                _acc -= BallSim.StepTime;
                if (BallSim.GoalSide(p, Sim) != 0) continue;      // wait for the host to confirm the goal
                if (BallSim.Step(p, ref Sim, ownCars, BallSim.StepTime) >= 0) _hold = HoldAfterOwnHit;
            }
        }
    }
}
