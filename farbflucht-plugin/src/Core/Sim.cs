using System;

namespace Farbflucht.Core
{
    /// <summary>State of the background: left of the front it has the new colour, right of it still the old one.</summary>
    public struct Front
    {
        public Hue Old, New;
        /// Where the front stands, as a share of the picture. Large = everything has the new colour.
        public double Share;
        /// The same for collisions. Differs only if bars shall not vanish yet while the colour peeks out.
        public double SolidShare;
        const double Through = 9;

        public static Front At(double t, Params p)
        {
            double beat = p[P.Beat]; int k = (int)Math.Floor(t / beat);
            double a = t - k * beat, peek = p[P.PeekTime], back = peek + p[P.BackTime], end = back + p[P.SweepTime], wide = p[P.PeekWide], rest = p[P.BackWide];
            var f = new Front { Old = (Hue)(k % 4), New = (Hue)((k + 1) % 4) };
            f.Share = a < peek ? a / peek * wide : a < back ? wide - (wide - rest) * (a - peek) / p[P.BackTime] : a < end ? rest + (1 - rest) * (a - back) / p[P.SweepTime] : Through;
            f.SolidShare = p[P.PeekOpens] > 0.5 || a >= back ? f.Share : 0;
            return f;
        }

        /// Before the start everything is in the first colour.
        public static Front Waiting => new Front { Old = Hue.Green, New = Hue.Purple };
        public Hue At(double x, double left) => x < left + SolidShare * Sim.Width ? New : Old;
    }

    public struct Runner
    {
        public double X, Y, Vx, Vy;                  // Y = soles
        public bool Grounded, Alive;
        public byte Jumps;                           // used since the last floor
        public double LastGround, Wanted;            // times: last floor contact, last press that has not become a jump yet

        public static Runner InBox(int box, double t) => new Runner { X = Track.StartX, Y = Track.BoxFloor(box), Grounded = true, Alive = true, LastGround = t, Wanted = -9 };
    }

    /// <summary>One step of one figure. Everything is computed from the state and the keys alone, so bots can think ahead with it.</summary>
    public sealed class Sim
    {
        public const double Dt = 1.0 / 60, Width = 34, Height = 19, Tall = 1.75, Half = .4, RightEdge = .8;

        public readonly Track Track;
        public readonly Params Par;
        readonly double _run, _ground, _air, _gravity, _jump, _fall, _coyote, _buffer, _cam, _lead, _behind, _below;

        public Sim(Track track, Params p)
        {
            Track = track; Par = p;
            _run = p[P.Run]; _ground = p[P.GroundAccel]; _air = p[P.AirAccel]; _gravity = p[P.Gravity]; _jump = p[P.JumpSpeed]; _fall = p[P.FallMax];
            _coyote = p[P.Coyote]; _buffer = p[P.JumpBuffer]; _cam = p[P.CamSpeed]; _lead = p[P.CamLead]; _behind = p[P.BehindOut]; _below = p[P.BelowOut];
        }

        /// <param name="dir">-1 to 1</param>
        /// <param name="jump">pressed in this very step</param>
        /// <param name="left">left edge of the picture</param>
        public void Step(ref Runner r, double dir, bool jump, double t, in Front front, double left)
        {
            if (!r.Alive) return;
            double a = (r.Grounded ? _ground : _air) * Dt, dv = dir * _run - r.Vx, x = r.X, y = r.Y;
            double vx = r.Vx + (dv < -a ? -a : dv > a ? a : dv), vy = r.Vy;

            int jumps = r.Grounded ? 0 : r.Jumps == 0 && t - r.LastGround > _coyote ? 1 : r.Jumps;
            bool early = !jump && r.Wanted >= 0 && t - r.Wanted <= _buffer, leaps = (jump || early) && jumps < 2;
            if (leaps) { vy = _jump; jumps++; r.Wanted = -9; }
            else if (jump) r.Wanted = t;
            vy = r.Grounded && !leaps ? -1 : Math.Max(vy - _gravity * Dt, -_fall);
            double nx = x + vx * Dt, ny = y + vy * Dt;

            double edge = left + Width - RightEdge;
            if (nx > edge) { nx = Math.Max(x, edge); vx = Math.Min(vx, _cam); }

            // The colour where the figure stands decides. A part it is already inside of does not hold it.
            var hidden = front.At(x, left);
            var parts = Track.Parts; var near = Track.Near(x);
            bool wall = false;
            foreach (int i in near)
            {
                ref var q = ref parts[i];
                if (q.Hue != hidden && y + Tall > q.Y0 + 1e-4 && y < q.Y1 - 1e-4 && nx + Half > q.X0 && nx - Half < q.X1 && !(x + Half > q.X0 && x - Half < q.X1)) { wall = true; break; }
            }
            if (wall) { nx = x; vx = 0; }

            double top = double.MinValue, roof = double.MaxValue;
            foreach (int i in near)
            {
                ref var q = ref parts[i];
                if (q.Hue == hidden || nx + Half <= q.X0 || nx - Half >= q.X1) continue;
                if (x + Half > q.X0 && x - Half < q.X1 && y + Tall > q.Y0 + 1e-4 && y < q.Y1 - 1e-4) continue;
                if (vy <= 0) { if (y >= q.Y1 - 1e-3 && ny <= q.Y1 && q.Y1 > top) top = q.Y1; }
                else if (y + Tall <= q.Y0 + 1e-3 && ny + Tall > q.Y0 && q.Y0 < roof) roof = q.Y0;
            }
            bool lands = top > double.MinValue;
            if (lands) { ny = top; vy = 0; r.LastGround = t; }
            else if (roof < double.MaxValue) { ny = roof - Tall; vy = 0; }

            r.X = nx; r.Y = ny; r.Vx = vx; r.Vy = vy; r.Grounded = lands; r.Jumps = (byte)jumps;
            r.Alive = ny > -_below && nx > left - _behind;
        }

        /// <summary>A figure of another machine between two messages: it goes on as it was going, over floors and down edges, but it never dies of a guess.</summary>
        public void Guess(ref Runner r, double t, in Front front, double left)
        {
            if (!r.Alive) return;
            var next = r; next.Jumps = 2; next.Wanted = -9;
            Step(ref next, Math.Max(-1, Math.Min(1, r.Vx / _run)), false, t, front, left);
            if (next.Alive) r = next;
        }

        /// Steps. Without news for longer the figure stands still.
        public const int GuessFor = 8;

        /// <summary>The picture follows the first one, never backwards and never faster than its limit.</summary>
        public double Follow(double left, double lead)
            => left + Math.Max(0, Math.Min(_cam * Dt, Math.Min(lead - _lead * Width, Track.End - Width) - left));
    }
}
