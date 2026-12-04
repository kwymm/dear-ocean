using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Low-poly shell pieces are shared between all styles; no shell pieces have colliders (TankView's covers them).
    static class TankShell
    {
        static Mesh roundedBox;
        static Mesh RoundedBoxMesh()
        {
            if (roundedBox) return roundedBox;
            float[] t = { -0.5f, -0.35f, 0.35f, 0.5f };
            var vertices = new Vector3[96];
            var triangles = new int[324];
            int vi = 0, ti = 0;
            for (int face = 0; face < 6; face++)
            {
                int start = vi;
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                {
                    float a = t[x], b = t[y];
                    Vector3 p = face == 0 ? V(0.5f, b, -a) : face == 1 ? V(-0.5f, b, a) :
                        face == 2 ? V(a, 0.5f, -b) : face == 3 ? V(a, -0.5f, b) :
                        face == 4 ? V(a, b, 0.5f) : V(-a, b, -0.5f);
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -0.35f, 0.35f), Mathf.Clamp(p.y, -0.35f, 0.35f), Mathf.Clamp(p.z, -0.35f, 0.35f));
                    vertices[vi++] = q + (p - q).normalized * 0.15f;
                }
                for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++)
                {
                    int n = start + y * 4 + x;
                    triangles[ti++] = n; triangles[ti++] = n + 1; triangles[ti++] = n + 4;
                    triangles[ti++] = n + 1; triangles[ti++] = n + 5; triangles[ti++] = n + 4;
                }
            }
            roundedBox = new Mesh { name = "Soft shell block", vertices = vertices, triangles = triangles };
            roundedBox.RecalculateNormals(); roundedBox.RecalculateBounds();
            return roundedBox;
        }

        static void Block(Transform parent, Vector3 pos, Vector3 size, Color color, bool shadows = false)
        {
            var go = new GameObject("Soft block");
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = RoundedBoxMesh();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats.Lit(color);
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // The opening encloses the rectangular water volume; the ring has front,
        // back, inner and outer faces, with separate normals at the hard edges.
        static void Frame(Transform parent, float w, float h, float z, float thickness, float radius, Color color)
        {
            const int segments = 6;
            int count = 4 * (segments + 1);
            var inner = new Vector3[count];
            var outer = new Vector3[count];
            float iw = w / 2 + radius * 0.35f, ih = h / 2 + radius * 0.35f;
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? 1 : -1, sy = c < 2 ? 1 : -1;
                float cx = sx * (iw - radius), cy = h / 2 + sy * (ih - radius);
                for (int j = 0; j <= segments; j++)
                {
                    float a = (c * 90f + j * 90f / segments) * Mathf.Deg2Rad;
                    int k = c * (segments + 1) + j;
                    inner[k] = V(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius, z);
                    outer[k] = V(cx + Mathf.Cos(a) * (radius + thickness), cy + Mathf.Sin(a) * (radius + thickness), z);
                }
            }
            var vertices = new Vector3[count * 16];
            var triangles = new int[count * 24];
            Vector3 depth = V(0, 0, 0.18f);
            for (int i = 0; i < count; i++)
            {
                int n = (i + 1) % count;
                int v = i * 16, t = i * 24;
                // Counter-clockwise winding as viewed from outside each face.
                FrameQuad(vertices, triangles, v, t, inner[i], inner[n], outer[i], outer[n]);
                FrameQuad(vertices, triangles, v + 4, t + 6, inner[n] + depth, inner[i] + depth, outer[n] + depth, outer[i] + depth);
                FrameQuad(vertices, triangles, v + 8, t + 12, outer[i], outer[n], outer[i] + depth, outer[n] + depth);
                FrameQuad(vertices, triangles, v + 12, t + 18, inner[n], inner[i], inner[n] + depth, inner[i] + depth);
            }
            var mesh = new Mesh { name = "Extruded rounded frame", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Rounded frame"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = Mats.Lit(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ShellMeshOwner>().mesh = mesh;
        }

        static void FrameQuad(Vector3[] vertices, int[] triangles, int v, int t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            vertices[v] = a; vertices[v + 1] = b; vertices[v + 2] = c; vertices[v + 3] = d;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v + 1; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }

        // Map mockup 2-1: every tank is a big rounded window in a bulge of the hall's cream wall, from the floor to above
        // the water, with a sill under it and its name over it. "round" rims the window in pale limestone, "stone" in
        // sandstone with boulders on top and at its feet. The bulge runs back into the hall wall (FloorLayout puts the
        // tank's back 0.35 m from it); TankView's collider spans it.
        const float Rim = 0.24f, Corner = 0.28f;
        public const float Margin = 0.32f; // the bulge either side of the rim

        // The rim's outer edges: half its width, its top over the tank floor, and its front
        static float RimHalf(Vector3 inner) => inner.x / 2 + Corner * 0.35f + Rim;
        static float RimTop(Vector3 inner) => inner.y + Corner * 0.35f + Rim;
        static float RimFront(Vector3 inner) => -inner.z / 2 - 0.1f;

        // Half the bulge's width (TankView's collider and HallLook's lamps go by it)
        public static float HalfWidth(Vector3 inner) => RimHalf(inner) + Margin;
        // Where the name goes: on a card over the window, facing the hall
        public static Vector3 LabelAt(Vector3 inner) => V(0, RimTop(inner) + 0.22f, RimFront(inner) + 0.04f);

        public static void Build(Transform shell, Vector3 inner, string style)
        {
            float w = inner.x, h = inner.y, d = inner.z, ground = TankView.StandHeight + 0.06f;
            bool stone = style == "stone";
            float ox = RimHalf(inner), top = RimTop(inner), low = -(Corner * 0.35f + Rim), z0 = RimFront(inner);
            float zf = z0 + 0.08f, zb = d / 2 + 0.4f, X = ox + Margin, T = top + 0.45f; // the bulge: front, back in the wall, half width, top
            float depth = zb - zf, zc = (zf + zb) / 2, mid = ox - 0.12f; // the bulge's inner edges hide behind the rim
            Color wall = HallLook.Wall, trim = HallLook.Trim;
            foreach (int s in new[] { -1, 1 })
                P(shell, PrimitiveType.Cube, V(s * (X + mid) / 2, (T - ground) / 2, zc), V(X - mid, T + ground, depth), wall);
            P(shell, PrimitiveType.Cube, V(0, (top - 0.12f + T) / 2, zc), V(2 * mid, T - top + 0.12f, depth), wall);
            P(shell, PrimitiveType.Cube, V(0, (low + 0.12f - ground) / 2, zc), V(2 * mid, low + 0.12f + ground, depth), wall);

            // the window: the rim, and the water's sides and top seen through it. Few colours: each is a draw call per tank
            Color rim = stone ? Palette.Hex("#CFA57E") : trim, dark = Palette.Hex("#B88B66");
            Frame(shell, w, h, z0, Rim, Corner, rim);
            Color deep = Palette.Hex("#3F86C9");
            foreach (int s in new[] { -1, 1 })
                P(shell, PrimitiveType.Cube, V(s * (w / 2 + 0.08f), h / 2, 0.05f), V(0.16f, h + 0.3f, d + 0.1f), deep, glow: 0.35f);
            P(shell, PrimitiveType.Cube, V(0, h + 0.08f, 0.05f), V(w + 0.3f, 0.16f, d + 0.1f), deep, glow: 0.35f);
            Block(shell, V(0, low - 0.04f, zf - 0.08f), V(2 * ox + 0.14f, 0.12f, 0.26f), stone ? dark : trim);

            // the name card over the window (TankView puts the text on it): the nameplate model, else a plain card
            var at = LabelAt(inner);
            float cardW = Mathf.Min(1.4f, 2 * mid - 0.3f);
            var plate = ModelLibrary.Get("sign_nameplate") ? AquariumWorld.Prop(shell, "sign_nameplate", Vector3.zero, cardW / 2, false, 180) : null;
            if (plate) Fit(shell, plate, V(0, at.y, zf), 0.03f);
            else P(shell, PrimitiveType.Cube, V(0, at.y, zf - 0.015f), V(cardW, 0.24f, 0.03f), trim);

            if (!stone)
            {
                P(shell, PrimitiveType.Cube, V(0, T + 0.05f, zc - 0.03f), V(2 * X + 0.12f, 0.1f, depth + 0.06f), trim);
                return;
            }
            // sandstone boulders along the top and at both feet
            Color[] rocks = { rim, dark };
            int n = Mathf.RoundToInt(X * 2.2f);
            for (int i = 0; i < n; i++)
            {
                float x = -X + (i + 0.5f) * 2 * X / n, sz = 0.45f + 0.12f * ((i * 7) % 3);
                Put(shell, HallLook.Blob(), V(x, T + sz * 0.22f, zf + 0.2f), V(sz * 1.3f, sz * 0.75f, sz), rocks[i % 2], V(0, i * 47, 0));
            }
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 3; i++)
                {
                    float sz = 0.5f - i * 0.12f;
                    Put(shell, HallLook.Blob(), V(s * (X - 0.15f - i * 0.28f), sz * 0.3f - ground, zf - 0.12f - (i % 2) * 0.12f), V(sz * 1.2f, sz * 0.8f, sz), rocks[(i + 1) % 2], V(0, i * 61 + s * 20, 0));
                }
        }

        // Centres a model on `at` (x, y) with its back on the wall plane z = at.z, pressed to `depth` so the name in front
        // of it (TankShell.LabelAt) is never inside it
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

        static void Put(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color c, Vector3 euler)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats.Lit(c);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    sealed class ShellMeshOwner : MonoBehaviour
    {
        public Mesh mesh;
        void OnDestroy() { if (mesh) Shapes.Kill(mesh); }
    }
}
