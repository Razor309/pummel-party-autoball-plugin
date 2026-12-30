using System;

namespace Farbflucht.Core
{
    public enum Why : byte { Colour, Edge, Jump, Behind, Silent }

    /// <summary>Why a figure is out, for the log. Answers the one question that counts when several people play: did somebody fall from a bar he could still see?</summary>
    public struct Fall
    {
        public Why Why; public Hue Bar; public bool Hit; public double X, Time; public int Round;
        /// Colour only: steps the bar had already been gone when the figure lost its hold. 0 or 1 is normal. More means that the clock has jumped and he could not see it coming.
        public int Skipped;

        static readonly string[] Names = { "gruener", "lila", "oranger", "blauer", "schwarzer" };
        public override string ToString()
        {
            string how = Why == Why.Colour ? $"{Names[(int)Bar]} Balken von der Farbe verschluckt" + (Skipped > 1 ? $", UHR GESPRUNGEN (seit {Skipped} Schritten weg)" : "") : Why == Why.Edge ? "vom Rand gelaufen" : Why == Why.Jump ? Hit ? "weggeschlagen" : "Sprung verfehlt"
                : Why == Why.Behind ? "vom Bild ueberholt" : "Host hat zu lange nichts gehoert";
            return FormattableString.Invariant($"Runde {Round} nach {Time:0.0} s bei x {X:0}: {how}{(Hit && Why != Why.Jump ? ", kurz nach einem Treffer" : "")}");
        }
    }

    /// <summary>Watches one figure of this machine, step by step.</summary>
    public sealed class Falls
    {
        readonly Track _track; readonly Params _par;
        Runner _was; int _round; Why _why; Hue _bar; int _skipped, _hit = Long; bool _hitThen; double _left, _leftThen;     // the picture as the last step used it
        /// Bars that vanished under him, also when he saved himself, and how many of them without warning.
        public int Taken { get; private set; }
        public int Unseen { get; private set; }
        const int Long = 9999, Recently = 45;

        public Falls(Track track, Params par) { _track = track; _par = par; }

        /// <summary>Once after every step. True = it is out since this step.</summary>
        public bool Look(IRace race, int i, out Fall fall)
        {
            fall = default; var r = race.Runners[i]; var was = _was; _was = r; _leftThen = _left; _left = race.Left;
            if (race.Round != _round) { _round = race.Round; _hit = Long; _why = Why.Edge; return false; }
            if (r.HitNo != was.HitNo) _hit = 0; else if (_hit < Long) _hit++;
            if (!was.Alive) return false;
            if (was.Grounded && !r.Grounded) Leaves(race, was, r);
            // A second jump or a slap up is a new try, whatever began the flight.
            else if (!r.Grounded && r.Vy - was.Vy > 6 && r.HitNo == was.HitNo) { _why = Why.Jump; _hitThen = false; }
            if (r.HitNo != was.HitNo) _hitThen = true;
            if (r.Grounded) _hitThen = false;
            if (r.Alive) return false;
            bool behind = r.X <= race.Left - _par[P.BehindOut] + 1, below = r.Y <= -_par[P.BelowOut] + 1;
            fall = new Fall { Why = below ? _why : behind ? Why.Behind : Why.Silent, Bar = _bar, Skipped = _why == Why.Colour ? _skipped : 0, Hit = _hitThen && (below || behind), X = r.X, Time = race.Time, Round = race.Round };
            return true;
        }

        void Leaves(IRace race, in Runner was, in Runner now)
        {
            _hitThen = _hit < Recently && now.HitNo != was.HitNo;
            if (now.Vy > 0) { _why = Why.Jump; return; }
            _why = Why.Edge; double t = race.Time - Sim.Dt; var front = Front.At(t, _par);
            foreach (int k in _track.Near(was.X))
            {
                ref var q = ref _track.Parts[k];
                if (Math.Abs(q.Y1 - was.Y) > 1e-3 || was.X + Sim.Half <= q.X0 || was.X - Sim.Half >= q.X1 || front.At(was.X, was.Y, _leftThen) != q.Hue) continue;
                _why = Why.Colour; _bar = q.Hue; _skipped = 0;
                while (_skipped < 60 && t > Sim.Dt && Front.At(t -= Sim.Dt, _par).At(was.X, was.Y, _leftThen) == q.Hue) _skipped++;
                Taken++; if (_skipped > 1) Unseen++;
                return;
            }
        }
    }
}
