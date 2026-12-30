using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Dodgeball
{
    /// <summary>Materials and pictures, all computed. A mod scene only has the shaders "Standard" and "Sprites/Default".</summary>
    sealed class Paint
    {
        readonly List<Object> _own = new List<Object>();
        readonly Shader _flat = Shader.Find("Sprites/Default");
        public readonly Material Disc, Trail, Glow, Puff, Ring, Line, Dark;

        public Paint()
        {
            Disc = Cover(Round(r => Mathf.SmoothStep(1, 0, (r - 0.62f) / 0.38f) * 0.95f));
            Puff = Cover(Round(r => Mathf.Pow(Mathf.Clamp01(1 - r), 1.2f), 0.45f));
            Glow = Bright(Round(r => Mathf.Pow(Mathf.Clamp01(1 - r), 2)));
            Ring = Bright(Round(r => Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.07f, 2))));
            Trail = Cover(Across()); Line = Bright(Across());
            Dark = Keep(new Material(Shader.Find("Standard") ?? _flat) { color = new Color(0.08f, 0.08f, 0.09f) });
        }

        T Keep<T>(T o) where T : Object { _own.Add(o); return o; }
        public void Destroy() { foreach (var o in _own) Object.Destroy(o); }

        Material Cover(Texture t) => Keep(new Material(_flat) { mainTexture = t });

        /// Brightens what is behind it. The sprite shader draws colour * alpha over background * (1 - alpha): with the colour raised and the
        /// alpha lowered by the same factor hardly anything of the background is taken away.
        Material Bright(Texture t) => Keep(new Material(_flat) { mainTexture = t, color = new Color(16, 16, 16, 1 / 16f) });

        Texture2D Draw(int w, int h, System.Func<int, int, float> alpha)
        {
            var t = Keep(new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp });
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha(x, y))));
            t.Apply();
            return t;
        }

        /// rough: how much clouds eat into it.
        Texture2D Round(System.Func<float, float> alpha, float rough = 0) => Draw(64, 64, (x, y) =>
        {
            float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
            if (r >= 1) return 0;
            return alpha(r) * (1 - rough * 2 * Mathf.PerlinNoise(x * 0.11f + 3, y * 0.11f + 7));
        });

        /// For lines: bright in the middle, soft at both edges.
        Texture2D Across() => Draw(4, 32, (x, y) => Mathf.Pow(Mathf.Sin(Mathf.PI * (y + 0.5f) / 32), 1.6f));
    }

    /// <summary>Everything that flashes for a moment. Particles turn towards every camera on their own, so split screen works too.</summary>
    sealed class Effects
    {
        sealed class Bolt { public LineRenderer Line; public float Age = 9; public Color Color; }

        const float BoltSeconds = 0.4f;                             // in the original visible for more than 0.3 s
        readonly Transform _root;
        readonly ParticleSystem _puffs, _glows, _sparks, _rings, _flatRings;
        readonly Bolt[] _bolts = new Bolt[12];
        int _next;

        public Effects(Transform parent, Paint paint)
        {
            _root = new GameObject("Effekte").transform;
            _root.SetParent(parent, false);
            _puffs = System(_root, "Dunst", paint.Puff, 0.5f, 1);
            _glows = System(_root, "Leuchten", paint.Glow, 0.8f, 1);
            _rings = System(_root, "Ringe", paint.Ring, 0.15f, 1);
            _flatRings = System(_root, "Flache Ringe", paint.Ring, 0.15f, 1);
            _flatRings.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            _sparks = System(_root, "Funken", paint.Glow, 1, 0.3f);
            var main = _sparks.main; main.gravityModifier = 0.8f;
            var look = _sparks.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch; look.velocityScale = 0.05f; look.lengthScale = 1.5f;
            for (int i = 0; i < _bolts.Length; i++)
            {
                var go = new GameObject("Zacken"); go.transform.SetParent(_root, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = paint.Line; line.useWorldSpace = true; line.enabled = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.widthCurve = AnimationCurve.Linear(0, 0.26f, 1, 0.05f);
                _bolts[i] = new Bolt { Line = line };
            }
        }

        /// A particle system that emits nothing by itself. The size goes from "from" to "to" while it fades out.
        public static ParticleSystem System(Transform parent, string name, Material material, float from, float to, bool world = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var s = go.AddComponent<ParticleSystem>();
            var emission = s.emission; emission.enabled = false;
            var shape = s.shape; shape.enabled = false;
            var main = s.main;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = 600;
            if (world)
            {
                var size = s.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, from, 0, 2 * (to - from)), new Keyframe(1, to, 0, 0)));
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0, 1) });
                var color = s.colorOverLifetime; color.enabled = true; color.color = new ParticleSystem.MinMaxGradient(fade);
            }
            var look = go.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = material; look.maxParticleSize = 5;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; look.receiveShadows = false;
            s.Play();
            return s;
        }

        public static void Emit(ParticleSystem s, Vector3 at, Vector3 speed, float size, float life, Color c)
            => s.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startSize = size, startLifetime = life, startColor = c, rotation = Random.value * 360 }, 1);

        void Sparks(Vector3 at, Color c, int count, float speed, float size, float life)
        {
            for (int i = 0; i < count; i++)
                Emit(_sparks, at, Random.onUnitSphere * speed * Random.Range(0.35f, 1f), size, life * Random.Range(0.5f, 1.2f), Color.Lerp(c, Color.white, Random.value * 0.5f));
        }

        /// Air blast: a short haze in front of the body. Thin, the rocket behind it has to stay visible.
        public void Blast(Vector3 eye, Vector3 aim)
        {
            for (int i = 0; i < 9; i++)
                Emit(_puffs, eye + aim * 0.8f + Random.insideUnitSphere * 0.2f, aim * Random.Range(3f, 9f) + Random.insideUnitSphere * 1.5f, Random.Range(0.7f, 1.3f), Random.Range(0.18f, 0.32f), new Color(0.9f, 0.95f, 1, 0.2f));
        }

        /// The rocket turns round: ring and jagged lightning in the colour of whoever hit it.
        public void Deflect(Vector3 at, Color c)
        {
            Emit(_glows, at, Vector3.zero, 3.2f, 0.2f, Color.Lerp(c, Color.white, 0.4f));
            Emit(_rings, at, Vector3.zero, 3.4f, 0.35f, c);
            Sparks(at, c, 14, 7, 0.14f, 0.35f);
            for (int i = 0; i < 4; i++)
            {
                var b = _bolts[_next++ % _bolts.Length];
                b.Age = 0; b.Color = Color.Lerp(c, Color.white, i == 0 ? 0.7f : 0.25f);
                Vector3 way = Random.onUnitSphere * Random.Range(0.25f, 0.4f), p = at;
                b.Line.positionCount = 5;
                for (int k = 0; k < 5; k++) { b.Line.SetPosition(k, p); p += way + Random.insideUnitSphere * 0.3f; }
            }
        }

        public void Explode(Vector3 at)
        {
            Emit(_glows, at, Vector3.zero, 5, 0.18f, new Color(1, 0.75f, 0.4f));
            Emit(_glows, at, Vector3.zero, 4, 0.45f, new Color(1, 0.45f, 0.1f));
            Emit(_flatRings, new Vector3(at.x, Mathf.Max(at.y, 0.2f), at.z), Vector3.zero, 6, 0.4f, new Color(1, 0.55f, 0.2f));      // lies flat like in the original, an upright one is cut off by the floor
            for (int i = 0; i < 16; i++)                             // smoke first, the fire covers it
                Emit(_puffs, at + Random.insideUnitSphere * 0.5f, Random.onUnitSphere * Random.Range(0.6f, 2f) + Vector3.up * 0.8f, Random.Range(1.3f, 2.2f), Random.Range(0.6f, 1.1f), new Color(0.2f, 0.12f, 0.09f, 0.55f));
            for (int i = 0; i < 26; i++)
                Emit(_puffs, at + Random.insideUnitSphere * 0.4f, Random.onUnitSphere * Random.Range(1.5f, 4.5f), Random.Range(1f, 1.9f), Random.Range(0.22f, 0.5f), Color.Lerp(new Color(1, 0.88f, 0.45f), new Color(1, 0.38f, 0.05f), Random.value));
            Sparks(at, new Color(1, 0.6f, 0.15f), 45, 13, 0.17f, 0.7f);
        }

        /// A new rocket in the middle of the hall.
        public void Launch(Vector3 at)
        {
            Emit(_glows, at, Vector3.zero, 4, 0.3f, Color.white);
            Emit(_rings, at, Vector3.zero, 3, 0.4f, new Color(1, 1, 1, 0.7f));
        }

        public void Step(float seconds)
        {
            foreach (var b in _bolts)
            {
                b.Age += seconds;
                b.Line.enabled = b.Age < BoltSeconds;
                if (!b.Line.enabled) continue;
                var c = b.Color; c.a = 1 - b.Age / BoltSeconds;
                b.Line.startColor = b.Line.endColor = c;
            }
        }

        public void Clear()
        {
            foreach (var s in new[] { _puffs, _glows, _sparks, _rings, _flatRings }) s.Clear();
            foreach (var b in _bolts) { b.Age = 9; b.Line.enabled = false; }
        }
    }
}
