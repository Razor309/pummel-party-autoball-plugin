using System;
using System.Collections.Generic;

namespace BlobVolley.Core
{
    public sealed class BotSkill
    {
        /// <summary>Seconds until a bot reacts to a new path of the ball, and by how much it misses its place (units).</summary>
        public readonly float Reaction, Error;
        /// <summary>So many moves it tries in its head before it chooses one.</summary>
        public readonly int Ideas;
        public BotSkill(float reaction, float error, int ideas) { Reaction = reaction; Error = error; Ideas = ideas; }

        public static readonly BotSkill
            Easy = new BotSkill(0.35f, 0.8f, 40),
            Normal = new BotSkill(0.25f, 0.6f, 60),         // rallies about as long as in the videos of the original
            Hard = new BotSkill(0.25f, 0.3f, 100);
    }

    /// <summary>
    /// Plays all bots of a match. A bot tries out random moves (where to run, when to jump) with the real physics,
    /// takes the best one and then carries it out a little inaccurately.
    /// </summary>
    public sealed class Bots
    {
        struct Move { public float X; public int JumpAt; }      // JumpAt in steps from now, -1 = stay on the ground

        const int LongestFlight = 600;
        const float NeverGood = -100f;
        const float Room = 2f;                                  // so much space the mates leave around the ball

        readonly Match _m;
        readonly BotSkill _skill;
        readonly Random _random;
        readonly bool[] _isBot;
        readonly List<Vec> _path = new List<Vec>();             // the ball step by step until it touches the ground
        int _at, _since, _runner = -1;                          // _runner = the blob that takes the ball
        int _side = -1;                                         // its team, kept until the next plan: nobody runs home while still reacting
        bool _planned;
        float _meet;                                            // where the runner is expected to get the ball
        Move _move;

        /// <summary>Part of the way to the ball that the mates of the runner come along. 0 = they stay at their places.</summary>
        public float Follow = 0.5f;

        /// <param name="isBot">which blobs to play, all of them if left out</param>
        public Bots(Match match, BotSkill skill, int seed, Func<int, bool> isBot = null)
        {
            _m = match;
            _skill = skill;
            _random = new Random(seed);
            _isBot = new bool[match.Blobs.Length];
            for (int i = 0; i < _isBot.Length; i++) _isBot[i] = isBot == null || isBot(i);
        }

        /// <summary>Where the ball will touch the ground if nobody hits it.</summary>
        public Vec Landing => _path.Count > 0 ? _path[_path.Count - 1] : _m.Ball.Pos;

        /// <summary>The blob that takes the ball, -1 while nobody has reacted yet.</summary>
        public int Runner => _runner;

        /// <summary>Call before every step. Writes the keys of the bots, leaves all others alone.</summary>
        public void Think(BlobInput[] inputs)
        {
            bool alive = _m.Phase == Phase.Serve || _m.Phase == Phase.Rally;
            if (!alive) { _path.Clear(); _runner = _side = -1; _planned = false; }
            else
            {
                Watch();
                // A faster game leaves less time to react, just like for a human.
                if (!_planned && _since >= _skill.Reaction * _m.Rate) Plan();
            }

            for (int i = 0; i < inputs.Length; i++)
            {
                if (!_isBot[i]) continue;
                bool runs = _planned && i == _runner;
                inputs[i] = new BlobInput
                {
                    Move = Toward(_m.Blobs[i].Pos.X, runs ? _move.X : Waiting(i)),
                    Jump = runs && _move.JumpAt >= 0 && _since >= _move.JumpAt
                };
            }
        }

        /// <summary>Notices when the ball flies differently than expected, that is after every touch and at the serve.</summary>
        void Watch()
        {
            _at++;
            _since++;
            if (_at < _path.Count && (_path[_at] - _m.Ball.Pos).Length < 1e-4f) return;

            _path.Clear();
            BallState ball = _m.Ball;
            _path.Add(ball.Pos);
            if (_m.Phase == Phase.Serve)
                for (int i = 0; i < _m.P[P.ServeHang] * _m.Rate; i++) _path.Add(ball.Pos);
            for (int i = 0; i < LongestFlight; i++)
            {
                BallSim.Fly(_m.P, ref ball);
                bool ground = BallSim.Bounce(_m.P, _m.Field, ref ball);
                _path.Add(ball.Pos);
                if (ground) break;
            }
            _at = _since = 0;
            _runner = -1;
            _planned = false;
        }

        void Plan()
        {
            _planned = true;
            int team = _side = Field.SideOf(Landing.X);
            float meet = _meet = MeetingPlace();
            for (int i = 0; i < _m.Blobs.Length; i++)
                if (_m.Blobs[i].Team == team && (_runner < 0 || Math.Abs(_m.Blobs[i].Pos.X - meet) < Math.Abs(_m.Blobs[_runner].Pos.X - meet))) _runner = i;
            if (_runner < 0 || !_isBot[_runner]) return;

            var best = new Move { X = meet, JumpAt = -1 };
            float bestValue = float.NegativeInfinity;
            for (int i = 0; i < _skill.Ideas; i++)
            {
                Move idea = Idea();
                float value = Try(_runner, idea) + 0.3f * (float)_random.NextDouble();
                if (value > bestValue) { bestValue = value; best = idea; }
            }

            float error = _skill.Error * _m.Rate / _m.P[P.Rate];
            best.X += error * Gauss();
            if (best.JumpAt >= 0) best.JumpAt = _since + Math.Max(0, best.JumpAt + (int)Math.Round(10f * error * Gauss()));
            _move = best;
        }

        /// <summary>Where the ball comes down to the height of a standing blob for the last time.</summary>
        float MeetingPlace()
        {
            float high = BlobSim.Height + _m.P[P.BallRadius];
            for (int i = _path.Count - 1; i >= _at; i--) if (_path[i].Y >= high) return _path[i].X;
            return _path[_at].X;
        }

        /// <summary>A random moment of the flight and a random place under the ball, standing or with a jump that gets there in time.</summary>
        Move Idea()
        {
            int steps = _random.Next(_path.Count - _at);
            var idea = new Move { X = _path[_at + steps].X + 2.2f * ((float)_random.NextDouble() - 0.5f), JumpAt = -1 };
            if (_random.Next(3) > 0) idea.JumpAt = Math.Max(0, steps - _random.Next(5, 45));
            return idea;
        }

        /// <summary>Plays the move through and rates where the ball goes.</summary>
        float Try(int me, Move move)
        {
            BlobState blob = _m.Blobs[me];
            BallState ball = _m.Ball;
            int hang = _m.Phase == Phase.Serve ? _path.Count : 0;       // a hanging ball: hit it or lose it
            for (int step = 0; step < _path.Count - _at; step++)
            {
                BlobSim.Step(_m.P, ref blob, new BlobInput { Move = Toward(blob.Pos.X, move.X), Jump = move.JumpAt >= 0 && step >= move.JumpAt });
                if (step >= hang) BallSim.Fly(_m.P, ref ball);
                bool hit = BallSim.Hit(_m.P, ref ball, blob);
                bool ground = BallSim.Bounce(_m.P, _m.Field, ref ball);
                BlobSim.Keep(_m.Field, ref blob);
                if (hit) return ground ? NeverGood : Rate(blob.Team, ball) - step * 0.002f;
                if (ground) break;
            }
            return NeverGood;
        }

        /// <summary>After the touch: an attack is good if the others can hardly get there, a pass is good if a mate can smash it.</summary>
        float Rate(int team, BallState ball)
        {
            float high = BlobSim.Height + _m.P[P.BallRadius], close = _m.P[P.BallRadius] + Field.NetRadius;
            float edge = _m.P[P.NetHeight] - Field.NetRadius + close, safe = 0;
            int steps = 0;
            bool falling = false;
            do
            {
                BallSim.Fly(_m.P, ref ball);
                if (Math.Abs(ball.Pos.X) < close && ball.Pos.Y < edge + 0.25f) safe = -1.5f;     // too close to the net
                if (BallSim.Bounce(_m.P, _m.Field, ref ball)) { falling = true; break; }
                steps++;
                falling = ball.Vel.Y < 0 && ball.Pos.Y < high;
            } while (!falling && steps < LongestFlight);

            if (Field.SideOf(ball.Pos.X) == team)
            {
                if (_m.Touches[team] + 1 >= _m.P[P.Touches]) return NeverGood / 2f;     // the next touch would be a mistake
                float fromNet = Math.Abs(ball.Pos.X);
                float value = 1f + Math.Min(1f, steps * BlobSim.StepTime);
                return value + (fromNet > 1.2f && fromNet < 4f ? 1f : 0f);
            }

            float nearest = float.MaxValue;
            foreach (BlobState b in _m.Blobs) if (b.Team != team) nearest = Math.Min(nearest, Math.Abs(b.Pos.X - ball.Pos.X));
            float spare = steps * BlobSim.StepTime * _m.P[P.RunSpeed] - nearest;        // way the nearest opponent has left over
            return 3f - 0.5f * M.Clamp(spare, -2f, 8f) + safe;
        }

        /// <summary>Where to stand without the ball. If a mate takes it, closer to that one: so more of them get to touch it.</summary>
        float Waiting(int me)
        {
            float home = Home(me);
            if (_side != _m.Blobs[me].Team) return home;
            float way = _meet - home, far = Math.Abs(way);
            // Too close would mean that two touch the ball at once.
            return home + Math.Sign(way) * M.Clamp(far - Room, 0, Follow * far);
        }

        /// <summary>The places at the start: mates spread evenly over their half.</summary>
        float Home(int me)
        {
            int count = 0, place = 0;
            for (int i = 0; i < _m.Blobs.Length; i++)
            {
                if (_m.Blobs[i].Team != _m.Blobs[me].Team) continue;
                if (i < me) place++;
                count++;
            }
            return _m.Field.Middle(_m.Blobs[me].Team) * (2 * place + 1) / count;
        }

        /// <summary>A blob always runs at full speed, so it stops as soon as another step would not bring it closer.</summary>
        int Toward(float from, float to)
        {
            float way = to - from, half = _m.P[P.RunSpeed] * BlobSim.StepTime / 2f;
            return way > half ? 1 : way < -half ? -1 : 0;
        }

        float Gauss()
        {
            double u = 1.0 - _random.NextDouble(), v = _random.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * v));
        }
    }
}
