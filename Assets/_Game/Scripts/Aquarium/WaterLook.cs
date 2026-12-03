using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DearOcean
{
    // The look of water and polished floors, after map mockup 2-1 (art/mockups/2026-12-03/map2_1.png). No custom shaders:
    // - in a tank: a back wall that glows from a pale surface down to deep blue, light rays and a bright band under the
    //   surface (one mesh), moving light patterns (caustics) on the sand and the back wall (one material for every tank,
    //   scrolled once a frame), and rising bubbles
    // - on the floor: soft pools of light under the lamps and in front of the tanks (one mesh), which make the marble read
    //   as polished; the floor's sheen itself is its smoothness plus a reflection probe rendered once (AquariumWorld)
    public static class WaterLook
    {
        static readonly Dictionary<(Color, Color), Material> backs = new Dictionary<(Color, Color), Material>();
        static Material rays, caustics, bubbles, shine;
        static int scrolledFrame = -1;

        public static Material Back(Color top, Color bottom)
        {
            if (backs.TryGetValue((top, bottom), out var m) && m) return m;
            var ramp = Ramp(bottom, top);
            m = Lit();
            m.color = Color.white;
            m.mainTexture = ramp;
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", ramp);
            m.SetColor("_EmissionColor", Color.white * 0.8f);
            return backs[(top, bottom)] = m;
        }

        // Local frame of a tank (TankView): origin at the centre of the tank floor, front glass at -z
        public static ParticleSystem Build(Transform root, float w, float h, float d)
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

            var pattern = new Quads();
            const float tile = 0.45f; // metres per repeat, the same in every tank
            pattern.Add(new Vector3(0, 0.004f, 0), Vector3.right * (w / 2), Vector3.forward * (d / 2), new Color(1, 1, 1, 0.3f),
                new Vector2(-w, -d) / (2 * tile), new Vector2(w, d) / (2 * tile));
            pattern.Add(new Vector3(0, h * 0.3f, d / 2 - 0.004f), Vector3.right * (w / 2), Vector3.up * (h * 0.3f), new Color(1, 1, 1, 0.06f),
                new Vector2(-w / 2, 0) / tile, new Vector2(w / 2, h * 0.6f) / tile);
            Renderer(root, "Caustics", pattern.Done("Caustics"), Caustics());

            return Bubbles(root, w, h, d);
        }

        // Once a frame, whichever tank is drawn first: every tank shares the caustics material
        public static void Tick()
        {
            if (scrolledFrame == Time.frameCount || !caustics) return;
            scrolledFrame = Time.frameCount;
            float t = Time.time;
            caustics.mainTextureOffset = new Vector2(t * 0.035f + 0.05f * Mathf.Sin(t * 0.7f), t * 0.02f + 0.05f * Mathf.Cos(t * 0.5f));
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

        static Material Rays() => rays ? rays : rays = Unlit(RayTexture(), "Water light");

        static Material Caustics()
        {
            if (caustics) return caustics;
            caustics = Unlit(Web(), "Caustics");
            return caustics;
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

        static Material Lit()
        {
            var src = Resources.Load<Material>("Materials/Lit");
            return src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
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

        static Texture2D Ramp(Color bottom, Color top)
        {
            const int n = 64;
            var t = New(2, n, "Water ramp", TextureWrapMode.Clamp);
            var px = new Color[2 * n];
            for (int y = 0; y < n; y++)
            {
                float v = (float)y / (n - 1);
                px[2 * y] = px[2 * y + 1] = Color.Lerp(bottom, top, v * v); // deep for longer, brightening toward the surface
            }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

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

        // A tiling web of bright lines: the edges between cells of a wrapped Voronoi pattern
        static Texture2D Web()
        {
            const int n = 128, cells = 12;
            var rng = new System.Random(7);
            var pts = new Vector2[cells];
            for (int i = 0; i < cells; i++) pts[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            var t = New(n, n, "Caustics", TextureWrapMode.Repeat);
            t.filterMode = FilterMode.Bilinear;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    float f1 = 9, f2 = 9;
                    foreach (var q in pts)
                    {
                        var dlt = p - q;
                        dlt.x -= Mathf.Round(dlt.x);
                        dlt.y -= Mathf.Round(dlt.y);
                        float dist = dlt.magnitude;
                        if (dist < f1) { f2 = f1; f1 = dist; }
                        else if (dist < f2) f2 = dist;
                    }
                    float edge = (f2 - f1) / 0.035f;
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Exp(-edge * edge));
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
