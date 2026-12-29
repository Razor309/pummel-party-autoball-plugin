using System;

namespace Scheibenkick.Core
{
    public enum Phase : byte { Waiting, Kickoff, Play, GoalPause, Over }

    /// <summary>Runs on the host only: goals, clock, overtime and kickoffs.</summary>
    public sealed class Match
    {
        public readonly Params P;
        public Phase Phase = Phase.Waiting;
        public readonly int[] Score = new int[2];
        /// <summary>Counts the kickoffs. Every new number means: everyone back to his place.</summary>
        public byte Round;
        public bool Overtime;
        /// <summary>Seconds left of the playing time or of the overtime.</summary>
        public float Left;
        /// <summary>Team of the last goal, or the winner once the match is over. -1 = nobody.</summary>
        public int Team = -1;

        public Match(Params p) { P = p; Left = p[Core.P.PlaySeconds]; }

        float _wait;                    // seconds left of the pause or of the barrier

        public void Start(World w, int team = 0) => Kickoff(w, team);

        /// <summary>Moves the world on by one step and applies the rules.</summary>
        public void Step(World w)
        {
            if (Phase == Phase.Waiting) return;
            w.Step();
            _wait -= World.StepTime;
            switch (Phase)
            {
                case Phase.Kickoff:
                    if (w.Ball.Vel.Length > 0 || _wait <= 0) { Phase = Phase.Play; w.Barrier = -1; }
                    break;
                case Phase.GoalPause:                         // the ball goes on rolling, but nothing counts
                    if (_wait > 0) break;
                    if (Overtime || Score[Team] >= P[Core.P.GoalLimit]) End(); else Kickoff(w, 1 - Team);
                    break;
                case Phase.Play:
                    Left -= World.StepTime;
                    int side = w.Field.GoalSide(w.Ball.Pos);
                    if (side != 0) { Team = side > 0 ? 0 : 1; Score[Team]++; Phase = Phase.GoalPause; _wait = P[Core.P.GoalPause]; break; }
                    if (Left > 0) break;
                    if (Overtime || Score[0] != Score[1] || P[Core.P.OvertimeSeconds] <= 0) { End(); break; }
                    Overtime = true; Left = P[Core.P.OvertimeSeconds];
                    break;
            }
        }

        void End()
        {
            Phase = Phase.Over; Left = Math.Max(0, Left);
            Team = Score[0] == Score[1] ? -1 : Score[0] > Score[1] ? 0 : 1;
        }

        void Kickoff(World w, int team)
        {
            Phase = Phase.Kickoff; Round++; _wait = P[Core.P.KickoffLimit];
            w.Ball = new Ball(); w.Barrier = team;
            Place(w);
        }

        /// <summary>Puts everyone back to his place.</summary>
        public void Place(World w)
        {
            var size = new int[2];
            foreach (var b in w.Bodies) { b.Pos = w.Field.SpawnOf(b.Team, size[b.Team]++); b.Vel = new Vec(); b.Armed = b.Fired = false; b.In = new Input(); }
        }
    }
}
