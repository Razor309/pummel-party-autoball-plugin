using System.Collections.Generic;
using UnityEngine;

namespace SlapParty
{
    enum Cell { Disc, Bubble, Ring, Flash, Star, Puff, Solid, Streak }

    /// <summary>All flat effects in one mesh: soft pictures from a computed texture, particles, and slashes. One draw call, however much happens.</summary>
    sealed class Fx
    {
        const int Max = 1500, Px = 128, Cols = 4, Rows = 2;
        static Texture2D _atlas;

        struct Bit
        {
            public Cell Cell; public Vector3 Pos, Vel; public Color From, To;
            public float Age, Life, Size0, Size1, Stretch, Angle, Spin, Gravity, Drag;
        }

        readonly List<Bit> _bits = new List<Bit>();
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();
        readonly Mesh _mesh;
        readonly Material _material;

        public Fx(Transform root)
        {
            var go = new GameObject("Effekte");
            go.transform.SetParent(root, false);
            _mesh = new Mesh { name = "Slap Party Effekte" };
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Atlas() };
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = 5;                       // behind the texts
        }

        public void Destroy() { Object.Destroy(_mesh); Object.Destroy(_material); }

        // ---------------------------------------------------------------- drawing for one frame

        public void Quad(Cell cell, Vector3 at, float w, float h, float degrees, Color color)
        {
            float a = degrees * Mathf.Deg2Rad, cx = Mathf.Cos(a), sx = Mathf.Sin(a);
            var x = new Vector3(cx, sx, 0) * (w / 2);
            var y = new Vector3(-sx, cx, 0) * (h / 2);
            Vector2 u = Corner(cell);
            const float cw = 1f / Cols, ch = 1f / Rows, e = 1f / (Px * Cols);
            int n = _v.Count;
            Add(at - x - y, u + new Vector2(e, e), color); Add(at - x + y, u + new Vector2(e, ch - e), color);
            Add(at + x + y, u + new Vector2(cw - e, ch - e), color); Add(at + x - y, u + new Vector2(cw - e, e), color);
            _t.Add(n); _t.Add(n + 1); _t.Add(n + 2); _t.Add(n); _t.Add(n + 2); _t.Add(n + 3);
        }

        /// A crescent from the angle tail to the angle head, thick at the head and running out at the tail.
        public void Slash(Vector3 centre, float radius, float thick, float tail, float head, Color inner, Color edge)
        {
            const int steps = 18;
            Vector2 uv = Corner(Cell.Solid) + new Vector2(0.5f / Cols, 0.5f / Rows);
            int n = _v.Count;
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps, a = Mathf.Lerp(tail, head, k) * Mathf.Deg2Rad;
                float w = thick * Mathf.Sin(Mathf.PI * Mathf.Min(1f, 0.08f + k * 0.8f)), alpha = k * k;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Add(centre + dir * (radius - w), uv, new Color(inner.r, inner.g, inner.b, 0));
                Add(centre + dir * (radius - w * 0.35f), uv, new Color(inner.r, inner.g, inner.b, inner.a * alpha));
                Add(centre + dir * radius, uv, new Color(edge.r, edge.g, edge.b, edge.a * alpha));
                Add(centre + dir * (radius + 0.05f), uv, new Color(edge.r, edge.g, edge.b, 0));
                if (i == 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    int p = n + (i - 1) * 4 + j, q = p + 4;
                    _t.Add(p); _t.Add(p + 1); _t.Add(q + 1); _t.Add(p); _t.Add(q + 1); _t.Add(q);
                }
            }
        }

        void Add(Vector3 p, Vector2 uv, Color c) { _v.Add(p); _uv.Add(uv); _c.Add(c); }
        static Vector2 Corner(Cell c) => new Vector2((int)c % Cols / (float)Cols, (int)c / Cols / (float)Rows);

        // ---------------------------------------------------------------- particles

        void Emit(Bit b) { if (_bits.Count < Max) _bits.Add(b); }
        static float R(float a, float b) => Random.Range(a, b);
        static Color Fade(Color c, float a = 0) => new Color(c.r, c.g, c.b, a);

        public void Pop(Cell cell, Vector3 at, float from, float to, float life, Color color, float angle = 0, float stretch = 1)
            => Emit(new Bit { Cell = cell, Pos = at, Size0 = from, Size1 = to, Life = life, From = color, To = Fade(color), Angle = angle, Stretch = stretch });

        public void Dust(Vector3 at, int count, float speed, float side = 0)
        {
            for (int i = 0; i < count; i++)
            {
                float x = side != 0 ? side * R(0.4f, 1f) : (i % 2 == 0 ? 1 : -1) * R(0.4f, 1f);
                var c = Color.Lerp(new Color(0.85f, 0.8f, 0.78f, 0.6f), new Color(0.65f, 0.6f, 0.68f, 0.5f), Random.value);
                Emit(new Bit { Cell = Cell.Puff, Pos = at + new Vector3(x * 0.3f, 0.12f, 0), Vel = new Vector3(x * speed, R(0.2f, 0.5f) * speed, 0), Drag = 4, Life = R(0.3f, 0.55f), Size0 = 0.25f, Size1 = R(0.5f, 0.9f), From = c, To = Fade(c), Angle = R(0, 360), Spin = R(-90, 90), Stretch = 1 });
            }
        }

        public void Sparks(Vector3 at, Vector2 dir, float spread, int count, float speed, Color color)
        {
            float a = dir.sqrMagnitude < 0.01f ? 90 : Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            if (dir.sqrMagnitude < 0.01f) spread = 180;
            for (int i = 0; i < count; i++)
            {
                float b = (a + R(-spread, spread)) * Mathf.Deg2Rad, s = speed * R(0.35f, 1f);
                Emit(new Bit { Cell = Cell.Streak, Pos = at, Vel = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * s, Gravity = 14, Drag = 3, Life = R(0.25f, 0.55f), Size0 = R(0.12f, 0.2f), Size1 = 0.03f, Stretch = 5, From = Color.Lerp(color, Color.white, R(0.2f, 0.8f)), To = Fade(color) });
            }
        }

        public void Smoke(Vector3 at, Color color, float size)
            => Emit(new Bit { Cell = Cell.Puff, Pos = at + new Vector3(R(-0.2f, 0.2f), R(-0.2f, 0.2f), 0.2f), Vel = new Vector3(R(-0.6f, 0.6f), R(0, 0.8f), 0), Life = R(0.35f, 0.6f), Size0 = size, Size1 = size * 0.3f, From = color, To = Fade(color), Angle = R(0, 360), Spin = R(-120, 120), Stretch = 1 });

        public void Glitter(Vector3 at, float radius, Color color)
            => Emit(new Bit { Cell = Cell.Star, Pos = at + (Vector3)(Random.insideUnitCircle * radius), Vel = Vector3.up * R(1f, 3f), Life = R(0.25f, 0.5f), Size0 = R(0.15f, 0.35f), Size1 = 0, From = color, To = color, Spin = 200, Stretch = 1 });

        /// <summary>A hit: flash, ring and sparks in the direction of flight. power 0..1</summary>
        public void Hit(Vector3 at, Vector2 dir, float power, Color color)
        {
            float s = Mathf.Lerp(1.1f, 3.4f, power);
            var hot = Color.Lerp(Color.white, new Color(1f, 0.75f, 0.2f), power);
            Pop(Cell.Disc, at, s * 1.3f, s * 1.6f, 0.16f, new Color(hot.r, hot.g, hot.b, 0.6f));
            Pop(Cell.Flash, at, s * 0.6f, s, 0.17f, hot, R(0, 45));
            Pop(Cell.Flash, at, s * 0.4f, s * 0.6f, 0.13f, Color.white, R(0, 45));
            Pop(Cell.Ring, at, s * 0.3f, s * 1.3f, 0.28f, new Color(color.r, color.g, color.b, 0.9f));
            Sparks(at, dir, Mathf.Lerp(60, 35, power), (int)Mathf.Lerp(6, 26, power), Mathf.Lerp(8, 24, power), Color.Lerp(color, hot, 0.5f));
            if (power < 0.75f) return;
            for (int i = 0; i < 8; i++) Smoke(at, new Color(0.9f, 0.85f, 0.8f, 0.55f), R(0.5f, 1f));
        }

        public void Block(Vector3 at, Color color)
        {
            Pop(Cell.Ring, at, 0.4f, 2.2f, 0.25f, new Color(0.7f, 0.9f, 1f, 0.9f));
            Pop(Cell.Flash, at, 0.5f, 1.2f, 0.12f, Color.white, 22);
            Sparks(at, Vector2.zero, 180, 9, 9, Color.Lerp(color, new Color(0.6f, 0.85f, 1f), 0.6f));
        }

        /// <summary>Someone leaves the picture: a beam from the border back onto the stage.</summary>
        public void Out(Vector3 at, Color color)
        {
            Vector2 dir = ((Vector2)(new Vector3(0, 3, 0) - at)).normalized;
            float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            const float len = 13;
            var mid = at + (Vector3)dir * (len * 0.45f);
            Pop(Cell.Streak, mid, 5.5f, 1f, 0.7f, new Color(color.r, color.g, color.b, 0.85f), a, len / 3.2f);
            Pop(Cell.Streak, mid, 2.4f, 0.3f, 0.55f, Color.white, a, len / 1.4f);
            Pop(Cell.Disc, at, 8, 11, 0.4f, new Color(color.r, color.g, color.b, 0.7f));
            Pop(Cell.Flash, at, 4, 9, 0.35f, Color.white, R(0, 45));
            Pop(Cell.Ring, at, 1, 12, 0.6f, color);
            Pop(Cell.Ring, at, 1, 7, 0.45f, Color.white);
            Sparks(at, dir, 50, 45, 34, color);
            for (int i = 0; i < 14; i++)
            {
                var v = Quaternion.Euler(0, 0, R(-45, 45)) * dir * R(6, 20);
                Emit(new Bit { Cell = Cell.Star, Pos = at, Vel = v, Gravity = 10, Drag = 1, Life = R(0.7f, 1.2f), Size0 = R(0.4f, 0.9f), Size1 = 0, From = Color.Lerp(color, Color.white, R(0, 0.7f)), To = color, Spin = R(-400, 400), Stretch = 1 });
            }
        }

        // ---------------------------------------------------------------- once per frame, after everything was drawn

        public void Flush(float dt)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits[i] = _bits[_bits.Count - 1]; _bits.RemoveAt(_bits.Count - 1); continue; }
                b.Vel += Vector3.down * (b.Gravity * dt);
                b.Vel *= Mathf.Exp(-b.Drag * dt);
                b.Pos += b.Vel * dt;
                b.Angle += b.Spin * dt;
                _bits[i] = b;
                float k = b.Age / b.Life, size = Mathf.Lerp(b.Size0, b.Size1, 1 - (1 - k) * (1 - k));
                float angle = b.Cell == Cell.Streak && b.Vel.sqrMagnitude > 0.01f ? Mathf.Atan2(b.Vel.y, b.Vel.x) * Mathf.Rad2Deg : b.Angle;
                Quad(b.Cell, b.Pos, size * b.Stretch, size, angle, Color.Lerp(b.From, b.To, k * k));
            }
            _mesh.Clear();
            _mesh.SetVertices(_v); _mesh.SetUVs(0, _uv); _mesh.SetColors(_c); _mesh.SetTriangles(_t, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 500);
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
        }

        // ---------------------------------------------------------------- pictures

        static Texture2D Atlas()
        {
            if (_atlas != null) return _atlas;
            var data = new Color32[Px * Cols * Px * Rows];
            for (int c = 0; c < Cols * Rows; c++)
                for (int y = 0; y < Px; y++)
                    for (int x = 0; x < Px; x++)
                    {
                        var p = new Vector2((x + 0.5f) / Px * 2 - 1, (y + 0.5f) / Px * 2 - 1);
                        byte a = (byte)(255 * Mathf.Clamp01(Alpha((Cell)c, p)));
                        data[(c / Cols * Px + y) * Px * Cols + c % Cols * Px + x] = new Color32(255, 255, 255, a);
                    }
            _atlas = new Texture2D(Px * Cols, Px * Rows, TextureFormat.RGBA32, false) { name = "Slap Party Effekte", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset };
            _atlas.SetPixels32(data);
            _atlas.Apply(false, true);
            return _atlas;
        }

        static float Alpha(Cell cell, Vector2 p)
        {
            float r = p.magnitude, a = Mathf.Atan2(p.y, p.x);
            switch (cell)
            {
                case Cell.Disc: return Mathf.Pow(Mathf.Clamp01(1 - r), 2);
                case Cell.Bubble:                                                     // thin skin, bright rim, a highlight at the top left
                    float skin = r < 0.94f ? 0.16f + 0.8f * Mathf.Pow(r / 0.94f, 5) : 0;
                    return Mathf.Max(skin * Edge(0.94f - r), 0.8f * Mathf.Clamp01(1 - (new Vector2((p.x + 0.38f) * 1.0f + (p.y - 0.45f) * 0.6f, (p.y - 0.45f) - (p.x + 0.38f) * 0.6f)).magnitude * 4.5f));
                case Cell.Ring: return Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(r - 0.82f) / 0.15f), 1.5f);
                case Cell.Flash: return Edge((0.22f + 0.74f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4)), 7) * (Mathf.Abs(Mathf.Cos(a * 2)) > 0.7f ? 1f : 0.65f)) - r);
                case Cell.Star:
                    float t = Mathf.Repeat(a / (2 * Mathf.PI) * 5 - 1.25f + 0.5f, 1) - 0.5f;      // one of the five points up
                    return Edge(Mathf.Lerp(0.95f, 0.42f, Mathf.Pow(Mathf.Abs(t) * 2, 1.1f)) - r);
                case Cell.Puff: return Mathf.Clamp01((0.84f + 0.05f * Mathf.Sin(a * 5) + 0.04f * Mathf.Sin(a * 9 + 1) - r) * 5);
                case Cell.Solid: return 1;
                default: return Mathf.Clamp01(1 - Mathf.Abs(p.x)) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(p.y) / Mathf.Max(0.05f, 1 - Mathf.Abs(p.x))), 1.3f) * 1.6f;
            }
        }

        static float Edge(float inside) => Mathf.Clamp01(inside * Px / 3f);
    }
}
