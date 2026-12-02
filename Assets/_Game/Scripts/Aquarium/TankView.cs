using System.Collections.Generic;
using UnityEngine;
using static DearOcean.Shapes;

namespace DearOcean
{
    // One tank in the hall. Local frame: origin is the centre of the tank floor, the front glass faces -z.
    public sealed class TankView : MonoBehaviour
    {
        public const float StandHeight = 0.8f;
        public string tankId;
        public Tank tank;
        public Vector3 inner;
        public Transform items;
        public int shownRevision = -1;
        public readonly Dictionary<string, GameObject> visuals = new Dictionary<string, GameObject>();

        Renderer backTop, backBottom, floor, water;
        GameObject winterDecor, oceanDecor;
        ParticleSystem snow;
        TextMesh label;
        GameObject canopy;
        Material labelMaterial;

        public static TankView Create(Tank tank, Transform parent, Vector3 groundPosition)
        {
            var go = new GameObject("Tank " + tank.id);
            go.transform.SetParent(parent, false);
            go.transform.position = groundPosition + Vector3.up * (StandHeight + 0.06f);
            var v = go.AddComponent<TankView>();
            v.tankId = tank.id;
            v.tank = tank;
            v.inner = TankSpecs.Inner(tank.sizeId);
            v.Build();
            return v;
        }

        void Build()
        {
            float w = inner.x, h = inner.y, d = inner.z;
            var root = transform;
            var shell = new GameObject("StaticShell").transform;
            shell.SetParent(root, false);
            var wood = Palette.Hex("#50372B");
            var frame = Palette.Hex("#211C1B");
            var brass = Palette.Hex("#B28B52");
            bool island = tankId == "tank_b", panorama = tankId == "tank_c";
            // The rounded island footprint extends beyond every corner of the rectangular item volume.
            if (island)
            {
                // Capsule footprint encloses the entire rectangular editing volume.
                float diameter = d + 0.55f;
                P(shell, PrimitiveType.Cube, V(0, -0.61f, 0), V(w, 0.5f, diameter), wood, shadows: true);
                foreach (float x in new[] { -1f, 1f })
                {
                    P(shell, PrimitiveType.Cylinder, V(x * w / 2, -0.61f, 0), V(diameter, 0.25f, diameter), wood);
                    P(shell, PrimitiveType.Cylinder, V(x * w / 2, -0.33f, 0), V(diameter + 0.06f, 0.03f, diameter + 0.06f), frame);
                    P(shell, PrimitiveType.Cylinder, V(x * w / 2, -0.19f, 0), V(diameter * 0.88f, 0.13f, diameter * 0.88f), wood);
                    P(shell, PrimitiveType.Cylinder, V(x * w / 2, h / 2, 0), V(diameter, h / 2, diameter), Palette.A(Palette.Hex("#82E5E0"), 0.06f), glass: true);
                }
                P(shell, PrimitiveType.Cube, V(0, -0.33f, 0), V(w, 0.06f, diameter + 0.06f), frame);
                P(shell, PrimitiveType.Cube, V(0, -0.19f, 0), V(w, 0.26f, diameter * 0.88f), wood);
                P(shell, PrimitiveType.Cube, V(0, -0.55f, -diameter / 2 - 0.02f), V(0.5f, 0.16f, 0.025f), brass);
                // Transparent surface and thin reflected streaks keep the inhabitants visible.
                P(shell, PrimitiveType.Quad, V(0, h + 0.02f, 0), V(w, d, 1), Palette.A(Palette.Hex("#9BF5E8"), 0.08f), V(90, 0, 0), glass: true);
                for (int i = 0; i < 3; i++)
                    P(shell, PrimitiveType.Cube, V(-w * 0.24f + i * w * 0.24f, h + 0.025f, -d * 0.22f + i * d * 0.15f), V(w * 0.16f, 0.008f, 0.015f), Palette.Hex("#A8F5E8"), V(0, -15, 0), glow: 0.8f);
                foreach (float x in new[] { -1f, 1f })
                    P(shell, PrimitiveType.Cube, V(0, h / 2, x * diameter / 2), V(w, h, 0.018f), Palette.A(Palette.Hex("#80D5D8"), 0.06f), glass: true);
            }
            else
            {
                P(shell, PrimitiveType.Cube, V(0, -0.46f, 0), V(w + 0.45f, 0.8f, d + 0.28f), frame, shadows: true);
                // Partition pieces surround the viewing area without occluding the item volume.
                foreach (float x in new[] { -1f, 1f })
                    P(shell, PrimitiveType.Cube, V(x * (w / 2 + 0.17f), h / 2, -d / 2 - 0.08f), V(0.34f, h + 0.35f, 0.2f), frame);
                foreach (float y in new[] { -0.12f, h + 0.12f })
                    P(shell, PrimitiveType.Cube, V(0, y, -d / 2 - 0.08f), V(w + 0.65f, 0.24f, 0.2f), frame);
                if (panorama)
                {
                    foreach (float x in new[] { -1f, 1f })
                        P(shell, PrimitiveType.Cube, V(x * (w / 2 + 0.46f), h / 2, d / 2 + 0.17f), V(0.55f, h + 0.7f, 0.28f), Palette.Hex("#302725"));
                    P(shell, PrimitiveType.Cube, V(0, h + 0.37f, d / 2 + 0.17f), V(w + 1.45f, 0.36f, 0.28f), Palette.Hex("#302725"));
                    // Quarter-circle masks sit inside the frame, with no projecting wedges.
                    foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f })
                        RoundedCorner(shell, x * w / 2, y < 0 ? 0 : h, -d / 2 - 0.19f, -x, -y, frame);
                }
                int lamps = panorama ? 3 : 2;
                for (int i = 0; i < lamps; i++)
                {
                    float x = (i - (lamps - 1) * 0.5f) * w / lamps;
                    P(shell, PrimitiveType.Cylinder, V(x, h + 0.27f, -d / 2 - 0.2f), V(0.16f, 0.025f, 0.16f), Palette.Hex("#FFE4A4"), glow: 1f);
                }
            }
            // The pools are translucent, unlit-looking emissive surfaces; no realtime lights are added.
            var pool = P(shell, PrimitiveType.Quad, V(0, -0.84f, -d / 2 - 0.95f), V(w + 1.5f, 2.1f, 1), Color.white, V(90, 0, 0));
            pool.GetComponent<Renderer>().sharedMaterial = Mats.Pool(Palette.A(Palette.Hex(panorama ? "#278DDA" : "#43E7C7"), 0.38f));
            StaticBatchingUtility.Combine(shell.gameObject);

            if (!island)
            {
                canopy = new GameObject("WalkCanopy");
                canopy.transform.SetParent(root, false);
                P(canopy.transform, PrimitiveType.Cube, V(0, h + 0.19f, 0), V(w + 0.72f, 0.32f, d + 0.45f), frame);
                StaticBatchingUtility.Combine(canopy);
            }

            floor = P(root, PrimitiveType.Cube, V(0, -0.06f, 0), V(w, 0.12f, d), Color.white).GetComponent<Renderer>();
            backBottom = P(root, PrimitiveType.Cube, V(0, h * 0.3f, d / 2 + 0.03f), V(w, h * 0.6f, 0.04f), Color.white).GetComponent<Renderer>();
            backTop = P(root, PrimitiveType.Cube, V(0, h * 0.8f, d / 2 + 0.03f), V(w, h * 0.4f, 0.04f), Color.white).GetComponent<Renderer>();
            water = P(root, PrimitiveType.Quad, V(0, h / 2, -d / 2 - 0.01f), V(w, h, 1), Color.white, glass: true).GetComponent<Renderer>();

            items = new GameObject("Items").transform;
            items.SetParent(root, false);

            oceanDecor = new GameObject("OceanDecor");
            oceanDecor.transform.SetParent(root, false);
            if (island)
                P(oceanDecor.transform, PrimitiveType.Cube, V(0, h * 0.94f, d / 2 - 0.005f), V(w, h * 0.08f, 0.015f), Palette.Hex("#B8EDE1"), glow: 0.3f);
            if (panorama)
            {
                for (int i = 0; i < 5; i++)
                    P(oceanDecor.transform, PrimitiveType.Cube, V((-0.4f + i * 0.2f) * w, h * 0.12f, d / 2 - 0.05f), V(w * 0.24f, h * (0.22f + (i % 2) * 0.1f), 0.06f), Palette.Hex("#163844"), V(0, 0, (i % 2 == 0 ? 12 : -10)));
                for (int i = 0; i < 3; i++)
                    P(oceanDecor.transform, PrimitiveType.Quad, V((-0.3f + i * 0.3f) * w, h * 0.65f, d / 2 - 0.08f), V(w * 0.12f, h * 0.7f, 1), Palette.A(Palette.Hex("#8CCFD7"), 0.10f), V(0, 0, -12), glass: true);
            }
            // Winter backdrop: snowy hills and ice in front of the back panel, plus falling snow.
            winterDecor = new GameObject("WinterDecor");
            winterDecor.transform.SetParent(root, false);
            P(winterDecor.transform, PrimitiveType.Sphere, V(-w * 0.25f, 0, d / 2 - 0.02f), V(w * 0.7f, h * 0.55f, 0.06f), Color.white);
            P(winterDecor.transform, PrimitiveType.Sphere, V(w * 0.3f, 0, d / 2 - 0.03f), V(w * 0.6f, h * 0.4f, 0.06f), Palette.Hex("#EEF5FB"));
            P(winterDecor.transform, PrimitiveType.Cube, V(w * 0.38f, h * 0.16f, d / 2 - 0.06f), V(0.08f, h * 0.3f, 0.04f), Palette.Hex("#CFE8F6"), V(0, 0, 12), 0.2f);
            for (int i = 0; i < 4; i++)
                P(winterDecor.transform, PrimitiveType.Sphere, V((-0.35f + i * 0.22f) * w, h * (0.65f + 0.07f * (i % 2)), d / 2 - 0.01f), V(0.045f, 0.045f, 0.015f), Palette.Hex("#FFFFFF"));
            snow = MakeSnow(root, w, h, d);

            // Lectern stands beside the shell, clear of the front approach.
            float plaqueX = w / 2 + 0.65f;
            P(root, PrimitiveType.Cube, V(plaqueX, -0.44f, -d / 2), V(0.09f, 0.82f, 0.09f), brass);
            P(root, PrimitiveType.Cube, V(plaqueX, -0.02f, -d / 2), V(1.5f, 0.06f, 0.8f), wood, V(20, 0, 0));
            P(root, PrimitiveType.Cube, V(plaqueX, 0.018f, -d / 2 - 0.012f), V(1.4f, 0.008f, 0.7f), Palette.Hex("#F3E4C6"), V(20, 0, 0), glow: 0.2f);
            var text = new GameObject("Name");
            text.transform.SetParent(root, false);
            text.transform.localPosition = V(plaqueX, 0.035f, -d / 2 - 0.02f);
            text.transform.localEulerAngles = V(70, 0, 0);
            label = text.AddComponent<TextMesh>();
            label.font = UIKit.Font;
            var textShader = Shader.Find("Sprites/Default");
            labelMaterial = textShader ? new Material(textShader) : new Material(UIKit.Font.material);
            labelMaterial.mainTexture = UIKit.Font.material.mainTexture;
            label.GetComponent<MeshRenderer>().sharedMaterial = labelMaterial;
            Font.textureRebuilt += RefreshFontTexture;
            label.fontSize = 48; label.characterSize = 0.032f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = Palette.Hex("#211C1B");

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = V(0, (h - StandHeight) / 2, 0);
            col.size = V(w + 0.3f, h + StandHeight + 0.2f, d + 0.3f);
        }

        static void RoundedCorner(Transform parent, float x, float y, float z, float inwardX, float inwardY, Color color)
        {
            const int segments = 8;
            const float radius = 0.23f;
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            vertices[0] = V(x, y, z);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 0.5f / segments;
                vertices[i + 1] = V(x + inwardX * radius * (1 - Mathf.Cos(a)), y + inwardY * radius * (1 - Mathf.Sin(a)), z);
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = inwardX * inwardY > 0 ? i + 1 : i + 2;
                triangles[i * 3 + 2] = inwardX * inwardY > 0 ? i + 2 : i + 1;
            }
            var go = new GameObject("RoundedCorner");
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "Rounded window corner", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Mats.Lit(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void RefreshFontTexture(Font font)
        {
            if (labelMaterial && font == UIKit.Font) labelMaterial.mainTexture = font.material.mainTexture;
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= RefreshFontTexture;
            if (labelMaterial) Kill(labelMaterial);
        }

        public void SetWalkPresentation(bool walking)
        {
            if (canopy) canopy.SetActive(walking);
        }

        static ParticleSystem MakeSnow(Transform root, float w, float h, float d)
        {
            var go = new GameObject("Snow");
            go.transform.SetParent(root, false);
            go.transform.localPosition = V(0, h * 0.95f, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = h / 0.08f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 80;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 6f * w;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = V(w * 0.95f, 0.01f, d * 0.9f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.08f, -0.08f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.Particle();
            return ps;
        }

        public void ApplyTheme(string themeId)
        {
            bool winter = themeId == "winter";
            backTop.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#F3F7FB" : tankId == "tank_c" ? "#075A9B" : tankId == "tank_b" ? "#82B9B5" : "#26C9C3"), 0.8f);
            backBottom.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#DCE9F3" : tankId == "tank_c" ? "#098AC4" : tankId == "tank_b" ? "#9BCAC0" : "#65E5CF"), 0.8f);
            floor.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#FAFCFE" : "#EBD8B0"));
            water.sharedMaterial = Mats.Glass(winter ? new Color(0.85f, 0.93f, 1f, 0.14f) : tankId == "tank_b" ? new Color(0.78f, 0.93f, 0.92f, 0.05f) : new Color(0.62f, 0.86f, 0.97f, 0.16f));
            winterDecor.SetActive(winter);
            oceanDecor.SetActive(!winter);
            if (winter && !snow.isPlaying) snow.Play();
            if (!winter && snow.isPlaying) snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void ShowSaved(Game game)
        {
            tank = game.FindTank(tankId);
            Show(tank.placements, tank.themeId, false, game);
            shownRevision = tank.revision;
        }

        public void Show(IList<Placement> placements, string themeId, bool editing, Game game)
        {
            foreach (var v in visuals.Values) Kill(v);
            visuals.Clear();
            foreach (var p in placements)
            {
                var item = game.FindItem(p.itemId);
                var t = item == null ? null : game.Catalog.Get(item.templateId);
                if (t == null) continue;
                var go = ItemVisuals.Build(t, item.appearance, p.scale);
                go.transform.SetParent(items, false);
                go.transform.localPosition = p.position;
                go.transform.localEulerAngles = p.rotationEuler;
                go.AddComponent<ItemTag>().itemId = p.itemId;
                if (!editing && t.animationProfile != "static")
                    go.AddComponent<CreatureMotion>().Setup(t.animationProfile, inner, Game.Radius(t, item, p));
                visuals[p.itemId] = go;
            }
            label.text = tank.name;
            ApplyTheme(themeId);
        }

        // Closest flat distance from a ground point to the front edge, or infinity when standing behind the tank.
        public float FrontDistance(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint);
            float front = -inner.z / 2 - 0.15f;
            if (local.z > front + 0.2f) return float.PositiveInfinity;
            float dx = Mathf.Max(0, Mathf.Abs(local.x) - inner.x / 2);
            return new Vector2(dx, local.z - front).magnitude;
        }
    }
}
