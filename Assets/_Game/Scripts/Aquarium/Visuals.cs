using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DearOcean
{
    public static class Palette
    {
        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        public static Color A(Color c, float alpha) { c.a = alpha; return c; }
    }

    // Runtime materials cloned from the assets ProjectSetup writes to Resources/Materials, so their shaders ship in builds.
    public static class Mats
    {
        static readonly Dictionary<(string, Color, float), Material> cache = new Dictionary<(string, Color, float), Material>();

        static Material Make(string baseName, Color c, float glow)
        {
            var key = (baseName, c, glow);
            if (cache.TryGetValue(key, out var m) && m) return m;
            var src = Resources.Load<Material>("Materials/" + baseName);
            m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = c;
            if (glow > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * glow);
            }
            else if (baseName == "Lit" && finishes.TryGetValue(c, out var f))
            {
                m.SetFloat("_Smoothness", f.smooth);
                m.SetFloat("_Metallic", f.metal);
            }
            return cache[key] = m;
        }

        // The material library: a palette colour has one finish wherever it is used (HallLook.Finishes sets them before
        // the floor is built), so stone, brass, leaves and walls read as different materials under the same light
        static readonly Dictionary<Color, (float smooth, float metal)> finishes = new Dictionary<Color, (float, float)>();
        public static void Finish(Color c, float smooth, float metal = 0) => finishes[c] = (smooth, metal);

        public static Material Lit(Color c, float glow = 0) => Make("Lit", c, glow);
        public static Material Glass(Color c) => Make("Glass", c, 0);
        // Tank fronts: clear face-on, brighter and reflecting the hall toward the edges (Shaders/TankGlass.shader)
        public static Material TankGlass(Color c) => Make("TankGlass", c, 0);

        // Each tiling has its own cached material, so one surface cannot change another.
        static readonly Dictionary<(string, Vector2), Material> textured = new Dictionary<(string, Vector2), Material>();
        public static Material Textured(string textureId, Vector2 tiling)
        {
            var key = (textureId, tiling);
            if (textured.TryGetValue(key, out var m) && m) return m;
            var src = Resources.Load<Material>("Materials/Lit");
            m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = Color.white;
            m.mainTexture = Resources.Load<Texture2D>("Textures/" + textureId);
            m.mainTextureScale = tiling;
            return textured[key] = m;
        }

        // A single small alpha texture gives floor spills a feathered edge.
        static Texture2D poolTexture;
        public static Material Pool(Color c)
        {
            var m = Make("Glass", c, 0);
            if (!poolTexture)
            {
                const int size = 64;
                poolTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                poolTexture.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color(1, 1, 1, a * a);
                }
                poolTexture.SetPixels(pixels); poolTexture.Apply(false, true);
            }
            m.mainTexture = poolTexture;
            return m;
        }

        public static Material Particle()
        {
            var m = Make("Particle", Color.white, 0);
            m.mainTexture = UIKit.Circle.texture;
            return m;
        }
    }

    public static class Shapes
    {
        public static readonly Color Dark = new Color(0.13f, 0.12f, 0.16f);
        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        public static Vector3 S(float s) => new Vector3(s, s, s);

        public static Transform P(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color c,
            Vector3 euler = default, float glow = 0, bool glass = false, bool solid = false, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!solid) Kill(go.GetComponent<Collider>());
            var tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = pos;
            tr.localEulerAngles = euler;
            tr.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = glass ? Mats.Glass(c) : Mats.Lit(c, glow);
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return tr;
        }

        public static void Kill(Object o)
        {
            if (!o) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // Rotation that tips an object's up axis toward dir by deg degrees.
        public static Vector3 Tilt(Vector3 dir, float deg) => Quaternion.AngleAxis(deg, Vector3.Cross(dir, Vector3.up) * -1f).eulerAngles;
        public static Vector3 Along(Vector3 dir) => Quaternion.FromToRotation(Vector3.up, dir).eulerAngles;
    }

    public sealed class ItemTag : MonoBehaviour
    {
        public string itemId;
    }

    // Finished models from the art pipeline (tools/blender_finalize.py) live in Resources/Models/<id>.fbx:
    // an item's template id for creatures and decor, a prop's name for the hall. Without one, code builds a placeholder.
    public static class ModelLibrary
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

        public static GameObject Get(string id)
        {
            if (!cache.TryGetValue(id, out var prefab)) cache[id] = prefab = Resources.Load<GameObject>("Models/" + id);
            return prefab;
        }

        // Places the model under parent, scaled to `size` (its height, or else its largest half-extent) and either
        // standing on the parent's origin or centred on it, and starts `clip` if the model has it.
        public static Animation Attach(GameObject prefab, Transform parent, float size, bool byHeight, bool standOnOrigin, string clip)
        {
            var go = Object.Instantiate(prefab);
            go.name = prefab.name;
            // measure the mesh in its bind pose: a skinned renderer's own bounds can be off by the FBX unit scale
            Bounds? box = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                var m = r.transform.localToWorldMatrix;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (box is Bounds bb) { bb.Encapsulate(p); box = bb; } else box = new Bounds(p, Vector3.zero);
                }
            }
            var b = box ?? new Bounds(Vector3.zero, Vector3.one);
            float k = size / Mathf.Max(1e-4f, byHeight ? b.size.y : Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)));
            var anchor = standOnOrigin ? new Vector3(b.center.x, b.min.y, b.center.z) : b.center;
            go.transform.SetParent(parent, false);
            go.transform.localScale *= k;
            go.transform.localPosition = -anchor * k;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.localBounds = new Bounds(smr.localBounds.center, smr.localBounds.size * 1.5f); // room for the motion, no culling pops
            var anim = go.GetComponent<Animation>();
            if (!anim) return null;
            anim.cullingType = AnimationCullingType.BasedOnRenderers; // off-screen creatures stop skinning: less CPU, less heat
            if (clip != null && anim.GetClip(clip)) anim.Play(clip);
            return anim;
        }
    }

    // Placeholder models built from primitives, about one unit in radius; the root is scaled to the item's real size.
    // Swimmers are centred on their origin, floor items stand on it.
    // shortcut: primitives stand in for art; load a prefab from prefabKey here once real models exist.
    public static class ItemVisuals
    {
        public const int ItemLayer = 4; // built-in "Water" layer, reused so item picking ignores tank and wall colliders
        const PrimitiveType Sp = PrimitiveType.Sphere, Cu = PrimitiveType.Cube, Cy = PrimitiveType.Cylinder, Ca = PrimitiveType.Capsule;
        static Vector3 V(float x, float y, float z) => Shapes.V(x, y, z);
        static Vector3 S(float s) => Shapes.S(s);
        static Transform P(Transform m, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default, float glow = 0, bool glass = false)
            => Shapes.P(m, t, pos, scale, c, euler, glow, glass);

        public static GameObject Build(ItemTemplate t, Appearance a, float placementScale)
        {
            var root = new GameObject(t.id);
            var m = new GameObject("Model").transform;
            m.SetParent(root.transform, false);
            Color c1 = Palette.Hex(a.primaryColor), c2 = Palette.Hex(a.secondaryColor);
            float glow = a.effectId == "soft_glow" ? 0.6f : 0f;
            var model = ModelLibrary.Get(t.id);
            if (model) ModelLibrary.Attach(model, m, 1f, false, !t.IsSwimmer, t.IsSwimmer ? "swim" : "idle");
            else Shape(t.prefabKey, m, c1, c2, glow, a.pattern);
            // a swimmer is 20-40 px on a phone and its shadow is lost in the water, but the shadow pass doubled its
            // cost (DevShots stress test: 2 batches and 2x the triangles per fish)
            if (t.IsSwimmer)
                foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var col = root.AddComponent<SphereCollider>();
            col.radius = 1.1f;
            col.center = t.IsSwimmer ? Vector3.zero : V(0, 0.6f, 0);
            root.layer = ItemLayer;
            root.transform.localScale = S(t.size * a.scale * placementScale);
            return root;
        }

        static void Shape(string key, Transform m, Color c1, Color c2, float glow, string pattern)
        {
            var gold = Palette.Hex("#F2C94C");
            switch (key)
            {
                case "fish": Fish(m, V(0.75f, 1f, 1.8f), c1, c2, glow, pattern); break;
                case "tallfish":
                    Fish(m, V(0.45f, 1.7f, 1.4f), c1, c2, glow, pattern);
                    P(m, Cu, V(0, -0.75f, -0.2f), V(0.05f, 0.6f, 0.5f), c2, V(30, 0, 0));
                    break;
                case "longfish": Fish(m, V(0.5f, 0.6f, 2.4f), c1, c2, glow, pattern); break;
                case "puffer": Fish(m, V(1.5f, 1.4f, 1.6f), c1, c2, glow, pattern); break;
                case "shark": Shark(m, c1, c2, glow, false, pattern); break;
                case "hammer": Shark(m, c1, c2, glow, true, pattern); break;
                case "ray":
                    P(m, Sp, Vector3.zero, V(2.2f, 0.22f, 1.5f), c1, default, glow);
                    P(m, Sp, V(0, -0.04f, 0), V(2.0f, 0.18f, 1.3f), c2);
                    P(m, Cy, V(0, 0, -1.25f), V(0.05f, 0.6f, 0.05f), c1, V(90, 0, 0));
                    foreach (var s in new[] { -1f, 1f })
                    {
                        P(m, Cu, V(s * 0.3f, 0, 0.75f), V(0.1f, 0.08f, 0.35f), c1);
                        P(m, Sp, V(s * 0.4f, 0.1f, 0.55f), S(0.12f), Shapes.Dark);
                    }
                    break;
                case "angler":
                    P(m, Sp, Vector3.zero, V(1.4f, 1.25f, 1.5f), c1, default, glow);
                    P(m, Cu, V(0, -0.2f, 0.66f), V(0.9f, 0.12f, 0.25f), Shapes.Dark);
                    P(m, Cy, V(0, 0.75f, 0.45f), V(0.04f, 0.3f, 0.04f), c2, V(35, 0, 0));
                    P(m, Sp, V(0, 1.0f, 0.75f), S(0.28f), new Color(1f, 0.93f, 0.6f), default, 2.5f);
                    P(m, Cu, V(0, 0, -0.85f), V(0.07f, 0.6f, 0.5f), c2, V(45, 0, 0));
                    Eyes(m, 0.4f, 0.3f, 0.5f, 0.17f);
                    break;
                case "crab": Crab(m, c1, c2, 1f); break;
                case "hermit":
                    P(m, Sp, V(0, 0.8f, -0.3f), V(1.3f, 1.3f, 1.5f), c2);
                    P(m, Sp, V(0, 1.35f, -0.55f), S(0.6f), c2 * 0.9f);
                    Crab(m, c1, c1, 0.6f);
                    break;
                case "shrimp":
                    P(m, Sp, V(0, 0.05f, 0.55f), V(0.55f, 0.5f, 0.7f), c1);
                    P(m, Sp, V(0, 0.1f, 0.05f), V(0.55f, 0.55f, 0.65f), c1);
                    P(m, Sp, V(0, 0.02f, -0.4f), V(0.45f, 0.45f, 0.55f), c1);
                    P(m, Sp, V(0, -0.15f, -0.75f), V(0.35f, 0.35f, 0.4f), c1);
                    P(m, Cu, V(0, -0.3f, -0.95f), V(0.4f, 0.05f, 0.3f), c2, V(30, 0, 0));
                    foreach (var s in new[] { -1f, 1f })
                    {
                        P(m, Cy, V(s * 0.12f, 0.3f, 1.1f), V(0.02f, 0.5f, 0.02f), c2, V(70, s * 15, 0));
                        P(m, Sp, V(s * 0.15f, 0.25f, 0.8f), S(0.1f), Shapes.Dark);
                    }
                    break;
                case "lobster":
                    P(m, Sp, V(0, 0.35f, 0.3f), V(0.8f, 0.6f, 1.2f), c1);
                    P(m, Sp, V(0, 0.3f, -0.6f), V(0.65f, 0.45f, 0.9f), c1);
                    P(m, Cu, V(0, 0.2f, -1.1f), V(0.6f, 0.05f, 0.35f), c2);
                    foreach (var s in new[] { -1f, 1f })
                    {
                        P(m, Sp, V(s * 0.55f, 0.35f, 1.15f), V(0.4f, 0.3f, 0.7f), c2);
                        P(m, Cy, V(s * 0.4f, 0.35f, 0.75f), V(0.1f, 0.3f, 0.1f), c1, V(90, s * 25, 0));
                        P(m, Cy, V(s * 0.15f, 0.55f, 1.2f), V(0.02f, 0.5f, 0.02f), c2, V(70, s * 15, 0));
                        P(m, Sp, V(s * 0.18f, 0.6f, 0.8f), S(0.1f), Shapes.Dark);
                        for (int i = 0; i < 3; i++) P(m, Cy, V(s * 0.45f, 0.15f, 0.4f - i * 0.3f), V(0.05f, 0.2f, 0.05f), c1, V(0, 0, s * 55));
                    }
                    break;
                case "jelly":
                    P(m, Sp, V(0, 0.3f, 0), V(1.7f, 1.1f, 1.7f), Palette.A(c1, 0.7f), default, 0, true);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2;
                        P(m, Sp, V(Mathf.Cos(a) * 0.3f, 0.45f, Mathf.Sin(a) * 0.3f), S(0.25f), c2, default, glow + 0.2f);
                    }
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        P(m, Cy, V(Mathf.Cos(a) * 0.55f, -0.45f, Mathf.Sin(a) * 0.55f), V(0.04f, 0.55f, 0.04f), Palette.A(c1, 0.8f), default, 0, true);
                    }
                    P(m, Cy, V(0, -0.3f, 0), V(0.15f, 0.5f, 0.15f), c2);
                    break;
                case "octopus":
                    P(m, Sp, V(0, 0.45f, -0.1f), V(1.1f, 1.3f, 1.2f), c1);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        var d = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                        P(m, Ca, d * 0.5f + V(0, -0.35f, 0), V(0.22f, 0.45f, 0.22f), i % 2 == 0 ? c1 : c1 * 0.9f, Shapes.Tilt(-d, 40));
                    }
                    Eyes(m, 0.3f, 0.3f, 0.42f, 0.22f);
                    break;
                case "seahorse":
                    P(m, Sp, V(0, 0.75f, 0.05f), V(0.45f, 0.5f, 0.55f), c1);
                    P(m, Cy, V(0, 0.72f, 0.42f), V(0.1f, 0.22f, 0.1f), c1, V(90, 0, 0));
                    P(m, Sp, V(0, 1.0f, 0), S(0.2f), c2);
                    P(m, Sp, V(0, 0.25f, 0), V(0.6f, 0.8f, 0.6f), c1);
                    P(m, Sp, V(0, 0.2f, 0.1f), V(0.5f, 0.6f, 0.5f), c2);
                    P(m, Sp, V(0, -0.3f, -0.05f), V(0.4f, 0.5f, 0.4f), c1);
                    P(m, Sp, V(0, -0.65f, 0.05f), S(0.28f), c1);
                    P(m, Sp, V(0, -0.85f, 0.22f), S(0.2f), c1);
                    P(m, Cu, V(0, 0.3f, -0.3f), V(0.04f, 0.3f, 0.25f), c2);
                    Eyes(m, 0.2f, 0.82f, 0.15f, 0.1f);
                    break;
                case "turtle":
                    P(m, Sp, V(0, 0.1f, 0), V(1.6f, 0.7f, 1.9f), c1);
                    P(m, Sp, V(0, -0.05f, 0), V(1.5f, 0.45f, 1.8f), c2);
                    P(m, Sp, V(0, 0.42f, 0), V(0.5f, 0.1f, 0.5f), c1 * 0.8f);
                    P(m, Sp, V(0, 0.05f, 1.1f), V(0.5f, 0.45f, 0.6f), c2);
                    Eyes(m, 0.15f, 0.12f, 1.3f, 0.09f);
                    foreach (var s in new[] { -1f, 1f })
                    {
                        P(m, Cu, V(s * 0.9f, 0, 0.45f), V(0.9f, 0.07f, 0.35f), c2, V(0, s * 25, -s * 10));
                        P(m, Cu, V(s * 0.6f, 0, -0.75f), V(0.45f, 0.06f, 0.25f), c2, V(0, -s * 30, 0));
                    }
                    break;
                case "star":
                    P(m, Sp, V(0, 0.12f, 0), V(0.7f, 0.25f, 0.7f), c1);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2 / 5;
                        var d = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                        P(m, Ca, d * 0.6f + V(0, 0.1f, 0), V(0.32f, 0.55f, 0.18f), c1, (Quaternion.LookRotation(d) * Quaternion.Euler(90, 0, 0)).eulerAngles);
                        P(m, Sp, d * 0.55f + V(0, 0.2f, 0), S(0.12f), c2);
                    }
                    break;
                case "urchin":
                    P(m, Sp, V(0, 0.55f, 0), V(1.2f, 1.0f, 1.2f), c1);
                    for (int i = 0; i < 26; i++)
                    {
                        // Fibonacci sphere directions, skipping the ones pointing into the floor
                        float y = 1 - 2 * (i + 0.5f) / 26, r = Mathf.Sqrt(1 - y * y), phi = i * 2.39996f;
                        var d = V(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
                        if (d.y < -0.3f) continue;
                        P(m, Cy, V(0, 0.55f, 0) + d * 0.85f, V(0.05f, 0.35f, 0.05f), c2, Shapes.Along(d));
                    }
                    break;
                case "clam":
                    P(m, Sp, V(0, 0.25f, 0), V(1.8f, 0.5f, 1.4f), c1);
                    P(m, Sp, V(0, 0.6f, -0.1f), V(1.8f, 0.45f, 1.4f), c2, V(-18, 0, 0));
                    P(m, Sp, V(0, 0.45f, 0.25f), S(0.35f), new Color(1f, 0.98f, 0.95f), default, 0.4f);
                    break;
                case "slug":
                    P(m, Ca, V(0, 0.3f, 0), V(0.6f, 0.9f, 0.5f), c1, V(90, 0, 0));
                    for (int i = 0; i < 5; i++) P(m, Sp, V(i % 2 == 0 ? 0.12f : -0.12f, 0.55f, 0.6f - i * 0.3f), S(0.22f), c2);
                    foreach (var s in new[] { -1f, 1f }) P(m, Cy, V(s * 0.12f, 0.6f, 0.75f), V(0.05f, 0.15f, 0.05f), c2);
                    break;
                case "coral_branch":
                    P(m, Sp, V(0, 0.1f, 0), V(0.8f, 0.3f, 0.8f), c1);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = (i * 60 + 15) * Mathf.Deg2Rad, tilt = i == 6 ? 0 : (20 + (i % 3) * 12) * Mathf.Deg2Rad, len = 0.55f + 0.15f * (i % 3);
                        var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)) * Mathf.Sin(tilt) + Vector3.up * Mathf.Cos(tilt);
                        P(m, Cy, V(0, 0.15f, 0) + d * len, V(0.14f, len, 0.14f), c1, Shapes.Along(d));
                        P(m, Sp, V(0, 0.15f, 0) + d * len * 2, S(0.24f), c2);
                    }
                    break;
                case "coral_brain":
                    P(m, Sp, V(0, 0.45f, 0), V(2.0f, 1.1f, 1.9f), c1);
                    for (int i = 0; i < 4; i++)
                    {
                        float k = Mathf.Abs(i - 1.5f);
                        P(m, Cu, V(0, 0.95f - k * 0.12f, -0.45f + i * 0.3f), V(1.5f - k * 0.3f, 0.07f, 0.08f), c2);
                    }
                    break;
                case "coral_fan":
                    P(m, Cy, V(0, 0.25f, 0), V(0.12f, 0.25f, 0.12f), c1);
                    P(m, Sp, V(0, 1.2f, 0), V(2.0f, 1.8f, 0.12f), c1);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (-50 + i * 25) * Mathf.Deg2Rad;
                        P(m, Cy, V(Mathf.Sin(a) * 0.45f, 0.75f + Mathf.Cos(a) * 0.45f, 0.07f), V(0.04f, 0.5f, 0.04f), c2, V(0, 0, -a * Mathf.Rad2Deg));
                    }
                    break;
                case "coral_mushroom":
                    P(m, Cy, V(0, 0.2f, 0), V(0.45f, 0.2f, 0.45f), c2);
                    P(m, Sp, V(0, 0.5f, 0), V(1.9f, 0.55f, 1.9f), c1);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3;
                        P(m, Sp, V(Mathf.Cos(a) * 0.55f, 0.72f, Mathf.Sin(a) * 0.55f), S(0.16f), c2);
                    }
                    break;
                case "coral_table":
                    P(m, Cy, V(0, 0.4f, 0), V(0.3f, 0.4f, 0.3f), c2);
                    P(m, Cy, V(0, 0.85f, 0), V(2.1f, 0.07f, 2.1f), c1);
                    P(m, Cy, V(0, 0.9f, 0), V(1.6f, 0.05f, 1.6f), c2);
                    break;
                case "seaweed":
                    for (int i = 0; i < 4; i++)
                    {
                        float h = 1.2f + (i % 2) * 0.4f;
                        P(m, Ca, V(-0.45f + i * 0.3f, h, (i % 2) * 0.15f), V(0.22f, h, 0.06f), i % 2 == 0 ? c1 : c2, V(0, i * 30, (i - 1.5f) * 6));
                    }
                    break;
                case "kelp":
                    P(m, Sp, V(0, 0.1f, 0), V(0.5f, 0.2f, 0.5f), c1);
                    P(m, Cy, V(0, 1.6f, 0), V(0.07f, 1.6f, 0.07f), c1);
                    for (int i = 0; i < 5; i++)
                        P(m, Ca, V(i % 2 == 0 ? 0.25f : -0.25f, 0.8f + i * 0.5f, 0), V(0.35f, 0.45f, 0.05f), c2, V(0, 0, i % 2 == 0 ? -40 : 40));
                    break;
                case "plant":
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 360f / 7, tilt = 30 + (i % 2) * 15;
                        var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                        var up = d * Mathf.Sin(tilt * Mathf.Deg2Rad) + Vector3.up * Mathf.Cos(tilt * Mathf.Deg2Rad);
                        P(m, Sp, up * 0.6f + V(0, 0.1f, 0), V(0.45f, 1.1f, 0.14f), i % 2 == 0 ? c1 : c2, (Quaternion.LookRotation(d) * Quaternion.Euler(tilt, 0, 0)).eulerAngles);
                    }
                    break;
                case "moss":
                    P(m, Sp, V(0, 0.25f, 0), V(1.1f, 0.55f, 1.1f), c1);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3, r = i % 2 == 0 ? 0.55f : 0.35f;
                        P(m, Sp, V(Mathf.Cos(a) * r, 0.15f, Mathf.Sin(a) * r), V(0.8f, 0.4f, 0.8f), i % 2 == 0 ? c1 : c2);
                    }
                    break;
                case "marimo":
                    P(m, Sp, V(0, 0.8f, 0), S(1.6f), c1);
                    for (int i = 0; i < 3; i++) P(m, Sp, V(-0.3f + i * 0.3f, 1.2f + (i % 2) * 0.15f, 0.55f), S(0.25f), c2);
                    break;
                case "stone":
                    P(m, Sp, V(0, 0.42f, 0), V(1.9f, 0.95f, 1.5f), c1, V(0, 20, 8));
                    P(m, Sp, V(0.75f, 0.25f, 0.35f), V(0.9f, 0.55f, 0.8f), c2, V(0, 40, 0));
                    P(m, Sp, V(-0.6f, 0.18f, -0.3f), V(0.6f, 0.4f, 0.6f), c1);
                    break;
                case "crystal":
                    P(m, Sp, V(0, 0.15f, 0), V(1.2f, 0.35f, 1.0f), new Color(0.55f, 0.53f, 0.6f));
                    for (int i = 0; i < 4; i++)
                    {
                        float h = 0.5f + (i % 3) * 0.2f;
                        P(m, Cu, V(-0.3f + i * 0.2f, h, (i % 2) * 0.2f - 0.1f), V(0.3f, h * 2, 0.3f), i % 2 == 0 ? c1 : c2, V(-10 + i * 7, 45, -15 + i * 10), glow + 0.3f);
                    }
                    break;
                case "wood_branch":
                    P(m, Cy, V(0, 0.25f, 0), V(0.24f, 1.0f, 0.24f), c1, V(0, 0, 80));
                    P(m, Cy, V(0.3f, 0.6f, 0), V(0.16f, 0.5f, 0.16f), c1, V(0, 0, -30));
                    P(m, Cy, V(-0.5f, 0.55f, 0.1f), V(0.14f, 0.45f, 0.14f), c2, V(15, 0, 35));
                    P(m, Sp, V(0.9f, 0.4f, 0), S(0.3f), c2);
                    break;
                case "wood_log":
                    P(m, Cy, V(0, 0.4f, 0), V(0.8f, 0.9f, 0.8f), c1, V(0, 0, 90));
                    foreach (var s in new[] { -1f, 1f }) P(m, Cy, V(s * 0.9f, 0.4f, 0), V(0.7f, 0.02f, 0.7f), c2, V(0, 0, 90));
                    P(m, Sp, V(0.2f, 0.78f, 0), V(0.6f, 0.15f, 0.4f), new Color(0.45f, 0.65f, 0.35f));
                    break;
                case "lighthouse":
                    P(m, Cy, V(0, 0.2f, 0), V(0.9f, 0.2f, 0.9f), new Color(0.6f, 0.58f, 0.55f));
                    for (int i = 0; i < 3; i++)
                        P(m, Cy, V(0, 0.6f + i * 0.55f, 0), V(0.62f - i * 0.08f, 0.28f, 0.62f - i * 0.08f), i % 2 == 0 ? c1 : c2);
                    P(m, Cy, V(0, 2.05f, 0), V(0.45f, 0.15f, 0.45f), new Color(1f, 0.95f, 0.7f), default, 2f);
                    P(m, Sp, V(0, 2.3f, 0), V(0.55f, 0.35f, 0.55f), c2);
                    break;
                case "chest":
                    P(m, Cu, V(0, 0.4f, 0), V(1.6f, 0.8f, 1.0f), c1);
                    P(m, Cu, V(0, 0.95f, -0.15f), V(1.6f, 0.25f, 1.0f), c2, V(-20, 0, 0));
                    foreach (var s in new[] { -1f, 1f }) P(m, Cu, V(s * 0.55f, 0.45f, 0), V(0.12f, 0.85f, 1.04f), gold);
                    P(m, Cu, V(0, 0.6f, 0.52f), V(0.2f, 0.25f, 0.05f), gold);
                    for (int i = 0; i < 3; i++) P(m, Sp, V(-0.3f + i * 0.3f, 0.85f, 0.1f), V(0.3f, 0.08f, 0.3f), gold, default, 0.6f);
                    break;
                case "ship":
                    P(m, Cu, V(0, 0.35f, 0), V(2.6f, 0.7f, 1.0f), c1, V(0, 0, 10));
                    P(m, Cu, V(-0.2f, 0.75f, 0), V(1.0f, 0.4f, 0.8f), c2, V(0, 0, 10));
                    P(m, Cy, V(0.3f, 1.3f, 0), V(0.08f, 0.8f, 0.08f), c2, V(0, 0, 25));
                    P(m, Cu, V(0.55f, 1.4f, 0), V(0.04f, 0.7f, 0.6f), new Color(0.9f, 0.86f, 0.78f), V(0, 0, 25));
                    break;
                case "cave":
                    P(m, Sp, V(0, 0.55f, 0), V(2.3f, 1.4f, 1.8f), c1);
                    P(m, Sp, V(0.7f, 0.4f, -0.2f), V(1.2f, 1.0f, 1.2f), c2);
                    P(m, Sp, V(0, 0.45f, 0.78f), V(0.9f, 0.85f, 0.35f), Shapes.Dark);
                    break;
                default:
                    P(m, Sp, V(0, 0.5f, 0), S(1.6f), c1);
                    break;
            }
        }

        static void Eyes(Transform m, float x, float y, float z, float size)
        {
            foreach (var s in new[] { -1f, 1f })
            {
                P(m, Sp, V(s * x, y, z), S(size), Color.white);
                P(m, Sp, V(s * x * 1.05f, y, z + size * 0.3f), S(size * 0.6f), Shapes.Dark);
            }
        }

        static void Fish(Transform m, Vector3 body, Color c1, Color c2, float glow, string pattern)
        {
            P(m, Sp, Vector3.zero, body, c1, default, glow);
            if (pattern == "gradient") P(m, Sp, V(0, 0, -body.z * 0.22f), V(body.x * 1.02f, body.y * 1.02f, body.z * 0.6f), c2, default, glow);
            P(m, Cu, V(0, 0, -body.z * 0.5f - 0.2f), V(0.08f, body.y * 0.6f, body.y * 0.6f), c2, V(45, 0, 0));
            P(m, Cu, V(0, body.y * 0.45f, -body.z * 0.05f), V(0.06f, body.y * 0.35f, body.z * 0.3f), c2, V(20, 0, 0));
            if (pattern == "stripes")
                for (int i = 0; i < 2; i++)
                {
                    float z = body.z * (0.12f - 0.24f * i), k = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(z / (body.z * 0.5f), 2))) * 1.04f;
                    P(m, Cy, V(0, 0, z), V(body.x * k, 0.05f, body.y * k), c2, V(90, 0, 0));
                }
            if (pattern == "spots")
                for (int i = 0; i < 3; i++)
                    foreach (var s in new[] { -1f, 1f })
                        P(m, Sp, V(s * body.x * 0.42f, body.y * 0.15f, body.z * (0.15f - 0.2f * i)), S(0.16f), c2);
            Eyes(m, body.x * 0.36f, body.y * 0.12f, body.z * 0.33f, 0.2f);
        }

        static void Shark(Transform m, Color c1, Color c2, float glow, bool hammer, string pattern)
        {
            P(m, Sp, Vector3.zero, V(0.8f, 0.75f, 2.4f), c1, default, glow);
            P(m, Sp, V(0, -0.12f, 0.05f), V(0.7f, 0.5f, 2.1f), c2);
            P(m, Cu, V(0, 0.5f, 0.1f), V(0.07f, 0.6f, 0.5f), c1, V(35, 0, 0));
            P(m, Cu, V(0, 0.15f, -1.3f), V(0.07f, 0.9f, 0.4f), c1, V(-30, 0, 0));
            foreach (var s in new[] { -1f, 1f }) P(m, Cu, V(s * 0.5f, -0.2f, 0.3f), V(0.6f, 0.05f, 0.35f), c1, V(0, 0, -s * 20));
            if (hammer)
            {
                P(m, Cu, V(0, 0.05f, 1.15f), V(1.3f, 0.14f, 0.32f), c1);
                foreach (var s in new[] { -1f, 1f }) P(m, Sp, V(s * 0.66f, 0.05f, 1.15f), S(0.12f), Shapes.Dark);
            }
            else foreach (var s in new[] { -1f, 1f }) P(m, Sp, V(s * 0.36f, 0.1f, 0.85f), S(0.12f), Shapes.Dark);
            if (pattern == "spots")
                for (int i = 0; i < 6; i++) P(m, Sp, V(i % 2 == 0 ? 0.25f : -0.25f, 0.3f, 0.8f - i * 0.3f), S(0.1f), Color.white);
        }

        static void Crab(Transform m, Color c1, Color c2, float k)
        {
            P(m, Sp, V(0, 0.45f * k, 0.1f), V(2.0f, 0.75f, 1.4f) * k, c1);
            foreach (var s in new[] { -1f, 1f })
            {
                P(m, Sp, V(s * 1.0f, 0.5f, 0.75f) * k, V(0.55f, 0.4f, 0.6f) * k, c2);
                P(m, Cy, V(s * 0.8f, 0.45f, 0.5f) * k, V(0.1f, 0.25f, 0.1f) * k, c1, V(0, 0, s * 60));
                for (int i = 0; i < 3; i++) P(m, Cy, V(s * 1.05f, 0.25f, -0.35f + i * 0.3f) * k, V(0.07f, 0.35f, 0.07f) * k, c1, V(0, 0, s * 55));
                P(m, Cy, V(s * 0.25f, 0.85f, 0.55f) * k, V(0.05f, 0.15f, 0.05f) * k, c1);
                P(m, Sp, V(s * 0.25f, 1.0f, 0.55f) * k, S(0.16f * k), Shapes.Dark);
            }
        }
    }

    // Idle life for tank residents: wander inside the tank, crawl on the floor, bob or sway. Not while being edited.
    // On the map (Far) every creature stays in sight but costs less: a third of the updates, spread over the frames,
    // and a swimmer's clip rests while its whole body sways (it is a few pixels there).
    public sealed class CreatureMotion : MonoBehaviour
    {
        public static bool Far;
        bool far;
        float owed;
        int slot;
        string profile;
        Vector3 inner;
        float radius, speed, phase, wait;
        Vector3 target;
        Transform model;
        Animation anim; // a pipeline model's clips (swim, hover); null for placeholder shapes

        public void Setup(string profile, Vector3 inner, float radius)
        {
            this.profile = profile;
            this.inner = inner;
            this.radius = radius;
            model = transform.GetChild(0);
            anim = model.GetComponentInChildren<Animation>();
            phase = Random.value * 10f;
            slot = Random.Range(0, 3);
            speed = profile == "swim" ? 0.18f + radius * 0.6f : profile == "crawl" ? 0.04f + radius * 0.2f : 0.05f + radius * 0.2f;
            // each creature its own tempo and its own place in the clip, so a school does not beat in step
            float tempo = Random.Range(0.85f, 1.15f);
            speed *= tempo;
            if (anim)
                foreach (AnimationState s in anim)
                {
                    s.speed = tempo;
                    s.normalizedTime = Random.value;
                }
            NewTarget();
        }

        void NewTarget()
        {
            float hx = Mathf.Max(0, inner.x / 2 - radius), hz = Mathf.Max(0, inner.z / 2 - radius);
            float y = profile == "crawl" ? 0 : Random.Range(radius, Mathf.Max(radius, inner.y - radius));
            target = new Vector3(Random.Range(-hx, hx), y, Random.Range(-hz, hz));
            wait = profile == "swim" ? Random.Range(0.3f, 2.5f) : Random.Range(0.5f, 3f);
        }

        // swim while travelling, hover while resting, if the model has both clips
        void Clip(bool moving)
        {
            if (!anim || !anim.GetClip("hover")) return;
            var c = moving ? "swim" : "hover";
            if (!anim.IsPlaying(c)) anim.CrossFade(c, 0.4f);
        }

        void Update()
        {
            owed += Time.deltaTime;
            if (Far != far)
            {
                far = Far;
                if (anim) anim.enabled = !far;
                if (anim && !far && profile == "swim") model.localRotation = Quaternion.identity; // the clip bends the spine again
            }
            if (far && (Time.frameCount + slot) % 3 != 0) return;
            float dt = owed;
            owed = 0;
            float t = Time.time + phase;
            if (profile == "sway")
            {
                model.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 6f, 0, Mathf.Sin(t * 0.7f) * 8f);
                return;
            }
            var p = transform.localPosition;
            var to = target - p;
            bool moving = to.magnitude >= 0.02f;
            Clip(moving);
            if (!moving)
            {
                if ((wait -= dt) <= 0) NewTarget();
            }
            else
            {
                float pace = profile == "float" ? 0.6f + 0.4f * Mathf.Sin(t * 2f) : 1f;
                transform.localPosition = p + Vector3.ClampMagnitude(to.normalized * speed * pace * dt, to.magnitude);
                var heading = new Vector3(to.x, profile == "swim" ? to.y * 0.3f : 0, to.z);
                if (profile != "float" && heading.sqrMagnitude > 1e-6f)
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(heading), Mathf.Min(1f, dt * 3f));
            }
            if (profile == "swim" && (!anim || far)) model.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 7f) * 7f, 0); // clips bend the spine themselves
            if (profile == "float") model.localScale = new Vector3(1, 1 + Mathf.Sin(t * 2f) * 0.06f, 1);
        }
    }
}
