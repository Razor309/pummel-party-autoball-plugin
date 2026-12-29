using System;
using System.Collections.Generic;

namespace BlobVolley.Core
{
    /// <summary>One ball contact of a blob, seen on the machine that drives this blob. Ball = right after it.</summary>
    public struct Contact
    {
        public ushort Turn;
        public int Blob;
        public BallState Ball;
        /// <summary>Seconds since the touch, if it was only found out later. Not sent, the sender subtracts it from the time.</summary>
        public float Ago;
    }

    /// <summary>All the host knows about the match, except for the blobs. The game itself transfers their places.</summary>
    public struct MatchState
    {
        public ushort Seq, Turn;
        public Phase Phase;
        public int Server, Winner, LastBlob, ScoreA, ScoreB, TouchesA, TouchesB;
        public BallState Ball;
        /// <summary>Since = seconds since the last touch. If that is not long ago, Ball is the ball right after it: another blob may have been
        /// in its way in the meantime, and only the machine of that blob knows.</summary>
        public float Clock, Rally, Since;
    }

    // The online part of a match. The machine that drives a blob decides whether it hits the ball, the host decides everything else.
    // Between two contacts every machine computes the same path, so only contacts and rulings have to be sent.
    public sealed partial class Match
    {
        const float LongestDelay = 0.25f;   // a message is never treated as older than this (seconds)
        const float FromTouch = 0.35f;      // so long the host sends the ball as it was at the last touch
        const float AnswerTime = 0.4f;      // so long a guest trusts its own contact without an answer from the host
        const float SamePath = 0.5f;        // smaller differences are only inaccurate clocks, no other path
        const float SameSpeed = 3f;
        const float Glide = 0.06f;          // time constant in which a corrected ball glides to its new place
        const float LongestGlide = 6f;

        /// <summary>True on all machines except the host's: this match only shows and predicts, it never rules.</summary>
        public bool Guest;
        /// <summary>Blobs driven on another machine. Whoever owns the match sets their Pos and Vel.</summary>
        public readonly bool[] Remote;
        /// <summary>Counts up whenever the ball gets another path from outside: serve, contact, end of the rally.</summary>
        public ushort Turn;
        /// <summary>The blob that made the current path, -1 for serve and dead ball.</summary>
        public int LastBlob = -1;
        /// <summary>Only for a guest: contacts of its own blobs, to be sent to the host.</summary>
        public readonly Queue<Contact> Contacts = new Queue<Contact>();

        /// <summary>How often the ball had to move to another path because of a message, and how far it was off the last time. For finding faults.</summary>
        public int Corrections;
        public float LastCorrection;

        /// <summary>Counts every touch once, but not one that only got another number. Tells picture and sound that there was one, and by whom.</summary>
        public int Hits;
        public int HitBlob = -1;
        /// <summary>The blob of the first touch in this rally that still counts, -1 before.</summary>
        public int FirstBlob => _past.Count > 0 ? _past[0].Blob : -1;

        /// <summary>A touch and how everything stood just before it, so that the host can take it back.</summary>
        struct Past
        {
            public ushort Turn;
            public int Blob, Step, Touches0, Touches1, Lock0, Lock1;
            public Phase Phase;
            public BallState Ball;                              // right after it
        }

        const int TrailLength = 64;         // steps, more than the longest delay
        readonly List<Past> _past = new List<Past>();
        readonly BlobState[][] _trail = new BlobState[TrailLength][];   // where the own blobs were, for making up lost time
        ushort _touchTurn;
        int _step;                          // steps since the start
        bool _takenBack;
        ushort _newsTurn;
        int _newsBlob = -1;
        Phase _newsPhase = Phase.Waiting;

        // Only for the picture: the ball seems to bounce off the blob of another machine at once, although its report is still on the way.
        const float PreviewTime = 0.25f;    // so long without a report, then the ball glides back
        BallState _preview;
        Vec _previewBefore;
        int _previewSteps;                  // left, 0 = the picture shows the real ball
        int _previewBlob = -1;              // its touch has been seen and heard already
        int _quietBlob = -1, _quietSteps;   // has just touched the ball, may still overlap with it

        ushort _seq;
        bool _loaded;
        int _sinceContact = int.MaxValue / 2;
        Vec _ballBefore, _offset;
        readonly Vec[] _blobsBefore;

        /// <summary>The match moves in steps, so its picture is a little older than the last update (seconds). Everything that is sent carries the time
        /// of the last update minus this, and ages are counted up to the last update.</summary>
        public float Behind => _frame;

        /// <summary>Host: takes over a contact reported by another machine. False if it does not fit what happened here.</summary>
        /// <param name="age">seconds since the contact</param>
        public bool Accept(Contact c, float age)
        {
            age = M.Clamp(age - Behind, 0, LongestDelay);
            if (Phase != Phase.Serve && Phase != Phase.Rally) return false;
            if (c.Blob < 0 || c.Blob >= Blobs.Length || !Remote[c.Blob]) return false;

            float r = P[Core.P.BallRadius];
            const float rounding = 0.01f;
            Vec at = c.Ball.Pos;
            if (at.X < Field.Left + r - rounding || at.X > Field.Right - r + rounding || at.Y < r - rounding) return false;
            if (c.Ball.Vel.Length > P[Core.P.HitSpeed] * 1.01f) return false;
            if ((at - Ball.Pos).Length > 2.5f + 30f * age) return false;        // the ball flew on here in the meantime
            if ((at - Blobs[c.Blob].Pos).Length > 5f) return false;

            Vec shown = ShownBall;
            int steps = Steps(age);
            if (c.Turn != (ushort)(Turn + 1) && !TakeBack(c, steps)) return false;     // somebody else was faster
            _down = 0;
            Ball = c.Ball;
            Touched(c.Blob, steps);
            Forward(steps, true);
            GlideFrom(shown);
            return true;
        }

        /// <summary>The message of the earlier touch may come in later than that of the other blob. Then everything since is taken back.</summary>
        bool TakeBack(Contact c, int ago)
        {
            int i = _past.FindIndex(x => x.Turn == c.Turn);
            if (i < 0 || _past[i].Blob == c.Blob || _step - ago >= _past[i].Step) return false;
            Past p = _past[i];
            int since = _step - p.Step;
            Touches[0] = p.Touches0; Touches[1] = p.Touches1;
            _lock[0] = p.Lock0 - since; _lock[1] = p.Lock1 - since;
            Phase = p.Phase;
            _takenBack = true;
            Turn = (ushort)(p.Turn - 1);                                        // whoever sent this counts from there
            _past.RemoveRange(i, _past.Count - i);
            return true;
        }

        /// <summary>Host: true if something has happened that the others must know at once.</summary>
        public bool TakeNews()
        {
            // An earlier touch can take the place of another one.
            if (!_takenBack && Turn == _newsTurn && Phase == _newsPhase && LastBlob == _newsBlob) return false;
            _takenBack = false;
            _newsTurn = Turn; _newsPhase = Phase; _newsBlob = LastBlob;
            return true;
        }

        /// <summary>Host: the state to send. Later ones have a higher number.</summary>
        public MatchState Save() => new MatchState
        {
            Seq = ++_seq, Turn = Turn, Phase = Phase, Server = Server, Winner = Winner, LastBlob = LastBlob,
            ScoreA = Score[0], ScoreB = Score[1], TouchesA = Touches[0], TouchesB = Touches[1], Ball = AtTouch ? _past[_past.Count - 1].Ball : Ball, Clock = _clock, Rally = _rally, Since = Math.Min(9f, _sinceContact / Rate)
        };

        bool AtTouch => LastBlob >= 0 && _past.Count > 0 && _past[_past.Count - 1].Turn == Turn && _sinceContact / Rate <= FromTouch;

        /// <summary>Guest: takes over the state of the host.</summary>
        /// <param name="age">seconds since it was sent</param>
        public void Load(MatchState s, float age)
        {
            if (s.LastBlob >= Blobs.Length) return;
            if (_loaded && (short)(s.Seq - _seq) <= 0) return;                  // overtaken by a newer one
            _loaded = true;
            _seq = s.Seq;
            age = M.Clamp(age - Behind, 0, LongestDelay);

            bool point = s.ScoreA + s.ScoreB > Score[0] + Score[1], over = s.Winner >= 0 && Winner < 0;
            Score[0] = s.ScoreA; Score[1] = s.ScoreB;
            Server = s.Server; Winner = s.Winner;
            _clock = s.Clock + age;
            if (point) Tell(MatchEventType.Point, Server);
            if (over) Tell(MatchEventType.Over, Winner);

            // The own contact is newer than what the host knew when it sent this.
            bool running = s.Phase == Phase.Serve || s.Phase == Phase.Rally;
            if (running && _sinceContact < AnswerTime * Rate && !Overruled(s, age)) return;

            Touches[0] = s.TouchesA; Touches[1] = s.TouchesB;
            _rally = s.Rally;
            BallState mine = Ball;
            Vec shown = ShownBall;
            int down = _down;
            bool known = s.LastBlob == LastBlob && s.Phase == Phase, serve = s.Phase == Phase.Serve && !(known && s.Turn == Turn);

            int steps = Steps(age) + (s.LastBlob >= 0 && s.Since <= FromTouch ? Steps(s.Since) : 0);
            Phase = s.Phase; Turn = s.Turn; LastBlob = s.LastBlob;
            Ball = s.Ball;
            _down = 0;
            if (Phase != Phase.Serve) Forward(steps, false);
            // The same path as here, perhaps under another number.
            if (known && !serve && (Ball.Pos - mine.Pos).Length < SamePath && (Ball.Vel - mine.Vel).Length < SameSpeed) { Ball = mine; _down = down; return; }

            HitSeen(LastBlob);
            // What was touched here since then did not happen.
            Forget(_past.Exists(x => x.Turn == s.Turn && x.Blob == s.LastBlob) ? (ushort)(s.Turn + 1) : s.Turn);
            Ball = s.Ball;
            _down = 0;
            if (Phase != Phase.Serve) Forward(steps, true);
            if (!serve) { GlideFrom(shown); return; }
            _ballBefore = Ball.Pos;
            _offset = new Vec();                                                // a new ball appears at once
            _previewSteps = 0;
            Tell(MatchEventType.Serve, Server);
        }

        void Forget(ushort from) => _past.RemoveAll(x => (short)(x.Turn - from) >= 0);

        /// <summary>Guest: does this state of the host answer the own touch, or is it from before?</summary>
        bool Overruled(MatchState s, float age)
        {
            int i = _past.FindIndex(x => x.Turn == s.Turn);
            if (i < 0) return (short)(Turn - s.Turn) <= 0;                      // it knows as much as we do, or not even our first touch
            if (_past[i].Blob == s.LastBlob) return Turn == s.Turn;             // agreed so far, our next ones are on their way
            return _step - Steps(age + s.Since) <= _past[i].Step;               // the other was first. If not, the host will take that back
        }

        /// <summary>Where to draw the ball: smooth between two steps, and gliding after a correction.</summary>
        public Vec ShownBall => (_previewSteps > 0 ? Between(_previewBefore, _preview.Pos) : Between(_ballBefore, Ball.Pos)) + _offset;

        public Vec ShownBallVel => _previewSteps > 0 ? _preview.Vel : Ball.Vel;

        public Vec ShownBlob(int i) => Remote[i] ? Blobs[i].Pos : Between(_blobsBefore[i], Blobs[i].Pos);

        Vec Between(Vec from, Vec to) => from + (to - from) * M.Clamp(_frame * Rate, 0, 1);

        int Steps(float seconds) => (int)Math.Round(seconds * Rate);

        /// <summary>Makes up for the time a message was on its way.</summary>
        /// <param name="touch">the own blobs, where they were then, can touch the ball</param>
        void Forward(int steps, bool touch)
        {
            for (int ago = steps - 1; ago >= 0; ago--)
            {
                BallSim.Fly(P, ref Ball);
                bool alive = touch && (Phase == Phase.Serve || Phase == Phase.Rally) && _down == 0 && ago < TrailLength && _trail[(_step - ago) & (TrailLength - 1)] != null;
                int left = alive ? HitBy(0, ago) : -1, right = alive ? HitBy(1, ago) : -1;
                bool ground = BallSim.Bounce(P, Field, ref Ball);
                if (left >= 0) OwnContact(left, ago);
                if (right >= 0) OwnContact(right, ago);
                if (ground) GroundTouched(Field.SideOf(Ball.Pos.X));
            }
        }

        /// <summary>A touch is certain. Tells picture and sound, unless they know it from the preview.</summary>
        void HitSeen(int blob)
        {
            bool known = blob >= 0 && blob == _previewBlob;
            _previewBlob = -1;
            _quietBlob = blob;
            _quietSteps = Steps(PreviewTime);
            if (known) return;
            HitBlob = blob;
            if (blob >= 0) Hits++;
        }

        /// <summary>Changes nothing but the picture.</summary>
        void Preview(bool alive)
        {
            _quietSteps--;
            if (_previewSteps > 0)
            {
                _previewBefore = _preview.Pos;
                BallSim.Fly(P, ref _preview);
                BallSim.Bounce(P, Field, ref _preview);
                if (--_previewSteps > 0) return;
                _quietBlob = _previewBlob;                  // nobody confirmed it
                _quietSteps = Steps(PreviewTime);
                _previewBlob = -1;
                GlideFrom(_preview.Pos + _offset);
                return;
            }
            if (!alive) return;
            for (int i = 0; i < Blobs.Length; i++)
            {
                if (!Remote[i] || i == _quietBlob && _quietSteps > 0) continue;
                BallState ball = Ball;
                if (!BallSim.Hit(P, ref ball, Blobs[i])) continue;
                _previewBefore = _ballBefore;
                _preview = ball;
                _previewSteps = Steps(PreviewTime);
                _previewBlob = HitBlob = i;
                Hits++;
                return;
            }
        }

        void GlideFrom(Vec shown)
        {
            _previewSteps = 0;
            _ballBefore = Ball.Pos;
            _offset = shown - Ball.Pos;
            Corrections++;
            LastCorrection = _offset.Length;
            if (_offset.Length > LongestGlide) _offset = new Vec();
        }
    }
}
