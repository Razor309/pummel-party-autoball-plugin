using System;

namespace SlapParty.Core
{
    /// <summary>Simple opponent for testing alone. Presses the same buttons as a human.</summary>
    public sealed class Bot
    {
        readonly Random _r;
        int _wait, _hold;
        Btn _held;
        Vec _stick;
        public Bot(int seed) { _r = new Random(seed * 7919 + 13); }

        public Input Think(World w, Slot me)
        {
            var i = new Input { Stick = _stick, Held = _held };
            if (_hold > 0) { _hold--; return i; }
            _held = Btn.None; _stick = new Vec(); i.Held = 0;

            Slot foe = null; float best = 1e9f;
            foreach (var s in w.Slots) if (s != me && s.Alive && (s.F.Pos - me.F.Pos).Length < best) { best = (s.F.Pos - me.F.Pos).Length; foe = s; }
            Vec p = me.F.Pos;

            if (!me.F.Grounded && Math.Abs(p.X) > w.Stage.Half)             // back to the stage
            {
                float home = -Math.Sign(p.X);
                i.Stick = new Vec(home, 0);
                if (me.F.Vel.Y < 0 && p.Y < 1 && me.F.Jumps < 2) return Press(i, Btn.Jump, 3);
                if (me.F.Vel.Y < 0 && p.Y < -0.5f) { i.Stick = new Vec(home * 0.7f, 0.7f); return Press(i, Btn.Special, 3); }
                return i;
            }
            if (foe == null) return i;
            Vec d = foe.F.Pos - p;
            float dir = d.X >= 0 ? 1 : -1;
            if (me.F.State == St.Hold) { i.Stick = new Vec(p.X > 0 ? 1 : -1, 0); return i; }
            if (_wait > 0) _wait--;

            if (Math.Abs(d.X) < 2.2f && Math.Abs(d.Y) < 1.6f && _wait == 0)
            {
                _wait = 12 + _r.Next(30);
                int n = _r.Next(10);
                if ((foe.F.State == St.Attack && n < 5) || n == 0) return Press(i, Btn.Shield, 20 + _r.Next(20));
                i.Stick = new Vec(dir, 0);
                if (n < 3 || foe.F.Blocking) return Press(i, Btn.Grab, 2);
                if (n < 5) return Press(i, Btn.Strong, _r.Next(30));
                if (n == 5) i.Stick = new Vec(0, 1);
                return Press(i, Btn.Light, 2);
            }
            bool nearEdge = p.X * dir > w.Stage.Half - 0.8f;
            i.Stick = new Vec(Math.Abs(d.X) > 1.2f && !nearEdge ? dir : 0, 0);
            if (d.Y > 1.6f && _wait == 0 && me.F.Jumps < 2) { _wait = 25; return Press(i, Btn.Jump, 2); }
            if (d.Y < -1.6f && me.F.Grounded && w.Stage.OnPlatform(p)) i.Stick = new Vec(0, -1);
            return i;
        }

        Input Press(Input i, Btn b, int frames) { i.Pressed = b; i.Held |= b; _held = b; _stick = i.Stick; _hold = frames; return i; }
    }
}
