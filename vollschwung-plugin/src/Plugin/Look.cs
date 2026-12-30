using System.Collections.Generic;
using UnityEngine;
using Vollschwung.Core;
using Canvas = Vollschwung.Core.Canvas;

namespace Vollschwung
{
    static class Look
    {
        static Texture2D _texture;

        public static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static Texture2D Texture()
        {
            if (_texture != null) return _texture;
            byte[] a = Canvas.Texture(); var data = new Color32[a.Length];
            for (int i = 0; i < a.Length; i++) data[i] = new Color32(255, 255, 255, a[i]);
            _texture = new Texture2D(Canvas.Px * Canvas.Cols, Canvas.Px * Canvas.Rows, TextureFormat.RGBA32, false) { name = "Vollschwung", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset };
            _texture.SetPixels32(data);
            _texture.Apply(false, true);
            return _texture;
        }

        public static Color ToUnity(Col c) => new Color(c.R, c.G, c.B, c.A);
        public static Col ToCore(Color c) => new Col(c.r, c.g, c.b, 1);

        /// A bat along +y, the grip at 0. 0.95 long.
        public static GameObject Bat(Transform parent, Color color)
        {
            var go = new GameObject("Schlaeger");
            go.transform.SetParent(parent, false);
            float[] y = { -0.13f, -0.11f, -0.09f, 0.18f, 0.45f, 0.75f, 0.86f, 0.9f }, r = { 0, 0.05f, 0.028f, 0.03f, 0.062f, 0.078f, 0.066f, 0 };
            const int n = 14; var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < y.Length; i++)
                for (int k = 0; k <= n; k++) { float a = k * Mathf.PI * 2 / n; v.Add(new Vector3(Mathf.Cos(a) * r[i], y[i], Mathf.Sin(a) * r[i])); }
            for (int i = 0; i + 1 < y.Length; i++)
                for (int k = 0; k < n; k++) { int p = i * (n + 1) + k, q = p + n + 1; t.Add(p); t.Add(q); t.Add(q + 1); t.Add(p); t.Add(q + 1); t.Add(p + 1); }
            var mesh = new Mesh { name = "Schlaeger" };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = new Material(Shader.Find("Standard")) { color = Color.Lerp(color, Color.white, 0.25f) };
            m.SetFloat("_Glossiness", 0.55f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * 0.35f);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }
    }

    /// <summary>Shows a Canvas in the game.</summary>
    sealed class Picture
    {
        public readonly Canvas Canvas = new Canvas();
        readonly Mesh _mesh; readonly Material _material; readonly GameObject _go;
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(); readonly List<Color> _c = new List<Color>();

        public Picture(Transform parent, string name, int order)
        {
            _go = new GameObject(name);
            _go.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "Vollschwung " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = _go.AddComponent<MeshRenderer>();
            _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Look.Texture() };
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingOrder = order;
        }

        public Transform Transform => _go.transform;
        public float Alpha { set { _material.color = new Color(1, 1, 1, value); if (_go.activeSelf != value > 0.003f) _go.SetActive(value > 0.003f); } }

        public void Show()
        {
            _v.Clear(); _uv.Clear(); _c.Clear();
            foreach (var p in Canvas.Points) { _v.Add(new Vector3(p.X, p.Y, p.Z)); _uv.Add(new Vector2(p.U, p.V)); _c.Add(new Color(p.C.R, p.C.G, p.C.B, p.C.A)); }
            _mesh.Clear();
            _mesh.SetVertices(_v); _mesh.SetUVs(0, _uv); _mesh.SetColors(_c); _mesh.SetTriangles(Canvas.Triangles, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 500);
        }

        public void Destroy() { Object.Destroy(_mesh); Object.Destroy(_material); }
    }

    /// <summary>Bulges the finished picture for a moment, as its last step. It must not touch the camera's target: the Mod Editor sets that itself in every
    /// frame, so the first try with a second camera showed one frozen picture for 0.3 s. If anything goes wrong it stays off and only the shaking remains.</summary>
    sealed class Warp
    {
        /// Sits on the camera only while the picture bulges.
        sealed class Lens : MonoBehaviour
        {
            public Warp Warp;
            void OnRenderImage(RenderTexture from, RenderTexture to) { if (Warp == null || !Warp.Draw(from, to)) Graphics.Blit(from, to); }
        }

        const int Nx = 32, Ny = 18; const float Length = 0.3f, Rest = 0.8f;
        readonly Vector2[] _v = new Vector2[(Nx + 1) * (Ny + 1)];
        Lens _lens; Material _material; float _left, _power, _next; bool _broken; Vector2 _middle;

        public void Start(Camera cam, Vector3 at, float power)
        {
            if (_broken || cam == null || !Plugin.WarpOn || Time.time < _next) return;
            try
            {
                if (_material == null) _material = new Material(Shader.Find("Hidden/BlitCopy") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"));
                if (_lens == null) { _lens = cam.gameObject.AddComponent<Lens>(); _lens.Warp = this; }
                var p = cam.WorldToViewportPoint(at);
                _middle = new Vector2(p.x, p.y); _power = power; _left = Length; _next = Time.time + Rest;
                _lens.enabled = true;
            }
            catch (System.Exception e) { Fail(e); }
        }

        void Fail(System.Exception e) { _broken = true; Stop(); Plugin.Log.LogWarning("Verzerrung geht hier nicht, es bleibt beim Wackeln: " + e.Message); }

        public void Update(float dt) { if (_left > 0 && (_left -= dt) <= 0) Stop(); }

        bool Draw(RenderTexture from, RenderTexture to)
        {
            if (_left <= 0 || _broken) return false;
            float k = 1 - _left / Length, aspect = from.width / (float)from.height, wave = k;
            for (int y = 0; y <= Ny; y++) for (int x = 0; x <= Nx; x++)
            {
                var p = new Vector2(x / (float)Nx, y / (float)Ny); var d = p - _middle; d.x *= aspect;
                float r = d.magnitude, edge = Mathf.Min(1, Mathf.Min(Mathf.Min(p.x, 1 - p.x), Mathf.Min(p.y, 1 - p.y)) * 8);     // the border stays, or black corners would show
                float push = _power * (1 - k) * Mathf.Exp(-Mathf.Pow((r - wave) / 0.22f, 2)) * edge;
                if (r > 0.001f) d *= 1 + push / r;
                d.x /= aspect; _v[y * (Nx + 1) + x] = _middle + d;
            }
            bool pushed = false;
            try
            {
                Graphics.SetRenderTarget(to);
                _material.mainTexture = from;
                GL.PushMatrix(); pushed = true;
                GL.LoadOrtho();
                _material.SetPass(0);
                GL.Begin(GL.QUADS); GL.Color(Color.white);
                for (int y = 0; y < Ny; y++) for (int x = 0; x < Nx; x++) { Corner(x, y); Corner(x, y + 1); Corner(x + 1, y + 1); Corner(x + 1, y); }
                GL.End();
                return true;
            }
            catch (System.Exception e) { Fail(e); return false; }
            finally { if (pushed) GL.PopMatrix(); }
        }

        void Corner(int x, int y) { var v = _v[y * (Nx + 1) + x]; GL.TexCoord2(x / (float)Nx, y / (float)Ny); GL.Vertex3(v.x, v.y, 0); }

        public void Stop() { _left = 0; if (_lens != null) _lens.enabled = false; }

        public void Destroy()
        {
            Stop();
            if (_lens != null) Object.Destroy(_lens);
            if (_material != null) Object.Destroy(_material);
        }
    }
}
