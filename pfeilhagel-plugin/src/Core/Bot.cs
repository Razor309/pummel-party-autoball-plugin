using System;
using System.Collections.Generic;

namespace Pfeilhagel.Core
{
    /// <summary>Presses the same buttons as a human. Runs on the host.</summary>
    public sealed class Bot
    {
        struct Level3 { public float Catch, Evade; public int React, Aim, Pause; public float Angle; }
        static readonly Level3[] Skills =
        {
            new Level3 { Catch = 0.10f, Evade = 0.3f, React = 18, Aim = 34, Pause = 150, Angle = 14 },
            new Level3 { Catch = 0.35f, Evade = 0.75f, React = 13, Aim = 24, Pause = 100, Angle = 10 },
            new Level3 { Catch = 0.65f, Evade = 0.9f, React = 9, Aim = 14, Pause = 55, Angle = 8 },
        };

        readonly Random _r; readonly Level3 _s; readonly Dictionary<int, int> _plan = new Dictionary<int, int>();   // arrow: 0 = not seen, 1 = catch, 2 = jump aside, 3 = hope
        readonly Dictionary<int, int> _seen = new Dictionary<int, int>();
        int[] _cost = new int[0], _back = new int[0]; Edge _edge; bool _onWay, _left; int _f, _step, _think, _aim = -1, _aimDir, _wait, _still, _goal = -1; Vec _last; Vec? _reach; byte _round;
        int _dodge;

        public string Plan => $"Ziel {_goal} unterwegs {_onWay} Art {_edge.Kind} Schritt {_f} zielt {_aim} wartet {_wait}";
        public Bot(int seed, int skill) { _r = new Random(seed); _s = Skills[skill < 0 ? 1 : Math.Min(skill, 2)]; }

        public Input Think(World w, Slot me)
        {
            _step++;
            if (w.Round != _round) { _round = w.Round; _plan.Clear(); _seen.Clear(); _onWay = false; _aim = -1; _aims.Clear(); _asideFor = 0; _alone = 0; _wait = _r.Next(60, 150) + (w.Slots.Count < 3 ? 130 : w.Slots.Count < 4 ? 60 : 0); _goal = -1; _think = 0; }
            if (!me.Alive || w.Phase != World.Phases.Fight) return new Input();
            _alone = w.Alive < 3 ? _alone + 1 : 0; if (_wait > 0) _wait--;
            var i = new Input();
            if (_dodge > 0) { _dodge--; i.Dodge = true; return i; }
            if (_asideFor > 0) { _asideFor--; i = _aside; return i; }
            if (Threat(w, me, ref i)) { _onWay = false; return i; }
            if (Shoot(w, me, ref i)) { _onWay = false; return i; }
            Move(w, me, ref i);
            return i;
        }

        // ---------------------------------------------------------------- arrows that come

        readonly Dictionary<short, (int first, int last)> _aims = new Dictionary<short, (int, int)>();       // since when somebody is drawing the bow

        bool Threat(World w, Slot me, ref Input i)
        {
            foreach (var o in w.Slots) if (o != me && o.Alive && o.A.Aim) _aims[o.Id] = (_aims.TryGetValue(o.Id, out var t) && _step - t.last < 3 ? t.first : _step, _step);
            // somebody comes down from above
            if (me.A.Ground && (_step + me.Id) % 4 == 0)
                foreach (var o in w.Slots)
                {
                    if (o == me || !o.Alive || !o.A.FromAbove) continue; var d = Level.Delta(me.A.Pos, o.A.Pos);
                    if (Math.Abs(d.X) > 1.3f || d.Y < 1.5f || d.Y > 6 || _r.NextDouble() > Evade(w)) continue;
                    _aside = new Input { X = (sbyte)(d.X > 0 ? -1 : 1) }; _asideFor = 16; i = _aside; return true;
                }
            foreach (var a in w.Arrows)
            {
                if (a.Stuck || a.Loose || a.Owner == me.Id && a.Age < 15) continue;
                var d = Level.Delta(a.Pos, me.A.Middle(w.P)); if (d.Length > 11 || d.X * a.Vel.X + d.Y * a.Vel.Y < 0) continue;
                if (!_seen.TryGetValue(a.Key, out int since)) { _seen[a.Key] = since = _aims.TryGetValue(a.Owner, out var drawn) && _step - drawn.last < 8 ? drawn.first : _step; double r = _r.NextDouble(); _plan[a.Key] = r < _s.Catch ? 1 : r < _s.Catch + (1 - _s.Catch) * Evade(w) ? 2 : 3; }
                if (_step - since < _s.React || _plan[a.Key] == 3) continue;
                int hit = Hits(w, me, a); if (hit < 0) continue;
                if (_plan[a.Key] == 1 && hit < 12 && me.A.Ready) { i.Dodge = true; _dodge = 2; return true; }
                if (_plan[a.Key] == 2 && hit < 16 && me.A.Ground) { Aside(me, a, ref i); _plan[a.Key] = 3; return true; }
            }
            return false;
        }

        /// Two alone watch each other more closely than eight in a crowd, but not forever.
        float Evade(World w) => w.Alive > 2 ? _s.Evade : _alone < (w.Slots.Count < 3 ? 600 : 360) ? 1 - (1 - _s.Evade) * 0.35f : _s.Evade * 0.8f;
        int _alone;                             // steps since only two are left

        /// Out of the line: duck under it, jump over it, or a step to the side if it comes from above.
        void Aside(Slot me, Arrow a, ref Input i)
        {
            _asideFor = 14; _aside = new Input();
            if (Math.Abs(a.Vel.X) > Math.Abs(a.Vel.Y) * 1.5f) { if (_r.Next(3) == 0) { _aside.Y = -1; } else _aside.Jump = true; }
            else _aside.X = (sbyte)(_r.Next(2) * 2 - 1);
            i = _aside;
        }
        Input _aside; int _asideFor;

        static int Hits(World w, Slot me, Arrow a)
        {
            var c = new Arrow { Pos = a.Pos, Before = a.Pos, Vel = a.Vel, Age = a.Age, Bend = a.Bend }; var body = me.A;
            for (int t = 0; t < 20; t++) { bool stuck = c.Step(w.Level, w.P); if (c.Touches(body, w.P, 0.1f)) return t; if (stuck) return -1; body.Pos += body.Vel * (Params.Tick * 0.7f); }
            return -1;
        }

        // ---------------------------------------------------------------- shooting

        bool Shoot(World w, Slot me, ref Input i)
        {
            if (me.Quiver == 0 || me.A.Hang) { _aim = -1; return false; }
            if (_aim < 0)
            {
                if (_wait > 0 || (_step + me.Id) % 3 != 0) return false;
                int d = Line(w, me, _s.Angle); if (d < 0) return false;
                _aim = _s.Aim + _r.Next(6); _aimDir = d;
            }
            else { int d = Line(w, me, _s.Angle * 1.6f); if (d >= 0) _aimDir = d; }
            var v = Vec.At(_aimDir * 45); i.X = (sbyte)Math.Round(v.X); i.Y = (sbyte)Math.Round(v.Y);
            i.Shoot = _aim > 0;
            if (_aim-- <= 0) _wait = _s.Pause / 2 + _r.Next(_s.Pause) ;
            if (_aim < 0 && w.Alive < 3) _wait = (int)(_wait * (w.Slots.Count < 3 && _alone < 600 ? 2.2f : 0.6f));      // a match of two takes its time, the last two of many do not
            return true;
        }

        /// Is anybody in one of the eight lines?
        int Line(World w, Slot me, float off)
        {
            var from = me.A.Middle(w.P); int best = -1; float near = 11;
            foreach (var o in w.Slots)
            {
                if (o == me || !o.Alive) continue;
                var d = Level.Delta(from, o.A.Middle(w.P)); float far = d.Length; if (far >= near || far < 0.8f) continue;
                d += o.A.Vel * (far / w.P[P.ArrowSpeed] * 0.5f); int dir = M.Mod((int)Math.Round(d.Angle / 45), 8);
                // close by, the figure is wide enough for more
                if (Math.Abs(M.Turn(d.Angle - dir * 45)) > Math.Max(off, 35 / far) || !w.Level.Clear(from, Level.Delta(from, o.A.Middle(w.P)))) continue;
                near = far; best = dir;
            }
            return best;
        }

        // ---------------------------------------------------------------- walking

        void Move(World w, Slot me, ref Input i)
        {
            var ways = Ways.Of(w.Level, w.P); ref var a = ref me.A;
            if (Level.Delta(a.Pos, _last).Length > 0.4f) { _last = a.Pos; _still = 0; } else if (++_still > 100) { _still = 0; _onWay = false; _goal = _r.Next(ways.Places.Count); _think = 60; }
            if (_onWay && _edge.Kind != Ways.Walk)
            {
                if (!a.Ground) _left = true; bool there = _left && a.Ground; if (!there && _f < 130) { i = Ways.Play(_edge, _f++, a); return; }
                _onWay = false;
            }
            if (a.Hang) { i.Jump = _step % 8 >= 4; i.X = a.Face; return; }
            if (!a.Ground) { Fly(w, me, ways, ref i); return; }

            _landed = _step; int here = ways.At(a.Pos); if (here < 0) { i.X = (sbyte)(_step / 40 % 2 == 0 ? 1 : -1); return; }
            if (_cost.Length != ways.Places.Count) { _cost = new int[ways.Places.Count]; _back = new int[ways.Places.Count]; _goal = -1; }
            float frost = Frost(w);
            ways.Route(here, frost, _cost, _back);
            if (--_think <= 0 || _goal < 0 || _goal >= _cost.Length || _cost[_goal] == int.MaxValue || _goal == here) { Choose(w, me, ways, frost); _think = 18 + _r.Next(14); }
            if (_goal < 0 || _goal == here)
            {
                if (_reach is Vec r)
                {
                    var d = Level.Delta(a.Pos, r); if (Math.Abs(d.X) > 0.3f) i.X = (sbyte)Math.Sign(d.X);
                    if (d.Y > 1.6f) i.Jump = _step % 40 < 30;
                }
                return;
            }
            var e = ways.First(here, _goal, _back);
            if (e.Kind == Ways.Walk && e.Cost > 0) { i.X = e.Dir; return; }
            // Every jump was tried out from the middle of the tile, standing still.
            float off = ways.Places[here].X - a.Pos.X, stop = a.Vel.X * a.Vel.X / 224;
            if (Math.Abs(off) > 0.12f || Math.Abs(a.Vel.X) > 1) { if (Math.Abs(off) > 0.1f && (off * a.Vel.X <= 0 || Math.Abs(off) > stop)) i.X = (sbyte)Math.Sign(off); return; }
            _edge = e; _onWay = true; _left = false; _f = 0; i = Ways.Play(e, _f++, a);
        }

        int _landed, _leap; bool _hunt;

        /// In the air without a plan: onto a head if there is one, otherwise to the nearest floor.
        void Fly(World w, Slot me, Ways ways, ref Input i)
        {
            if (_leap != _landed) { _leap = _landed; _hunt = w.Alive > 2 && _r.NextDouble() < _s.Catch + 0.15f; }          // one decision for each jump
            if (_hunt) foreach (var o in w.Slots)
            {
                if (o == me || !o.Alive) continue; var d = Level.Delta(me.A.Pos, o.A.Pos);
                if (d.Y < -0.5f && d.Y > -4 && Math.Abs(d.X) < 1.5f) { if (Math.Abs(d.X) > 0.2f) i.X = (sbyte)Math.Sign(d.X); i.Y = (sbyte)(Math.Abs(d.X) < 0.5f ? -1 : 0); return; }
            }
            float f = Frost(w); if (f > 0 && me.A.Pos.X < f + 2) i.X = 1; else if (f > 0 && me.A.Pos.X > Level.W - f - 2) i.X = -1;
        }

        static float Frost(World w) { float t = w.Time * Params.Tick + 3 - w.P[P.FrostFrom]; return t <= 0 ? 0 : Math.Min(Level.W / 2f - 1.5f, t / w.P[P.FrostTime] * Level.W / 2 + 0.5f); }

        void Choose(World w, Slot me, Ways ways, float frost)
        {
            float best = float.MaxValue; _goal = -1; _reach = null; bool Safe(float x) => frost <= 0 || x > frost && x < Level.W - frost;
            void Offer(int place, float extra, Vec? reach) { if (_cost[place] == int.MaxValue) return; float c = _cost[place] + extra; if (c < best) { best = c; _goal = place; _reach = reach; } }
            void Fetch(Vec at, float extra)
            {
                if (!Safe(at.X)) return;
                for (int k = 0; k < ways.Places.Count; k++)
                {
                    var d = Level.Delta(ways.Places[k], at); if (Math.Abs(d.X) > 0.9f || d.Y < -0.4f || d.Y > 4.6f || d.Y > 1.7f && !w.Level.Clear(ways.Places[k] + new Vec(0, 1), new Vec(0, d.Y - 1.2f))) continue;
                    Offer(k, extra + (d.Y > 1.7f ? 25 : 0), at);
                }
            }
            int have = me.Quiver;
            if (have < (int)w.P[P.MaxArrows]) foreach (var a in w.Arrows) if (a.Stuck) Fetch(a.Pos, have * 45);
            foreach (var p in w.Pods) Fetch(p.Pos, have * 15);
            foreach (var o in w.Slots)
            {
                if (o == me || !o.Alive) continue; var to = o.A.Middle(w.P);
                for (int k = 0; k < ways.Places.Count; k++)
                {
                    if (_cost[k] == int.MaxValue || !Safe(ways.Places[k].X)) continue; var d = Level.Delta(ways.Places[k] + new Vec(0, 0.7f), to); float ax = Math.Abs(d.X), ay = Math.Abs(d.Y);
                    if (have > 0) { if (ax > 9 || ay > 9 || !(ay < 0.8f && ax > 2.5f || ax < 0.6f && ay > 2 || Math.Abs(ax - ay) < 0.7f && ax > 2) || _cost[k] + 20 >= best || !w.Level.Clear(ways.Places[k] + new Vec(0, 0.7f), d)) continue; Offer(k, 20 + _r.Next(30) + (Math.Max(ax, ay) < 5 ? 40 : 0), null); }
                    else if (ax < 1.5f && d.Y < 1 && d.Y > -6) Offer(k, 160, null);                    // without arrows: from above
                }
            }
            if (_goal < 0) for (int t = 0; t < 12; t++) { int k = _r.Next(ways.Places.Count); if (Safe(ways.Places[k].X)) Offer(k, 300, null); }
            if (_goal < 0) { for (int k = 0; k < ways.Places.Count; k++) Offer(k, Math.Abs(ways.Places[k].X - Level.W / 2f) * 40, null); }
        }
    }
}
