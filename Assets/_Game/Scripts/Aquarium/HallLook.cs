using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Floor 1 as the terrace the user picked (art/mockups/2026-12-04/overview_2.png), seen whole from the map camera:
    // - a round marble terrace (the lavender and cream checker of map2_1) on a stone drum, a balustrade with lantern posts,
    //   and the painted garden of background 1 below (GardenCards)
    // - the main tank in the middle: a drum of glowing water on a planter, open at the top, fish circling in it
    // - the way in on the south (near) side: an arch with banners and lantern columns over stairs down to the garden;
    //   on the north a curved wall with glass doors, columns, wall lamps and end piers
    // - benches by the main tank; trees, potted plants and lanterns between the ten freestanding tanks (TankShell)
    // Lamps glow by emission only (one real-time point light, the main tank's: SceneLook). Small decor sits on DecorLayer.
    public static class HallLook
    {
        public const int DecorLayer = 6;
        public const float DecorDistance = 22f; // 26: the long corridor drew ~15 more lanterns and bushes too small to see

        static Color H(string hex) => Palette.Hex(hex);
        public static readonly Color Wall = H("#ECE2D7");
        internal static readonly Color Lavender = H("#C9C1E3"), Pale = H("#F1EDF5"), Grout = H("#F8F6FB"),
            Trim = H("#F6F0E8"), Skirting = H("#B8B1C9"), Stone = H("#9BA1BB"), StoneTrim = H("#D8D2E2"),
            Brass = H("#A9834F"), Lamp = H("#FFC072"),
            Planter = H("#E6DDD2"), Wood = H("#B98C63"),
            Bark = H("#8A6446"), Soil = H("#6B5A48");

        // Smoothness (and metal) per palette colour: matte walls, satin trim and planters, polished stone columns, brass
        public static void Finishes()
        {
            foreach (var c in new[] { Wall, Soil, Bark }) Mats.Finish(c, 0.08f);
            foreach (var c in new[] { Trim, Planter, Skirting }) Mats.Finish(c, 0.28f);
            foreach (var c in new[] { Wood, StoneTrim }) Mats.Finish(c, 0.4f);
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
                [Mats.Lit(Wall)] = ("hall_wall", 2f), [Mats.Lit(Stone)] = ("hall_column", 1f), [Mats.Lit(Lawn)] = (Ground, GroundSize),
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
                if (map.id == Ground) // one painting, not a repeating map: centred on the terrace, white so it shows as painted
                {
                    m.mainTextureOffset = GroundCentre;
                    m.color = new Color(0.8f, 0.92f, 0.88f); // the painting's lime lawn toward the garden's cooler green (visual polish)
                    continue;
                }
                m.color /= mean;
            }
        }


        // Baked: the terrace is being built into the golden scene (Editor/GoldenSceneBuilder.cs) or that scene is in use.
        // Its lamps and tanks then light the floor with baked lights instead of the drawn pools and contact shadows, and
        // the atrium's fish, bubbles and light are left to AtriumLife at run time.
        public static bool Baked;
        public static readonly List<(Vector3 at, Color color, float range, float intensity)> BakedLights = new List<(Vector3, Color, float, float)>();
        static readonly Color LampLight = H("#FFC98A"), TankLight = H("#7CC4F4"), AtriumLight = H("#5FB0FF");

        // light pools for the polished floor, gathered while the lamps and tanks are placed, and contact shadows (drawn first)
        static readonly List<(Vector3 at, Vector2 half, float yaw, Color c)> shine = new List<(Vector3, Vector2, float, Color)>();
        static readonly List<(Vector3 at, Vector2 half, float yaw, Color c)> shade = new List<(Vector3, Vector2, float, Color)>();
        static readonly Color ShadeColor = Palette.A(H("#3A3050"), 0.38f);
        // warm light the lamps spread on the wall round them
        static readonly List<(Vector3 at, Vector3 right, Vector3 up, Color c)> wash = new List<(Vector3, Vector3, Vector3, Color)>();
        static readonly Color WashColor = Palette.A(H("#FFC98A"), 0.42f);
        public static void Shade(Vector3 at, Vector2 half, float yaw) => shade.Add((at, half, yaw, ShadeColor));
        static readonly Color LampShine = Palette.A(H("#FFC98A"), 0.5f), TankShine = Palette.A(H("#7CC4F4"), 0.45f);

        public static void Column(Transform room, Vector3 at, float radius, float h)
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
                if (r.sharedMaterial.IsKeywordEnabled("_EMISSION")) continue; // its glow set on import (Emissive Light profile)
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

        // A cream post with a lantern on it, as along the railing (visual polish 2026-12-05: the image-to-3D lamp post here
        // was thin and dark beside the picked map's lanterns)
        static void Bollard(Transform room, Vector3 at)
        {
            var face = Quaternion.LookRotation(at).eulerAngles;
            P(room, PrimitiveType.Cube, at + Vector3.up * 0.4f, V(0.28f, 0.8f, 0.28f), Trim, face, solid: true).gameObject.layer = DecorLayer;
            P(room, PrimitiveType.Cube, at + Vector3.up * 0.83f, V(0.36f, 0.06f, 0.36f), StoneTrim, face).gameObject.layer = DecorLayer;
            if (!LampModel(room, "light_lantern", at + Vector3.up * 0.86f, 0.45f, Vector3.back)) Lantern(room, at + Vector3.up * 1.08f, 0.2f);
            shine.Add((at, Vector2.one * 0.55f, 0, LampShine));
            Shade(at, Vector2.one * 0.3f, 0);
        }

        // The plants are models of the chosen mockup (art/mockups/2026-12-03/plants_1.png: cream marble, brass band,
        // purple flowers). A round planter `radius` wide holds a tree (as tall as the closed halls allow) or flowers.
        static void RoundPlanter(Transform room, Vector3 at, float radius, bool tree, int seed)
        {
            var box = V(radius * 1.7f, 1, radius * 1.7f);
            if (tree) Plant(room, "plant_tree_large", at, Mathf.Min(3.2f, radius * 5.2f), true, seed, box);
            else
            {
                // the pot in the cream of its concept (tools/recolor_pot.py): the model's darker tan read as brown wicker
                var pot = Plant(room, "plant_flower_round", at, radius * 1.05f, false, seed, box);
                if (pot) foreach (var r in pot.GetComponentsInChildren<Renderer>())
                {
                    if (!creamPot) creamPot = new Material(r.sharedMaterial) { mainTexture = Resources.Load<Texture2D>("Models/plant_flower_round_cream") };
                    r.sharedMaterial = creamPot;
                }
            }
        }
        static Material creamPot;

        // `size` is the model's height, or else its largest half-extent; `box` the collider and the shadow under it
        static Transform Plant(Transform room, string id, Vector3 at, float size, bool byHeight, int seed, Vector3 box, float yaw = float.NaN)
        {
            var plant = AquariumWorld.Prop(room, id, at, size, byHeight, float.IsNaN(yaw) ? seed * 37 % 360 : yaw, box);
            if (plant) SetLayer(plant, DecorLayer);
            Shade(at, new Vector2(box.x, box.z) * 0.95f, float.IsNaN(yaw) ? 0 : yaw);
            return plant;
        }

        static void Planterbox(Transform room, Vector3 at) => Plant(room, "plant_box_long", at, 0.62f, false, 0, V(1.2f, 1, 0.6f), 0);

        // ---- the terrace ----

        public const float Garden = -1.2f; // the ground round the terrace
        static readonly Color Lawn = H("#6E8F4C"); // the mossy green of the picked garden (background_1.png)
        static Vector3 Dir(float bearing) => Quaternion.Euler(0, bearing, 0) * Vector3.forward; // 0 north, 90 east

        // Laid out as in the picture, mirrored left and right (bearings: 0 north, 90 east; the camera is to the south)
        public static void Terrace(Transform room, Transform swimmers)
        {
            float R = Floor1.Radius, edge = R + 0.5f;
            Atrium(room, swimmers, Vector3.zero, Floor1.MainTankRadius); // first: it starts the floor's light pools and shadows
            // a marble floor on a stone drum, a coping round its edge
            Put(room, Disc(edge, 72), Vector3.zero, Vector3.one, Floor(2, 2));
            Put(room, Cylinder(72, false), V(0, Garden / 2, 0), V(2 * edge, -Garden / 2, 2 * edge), Mats.Lit(Wall));
            Put(room, Cylinder(72, false), V(0, -0.05f, 0), V(2 * edge + 0.12f, 0.07f, 2 * edge + 0.12f), Mats.Lit(Trim));
            Balustrade(room, R + 0.2f);
            BackWall(room, R + 0.4f);
            Entrance(room, edge);
            GardenRing(room, edge);
            foreach (int s in new[] { -1, 1 })
            {
                // a bench by the back facing the main tank, one at the side facing out to the curved tank
                Bench(room, Dir(s * 48) * 6.9f, s * 48 + 180);
                Bench(room, Dir(s * 88) * 5.5f, s * 140);
                // two lanterns on the front of the main tank's planter
                var rim = Dir(s * 110) * (Floor1.MainTankRadius + 1.05f);
                if (LampModel(room, "light_lantern", rim + Vector3.up * 0.6f, 0.55f, rim)) shine.Add((rim * 1.2f, Vector2.one * 0.6f, 0, LampShine));
                // trees in cream pots by the railing, at the back wall's end and beside the curved tank
                RoundPlanter(room, Dir(s * 64) * 10.4f, 0.5f, true, s * 64);
                RoundPlanter(room, Dir(s * 94) * 10.2f, 0.5f, true, s * 94);
                // hydrangeas: at the railing behind the side box, by the side bench, at the front railing
                RoundPlanter(room, Dir(s * 68) * 10.5f, 0.42f, false, s * 68);
                RoundPlanter(room, Dir(s * 72) * 6.4f, 0.4f, false, s * 72);
                RoundPlanter(room, Dir(s * 143) * 10.3f, 0.42f, false, s * 143);
                // leafy pots: by the back bench, between the back drum and the long box, beside the front drum
                foreach (var (b, r) in new[] { (36f, 7.6f), (36f, 10.3f), (144f, 8.4f) })
                    Plant(room, "plant_leafy_pot", Dir(s * b) * r, 1.0f, true, (int)(b * s), V(0.5f, 1, 0.5f));
                // a lantern post at the side box's end, lanterns on the railing
                Bollard(room, Dir(s * 64) * 8.2f);
                foreach (float b in new[] { 60f, 90f, 128f }) RailLamp(room, Dir(s * b) * (R + 0.2f));
            }
            foreach (var slot in Floor1.Slots)
            {
                var rot = Quaternion.Euler(0, slot.yaw, 0);
                var half = TankShell.Half(TankSpecs.Inner(slot.sizeId), slot.shape);
                // a contact shadow round the stand, the water's glow on the floor in front
                Shade(slot.ground, half + Vector2.one * 0.12f, slot.yaw);
                shine.Add((slot.ground + rot * Vector3.back * (half.y + 0.55f), new Vector2(half.x, 0.55f), slot.yaw, TankShine));
            }
            if (Baked)
            {
                // a light over each pool: the lamps at lamp height, the tanks' water low in front of the glass
                // visual polish 2026-12-05: with the evening key light (SceneLook) the lamps' and the water's own light carry the
                // terrace, as in the picture: warm pools under the lamps, the tanks' blue on the floor in front (1.3 and 1.1 at midday;
                // 2.1 and 1.6 burnt the gate's piers and the floor by the lamps white again)
                foreach (var (at, half, _, c) in shine)
                    BakedLights.Add(c == TankShine ? (at + Vector3.up * 0.9f, TankLight, half.x + 2.4f, 1.4f) : (at + Vector3.up * 1.5f, LampLight, 3.5f, 1.7f));
                shine.Clear();
            }
            else
            {
                WaterLook.FloorShine(room, shade.Concat(shine).ToList());
                WaterLook.WallGlow(room, wash);
            }
            shade.Clear();
            wash.Clear();
        }

        static void Bench(Transform room, Vector3 at, float facing)
        {
            // light natural wood in slats (tools/blender_props.py; the image-to-3D bench was dark, carved and cushioned)
            AquariumWorld.Prop(room, "prop_bench_slat", at, 0.85f, false, facing, V(1.7f, 0.75f, 0.55f));
            Shade(at, new Vector2(1.05f, 0.45f), facing);
        }

        // A stone pillar in the railing with a lantern on it
        static void RailLamp(Transform room, Vector3 at)
        {
            P(room, PrimitiveType.Cube, at + Vector3.up * 0.55f, V(0.36f, 1.1f, 0.36f), Trim, Quaternion.LookRotation(at).eulerAngles);
            P(room, PrimitiveType.Cube, at + Vector3.up * 1.14f, V(0.46f, 0.08f, 0.46f), StoneTrim, Quaternion.LookRotation(at).eulerAngles);
            if (!LampModel(room, "light_lantern", at + Vector3.up * 1.18f, 0.5f, -at)) Lantern(room, at + Vector3.up * 1.45f, 0.22f);
            shine.Add((at * 0.97f, Vector2.one * 0.5f, 0, LampShine));
        }

        // Open at the stairs (south) and behind the back wall (north)
        static bool RailOpen(float bearing) => Mathf.Abs(Mathf.DeltaAngle(bearing, 180)) < GateHalf || Mathf.Abs(Mathf.DeltaAngle(bearing, 0)) < BackSpan;
        const float BackSpan = 56f; // the back wall's reach either side of north

        // Stone posts every 6 degrees with a rail on top and one halfway, as drawn: one mesh
        static void Balustrade(Transform room, float r)
        {
            const float step = 6f, top = 0.9f;
            var cube = UnitCube();
            var parts = new List<CombineInstance>();
            void Add(Mesh m, Vector3 at, Quaternion rot, Vector3 size) =>
                parts.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(at, rot, size) });
            for (float a = -180; a < 180; a += step)
            {
                if (RailOpen(a)) continue;
                var post = Dir(a) * r;
                var face = Quaternion.Euler(0, a, 0);
                Add(cube, post + Vector3.up * (top / 2), face, V(0.26f, top, 0.26f));
                Add(cube, post + Vector3.up * (top + 0.04f), face, V(0.32f, 0.08f, 0.32f));
                if (RailOpen(a + step)) continue;
                Vector3 next = Dir(a + step) * r, along = next - post, mid = (post + next) / 2;
                var rot = Quaternion.LookRotation(along);
                Add(cube, mid + Vector3.up * (top - 0.04f), rot, V(0.16f, 0.08f, along.magnitude));
                Add(cube, mid + Vector3.up * 0.45f, rot, V(0.1f, 0.08f, along.magnitude));
                Add(cube, mid + Vector3.up * 0.05f, rot, V(0.2f, 0.1f, along.magnitude));
            }
            var mesh = new Mesh { name = "Balustrade" };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            Put(room, mesh, Vector3.zero, Vector3.one, Mats.Lit(Trim));
        }

        // The north wall along the railing's gap, curved: cream stone with a skirting and a cornice, glass doors in the
        // middle between two grey columns, a square pier at each end, two wall lamps a side, trees over it from the garden
        static void BackWall(Transform room, float r)
        {
            const float h = 3.6f, t = 0.45f;
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a0 = -BackSpan + 2 * BackSpan * i / n, a1 = a0 + 2 * BackSpan / n;
                Vector3 p0 = Dir(a0) * (r + t / 2), p1 = Dir(a1) * (r + t / 2), mid = (p0 + p1) / 2;
                float length = (p1 - p0).magnitude + 0.06f;
                var yaw = Quaternion.LookRotation(p1 - p0).eulerAngles;
                P(room, PrimitiveType.Cube, mid + Vector3.up * (h / 2), V(t, h, length), Wall, yaw);
                P(room, PrimitiveType.Cube, mid + Vector3.up * 0.14f, V(t + 0.08f, 0.28f, length), Skirting, yaw);
                P(room, PrimitiveType.Cube, mid + Vector3.up * (h - 0.08f), V(t + 0.16f, 0.16f, length), Trim, yaw);
            }
            // the doorway in the middle, taller than the wall as drawn: a round arch on two tall columns over windows of
            // deep blue glass with cream bars, the door below them
            const float doorSpring = 3.5f, doorHalf = 1.85f;
            var doorAt = Dir(0) * (r - 0.02f);
            P(room, PrimitiveType.Cube, doorAt + Vector3.up * (doorSpring / 2), V(2 * doorHalf, doorSpring, 0.06f), DoorGlass);
            Put(room, Cylinder(), doorAt + Vector3.up * doorSpring, V(2 * doorHalf, 0.03f, 2 * doorHalf), Mats.Lit(DoorGlass), V(90, 0, 0));
            foreach (float x in new[] { -0.62f, 0.62f })
                P(room, PrimitiveType.Cube, doorAt + V(x, (doorSpring + doorHalf * 0.85f) / 2, -0.05f), V(0.09f, doorSpring + doorHalf * 0.85f, 0.05f), Trim);
            P(room, PrimitiveType.Cube, doorAt + V(0, 3.3f, -0.05f), V(2 * doorHalf, 0.09f, 0.05f), Trim);
            Put(room, ArchBand(doorHalf, 0.32f, 0.5f), doorAt + V(0, doorSpring, -0.2f), Vector3.one, Mats.Lit(Trim));
            P(room, PrimitiveType.Cube, doorAt + V(0, h + 0.6f, 0.15f), V(2 * doorHalf + 0.64f, 1.2f, 0.3f), Wall); // the wall up to the arch's shoulders
            if (!AquariumWorld.Prop(room, "door_grand", Dir(0) * (r - 0.2f), 3.0f, true, 180, V(2.5f, 3.0f, 0.4f)))
                P(room, PrimitiveType.Cube, Dir(0) * (r - 0.05f) + Vector3.up * 1.3f, V(2.4f, 2.6f, 0.1f), H("#9FD3E0"));
            foreach (int s in new[] { -1, 1 })
            {
                Column(room, V(s * (doorHalf + 0.5f), 0, r - 0.4f), 0.28f, doorSpring + 0.2f);
                Niche(room, s * 28f, r);
                var end = Dir(s * BackSpan) * (r + 0.1f);
                var yaw = Quaternion.LookRotation(end).eulerAngles;
                P(room, PrimitiveType.Cube, end + Vector3.up * ((h + 0.3f) / 2), V(0.75f, h + 0.3f, 0.75f), Trim, yaw);
                P(room, PrimitiveType.Cube, end + Vector3.up * (h + 0.36f), V(0.9f, 0.14f, 0.9f), StoneTrim, yaw);
                foreach (float a in new[] { 17f, 40f })
                {
                    var at = Dir(s * a) * r;
                    Sconce(room, at, -Dir(s * a), 2.4f);
                    wash.Add((at - Dir(s * a) * 0.02f + Vector3.up * 2.2f, Dir(s * a + 90) * 0.8f, Vector3.up * 0.9f, WashColor));
                }
            }
        }

        // An arched niche in the back wall at `bearing` (a back drum stands in it): a shaded recess, a frame round it
        static void Niche(Transform room, float bearing, float r)
        {
            const float clear = 2.2f, spring = 2.0f, rise = 0.75f, top = 3.0f, frame = 0.18f;
            var face = Quaternion.Euler(0, bearing, 0);
            Vector3 at = Dir(bearing) * (r - 0.02f), across = face * Vector3.right, yaw = V(0, bearing, 0);
            P(room, PrimitiveType.Cube, at + Vector3.up * (spring / 2), V(clear, spring, 0.04f), NicheShade, yaw);
            Put(room, Cylinder(), at + Vector3.up * spring, V(clear, 0.02f, 2 * rise), Mats.Lit(NicheShade), yaw + V(90, 0, 0));
            foreach (int s in new[] { -1, 1 })
                P(room, PrimitiveType.Cube, at + across * (s * (clear + frame) / 2) - Dir(bearing) * 0.05f + Vector3.up * (top / 2), V(frame, top, 0.14f), Trim, yaw);
            Put(room, ArchPanel(clear, rise, top - spring, 0.14f), at - Dir(bearing) * 0.05f + Vector3.up * spring, Vector3.one, Mats.Lit(Trim), yaw);
        }

        static readonly Color NicheShade = H("#CBBFD8"), DoorGlass = H("#33508F");

        // The way in on the south, as drawn: a gate of three round arches on cream piers at the terrace's edge, the big one
        // over the stairs and a small one either side with a banner hung in it, a grey column with a lantern before each
        // inner pier; stairs down to the garden between wide low walls with hydrangeas on them; a lantern post where the
        // railing meets the gate
        static void Entrance(Transform room, float edge)
        {
            const float spring = 1.75f, inner = 1.45f, outer = 2.95f, stairs = 3.6f;
            float z = -edge + 0.45f;
            foreach (int s in new[] { -1, 1 })
            {
                foreach (var (x, w, h) in new[] { (inner, 0.32f, spring), (outer, 0.5f, 2.2f) })
                {
                    var at = V(s * x, 0, z);
                    P(room, PrimitiveType.Cube, at + Vector3.up * (h / 2), V(w, h, 0.6f), Wall);
                    P(room, PrimitiveType.Cube, at + Vector3.up * 0.14f, V(w + 0.08f, 0.28f, 0.68f), Skirting);
                    P(room, PrimitiveType.Cube, at + Vector3.up * (h + 0.05f), V(w + 0.12f, 0.1f, 0.72f), Trim);
                }
                // the small arch and its banner
                float mid = (inner + 0.16f + outer - 0.25f) / 2, r = (outer - 0.25f - inner - 0.16f) / 2;
                Put(room, ArchBand(r, 0.24f, 0.5f), V(s * mid, spring - 0.1f, z), Vector3.one, Mats.Lit(Trim));
                P(room, PrimitiveType.Cube, V(s * mid, spring + 0.25f, z - 0.05f), V(2 * r, 0.04f, 0.04f), Brass).gameObject.layer = DecorLayer;
                Banner(room, V(s * mid, 0, z - 0.08f), spring + 0.25f);
                // the column and lantern before the inner pier
                var column = V(s * inner, 0, z - 0.55f);
                Column(room, column, 0.16f, 1.55f);
                if (LampModel(room, "light_lantern", column + Vector3.up * 1.55f, 0.55f, Vector3.back)) shine.Add((column + V(0, 0, -0.4f), Vector2.one * 0.7f, 0, LampShine));
                // the lantern post at the railing's end
                var post = Dir(180 - s * GateHalf) * (Floor1.Radius + 0.2f);
                Column(room, post, 0.2f, 1.5f);
                if (LampModel(room, "light_lantern", post + Vector3.up * 1.5f, 0.55f, Vector3.back)) shine.Add((post * 0.96f, Vector2.one * 0.6f, 0, LampShine));
            }
            Put(room, ArchBand(inner - 0.16f, 0.34f, 0.62f), V(0, spring, z), Vector3.one, Mats.Lit(Trim));
            // four steps of 0.24 m and the garden as the fifth, 0.55 m deep
            const int steps = 5;
            float drop = -Garden / steps, tread = 0.55f, length = tread * (steps - 1);
            for (int k = 1; k < steps; k++)
            {
                float y = -drop * k, z0 = -edge - tread * (k - 1), z1 = z0 - tread;
                P(room, PrimitiveType.Cube, V(0, (y + Garden) / 2, (z0 + z1) / 2), V(stairs, y - Garden, tread), Trim);
            }
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * (stairs / 2 + 0.7f);
                P(room, PrimitiveType.Cube, V(x, (0.3f + Garden) / 2, -edge - length / 2 + 0.1f), V(1.4f, 0.3f - Garden, length + 0.2f), Wall);
                RoundPlanter(room, V(x, 0.3f, -edge - 0.55f), 0.42f, false, s + 3);
            }
        }

        const float GateHalf = 18f; // the railing stops this far either side of south, at the gate's lantern posts

        // A round arch: half a ring from radius r to r + t standing on y 0, `depth` along z
        static Mesh ArchBand(float r, float t, float depth)
        {
            const int n = 14;
            var b = new MeshBuild();
            Vector3 f = V(0, 0, -depth / 2), k = V(0, 0, depth / 2);
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n, am = (a0 + a1) / 2;
                Vector3 d0 = V(Mathf.Cos(a0), Mathf.Sin(a0), 0), d1 = V(Mathf.Cos(a1), Mathf.Sin(a1), 0), dm = V(Mathf.Cos(am), Mathf.Sin(am), 0);
                Vector3 i0 = d0 * r, i1 = d1 * r, o0 = d0 * (r + t), o1 = d1 * (r + t);
                b.Quad(i0 + f, i1 + f, o1 + f, o0 + f, Vector3.back);
                b.Quad(i0 + k, i1 + k, o1 + k, o0 + k, Vector3.forward);
                b.Quad(i0 + f, i1 + f, i1 + k, i0 + k, -dm);
                b.Quad(o0 + f, o1 + f, o1 + k, o0 + k, dm);
            }
            return b.Done("Arch band");
        }

        // The garden's ground: one Codex painting from above (art/concepts/garden_ground.png), GroundSize metres across with
        // the terrace in its middle, its border plain lawn that runs on to the lawn's edge (clamped). The user asked for one
        // background picture put in as it is, as the cards alone left the lawn looking empty (2026-12-05).
        // (tools/garden_ground.py measured its plain middle: 0.48 of the width across, which is set to the hedge round
        // the terrace, 12.5 m out; its centre a little above the picture's)
        const string Ground = "garden_ground";
        const float GroundSize = 52f;
        static readonly Vector2 GroundCentre = new Vector2(0.504f, 1 - 0.456f);

        // The lawn round the terrace (the ground painting, Surfaces); what grows on it is painted (GardenCards)
        static void GardenRing(Transform room, float edge)
        {
            Put(room, Cylinder(48), V(0, Garden - 0.06f, 0), V(120, 0.05f, 120), Mats.Lit(Lawn));
        }

        // The garden of background 1 of the picked mockups (art/mockups/2026-12-05/background_1.png): its painted trees,
        // hydrangeas, daisies and mossy rocks as cards (Shaders/GardenCard.shader, tools/garden_cards.py). The user chose
        // the painted look over 3D models (2026-12-05). A hedge along the terrace's foot, a looser ring outside it, trees
        // at the sides, over the back wall and at the garden's far edge; nothing tall in front, between the map camera and
        // the railing, and nothing on the stairs' way out. Built at run time (not in the golden scene): one mesh and one
        // draw per kind, unlit, so there is nothing to bake.
        enum Card { Tree, Lavender, Pink, Daisy, Rock, PlanterLavender, PlanterPink, Fern }
        static readonly (string texture, float height)[] Cards =
        {
            ("garden_tree", 4.5f), ("garden_hydrangea_lavender", 1.1f), ("garden_hydrangea_pink", 1.1f), ("garden_daisy", 0.4f), ("garden_rock", 1.0f),
            ("planter_lavender", 0.5f), ("planter_pink", 0.5f), ("planter_fern", 0.45f),
        };

        static float Rand(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.547f, 1f);

        public static void GardenCards(Transform parent)
        {
            float edge = Floor1.Radius + 0.5f;
            var placed = new List<(Card kind, Vector3 foot, float scale, Color tint)>();
            int n = 0;
            void Add(Card kind, float bearing, float r, float scale, float shade = 1f)
            {
                float v = 0.93f + 0.07f * Rand(n * 7 + 3);
                placed.Add((kind, Dir(bearing) * r + Vector3.up * Garden, scale, new Color(v * shade, v * shade, v * Mathf.Lerp(1.1f, 1f, shade))));
                n++;
            }
            bool Front(float a, float half) => Mathf.Abs(Mathf.DeltaAngle(a, 180)) < half;
            // the hedge: hydrangeas, a mossy rock now and then, daisies in front
            for (float a = 4; a < 360; a += 9)
            {
                if (Front(a, 19)) continue;
                Add(n % 7 == 3 ? Card.Rock : n % 2 == 0 ? Card.Lavender : Card.Pink, a + (Rand(n) - 0.5f) * 3, edge + 0.9f + Rand(n + 50) * 0.4f, 0.85f + Rand(n + 90) * 0.35f);
                Add(Card.Daisy, a + 4.5f, edge + 1.8f + Rand(n + 130) * 0.6f, 0.8f + Rand(n + 170) * 0.5f);
            }
            // the looser ring: trees at the sides and back, shrubs and rocks in front
            for (float a = 0; a < 360; a += 15)
            {
                if (Front(a, 14)) continue;
                float r = edge + 3f + Rand(n) * 1.5f;
                if (!Front(a, 65) && n % 2 == 0) Add(Card.Tree, a + Rand(n + 7) * 6, r + 1.5f, 0.85f + Rand(n + 11) * 0.3f);
                else Add(n % 3 == 0 ? Card.Rock : n % 3 == 1 ? Card.Lavender : Card.Pink, a, r, 0.9f + Rand(n + 13) * 0.4f);
                Add(Card.Daisy, a + 7, r + 0.9f, 1f);
            }
            // over the back wall either side of the door, as in the picture, and a grove behind
            foreach (int s in new[] { -1, 1 }) Add(Card.Tree, s * 10f, edge + 1.6f, 1.35f);
            for (float a = -80; a <= 80; a += 16) Add(Card.Tree, a + Rand(n) * 6, edge + 6f + Rand(n + 3) * 3f, 1f + Rand(n + 5) * 0.3f, 0.92f);
            // the garden's far edge, seen past the tanks
            for (float a = 0; a < 360; a += 18)
                if (!Front(a, 60)) Add(Card.Tree, a + Rand(n) * 8, 24f + Rand(n + 1) * 6f, 1.2f + Rand(n + 2) * 0.4f, 0.8f);
            // the main tank's planter (Atrium): leafy clumps with lavender and pink flowers on its soil ring, as in the picked map
            int ring = placed.Count;
            for (int i = 0; i < 22; i++)
                Add(i % 2 == 0 ? Card.Fern : i % 4 == 1 ? Card.PlanterLavender : Card.PlanterPink, i * (360f / 22) + Rand(n) * 6,
                    Floor1.MainTankRadius + 0.5f + Rand(n + 1) * 0.35f, 0.9f + Rand(n + 2) * 0.3f);
            for (int i = ring; i < placed.Count; i++) placed[i] = (placed[i].kind, placed[i].foot + Vector3.up * (0.63f - Garden), placed[i].scale, placed[i].tint);

            var ground = Resources.Load<Texture2D>("Textures/" + Ground);
            if (ground) ground.wrapMode = TextureWrapMode.Clamp; // its edge colour runs on past the painting
            var root = new GameObject("Garden").transform;
            root.SetParent(parent, false);
            var src = Resources.Load<Material>("Materials/GardenCard");
            foreach (Card kind in System.Enum.GetValues(typeof(Card)))
            {
                var tex = Resources.Load<Texture2D>("Textures/" + Cards[(int)kind].texture);
                var mine = placed.Where(c => c.kind == kind).ToList();
                if (!tex || !src || mine.Count == 0) continue;
                tex.wrapMode = TextureWrapMode.Clamp;
                float h0 = Cards[(int)kind].height, aspect = (float)tex.width / tex.height;
                var verts = new List<Vector3>();
                var uv = new List<Vector2>();
                var corner = new List<Vector2>();
                var colors = new List<Color>();
                var tris = new List<int>();
                var bounds = new Bounds(mine[0].foot, Vector3.zero);
                foreach (var c in mine)
                {
                    float h = h0 * c.scale, w = h * aspect;
                    tris.AddRange(new[] { verts.Count, verts.Count + 2, verts.Count + 1, verts.Count, verts.Count + 3, verts.Count + 2 });
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i == 1 || i == 2 ? 1 : 0, y = i >= 2 ? 1 : 0;
                        verts.Add(c.foot);
                        uv.Add(new Vector2(x, y));
                        corner.Add(new Vector2((x - 0.5f) * w, y * h));
                        colors.Add(c.tint);
                    }
                    bounds.Encapsulate(new Bounds(c.foot + Vector3.up * (h / 2), new Vector3(w, h, w)));
                }
                var mesh = new Mesh { name = "Garden " + kind };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(2, corner);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.bounds = bounds; // the cards stand up in the shader, round their feet
                var m = new Material(src) { mainTexture = tex };
                if (kind >= Card.PlanterLavender)
                {
                    // the main tank's planter is on the terrace, not the garden: its own colours, no haze
                    m.SetFloat("_Saturation", 1f);
                    m.SetFloat("_LeafRed", 1f);
                    m.SetColor("_Grade", Color.white);
                    m.SetColor("_Haze", Color.clear);
                }
                var go = new GameObject("Garden " + kind, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        // A banner of the picked signage set on a wall or pier face, facing south (the camera), its top at `top`
        static void Banner(Transform room, Vector3 at, float top)
        {
            // sky blue with a white fish on a bronze rod (tools/blender_props.py; the image-to-3D one was navy and blotched)
            var model = AquariumWorld.Prop(room, "sign_banner_fish", at + Vector3.up * (top - 1.38f), 1.38f, true, 180);
            if (model) { SetLayer(model, DecorLayer); return; }
            if (!bannerMat)
            {
                bannerMat = NewMaterial("Lit", Color.white);
                bannerMat.mainTexture = Icon(64, 96, 0.6f, H("#5866D6"), H("#8C96EC"));
            }
            Put(room, BannerMesh(), at + Vector3.up * top, Vector3.one, bannerMat, V(0, 180, 0), decor: true);
        }

        static Material bannerMat;

        // ---- the main tank ----

        // `swimmers` is a parent outside the static-batched room, for the circling fish. A drum of glowing water on a
        // planter, open at the top for the map to look into: sand, rocks, corals and fish in it (the user asked for a huge
        // one, 2026-12-03; the middle of the terrace, 2026-12-04)
        const float baseTop = 0.6f, glassTop = 4.6f; // the atrium tank's sand and rim heights

        public static void Atrium(Transform room, Transform swimmers, Vector3 at, float radius)
        {
            float k = radius / 3.4f; // the rocks and corals were laid out for a 3.4 m tank
            Vector3 up = Vector3.up;
            Vector3 Ring(float r, float y) => V(2 * r, y, 2 * r);
            var round = Cylinder(48); // 12 sides would show as flat panels at this size
            shine.Clear(); // the atrium is built first: the pools and shadows of the floor start here
            shade.Clear();
            Shade(at, Vector2.one * (radius + 1.55f), 0);
            // the planter; its plants are painted cards (GardenCards)
            Put(room, round, at + up * 0.3f, Ring(radius + 1.2f, 0.3f), Mats.Lit(Planter));
            Put(room, round, at + up * baseTop, Ring(radius + 1.3f, 0.035f), Mats.Lit(Trim));
            Put(room, round, at + up * (baseTop + 0.03f), Ring(radius + 1.1f, 0.02f), Mats.Lit(Soil));
            // the water: the inside of the far wall glows (front faces culled), deep at the floor, bright under the surface,
            // with caustics and beams (TankWater); sand, rocks, corals and fish in front of it
            Put(room, Cylinder(48, false), at + up * ((baseTop + glassTop) / 2), Ring(radius - 0.05f, (glassTop - baseTop) / 2),
                WaterLook.Volume(H("#66CDF5"), H("#2A86E6"), H("#154CC0"), inside: true));
            // its surface: rippling, reflecting, with drifting light lines (WaterSurface), as the picture's bright top
            Put(room, TankShell.SurfaceMesh(TankShell.Circle(radius - 0.06f), 0), at + up * (glassTop - 0.08f), Vector3.one, WaterLook.Surface());
            Put(room, round, at + up * (baseTop + 0.05f), Ring(radius - 0.08f, 0.05f), Mats.Lit(WaterLook.UnderWater(H("#E8D6A8"))));
            Put(room, TankShell.SurfaceMesh(TankShell.Circle(radius - 0.1f), 0), at + up * (baseTop + 0.105f), Vector3.one, WaterLook.SandLight());
            var rocks = new[] // one boulder behind the corals and two small, as drawn
            {
                (V(0.6f, 0.3f, 0.9f), V(1.6f, 1.0f, 1.3f)), (V(-1.4f, 0.2f, 0.2f), V(0.9f, 0.55f, 0.8f)), (V(1.9f, 0.2f, -0.5f), V(0.8f, 0.5f, 0.7f)),
            };
            // the rocks, corals and weeds are the tank items' models, grown to the big tank (code shapes if one is missing)
            string[] stones = { "stone_basalt", "stone_limestone", "stone_basalt" };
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
                float tall = (growing[i].StartsWith("weed") ? 1.1f : 0.65f) * (i % 3 == 0 ? 1.25f : 1f);
                if (TankModel(room, growing[i], p - up * 0.25f, tall, i * 71)) continue;
                Put(room, Blob(), p, V(0.5f, 0.6f, 0.5f) * (i % 3 == 0 ? 1.3f : 1.0f) * k, Mats.Lit(c), decor: true);
                Put(room, Cylinder(), p + up * 0.4f * k + Dir(i * 70f) * 0.1f, V(0.08f, 0.32f, 0.08f) * k, Mats.Lit(c), Tilt(Dir(i * 70f), 20), decor: true);
            }
            BakedLights.Clear();
            if (Baked) BakedLights.Add((at + up * 1.9f, AtriumLight, radius + 2.5f, 1.7f)); // its blue light on the planter
            else AtriumLife(swimmers, at, radius);
            // glass (bright at the edges, TankGlass), the stone rims and a glowing band under the top
            // open: the surface inside is the water's top now, a lid of glass would cover it
            Put(room, Cylinder(48, false), at + up * ((baseTop + glassTop) / 2), Ring(radius, (glassTop - baseTop) / 2), Mats.TankGlass(Palette.A(H("#CFEFFF"), 0.08f)));
            Put(room, round, at + up * (baseTop + 0.04f), Ring(radius + 0.06f, 0.06f), Mats.Lit(Stone));
            Put(room, Cylinder(48, false), at + up * (glassTop + 0.06f), Ring(radius + 0.12f, 0.1f), Mats.Lit(Stone)); // a band: open, the water shows
            // open: as a capped cylinder it was a whole disc at glow 2.2 over the tank, the white blot seen from below
            Put(room, Cylinder(48, false), at + up * (glassTop - 0.03f), Ring(radius + 0.1f, 0.035f), Mats.Lit(H("#B9C6FF"), 2.2f));
            WaterLook.Shafts(room, at + up * baseTop, radius * 0.85f, glassTop - baseTop);
        }

        // What moves in the atrium tank: its fish and bubbles, and (unless the floor's light is baked) its blue light on
        // what stands round it. Run time only: the golden scene holds the rest of the tank.
        public static void AtriumLife(Transform swimmers, Vector3 at, float radius)
        {
            Vector3 up = Vector3.up;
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
            var bubbles = new GameObject("Atrium bubbles").transform;
            bubbles.SetParent(swimmers, false);
            bubbles.localPosition = at + up * baseTop;
            WaterLook.Bubbles(bubbles, radius * 1.2f, glassTop - baseTop, radius * 0.8f);
            // its blue light on the planter, the benches and whoever stands by it (the only point light: SceneLook)
            // low and short, and not on decor (lamps, bushes, the tank's rocks): each object it reaches splits the static batches
            if (!Baked) SceneLook.Point(swimmers, at + up * 1.9f, AtriumLight, radius + 2f, 2.0f).cullingMask = ~(1 << DecorLayer);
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

        static Mesh cube;
        static Mesh UnitCube()
        {
            if (cube) return cube;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = probe.GetComponent<MeshFilter>().sharedMesh;
            Kill(probe);
            return cube;
        }

        // A flat disc facing up, `r` in radius, its UVs half the floor's metres (Floor(2, 2) tiles it 1 m like the old halls)
        static Mesh Disc(float r, int n)
        {
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { Vector2.zero };
            var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                var p = V(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                v.Add(p);
                uv.Add(new Vector2(p.x, p.z) / 2);
            }
            for (int i = 1; i <= n; i++) t.AddRange(new[] { 0, i + 1, i });
            var m = new Mesh { name = "Disc" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh blob, banner;
        static readonly Dictionary<int, Mesh> cylinders = new Dictionary<int, Mesh>();

        // n sides (12 by default), the size of Unity's cylinder (1 wide, 2 tall, centred) with half its triangles; v runs up the side
        internal static Mesh Cylinder(int n = 12, bool caps = true)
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
