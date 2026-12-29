using UnityEngine;

namespace Dodgeball
{
    /// <summary>One rocket: dark body in a white disc of light with a soft edge, behind it a trail in the colour of whoever sent it.</summary>
    sealed class RocketLook
    {
        /// A coloured band and a thin white one inside it.
        sealed class Trail
        {
            readonly Transform _at;
            readonly TrailRenderer _band, _inside;

            public Trail(Transform parent, Paint paint)
            {
                _at = new GameObject("Spur").transform; _at.SetParent(parent, false);
                _band = Make(paint.Trail, 0.62f, 0.16f); _inside = Make(paint.Line, 0.17f, 0.03f);     // the band covers, so it keeps its colour in front of the bright floor
                Color(_inside, UnityEngine.Color.white, 0.8f);
            }

            TrailRenderer Make(Material material, float width, float end)
            {
                var go = new GameObject("Band"); go.transform.SetParent(_at, false);
                var t = go.AddComponent<TrailRenderer>();
                t.sharedMaterial = material; t.time = 0.5f; t.minVertexDistance = 0.1f; t.emitting = false;
                t.widthCurve = AnimationCurve.Linear(0, width, 1, end);
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return t;
            }

            static void Color(TrailRenderer t, Color c, float alpha)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(alpha, 0), new GradientAlphaKey(alpha * 0.8f, 0.4f), new GradientAlphaKey(0, 1) });
                t.colorGradient = g;
            }

            public void Begin(Vector3 from, Vector3 at, Color c)
            {
                _at.position = at;
                Color(_band, c, 1);
                foreach (var t in new[] { _band, _inside }) { t.Clear(); t.emitting = true; t.AddPosition(from); }     // otherwise a line from the old place
            }

            public void Move(Vector3 at) => _at.position = at;
            public void End() => _band.emitting = _inside.emitting = false;                                          // stays where it is and fades out
            public void Clear() { End(); _band.Clear(); _inside.Clear(); }
        }

        readonly Transform _root, _body;
        readonly ParticleSystem _disc;
        readonly Trail[] _trails = new Trail[5];                    // at top speed several turns fit into the half second of a trail
        int _trail;
        bool _shown;
        Color _color;
        Vector3 _last;

        public RocketLook(Transform parent, Paint paint)
        {
            _root = new GameObject("Rakete").transform;
            _root.SetParent(parent, false);
            for (int i = 0; i < _trails.Length; i++) _trails[i] = new Trail(parent, paint);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var solid = body.GetComponent<Collider>();
            solid.enabled = false; Object.Destroy(solid);           // must not push the players
            _body = body.transform; _body.SetParent(_root, false); _body.localScale = new Vector3(0.2f, 0.36f, 0.2f);
            var r = body.GetComponent<MeshRenderer>();
            r.sharedMaterial = paint.Dark; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _disc = Effects.System(_root, "Leuchtkugel", paint.Disc, 1, 1, false);
            _root.gameObject.SetActive(false);
        }

        public void Show(Vector3 at, Vector3 dir, Color color)
        {
            _root.position = at;
            if (dir.sqrMagnitude > 1e-4f) _body.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0);
            if (!_shown)
            {
                _root.gameObject.SetActive(true);
                _disc.Clear(); _disc.Play();
                Effects.Emit(_disc, Vector3.zero, Vector3.zero, 1.15f, 1e6f, Color.white);
            }
            if (!_shown || color != _color)
            {
                // What it has flown so far keeps its colour, like in the original.
                _trails[_trail].End();
                _trail = (_trail + 1) % _trails.Length;
                _trails[_trail].Begin(_shown ? _last : at, at, color);
            }
            else _trails[_trail].Move(at);
            _shown = true; _color = color; _last = at;
        }

        public void Hide()
        {
            if (!_shown) return;
            _shown = false;
            _trails[_trail].End();
            _root.gameObject.SetActive(false);
        }

        public void Clear() { Hide(); foreach (var t in _trails) t.Clear(); }
    }
}
