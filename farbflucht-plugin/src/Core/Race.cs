using System;
using System.Linq;

namespace Farbflucht.Core
{
    public enum Phase : byte { Countdown, Running, Result, Over }
    public enum Ending : byte { None, Trophy, Nobody, TimeUp }

    public struct Keys { public double Dir; public bool Jump; }

    /// <summary>What the picture needs to know. The host has the race itself, everybody else a copy of it.</summary>
    public interface IRace
    {
        Runner[] Runners { get; }
        Phase Phase { get; }
        Ending Ending { get; }
        int Round { get; }
        int Rounds { get; }
        int Winner { get; }
        double Left { get; }
        double Time { get; }
        double Wait { get; }
        Front Front { get; }
        /// Where a figure is to be shown. For players of other machines a little further than their last message.
        void Seen(int i, out double x, out double y);
    }

    /// <summary>Several rounds on one course: boxes, countdown, race, result. Knows nothing about the game.
    /// Runs on the host only. Players of other machines compute their own figure and report it, the host decides about the picture and the trophy.</summary>
    public sealed class Race : IRace
    {
        /// Steps. Without a report for this long a player is out for the round (no plugin, connection gone).
        public const int Silence = 180;
        /// Steps. The trophy waits at most this long for the reports of the others.
        public const int Patience = 30;
        const double Level = .001;                   // messages carry shorter numbers, so equal is only nearly equal

        public const double CountdownSeconds = 2.0, ResultSeconds = 3.4;      // 3, 2, 1 and GO with half a second each

        public readonly Sim Sim;
        public readonly int Count;
        public Runner[] Runners { get; }
        public readonly double[] Reach;              // furthest x of this round, also of those who are out
        public readonly int[] Points, RoundPoints;
        public readonly Bot[] Bots;                  // null = somebody holds the keys
        public Phase Phase { get; private set; }
        public Ending Ending { get; private set; }
        public int Round { get; private set; }       // from 1
        public int Winner { get; private set; } = -1;
        public double Left { get; private set; }
        /// Steps since GO. The clock of the colours.
        public int Tick { get; private set; }
        /// Seconds left in the countdown or the result.
        public double Wait { get; private set; }
        public double Time => Tick * Sim.Dt;
        public int Rounds => (int)Math.Round(Sim.Par[P.Rounds]);
        public Front Front => Phase == Phase.Countdown ? Front.Waiting : Front.At(Time, Sim.Par);

        readonly bool[] _isBot, _gone, _remote;
        readonly Runner[] _shown;                    // of others: from the last report on by guessing
        readonly int[] _age, _heard, _goalTick; readonly double[] _goalX;    // steps since the last report; clock of the last report; touched the trophy at (-1 = not)
        int _touched;                                // steps since the first report of a touch
        readonly int _seed;

        public Race(Sim sim, int count, bool[] isBot, int seed, bool[] remote = null)
        {
            if (count < 1 || count > Track.Boxes) throw new ArgumentOutOfRangeException(nameof(count));
            Sim = sim; Count = count; _isBot = isBot; _gone = new bool[count]; _remote = remote ?? new bool[count]; _seed = seed;
            Runners = new Runner[count]; Reach = new double[count]; Points = new int[count]; RoundPoints = new int[count]; Bots = new Bot[count];
            _shown = new Runner[count]; _age = new int[count]; _heard = new int[count]; _goalTick = new int[count]; _goalX = new double[count];
            NextRound();
        }

        void NextRound()
        {
            Round++; Phase = Phase.Countdown; Ending = Ending.None; Winner = -1; Left = 0; Tick = 0; Wait = CountdownSeconds; _touched = 0;
            for (int i = 0; i < Count; i++)
            {
                // Everybody gets another box each round: the lowest one is the shortest way.
                Runners[i] = Runner.InBox(i + (Round - 1) * 3, 0); Reach[i] = Track.StartX; RoundPoints[i] = 0; _age[i] = 0; _heard[i] = _goalTick[i] = -1;
                if (_gone[i]) { Runners[i].Alive = false; Reach[i] = 0; }
                _shown[i] = Runners[i];
                Bots[i] = _isBot[i] ? new Bot(_seed + 1000 * Round + i, Vary(Sim.Par, _seed + i), 0) : null;
            }
        }

        /// <summary>Starts without a countdown. For the first round: there the game has already counted down itself.</summary>
        public void Go() { if (Phase == Phase.Countdown) { Phase = Phase.Running; Wait = 0; } }

        /// <summary>Somebody has left the game. The place stays empty.</summary>
        public void Leave(int i) { _gone[i] = true; Runners[i].Alive = false; }

        /// <summary>A player of another machine has left and the game goes on with a bot in his place. From now on this machine moves the figure.</summary>
        public void TakeOver(int i)
        {
            if (!_remote[i]) return;
            _remote[i] = false; _isBot[i] = true;
            Runners[i].LastGround = Time; Runners[i].Wanted = -9;            // the clock of the other machine was a little behind
            Bots[i] = new Bot(_seed + 1000 * Round + i, Vary(Sim.Par, _seed + i), Time);
        }

        public bool IsRemote(int i) => _remote[i];

        /// <summary>Report of a player on another machine about his own figure. His word counts for his movement and for being out.</summary>
        public void Hear(int i, int round, in Report r)
        {
            if (!_remote[i] || _gone[i] || round != Round || Phase != Phase.Running) return;
            if (r.Tick <= _heard[i] && r.Tick > _heard[i] - Guest.Jump) return;      // late. Much older means that his clock was set back
            if (!Runners[i].Alive && _heard[i] >= 0) return;                 // out stays out until the next round
            _heard[i] = r.Tick; _age[i] = 0;
            ref var me = ref Runners[i]; me.X = r.X; me.Y = r.Y; me.Vx = r.Vx; me.Vy = r.Vy; me.Grounded = r.Grounded; me.Alive = r.Alive; _shown[i] = me;
            if (r.Alive) Reach[i] = Math.Max(Reach[i], r.X);
            if (r.GoalTick >= 0 && _goalTick[i] < 0) { _goalTick[i] = r.GoalTick; _goalX[i] = r.GoalX; }
        }

        public void Seen(int i, out double x, out double y) { var r = _remote[i] ? _shown[i] : Runners[i]; x = r.X; y = r.Y; }


        /// Every bot is a little different: reaction and slips within a fifth of the setting.
        static Params Vary(Params p, int seed)
        {
            var rnd = new Random(seed); var v = new Params();
            for (int i = 0; i < (int)P.Count; i++) v[(P)i] = p[(P)i];
            v[P.BotReaction] *= .8 + .4 * rnd.NextDouble(); v[P.BotSlip] *= .8 + .4 * rnd.NextDouble();
            return v;
        }

        /// <param name="keys">for everybody who is not a bot</param>
        public void Step(Keys[] keys)
        {
            switch (Phase)
            {
                case Phase.Countdown: if ((Wait -= Sim.Dt) <= 1e-9) { Phase = Phase.Running; Wait = 0; } return;
                case Phase.Result: if ((Wait -= Sim.Dt) <= 1e-9) { if (Round >= Rounds) Phase = Phase.Over; else NextRound(); } return;
                case Phase.Over: return;
            }
            double t = Time, lead = Lead(); var front = Front.At(t, Sim.Par);
            for (int i = 0; i < Count; i++)
            {
                if (!Runners[i].Alive) continue;
                if (_remote[i]) { if (++_age[i] > Silence) Runners[i].Alive = false; else if (_age[i] <= Sim.GuessFor) Sim.Guess(ref _shown[i], t, front, Left); continue; }
                var k = keys[i];
                if (Bots[i] != null) Bots[i].Think(Sim, Runners[i], t, Left, lead, out k.Dir, out k.Jump);
                Sim.Step(ref Runners[i], k.Dir, k.Jump, t, front, Left);
                if (!Runners[i].Alive) continue;
                Reach[i] = Math.Max(Reach[i], Runners[i].X);
                if (_goalTick[i] < 0 && Runners[i].X >= Sim.Track.Goal) { _goalTick[i] = Tick; _goalX[i] = Runners[i].X; }
            }
            Tick++;
            lead = Lead();
            if (lead > double.MinValue) Left = Sim.Follow(Left, lead);
            int first = First();
            if (first >= 0) { if (Settled(first) || ++_touched > Patience) { Winner = first; Finish(Ending.Trophy); } }
            else if (lead == double.MinValue) Finish(Ending.Nobody);
            else if (Time >= Sim.Par[P.RoundSeconds]) Finish(Ending.TimeUp);
        }

        /// Who touched the trophy first, by the clock everybody counts from GO. In the same step the one further ahead wins. Exactly level (happens
        /// to people who run without a mistake): the one with the higher box, he had the longer way, and the boxes change every round.
        int First()
        {
            int best = -1;
            for (int i = 0; i < Count; i++)
                if (_goalTick[i] >= 0 && !_gone[i] && (best < 0 || Before(i, best))) best = i;
            return best;
        }

        bool Before(int a, int b)
        {
            if (_goalTick[a] != _goalTick[b]) return _goalTick[a] < _goalTick[b];
            double ahead = _goalX[a] - _goalX[b];
            return Math.Abs(ahead) > Level ? ahead > 0 : Box(a) > Box(b);
        }

        int Box(int i) => (i + (Round - 1) * 3) % Track.Boxes;

        /// Nobody can have been earlier any more: everybody still running has reported beyond that moment.
        bool Settled(int first)
        {
            for (int i = 0; i < Count; i++) if (_remote[i] && Runners[i].Alive && _goalTick[i] < 0 && _heard[i] <= _goalTick[first]) return false;     // what happened in step n is in the report of n + 1
            return true;
        }

        /// <summary>Everything the others need, for a message.</summary>
        public void Fill(Snap s, byte game, ushort seq, System.Collections.Generic.IList<short> ids)
        {
            s.Game = game; s.Seq = seq; s.Round = (byte)Round; s.Phase = Phase; s.Ending = Ending; s.Tick = Tick; s.Winner = Winner; s.Wait = Wait; s.Left = Left; s.Figures.Clear();
            for (int i = 0; i < Count; i++)
            {
                var r = Runners[i];
                s.Figures.Add(new Report { Id = ids[i], Alive = r.Alive, Grounded = r.Grounded, X = r.X, Y = r.Y, Vx = r.Vx, Vy = r.Vy });
            }
        }

        double Lead()
        {
            double lead = double.MinValue;
            foreach (var r in Runners) if (r.Alive && r.X > lead) lead = r.X;
            return lead;
        }

        void Finish(Ending how)
        {
            Ending = how; Phase = Phase.Result; Wait = ResultSeconds;
            if (Winner >= 0) RoundPoints[Winner] = (int)Sim.Par[P.PointsTrophy];
            // The two who came furthest of the rest. Equally far counts equally much.
            var rest = Enumerable.Range(0, Count).Where(i => i != Winner && !_gone[i]).ToArray();
            var prizes = new[] { (int)Sim.Par[P.PointsSecond], (int)Sim.Par[P.PointsThird] };
            foreach (int i in rest) { int ahead = rest.Count(o => Reach[o] > Reach[i]); if (ahead < prizes.Length) RoundPoints[i] = prizes[ahead]; }
            for (int i = 0; i < Count; i++) Points[i] += RoundPoints[i];
        }
    }
}
