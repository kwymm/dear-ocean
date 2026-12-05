using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DearOcean
{
    // The look of water and polished floors, after the picked terrace picture (art/mockups/2026-12-04/overview_2.png):
    // - in a tank (Shaders/: one material per look, shared by every tank, animated on the GPU):
    //   - the water: the inside of the far wall, deep at the floor and bright under the surface, deeper straight across,
    //     with moving caustics and soft beams (TankWater)
    //   - the surface: rippling, reflecting, glinting, light lines, bright along the glass (WaterSurface)
    //   - caustics on the sand (Caustics), light rays and a bright band under the surface (LightShaft), rising bubbles
    // - on the floor: soft pools of light under the lamps and in front of the tanks (one mesh), which make the marble read
    //   as polished; the floor's sheen itself is its smoothness plus a reflection probe rendered once (AquariumWorld)
    public static class WaterLook
    {
        static readonly Dictionary<(Color, Color, Color, bool, bool), Material> volumes = new Dictionary<(Color, Color, Color, bool, bool), Material>();
        static Material rays, caustics, bubbles, shine, surface;

        // A side tank's water, from the surface colour down to the floor's; calm (winter) has no caustics or beams
        // (deep for longer, brightening toward the surface: the middle a quarter of the way up the colours)
        public static Material Back(Color top, Color bottom, bool calm = false) => Volume(top, Color.Lerp(bottom, top, 0.25f), bottom, false, calm);

        // The water's glow on the inside of a tank's wall. inside: the wall is a cylinder drawn from within (front faces culled)
        public static Material Volume(Color shallow, Color mid, Color deep, bool inside, bool calm = false)
        {
            var key = (shallow, mid, deep, inside, calm);
            if (volumes.TryGetValue(key, out var m) && m) return m;
            m = FromAsset("TankWater");
            m.SetColor("_Shallow", shallow);
            m.SetColor("_Mid", mid);
            m.SetColor("_Deep", deep);
            m.SetFloat("_Cull", (float)(inside ? CullMode.Front : CullMode.Back));
            if (calm) { m.SetFloat("_CausticStrength", 0); m.SetFloat("_RayStrength", 0); }
            return volumes[key] = m;
        }

        // Every tank's water surface (TankShell.SurfaceMesh)
        public static Material Surface()
        {
            if (surface) return surface;
            // calm water with fine ripples (tools/water_normal.py), lit by the room; its colours are the shader's (visual polish
            // 2026-12-05: a saturated blue at 0.8 alpha with a light web on top read as a glowing tile and hid the tank's life)
            surface = FromAsset("WaterSurface");
            surface.SetTexture("_RippleMap", Resources.Load<Texture2D>("Textures/water_normal"));
            return surface;
        }

        // Sand seen through water: the water takes a little of its red (mixing toward blue would turn warm sand grey)
        public static Color UnderWater(Color c) => new Color(c.r * 0.9f, c.g * 0.97f, c.b, c.a);

        // Caustics on sand: a mesh with TankShell.SurfaceMesh's colours (or black, no fade)
        public static Material SandLight() => Caustics();

        // Local frame of a tank (TankView): origin at the centre of the tank floor, front glass at -z. sand: the caustics'
        // mesh, the shape of the tank's floor
        public static ParticleSystem Build(Transform root, float w, float h, float d, Mesh sand)
        {
            var light = new Quads();
            for (int i = 0; i < 3; i++) // rays slanting down from the surface
            {
                var tilt = Quaternion.Euler(0, 0, (i - 1) * 9f);
                light.Add(new Vector3((-0.28f + i * 0.28f) * w, h * 0.5f, d * 0.1f), tilt * Vector3.right * (w * 0.07f), tilt * Vector3.up * (h * 0.5f),
                    new Color(1, 1, 1, 0.2f), new Vector2(0, 0), new Vector2(1, 1));
            }
            // the surface's glow on the back wall, and its bright edge behind the glass (the ray texture's middle column)
            light.Add(new Vector3(0, h * 0.91f, d / 2 - 0.02f), Vector3.right * (w / 2), Vector3.up * (h * 0.09f), new Color(0.85f, 1, 1, 0.6f), new Vector2(0.5f, 0), new Vector2(0.5f, 1));
            light.Add(new Vector3(0, h - 0.035f, -d / 2 + 0.03f), Vector3.right * (w / 2), Vector3.up * 0.035f, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0.2f), new Vector2(0.5f, 1));
            Renderer(root, "Water light", light.Done("Water light"), Rays());
            // the moving light on the sand (the water's own wall draws its caustics itself)
            Renderer(root, "Caustics", sand, Caustics());
            return Bubbles(root, w, h, d);
        }

        // Light pools on the floor, all in one mesh: (centre on the floor, half size across x and z, turn, colour)
        public static void FloorShine(Transform room, List<(Vector3 at, Vector2 half, float yaw, Color c)> pools)
        {
            var q = new Quads();
            foreach (var (at, half, yaw, c) in pools)
            {
                var rot = Quaternion.Euler(0, yaw, 0);
                q.Add(at + Vector3.up * 0.012f, rot * Vector3.right * half.x, rot * Vector3.forward * half.y, c, Vector2.zero, Vector2.one);
            }
            if (!shine) shine = Unlit(Glow(), "Floor shine");
            Renderer(room, "Floor shine", q.Done("Floor shine"), shine);
        }

        // Soft warm light spread on walls round their lamps: quads along the wall, in the floor pools' material
        public static void WallGlow(Transform room, List<(Vector3 at, Vector3 right, Vector3 up, Color c)> spots)
        {
            var q = new Quads();
            foreach (var (at, right, up, c) in spots) q.Add(at, right, up, c, Vector2.zero, Vector2.one);
            if (!shine) shine = Unlit(Glow(), "Floor shine");
            Renderer(room, "Wall glow", q.Done("Wall glow"), shine);
        }

        // ---- pieces ----

        // Light slanting down through a round tank from its top: crossed quads round its axis, both sides drawn
        public static void Shafts(Transform parent, Vector3 bottom, float radius, float height)
        {
            var q = new Quads();
            for (int i = 0; i < 5; i++)
            {
                var turn = Quaternion.Euler(0, i * 36f, 0) * Quaternion.Euler(0, 0, (i - 2) * 6f);
                var at = bottom + Vector3.up * (height * 0.55f) + Quaternion.Euler(0, i * 72f, 0) * Vector3.right * (radius * 0.3f);
                q.Add(at, turn * Vector3.right * (radius * 0.14f), turn * Vector3.up * (height * 0.45f), new Color(1, 1, 1, 0.22f), Vector2.zero, Vector2.one);
            }
            Renderer(parent, "Tank light", q.Done("Tank light"), Rays());
        }

        internal static ParticleSystem Bubbles(Transform root, float w, float h, float d)
        {
            var go = new GameObject("Bubbles");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, 0.05f, d * 0.2f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = h / 0.16f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(1, 1, 1, 0.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 12;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 1f + 0.6f * w;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(w * 0.8f, 0.01f, d * 0.4f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.14f, 0.18f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            if (!bubbles) bubbles = Unlit(Ring(), "Bubble");
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = bubbles;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static Material Rays()
        {
            if (rays) return rays;
            rays = FromAsset("LightShaft");
            rays.SetTexture("_BaseMap", RayTexture());
            rays.SetColor("_BaseColor", new Color(0.9f, 1f, 1f, 0.7f));
            return rays;
        }

        static Material Caustics()
        {
            if (caustics) return caustics;
            caustics = FromAsset("Caustics");
            caustics.SetColor("_BaseColor", new Color(0.7f, 0.97f, 1f, 0.2f)); // 0.26 before the thinner web (visual polish)
            return caustics;
        }

        // A copy of a material ProjectSetup writes to Resources/Materials for one of our shaders (so the shader ships)
        static Material FromAsset(string name)
        {
            var src = Resources.Load<Material>("Materials/" + name);
            var m = src ? new Material(src) : new Material(Shader.Find("DearOcean/" + name));
            m.name = name;
            return m;
        }

        static void Renderer(Transform parent, string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // A see-through unlit material from the Particle base (it multiplies the texture by the vertex colour), both sides drawn
        static Material Unlit(Texture2D texture, string name)
        {
            var src = Resources.Load<Material>("Materials/Particle");
            var m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.name = name;
            m.color = Color.white;
            m.mainTexture = texture;
            m.SetFloat("_Cull", (float)CullMode.Off);
            return m;
        }

        sealed class Quads
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();

            public void Add(Vector3 center, Vector3 right, Vector3 up, Color colour, Vector2 uvMin, Vector2 uvMax)
            {
                int i = v.Count;
                v.Add(center - right - up); uv.Add(uvMin);
                v.Add(center + right - up); uv.Add(new Vector2(uvMax.x, uvMin.y));
                v.Add(center + right + up); uv.Add(uvMax);
                v.Add(center - right + up); uv.Add(new Vector2(uvMin.x, uvMax.y));
                for (int k = 0; k < 4; k++) c.Add(colour);
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetColors(c);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // ---- textures ----

        static Texture2D New(int w, int h, string name, TextureWrapMode wrap) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = wrap };

        // Soft across, bright at the top fading down
        static Texture2D RayTexture()
        {
            const int w = 32, h = 64;
            var t = New(w, h, "Ray", TextureWrapMode.Clamp);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float across = Mathf.Sin(Mathf.PI * (x + 0.5f) / w), down = (y + 0.5f) / h;
                    px[y * w + x] = new Color(1, 1, 1, across * across * down * down);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // Full inside half the radius, then fading out
        static Texture2D Glow()
        {
            const int n = 64;
            var t = New(n, n, "Glow", TextureWrapMode.Clamp);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1).magnitude;
                    float a = r < 0.5f ? 1 : Mathf.Clamp01(1 - (r - 0.5f) / 0.5f);
                    px[y * n + x] = new Color(1, 1, 1, a * a);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // A bubble: a thin bright ring with a small highlight
        static Texture2D Ring()
        {
            const int n = 32;
            var t = New(n, n, "Bubble", TextureWrapMode.Clamp);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1);
                    float ring = Mathf.Clamp01(1 - Mathf.Abs(p.magnitude - 0.78f) / 0.16f);
                    float spot = Mathf.Clamp01(1 - (p - new Vector2(-0.3f, 0.32f)).magnitude / 0.2f);
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Max(ring * 0.9f, spot) + 0.12f * (p.magnitude < 0.8f ? 1 : 0));
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }
    }
}
