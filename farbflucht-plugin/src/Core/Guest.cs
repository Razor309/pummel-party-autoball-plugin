using System;
using System.Collections.Generic;

namespace Farbflucht.Core
{
    /// <summary>The race on a machine that is not the host. Its own figures are computed here, so keys answer at once and nobody falls from a bar he still sees.
    /// Picture, rounds and winner come from the host. The clock runs behind the host's by the time a message takes: what arrives then fits exactly to what is shown.</summary>
    public sealed class Guest : IRace
    {
        const int Window = 20;                       // reports of the host that are compared before the clock is corrected
        public const int Jump = 30;                  // steps. A larger difference is not caught up step by step
        const int Ahead = 7;                         // steps the picture goes on without news. A hit can stop the first one at once, and it never runs back
        const int Alone = 90;                        // steps without the host. Then everything stands still until he is back
        const int Late = 6;                          // steps with only far too old messages. A line that was blocked delivers them all at once, a host who hung goes on like that

        public readonly Sim Sim;
        public readonly byte Game;
        public readonly short[] Ids;
        public Runner[] Runners { get; }
        public Phase Phase { get; private set; }
        public Ending Ending { get; private set; }
        public int Round { get; private set; }
        public int Winner { get; private set; } = -1;
        public double Left { get; private set; }
        public int Tick { get; private set; }
        public double Wait { get; private set; } = Race.CountdownSeconds;
        public double Time => Tick * Sim.Dt;
        public Params Par => Sim.Par;
        public bool Waiting => Phase == Phase.Running && (_silent > Alone || _still > 0);
        /// For the log: longest time of this round without news from the host, in steps.
        public int Gap { get; private set; }
        public int Rounds => (int)Math.Round(Sim.Par[P.Rounds]);
        public Front Front => Phase == Phase.Countdown ? Front.Waiting : Front.At(Time, Sim.Par);
        /// For the log: corrections of the clock in steps.
        public int Corrected { get; private set; }

        readonly bool[] _own;
        readonly Runner[] _shown;                    // of others: from the last message on by guessing
        readonly int[] _age, _goalTick; readonly double[] _goalX;
        bool _any; ushort _seq;
        int _compared, _ahead = int.MinValue, _owed, _sinceExtra, _silent;     // owed > 0: steps to catch up, < 0: steps to wait
        int _late, _still; bool _old;                // steps with old messages in a row; steps to stand still; the message of this step was old
        double _hostLeft, _hostSpeed; int _hostTick;

        public Guest(Track track, Params p, byte game, short[] ids, bool[] own)
        {
            Sim = new Sim(track, p); Game = game; Ids = ids; _own = own; int n = ids.Length;
            Runners = new Runner[n]; _shown = new Runner[n]; _age = new int[n]; _goalTick = new int[n]; _goalX = new double[n];
            Begin(1);
        }

        public bool Owns(int i) => _own[i];
        /// The game has created the player object of this machine a little later than the message came.
        public void Own(int i) => _own[i] = true;

        void Begin(int round)
        {
            Round = round; Phase = Phase.Countdown; Ending = Ending.None; Winner = -1; Left = _hostLeft = _hostSpeed = 0; Tick = _hostTick = 0; Wait = Race.CountdownSeconds;
            _compared = _owed = _late = _still = Gap = 0; _ahead = int.MinValue; _old = false;
            for (int i = 0; i < Runners.Length; i++) { Runners[i] = _shown[i] = Runner.InBox(i + (round - 1) * 3, 0); _age[i] = 0; _goalTick[i] = -1; }
        }

        // ---------------------------------------------------------------- from the host

        public void Hear(Snap s)
        {
            if (s.Game != Game || s.Figures.Count != Ids.Length || _any && (short)(s.Seq - _seq) <= 0) return;
            _any = true; _seq = s.Seq; _silent = 0;
            if (s.Round != Round) Begin(s.Round);

            if (s.Phase == Phase.Countdown) { if (Phase == Phase.Countdown) Wait = Math.Min(Wait, s.Wait); }
            else if (s.Phase == Phase.Running)
            {
                if (Phase == Phase.Countdown) { Phase = Phase.Running; Wait = 0; SetClock(s.Tick); }
                else if (Phase == Phase.Running) Compare(s.Tick);
            }
            else
            {
                if (Phase < Phase.Result) Tick = s.Tick;             // the last picture of the host
                Phase = s.Phase; Ending = s.Ending; Winner = s.Winner; Wait = s.Wait;
            }

            if (s.Tick > _hostTick) { _hostSpeed = Math.Max(0, Math.Min(Sim.Par[P.CamSpeed] * Sim.Dt, (s.Left - _hostLeft) / (s.Tick - _hostTick))); }
            _hostLeft = s.Left; _hostTick = s.Tick;

            for (int i = 0; i < Ids.Length; i++)
            {
                var f = s.Figures[i];
                if (_own[i])
                {
                    ref var me = ref Runners[i];
                    if (!f.Alive && s.Phase == Phase.Running) me.Alive = false;      // the host has not heard from us for too long
                    if (f.HitNo != me.HitNo) { me.HitNo = f.HitNo; me.HitHow = f.HitHow; if (me.Alive && Phase == Phase.Running) Sim.Hit(ref me, f.HitHow); }
                    continue;
                }
                ref var r = ref Runners[i]; f.To(ref r); r.HitNo = f.HitNo; r.HitHow = f.HitHow; _age[i] = 0; _shown[i] = r;
            }
        }

        /// The least delayed message of a while tells how the clocks really stand to each other. All later ones were only held up on the way.
        void Compare(int host)
        {
            int ahead = host - Tick; _old = ahead < -Jump;
            if (_old) return;                                        // the clock never runs back: see Overtaken
            _late = 0;
            if (ahead > Jump) { SetClock(host); return; }
            _ahead = Math.Max(_ahead, host - Tick);
            if (++_compared < Window) return;
            if (Math.Abs(_ahead) >= 2) { _owed = _ahead; Corrected += Math.Abs(_ahead); }
            _compared = 0; _ahead = int.MinValue;
        }

        /// The host has hung and is far behind. Turning the clock back would take away bars somebody is standing on, so everything waits for him.
        bool Overtaken()
        {
            if (_old && _still == 0 && ++_late >= Late) { _still = Tick - _hostTick; Corrected += _still; _late = 0; }
            _old = false;
            if (_still == 0) return false;
            _still--; _compared = _owed = 0; _ahead = int.MinValue; return true;
        }

        void SetClock(int tick)
        {
            double by = (tick - Tick) * Sim.Dt; Corrected += Math.Abs(tick - Tick);
            for (int i = 0; i < Runners.Length; i++) { Runners[i].LastGround += by; Runners[i].Wanted += by; _goalTick[i] = Math.Min(_goalTick[i], tick); }
            Tick = tick; _compared = _owed = 0; _ahead = int.MinValue;
        }

        // ---------------------------------------------------------------- one step

        /// <param name="keys">for the figures of this machine. Asked only when a step is really computed, so no press gets lost</param>
        public void Step(Func<int, Keys> keys)
        {
            if (Phase == Phase.Countdown)
            {
                // The host starts the first round when his game does. From the second round on everybody counts down alone, corrected by the host.
                if (_any && Round > 1 && (Wait -= Sim.Dt) <= 1e-9) { Phase = Phase.Running; Wait = 0; }
                return;
            }
            if (Phase != Phase.Running) return;
            Gap = Math.Max(Gap, ++_silent); if (_silent > Alone) return;
            if (Overtaken()) return;
            _sinceExtra++;
            if (_owed < 0 && _sinceExtra >= 3) { _owed++; _sinceExtra = 0; _compared = 0; _ahead = int.MinValue; return; }
            One(keys);
            if (_owed > 0 && _sinceExtra >= 3) { _owed--; _sinceExtra = 0; _compared = 0; _ahead = int.MinValue; One(keys); }
        }

        void One(Func<int, Keys> keys)
        {
            double t = Time; var front = Front.At(t, Sim.Par);
            for (int i = 0; i < Runners.Length; i++)
            {
                if (!_own[i]) { if (++_age[i] <= Sim.GuessFor) Sim.Guess(ref _shown[i], t, front, Left); continue; }
                if (!Runners[i].Alive) continue;
                var k = keys(i); Sim.Step(ref Runners[i], k.Dir, k.Jump, t, front, Left, k.Slap);
                if (Runners[i].Alive && _goalTick[i] < 0 && Runners[i].X >= Sim.Track.Goal) { _goalTick[i] = Tick; _goalX[i] = Runners[i].X; }
            }
            Tick++;
            // Glides after the picture of the host, never backwards and never much faster than it can run.
            double want = _hostLeft + _hostSpeed * Math.Max(0, Math.Min(Ahead, Tick - _hostTick));
            Left += Math.Max(0, Math.Min(Sim.Par[P.CamSpeed] * Sim.Dt * 1.5, want - Left));
        }

        public void Seen(int i, out double x, out double y) { var r = _own[i] ? Runners[i] : _shown[i]; x = r.X; y = r.Y; }

        /// <summary>What this machine tells the host. Also when out: the message about it could have been lost.</summary>
        public void Report(List<Report> into)
        {
            into.Clear();
            for (int i = 0; i < Ids.Length; i++)
                if (_own[i])
                {
                    var r = Core.Report.Of(Ids[i], Runners[i]); r.Tick = Tick; r.GoalTick = Math.Min(_goalTick[i], Tick); r.GoalX = _goalX[i];
                    into.Add(r);
                }
        }
    }
}
