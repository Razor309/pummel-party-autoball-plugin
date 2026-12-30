using System;
using System.Collections.Generic;

namespace Farbflucht.Core
{
    /// <summary>What there is to hear and to see since the last step. Read from the race alone, so host and guests notice the same, also for figures of other machines.</summary>
    public sealed class Cues
    {
        public readonly List<(Tone Tone, float Loud)> Heard = new List<(Tone, float)>();
        /// Figures that came down hard just now; that jumped in the air; those that have just left the race.
        public readonly List<int> Landed = new List<int>(), Leapt = new List<int>(), Left = new List<int>();
        const float Others = .3f;                    // eight figures jump and slap all the time, one's own must stand out

        readonly Runner[] _was; int _round, _peeked = -1, _swept = -1, _count; Phase _phase = Phase.Countdown;

        public Cues(int figures) { _was = new Runner[figures]; }

        /// <param name="own">figures played by somebody at this machine</param>
        public void Update(IRace race, Func<int, bool> own)
        {
            Heard.Clear(); Landed.Clear(); Leapt.Clear(); Left.Clear();
            var p = race.Par; bool cut = race.Round != _round; if (cut) { _round = race.Round; _peeked = _swept = -1; _count = 4; _phase = Phase.Countdown; }
            if (race.Phase == Phase.Countdown && race.Round > 1)
            {
                int n = Math.Max(1, Math.Min(3, (int)Math.Ceiling(race.Wait / Race.CountdownSeconds * 3)));
                if (n < _count) { _count = n; Heard.Add((Tone.Count3, .6f)); }
            }
            if (race.Phase >= Phase.Running && _phase == Phase.Countdown && race.Phase != Phase.Over) Heard.Add((Tone.Go, .6f));
            if (race.Phase == Phase.Result && _phase != Phase.Result) Heard.Add(race.Winner >= 0 ? (Tone.Trophy, .8f) : (Tone.Nobody, .7f));
            _phase = race.Phase;
            if (race.Phase == Phase.Running)
            {
                // Counted, not compared with the clock: a guest's clock may be set by some steps.
                double beat = p[P.Beat]; int peek = (int)Math.Floor(race.Time / beat), sweep = (int)Math.Floor((race.Time - p[P.PeekTime] - p[P.BackTime]) / beat);
                if (peek > _peeked) { _peeked = peek; Heard.Add((Tone.Peek, .5f)); }
                if (sweep > _swept) { _swept = sweep; if (race.Time > .2) Heard.Add((Tone.Sweep, .55f)); }
            }
            for (int i = 0; i < _was.Length; i++)
            {
                var was = _was[i]; var r = race.Runners[i]; _was[i] = r; if (cut) continue;
                float loud = own(i) ? 1 : Others;
                if (was.Alive && !r.Alive) { if (race.Phase != Phase.Countdown) { Left.Add(i); Heard.Add((Tone.Out, .8f * (own(i) ? 1 : .55f))); } continue; }
                if (!r.Alive) continue;
                bool slaps = r.SlapNo != was.SlapNo && r.Slap != Slap.None, hit = r.HitNo != was.HitNo;
                if (slaps) Heard.Add((r.Slap == Slap.Up ? Tone.Up : r.Slap == Slap.Down ? Tone.Down : Tone.Side, .6f * loud));
                if (hit) Heard.Add((Tone.Hit, .8f * Math.Max(loud, .45f)));
                else if (r.Vy - was.Vy > 6 && r.Vy > 9 && r.Stun == 0 && !(r.Slap == Slap.Up && r.SlapStep <= 4))
                {
                    if (!was.Grounded) Leapt.Add(i);
                    Heard.Add((was.Grounded ? Tone.Jump : Tone.Double, .45f * loud));
                }
                if (r.Grounded && !was.Grounded && was.Vy < -14) { Landed.Add(i); Heard.Add((Tone.Land, .4f * loud)); }
            }
        }
    }
}
