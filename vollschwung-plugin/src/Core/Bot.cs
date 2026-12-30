using System;

namespace Vollschwung.Core
{
    /// <summary>How good a bot is. React: frames until it notices a new path. Guard: how often it stays beside a standing ball to hit it the moment it flies off, instead of getting out of its way. Miss: how far off its timing is, in frames.</summary>
    public struct Skill
    {
        public int React; public float Miss, Charge, Guard;
        public static readonly Skill Easy = new Skill { React = 22, Miss = 9, Charge = 0.05f, Guard = 0.5f };
        public static readonly Skill Medium = new Skill { React = 15, Miss = 6, Charge = 0.15f, Guard = 0.7f };
        public static readonly Skill Hard = new Skill { React = 10, Miss = 4.5f, Charge = 0.3f, Guard = 0.85f };
    }

    /// <summary>Plays one figure. It knows the path of the ball exactly, but notices it late and swings a little too early or too late. The faster the ball,
    /// the bigger the mistake, so even strong bots are out at some point.</summary>
    public sealed class Bot
    {
        const int Ahead = 90, Lead = 12, Room = 170;
        readonly Random _rnd;
        readonly Skill _skill;
        readonly int[] _path = new int[World.MaxBalls], _seen = new int[World.MaxBalls], _swing = new int[World.MaxBalls];
        readonly bool[] _guard = new bool[World.MaxBalls];
        readonly float[] _error = new float[World.MaxBalls];
        float _goal, _aimY, _aimX;
        bool _charge, _swingHeld;
        int _nextIdea, _jumpWait;

        public Bot(Skill skill, int seed) { _skill = skill; _rnd = new Random(seed); }

        float Gauss() => (float)(Math.Sqrt(-2 * Math.Log(1 - _rnd.NextDouble())) * Math.Cos(2 * Math.PI * _rnd.NextDouble()));

        public Input Think(World w, Slot me)
        {
            var f = me.F;
            var i = new Input { Stick = new Vec(0, 0) };
            if (_jumpWait > 0) _jumpWait--;
            if (f.Frozen) { _swingHeld = false; i.Stick = new Vec(_aimX, _aimY); return i; }

            int best = int.MaxValue; bool deadly = false, wants = false; Vec spot = new Vec(_goal, 0); float bestReach = float.MaxValue, lead = Lead; int side = 0; float ballY = 0; bool flee = false;
            for (int n = 0; n < World.MaxBalls; n++)
            {
                var k = w.Balls[n];
                if (!k.Active) continue;
                int id = k.Last?.Id ?? 0;
                if (id != _path[n])
                {
                    _path[n] = id;
                    int swing = k.Now.By * 256 + k.Now.Swing;
                    if (swing == _swing[n] && k.Now.By >= 0) _seen[n] = Math.Max(_seen[n], w.Tick - _skill.React / 2);       // only turned, it has been watching
                    else { _swing[n] = swing; _seen[n] = w.Tick; _guard[n] = _rnd.NextDouble() < _skill.Guard; }
                    _error[n] = Gauss() * _skill.Miss * Math.Min(5, 1 + k.Now.Speed / 90); NewIdea(w, me);
                }
                var b = k.Now;
                bool danger = b.Mode == Mode.Fly && b.By >= 0 && b.By != me.Id;
                if (danger && _guard[n] && (b.Taken & Ball.Bit(me.Id)) == 0 && (b.Stop > 0 || w.Tick - _seen[n] < _skill.React))
                {
                    float far = Math.Max(0, (b.Pos - new Vec(f.Pos.X, f.Pos.Y + 63)).Length - 75) / b.Speed;
                    if (far < 24) { best = Math.Min(best, b.Stop + (int)far); deadly = true; lead = Lead + _error[n]; side = Math.Sign(b.Pos.X - f.Pos.X); }
                }
                if (w.Tick - _seen[n] < _skill.React) continue;
                // A foreign ball stands close by: either stay and take it over, or be somewhere else when it flies off.
                float beside = f.Pos.X - b.Pos.X;
                if (danger && b.Stop > 12 && !_guard[n] && Math.Abs(beside) < 330)
                {
                    float away = beside == 0 ? (me.Id % 2 == 0 ? 1 : -1) : Math.Sign(beside), edge = w.Arena.Half - 60;
                    if (Math.Abs(b.Pos.X + away * 330) > edge && Math.Abs(b.Pos.X) + 150 > edge) away = -away;
                    flee = true; _goal = M.Clamp(b.Pos.X + away * 380, -edge, edge);
                }
                if (b.Stop > 0) { b.Stop = 1; int wait = k.Now.Stop; Follow(w, f, ref b, wait, danger, n, ref best, ref deadly, ref lead, ref side, ref spot, ref bestReach, ref wants, ref ballY); }
                else { Follow(w, f, ref b, 0, danger, n, ref best, ref deadly, ref lead, ref side, ref spot, ref bestReach, ref wants, ref ballY); }
            }

            // Where to go: to a place where the ball comes by, or somewhere else now and then.
            if (w.Tick >= _nextIdea) NewIdea(w, me);
            if (flee) wants = false;
            float to = wants ? spot.X - 45 * Math.Sign(spot.X - f.Pos.X) : _goal;
            // Two at one place only get in each other's way. Whoever is nearer to it may have it.
            foreach (var o in w.Slots)
                if (o != me && o.Alive && Math.Abs(o.F.Pos.X - to) < Room && Math.Abs(o.F.Pos.X - to) <= Math.Abs(f.Pos.X - to))
                {
                    float side2 = Math.Sign(f.Pos.X - o.F.Pos.X); if (side2 == 0) side2 = me.Id > o.Id ? 1 : -1;
                    to = o.F.Pos.X + side2 * Room;
                    if (Math.Abs(to) > w.Arena.Half - 40) to = o.F.Pos.X - side2 * Room;
                }
            float dx = to - f.Pos.X;
            i.Stick.X = Math.Abs(dx) < 20 ? 0 : M.Clamp(dx / 60, -1, 1);
            if (best < 20 && side != 0) i.Stick.X = side * 0.4f;                        // turn to where it comes from
            if (wants && spot.Y > 150 && Math.Abs(spot.X - f.Pos.X) < 190 && _jumpWait == 0 && f.Vel.Y < 4 && f.Jumps < 2 && f.State == St.Free) { i.Pressed |= Btn.Jump; _jumpWait = 22; }

            bool now = best <= lead;
            if (f.State == St.Charge) { _swingHeld = !now && f.Charge < 80; if (_swingHeld) i.Held |= Btn.Swing; else { i.Stick.Y = _aimY; if (_aimX != 0) i.Stick.X = side == 0 ? _aimX : side; } }
            else if (f.State == St.Free && (now || _charge && deadly && best < 60 && best > 28))
            {
                if (!deadly && _aimY < -0.9f && _rnd.NextDouble() < 0.12) i.Pressed |= Btn.Bunt; else { i.Pressed |= Btn.Swing; i.Held |= Btn.Swing; }
            }
            return i;
        }

        void NewIdea(World w, Slot me)
        {
            _nextIdea = w.Tick + _rnd.Next(40, 120);
            float best = -1;                                                       // of a few places the one with the most room around it
            for (int n = 0; n < 4; n++)
            {
                float x = (float)(_rnd.NextDouble() * 2 - 1) * w.Arena.Half * 0.85f, room = 9999;
                foreach (var o in w.Slots) if (o != me && o.Alive) room = Math.Min(room, Math.Abs(o.F.Pos.X - x));
                if (room > best) { best = room; _goal = x; }
            }
            _charge = _rnd.NextDouble() < _skill.Charge;
            double r = _rnd.NextDouble();
            _aimY = r < 0.35 ? 1 : r < 0.6 ? 0 : -1; _aimX = _rnd.Next(3) - 1;
        }

        /// Follows the path of a ball: when does it come into reach, and where can it be met?
        void Follow(World w, Fighter f, ref Ball b, int wait, bool danger, int n, ref int best, ref bool deadly, ref float lead, ref int side, ref Vec spot, ref float reach, ref bool wants, ref float ballY)
        {
            var body = f.Body; bool found = false;
            for (int t = wait; t < Ahead + wait && t < 200; t++)
            {
                Vec way = Flight.Way(b, w.Arena, out int wall);
                Vec at = b.Pos;
                if (!found && t < Ahead)
                {
                    float hit = danger ? body.Enter(at, way, Rules.BallRadius + 14) : new Rect(f.Pos.X - 75, f.Pos.Y, f.Pos.X + 75, f.Pos.Y + 126).Enter(at, way, Rules.BallRadius);
                    if (hit <= 1)
                    {
                        found = true;
                        if (t < best) { best = t; deadly = danger; lead = Lead + (danger ? _error[n] : Math.Abs(_error[n]) * 0.3f - 5); side = Math.Sign((at + way * Math.Max(0, hit - 0.2f)).X - f.Pos.X - (danger ? way.X * 0.01f : 0)); }
                    }
                }
                float dist = Math.Abs(at.X - f.Pos.X), cost = Math.Max(t, dist / 7) + (at.Y > 330 ? 60 : 0) + at.Y * 0.03f;
                if (dist / 9 <= t + 4 && cost < reach) { reach = cost; spot = at; wants = true; ballY = at.Y; }
                Flight.Go(ref b, w.Arena, w.T, way, wall);
            }
        }
    }
}
