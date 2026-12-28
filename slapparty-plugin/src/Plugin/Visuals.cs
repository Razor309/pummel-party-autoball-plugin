using SlapParty.Core;
using UnityEngine;

namespace SlapParty
{
    static class Visuals
    {
        public static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static Color ForPercent(float p)
            => p < 60 ? Color.Lerp(Color.white, new Color(1f, 0.85f, 0.2f), p / 60) : Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.95f, 0.1f, 0.1f), (p - 60) / 80);
    }

    /// <summary>Everything drawn around one fighter: shield, slashes, charging, dust, trail, stars, and the percent above its head.</summary>
    sealed class FighterLook
    {
        const float Front = -0.75f;
        readonly Transform _root;
        readonly HudText _text;
        readonly Color _color;
        readonly Fx _fx;
        float _lift, _bump, _percent, _next, _velY;
        bool _seen, _grounded;
        St _state;
        byte _attack;

        public FighterLook(Transform parent, Color color, Fx fx)
        {
            _color = new Color(color.r, color.g, color.b, 1);
            _fx = fx;
            _root = Visuals.Group(parent, "Figur");
            _text = new HudText(_root, "Prozent", new Vector3(0, Rules.KH + 0.6f, -1), 5);
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); }
        public void Hide() { _root.gameObject.SetActive(false); _seen = false; }

        /// lift: extra height of the number, so that it does not cover the one of a neighbour
        public void Show(Vector3 feet, Slot s, float lift)
        {
            var f = s.F;
            _root.gameObject.SetActive(true);
            _root.localPosition = feet;
            var at = new Vector3(feet.x, feet.y, Front);
            var body = at + Vector3.up * (Rules.KH / 2);

            if (_seen) Moments(f, at, body);
            _seen = true; _grounded = f.Grounded; _state = f.State; _attack = f.Attack; _velY = f.Vel.Y;

            if (f.Blocking) Shield(f, body);
            if (f.State == St.Charge) Charge(f, at, body);
            if (f.State == St.Dizzy) Stars(at);
            if (f.State == St.Attack && f.Move < MoveId.Pummel) foreach (var h in s.Char[f.Move].Hits) Swing(f, h, body);
            if (f.State == St.Grab && f.Frame >= Rules.GrabHit - 2 && f.Frame <= Rules.GrabHitTo + 4)
            {
                float k = Mathf.Clamp01((f.Frame - Rules.GrabHit + 3) / 4f);
                _fx.Quad(Cell.Streak, body + new Vector3(f.Facing * Rules.GrabReach * 0.55f * k, 0.2f, 0), Rules.GrabReach * 1.3f * k, 0.7f, 0, new Color(0.75f, 0.95f, 1f, 0.85f));
            }
            Trail(f, body);
            Number(f, at, lift);
        }

        /// Things that happen once, seen from the change of state. So they appear on every machine without extra messages.
        void Moments(Fighter f, Vector3 at, Vector3 body)
        {
            if (f.Grounded && !_grounded) _fx.Dust(at, f.State == St.Down || _velY < -18 ? 12 : 5, _velY < -18 ? 5 : 2.5f);
            if (!f.Grounded && _grounded && f.Vel.Y > 4) _fx.Dust(at, 6, 2.5f);
            if (!f.Grounded && !_grounded && f.State == St.Free && f.Vel.Y > _velY + 6) { _fx.Pop(Cell.Ring, at, 0.4f, 1.8f, 0.28f, new Color(1, 1, 1, 0.8f), 0, 1); _fx.Dust(at, 4, 2); }
            if (f.Attack != _attack && f.State == St.Attack && f.Move == MoveId.Teleport)
            {
                _fx.Pop(Cell.Disc, body, 3, 0.5f, 0.3f, _color); _fx.Pop(Cell.Flash, body, 1, 2.6f, 0.2f, Color.white);
                for (int i = 0; i < 12; i++) _fx.Glitter(body, 0.9f, Color.Lerp(_color, Color.white, 0.5f));
            }
            if (f.State == _state) return;
            if (f.State == St.Roll) _fx.Dust(at, 5, 2.5f, -Mathf.Sign(f.Vel.X));
            if (f.State == St.AirDodge) _fx.Pop(Cell.Ring, body, 0.8f, 2.2f, 0.25f, new Color(0.8f, 0.9f, 1f, 0.7f));
            if (f.State == St.Broken) { _fx.Pop(Cell.Ring, body, 1, 5, 0.4f, _color); _fx.Sparks(body, Vector2.zero, 180, 26, 16, _color); }
        }

        void Shield(Fighter f, Vector3 body)
        {
            float left = f.Shield / Rules.ShieldMax;
            float size = Rules.KH * (0.85f + 0.65f * left) * (1 + 0.025f * Mathf.Sin(Time.time * 9));
            var c = Color.Lerp(new Color(1f, 0.25f, 0.2f), _color, Mathf.Clamp01(left * 1.8f));
            float a = left < 0.3f && Mathf.Repeat(Time.time * 10, 1) < 0.4f ? 0.55f : 0.95f;    // flickers shortly before it breaks
            if (f.State == St.ShieldStun) c = Color.Lerp(c, Color.white, 0.6f);
            _fx.Quad(Cell.Disc, body, size * 1.7f, size * 1.7f, 0, new Color(c.r, c.g, c.b, 0.35f));
            _fx.Quad(Cell.Bubble, body, size, size, 0, new Color(c.r, c.g, c.b, a));
        }

        void Charge(Fighter f, Vector3 at, Vector3 body)
        {
            float k = Mathf.Clamp01(f.ChargeFrames / (float)Rules.ChargeMax);
            var c = Color.Lerp(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.35f, 0.1f), k);
            float s = Mathf.Lerp(1.6f, 3.4f, k) * (1 + 0.12f * Mathf.Sin(Time.time * 35));
            _fx.Quad(Cell.Disc, body, s, s, 0, new Color(c.r, c.g, c.b, 0.55f));
            float ring = 1 - Mathf.Repeat(Time.time * 2.5f, 1);
            _fx.Quad(Cell.Ring, body, 0.6f + 2.4f * ring, 0.6f + 2.4f * ring, 0, new Color(c.r, c.g, c.b, (1 - ring) * 0.8f));
            if (Due(0.05f)) _fx.Glitter(at + Vector3.up * 0.6f, 0.8f, c);
        }

        void Stars(Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = Time.time * 5 + i * Mathf.PI / 2, near = -Mathf.Sin(a);
                _fx.Quad(Cell.Star, at + new Vector3(Mathf.Cos(a) * 0.65f, Rules.KH + 0.15f - near * 0.14f, -near * 0.3f), 0.3f + 0.08f * near, 0.3f + 0.08f * near, Time.time * 200, new Color(1f, 0.88f, 0.2f));
            }
        }

        void Swing(Fighter f, Hit h, Vector3 body)
        {
            const int after = 6;
            if (f.Frame < h.From - 1 || f.Frame > h.To + after) return;
            float k = Mathf.Clamp01((f.Frame - h.From + 2) / (float)(h.To - h.From + 4)), fade = 1 - Mathf.Clamp01((f.Frame - h.To) / (float)after);
            bool strong = f.Move >= MoveId.SideStrong && f.Move <= MoveId.AirStrong || f.Move == MoveId.Stomp;
            var mid = new Vector2((h.X0 + h.X1) / 2 * f.Facing, (h.Y0 + h.Y1) / 2 - 0.5f) * Rules.KH;
            var half = new Vector2(h.X1 - h.X0, h.Y1 - h.Y0) * (Rules.KH / 2);
            bool around = mid.magnitude < 0.35f * Rules.KH;                    // hits on all sides
            var dir = around ? new Vector2(f.Facing, 0) : mid.normalized;
            float radius = around ? Mathf.Max(half.x, half.y) : mid.magnitude + Mathf.Abs(dir.x) * half.x + Mathf.Abs(dir.y) * half.y;
            float span = around ? 330 : strong ? 170 : 130, start = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + span / 2 * f.Facing;
            float eased = 1 - (1 - k) * (1 - k), head = start - span * eased * f.Facing, tail = Mathf.Lerp(start, head, (1 - fade) * 0.7f);
            var inner = strong ? new Color(1f, 0.55f, 0.1f) : Color.Lerp(_color, Color.white, 0.25f);
            _fx.Slash(body, radius, radius * (strong ? 0.6f : 0.42f), tail, head, new Color(inner.r, inner.g, inner.b, 0.85f * fade), new Color(1, 1, 1, fade));
        }

        void Trail(Fighter f, Vector3 body)
        {
            float speed = (f.Vel + f.Launch).Length;
            if (f.State == St.Stun && f.Freeze <= 0 && speed > 13)
            {
                if (Due(0.022f)) _fx.Smoke(body, Color.Lerp(new Color(1, 1, 1, 0.6f), new Color(_color.r, _color.g, _color.b, 0.75f), Random.value), Mathf.Clamp(speed / 28, 0.5f, 1.2f));
            }
            else if (f.State == St.Attack && f.Move == MoveId.Stomp && !f.Grounded && Due(0.03f)) _fx.Smoke(body, new Color(1f, 0.6f, 0.2f, 0.6f), 0.7f);
            else if (f.State == St.Attack && f.Move == MoveId.Teleport && Due(0.03f)) _fx.Glitter(body, 0.5f, Color.Lerp(_color, Color.white, 0.5f));
        }

        bool Due(float pause)
        {
            if (Time.time < _next) return false;
            _next = Time.time + pause;
            return true;
        }

        void Number(Fighter f, Vector3 at, float lift)
        {
            if (f.Percent > _percent + 0.1f) _bump = Mathf.Min(1, 0.35f + (f.Percent - _percent) / 14);
            _percent = f.Percent;
            _bump = Mathf.MoveTowards(_bump, 0, 4 * Time.deltaTime);
            _lift = Mathf.MoveTowards(_lift, lift, 8 * Time.deltaTime);
            float y = Rules.KH + 0.6f + _lift;
            _text.Move(new Vector3(_bump * 0.12f * Mathf.Sin(Time.time * 70), y, -1));
            _text.Root.transform.localScale = Vector3.one * (1 + 0.55f * _bump);
            _text.Set(Mathf.FloorToInt(f.Percent) + " %", Color.Lerp(Visuals.ForPercent(f.Percent), Color.white, _bump * 0.7f));
            _fx.Quad(Cell.Solid, at + new Vector3(0, y - 0.3f, 0), 0.86f, 0.11f, 0, new Color(0, 0, 0, 0.75f));      // whose number it is
            _fx.Quad(Cell.Solid, at + new Vector3(0, y - 0.3f, 0), 0.8f, 0.06f, 0, _color);
        }
    }
}
