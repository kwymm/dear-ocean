using System.Collections.Generic;
using UnityEngine;
using static DearOcean.Shapes;

namespace DearOcean
{
    // One tank in the hall, standing free (TankShell). Local frame: origin is the centre of the tank floor, the front faces -z.
    public sealed class TankView : MonoBehaviour
    {
        public const float StandHeight = 0.5f; // low, as in the picked terrace picture
        public string tankId;
        public Tank tank;
        public Vector3 inner;
        public string shape; // drum, box or curve (Floor1, TankShell.Outline)
        public Transform items;
        public int shownRevision = -1;
        public readonly Dictionary<string, GameObject> visuals = new Dictionary<string, GameObject>();

        Renderer back, floor, water;
        GameObject winterDecor, oceanDecor;
        ParticleSystem snow, bubbles;
        TextMesh label;
        GameObject styleShell;
        string shownStyle, shownTheme;
        Material labelMaterial;

        public static TankView Create(Tank tank, Transform parent, Vector3 groundPosition, float yaw)
        {
            var go = new GameObject("Tank " + tank.id);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(groundPosition + Vector3.up * (StandHeight + 0.06f), Quaternion.Euler(0, yaw, 0));
            var v = go.AddComponent<TankView>();
            v.tankId = tank.id;
            v.tank = tank;
            v.inner = TankSpecs.Inner(tank.sizeId);
            v.shape = Floor1.ShapeOf(tank);
            v.Build();
            return v;
        }

        void Build()
        {
            float w = inner.x, h = inner.y, d = inner.z;
            var root = transform;
            bool island = tankId == "tank_b", panorama = tankId == "tank_c";
            ApplyStyle(tank.styleId);

            var sand = new GameObject("Floor");
            sand.transform.SetParent(root, false);
            sand.AddComponent<MeshFilter>().sharedMesh = TankShell.FloorMesh(inner, shape);
            floor = sand.AddComponent<MeshRenderer>();
            var glow = new GameObject("Water");
            glow.transform.SetParent(root, false);
            glow.AddComponent<MeshFilter>().sharedMesh = TankShell.WaterMesh(inner, shape);
            back = glow.AddComponent<MeshRenderer>();
            if (shape == "box") water = P(root, PrimitiveType.Quad, V(0, h / 2, -d / 2 - 0.01f), V(w, h, 1), Color.white, glass: true).GetComponent<Renderer>();
            bubbles = WaterLook.Build(root, w, h, d, TankShell.SurfaceMesh(TankShell.Outline(shape, inner, 0f), 0.006f));

            items = new GameObject("Items").transform;
            items.SetParent(root, false);

            oceanDecor = new GameObject("OceanDecor");
            oceanDecor.transform.SetParent(root, false);
            if (island)
                P(oceanDecor.transform, PrimitiveType.Cube, V(0, h * 0.94f, d / 2 - 0.005f), V(w, h * 0.08f, 0.015f), Palette.Hex("#B8EDE1"), glow: 0.3f);
            if (panorama) // light shafts; the dark rock silhouettes of the old wall tank read as a board in a glass one
            {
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

            // On the name card over the window
            var text = new GameObject("Name");
            text.transform.SetParent(root, false);
            text.transform.localPosition = TankShell.LabelAt(inner, shape);
            label = text.AddComponent<TextMesh>();
            label.font = UIKit.Font;
            var textShader = Shader.Find("Sprites/Default");
            labelMaterial = textShader ? new Material(textShader) : new Material(UIKit.Font.material);
            labelMaterial.mainTexture = UIKit.Font.material.mainTexture;
            label.GetComponent<MeshRenderer>().sharedMaterial = labelMaterial;
            Font.textureRebuilt += RefreshFontTexture;
            label.fontSize = 48; label.characterSize = 0.026f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = Palette.Hex("#211C1B");

            var col = gameObject.AddComponent<BoxCollider>();
            var half = TankShell.Half(inner, shape);
            col.center = V(0, (h - StandHeight) / 2, 0);
            col.size = V(2 * half.x, h + StandHeight + 0.2f, 2 * half.y); // the stand too
        }

        public void ApplyStyle(string styleId)
        {
            styleId = TankStyles.Resolve(styleId);
            if (styleShell && shownStyle == styleId) return;
            if (styleShell) { styleShell.SetActive(false); Kill(styleShell); }
            shownStyle = styleId;
            styleShell = new GameObject("StaticShell " + styleId);
            styleShell.transform.SetParent(transform, false);
            TankShell.Build(styleShell.transform, inner, styleId, shape);
            StaticBatchingUtility.Combine(styleShell);
            if (back) ApplyTheme(shownTheme);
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
            shownTheme = themeId;
            bool winter = themeId == "winter";
            // pale at the surface, deep at the bottom (map mockup 2-1); winter water is still, without caustics or beams
            back.sharedMaterial = WaterLook.Back(
                Palette.Hex(winter ? "#F3F7FB" : tankId == "tank_c" ? "#46A6EC" : tankId == "tank_b" ? "#BDF0F5" : "#8FE3F7"),
                Palette.Hex(winter ? "#DCE9F3" : tankId == "tank_c" ? "#0B4F9E" : tankId == "tank_b" ? "#4FB3D3" : "#2F8FDB"), winter);
            floor.sharedMaterial = Mats.Lit(winter ? Palette.Hex("#FAFCFE") : WaterLook.UnderWater(Palette.Hex("#EBD8B0")));
            if (water) // clear face-on, a sheen toward the edges; the shell's glass behind it gives the colour from afar
            {
                water.sharedMaterial = Mats.TankGlass(new Color(0.93f, 0.98f, 1f, 0.03f));
                water.sharedMaterial.SetColor("_FarTint", new Color(0.93f, 0.98f, 1f, 0f));
            }
            winterDecor.SetActive(winter);
            oceanDecor.SetActive(!winter);
            if (winter && !snow.isPlaying) snow.Play();
            if (!winter && snow.isPlaying) snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!winter && !bubbles.isPlaying) bubbles.Play();
            if (winter && bubbles.isPlaying) bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void ShowSaved(Game game)
        {
            tank = game.FindTank(tankId);
            ApplyStyle(tank.styleId);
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
