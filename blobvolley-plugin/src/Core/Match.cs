using System;
using System.Collections.Generic;

namespace BlobVolley.Core
{
    public enum Phase : byte { Waiting, Serve, Rally, Pause, Over }

    public enum MatchEventType : byte { Serve, Touch, Point, Over }

    /// <summary>Team is the team that serves, touches, gets the point or wins. Blob is only set for a touch, otherwise -1.</summary>
    public struct MatchEvent
    {
        public MatchEventType Type;
        public int Team, Blob;
    }

    /// <summary>One round: blobs, ball, touches, points, serve and game speed.</summary>
    public sealed partial class Match
    {
        const float RampEvery = 2f;         // seconds between two steps of the rising speed
        const float DeadBallKeeps = 0.6f;   // speed left after the mistake and after every further contact with the ground
        const float Grace = 0.2f;           // so long the host waits on the ground for the contact of a remote blob nearby
        const float NearBall = 1.5f;        // gap between ball and blob that counts as nearby
        const float LongestFrame = 0.1f;    // after a hitch: continue instead of catching up

        public readonly Params P;
        public readonly Field Field;
        public readonly BlobState[] Blobs;
        /// <summary>For sounds and display. Whoever shows the match takes them out.</summary>
        public readonly Queue<MatchEvent> Events = new Queue<MatchEvent>();
        public readonly int[] Score = new int[2], Touches = new int[2];
        public BallState Ball;
        public Phase Phase;
        public int Server, Winner = -1;

        readonly int[] _lock = new int[2], _hit = new int[2];
        int _downSide;
        int _down;                                  // the ball touched the ground: steps until this counts, a guest waits for the host
        float _clock, _inPhase, _rally, _frame;     // all in real seconds

        public Match(Params p, int leftPlayers, int rightPlayers)
        {
            P = p;
            Field = new Field(p, leftPlayers, rightPlayers);
            Blobs = new BlobState[leftPlayers + rightPlayers];
            Remote = new bool[Blobs.Length];
            _blobsBefore = new Vec[Blobs.Length];
            for (int i = 0; i < Blobs.Length; i++)
            {
                int team = i < leftPlayers ? 0 : 1;
                int place = team == 0 ? i : i - leftPlayers, count = team == 0 ? leftPlayers : rightPlayers;
                Blobs[i] = new BlobState { Team = team, Pos = new Vec(Field.Middle(team) * (2 * place + 1) / count, 0) };
                _blobsBefore[i] = Blobs[i].Pos;
            }
        }

        /// <summary>Steps per second right now. A long rally runs faster, the paths stay the same.</summary>
        public float Rate
        {
            get
            {
                float extra = (float)Math.Floor(Math.Max(0f, _rally - P[Core.P.RampStart]) / RampEvery) * P[Core.P.RampStep];
                return Math.Min(P[Core.P.Rate] + extra, P[Core.P.RampMax]);
            }
        }

        public float TimeLeft => Math.Max(0f, P[Core.P.TimeLimit] - _clock);

        public void Start(int server)
        {
            Score[0] = Score[1] = 0;
            Winner = -1;
            _clock = _frame = 0;
            Server = server;
            Serve();
        }

        /// <summary>Advances by one frame of any length.</summary>
        /// <param name="bots">write their keys into inputs before every step</param>
        public void Update(float frameTime, BlobInput[] inputs, Bots bots = null)
        {
            _offset *= (float)Math.Exp(-frameTime / Glide);
            _frame += Math.Min(frameTime, LongestFrame);
            while (_frame >= 1f / Rate)
            {
                _frame -= 1f / Rate;
                bots?.Think(inputs);
                Step(inputs);
            }
        }

        public void Step(BlobInput[] inputs)
        {
            if (Phase == Phase.Waiting) return;
            float seconds = 1f / Rate;

            _ballBefore = Ball.Pos;
            _sinceContact++;
            for (int i = 0; i < Blobs.Length; i++)
            {
                _blobsBefore[i] = Blobs[i].Pos;
                if (!Remote[i]) BlobSim.Step(P, ref Blobs[i], inputs[i]);
            }
            _step++;
            Array.Copy(Blobs, _trail[_step & (TrailLength - 1)] ??= new BlobState[Blobs.Length], Blobs.Length);
            if (Phase != Phase.Serve) BallSim.Fly(P, ref Ball);
            bool alive = (Phase == Phase.Serve || Phase == Phase.Rally) && _down == 0;
            for (int team = 0; team < 2; team++)
            {
                _lock[team]--;
                _hit[team] = alive ? HitBy(team, 0) : -1;
            }
            bool ground = BallSim.Bounce(P, Field, ref Ball);
            // Only now, as in the original: a blob that pushes against the net or wall hits the ball from slightly further on.
            for (int i = 0; i < Blobs.Length; i++) if (!Remote[i]) BlobSim.Keep(Field, ref Blobs[i]);

            bool own = _hit[0] >= 0 || _hit[1] >= 0, previewed = own && _previewSteps > 0;
            for (int team = 0; team < 2; team++) if (_hit[team] >= 0) OwnContact(_hit[team], 0);
            if (previewed) GlideFrom(_preview.Pos + _offset);
            else Preview(alive && !own);
            if (!Guest && _down > 0 && --_down == 0) Mistake(_downSide);
            if (ground) GroundTouched(Field.SideOf(Ball.Pos.X));
            Advance(seconds);
        }

        /// <summary>The ball bounces off one blob per team, the one that is deepest in it. So mates never deflect it twice.</summary>
        /// <param name="ago">steps back, the blobs are taken from where they were then</param>
        int HitBy(int team, int ago)
        {
            BlobState[] blobs = _trail[(_step - ago) & (TrailLength - 1)];
            int best = -1;
            float depth = 0;
            for (int i = 0; i < Blobs.Length; i++)
            {
                if (Blobs[i].Team != team || Remote[i]) continue;
                float d = BallSim.Depth(P, Ball, blobs[i], out _);
                if (d > depth) { depth = d; best = i; }
            }
            if (best >= 0) BallSim.Hit(P, ref Ball, blobs[best]);
            return best;
        }

        void OwnContact(int blob, int ago)
        {
            Touched(blob, ago);
            if (Guest) Contacts.Enqueue(new Contact { Turn = _touchTurn, Blob = blob, Ball = Ball, Ago = ago / Rate + _frame });
        }

        /// <summary>The ball has just got its new path from this blob.</summary>
        void Touched(int blob, int ago)
        {
            Turn++;
            _touchTurn = Turn;                              // a mistake counts on
            HitSeen(blob);
            LastBlob = blob;
            _sinceContact = ago;
            Forget(Turn);
            _past.Add(new Past { Turn = Turn, Blob = blob, Ball = Ball, Step = _step - ago, Touches0 = Touches[0], Touches1 = Touches[1], Lock0 = _lock[0] + ago, Lock1 = _lock[1] + ago, Phase = Phase });
            CountTouch(Blobs[blob].Team, blob, ago);
        }

        /// <param name="ago">steps since the touch, if it comes from another machine</param>
        void CountTouch(int team, int blob, int ago)
        {
            if (Phase == Phase.Serve) Go(Phase.Rally);
            if (Phase != Phase.Rally || _lock[team] + ago > 0) return;
            _lock[team] = (int)Math.Round(P[Core.P.TouchLock] / BlobSim.StepTime) - ago;
            _lock[1 - team] = -ago;                         // free since then
            Touches[1 - team] = 0;
            Touches[team]++;
            Tell(MatchEventType.Touch, team, blob);
            if (!Guest && Touches[team] > P[Core.P.Touches]) Mistake(team);
        }

        void GroundTouched(int side)
        {
            if (Phase == Phase.Rally && _down == 0)
            {
                _downSide = side;
                if (Guest) _down = int.MaxValue;
                else if (RemoteNear(side)) _down = Steps(Grace);
                else Mistake(side);
            }
            Ball.Vel *= DeadBallKeeps;
        }

        /// <summary>Its contact may still be on the way to us.</summary>
        bool RemoteNear(int team)
        {
            float reach = P[Core.P.BallRadius] + BlobSim.BellyRadius + NearBall;
            for (int i = 0; i < Blobs.Length; i++)
                if (Remote[i] && Blobs[i].Team == team && Math.Abs(Blobs[i].Pos.X - Ball.Pos.X) < reach) return true;
            return false;
        }

        /// <summary>Every mistake is a point and the serve for the others.</summary>
        void Mistake(int team)
        {
            Ball.Vel *= DeadBallKeeps;
            _down = 0;
            _past.Clear();                                  // a ruling is final
            Turn++;
            LastBlob = -1;
            Server = 1 - team;
            Score[Server]++;
            Tell(MatchEventType.Point, Server);
            Go(Phase.Pause);
            if (Score[Server] >= P[Core.P.PointsToWin]) Finish();
        }

        void Advance(float seconds)
        {
            if (Phase == Phase.Over) return;
            _clock += seconds;
            _inPhase += seconds;
            if (Phase == Phase.Rally) { _rally += seconds; return; }     // a running rally is always played to its end
            if (Guest) return;

            if (TimeLeft <= 0 && Score[0] != Score[1]) Finish();
            else if (Phase == Phase.Pause && _inPhase >= P[Core.P.Pause]) Serve();
            else if (Phase == Phase.Serve && _inPhase >= P[Core.P.ServeHang]) Go(Phase.Rally);
        }

        void Serve()
        {
            Ball = new BallState { Pos = new Vec(Field.Middle(Server), P[Core.P.ServeHeight]) };
            Touches[0] = Touches[1] = 0;
            _lock[0] = _lock[1] = 0;
            _rally = 0;
            _down = 0;
            _past.Clear();
            Turn++;
            LastBlob = -1;
            _ballBefore = Ball.Pos;
            _offset = new Vec();
            _previewSteps = 0;
            _previewBlob = -1;
            Go(Phase.Serve);
            Tell(MatchEventType.Serve, Server);
        }

        void Finish()
        {
            Winner = Score[0] > Score[1] ? 0 : 1;
            Go(Phase.Over);
            Tell(MatchEventType.Over, Winner);
        }

        void Go(Phase phase) { Phase = phase; _inPhase = 0; }

        void Tell(MatchEventType type, int team, int blob = -1) => Events.Enqueue(new MatchEvent { Type = type, Team = team, Blob = blob });
    }
}
