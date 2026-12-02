using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // The central hall (PRD §3.1, §9.1 MVP): three tanks, a walkable character and a following camera.
    public sealed class AquariumWorld : MonoBehaviour
    {
        public enum Mode { Walk, Observe, Edit }

        public Mode CurrentMode { get; private set; }
        public Camera Cam { get; private set; }
        public PlayerController Player { get; private set; }
        public TankEditor Editor { get; private set; }
        public TankView Focus { get; private set; }
        public TankView Nearby { get; private set; }
        public readonly List<TankView> Tanks = new List<TankView>();
        public bool InputLocked;
        public event Action ModeChanged;

        // Ground positions of tank_a, tank_b, tank_c; fronts face the camera (-z).
        static readonly Dictionary<string, Vector3> TankSpots = new Dictionary<string, Vector3>
        {
            { "tank_a", new Vector3(-3.7f, 0, 7.2f) },
            { "tank_b", new Vector3(3.3f, 0, 7.1f) },
            { "tank_c", new Vector3(-3.4f, 0, 0.6f) },
        };
        static readonly Vector3 WalkOffset = new Vector3(0, 11f, -9.5f);

        Game game;
        Vector3 camVelocity;

        public void Init(Game game)
        {
            this.game = game;
            BuildLighting();
            BuildRoom();
            int extra = 0;
            foreach (var tank in game.Data.tanks)
            {
                var spot = TankSpots.TryGetValue(tank.id, out var s) ? s : new Vector3(3.5f, 0, -3.5f + 3 * extra++);
                var view = TankView.Create(tank, transform, spot);
                view.ShowSaved(game);
                Tanks.Add(view);
            }
            Player = PlayerController.Create(transform, new Vector3(0, 0, -1.5f));

            Cam = new GameObject("Main Camera").AddComponent<Camera>();
            Cam.tag = "MainCamera";
            Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Palette.Hex("#F3E6D6");
            Cam.fieldOfView = 50f;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 80f;
            Cam.transform.position = Player.transform.position + WalkOffset;
            Cam.transform.LookAt(Player.transform.position);

            Editor = gameObject.AddComponent<TankEditor>();
            Editor.Init(game, this);
            game.Changed += RefreshTanks;
        }

        void RefreshTanks()
        {
            foreach (var view in Tanks)
            {
                if (CurrentMode == Mode.Edit && view == Focus) continue; // the editor owns that view until it closes
                var t = game.FindTank(view.tankId);
                if (t != view.tank || t.revision != view.shownRevision) view.ShowSaved(game);
            }
        }

        void BuildLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Hex("#FFF1DC");
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0);
            sun.transform.SetParent(transform, true);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("#F2EBE3");
            RenderSettings.ambientEquatorColor = Palette.Hex("#D9CFC4");
            RenderSettings.ambientGroundColor = Palette.Hex("#A8988A");
        }

        void BuildRoom()
        {
            var room = new GameObject("Hall").transform;
            room.SetParent(transform, false);
            Color woodA = Palette.Hex("#E9D3B0"), woodB = Palette.Hex("#E0C7A0"), trim = Palette.Hex("#B98A5E");

            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    P(room, PrimitiveType.Cube, V(x * 2, -0.05f, z * 2 + 1), V(2f, 0.1f, 2f), (x + z) % 2 == 0 ? woodA : woodB, solid: true);
            P(room, PrimitiveType.Cube, V(0, -0.16f, -6f), V(60f, 0.1f, 40f), Palette.Hex("#DCC29C")); // apron so the view never ends in a void

            // walls: back mint, sides peach, wainscot in wood; no front wall so the camera can see in
            P(room, PrimitiveType.Cube, V(0, 1.7f, 8.15f), V(14.6f, 3.4f, 0.3f), Palette.Hex("#CFE7DF"), solid: true);
            P(room, PrimitiveType.Cube, V(0, 0.5f, 7.98f), V(14.6f, 1f, 0.06f), trim);
            // Layered painted mouldings and inset panels give the hall a small, handmade scale.
            var cream = Palette.Hex("#F8EBDD");
            P(room, PrimitiveType.Cube, V(0, 1.06f, 7.90f), V(14.2f, 0.12f, 0.12f), cream);
            P(room, PrimitiveType.Cube, V(0, 3.22f, 7.92f), V(14.2f, 0.18f, 0.14f), cream);
            for (int i = -3; i <= 3; i++)
            {
                P(room, PrimitiveType.Cube, V(i * 1.8f, 0.52f, 7.91f), V(1.55f, 0.68f, 0.06f), Palette.Hex("#D3A77D"));
                P(room, PrimitiveType.Cube, V(i * 1.8f, 0.52f, 7.86f), V(1.36f, 0.50f, 0.04f), trim);
            }
            foreach (var s in new[] { -1f, 1f })
            {
                P(room, PrimitiveType.Cube, V(s * 7.15f, 1.7f, 1f), V(0.3f, 3.4f, 14.3f), Palette.Hex("#F3DCCB"), solid: true);
                P(room, PrimitiveType.Cube, V(s * 6.98f, 0.5f, 1f), V(0.06f, 1f, 14.3f), trim);
                P(room, PrimitiveType.Cube, V(s * 6.90f, 1.06f, 1f), V(0.12f, 0.12f, 14.1f), cream);
                P(room, PrimitiveType.Cube, V(s * 6.90f, 3.22f, 1f), V(0.12f, 0.18f, 14.1f), cream);
                foreach (var z in new[] { 7.7f, 2.5f, -3f })
                    P(room, PrimitiveType.Cylinder, V(s * 6.75f, 1.7f, z), V(0.4f, 1.7f, 0.4f), Palette.Hex("#C99B6D"), solid: true, shadows: true);
                // potted plants
                var pot = V(s * 5.9f, 0, -5.2f);
                P(room, PrimitiveType.Cylinder, pot + V(0, 0.25f, 0), V(0.6f, 0.25f, 0.6f), Palette.Hex("#D98E6A"), solid: true, shadows: true);
                P(room, PrimitiveType.Sphere, pot + V(0, 0.85f, 0), V(0.95f, 0.9f, 0.95f), Palette.Hex("#8DBF7A"), shadows: true);
                P(room, PrimitiveType.Sphere, pot + V(0.15f, 1.25f, 0.05f), V(0.6f, 0.6f, 0.6f), Palette.Hex("#A3D08F"));
                foreach (var d in new[] { -1f, 1f })
                    P(room, PrimitiveType.Sphere, pot + V(d * 0.43f, 1.05f, 0), V(0.58f, 0.82f, 0.38f), Palette.Hex("#9ACBA0"), V(0, 0, -d * 35));
            }
            // invisible front boundary
            var front = new GameObject("FrontBoundary").AddComponent<BoxCollider>();
            front.transform.SetParent(room, false);
            front.center = V(0, 1, -6.3f);
            front.size = V(14f, 2f, 0.4f);

            // bench in the middle of the hall
            P(room, PrimitiveType.Cube, V(0.2f, 0.45f, 3.6f), V(1.9f, 0.12f, 0.55f), trim, solid: true, shadows: true);
            foreach (var s in new[] { -1f, 1f }) P(room, PrimitiveType.Cube, V(0.2f + s * 0.75f, 0.2f, 3.6f), V(0.12f, 0.4f, 0.45f), trim);

            // tunnel entrance (PRD §9.2, Phase 2): an arch with a sign, not walkable yet
            var arch = V(3.6f, 0, 0.9f);
            foreach (var s in new[] { -1f, 1f }) P(room, PrimitiveType.Cube, arch + V(s * 1.1f, 1.3f, 0), V(0.4f, 2.6f, 0.5f), Palette.Hex("#F6F0E4"), solid: true, shadows: true);
            P(room, PrimitiveType.Cube, arch + V(0, 2.75f, 0), V(2.7f, 0.4f, 0.55f), Palette.Hex("#F6F0E4"), solid: true);
            P(room, PrimitiveType.Cube, arch + V(0, 1.3f, 0.1f), V(1.8f, 2.6f, 0.1f), Palette.Hex("#3D7FA6"), glow: 0.25f, solid: true);
            for (int i = 0; i < 4; i++)
                P(room, PrimitiveType.Sphere, arch + V(-0.5f + i * 0.33f, 0.6f + (i % 2) * 0.9f, 0.02f), S(0.12f), Palette.Hex("#BFE7FA"), glow: 0.6f);
            var sign = new GameObject("TunnelSign").AddComponent<TextMesh>();
            sign.transform.SetParent(room, false);
            sign.transform.localPosition = arch + V(0, 2.75f, -0.3f);
            sign.font = UIKit.Font;
            sign.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Font.material;
            sign.text = "해저 터널 · 준비 중";
            sign.fontSize = 48;
            sign.characterSize = 0.035f;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.color = UIKit.Ink;
        }

        void Update()
        {
            Player.inputEnabled = CurrentMode == Mode.Walk && !InputLocked;
            Nearby = CurrentMode == Mode.Walk ? FindNearby() : null;
            if (CurrentMode == Mode.Walk && !InputLocked && Nearby && Input.GetMouseButtonDown(0) && !UIKit.PointerOverUI()
                && Physics.Raycast(Cam.ScreenPointToRay(Input.mousePosition), out var hit, 100f, ~(1 << ItemVisuals.ItemLayer))
                && hit.collider.GetComponent<TankView>() == Nearby)
                Observe(Nearby);
        }

        TankView FindNearby()
        {
            TankView best = null;
            float bestDistance = 1.6f;
            foreach (var t in Tanks)
            {
                float d = t.FrontDistance(Player.transform.position);
                if (d < bestDistance) { best = t; bestDistance = d; }
            }
            return best;
        }

        void LateUpdate()
        {
            Vector3 pos, look;
            if (CurrentMode == Mode.Walk || !Focus)
            {
                var p = Player.transform.position;
                pos = p + WalkOffset;
                look = p + V(0, 0.5f, 2.2f);
            }
            else FocusPose(Focus, CurrentMode == Mode.Edit, out pos, out look);
            var cam = Cam.transform;
            cam.position = Vector3.SmoothDamp(cam.position, pos, ref camVelocity, 0.28f);
            cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(look - pos), 1 - Mathf.Exp(-8f * Time.deltaTime));
        }

        // Frames the whole tank on a portrait screen; edit mode looks down more so the floor is easy to drag on.
        void FocusPose(TankView t, bool edit, out Vector3 pos, out Vector3 look)
        {
            var inner = t.inner;
            float halfV = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad), halfH = halfV * Cam.aspect;
            float dist = Mathf.Max((inner.x / 2 + 0.2f) / halfH, (inner.y / 2 + 0.3f) / halfV) + inner.z / 2;
            var center = t.transform.TransformPoint(V(0, inner.y / 2, 0));
            look = center + Vector3.down * inner.y * (edit ? 0.75f : 0.1f);
            pos = center + t.transform.rotation * V(0, dist * (edit ? 0.55f : 0.12f), -dist);
        }

        public void Observe(TankView t)
        {
            Focus = t;
            Set(Mode.Observe);
        }

        public void BeginEdit()
        {
            if (!Focus) return;
            Editor.Begin(Focus);
            Set(Mode.Edit);
        }

        public void EndEdit()
        {
            Editor.End();
            Set(Mode.Observe);
        }

        public void ExitToWalk()
        {
            if (CurrentMode == Mode.Edit) Editor.End();
            Focus = null;
            Set(Mode.Walk);
        }

        public TankView ViewOf(string tankId) => Tanks.Find(t => t.tankId == tankId);

        void Set(Mode m)
        {
            CurrentMode = m;
            Player.gameObject.SetActive(m == Mode.Walk); // the character stands right in front of the glass, so hide it while looking in
            ModeChanged?.Invoke();
        }
    }

    public sealed class PlayerController : MonoBehaviour
    {
        const float Speed = 3.2f, Accel = 14f;
        public bool inputEnabled = true;
        public Joystick joystick;
        CharacterController body;
        Transform model, armL, armR;
        Vector3 velocity;
        float walkPhase;

        // A round 2~3-head-tall placeholder character (PRD §14).
        public static PlayerController Create(Transform parent, Vector3 position)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var p = go.AddComponent<PlayerController>();
            p.body = go.AddComponent<CharacterController>();
            p.body.height = 1.2f;
            p.body.radius = 0.32f;
            p.body.center = V(0, 0.6f, 0);
            var m = new GameObject("Model").transform;
            m.SetParent(go.transform, false);
            p.model = m;
            Color skin = Palette.Hex("#F6D7BE"), hair = Palette.Hex("#6B4A3A"), shirt = Palette.Hex("#8CC7E8"), pants = Palette.Hex("#F2E3C9");
            P(m, PrimitiveType.Capsule, V(0, 0.42f, 0), V(0.52f, 0.3f, 0.46f), shirt, shadows: true);
            foreach (var s in new[] { -1f, 1f }) P(m, PrimitiveType.Capsule, V(s * 0.12f, 0.12f, 0), V(0.17f, 0.12f, 0.17f), pants, shadows: true);
            p.armL = P(m, PrimitiveType.Capsule, V(-0.3f, 0.45f, 0), V(0.13f, 0.16f, 0.13f), shirt, V(0, 0, 20));
            p.armR = P(m, PrimitiveType.Capsule, V(0.3f, 0.45f, 0), V(0.13f, 0.16f, 0.13f), shirt, V(0, 0, -20));
            // A little satchel and shoes remain readable from the overhead walking camera.
            P(m, PrimitiveType.Sphere, V(0, 0.43f, -0.24f), V(0.35f, 0.34f, 0.14f), Palette.Hex("#E4B58E"));
            P(m, PrimitiveType.Cube, V(0, 0.48f, -0.32f), V(0.25f, 0.06f, 0.025f), Palette.Hex("#F5D8B1"));
            foreach (var s in new[] { -1f, 1f })
                P(m, PrimitiveType.Sphere, V(s * 0.12f, 0.08f, 0.05f), V(0.19f, 0.12f, 0.25f), Palette.Hex("#B68162"));
            P(m, PrimitiveType.Sphere, V(0, 0.98f, 0), S(0.64f), skin, shadows: true);
            P(m, PrimitiveType.Sphere, V(0, 1.08f, -0.05f), V(0.68f, 0.52f, 0.64f), hair);
            P(m, PrimitiveType.Sphere, V(0, 1.15f, 0.16f), V(0.52f, 0.2f, 0.32f), hair);
            P(m, PrimitiveType.Sphere, V(-0.15f, 1.22f, -0.10f), V(0.2f, 0.12f, 0.18f), Palette.Hex("#8A6250"));
            foreach (var s in new[] { -1f, 1f })
            {
                P(m, PrimitiveType.Sphere, V(s * 0.11f, 0.97f, 0.29f), V(0.07f, 0.1f, 0.05f), Shapes.Dark);
                P(m, PrimitiveType.Sphere, V(s * 0.19f, 0.89f, 0.26f), V(0.09f, 0.05f, 0.04f), Palette.Hex("#F4A7A0"));
            }
            return p;
        }

        void Update()
        {
            var input = Vector2.zero;
            if (inputEnabled)
            {
                if (joystick) input = joystick.Value;
                var keys = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (keys.sqrMagnitude > input.sqrMagnitude) input = Vector2.ClampMagnitude(keys, 1f);
            }
            velocity = Vector3.MoveTowards(velocity, new Vector3(input.x, 0, input.y) * Speed, Accel * Time.deltaTime);
            body.Move((velocity + Vector3.down * 2f) * Time.deltaTime); // light gravity keeps it grounded
            float speed = velocity.magnitude, amount = Mathf.Clamp01(speed / Speed);
            if (speed > 0.05f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(velocity), 600f * Time.deltaTime);
            // procedural walk until there is an Animator: bob and arm swing scale with speed
            walkPhase += Time.deltaTime * (5f + speed * 3f);
            model.localPosition = V(0, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * amount, 0);
            model.localScale = V(1, 1 + Mathf.Sin(Time.time * 2f) * 0.012f * (1 - amount), 1);
            armL.localEulerAngles = V(Mathf.Sin(walkPhase) * 35f * amount, 0, 20);
            armR.localEulerAngles = V(-Mathf.Sin(walkPhase) * 35f * amount, 0, -20);
        }
    }
}
