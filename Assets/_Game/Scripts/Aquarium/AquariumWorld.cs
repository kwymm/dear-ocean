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
            { "tank_a", new Vector3(-3.6f, 0, 7.45f) },
            { "tank_b", new Vector3(2.5f, 0, 3.2f) },
            { "tank_c", new Vector3(-3.5f, 0, 1.8f) },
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
            Player = PlayerController.Create(transform, new Vector3(0, 0, -1.5f), game.Data.settings.character);

            Cam = new GameObject("Main Camera").AddComponent<Camera>();
            Cam.tag = "MainCamera";
            Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Palette.Hex("#211B1A");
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
            sun.intensity = 0.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0);
            sun.transform.SetParent(transform, true);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("#9A8778");
            RenderSettings.ambientEquatorColor = Palette.Hex("#746053");
            RenderSettings.ambientGroundColor = Palette.Hex("#483B33");
        }

        void BuildRoom()
        {
            var room = new GameObject("Hall").transform;
            room.SetParent(transform, false);
            var wall = Palette.Hex("#302725");
            var dark = Palette.Hex("#211C1B");
            var wood = Palette.Hex("#50372B");
            var brass = Palette.Hex("#B28B52");
            var boards = new[] { Palette.Hex("#50372B"), Palette.Hex("#583C2E"), Palette.Hex("#493229") };
            // Long parallel boards with narrow seams; the invisible slab provides collision.
            P(room, PrimitiveType.Cube, V(0, -0.12f, 1), V(14, 0.2f, 14), dark, solid: true);
            for (int i = 0; i < 28; i++)
                P(room, PrimitiveType.Cube, V(-6.75f + i * 0.5f, -0.012f, 1), V(0.49f, 0.025f, 14), boards[i % 3]);
            P(room, PrimitiveType.Cube, V(0, -0.18f, -5), V(60, 0.1f, 40), dark);
            P(room, PrimitiveType.Cube, V(0, 1.8f, 8.2f), V(14.5f, 3.6f, 0.3f), wall, solid: true);
            P(room, PrimitiveType.Cube, V(0, 0.22f, 8.02f), V(14.2f, 0.44f, 0.08f), dark);
            P(room, PrimitiveType.Cube, V(0, 1.05f, 7.99f), V(14.2f, 0.12f, 0.13f), wood);
            P(room, PrimitiveType.Cube, V(0, 3.42f, 7.75f), V(14.2f, 0.38f, 0.8f), dark);
            // Repeating warm framed panels and sconces break up the back wall from above.
            foreach (float x in new[] { -6f, -1.5f, 1.5f, 6f })
            {
                P(room, PrimitiveType.Cube, V(x, 2.35f, 8.01f), V(1.15f, 1.2f, 0.07f), wood);
                P(room, PrimitiveType.Cube, V(x, 2.35f, 7.96f), V(0.98f, 1.03f, 0.04f), dark);
                P(room, PrimitiveType.Cube, V(x, 2.35f, 7.91f), V(0.12f, 0.5f, 0.05f), brass);
                P(room, PrimitiveType.Cube, V(x, 2.55f, 7.87f), V(0.22f, 0.18f, 0.04f), Palette.Hex("#FFE0A0"), glow: 1.2f);
            }
            P(room, PrimitiveType.Cube, V(0, 1.13f, 7.9f), V(14.1f, 0.025f, 0.025f), brass);
            foreach (float side in new[] { -1f, 1f })
            {
                P(room, PrimitiveType.Cube, V(side * 7.1f, 1.8f, 1), V(0.3f, 3.6f, 14.2f), wall, solid: true);
                P(room, PrimitiveType.Cube, V(side * 6.92f, 0.22f, 1), V(0.08f, 0.44f, 14), dark);
                P(room, PrimitiveType.Cube, V(side * 6.89f, 1.05f, 1), V(0.13f, 0.12f, 14), wood);
                var pot = V(side * 6.15f, 0, -5.1f);
                P(room, PrimitiveType.Cylinder, pot + V(0, 0.25f, 0), V(0.55f, 0.25f, 0.55f), wood, solid: true);
                for (int i = 0; i < 5; i++)
                    P(room, PrimitiveType.Capsule, pot + V((i - 2) * 0.12f, 0.85f + (i % 2) * 0.15f, 0), V(0.17f, 0.42f, 0.09f), Palette.Hex("#405647"), V(0, i * 35, (i - 2) * -15));
            }
            var front = new GameObject("FrontBoundary").AddComponent<BoxCollider>();
            front.transform.SetParent(room, false); front.center = V(0, 1, -6.3f); front.size = V(14, 2, 0.4f);
            // Bench and ventilation grilles stay away from the central approach.
            P(room, PrimitiveType.Cube, V(0.1f, 0.45f, 5.7f), V(1.7f, 0.12f, 0.48f), wood, solid: true, shadows: true);
            foreach (float side in new[] { -1f, 1f }) P(room, PrimitiveType.Cube, V(0.1f + side * 0.65f, 0.22f, 5.7f), V(0.12f, 0.44f, 0.4f), dark);
            foreach (float x in new[] { -5.6f, 5.6f })
                for (int i = 0; i < 5; i++) P(room, PrimitiveType.Cube, V(x + i * 0.08f, 0.012f, -2.8f), V(0.035f, 0.01f, 0.6f), dark);
            // Decorative stair and upper landing, deliberately outside the walking route.
            for (int i = 0; i < 7; i++)
                P(room, PrimitiveType.Cube, V(5.9f, 0.12f + i * 0.18f, 5.9f - i * 0.34f), V(1.2f, 0.24f + i * 0.36f, 0.36f), wood);
            P(room, PrimitiveType.Cube, V(5.9f, 1.48f, 6.9f), V(2, 0.16f, 1.8f), wood);
            var stairBlock = new GameObject("StairBoundary").AddComponent<BoxCollider>(); // the steps themselves have no colliders
            stairBlock.transform.SetParent(room, false); stairBlock.center = V(5.9f, 1, 5.75f); stairBlock.size = V(2.1f, 2, 4.3f);
            P(room, PrimitiveType.Cube, V(5.2f, 1.65f, 4.9f), V(0.08f, 0.08f, 2.8f), brass, V(27, 0, 0));
            foreach (float z in new[] { 3.9f, 5.0f, 6.1f }) P(room, PrimitiveType.Cube, V(5.2f, 1.1f + (5.0f - z) * 0.5f, z), V(0.07f, 1.1f, 0.07f), brass);
            P(room, PrimitiveType.Cube, V(5.9f, 2.25f, 7.25f), V(2, 0.07f, 0.07f), brass);
            foreach (float x in new[] { 5.1f, 6.7f }) P(room, PrimitiveType.Cube, V(x, 1.85f, 7.25f), V(0.07f, 0.8f, 0.07f), brass);
            var arch = V(4.3f, 0, -1.2f);
            foreach (float side in new[] { -1f, 1f }) P(room, PrimitiveType.Cube, arch + V(side * 1.0f, 1.25f, 0), V(0.35f, 2.5f, 0.45f), wood, solid: true);
            P(room, PrimitiveType.Cube, arch + V(0, 2.6f, 0), V(2.35f, 0.35f, 0.5f), wood, solid: true);
            P(room, PrimitiveType.Cube, arch + V(0, 1.25f, 0.08f), V(1.7f, 2.5f, 0.1f), Palette.Hex("#123746"), solid: true);
            AddPlant(room, V(2.75f, 0, -1.2f), wood);
            AddPlant(room, V(-6.05f, 0, 6.65f), wood);
            var sign = new GameObject("TunnelSign").AddComponent<TextMesh>();
            sign.transform.SetParent(room, false); sign.transform.localPosition = arch + V(0, 2.6f, -0.27f);
            sign.font = UIKit.Font; sign.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Font.material;
            sign.text = "해저 터널 · 준비 중"; sign.fontSize = 48; sign.characterSize = 0.025f;
            sign.anchor = TextAnchor.MiddleCenter; sign.color = Palette.Hex("#E6CF9B");
            StaticBatchingUtility.Combine(room.gameObject);
        }

        static void AddPlant(Transform room, Vector3 pos, Color wood)
        {
            P(room, PrimitiveType.Cylinder, pos + V(0, 0.25f, 0), V(0.64f, 0.25f, 0.64f), wood);
            P(room, PrimitiveType.Cylinder, pos + V(0, 0.58f, 0), V(0.07f, 0.3f, 0.07f), Palette.Hex("#68734A"));
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72f;
                Vector3 direction = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                P(room, PrimitiveType.Cube, pos + V(0, 1.05f, 0) + direction * 0.22f, V(0.21f, 0.8f, 0.07f), Palette.Hex("#667C50"), V(0, angle, (i % 2 == 0 ? 24 : -24)));
            }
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
            foreach (var view in Tanks) view.SetWalkPresentation(m == Mode.Walk || view != Focus);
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
        Animation anim;
        string clip;
        Vector3 velocity;
        float walkPhase;

        // The pipeline character (Resources/Models/player.fbx) when present, else a round 2~3-head-tall placeholder (PRD §14).
        public static PlayerController Create(Transform parent, Vector3 position, string modelId)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var p = go.AddComponent<PlayerController>();
            p.body = go.AddComponent<CharacterController>();
            p.body.height = 1.2f;
            p.body.radius = 0.32f;
            p.body.center = V(0, 0.6f, 0);
            p.SetModel(modelId);
            return p;
        }

        // Swaps the body (settings: character choice); falls back to the default character, then to the placeholder.
        public void SetModel(string modelId)
        {
            if (model) Destroy(model.gameObject);
            var m = model = new GameObject("Model").transform;
            m.SetParent(transform, false);
            anim = null;
            var prefab = ModelLibrary.Get(string.IsNullOrEmpty(modelId) ? Characters.Default : modelId) ?? ModelLibrary.Get(Characters.Default);
            if (prefab)
            {
                anim = ModelLibrary.Attach(prefab, m, 1.3f, true, true, "idle");
                clip = "idle";
                return;
            }
            Color skin = Palette.Hex("#F6D7BE"), hair = Palette.Hex("#6B4A3A"), shirt = Palette.Hex("#8CC7E8"), pants = Palette.Hex("#F2E3C9");
            P(m, PrimitiveType.Capsule, V(0, 0.42f, 0), V(0.52f, 0.3f, 0.46f), shirt, shadows: true);
            foreach (var s in new[] { -1f, 1f }) P(m, PrimitiveType.Capsule, V(s * 0.12f, 0.12f, 0), V(0.17f, 0.12f, 0.17f), pants, shadows: true);
            armL = P(m, PrimitiveType.Capsule, V(-0.3f, 0.45f, 0), V(0.13f, 0.16f, 0.13f), shirt, V(0, 0, 20));
            armR = P(m, PrimitiveType.Capsule, V(0.3f, 0.45f, 0), V(0.13f, 0.16f, 0.13f), shirt, V(0, 0, -20));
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
            if (anim)
            {
                var want = amount > 0.15f ? "walk" : "idle";
                if (want != clip && anim.GetClip(want))
                {
                    anim.CrossFade(want, 0.2f);
                    clip = want;
                }
                if (clip == "walk") anim["walk"].speed = Mathf.Lerp(0.6f, 1.15f, amount); // feet keep pace with the actual speed
                return;
            }
            // placeholder: procedural bob and arm swing scale with speed
            walkPhase += Time.deltaTime * (5f + speed * 3f);
            model.localPosition = V(0, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * amount, 0);
            model.localScale = V(1, 1 + Mathf.Sin(Time.time * 2f) * 0.012f * (1 - amount), 1);
            armL.localEulerAngles = V(Mathf.Sin(walkPhase) * 35f * amount, 0, 20);
            armR.localEulerAngles = V(-Mathf.Sin(walkPhase) * 35f * amount, 0, -20);
        }
    }
}
