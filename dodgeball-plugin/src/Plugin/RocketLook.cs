using Dodgeball.Core;
using UnityEngine;

namespace Dodgeball
{
    /// <summary>One rocket: dark body in a white glow, behind it a trail in the colour of whoever sent it.</summary>
    sealed class RocketLook
    {
        readonly Transform _root, _body;
        readonly TrailRenderer _trail;
        readonly Material _glow, _core, _dark;
        bool _shown;
        Color _color;

        public RocketLook(Transform parent)
        {
            _root = new GameObject("Rakete").transform;
            _root.SetParent(parent, false);
            var flat = Shader.Find("Sprites/Default");              // shines without light
            _glow = new Material(flat) { color = new Color(1, 1, 1, 0.28f) };
            _core = new Material(flat) { color = new Color(1, 1, 1, 0.75f) };
            _dark = new Material(Shader.Find("Standard") ?? flat) { color = new Color(0.08f, 0.08f, 0.09f) };
            Part(PrimitiveType.Sphere, _glow, Vector3.one * 1.1f);
            Part(PrimitiveType.Sphere, _core, Vector3.one * 0.62f);
            _body = Part(PrimitiveType.Capsule, _dark, new Vector3(0.2f, 0.36f, 0.2f));
            _trail = _root.gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = _core;
            _trail.time = 0.5f; _trail.minVertexDistance = 0.1f;
            _trail.widthCurve = AnimationCurve.Linear(0, 0.42f, 1, 0.08f);
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _root.gameObject.SetActive(false);
        }

        Transform Part(PrimitiveType kind, Material m, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(kind);
            var solid = go.GetComponent<Collider>();
            solid.enabled = false; Object.Destroy(solid);           // must not push the players
            go.transform.SetParent(_root, false);
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        public void Show(Vector3 at, Vector3 dir, Color color)
        {
            _root.position = at;
            if (dir.sqrMagnitude > 1e-4f) _body.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0);
            if (!_shown) { _shown = true; _root.gameObject.SetActive(true); _trail.Clear(); _color = Color.clear; }     // otherwise a line from the old place
            if (color == _color) return;
            _color = color;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(color, 0.12f), new GradientColorKey(color, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.85f, 0.3f), new GradientAlphaKey(0, 1) });
            _trail.colorGradient = g;
        }

        public void Hide() { if (_shown) { _shown = false; _root.gameObject.SetActive(false); } }

        public void Destroy() { foreach (var m in new[] { _glow, _core, _dark }) Object.Destroy(m); }     // the objects go with their parent
    }
}
