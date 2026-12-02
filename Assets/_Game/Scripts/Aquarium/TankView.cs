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
            var wood = Palette.Hex("#B98A5E");
            var frame = Palette.Hex("#F6F0E4");

            P(root, PrimitiveType.Cube, V(0, -StandHeight / 2 - 0.06f, 0), V(w + 0.3f, StandHeight, d + 0.3f), wood, shadows: true);
            P(root, PrimitiveType.Cube, V(0, -0.1f, -d / 2 - 0.16f), V(w + 0.32f, 0.08f, 0.04f), frame);
            floor = P(root, PrimitiveType.Cube, V(0, -0.06f, 0), V(w, 0.12f, d), Color.white).GetComponent<Renderer>();
            backBottom = P(root, PrimitiveType.Cube, V(0, h * 0.3f, d / 2 + 0.03f), V(w, h * 0.6f, 0.04f), Color.white).GetComponent<Renderer>();
            backTop = P(root, PrimitiveType.Cube, V(0, h * 0.8f, d / 2 + 0.03f), V(w, h * 0.4f, 0.04f), Color.white).GetComponent<Renderer>();
            water = P(root, PrimitiveType.Cube, V(0, h * 0.47f, 0), V(w - 0.01f, h * 0.94f, d - 0.01f), Color.white, glass: true).GetComponent<Renderer>();

            foreach (var sx in new[] { -1f, 1f })
            {
                foreach (var sz in new[] { -1f, 1f }) P(root, PrimitiveType.Cube, V(sx * w / 2, h / 2, sz * d / 2), V(0.06f, h + 0.08f, 0.06f), frame);
                P(root, PrimitiveType.Cube, V(sx * w / 2, h + 0.04f, 0), V(0.06f, 0.06f, d), frame);
                P(root, PrimitiveType.Cube, V(0, h + 0.04f, sx * d / 2), V(w + 0.06f, 0.06f, 0.06f), frame);
            }
            P(root, PrimitiveType.Cube, V(0, 0.02f, -d / 2), V(w + 0.06f, 0.08f, 0.06f), frame);
            P(root, PrimitiveType.Cube, V(0, h + 0.09f, 0), V(w * 0.8f, 0.04f, d * 0.5f), new Color(1f, 0.97f, 0.88f), glow: 0.8f);
            // Thin glints sit at the edges, leaving the viewing area and item picking clear.
            foreach (var side in new[] { -1f, 1f })
            {
                P(root, PrimitiveType.Cube, V(side * (w / 2 - 0.08f), h * 0.64f, -d / 2 - 0.01f), V(0.025f, h * 0.42f, 0.012f), Palette.Hex("#E7F7F5"));
                P(root, PrimitiveType.Sphere, V(side * (w / 2 - 0.12f), h * 0.91f, -d / 2 - 0.02f), V(0.07f, 0.07f, 0.025f), Palette.Hex("#FFFFFF"));
            }
            P(root, PrimitiveType.Cube, V(0, h * 0.93f, -d / 2 - 0.01f), V(w * 0.91f, 0.018f, 0.012f), Palette.Hex("#D8F2F3"));

            items = new GameObject("Items").transform;
            items.SetParent(root, false);

            // Quiet underwater bands create depth without covering creatures.
            oceanDecor = new GameObject("OceanDecor");
            oceanDecor.transform.SetParent(root, false);
            for (int i = 0; i < 5; i++)
            {
                float x = (-0.38f + i * 0.19f) * w;
                P(oceanDecor.transform, PrimitiveType.Sphere, V(x + w * 0.06f, h * (0.64f + 0.05f * (i % 2)), d / 2 - 0.01f), V(0.035f, 0.035f, 0.015f), Palette.Hex("#D2EFF2"));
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

            var plaque = P(root, PrimitiveType.Cube, V(0, -0.32f, -d / 2 - 0.17f), V(Mathf.Min(1.1f, w * 0.75f), 0.22f, 0.02f), Palette.Hex("#FFF8EC"));
            var text = new GameObject("Name");
            text.transform.SetParent(root, false);
            text.transform.localPosition = plaque.localPosition + V(0, 0, -0.02f);
            label = text.AddComponent<TextMesh>();
            label.font = UIKit.Font;
            label.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Font.material;
            label.fontSize = 48;
            label.characterSize = 0.022f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = UIKit.Ink;

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = V(0, (h - StandHeight) / 2, 0);
            col.size = V(w + 0.3f, h + StandHeight + 0.2f, d + 0.3f);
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
            backTop.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#F3F7FB" : "#A8DDF0"));
            backBottom.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#DCE9F3" : "#6FB7D8"));
            floor.sharedMaterial = Mats.Lit(Palette.Hex(winter ? "#FAFCFE" : "#EBD8B0"));
            water.sharedMaterial = Mats.Glass(winter ? new Color(0.85f, 0.93f, 1f, 0.14f) : new Color(0.62f, 0.86f, 0.97f, 0.16f));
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
