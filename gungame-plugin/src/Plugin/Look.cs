using System.Collections.Generic;
using UnityEngine;

namespace GunGame
{
    /// <summary>The blade in the hand and the pillar of light, both built here. A mod scene only has the shaders "Standard" and "Sprites/Default".</summary>
    sealed class Look
    {
        sealed class Light { public Transform Pillar, Follow; public Material Paint; public float From; }

        const float PillarSeconds = 0.9f;
        static readonly Color Blue = new Color32(0x7d, 0xc8, 0xf8, 255);
        readonly List<Object> _own = new List<Object>();
        readonly List<Light> _lights = new List<Light>();
        readonly Shader _flat = Shader.Find("Sprites/Default");
        readonly Material _steel, _grip;

        public Look()
        {
            var solid = Shader.Find("Standard") ?? _flat;
            _steel = Keep(new Material(solid) { color = new Color(0.86f, 0.9f, 0.95f) });
            _grip = Keep(new Material(solid) { color = new Color(0.12f, 0.12f, 0.14f) });
        }

        T Keep<T>(T o) where T : Object { _own.Add(o); return o; }

        /// Grip at the origin, blade along +Z, like the weapons of the mod. A little larger than real, so that it is seen from behind.
        public GameObject Blade(Transform hand)
        {
            var root = new GameObject("Klinge");
            root.transform.SetParent(hand, false);
            Part(root, new Vector3(0, 0, 0), new Vector3(0.04f, 0.045f, 0.16f), _grip);
            Part(root, new Vector3(0, 0, 0.09f), new Vector3(0.03f, 0.1f, 0.02f), _grip);
            Part(root, new Vector3(0, 0, 0.24f), new Vector3(0.014f, 0.055f, 0.28f), _steel);
            Part(root, new Vector3(0, -0.008f, 0.4f), new Vector3(0.012f, 0.035f, 0.07f), _steel);
            return root;
        }

        static void Part(GameObject parent, Vector3 at, Vector3 size, Material paint)
        {
            var part = Solid(PrimitiveType.Cube, parent.transform, paint);
            part.localPosition = at; part.localScale = size;
        }

        static Transform Solid(PrimitiveType kind, Transform parent, Material paint)
        {
            var go = GameObject.CreatePrimitive(kind);
            var c = go.GetComponent<Collider>();
            c.enabled = false; Object.Destroy(c);                    // Destroy waits until the end of the frame, a shot would not
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = paint;
            return go.transform;
        }

        /// Around whoever has climbed, seen by everybody.
        public void Pillar(Transform follow)
        {
            var paint = new Material(_flat) { color = Blue };
            var t = Solid(PrimitiveType.Cylinder, null, paint);
            t.name = "Lichtsaeule";
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lights.Add(new Light { Pillar = t, Follow = follow, Paint = paint, From = Time.time });
            Step();
        }

        public void Step()
        {
            for (int i = _lights.Count - 1; i >= 0; i--)
            {
                var l = _lights[i];
                float age = (Time.time - l.From) / PillarSeconds;
                if (age >= 1 || l.Follow == null) { Remove(l); _lights.RemoveAt(i); continue; }
                l.Pillar.position = l.Follow.position + Vector3.up * 3;
                float wide = Mathf.Lerp(1.1f, 0.15f, age * age);
                l.Pillar.localScale = new Vector3(wide, 4, wide);
                l.Paint.color = new Color(Blue.r, Blue.g, Blue.b, 0.45f * (1 - age));
            }
        }

        static void Remove(Light l) { if (l.Pillar != null) Object.Destroy(l.Pillar.gameObject); Object.Destroy(l.Paint); }

        public void Destroy()
        {
            foreach (var l in _lights) Remove(l);
            _lights.Clear();
            foreach (var o in _own) Object.Destroy(o);
        }
    }
}
