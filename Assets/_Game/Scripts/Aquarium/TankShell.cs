using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Low-poly shell pieces are shared between all styles; no shell pieces have colliders.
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

        static readonly string[] SizeNames = { "small", "medium", "large" };
        // Framed models: their see-through opening as fractions of the model's width and height
        // (tools/blender_static.py prints them); the others are bases under a glass box.
        static readonly Dictionary<string, (float width, float top)> Openings = new Dictionary<string, (float, float)>
        {
            ["tank_round_small"] = (0.725f, 0.863f), ["tank_round_large"] = (0.876f, 0.90f),
        };

        // The pipeline model for this style and size (Resources/Models/tank_<style>_<size>), stretched to the tank:
        // a frame's opening goes around the water, a base fills the stand from the hall floor to the tank floor.
        static bool Model(Transform shell, Vector3 inner, int size, string style)
        {
            string id = $"tank_{style}_{SizeNames[size]}";
            var prefab = ModelLibrary.Get(id);
            if (!prefab) return false;
            float w = inner.x, h = inner.y, d = inner.z, ground = TankView.StandHeight + 0.06f;
            var holder = new GameObject(id).transform;
            holder.SetParent(shell, false);
            var model = Object.Instantiate(prefab, holder, false);
            var b = LocalBounds(holder);
            model.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
            bool framed = Openings.TryGetValue(id, out var opening);
            holder.localPosition = V(0, -ground, 0);
            holder.localRotation = Quaternion.Euler(0, 180, 0); // models face +z, tank fronts face -z
            holder.localScale = framed
                ? V((w + 0.04f) / (opening.width * b.size.x), (ground + h + 0.02f) / (opening.top * b.size.y), (d + 0.3f) / b.size.z)
                : V((w + 0.3f) / b.size.x, ground / b.size.y, (d + 0.3f) / b.size.z);
            if (!framed) GlassEdges(shell, w, h, d);
            return true;
        }

        static Bounds LocalBounds(Transform root)
        {
            Bounds? box = null;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (box is Bounds bb) { bb.Encapsulate(p); box = bb; } else box = new Bounds(p, Vector3.zero);
                }
            }
            return box ?? new Bounds(Vector3.zero, Vector3.one);
        }

        public static void Build(Transform shell, Vector3 inner, int size, string style)
        {
            float w = inner.x, h = inner.y, d = inner.z;
            Color cream = Palette.Hex("#E9C8A2"), wood = Palette.Hex("#B87850"), dark = Palette.Hex("#68483B");
            if (Model(shell, inner, size, style)) { Plaque(shell, w, d, wood, dark); return; }
            Color sand = Palette.Hex("#EBC18D"), clay = Palette.Hex("#C87959"), clay2 = Palette.Hex("#D38B66");
            if (style == "stone")
            {
                Block(shell, V(0, -0.46f, 0), V(w + 0.3f, 0.67f, d + 0.25f), clay, true);
                int columns = size + 3;
                for (int row = 0; row < 2; row++) for (int i = 0; i < columns; i++)
                {
                    float width = (w + 0.24f) / columns;
                    float x = -w / 2 - 0.12f + width * (i + 0.5f);
                    Block(shell, V(x, -0.62f + row * 0.29f, -d / 2 - 0.13f), V(width * 0.98f, 0.29f, 0.19f), (i + row) % 3 == 0 ? clay2 : clay);
                }
                Block(shell, V(0, -0.12f, 0), V(w + 0.42f, 0.24f, d + 0.42f), sand);
                GlassEdges(shell, w, h, d);
            }
            else if (size == 1)
            {
                float diameter = d + 0.38f;
                Block(shell, V(0, -0.55f, 0), V(w + 0.48f, 0.48f, diameter + 0.24f), wood, true);
                P(shell, PrimitiveType.Cylinder, V(0, -0.72f, 0), V(w + 0.25f, 0.07f, diameter + 0.08f), dark);
                Block(shell, V(0, -0.22f, 0), V(w + 0.3f, 0.18f, diameter + 0.1f), wood);
                GlassEdges(shell, w, h, d);
                // Faint reflections give the pale island a readable glass surface.
                Color reflection = Palette.A(Palette.Hex("#F3FFF5"), 0.08f);
                for (int i = 0; i < 2; i++)
                    P(shell, PrimitiveType.Quad, V((-0.28f + i * 0.48f) * w, h * 0.58f, -d / 2 - 0.045f),
                        V(w * 0.07f, h * 0.65f, 1), reflection, V(0, 0, -10), glass: true);
            }
            else
            {
                if (size == 0)
                {
                    Block(shell, V(0, h / 2, d / 2 + 0.14f), V(w + 0.7f, h + 0.7f, 0.3f), cream, true);
                    Frame(shell, w + 0.16f, h + 0.16f, -d / 2 - 0.12f, 0.18f, 0.22f, cream);
                    Frame(shell, w, h, -d / 2 - 0.14f, 0.11f, 0.16f, dark);
                    Block(shell, V(0, -0.2f, -d / 2 - 0.15f), V(w + 0.65f, 0.18f, 0.4f), wood);
                    foreach (float x in new[] { -0.4f, 0.4f })
                        Block(shell, V(x * w, -0.45f, -d / 2), V(0.16f, 0.4f, 0.28f), wood);
                }
                else
                {
                    Block(shell, V(0, -0.46f, 0), V(w + 0.7f, 0.45f, d + 0.45f), cream, true);
                    foreach (float x in new[] { -0.4f, 0.4f })
                        Block(shell, V(x * w, -0.72f, 0), V(0.5f, 0.2f, d + 0.25f), wood);
                    Frame(shell, w, h, -d / 2 - 0.12f, 0.2f, 0.35f, dark);
                }
            }
            Plaque(shell, w, d, wood, dark);
        }

        // The separate label text remains stable while this matching card is rebuilt.
        static void Plaque(Transform shell, float w, float d, Color wood, Color dark)
        {
            float px = w / 2 + 0.65f;
            P(shell, PrimitiveType.Cube, V(px, -0.44f, -d / 2), V(0.09f, 0.82f, 0.09f), dark);
            P(shell, PrimitiveType.Cube, V(px, -0.02f, -d / 2), V(1.5f, 0.06f, 0.8f), wood, V(20, 0, 0));
            P(shell, PrimitiveType.Cube, V(px, 0.018f, -d / 2 - 0.012f), V(1.4f, 0.008f, 0.7f), Palette.Hex("#F3E4C6"), V(20, 0, 0));
        }

        // Clear glass: only the box's edges show, as thin pale lines.
        static void GlassEdges(Transform parent, float w, float h, float d)
        {
            Color edge = Palette.Hex("#EAF6F4");
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                P(parent, PrimitiveType.Cube, V(x * (w / 2 + 0.02f), h / 2, z * (d / 2 + 0.02f)), V(0.025f, h, 0.025f), edge);
            foreach (float z in new[] { -1f, 1f })
                P(parent, PrimitiveType.Cube, V(0, h + 0.01f, z * (d / 2 + 0.02f)), V(w + 0.06f, 0.02f, 0.02f), edge);
            foreach (float x in new[] { -1f, 1f })
                P(parent, PrimitiveType.Cube, V(x * (w / 2 + 0.02f), h + 0.01f, 0), V(0.02f, 0.02f, d + 0.06f), edge);
        }
    }

    sealed class ShellMeshOwner : MonoBehaviour
    {
        public Mesh mesh;
        void OnDestroy() { if (mesh) Shapes.Kill(mesh); }
    }
}
