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
        /// How far the edge hangs back above and below its tip.
        public double Kink;
        const double Through = 9;

        public static Front At(double t, Params p)
        {
            double beat = p[P.Beat]; int k = (int)Math.Floor(t / beat);
            double a = t - k * beat, peek = p[P.PeekTime], back = peek + p[P.BackTime], end = back + p[P.SweepTime], wide = p[P.PeekWide], rest = p[P.BackWide];
            var f = new Front { Old = (Hue)(k % 4), New = (Hue)((k + 1) % 4), Kink = p[P.Kink] };
            f.Share = a < peek ? a / peek * wide : a < back ? wide - (wide - rest) * (a - peek) / p[P.BackTime] : a < end ? rest + (1 - rest) * (a - back) / p[P.SweepTime] : Through;
            f.SolidShare = p[P.PeekOpens] > 0.5 || a >= back ? f.Share : 0;
            return f;
        }

        /// Before the start everything is in the first colour.
        public static Front Waiting => new Front { Old = Hue.Green, New = Hue.Purple };
        public Hue At(double x, double y, double left)
        {
            double tip = left + SolidShare * Sim.Width;          // asked very often by the bots: the shape of the edge only matters close to it
            return x >= tip ? Old : x < tip - Kink || x < tip - Kink * Back(y) ? New : Old;
        }

        /// Heights of the corners and how far back they are (0 to 1). Looks like torn paper; figures and picture use the same line.
        public static readonly double[] CornerY = { -4, 5.5, 8.5, 12.5, 19 }, CornerBack = { 1, 0, .7, .3, 1 };
        static double Back(double y)
        {
            int i = 0; while (i < CornerY.Length - 2 && y > CornerY[i + 1]) i++;
            double part = Math.Max(0, Math.Min(1, (y - CornerY[i]) / (CornerY[i + 1] - CornerY[i])));
            return CornerBack[i] + (CornerBack[i + 1] - CornerBack[i]) * part;
        }

        /// <summary>Where the edge is seen at this height.</summary>
        public double Edge(double y, double left) => left + Share * Sim.Width - Kink * Back(y);

        /// <summary>The piece of something between x0 and x1 that can be seen at this height: a thing in the colour of the background is not there.</summary>
        public void Visible(Hue hue, double y, double left, double x0, double x1, out double a, out double b)
        {
            double e = Math.Max(x0, Math.Min(x1, Edge(y, left))); a = x0; b = x1;
            if (New == hue) a = e;
            if (Old == hue) b = e;
            if (b < a) b = a;
        }

        /// Most rows that Cut can give.
        public const int MaxRows = 20;

        /// <summary>What can be seen of a part, cut off exactly at the edge: rows from bottom to top, each from a to b, straight lines between them. 0 rows = nothing.</summary>
        public int Cut(in Part q, double left, double[] ys, double[] a, double[] b)
        {
            int n = 0; double y = q.Y0; Row(q, left, y, ys, a, b, ref n);
            while (y < q.Y1 - 1e-9)
            {
                double next = q.Y1; foreach (double c in CornerY) if (c > y + 1e-9 && c < next) next = c;
                // Where the edge passes a side of the part, the outline has a corner of its own.
                double e0 = Edge(y, left), e1 = Edge(next, left), s = (q.X0 - e0) / (e1 - e0), t = (q.X1 - e0) / (e1 - e0); if (s > t) { double x = s; s = t; t = x; }
                if (s > 0 && s < 1) Row(q, left, y + s * (next - y), ys, a, b, ref n);
                if (t > 0 && t < 1) Row(q, left, y + t * (next - y), ys, a, b, ref n);
                Row(q, left, y = next, ys, a, b, ref n);
            }
            for (int i = 0; i < n; i++) if (b[i] - a[i] > 1e-6) return n;
            return 0;
        }
        void Row(in Part q, double left, double y, double[] ys, double[] a, double[] b, ref int n) { ys[n] = y; Visible(q.Hue, y, left, q.X0, q.X1, out a[n], out b[n]); n++; }
    }

    public enum Slap : byte { None, Side, Up, Down }

    public struct Runner
    {
        public double X, Y, Vx, Vy;                  // Y = soles
        public bool Grounded, Alive;
        public byte Jumps;                           // used since the last floor
        public double LastGround, Wanted;            // times: last floor contact, last press that has not become a jump yet

        // Slaps. Everything counted in steps, so it does not depend on the clock of the race.
        public sbyte Face;                           // -1 or 1
        public Slap Slap, Next;                      // the one that runs; one pressed a little too early
        public byte SlapStep, Rest, NextFor, Stun;   // how far it is; until the next may begin; how long Next still counts; without control
        public bool Lifted;                          // the upward slap has already lifted in this flight
        public byte SlapNo;                          // counts the own slaps, so others can tell two of them apart
        public byte HitNo, HitHow;                   // counts the hits taken; how the last one was (see Hit). Decided by the host only

        public static Runner InBox(int box, double t) => new Runner { X = Track.StartX, Y = Track.BoxFloor(box), Grounded = true, Alive = true, LastGround = t, Wanted = -9, Face = 1 };
    }

    /// <summary>One step of one figure. Everything is computed from the state and the keys alone, so bots can think ahead with it.</summary>
    public sealed class Sim
    {
        public const double Dt = 1.0 / 60, Width = 34, Height = 19, Tall = 1.75, Half = .4, RightEdge = .8;

        public readonly Track Track;
        public readonly Params Par;
        readonly double _run, _ground, _air, _gravity, _jump, _fall, _coyote, _buffer, _cam, _lead, _behind, _below, _side, _up, _lift, _lunge;
        readonly int _slapSteps, _restSteps, _dazeSteps, _earlySteps;

        public Sim(Track track, Params p)
        {
            Track = track; Par = p;
            _run = p[P.Run]; _ground = p[P.GroundAccel]; _air = p[P.AirAccel]; _gravity = p[P.Gravity]; _jump = p[P.JumpSpeed]; _fall = p[P.FallMax];
            _coyote = p[P.Coyote]; _buffer = p[P.JumpBuffer]; _cam = p[P.CamSpeed]; _lead = p[P.CamLead]; _behind = p[P.BehindOut]; _below = p[P.BelowOut];
            int Steps(P q) => (int)Math.Round(p[q] / Dt);
            _slapSteps = Steps(P.SlapTime); _restSteps = Steps(P.SlapPause); _dazeSteps = Steps(P.Daze); _earlySteps = Steps(P.JumpBuffer);
            _side = p[P.HitSide]; _up = p[P.HitUp]; _lunge = p[P.Lunge];
            _lift = _gravity * (Dt / 2 + Math.Sqrt(Dt * Dt / 4 + 2 * p[P.SlapLift] / _gravity));        // reaches exactly this height in steps of this length
        }

        /// <param name="dir">-1 to 1</param>
        /// <param name="jump">pressed in this very step</param>
        /// <param name="left">left edge of the picture</param>
        /// <param name="slap">pressed in this very step</param>
        public void Step(ref Runner r, double dir, bool jump, double t, in Front front, double left, Slap slap = Slap.None)
        {
            if (!r.Alive) return;
            bool dazed = r.Stun > 0, lifts = false;
            if (dazed) { r.Stun--; dir = 0; if (jump) { r.Wanted = t; jump = false; } }
            else if (dir != 0 && r.Slap == Slap.None) r.Face = (sbyte)(dir < 0 ? -1 : 1);
            if (Swing(ref r, slap, dazed))
            {
                if (r.Slap == Slap.Up && !r.Lifted) lifts = r.Lifted = true;
                else if (r.Slap == Slap.Down) r.Vy = -_fall;
            }
            double a = (dazed ? r.Grounded ? _air : _air / 2 : r.Grounded ? _ground : _air) * Dt, dv = dir * _run - r.Vx, x = r.X, y = r.Y;
            double vx = r.Vx + (dv < -a ? -a : dv > a ? a : dv), vy = r.Vy;

            if (r.Slap == Slap.Side && 2 * r.SlapStep <= _slapSteps) vx = r.Face * _lunge;

            int jumps = r.Grounded ? 0 : r.Jumps == 0 && t - r.LastGround > _coyote ? 1 : r.Jumps;
            bool early = !jump && r.Wanted >= 0 && t - r.Wanted <= _buffer, leaps = (jump || early) && jumps < 2 && !dazed && !lifts;
            if (leaps) { vy = _jump; jumps++; r.Wanted = -9; }
            else if (jump) r.Wanted = t;
            if (lifts) vy = _lift;
            vy = r.Grounded && !leaps && !lifts ? -1 : Math.Max(vy - _gravity * Dt, -_fall);
            double nx = x + vx * Dt, ny = y + vy * Dt;

            double edge = left + Width - RightEdge;
            if (nx > edge) { nx = Math.Max(x, edge); vx = Math.Min(vx, _cam); }

            // The colour where the figure stands decides. A part it is already inside of does not hold it.
            var hidden = front.At(x, y, left);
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
            if (lands) { ny = top; vy = 0; r.LastGround = t; r.Lifted = false; }
            else if (roof < double.MaxValue) { ny = roof - Tall; vy = 0; }

            r.X = nx; r.Y = ny; r.Vx = vx; r.Vy = vy; r.Grounded = lands; r.Jumps = (byte)jumps;
            r.Alive = ny > -_below && nx > left - _behind;
        }

        // ---------------------------------------------------------------- slaps

        /// True in the step in which a slap begins.
        bool Swing(ref Runner r, Slap want, bool dazed)
        {
            if (r.Slap != Slap.None) { if (++r.SlapStep > _slapSteps) { r.Slap = Slap.None; r.SlapStep = 0; r.Rest = (byte)_restSteps; } }
            else if (r.Rest > 0) r.Rest--;
            if (want != Slap.None) { r.Next = want; r.NextFor = (byte)(_earlySteps + 1); }
            else if (r.NextFor > 0) r.NextFor--;
            if (r.NextFor == 0 || dazed || r.Slap != Slap.None || r.Rest > 0) return false;
            // Downwards there is nothing to do on the floor: there it is one to the side, so no press is lost.
            r.Slap = r.Next == Slap.Down && r.Grounded ? Slap.Side : r.Next; r.SlapStep = 1; r.NextFor = 0; r.SlapNo++;
            return true;
        }

        /// In the first two thirds a slap hits, everybody once. Downwards from the first step on: the fall is so fast that it would pass people.
        public bool Hits(in Runner r) => r.Slap != Slap.None && r.SlapStep >= (r.Slap == Slap.Down ? 1 : 2) && 3 * r.SlapStep <= 2 * _slapSteps;

        /// <summary>Whether a slap reaches somebody whose feet are at (ox, oy).</summary>
        public static bool Reaches(Slap how, int face, double x, double y, double ox, double oy)
        {
            double dx = ox - x, dy = oy - y;
            switch (how)
            {
                case Slap.Side: return dx * face > -.6 && dx * face < 1.7 && Math.Abs(dy) < 1.3;
                case Slap.Up: return Math.Abs(dx) < 1.1 && dy > .3 && dy < 2.6;
                case Slap.Down: return Math.Abs(dx) < 1.1 && dy < .45 && dy > -2.4;       // .75 further down in every step
                default: return false;
            }
        }

        public static byte How(Slap how, int face) => (byte)((int)how | (face < 0 ? 4 : 0));

        /// <summary>What a hit does to a figure. The machine that computes the figure calls this, the host has decided about it.</summary>
        public void Hit(ref Runner r, byte how)
        {
            r.Stun = (byte)_dazeSteps; r.Slap = Slap.None; r.SlapStep = r.NextFor = 0; r.Wanted = -9;
            switch ((Slap)(how & 3))
            {
                case Slap.Side: r.Vx = (how & 4) != 0 ? -_side : _side; r.Vy = _up; r.Grounded = false; break;
                case Slap.Up: r.Vx *= .5; r.Vy = _lift; r.Grounded = false; break;
                case Slap.Down: if (r.Grounded) r.Vx = 0; else { r.Vx *= .3; r.Vy = -_fall; } break;
            }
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
