using System;

namespace Farbflucht.Core
{
    /// <summary>Plays random key sequences in its head and takes the best one. While it thinks, it still follows its old plan for the length of
    /// its reaction time. The thinking is spread over exactly these steps, so no single picture has to carry all of it.</summary>
    public sealed class Bot
    {
        public const int Ahead = 90, Tries = 160;
        const int ThinkSteps = 12;

        readonly Random _rnd, _fist;                 // two of them, so slaps do not change what a bot thinks about its way
        readonly int _delay;
        readonly double _slip;
        sbyte[] _dir = new sbyte[Ahead], _bestDir = new sbyte[Ahead]; bool[] _jump = new bool[Ahead], _bestJump = new bool[Ahead];
        readonly sbyte[] _tryDir = new sbyte[Ahead]; readonly bool[] _tryJump = new bool[Ahead];
        readonly Front[] _fronts = new Front[Ahead]; readonly double[] _lefts = new double[Ahead];
        int _at, _tried = -1, _pick;                 // _tried < 0: not thinking
        int _thoughtSteps;
        double _next, _best, _from, _calm;           // _calm: no slap before
        readonly double _pause, _react;
        Runner _start;

        public Bot(int seed, Params p, double t)
        {
            _rnd = new Random(seed); _fist = new Random(seed ^ 0x5A5A); _pause = p[P.BotSlapPause]; _react = p[P.BotReaction]; _calm = t + _pause * _fist.NextDouble();
            _delay = Math.Min(Ahead - 1, (int)(p[P.BotReaction] / Sim.Dt + 1e-6)); _slip = p[P.BotSlip];
            _next = t + .1 + .35 * _rnd.NextDouble();         // stands still until the first plan is ready
        }

        /// <summary>Keys for this step. Call once per step.</summary>
        public void Think(Sim sim, in Runner me, double t, double left, double lead, out double dir, out bool jump)
        {
            if (_tried < 0 && t >= _next) Begin(sim, me, t, left, lead);
            if (_tried >= 0)
            {
                int n = Math.Max(1, Math.Min(_delay, ThinkSteps));
                for (int todo = (Tries + n - 1) / n; todo > 0 && _tried < Tries; todo--) Try(sim);
                _thoughtSteps++;
                if (_tried == Tries) Take();
            }
            dir = _at < Ahead ? _dir[_at] : 1;
            jump = _at < Ahead && _jump[_at]; _at++;
        }

        /// <summary>It has been thrown off its way: think anew at once.</summary>
        public void Startle() { _tried = -1; _next = 0; }

        /// <summary>Slaps somebody who is close enough, if it would survive that itself. Call after Think.</summary>
        public Slap Strike(Sim sim, IRace race, int me, in Keys keys, double lead)
        {
            double t = race.Time; var r = race.Runners[me];
            if (_pause <= 0 || t < _calm || r.Stun > 0 || r.Rest > 0 || r.Slap != Slap.None) return Slap.None;
            int face = keys.Dir != 0 ? Math.Sign(keys.Dir) : r.Face; var how = Slap.None;
            for (int o = 0; o < race.Runners.Length && how == Slap.None; o++)
            {
                if (o == me || !race.Runners[o].Alive) continue;
                race.Seen(o, out double x, out double y);
                if (Sim.Reaches(Slap.Side, face, r.X, r.Y, x, y)) how = Slap.Side;
                else if (!r.Grounded && y < r.Y - .3 && Sim.Reaches(Slap.Down, face, r.X, r.Y, x, y)) how = Slap.Down;
                else if (Sim.Reaches(Slap.Up, face, r.X, r.Y, x, y)) how = Slap.Up;
            }
            if (how == Slap.None || _fist.NextDouble() > Sim.Dt / _react) return Slap.None;      // takes about its reaction time to notice
            if (!Survives(sim, r, keys, how, t, race.Left, lead)) { _calm = t + .3; return Slap.None; }
            _calm = t + _pause * (.6 + .8 * _fist.NextDouble()); Startle();
            return how;
        }

        /// Goes on with its plan for a second and looks whether the slap throws it into the abyss.
        bool Survives(Sim sim, Runner r, in Keys now, Slap how, double t, double left, double lead)
        {
            for (int q = 0; q < 60 && r.Alive; q++)
            {
                int o = _at - 1 + q; double at = t + q * Sim.Dt; var front = Front.At(at, sim.Par);
                if (q == 0) sim.Step(ref r, now.Dir, now.Jump, at, front, left, how);
                else sim.Step(ref r, o < Ahead ? _dir[o] : 1, o < Ahead && _jump[o], at, front, left);
                left = sim.Follow(left, lead);
            }
            return r.Alive && r.Y > -.5;
        }

        void Begin(Sim sim, in Runner me, double t, double left, double lead)
        {
            _tried = 0; _thoughtSteps = 0; _best = double.MinValue; _start = me; _from = t;
            _next = t + .3 + .15 * _rnd.NextDouble();
            _pick = _rnd.NextDouble() < _slip ? _rnd.Next(Tries) : -1;
            for (int q = 0; q < Ahead; q++) { _fronts[q] = Front.At(t + q * Sim.Dt, sim.Par); _lefts[q] = left; left = sim.Follow(left, lead); }
        }

        void Try(Sim sim)
        {
            sbyte Way() { double z = _rnd.NextDouble(); return (sbyte)(z < .15 ? -1 : z < .35 ? 0 : 1); }
            sbyte d0 = Way(), d1 = Way(), d2 = Way(); double c0 = _rnd.NextDouble() * Ahead, c1 = _rnd.NextDouble() * Ahead;
            if (c0 > c1) { double z = c0; c0 = c1; c1 = z; }
            if (_tried == 0) d0 = d1 = d2 = 1;
            for (int q = 0; q < Ahead; q++) { _tryDir[q] = q < c0 ? d0 : q < c1 ? d1 : d2; _tryJump[q] = false; }
            for (int k = 0; k < 4; k++) { int at = _rnd.Next(Ahead); if (_rnd.NextDouble() < .6) _tryJump[at] = true; }
            for (int q = 0; q < _delay; q++) { int o = _at - _thoughtSteps + q; _tryDir[q] = o < Ahead ? _dir[o] : (sbyte)1; _tryJump[q] = o < Ahead && _jump[o]; }

            var r = _start; bool mid = false;
            for (int q = 0; q < Ahead && r.Alive; q++)
            {
                sim.Step(ref r, _tryDir[q], _tryJump[q], _from + q * Sim.Dt, _fronts[q], _lefts[q]);
                if (q == Ahead - 13) mid = r.Grounded;
            }
            double score = Math.Min(r.X, sim.Track.Goal + 1) + (r.Grounded ? 3 : 0) + (mid ? 2 : 0) + .25 * Math.Min(r.Y, 6) + .6 * Normal() - (r.Alive ? 0 : 200);
            if (_pick >= 0) score = _tried == _pick ? 1 : 0;
            if (_tried == 0 || score > _best)
            {
                _best = score;
                Array.Copy(_tryDir, _bestDir, Ahead); Array.Copy(_tryJump, _bestJump, Ahead);
            }
            _tried++;
        }

        void Take()
        {
            var d = _dir; _dir = _bestDir; _bestDir = d; var j = _jump; _jump = _bestJump; _bestJump = j;
            _at = _thoughtSteps - 1; _tried = -1;
        }

        double Normal() => Math.Sqrt(-2 * Math.Log(1 - _rnd.NextDouble())) * Math.Cos(2 * Math.PI * _rnd.NextDouble());
    }
}
