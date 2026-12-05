using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // The shell round a tank's water: stand, glass, rims and the name plate, in the tank's shape. No colliders (TankView's
    // covers them).
    public static class TankShell
    {
        // The picked terrace (art/mockups/2026-12-04/overview_2.png): every tank stands free on the floor, glowing water in
        // glass on a stand of its own outline, its name on a plate on the stand's front: a glass drum, a glass box with
        // rounded corners, or a long tank bent round toward the middle (Floor1). "round" is pale limestone and cream trim,
        // "stone" sandstone with boulders at its feet. TankView adds the floor, the backdrop and the box's front tint.
        public const float Stand = 0.18f; // how far the stand reaches out round the glass
        public const float Bend = 5.5f; // a curved tank bends round a point this far behind its water's middle
        // the glass: barely tinted face-on (TankGlass brightens its edges and adds highlight streaks); the water's body is
        // its glowing far wall (TankWater) and its rippling surface (WaterSurface)
        // the water's cyan, as the picture's tanks. Faint up close (0.2 before the visual polish was the main veil over a
        // watched tank's life: z_ shots, docs/graphics_overhaul/polish.md); from the map the glass's far tint gives the colour
        static readonly Color GlassTint = Palette.A(Palette.Hex("#5EC2F0"), 0.07f);

        // The radius of a drum's glass: round the water's box, which the creatures and the editor keep to
        public static float DrumRadius(Vector3 inner) => new Vector2(inner.x / 2, inner.z / 2).magnitude + 0.05f;

        static Vector2 Polar(float degrees) => new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), -Mathf.Cos(degrees * Mathf.Deg2Rad)); // 0 front (-z), 90 right

        // The outline on the floor (local x, z), `grow` metres out from the glass, round the water's box; it goes along the
        // front toward +x first. Every `grow` gives the same number of points in the same order, so two can be joined.
        public static Vector2[] Outline(string shape, Vector3 inner, float grow)
        {
            float hx = inner.x / 2, hz = inner.z / 2;
            var o = new List<Vector2>();
            void Arc(Vector2 c, float r, float from, float to, int n, bool first = true, bool last = true)
            {
                for (int i = first ? 0 : 1; i <= (last ? n : n - 1); i++) o.Add(c + Polar(Mathf.Lerp(from, to, (float)i / n)) * r);
            }
            if (shape == "drum") Arc(Vector2.zero, DrumRadius(inner) + grow, 0, 360, 32, last: false);
            else if (shape == "curve")
            {
                // a band round (0, Bend) from the box's back middle to its front corners, its ends rounded
                var c = new Vector2(0, Bend);
                float rIn = Bend - hz - 0.05f, rOut = new Vector2(hx, Bend + hz).magnitude + 0.05f;
                float mid = (rIn + rOut) / 2, half = (rOut - rIn) / 2 + grow, span = Mathf.Atan2(hx, Bend - hz) * Mathf.Rad2Deg;
                Arc(c, mid + half, -span, span, 16);
                Arc(c + Polar(span) * mid, half, span, span + 180, 8, first: false);
                Arc(c, mid - half, span, -span, 16, first: false);
                Arc(c + Polar(-span) * mid, half, 180 - span, 360 - span, 8, false, false);
            }
            else
            {
                float k = 0.22f + grow, x = hx + 0.05f - 0.22f, z = hz + 0.05f - 0.22f; // corner centres, rounded by k
                Arc(new Vector2(x, -z), k, 0, 90, 4);
                Arc(new Vector2(x, z), k, 90, 180, 4);
                Arc(new Vector2(-x, z), k, 180, 270, 4);
                Arc(new Vector2(-x, -z), k, 270, 360, 4);
            }
            return o.ToArray();
        }

        // Half the stand's footprint along x and z (TankView's collider)
        public static Vector2 Half(Vector3 inner, string shape)
        {
            var h = Vector2.zero;
            foreach (var p in Outline(shape, inner, Stand)) h = Vector2.Max(h, new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)));
            return h;
        }

        // The stand's front, in the middle (every shape's frontmost point)
        static float FrontZ(Vector3 inner, string shape) => Outline(shape, inner, Stand).Min(p => p.y);

        // Where the name goes: on the stand's front, halfway down
        public static Vector3 LabelAt(Vector3 inner, string shape) => V(0, -(TankView.StandHeight + 0.18f) / 2, FrontZ(inner, shape) - 0.04f);

        // The water's glow (TankView's backdrop): the inside of the glass all round, seen through its open near side, the
        // backdrop's ramp from the floor (v 0) to the surface (v 1)
        public static Mesh WaterMesh(Vector3 inner, string shape)
        {
            var o = Outline(shape, inner, 0.035f);
            float top = inner.y * 0.95f;
            var m = Make(d => AddSides(d, o, 0, top, true));
            var uv = new List<Vector2>();
            foreach (var v in m.vertices) uv.Add(new Vector2(0.5f, v.y / top));
            m.SetUVs(0, uv);
            return m;
        }

        // The sand under the water, as wide as the inside of the glass
        public static Mesh FloorMesh(Vector3 inner, string shape) => Solid(Outline(shape, inner, 0.03f), -0.12f, 0);

        public static void Build(Transform shell, Vector3 inner, string style, string shape)
        {
            float h = inner.y, ground = TankView.StandHeight + 0.06f, standTop = -0.12f;
            bool stone = style == "stone";
            Color body = stone ? Palette.Hex("#CFA57E") : HallLook.Planter, trim = stone ? Palette.Hex("#B88B66") : HallLook.Trim;
            var half = Half(inner, shape);
            // the stand, a ledge on it, the glass, a slate rim round the top and the water's surface
            Put(shell, Solid(Outline(shape, inner, Stand), -ground, standTop), Mats.Lit(body));
            Put(shell, Solid(Outline(shape, inner, Stand + 0.03f), standTop - 0.03f, standTop + 0.03f), Mats.Lit(trim));
            Put(shell, Make(m => AddSides(m, Outline(shape, inner, 0.05f), -0.06f, h, false)), Mats.TankGlass(GlassTint));
            Put(shell, Rim(Outline(shape, inner, 0.03f), Outline(shape, inner, 0.09f), h - 0.02f, h + 0.05f), Mats.Lit(HallLook.Stone));
            Put(shell, SurfaceMesh(Outline(shape, inner, 0.04f), h * 0.95f), WaterLook.Surface());

            // the name plate on the stand's front (TankView puts the text on it): the nameplate model, else a plain card
            var at = LabelAt(inner, shape);
            float front = FrontZ(inner, shape), cardW = Mathf.Min(1.3f, 2 * half.x - 0.3f);
            var plate = ModelLibrary.Get("sign_nameplate") ? AquariumWorld.Prop(shell, "sign_nameplate", Vector3.zero, cardW / 2, false, 180) : null;
            if (plate) Fit(shell, plate, V(0, at.y, front), 0.03f);
            else P(shell, PrimitiveType.Cube, V(0, at.y, front - 0.015f), V(cardW, 0.24f, 0.03f), trim);

            if (!stone) return;
            // sandstone boulders at the stand's feet, either side of the plate
            Color[] rocks = { body, trim };
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 3; i++)
                {
                    float sz = 0.42f - i * 0.1f;
                    Put(shell, HallLook.Blob(), V(s * (0.75f + i * 0.25f), sz * 0.3f - ground, front - 0.05f - (i % 2) * 0.1f),
                        V(sz * 1.2f, sz * 0.8f, sz), Mats.Lit(rocks[(i + 1) % 2]), V(0, i * 61 + s * 20, 0));
                }
        }

        // ---- meshes from outlines ----

        // A circle outline (local x, z), as Outline gives them: from the front toward +x
        public static Vector2[] Circle(float radius, int n = 48)
        {
            var o = new Vector2[n];
            for (int i = 0; i < n; i++) o[i] = Polar(i * 360f / n) * radius;
            return o;
        }

        // A flat water surface (or sand light) over an outline, fanned from the middle: vertex colour red is 0 there and 1 at
        // the outline, which WaterSurface brightens along the glass and Caustics fades out toward it
        public static Mesh SurfaceMesh(Vector2[] o, float y)
        {
            var m = Make(d => AddCap(d, o, y));
            var colours = new Color[o.Length + 1];
            colours[0] = new Color(0, 0, 0, 1);
            for (int i = 1; i < colours.Length; i++) colours[i] = new Color(1, 0, 0, 1);
            m.colors = colours;
            m.name = "Water surface";
            return m;
        }

        // An outline as a solid: its sides and its top
        static Mesh Solid(Vector2[] o, float y0, float y1) => Make(m => { AddSides(m, o, y0, y1, false); AddCap(m, o, y1); });
        // A rim: the inside and outside of a band from y0 to y1 and its top
        static Mesh Rim(Vector2[] inner, Vector2[] outer, float y0, float y1) => Make(m =>
        {
            AddSides(m, outer, y0, y1, false);
            AddSides(m, inner, y0, y1, true);
            int start = m.v.Count;
            for (int i = 0; i < inner.Length; i++)
            {
                m.Add(V(inner[i].x, y1, inner[i].y), Vector3.up);
                m.Add(V(outer[i].x, y1, outer[i].y), Vector3.up);
            }
            for (int i = 0; i < inner.Length; i++)
            {
                int a = start + 2 * i, b = start + 2 * ((i + 1) % inner.Length);
                m.Quad(a, a + 1, b + 1, b, Vector3.up);
            }
        });

        sealed class MeshData
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public void Add(Vector3 p, Vector3 normal) { v.Add(p); n.Add(normal); uv.Add(new Vector2(p.x, p.z)); }
            public void Tri(int a, int b, int c, Vector3 want)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), want) < 0) (b, c) = (c, b);
                t.Add(a); t.Add(b); t.Add(c);
            }
            public void Quad(int a, int b, int c, int d, Vector3 want) { Tri(a, b, c, want); Tri(a, c, d, want); }
        }

        static Mesh Make(System.Action<MeshData> build)
        {
            var d = new MeshData();
            build(d);
            var m = new Mesh { name = "Tank shell" };
            m.SetVertices(d.v);
            m.SetNormals(d.n);
            m.SetUVs(0, d.uv);
            m.SetTriangles(d.t, 0);
            m.RecalculateBounds();
            return m;
        }

        static void AddSides(MeshData m, Vector2[] o, float y0, float y1, bool inward)
        {
            int start = m.v.Count, n = o.Length;
            for (int i = 0; i < n; i++)
            {
                var d = o[(i + 1) % n] - o[(i + n - 1) % n];
                var outward = new Vector3(d.y, 0, -d.x).normalized * (inward ? -1 : 1);
                m.Add(V(o[i].x, y0, o[i].y), outward);
                m.Add(V(o[i].x, y1, o[i].y), outward);
            }
            for (int i = 0; i < n; i++)
            {
                int a = start + 2 * i, b = start + 2 * ((i + 1) % n);
                var e = o[(i + 1) % n] - o[i];
                m.Quad(a, b, b + 1, a + 1, new Vector3(e.y, 0, -e.x) * (inward ? -1 : 1));
            }
        }

        // A flat top fanned from the water's middle (every outline is seen whole from there)
        static void AddCap(MeshData m, Vector2[] o, float y)
        {
            int hub = m.v.Count;
            m.Add(V(0, y, 0), Vector3.up);
            foreach (var p in o) m.Add(V(p.x, y, p.y), Vector3.up);
            for (int i = 0; i < o.Length; i++) m.Tri(hub, hub + 1 + i, hub + 1 + (i + 1) % o.Length, Vector3.up);
        }

        // Centres a model on `at` (x, y) with its back on the plane z = at.z (the stand's front), pressed to `depth` so the
        // name in front of it (LabelAt) is never inside it
        static void Fit(Transform shell, Transform model, Vector3 at, float depth)
        {
            Bounds? box = null;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>())
            {
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = shell.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    if (box is Bounds bb) { bb.Encapsulate(p); box = bb; } else box = new Bounds(p, Vector3.zero);
                }
            }
            if (box is not Bounds m) return;
            float k = depth / Mathf.Max(m.size.z, 1e-4f);
            model.localScale = V(1, 1, k);
            model.localPosition += V(at.x - m.center.x, at.y - m.center.y, at.z - m.max.z * k);
        }

        static void Put(Transform parent, Mesh mesh, Material m) => Put(parent, mesh, Vector3.zero, Vector3.one, m);

        static void Put(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
