using Sideswipe.Core;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>Everything visible is made of simple shapes. Can be replaced by real models later.</summary>
    static class Visuals
    {
        public static readonly Color[] TeamColor = { new Color(0.15f, 0.45f, 1f), new Color(1f, 0.5f, 0.1f) };
        public static readonly string[] TeamName = { "BLAU", "ORANGE" };

        public static Transform Shape(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color, float tilt = 0, bool glow = false)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            col.enabled = false;                       // collisions are computed in the core
            Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            if (glow && Glow != null) { r.material = new Material(Glow); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            r.material.color = color;
            return go.transform;
        }

        /// Shines on its own, independent of the lighting of the mod.
        static Shader _glow;
        static Shader Glow => _glow != null ? _glow : _glow = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");

        static void AddLight(Transform root, Vector3 direction, float strength, Color color)
        {
            var l = Group(root, "Licht").gameObject.AddComponent<Light>();
            l.type = LightType.Directional;
            l.transform.rotation = Quaternion.LookRotation(direction);
            l.intensity = strength;
            l.color = color;
            l.shadows = LightShadows.None;
        }

        public static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static void BuildArena(Transform root, Params p)
        {
            const float depth = 4f, wall = 1f;
            float w = p[P.ArenaWidth], h = p[P.ArenaHeight], hw = w / 2, r = p[P.CornerRadius];
            float gb = p[P.GoalBottom], gt = p.GoalTop, goalDepth = p[P.BallRadius] * 2 + 0.5f;
            Color dark = new Color(0.13f, 0.15f, 0.23f), back = new Color(0.07f, 0.08f, 0.14f);

            AddLight(root, new Vector3(0.35f, -0.55f, 1f), 1f, new Color(1f, 0.97f, 0.92f));   // the mod's own light comes from behind the arena
            AddLight(root, new Vector3(-0.5f, 0.3f, 1f), 0.35f, new Color(0.75f, 0.85f, 1f));

            Shape(root, PrimitiveType.Cube, new Vector3(0, h / 2, depth / 2 + 0.25f), new Vector3(w + 2 * goalDepth + 2, h + 2, 0.5f), back);
            Shape(root, PrimitiveType.Cube, new Vector3(0, -wall / 2, 0), new Vector3(w + 2 * wall, wall, depth), dark);
            Shape(root, PrimitiveType.Cube, new Vector3(0, h + wall / 2, 0), new Vector3(w + 2 * wall, wall, depth), dark);
            Shape(root, PrimitiveType.Cube, new Vector3(0, h / 2, depth / 2 - 0.05f), new Vector3(0.15f, h, 0.05f), dark);

            for (int i = 0; i < 36; i++)                  // centre circle
            {
                float a = i * Mathf.PI / 18;
                Shape(root, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 2.6f, h / 2 + Mathf.Sin(a) * 2.6f, depth / 2 - 0.05f), new Vector3(0.12f, 0.48f, 0.05f), new Color(0.75f, 0.78f, 0.9f), a * Mathf.Rad2Deg, true);
            }

            for (int team = 0; team < 2; team++)
            {
                float s = team == 0 ? -1 : 1;
                Color c = TeamColor[team];
                Shape(root, PrimitiveType.Cube, new Vector3(s * (hw + wall / 2), gb / 2, 0), new Vector3(wall, gb, depth), dark);
                Shape(root, PrimitiveType.Cube, new Vector3(s * (hw + wall / 2), (gt + h) / 2, 0), new Vector3(wall, h - gt, depth), dark);
                float gx = s * (hw + goalDepth / 2);
                Shape(root, PrimitiveType.Cube, new Vector3(gx, gb - 0.1f, 0), new Vector3(goalDepth, 0.2f, depth), c);
                Shape(root, PrimitiveType.Cube, new Vector3(gx, gt + 0.1f, 0), new Vector3(goalDepth, 0.2f, depth), c);
                Shape(root, PrimitiveType.Cube, new Vector3(gx, (gb + gt) / 2, depth / 2 - 0.1f), new Vector3(goalDepth, gt - gb, 0.1f), c * 0.45f);

                for (int i = 0; i <= 4; i++)              // net
                {
                    Shape(root, PrimitiveType.Cube, new Vector3(gx, gb + (gt - gb) * i / 4f, depth / 2 - 0.2f), new Vector3(goalDepth, 0.05f, 0.05f), Color.white, 0, true);
                    Shape(root, PrimitiveType.Cube, new Vector3(gx - goalDepth / 2 + goalDepth * i / 4f, (gb + gt) / 2, depth / 2 - 0.2f), new Vector3(0.05f, gt - gb, 0.05f), Color.white, 0, true);
                }
                Shape(root, PrimitiveType.Cube, new Vector3(s * (hw + goalDepth + 0.1f), (gb + gt) / 2, 0), new Vector3(0.2f, gt - gb + 0.4f, depth), dark);   // back of the goal
                Shape(root, PrimitiveType.Cube, new Vector3(s * hw / 2, 0.03f, -depth / 2), new Vector3(hw, 0.12f, 0.1f), c, 0, true);   // light strips show whose half it is
                Shape(root, PrimitiveType.Cube, new Vector3(s * hw / 2, h - 0.03f, -depth / 2), new Vector3(hw, 0.12f, 0.1f), c, 0, true);
                Shape(root, PrimitiveType.Cube, new Vector3(s * hw / 2, h / 2, depth / 2), new Vector3(hw - 0.2f, h, 0.02f), Color.Lerp(back, c, 0.16f));

                if (r < 0.2f) continue;
                const int parts = 6;
                for (int i = 0; i < parts; i++)
                {
                    float a = (i + 0.5f) / parts * Mathf.PI / 2, len = r * Mathf.PI / 2 / parts * 1.15f;
                    var outward = new Vector3(s * Mathf.Cos(a), -Mathf.Sin(a), 0);
                    float tilt = Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg;
                    Vector3 low = new Vector3(s * (hw - r), r, 0) + outward * (r + 0.1f);
                    Shape(root, PrimitiveType.Cube, low, new Vector3(0.2f, len, depth), dark, tilt);
                    Shape(root, PrimitiveType.Cube, new Vector3(low.x, h - low.y, 0), new Vector3(0.2f, len, depth), dark, -tilt);
                }
            }
        }

        public static Transform BuildPad(Transform root, Vector3 pos)
        {
            var pad = Group(root, "Boost-Pad");
            pad.localPosition = pos;
            Color gold = new Color(1f, 0.75f, 0.1f);
            Shape(pad, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.75f, gold, 0, true);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5;
                Shape(pad, PrimitiveType.Cube, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.7f, new Vector3(0.12f, 0.4f, 0.2f), new Color(1f, 0.93f, 0.7f), a * Mathf.Rad2Deg, true);
            }
            return pad;
        }

        public static Transform BuildBall(Transform root, Params p)
        {
            var ball = Group(root, "Ball");
            float d = p[P.BallRadius] * 2;
            Shape(ball, PrimitiveType.Sphere, Vector3.zero, Vector3.one * d, new Color(0.92f, 0.92f, 0.95f));
            for (int i = 0; i < 6; i++)                // spots make the spin visible
            {
                float a = i * Mathf.PI / 3;
                Shape(ball, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a), Mathf.Sin(a), -0.5f).normalized * d * 0.44f, Vector3.one * d * 0.2f, new Color(0.25f, 0.27f, 0.35f));
            }
            return ball;
        }

        /// The car points along +x. The flame is the last child.
        public static Transform BuildCar(Transform root, float radius, Color team, Color player, out GameObject flame)
        {
            var car = Group(root, "Auto");
            float r = radius;
            Color glass = new Color(0.12f, 0.16f, 0.24f), dark = new Color(0.1f, 0.1f, 0.12f), metal = new Color(0.75f, 0.77f, 0.82f);
            Transform Box(float x, float y, float z, float sx, float sy, float sz, Color c, float tilt = 0) => Shape(car, PrimitiveType.Cube, new Vector3(x, y, z) * r, new Vector3(sx, sy, sz) * r, c, tilt);
            Box(0, -0.22f, 0, 2.1f, 0.34f, 1.15f, team);                       // body
            Box(0.72f, -0.06f, 0, 0.72f, 0.22f, 1.05f, team, -9f);             // sloping bonnet
            Box(-0.72f, 0f, 0, 0.6f, 0.26f, 1.05f, team);                      // rear
            Box(-0.1f, -0.38f, 0, 1.9f, 0.1f, 1.22f, dark);                    // skirt
            Box(-0.12f, 0.2f, 0, 0.95f, 0.34f, 0.96f, glass);                  // cabin
            Box(0.36f, 0.16f, 0, 0.36f, 0.08f, 0.94f, glass, -48f);            // windscreen
            Box(-0.14f, 0.4f, 0, 0.8f, 0.09f, 1f, player);                     // roof in player colour
            Box(0.1f, -0.2f, -0.585f, 1.1f, 0.12f, 0.02f, player);             // stripe on the side we see
            Box(0.1f, -0.2f, 0.585f, 1.1f, 0.12f, 0.02f, player);
            Box(-0.98f, 0.42f, 0, 0.3f, 0.07f, 1.3f, player, 8f);              // spoiler
            foreach (float z in new[] { -0.42f, 0.42f })
            {
                Box(-0.92f, 0.25f, z, 0.08f, 0.3f, 0.08f, dark);
                Box(1.06f, -0.12f, z, 0.06f, 0.14f, 0.26f, new Color(1f, 0.97f, 0.75f));
                Box(-1.05f, -0.1f, z, 0.05f, 0.12f, 0.28f, new Color(0.9f, 0.1f, 0.1f));
            }
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? 0.66f : -0.66f, z = i % 2 == 0 ? 0.56f : -0.56f;
                Shape(car, PrimitiveType.Cylinder, new Vector3(x, -0.48f, z) * r, new Vector3(0.7f, 0.12f, 0.7f) * r, dark).localRotation = Quaternion.Euler(90, 0, 0);
                Shape(car, PrimitiveType.Cylinder, new Vector3(x, -0.48f, z * 1.03f) * r, new Vector3(0.36f, 0.122f, 0.36f) * r, metal).localRotation = Quaternion.Euler(90, 0, 0);
            }
            var f = Shape(car, PrimitiveType.Sphere, new Vector3(-1.5f * r, -0.1f * r, 0), new Vector3(1.2f, 0.45f, 0.45f) * r, new Color(1f, 0.8f, 0.2f), 0, true);
            flame = f.gameObject;
            flame.SetActive(false);
            return car;
        }
    }
}
