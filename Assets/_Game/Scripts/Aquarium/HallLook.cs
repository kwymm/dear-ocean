using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // The 1F interior from the user's pick, map mockup 2-1 (art/mockups/2026-12-03/map2_1.png):
    // - a lavender and cream marble checker floor, cream stone walls with a skirting and a cornice, a light ceiling with downlights
    // - grey-blue stone columns, and arches over every doorway and across the corridors
    // - each wall tank a rounded window in a bulge of the wall (TankShell), a lantern either side and a planter under it
    // - small trees, potted plants and flower bushes in the halls' corners, rocks in the coastal and reef halls, and a
    //   planted island with lantern posts in the middle of the big halls
    // - the atrium: a glowing cylinder tank on a planter under a ring of light, with banners, kiosks and a ring of columns
    // Lamps glow by emission only (no real-time lights). Small decor sits on DecorLayer, which the walk camera stops drawing
    // beyond DecorDistance: nothing hides the halls behind a wall, so they would all be drawn.
    public static class HallLook
    {
        public const int DecorLayer = 6;
        public const float DecorDistance = 22f; // 26: the long corridor drew ~15 more lanterns and bushes too small to see

        // The lobby, the atrium and the plaza round it are one tall hall; the halls and corridors keep Floor1.WallHeight
        public const float HighCeiling = 7f;
        public static bool Grand(int r, int c) => "O@Lv=".IndexOf(Floor1.At(r, c)) >= 0;
        public static float CeilingOver(int r, int c) => Grand(r, c) ? HighCeiling : Floor1.WallHeight;

        // Every cell's ceiling at its height, as one mesh (DevShots switches it off for the map)
        public static Renderer Ceilings(Transform room)
        {
            var b = new MeshBuild();
            float h = Floor1.Cell / 2;
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    if (Floor1.At(r, c) == ' ') continue;
                    var p = Floor1.Center(r, c) + Vector3.up * CeilingOver(r, c);
                    b.Quad(p + V(-h, 0, -h), p + V(h, 0, -h), p + V(h, 0, h), p + V(-h, 0, h), Vector3.down);
                }
            return Put(room, b.Done("Ceiling"), Vector3.zero, Vector3.one, Mats.Lit(Ceiling, 0.5f)).GetComponent<Renderer>(); // lit from below only by the dim ground ambient
        }

        // The tall hall's walls above Floor1.WallHeight, on every edge it shares with a lower room or the outside: over
        // walls and over openings alike, with a moulding where the low ceiling meets them and a cornice at the top
        public static void UpperWalls(Transform room)
        {
            float y0 = Floor1.WallHeight, y1 = HighCeiling, t = Floor1.WallThickness, h = Floor1.Cell / 2;
            MeshBuild walls = new MeshBuild(), trim = new MeshBuild(), lights = new MeshBuild(); // one mesh each: ~100 edges
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    if (!Grand(r, c)) continue;
                    foreach (var (dr, dc) in Steps)
                    {
                        if (Grand(r + dr, c + dc)) continue;
                        var edge = Floor1.Center(r, c) + V(dc, 0, -dr) * h;
                        float along = Floor1.Cell + t;
                        Vector3 Size(float y, float grow) => dr != 0 ? V(along + grow, y, t + grow) : V(t + grow, y, along + grow);
                        walls.Box(edge + Vector3.up * ((y0 + y1) / 2), Size(y1 - y0, 0));
                        trim.Box(edge + Vector3.up * (y0 + 0.07f), Size(0.14f, 0.1f));
                        trim.Box(edge + Vector3.up * (y1 - 0.1f), Size(0.14f, 0.1f));
                        // a warm light line on the moulding washing the wall above it (cove lighting)
                        var inward = V(-dc, 0, dr);
                        lights.Box(edge + inward * (t / 2 + 0.07f) + Vector3.up * (y0 + 0.16f), dr != 0 ? V(along, 0.04f, 0.04f) : V(0.04f, 0.04f, along));
                        wash.Add((edge + inward * (t / 2 + 0.02f) + Vector3.up * (y0 + 1.0f), (dr != 0 ? Vector3.right : Vector3.forward) * (h + 0.6f), Vector3.up * 1.0f, CoveColor));
                    }
                }
            Put(room, walls.Done("Upper walls"), Vector3.zero, Vector3.one, Mats.Lit(Wall));
            Put(room, trim.Done("Upper mouldings"), Vector3.zero, Vector3.one, Mats.Lit(Trim));
            Put(room, lights.Done("Cove lights"), Vector3.zero, Vector3.one, Mats.Lit(Lamp, 1.6f));
        }

        static Color H(string hex) => Palette.Hex(hex);
        public static readonly Color Wall = H("#ECE2D7"), Ceiling = H("#E2DCEC");
        internal static readonly Color Lavender = H("#C9C1E3"), Pale = H("#F1EDF5"), Grout = H("#F8F6FB"),
            Trim = H("#F6F0E8"), Skirting = H("#B8B1C9"), Stone = H("#9BA1BB"), StoneTrim = H("#D8D2E2"),
            Brass = H("#A9834F"), Lamp = H("#FFC072"), Leaf = H("#5F9F4F"), Leaf2 = H("#86BC5E"),
            Bloom = H("#A98BE2"), Bloom2 = H("#CDB9F3"), Planter = H("#E6DDD2"), Wood = H("#B98C63"),
            Bark = H("#8A6446"), Soil = H("#6B5A48"), Rock = H("#9A97A6"), Rock2 = H("#B7B3C0");
        static readonly (int dr, int dc)[] Steps = { (-1, 0), (1, 0), (0, -1), (0, 1) };

        // Smoothness (and metal) per palette colour: matte walls, satin trim and planters, polished stone columns, brass
        public static void Finishes()
        {
            foreach (var c in new[] { Wall, Ceiling, Soil, Bark }) Mats.Finish(c, 0.08f);
            foreach (var c in new[] { Trim, Planter, Skirting, Rock, Rock2, Bloom, Bloom2 }) Mats.Finish(c, 0.28f);
            foreach (var c in new[] { Leaf, Leaf2, Wood, StoneTrim }) Mats.Finish(c, 0.4f);
            Mats.Finish(Stone, 0.6f);
            Mats.Finish(Brass, 0.62f, 0.85f);
        }

        public static Material Floor(float width, float depth)
        {
            var m = NewMaterial("Lit", Color.white);
            m.mainTexture = Resources.Load<Texture2D>("Textures/hall_floor") ?? Marble(); // Codex marble (tools/texture_tile.py)
            m.mainTextureScale = new Vector2(width / 2, depth / 2); // two 1 m tiles per 2 m cell, lined up with the cells
            m.SetFloat("_Smoothness", 0.72f); // polished: it picks up the hall's reflection probe (AquariumWorld)
            return m;
        }

        // Stone texture on the walls, columns and ceilings (Codex pictures made into grey detail maps by
        // tools/texture_tile.py): each surface keeps its palette colour, the map only adds the stone's mottling. The
        // map is projected from the world along each face's main axis, so it has the same scale on every box, column
        // and merged mesh, which have no UVs of their own that fit. Run before static batching.
        public static void Surfaces(Transform room)
        {
            const float mean = 0.9f; // the maps' mean (tools/texture_tile.py DETAIL_MEAN)
            var maps = new Dictionary<Material, (string id, float metres)>
            {
                [Mats.Lit(Wall)] = ("hall_wall", 2f), [Mats.Lit(Ceiling)] = ("hall_ceiling", 2f), [Mats.Lit(Stone)] = ("hall_column", 1f),
            };
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>())
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || !maps.TryGetValue(r.sharedMaterial, out var map)) continue;
                var mesh = Object.Instantiate(f.sharedMesh);
                var v = mesh.vertices;
                var n = mesh.normals;
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var p = r.transform.TransformPoint(v[i]) / map.metres;
                    var a = r.transform.TransformDirection(n.Length > 0 ? n[i] : Vector3.up);
                    a = new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));
                    uv[i] = a.y >= a.x && a.y >= a.z ? new Vector2(p.x, p.z) : a.x >= a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                }
                mesh.uv = uv;
                f.sharedMesh = mesh;
            }
            foreach (var (m, map) in maps.Select(kv => (kv.Key, kv.Value)))
            {
                var tex = Resources.Load<Texture2D>("Textures/" + map.id);
                if (!tex) continue;
                m.mainTexture = tex;
                m.color /= mean;
            }
        }

        public static void WallTrim(Transform room, Vector3 center, Vector3 size)
        {
            P(room, PrimitiveType.Cube, V(center.x, 0.14f, center.z), V(size.x + 0.06f, 0.28f, size.z + 0.06f), Skirting);
            P(room, PrimitiveType.Cube, V(center.x, Floor1.WallHeight - 0.1f, center.z), V(size.x + 0.1f, 0.14f, size.z + 0.1f), Trim);
        }

        // Everything but the atrium (built before it, `radius` its tank): no downlights under the atrium's ring of ceiling
        public static void Build(Transform room, Vector3 atrium, float radius)
        {
            shine.Add((atrium, Vector2.one * (radius + 0.8f) * 2, 0, Palette.A(H("#7CC4F4"), 0.5f))); // the atrium tank's glow, beyond its planter
            Downlights(room, atrium, radius + 4f);
            WallShade();
            foreach (var s in Doorways()) Arch(room, s);
            foreach (var s in CorridorArches()) Arch(room, s);
            Alcoves(room);
            Plants(room);
            foreach (int c in new[] { 16, 19 }) // flower planters either side of the entrance doors
                Planterbox(room, Floor1.Center(Floor1.Rows - 1, c) + V(c < 18 ? 0.5f : -0.5f, 0, -0.35f));
            WaterLook.FloorShine(room, shade.Concat(shine).ToList());
            WaterLook.WallGlow(room, wash);
            shade.Clear();
            wash.Clear();
        }

        // A soft dark band on the floor along both faces of every wall, as light bounced round a room leaves its edges
        // darker (the level is built at run time, so no baked light can do it)
        static void WallShade()
        {
            foreach (var (center, size) in Floor1.Walls())
            {
                bool alongX = size.x > size.z;
                float length = (alongX ? size.x : size.z) / 2, off = (alongX ? size.z : size.x) / 2 + 0.22f;
                foreach (int side in new[] { -1, 1 })
                {
                    var at = V(center.x, 0, center.z) + (alongX ? V(0, 0, side * off) : V(side * off, 0, 0));
                    shade.Add((at, alongX ? new Vector2(length, 0.42f) : new Vector2(0.42f, length), 0, WallShadeColor));
                }
            }
        }

        // light pools for the polished floor, gathered while the lamps and tanks are placed, and contact shadows (drawn first)
        static readonly List<(Vector3 at, Vector2 half, float yaw, Color c)> shine = new List<(Vector3, Vector2, float, Color)>();
        static readonly List<(Vector3 at, Vector2 half, float yaw, Color c)> shade = new List<(Vector3, Vector2, float, Color)>();
        static readonly Color ShadeColor = Palette.A(H("#3A3050"), 0.38f), WallShadeColor = Palette.A(H("#3A3050"), 0.2f);
        // warm light the lamps spread on the wall round them
        static readonly List<(Vector3 at, Vector3 right, Vector3 up, Color c)> wash = new List<(Vector3, Vector3, Vector3, Color)>();
        static readonly Color WashColor = Palette.A(H("#FFC98A"), 0.42f), CoveColor = Palette.A(H("#FFD6A0"), 0.3f);
        public static void Shade(Vector3 at, Vector2 half, float yaw) => shade.Add((at, half, yaw, ShadeColor));
        static readonly Color LampShine = Palette.A(H("#FFC98A"), 0.5f), TankShine = Palette.A(H("#7CC4F4"), 0.45f),
            DownShine = Palette.A(H("#FFE2B8"), 0.38f);

        // ---- layout (plain data, so tests can check it) ----

        public struct Span
        {
            public Vector3 center; // on the wall line (doorways) or across the corridor (arches), at floor level
            public bool alongX;    // the opening runs along x
            public float width;    // between the cell lines; the wall ends or faces stand WallThickness/2 inside
            public bool corridor;
        }

        static bool ClosedHall(char ch) => ch != '.' && ch != 'O' && ch != 'L' && Floor1.Halls.ContainsKey(ch);

        static char HallOf(int r, int c)
        {
            foreach (var (dr, dc) in Steps)
                if (ClosedHall(Floor1.At(r + dr, c + dc))) return Floor1.At(r + dr, c + dc);
            return '?';
        }

        // The '+' cell's edge toward (dr, dc) leads out of its hall
        static bool Leads(int r, int c, int dr, int dc)
        {
            if (Floor1.At(r, c) != '+') return false;
            char n = Floor1.At(r + dr, c + dc);
            return n != '+' && n != ' ' && Floor1.Zone(r + dr, c + dc) != HallOf(r, c);
        }

        // Each run of '+' cells along a hall's wall line, as one opening on that line
        public static List<Span> Doorways()
        {
            var list = new List<Span>();
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                    foreach (var (dr, dc) in Steps)
                    {
                        int sr = dc != 0 ? 1 : 0, sc = dr != 0 ? 1 : 0; // along the wall line
                        if (!Leads(r, c, dr, dc) || Leads(r - sr, c - sc, dr, dc)) continue; // only from a run's first cell
                        int k = 1;
                        while (Leads(r + k * sr, c + k * sc, dr, dc)) k++;
                        var first = (Floor1.Center(r, c) + Floor1.Center(r + dr, c + dc)) / 2;
                        int lr = r + (k - 1) * sr, lc = c + (k - 1) * sc;
                        var last = (Floor1.Center(lr, lc) + Floor1.Center(lr + dr, lc + dc)) / 2;
                        list.Add(new Span { center = (first + last) / 2, alongX = dr != 0, width = k * Floor1.Cell });
                    }
            return list;
        }

        // Across each straight corridor (1 or 2 cells wide, walls on both sides), every third cell
        public static List<Span> CorridorArches()
        {
            var list = new List<Span>();
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    if (Floor1.At(r, c) != '.') continue;
                    for (int across = 0; across < 2; across++) // 0: the arch spans north-south, 1: west-east
                    {
                        int dr = across == 0 ? 1 : 0, dc = 1 - dr;
                        if ((across == 0 ? c : r) % 3 != 1 || !Floor1.Walled(r - dr, c - dc, r, c)) continue;
                        int k = 1;
                        while (Floor1.At(r + k * dr, c + k * dc) == '.' && k < 3) k++;
                        int lr = r + (k - 1) * dr, lc = c + (k - 1) * dc;
                        if (k > 2 || !Floor1.Walled(lr, lc, lr + dr, lc + dc)) continue;
                        list.Add(new Span { center = (Floor1.Center(r, c) + Floor1.Center(lr, lc)) / 2, alongX = across == 1, width = k * Floor1.Cell, corridor = true });
                    }
                }
            return list;
        }

        // ---- pieces ----

        static void Arch(Transform room, Span s)
        {
            float clear = s.width - Floor1.WallThickness;
            float rise = Mathf.Min(clear / 2, 0.8f), apex = Floor1.WallHeight - 0.3f, spring = apex - rise;
            var rot = Quaternion.Euler(0, s.alongX ? 0 : 90, 0);
            Vector3 along = rot * Vector3.right, run = rot * Vector3.forward;
            float depth = s.corridor ? 0.4f : Floor1.WallThickness + 0.12f;
            Put(room, ArchPanel(clear, rise, Floor1.WallHeight - spring, depth), s.center + Vector3.up * spring, Vector3.one, Mats.Lit(Trim), rot.eulerAngles);
            bool narrow = s.corridor && s.width <= Floor1.Cell;
            foreach (int side in new[] { -1, 1 })
            {
                var end = s.center + along * (side * clear / 2);
                if (narrow) P(room, PrimitiveType.Cube, end - along * (side * 0.08f) + Vector3.up * (Floor1.WallHeight / 2), V(0.16f, Floor1.WallHeight, 0.5f), Stone, rot.eulerAngles);
                else Column(room, end - along * (side * (s.corridor ? 0.22f : 0)), 0.26f);
                if (s.corridor && (!narrow || side > 0)) Bollard(room, end - along * (side * 0.32f) + run * 1f);
            }
            if (s.corridor && !narrow) // a lantern hanging from the arch's crown
            {
                var top = s.center + Vector3.up * apex;
                if (LampModel(room, "light_pendant", top + Vector3.down * 0.85f, 0.45f, run))
                    Put(room, Cylinder(), top + Vector3.down * 0.2f, V(0.025f, 0.2f, 0.025f), Mats.Lit(Brass), decor: true);
                else
                {
                    Put(room, Cylinder(), top + Vector3.down * 0.2f, V(0.025f, 0.2f, 0.025f), Mats.Lit(Brass), decor: true);
                    Lantern(room, top + Vector3.down * 0.55f, 0.2f);
                }
            }
        }

        public static void Column(Transform room, Vector3 at, float radius, float h = Floor1.WallHeight)
        {
            Put(room, Cylinder(), at + V(0, 0.12f, 0), V(radius * 2.7f, 0.12f, radius * 2.7f), Mats.Lit(StoneTrim));
            var shaft = Put(room, Cylinder(), at + V(0, h / 2, 0), V(radius * 2, h / 2, radius * 2), Mats.Lit(Stone));
            Put(room, Cylinder(), at + V(0, h - 0.3f, 0), V(radius * 2.5f, 0.07f, radius * 2.5f), Mats.Lit(StoneTrim));
            P(room, PrimitiveType.Cube, at + V(0, h - 0.12f, 0), V(radius * 2.8f, 0.24f, radius * 2.8f), StoneTrim);
            Shade(at, Vector2.one * radius * 2.4f, 0);
            var solid = shaft.gameObject.AddComponent<CapsuleCollider>(); // the shaft's scale makes this its own size
            solid.radius = 0.5f;
            solid.height = 2f;
        }

        // A lamp model of the picked set (art/mockups/2026-12-03/hall_lights_2.png) standing at `at`, `height` tall, its
        // front turned to `facing`; its frosted glass glows (tools/emission_mask.py). Null when the model is missing:
        // the callers then draw the old lantern.
        static readonly Dictionary<string, Material> lampMaterials = new Dictionary<string, Material>();
        static Transform LampModel(Transform room, string id, Vector3 at, float height, Vector3 facing)
        {
            var lamp = AquariumWorld.Prop(room, id, at, height, true, Quaternion.LookRotation(facing).eulerAngles.y);
            if (!lamp) return null;
            SetLayer(lamp, DecorLayer);
            var mask = Resources.Load<Texture2D>("Models/" + id + "_emission");
            foreach (var r in lamp.GetComponentsInChildren<Renderer>())
            {
                if (!mask || !r.sharedMaterial) continue;
                if (!lampMaterials.TryGetValue(id, out var m) || !m)
                {
                    // a clone of the shipped Lit (Mats), whose emission variant is in the build; the FBX's own material
                    // with emission switched on at run time stayed dark in the build
                    m = new Material(Mats.Lit(Color.white)) { mainTexture = r.sharedMaterial.mainTexture };
                    m.SetFloat("_Smoothness", 0.1f); // like every imported model (ModelImportSettings)
                    m.SetFloat("_Metallic", 0f);
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", mask);
                    m.SetColor("_EmissionColor", H("#FFD9A0") * 2.4f); // over the bloom threshold, like the old lantern glass
                    lampMaterials[id] = m;
                }
                r.sharedMaterial = m; // one per kind of lamp: they still batch
            }
            return lamp;
        }

        // A tank item's model standing at `at`, `height` tall, as decor of the atrium tank
        static bool TankModel(Transform room, string id, Vector3 at, float height, float yaw)
        {
            var model = AquariumWorld.Prop(room, id, at, height, true, yaw);
            if (model) SetLayer(model, DecorLayer);
            return model;
        }

        // Moves a placed model along `outward` until its back touches the wall plane through `wall`
        static void AgainstWall(Transform model, Vector3 wall, Vector3 outward)
        {
            float back = float.MaxValue;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                    back = Mathf.Min(back, Vector3.Dot(b.center + Vector3.Scale(b.extents, V((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)) - wall, outward));
            }
            if (back < float.MaxValue) model.position -= outward * back;
        }

        // A glowing lantern centred at `at`: a warm glass body in a brass frame of four posts, a base, a domed roof and a finial
        static void Lantern(Transform room, Vector3 at, float size)
        {
            Put(room, Cylinder(), at, V(size * 0.8f, size * 0.65f, size * 0.8f), Mats.Lit(Lamp, 2.2f), decor: true); // over the bloom threshold
            Put(room, LanternFrame(), at, S(size), Mats.Lit(Brass), decor: true);
        }

        // The brass of a lantern 1 wide, as one mesh: in pieces, the ~150 lanterns split the static batches into many more draws
        static Mesh lanternFrame;
        static Mesh LanternFrame()
        {
            if (lanternFrame) return lanternFrame;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = probe.GetComponent<MeshFilter>().sharedMesh;
            Kill(probe);
            Vector3 up = Vector3.up;
            var parts = new List<(Mesh mesh, Vector3 at, Vector3 scale, float yaw)>
            {
                (Cylinder(), -up * 0.7f, V(1, 0.08f, 1), 0), (Cylinder(), up * 0.68f, V(1.05f, 0.06f, 1.05f), 0),
                (Blob(), up * 0.82f, V(1, 0.42f, 1), 0), (Blob(), up * 1.1f, S(0.22f), 0),
            };
            for (int i = 0; i < 4; i++)
                parts.Add((cube, Quaternion.Euler(0, 45 + 90 * i, 0) * Vector3.forward * 0.42f, V(0.08f, 1.36f, 0.08f), 45 + 90 * i));
            var combine = parts.Select(p => new CombineInstance { mesh = p.mesh, transform = Matrix4x4.TRS(p.at, Quaternion.Euler(0, p.yaw, 0), p.scale) }).ToArray();
            lanternFrame = new Mesh { name = "Lantern frame" };
            lanternFrame.CombineMeshes(combine, true, true);
            return lanternFrame;
        }

        // A lantern on a bracket out of a wall or column at height `y`, `out` the way it faces, with its light on the floor
        static void Sconce(Transform room, Vector3 at, Vector3 outward, float y)
        {
            var lamp = LampModel(room, "light_sconce", at + Vector3.up * (y - 0.3f), 0.55f, outward);
            if (lamp) AgainstWall(lamp, at, outward);
            else
            {
                var yaw = Quaternion.LookRotation(outward).eulerAngles;
                P(room, PrimitiveType.Cube, at + outward * 0.12f + Vector3.up * (y + 0.05f), V(0.05f, 0.05f, 0.26f), Brass, yaw).gameObject.layer = DecorLayer;
                Lantern(room, at + outward * 0.28f + Vector3.up * y, 0.2f);
            }
            shine.Add((at + outward * 0.6f, Vector2.one * 0.6f, 0, LampShine));
        }

        // A big lantern hanging at `y` from the ceiling at `top` on a brass rod, with its light on the floor
        static void Pendant(Transform room, Vector3 at, float y, float top, float size)
        {
            float rodBottom = y + size * 1.15f;
            if (LampModel(room, "light_pendant", at + Vector3.up * (y - size), size * 2.1f, Vector3.forward)) rodBottom = y + size * 1.1f - 0.02f;
            else Lantern(room, at + Vector3.up * y, size);
            Put(room, Cylinder(), at + Vector3.up * ((rodBottom + top) / 2), V(0.04f, (top - rodBottom) / 2, 0.04f), Mats.Lit(Brass), decor: true);
            Put(room, Cylinder(), at + Vector3.up * (top - 0.03f), V(0.3f, 0.03f, 0.3f), Mats.Lit(Brass), decor: true);
            shine.Add((at, Vector2.one * 1.1f, 0, LampShine));
        }

        static void Bollard(Transform room, Vector3 at)
        {
            var lamp = LampModel(room, "light_post", at, 1.15f, Vector3.back);
            if (lamp)
            {
                var solid = lamp.gameObject.AddComponent<CapsuleCollider>();
                solid.radius = 0.16f;
                solid.height = 1.15f;
                solid.center = V(0, 0.575f, 0);
            }
            else
            {
                var post = P(room, PrimitiveType.Cylinder, at + Vector3.up * 0.33f, V(0.13f, 0.33f, 0.13f), Stone, solid: true);
                post.gameObject.layer = DecorLayer;
                Lantern(room, at + Vector3.up * 0.82f, 0.2f);
            }
            shine.Add((at, Vector2.one * 0.55f, 0, LampShine));
            Shade(at, Vector2.one * 0.3f, 0);
        }

        // Beside each tank's window: a lantern on the wall and a round planter under it, where there is room
        static void Alcoves(Transform room)
        {
            var slots = Floor1.Slots;
            int k = 0;
            foreach (var s in slots)
            {
                var inner = TankSpecs.Inner(s.sizeId);
                var rot = Quaternion.Euler(0, s.yaw, 0);
                Vector3 back = rot * Vector3.forward, right = rot * Vector3.right, up = Vector3.up;
                var wall = WallOf(s); // the wall's face (FloorLayout puts the tank this far from it)
                float aside = TankShell.HalfWidth(inner) + 0.45f;
                shine.Add((s.ground - back * (inner.z / 2 + 0.05f), new Vector2(inner.x / 2 + 0.5f, 1.5f), s.yaw, TankShine));
                foreach (int side in new[] { -1, 1 })
                {
                    var lamp = wall - back * 0.2f + right * (side * aside);
                    if (!LanternFits(s, lamp, slots)) continue;
                    var model = LampModel(room, "light_sconce", wall + right * (side * aside) + up * 1.62f, 0.48f, -back);
                    if (model) AgainstWall(model, wall + right * (side * aside), -back);
                    else
                    {
                        P(room, PrimitiveType.Cube, wall - back * 0.1f + right * (side * aside) + up * 1.95f, V(0.05f, 0.05f, 0.2f), Brass, rot.eulerAngles).gameObject.layer = DecorLayer;
                        Lantern(room, lamp + up * 1.9f, 0.22f);
                    }
                    wash.Add((wall - back * 0.03f + right * (side * aside) + up * 2.0f, right * 0.65f, up * 1.1f, WashColor));
                    shine.Add((wall - back * 0.55f + right * (side * aside), new Vector2(0.3f, 0.85f), s.yaw, LampShine)); // a streak, as a reflection
                    RoundPlanter(room, wall - back * 0.5f + right * (side * aside), 0.36f, false, k++);
                }
            }
        }

        static Vector3 WallOf(Floor1.Slot s) => s.ground + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * (TankSpecs.Inner(s.sizeId).z / 2 + 0.35f);

        // A lantern goes beside an alcove only inside the same hall and clear of a neighbouring alcove on the same wall
        static bool LanternFits(Floor1.Slot s, Vector3 lamp, IReadOnlyList<Floor1.Slot> slots)
        {
            var rot = Quaternion.Euler(0, s.yaw, 0);
            if (!Floor1.CellAt(lamp + rot * Vector3.back * 0.6f, out int r, out int c) || "f1_" + Floor1.Zone(r, c) != s.roomId) return false;
            var wall = WallOf(s);
            foreach (var o in slots)
            {
                if (o == s || o.yaw != s.yaw) continue;
                float reach = TankShell.HalfWidth(TankSpecs.Inner(o.sizeId)) + 0.4f; // its wall bulge, and room for the planter
                if (Mathf.Abs(Vector3.Dot(WallOf(o) - wall, rot * Vector3.forward)) < 0.1f && Mathf.Abs(Vector3.Dot(WallOf(o) - lamp, rot * Vector3.right)) < reach)
                    return false;
            }
            return true;
        }

        // Something green in each corner of the halls and the lobby, away from the tanks and doorways: a small tree, a
        // potted plant, or in the coastal and reef halls rocks; then an island in the big halls
        static void Plants(Transform room)
        {
            const float inset = Floor1.Cell / 2 - Floor1.WallThickness / 2 - 0.45f;
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    char ch = Floor1.At(r, c);
                    if (!ClosedHall(ch) && ch != 'L') continue;
                    int ns = Floor1.Walled(r - 1, c, r, c) ? -1 : Floor1.Walled(r + 1, c, r, c) ? 1 : 0;
                    int we = Floor1.Walled(r, c - 1, r, c) ? -1 : Floor1.Walled(r, c + 1, r, c) ? 1 : 0;
                    if (ns == 0 || we == 0) continue;
                    var p = Floor1.Center(r, c) + V(we * inset, 0, -ns * inset);
                    if (NearTankOrDoor(p, r, c, 1.4f)) continue;
                    int seed = r * 7 + c * 13;
                    if ("ABCDKX".IndexOf(ch) >= 0 && seed % 2 == 0) Rocks(room, p, seed);
                    else if (seed % 3 == 1) RoundPlanter(room, p, 0.42f, true, seed);
                    else if (seed % 3 == 2) Plant(room, "plant_topiary_small", p, 0.95f, true, seed, V(0.5f, 1, 0.5f));
                    else Plant(room, "plant_leafy_pot", p, 1.3f, true, seed, V(0.5f, 1, 0.5f));
                }
            Islands(room);
            Lobby(room);
        }

        static bool NearTankOrDoor(Vector3 p, int r, int c, float clear)
        {
            foreach (var s in Floor1.Slots)
                if ((s.ground - p).magnitude < TankShell.HalfWidth(TankSpecs.Inner(s.sizeId)) + clear) return true;
            foreach (var (dr, dc) in Steps)
                if (Floor1.At(r + dr, c + dc) == '+') return true;
            return false;
        }

        // A round planter with a tree and a ring of flowers, and two lantern posts, in the middle of each hall of 20 cells
        // or more, on the cell nearest its centre that is clear of the tanks' fronts
        static void Islands(Transform room)
        {
            foreach (char ch in Floor1.Halls.Keys)
            {
                if (!ClosedHall(ch)) continue;
                var cells = new List<(int r, int c)>();
                var sum = Vector3.zero;
                for (int r = 0; r < Floor1.Rows; r++)
                    for (int c = 0; c < Floor1.Cols; c++)
                        if (Floor1.At(r, c) == ch) { cells.Add((r, c)); sum += Floor1.Center(r, c); }
                if (cells.Count < 20) continue;
                var mid = sum / cells.Count;
                var best = cells.OrderBy(rc => (Floor1.Center(rc.r, rc.c) - mid).sqrMagnitude).First();
                var at = Floor1.Center(best.r, best.c);
                bool clear = true;
                foreach (var s in Floor1.Slots)
                    clear &= (s.ground - at).magnitude > TankSpecs.Inner(s.sizeId).z / 2 + 3.2f;
                if (!clear) continue;
                RoundPlanter(room, at, 0.6f, true, best.r * 7 + best.c * 13);
                foreach (int z in new[] { -1, 1 }) RoundPlanter(room, at + V(0, 0, z * 1.05f), 0.4f, false, best.r + z);
                foreach (int x in new[] { -1, 1 }) Bollard(room, at + V(x * 1.5f, 0, 0));
            }
        }

        // The lobby, either side of the way in: small trees, and flower planters by the doors
        static void Lobby(Transform room)
        {
            foreach (int x in new[] { -1, 1 })
            {
                foreach (float z in new[] { 3.5f, -2.5f })
                    RoundPlanter(room, Floor1.Start + V(x * 5f, 0, z), 0.5f, true, x + (int)z);
                RoundPlanter(room, Floor1.Start + V(x * 3f, 0, -4.2f), 0.4f, false, x);
                foreach (float z in new[] { 1.5f, -3.5f })
                    Pendant(room, Floor1.Start + V(x * 3.6f, 0, z), 4.4f, HighCeiling, 0.45f);
            }
        }

        // The plants are models of the chosen mockup (art/mockups/2026-12-03/plants_1.png: cream marble, brass band,
        // purple flowers). A round planter `radius` wide holds a tree (as tall as the closed halls allow) or flowers.
        static void RoundPlanter(Transform room, Vector3 at, float radius, bool tree, int seed)
        {
            var box = V(radius * 1.7f, 1, radius * 1.7f);
            if (tree) Plant(room, "plant_tree_large", at, Mathf.Min(3.2f, radius * 5.2f), true, seed, box);
            else Plant(room, "plant_flower_round", at, radius * 1.05f, false, seed, box);
        }

        // `size` is the model's height, or else its largest half-extent; `box` the collider and the shadow under it
        static void Plant(Transform room, string id, Vector3 at, float size, bool byHeight, int seed, Vector3 box, float yaw = float.NaN)
        {
            var plant = AquariumWorld.Prop(room, id, at, size, byHeight, float.IsNaN(yaw) ? seed * 37 % 360 : yaw, box);
            if (plant) SetLayer(plant, DecorLayer);
            Shade(at, new Vector2(box.x, box.z) * 0.95f, float.IsNaN(yaw) ? 0 : yaw);
        }

        // Three grey boulders and a tuft of sea grass
        static void Rocks(Transform room, Vector3 at, int seed)
        {
            Shade(at, Vector2.one * 0.8f, 0);
            for (int i = 0; i < 3; i++)
            {
                var d = Quaternion.Euler(0, seed * 53 + i * 120, 0) * Vector3.forward;
                float s = 0.75f - i * 0.17f;
                var rock = Put(room, Blob(), at + d * 0.28f + Vector3.up * (s * 0.3f), V(s * 1.15f, s * 0.8f, s), Mats.Lit(i == 1 ? Rock2 : Rock), V(0, seed * 31 + i * 70, 0), decor: true);
                if (i == 0) rock.gameObject.AddComponent<BoxCollider>();
            }
            for (int i = 0; i < 3; i++)
                Put(room, Cylinder(), at + Quaternion.Euler(0, seed * 17 + i * 120, 0) * Vector3.forward * 0.5f + Vector3.up * 0.25f, V(0.05f, 0.25f, 0.05f), Mats.Lit(Leaf), V(8 * (i - 1), 0, 10), decor: true);
        }

        static void Planterbox(Transform room, Vector3 at) => Plant(room, "plant_box_long", at, 0.62f, false, 0, V(1.2f, 1, 0.6f), 0);

        static void Downlights(Transform room, Vector3 atrium, float clear)
        {
            var m = DownlightMaterial();
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    var p = Floor1.Center(r, c);
                    if ((r + c) % 2 != 0 || " @^v=".IndexOf(Floor1.At(r, c)) >= 0 || (p - atrium).sqrMagnitude < clear * clear) continue;
                    float ceiling = CeilingOver(r, c);
                    var lamp = LampModel(room, "light_downlight", p + Vector3.up * (ceiling - 0.01f), 0.15f, Vector3.forward);
                    if (lamp) lamp.localRotation *= Quaternion.Euler(180, 0, 0); // the model's glass faces up: hang it face down
                    else Put(room, PrimitiveType.Quad, p + Vector3.up * (ceiling - 0.01f), S(0.5f), m, V(-90, 0, 0), decor: true);
                    shine.Add((p, Vector2.one * 0.55f, 0, DownShine));
                }
        }

        // ---- the atrium ----

        // `swimmers` is a parent outside the static-batched room, for the circling fish. The tank runs from its planter to
        // the tall hall's ceiling (HighCeiling): glass, a glowing crown, a stone collar. Round it the ceiling hangs lower in
        // a ring, lit warm along both edges and set with downlights, with spokes from the collar; full-height columns with
        // lamps stand round that (map mockup 2-1's rotunda; the user asked for a huge tank, 2026-12-03)
        public static void Atrium(Transform room, Transform swimmers, Vector3 at, float radius)
        {
            const float baseTop = 0.6f, glassTop = 5.2f, crownTop = 6.0f, top = HighCeiling;
            float k = radius / 3.4f; // the rocks and corals were laid out for a 3.4 m tank
            Vector3 up = Vector3.up;
            Vector3 Dir(float deg) => Quaternion.Euler(0, deg, 0) * Vector3.forward;
            Vector3 Ring(float r, float y) => V(2 * r, y, 2 * r);
            var round = Cylinder(48); // 12 sides would show as flat panels at this size
            shine.Clear(); // the atrium is built first: the pools and shadows of the floor start here
            shade.Clear();
            Shade(at, Vector2.one * (radius + 1.15f), 0);
            // the planter, with bushes and flowers round its top
            Put(room, round, at + up * 0.3f, Ring(radius + 0.8f, 0.3f), Mats.Lit(Planter));
            Put(room, round, at + up * baseTop, Ring(radius + 0.9f, 0.035f), Mats.Lit(Trim));
            Put(room, round, at + up * (baseTop + 0.03f), Ring(radius + 0.7f, 0.02f), Mats.Lit(Soil));
            for (int i = 0; i < 24; i++)
                Put(room, Blob(), at + Dir(i * 15f + 6) * (radius + 0.42f) + up * 0.78f, V(0.62f, 0.44f, 0.5f), Mats.Lit(i % 2 == 0 ? Leaf : Leaf2), V(0, i * 15f, 0), decor: true);
            for (int i = 0; i < 12; i++)
                for (int j = 0; j < 3; j++)
                    Put(room, Blob(), at + Dir(i * 30f + 17 + j * 4) * (radius + 0.45f + 0.08f * j) + up * (0.98f + 0.04f * j), S(0.17f), Mats.Lit(j == 1 ? Bloom2 : Bloom), decor: true);
            // the water: the inside of the far wall glows (front faces culled); sand, rocks, corals and fish in front of it
            var water = NewMaterial("Lit", H("#3C86E0"));
            water.SetFloat("_Cull", (float)CullMode.Front);
            water.EnableKeyword("_EMISSION");
            water.SetTexture("_EmissionMap", Gradient(H("#1B4FB8"), H("#2E8EE0"), H("#7ED2F4")));
            water.SetColor("_EmissionColor", Color.white * 1.0f); // brighter, the 5 m tank's upper half blew out to white
            Put(room, Cylinder(48, false), at + up * ((baseTop + glassTop) / 2), Ring(radius - 0.05f, (glassTop - baseTop) / 2), water);
            // the surface seen from below: its own light blue (as the tube's lid, lit from above, it read as a white disc)
            Put(room, Annulus(0, radius - 0.05f, 0.01f, 48), at + up * (glassTop - 0.05f), Vector3.one, Mats.Lit(H("#5DB8EC"), 0.85f));
            Put(room, round, at + up * (baseTop + 0.05f), Ring(radius - 0.08f, 0.05f), Mats.Lit(H("#E8D6A8")));
            var rocks = new[]
            {
                (V(0, 0.4f, 0.3f), V(1.7f, 1.1f, 1.4f)), (V(-0.9f, 0.25f, -0.2f), V(1.0f, 0.65f, 0.9f)), (V(0.9f, 0.3f, -0.4f), V(1.1f, 0.75f, 0.8f)),
                (V(0.2f, 1.0f, 0.4f), V(1.1f, 0.8f, 0.9f)), (V(-0.35f, 1.45f, 0.6f), V(0.75f, 0.6f, 0.7f)), (V(1.7f, 0.3f, 0.9f), V(0.9f, 0.6f, 0.8f)),
                (V(-1.7f, 0.3f, 0.7f), V(0.8f, 0.55f, 0.7f)),
            };
            // the rocks, corals and weeds are the tank items' models, grown to the big tank (code shapes if one is missing)
            string[] stones = { "stone_limestone", "stone_basalt", "stone_limestone", "stone_limestone", "stone_basalt", "stone_limestone", "stone_basalt" };
            for (int i = 0; i < rocks.Length; i++)
            {
                var (p, sz) = rocks[i];
                if (!TankModel(room, stones[i], at + up * baseTop + V(p.x, 0, p.z) * k, (sz.y + p.y) * 1.1f * k, i * 53))
                    Put(room, Blob(), at + up * baseTop + p * k, sz * k, Mats.Lit(H("#7C84A4")), decor: true); // decor: out of the blue light's reach
            }
            var corals = new[] { H("#F39BC2"), H("#B48BEA"), H("#F6D36A"), H("#F4A06A"), H("#6FD0C0"), H("#F39BC2"), H("#B48BEA") };
            // ten, 1500 triangles each: fourteen put the atrium view over the phone budget (128k of 125k triangles)
            string[] growing = { "coral_branch", "coral_table", "weed_kelp", "coral_brain", "coral_soft", "coral_fan", "weed_sargassum", "coral_mushroom", "weed_wakame", "coral_fan" };
            for (int i = 0; i < growing.Length; i++)
            {
                var c = corals[i % corals.Length];
                float ring = radius * (i % 3 == 0 ? 0.78f : i % 3 == 1 ? 0.62f : 0.45f);
                var p = at + Dir(i * 360f / growing.Length + 20) * ring + up * (baseTop + 0.25f);
                float tall = (growing[i].StartsWith("weed") ? 1.5f : 0.75f) * (i % 3 == 0 ? 1.25f : 1f) * k;
                if (TankModel(room, growing[i], p - up * 0.25f, tall, i * 71)) continue;
                Put(room, Blob(), p, V(0.5f, 0.6f, 0.5f) * (i % 3 == 0 ? 1.3f : 1.0f) * k, Mats.Lit(c), decor: true);
                Put(room, Cylinder(), p + up * 0.4f * k + Dir(i * 70f) * 0.1f, V(0.08f, 0.32f, 0.08f) * k, Mats.Lit(c), Tilt(Dir(i * 70f), 20), decor: true);
            }
            var school = new GameObject("Atrium fish").transform;
            school.SetParent(swimmers, false);
            school.localPosition = at;
            school.gameObject.AddComponent<Swirl>();
            // a reef school, and a manta and a turtle gliding round higher up (900-2000 triangles each)
            string[] kinds = { "fish_clownfish", "fish_bluetang", "fish_butterfly", "fish_angelfish", "fish_lionfish", "fish_puffer", "fish_clownfish", "fish_bluetang", "fish_mandarin", "fish_butterfly", "fish_clownfish", "fish_angelfish", "fish_manta", "other_turtle" };
            for (int i = 0; i < kinds.Length; i++)
            {
                var fish = ModelLibrary.Get(kinds[i]) ?? ModelLibrary.Get("fish_clownfish");
                if (!fish) break;
                bool big = i >= 12;
                float a = i * 360f / 12 + (big ? 90 * i : 0), r = big ? radius * 0.6f : radius * (i % 3 == 0 ? 0.82f : i % 3 == 1 ? 0.7f : 0.52f);
                var holder = new GameObject("fish").transform;
                holder.SetParent(school, false);
                holder.localPosition = Dir(a) * r + up * (big ? glassTop - 1.3f - (i - 12) * 0.8f : 1.3f + (glassTop - 2.1f) * (i % 5) / 4f);
                holder.localRotation = Quaternion.Euler(0, a + 90, 0); // along the circle Swirl turns them on
                ModelLibrary.Attach(fish, holder, big ? 0.55f : 0.2f, false, false, "swim");
                SetLayer(holder, DecorLayer);
            }
            // glass (bright at the edges, TankGlass), the stone rims and a glowing band under the top
            Put(room, round, at + up * ((baseTop + glassTop) / 2), Ring(radius, (glassTop - baseTop) / 2), Mats.TankGlass(Palette.A(H("#CFEFFF"), 0.08f)));
            Put(room, round, at + up * (baseTop + 0.04f), Ring(radius + 0.06f, 0.06f), Mats.Lit(Stone));
            Put(room, round, at + up * (glassTop + 0.12f), Ring(radius + 0.18f, 0.12f), Mats.Lit(Stone));
            // open: as a capped cylinder it was a whole disc at glow 2.2 over the tank, the white blot seen from below
            Put(room, Cylinder(48, false), at + up * (glassTop - 0.03f), Ring(radius + 0.1f, 0.035f), Mats.Lit(H("#B9C6FF"), 2.2f));
            // the crown: lit panels between brass mullions, a stone rim, then a collar up to the ceiling
            float c0 = glassTop + 0.24f, ch = (crownTop - c0) / 2;
            Put(room, round, at + up * (c0 + ch), Ring(radius + 0.2f, ch), Mats.Lit(H("#C9D2FF"), 0.55f)); // 0.9 burned to flat white
            for (int i = 0; i < 16; i++)
                P(room, PrimitiveType.Cube, at + Dir(i * 22.5f) * (radius + 0.24f) + up * (c0 + ch), V(0.08f, ch * 2, 0.08f), Brass, V(0, i * 22.5f, 0));
            Put(room, round, at + up * (crownTop + 0.06f), Ring(radius + 0.32f, 0.08f), Mats.Lit(Stone));
            Put(room, round, at + up * ((crownTop + top) / 2), Ring(radius + 0.24f, (top - crownTop) / 2), Mats.Lit(StoneTrim));
            WaterLook.Shafts(room, at + up * baseTop, radius * 0.85f, glassTop - baseTop);
            var bubbles = new GameObject("Atrium bubbles").transform;
            bubbles.SetParent(swimmers, false);
            bubbles.localPosition = at + up * baseTop;
            WaterLook.Bubbles(bubbles, radius * 1.2f, glassTop - baseTop, radius * 0.8f);
            // its blue light on the planter, the benches and whoever stands by it (the only point light: SceneLook)
            // low and short, and not on decor (lamps, bushes, the tank's rocks): each object it reaches splits the static batches
            SceneLook.Point(swimmers, at + up * 1.9f, H("#5FB0FF"), radius + 2f, 2.0f).cullingMask = ~(1 << DecorLayer);
            // the lowered ring of ceiling, its warm cove lines, downlights and the spokes from the collar
            float ri = radius + 2.0f, ro = radius + 3.8f, drop = 0.8f, under = top - drop;
            Put(room, Annulus(ri, ro, drop, 48), at + up * under, Vector3.one, Mats.Lit(Ceiling, 0.5f)); // as the ceiling: lit from below
            foreach (float r in new[] { ri - 0.03f, ro + 0.03f })
                Put(room, round, at + up * (under + 0.12f), Ring(r, 0.05f), Mats.Lit(Lamp, 1.8f));
            foreach (float r in new[] { ri, ro })
                Put(room, round, at + up * (under + 0.02f), Ring(r + (r == ri ? -0.04f : 0.04f), 0.03f), Mats.Lit(Trim));
            for (int i = 0; i < 20; i++)
            {
                var p = at + Dir(i * 18f + 9) * ((ri + ro) / 2);
                Put(room, PrimitiveType.Quad, p + up * (under - 0.01f), S(0.42f), DownlightMaterial(), V(-90, 0, 0), decor: true);
                shine.Add((p, Vector2.one * 0.6f, 0, DownShine));
            }
            for (int i = 0; i < 12; i++)
            {
                float r0 = radius + 0.24f, len = ri - r0;
                P(room, PrimitiveType.Cube, at + Dir(i * 30f) * (r0 + len / 2) + up * (top - 0.22f), V(0.26f, 0.44f, len), StoneTrim, V(0, i * 30f, 0));
            }
            // full-height columns, each with a lamp toward the tank and one away from it
            for (int i = 0; i < 8; i++)
            {
                float a = 22.5f + 45 * i;
                var col = at + Dir(a) * (radius + 4.4f);
                Column(room, col, 0.32f, top);
                foreach (int side in new[] { -1, 1 })
                    Sconce(room, col + Dir(a) * (side * 0.33f), Dir(a) * side, 2.4f);
            }
            foreach (float a in new[] { 140f, 220f, 40f, 320f }) Banner(room, at + Dir(a) * (radius + 2.9f), a, 4.7f, under);
            foreach (int x in new[] { -1, 1 }) Kiosk(room, at + V(x * 4.6f, 0, -(radius + 2.6f)));
            // pendant lamps over the plaza's corners
            foreach (int x in new[] { -1, 1 })
                foreach (float z in new[] { -6.4f, 6.4f })
                    Pendant(room, at + V(x * 9.8f, 0, z), 4.6f, top, 0.42f);
        }

        static Material bannerMat, screenMat, downlight;

        // Over the bloom threshold: a recessed lamp reads as a light, not as a pale disc
        static Material DownlightMaterial()
        {
            if (downlight) return downlight;
            var c = H("#FFF3D8") * 2.4f;
            downlight = NewMaterial("Particle", new Color(c.r, c.g, c.b, 1));
            downlight.mainTexture = SoftDot();
            return downlight;
        }

        // A banner `y` up (its rod), hung on cords from the ceiling at `hang`
        static void Banner(Transform room, Vector3 at, float facing, float y, float hang)
        {
            if (!bannerMat)
            {
                bannerMat = NewMaterial("Lit", Color.white);
                bannerMat.mainTexture = Icon(64, 96, 0.6f, H("#5866D6"), H("#8C96EC"));
            }
            var rot = Quaternion.Euler(0, facing, 0);
            var model = AquariumWorld.Prop(room, "sign_banner", at + Vector3.up * (y - 1.3f), 1.38f, true, facing + 180);
            if (model) SetLayer(model, DecorLayer);
            else
            {
                Put(room, BannerMesh(), at + Vector3.up * (y - 0.04f), Vector3.one, bannerMat, rot.eulerAngles, decor: true);
                Put(room, Cylinder(), at + Vector3.up * y, V(0.05f, 0.5f, 0.05f), Mats.Lit(Brass), (rot * Quaternion.Euler(0, 0, 90)).eulerAngles, decor: true);
            }
            foreach (int s in new[] { -1, 1 })
                Put(room, Cylinder(), at + rot * Vector3.right * (s * 0.38f) + Vector3.up * ((y + hang) / 2), V(0.02f, (hang - y) / 2, 0.02f), Mats.Lit(Brass), decor: true);
        }

        // Facing south, toward the lobby
        static void Kiosk(Transform room, Vector3 at)
        {
            var model = AquariumWorld.Prop(room, "sign_kiosk", at, 1.2f, true, 180, V(0.7f, 1.2f, 0.5f));
            if (model)
            {
                SetLayer(model, DecorLayer);
                Shade(at, new Vector2(0.5f, 0.4f), 0);
                return;
            }
            if (!screenMat)
            {
                screenMat = NewMaterial("Lit", Color.white);
                screenMat.mainTexture = Icon(64, 40, 0.5f, H("#3F8FE0"), H("#2D6CB8"));
                screenMat.EnableKeyword("_EMISSION");
                screenMat.SetTexture("_EmissionMap", screenMat.mainTexture);
                screenMat.SetColor("_EmissionColor", Color.white * 0.7f);
            }
            P(room, PrimitiveType.Cube, at + Vector3.up * 0.45f, V(0.6f, 0.9f, 0.42f), Wood, solid: true).gameObject.layer = DecorLayer;
            Shade(at, new Vector2(0.5f, 0.4f), 0);
            P(room, PrimitiveType.Cube, at + Vector3.up * 0.92f, V(0.66f, 0.05f, 0.48f), StoneTrim).gameObject.layer = DecorLayer;
            var tilt = V(28, 0, 0); // leans back, its face turned up toward a standing child
            var frame = at + V(0, 1.2f, -0.02f);
            P(room, PrimitiveType.Cube, frame, V(0.62f, 0.42f, 0.06f), H("#3E4458"), tilt).gameObject.layer = DecorLayer;
            Put(room, PrimitiveType.Quad, frame + Quaternion.Euler(tilt) * Vector3.back * 0.032f, V(0.54f, 0.34f, 1), screenMat, tilt, decor: true);
        }

        // ---- meshes, textures, materials ----

        static Material NewMaterial(string baseName, Color c)
        {
            var src = Resources.Load<Material>("Materials/" + baseName);
            var m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = c;
            return m;
        }

        static Transform Put(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default, bool decor = false)
        {
            var t = P(parent, type, pos, scale, Color.white, euler);
            t.GetComponent<Renderer>().sharedMaterial = m;
            if (decor) t.gameObject.layer = DecorLayer;
            return t;
        }

        static Transform Put(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default, bool decor = false)
        {
            var go = new GameObject(mesh.name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localEulerAngles = euler;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (decor) go.layer = DecorLayer;
            return t;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        // Faces built one triangle at a time, each turned to face `outward` (flat-shaded)
        sealed class MeshBuild
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<int> t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) (b, c) = (c, b);
                foreach (var p in new[] { a, b, c }) { t.Add(v.Count); v.Add(p); }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Tri(a, b, c, outward);
                Tri(a, c, d, outward);
            }

            public void Box(Vector3 center, Vector3 size)
            {
                var e = size / 2;
                Vector3 C(float x, float y, float z) => center + V(x * e.x, y * e.y, z * e.z);
                foreach (int s in new[] { -1, 1 })
                {
                    Quad(C(s, -1, -1), C(s, 1, -1), C(s, 1, 1), C(s, -1, 1), V(s, 0, 0));
                    Quad(C(-1, s, -1), C(1, s, -1), C(1, s, 1), C(-1, s, 1), V(0, s, 0));
                    Quad(C(-1, -1, s), C(1, -1, s), C(1, 1, s), C(-1, 1, s), V(0, 0, s));
                }
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        static readonly Dictionary<(float, float, float, float), Mesh> panels = new Dictionary<(float, float, float, float), Mesh>();

        // The wall over an opening `width` wide: its underside is half an ellipse rising `rise` above the springing line
        // (y=0), its top flat at `height`; `depth` through the wall along z
        static Mesh ArchPanel(float width, float rise, float height, float depth)
        {
            var key = (width, rise, height, depth);
            if (panels.TryGetValue(key, out var mesh) && mesh) return mesh;
            const int n = 12;
            float hw = width / 2;
            Vector3 f = V(0, 0, -depth / 2), k = V(0, 0, depth / 2);
            var b = new MeshBuild();
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n, am = (a0 + a1) / 2;
                Vector3 p0 = V(Mathf.Cos(a0) * hw, Mathf.Sin(a0) * rise, 0), p1 = V(Mathf.Cos(a1) * hw, Mathf.Sin(a1) * rise, 0);
                Vector3 t0 = V(p0.x, height, 0), t1 = V(p1.x, height, 0);
                b.Quad(p0 + f, p1 + f, t1 + f, t0 + f, Vector3.back);
                b.Quad(p0 + k, p1 + k, t1 + k, t0 + k, Vector3.forward);
                b.Quad(p0 + f, p1 + f, p1 + k, p0 + k, -V(Mathf.Cos(am) / hw, Mathf.Sin(am) / rise, 0)); // the underside
            }
            b.Quad(V(hw, height, 0) + f, V(-hw, height, 0) + f, V(-hw, height, 0) + k, V(hw, height, 0) + k, Vector3.up);
            foreach (int s in new[] { -1, 1 })
                b.Quad(V(s * hw, 0, 0) + f, V(s * hw, height, 0) + f, V(s * hw, height, 0) + k, V(s * hw, 0, 0) + k, V(s, 0, 0));
            return panels[key] = b.Done("Arch panel");
        }

        static readonly Dictionary<(float, float, float, float, bool), Mesh> bands = new Dictionary<(float, float, float, float, bool), Mesh>();

        // A band `thick` wide outside half (or all) of an ellipse with half-axes ax, ay, `depth` deep along z
        static Mesh Band(float ax, float ay, float thick, float depth, bool full)
        {
            var key = (ax, ay, thick, depth, full);
            if (bands.TryGetValue(key, out var mesh) && mesh) return mesh;
            int n = full ? 36 : 12;
            float span = full ? 2 * Mathf.PI : Mathf.PI;
            Vector3 f = V(0, 0, -depth / 2), k = V(0, 0, depth / 2);
            Vector3 In(float a) => V(Mathf.Cos(a) * ax, Mathf.Sin(a) * ay, 0);
            Vector3 Out(float a) => V(Mathf.Cos(a) * (ax + thick), Mathf.Sin(a) * (ay + thick), 0);
            var b = new MeshBuild();
            for (int i = 0; i < n; i++)
            {
                float a0 = span * i / n, a1 = span * (i + 1) / n, am = (a0 + a1) / 2;
                var radial = V(Mathf.Cos(am), Mathf.Sin(am), 0);
                b.Quad(In(a0) + f, Out(a0) + f, Out(a1) + f, In(a1) + f, Vector3.back);
                b.Quad(In(a0) + k, Out(a0) + k, Out(a1) + k, In(a1) + k, Vector3.forward);
                b.Quad(Out(a0) + f, Out(a1) + f, Out(a1) + k, Out(a0) + k, radial);
                b.Quad(In(a0) + f, In(a1) + f, In(a1) + k, In(a0) + k, -radial);
            }
            if (!full)
                foreach (float a in new[] { 0f, Mathf.PI })
                    b.Quad(In(a) + f, Out(a) + f, Out(a) + k, In(a) + k, Vector3.down);
            return bands[key] = b.Done("Arch band");
        }

        static Mesh blob, banner;
        static readonly Dictionary<int, Mesh> cylinders = new Dictionary<int, Mesh>();
        static readonly Dictionary<(float, float, float, int), Mesh> annuli = new Dictionary<(float, float, float, int), Mesh>();

        // A flat ring from radius ri to ro, `h` thick from y=0 up, seen from below and from both sides (not from above)
        static Mesh Annulus(float ri, float ro, float h, int n)
        {
            var key = (ri, ro, h, n);
            if (annuli.TryGetValue(key, out var mesh) && mesh) return mesh;
            var b = new MeshBuild();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * 2 * Mathf.PI / n, a1 = (i + 1) * 2 * Mathf.PI / n, am = (a0 + a1) / 2;
                Vector3 d0 = V(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = V(Mathf.Cos(a1), 0, Mathf.Sin(a1)), dm = V(Mathf.Cos(am), 0, Mathf.Sin(am)), y = V(0, h, 0);
                b.Quad(d0 * ri, d1 * ri, d1 * ro, d0 * ro, Vector3.down);
                b.Quad(d0 * ri, d1 * ri, d1 * ri + y, d0 * ri + y, -dm);
                b.Quad(d0 * ro, d1 * ro, d1 * ro + y, d0 * ro + y, dm);
            }
            return annuli[key] = b.Done("Ring of ceiling");
        }

        // n sides (12 by default), the size of Unity's cylinder (1 wide, 2 tall, centred) with half its triangles; v runs up the side
        static Mesh Cylinder(int n = 12, bool caps = true)
        {
            int key = caps ? n : -n;
            if (cylinders.TryGetValue(key, out var cylinder) && cylinder) return cylinder;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                var d = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.down); v.Add(d * 0.5f + Vector3.up);
                nr.Add(d); nr.Add(d);
                uv.Add(new Vector2((float)i / n, 0)); uv.Add(new Vector2((float)i / n, 1));
            }
            for (int i = 0; i < n; i++)
            {
                int a = 2 * i;
                t.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 });
            }
            foreach (float y in caps ? new[] { -1f, 1f } : new float[0])
            {
                int c = v.Count;
                for (int i = -1; i < n; i++)
                {
                    float a = i * 2 * Mathf.PI / n;
                    v.Add(i < 0 ? V(0, y, 0) : V(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f));
                    nr.Add(V(0, y, 0));
                    uv.Add(new Vector2(0.5f, y > 0 ? 1 : 0));
                }
                for (int i = 0; i < n; i++)
                {
                    int p = c + 1 + i, q = c + 1 + (i + 1) % n;
                    t.AddRange(y > 0 ? new[] { c, q, p } : new[] { c, p, q });
                }
            }
            cylinder = cylinders[key] = new Mesh { name = "Cylinder" };
            cylinder.SetVertices(v);
            cylinder.SetNormals(nr);
            cylinder.SetUVs(0, uv);
            cylinder.SetTriangles(t, 0);
            cylinder.RecalculateBounds();
            return cylinder;
        }

        // A soft low-poly ball, 1 wide (an octahedron split twice: 128 triangles)
        internal static Mesh Blob()
        {
            if (blob) return blob;
            var tris = new List<(Vector3, Vector3, Vector3)>();
            foreach (var x in new[] { Vector3.right, Vector3.left })
                foreach (var y in new[] { Vector3.up, Vector3.down })
                    foreach (var z in new[] { Vector3.forward, Vector3.back })
                        tris.Add((x, y, z));
            for (int level = 0; level < 2; level++)
            {
                var next = new List<(Vector3, Vector3, Vector3)>();
                foreach (var (a, b, c) in tris)
                {
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    next.Add((a, ab, ca)); next.Add((b, bc, ab)); next.Add((c, ca, bc)); next.Add((ab, bc, ca));
                }
                tris = next;
            }
            var v = new List<Vector3>();
            var t = new List<int>();
            foreach (var (a, b0, c0) in tris)
            {
                var (b, c) = Vector3.Dot(Vector3.Cross(b0 - a, c0 - a), a + b0 + c0) < 0 ? (c0, b0) : (b0, c0);
                foreach (var p in new[] { a, b, c }) { t.Add(v.Count); v.Add(p); }
            }
            blob = new Mesh { name = "Blob" };
            blob.SetVertices(v.ConvertAll(p => p * 0.5f));
            blob.SetNormals(v);
            blob.SetTriangles(t, 0);
            blob.RecalculateBounds();
            return blob;
        }

        // 0.85 x 1.4 m, hanging down from its origin, with a notched tail; both sides
        static Mesh BannerMesh()
        {
            if (banner) return banner;
            const float w = 0.425f, h = 1.4f, notch = 0.22f;
            var corners = new[] { V(-w, 0, 0), V(w, 0, 0), V(w, -h, 0), V(0, -h + notch, 0), V(-w, -h, 0) };
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            foreach (var side in new[] { Vector3.back, Vector3.forward })
                foreach (var (i, j) in new[] { (1, 2), (2, 3), (3, 4) }) // a fan from the top-left corner
                {
                    Vector3 a = corners[0], b = corners[i], c = corners[j];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), side) < 0) (b, c) = (c, b);
                    foreach (var p in new[] { a, b, c })
                    {
                        t.Add(v.Count);
                        v.Add(p + side * 0.004f);
                        uv.Add(new Vector2(p.x / (2 * w) + 0.5f, 1 + p.y / h));
                    }
                }
            banner = new Mesh { name = "Banner" };
            banner.SetVertices(v);
            banner.SetUVs(0, uv);
            banner.SetTriangles(t, 0);
            banner.RecalculateNormals();
            banner.RecalculateBounds();
            return banner;
        }

        static Texture2D marble;

        static Texture2D Marble()
        {
            if (marble) return marble;
            const int n = 256, tile = n / 2;
            marble = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Marble checker", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool lav = (x / tile + y / tile) % 2 == 0;
                    int ex = x % tile, ey = y % tile;
                    Color c = Grout; // the texture's edges are grout lines, so the veins need not tile
                    if (ex > 0 && ey > 0 && ex < tile - 1 && ey < tile - 1)
                    {
                        float vein = Mathf.Sin(x * 0.045f + y * 0.03f + 2.2f * Mathf.Sin(y * 0.031f + x * 0.012f + (lav ? 0 : 1.7f)));
                        c = (lav ? Lavender : Pale) * (1 + vein * (lav ? 0.035f : 0.025f));
                    }
                    c.a = 1;
                    px[y * n + x] = c;
                }
            marble.SetPixels(px);
            marble.Apply(true, true);
            return marble;
        }

        static Texture2D SoftDot()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Soft dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1).magnitude;
                    float a = r < 0.4f ? 1 : Mathf.Clamp01(1 - (r - 0.4f) / 0.6f) * 0.45f; // a bright disc in a faint halo
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        static Texture2D Gradient(Color bottom, Color mid, Color top)
        {
            const int n = 64;
            var t = new Texture2D(2, n, TextureFormat.RGBA32, false) { name = "Water glow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[2 * n];
            for (int y = 0; y < n; y++)
            {
                float v = (float)y / (n - 1);
                px[2 * y] = px[2 * y + 1] = v < 0.5f ? Color.Lerp(bottom, mid, v * 2) : Color.Lerp(mid, top, v * 2 - 1);
            }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // A white fish facing right on a coloured card with a border; the fish sits at height `fy` (0..1)
        static Texture2D Icon(int w, int h, float fy, Color bg, Color edge)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Fish icon", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - 0.5f * w) / w, dy = (y + 0.5f - fy * h) / w; // in widths
                    bool body = (dx / 0.26f) * (dx / 0.26f) + (dy / 0.15f) * (dy / 0.15f) < 1;
                    bool tail = dx < -0.2f && dx > -0.42f && Mathf.Abs(dy) < (-0.2f - dx) * 0.85f;
                    bool eye = (dx - 0.12f) * (dx - 0.12f) + (dy - 0.03f) * (dy - 0.03f) < 0.035f * 0.035f;
                    bool border = x < 3 || y < 3 || x >= w - 3 || y >= h - 3;
                    px[y * w + x] = border ? edge : (body || tail) && !eye ? Color.white : bg;
                }
            t.SetPixels(px);
            t.Apply(true, true);
            return t;
        }
    }

    // Turns the atrium's fish round the cylinder
    sealed class Swirl : MonoBehaviour
    {
        void Update() => transform.Rotate(0, 14f * Time.deltaTime, 0);
    }
}
