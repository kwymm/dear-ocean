using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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
        // Walk camera: behind the character at eye level, a little to its right (left joystick moves, a drag on the view turns)
        const float CamDistance = 3.2f, CamHeight = 1.25f, CamShoulder = 0.45f;
        const int NoDrag = -2, MouseDrag = -1;
        public float ViewYaw; // camera heading, degrees about the vertical
        float pitch = 12f;
        int dragFinger = NoDrag;
        Vector2 dragStart, dragLast;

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
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 80f;
            WalkPose(out var camPos, out var camRot);
            Cam.transform.SetPositionAndRotation(camPos, camRot);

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
            var wall = Palette.Hex("#194743");
            var dark = Palette.Hex("#211C1B");
            var wood = Palette.Hex("#50372B");
            var brass = Palette.Hex("#B28B52");
            // The slab retains collision; one quad replaces the individual floorboards.
            P(room, PrimitiveType.Cube, V(0, -0.12f, 1), V(14, 0.2f, 14), dark, solid: true);
            Surface(room, V(0, 0.002f, 1), V(14, 14, 1), V(90, 0, 0), "floor_walnut", new Vector2(7, 7));
            P(room, PrimitiveType.Cube, V(0, -0.18f, -5), V(60, 0.1f, 40), dark);
            P(room, PrimitiveType.Cube, V(0, 1.8f, 8.2f), V(14.5f, 3.6f, 0.3f), wall, solid: true);
            Surface(room, V(0, 2.325f, 8.045f), V(14.2f, 2.55f, 1), V(0, 0, 0), "wall_teal", new Vector2(7.1f, 1.275f));
            Surface(room, V(0, 0.525f, 8.04f), V(14.2f, 1.05f, 1), V(0, 0, 0), "wainscot_walnut", new Vector2(7.1f, 1));
            P(room, PrimitiveType.Cube, V(0, 1.05f, 7.99f), V(14.2f, 0.12f, 0.13f), wood);
            P(room, PrimitiveType.Cube, V(0, 3.42f, 7.75f), V(14.2f, 0.38f, 0.8f), dark);
            foreach (float x in new[] { -6f, -1.5f, 1.5f, 6f })
            {
                Prop(room, "prop_sconce", V(x, 2.1f, 7.94f), 0.5f, true, 180);
                P(room, PrimitiveType.Quad, V(x, 2.43f, 7.72f), V(0.16f, 0.16f, 1), Palette.Hex("#FFE0A0"), V(0, 0, 0), glow: 1.2f);
            }
            Prop(room, "prop_frame", V(-3.8f, 1.65f, 7.93f), 0.55f, false, 180);
            P(room, PrimitiveType.Cube, V(0, 1.13f, 7.9f), V(14.1f, 0.025f, 0.025f), brass);
            foreach (float side in new[] { -1f, 1f })
            {
                P(room, PrimitiveType.Cube, V(side * 7.1f, 1.8f, 1), V(0.3f, 3.6f, 14.2f), wall, solid: true);
                float angle = side < 0 ? -90 : 90;
                Surface(room, V(side * 6.945f, 2.325f, 1), V(14, 2.55f, 1), V(0, angle, 0), "wall_teal", new Vector2(7, 1.275f));
                Surface(room, V(side * 6.94f, 0.525f, 1), V(14, 1.05f, 1), V(0, angle, 0), "wainscot_walnut", new Vector2(7, 1));
                P(room, PrimitiveType.Cube, V(side * 6.89f, 1.05f, 1), V(0.13f, 0.12f, 14), wood);
                Prop(room, "prop_plant", V(side * 6.15f, 0, -5.1f), 1.4f, true, angle, V(0.7f, 1f, 0.7f));
            }
            // the walk camera turns all the way round: a front wall, and a ceiling over the far end of the view
            P(room, PrimitiveType.Cube, V(0, 1.8f, -6.2f), V(14.5f, 3.6f, 0.3f), wall, solid: true);
            Surface(room, V(0, 2.325f, -6.045f), V(14.2f, 2.55f, 1), V(0, 180, 0), "wall_teal", new Vector2(7.1f, 1.275f));
            Surface(room, V(0, 0.525f, -6.04f), V(14.2f, 1.05f, 1), V(0, 180, 0), "wainscot_walnut", new Vector2(7.1f, 1));
            P(room, PrimitiveType.Cube, V(0, 1.05f, -5.99f), V(14.2f, 0.12f, 0.13f), wood);
            P(room, PrimitiveType.Cube, V(0, 3.65f, 1), V(14.5f, 0.1f, 14.6f), dark);
            // Bench and ventilation grilles stay away from the central approach.
            Prop(room, "prop_bench", V(0.1f, 0, 5.7f), 0.85f, false, 180, V(1.7f, 0.75f, 0.55f));
            Prop(room, "prop_table", V(1.45f, 0, 6.45f), 0.6f, true, 180, V(0.6f, 0.65f, 0.6f));
            foreach (float x in new[] { -5.6f, 5.6f })
                for (int i = 0; i < 5; i++) P(room, PrimitiveType.Cube, V(x + i * 0.08f, 0.012f, -2.8f), V(0.035f, 0.01f, 0.6f), dark);
            // Decorative stair and upper landing, deliberately outside the walking route.
            Prop(room, "prop_stairs", V(5.9f, 0, 5.75f), 2.15f, false, 180);
            var stairBlock = new GameObject("StairBoundary").AddComponent<BoxCollider>();
            stairBlock.transform.SetParent(room, false); stairBlock.center = V(5.9f, 1, 5.75f); stairBlock.size = V(2.1f, 2, 4.3f);
            var arch = V(4.3f, 0, -1.2f);
            foreach (float side in new[] { -1f, 1f }) P(room, PrimitiveType.Cube, arch + V(side * 1.0f, 1.25f, 0), V(0.35f, 2.5f, 0.45f), wood, solid: true);
            P(room, PrimitiveType.Cube, arch + V(0, 2.6f, 0), V(2.35f, 0.35f, 0.5f), wood, solid: true);
            P(room, PrimitiveType.Cube, arch + V(0, 1.25f, 0.08f), V(1.7f, 2.5f, 0.1f), Palette.Hex("#123746"), solid: true);
            Prop(room, "prop_plant", V(2.75f, 0, -1.2f), 1.4f, true, 180, V(0.7f, 1f, 0.7f));
            Prop(room, "prop_plant", V(-6.05f, 0, 6.65f), 1.4f, true, 180, V(0.7f, 1f, 0.7f));
            var sign = new GameObject("TunnelSign").AddComponent<TextMesh>();
            sign.transform.SetParent(room, false); sign.transform.localPosition = arch + V(0, 2.6f, -0.27f);
            sign.font = UIKit.Font; sign.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Font.material;
            sign.text = "해저 터널 · 준비 중"; sign.fontSize = 48; sign.characterSize = 0.025f;
            sign.anchor = TextAnchor.MiddleCenter; sign.color = Palette.Hex("#E6CF9B");
            StaticBatchingUtility.Combine(room.gameObject);
        }

        static void Surface(Transform room, Vector3 position, Vector3 size, Vector3 rotation, string texture, Vector2 tiling)
        {
            var surface = P(room, PrimitiveType.Quad, position, size, Color.white, rotation);
            surface.GetComponent<MeshRenderer>().sharedMaterial = Mats.Textured(texture, tiling);
        }

        static void Prop(Transform room, string id, Vector3 position, float size, bool byHeight, float angle, Vector3 colliderSize = default)
        {
            var prefab = ModelLibrary.Get(id);
            if (!prefab) { Debug.LogWarning("Missing hall model: " + id); return; }
            var root = new GameObject(id).transform;
            root.SetParent(room, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0, angle, 0);
            ModelLibrary.Attach(prefab, root, size, byHeight, true, null);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            // Imported props are decoration; only the explicit simple boxes block movement.
            foreach (var collider in root.GetComponentsInChildren<Collider>()) Kill(collider);
            if (colliderSize != Vector3.zero)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.size = colliderSize;
                box.center = V(0, colliderSize.y * 0.5f, 0);
            }
        }

        void Update()
        {
            Player.inputEnabled = CurrentMode == Mode.Walk && !InputLocked;
            Player.viewYaw = ViewYaw;
            Nearby = CurrentMode == Mode.Walk ? FindNearby() : null;
            if (CurrentMode == Mode.Walk && !InputLocked) Drag();
            else dragFinger = NoDrag;
        }

        // One finger that starts on the 3D view turns the camera; the joystick finger starts on UI and is left alone.
        // A short tap on the tank in front opens it.
        void Drag()
        {
            if (Input.touchCount > 0)
            {
                var es = EventSystem.current;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && dragFinger == NoDrag && !(es && es.IsPointerOverGameObject(t.fingerId)))
                    {
                        dragFinger = t.fingerId;
                        dragStart = dragLast = t.position;
                    }
                    else if (t.fingerId == dragFinger)
                    {
                        Turn(t.position);
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) Release(t.position);
                    }
                }
                return;
            }
            if (dragFinger >= 0) dragFinger = NoDrag; // its touch ended unseen
            Vector2 m = Input.mousePosition;
            if (Input.GetMouseButtonDown(0) && !UIKit.PointerOverUI())
            {
                dragFinger = MouseDrag;
                dragStart = dragLast = m;
            }
            else if (dragFinger == MouseDrag)
            {
                Turn(m);
                if (!Input.GetMouseButton(0)) Release(m);
            }
        }

        // A swipe across the screen's height turns half a circle
        void Turn(Vector2 p)
        {
            var d = (p - dragLast) / Mathf.Max(1, Screen.height);
            dragLast = p;
            ViewYaw += d.x * 180f;
            pitch = Mathf.Clamp(pitch - d.y * 90f, 2f, 35f);
        }

        void Release(Vector2 p)
        {
            dragFinger = NoDrag;
            if ((p - dragStart).magnitude < Screen.height * 0.02f && Nearby
                && Physics.Raycast(Cam.ScreenPointToRay(p), out var hit, 100f, ~(1 << ItemVisuals.ItemLayer))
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
            Cam.fieldOfView = Cam.aspect < 1 ? 62f : 48f; // portrait needs a taller view to keep some width
            Vector3 pos;
            Quaternion rot;
            bool walk = CurrentMode == Mode.Walk || !Focus;
            if (walk) WalkPose(out pos, out rot);
            else
            {
                FocusPose(Focus, CurrentMode == Mode.Edit, out pos, out var look);
                rot = Quaternion.LookRotation(look - pos);
            }
            var cam = Cam.transform;
            cam.position = Vector3.SmoothDamp(cam.position, pos, ref camVelocity, walk ? 0.08f : 0.28f);
            cam.rotation = Quaternion.Slerp(cam.rotation, rot, 1 - Mathf.Exp((walk ? -20f : -8f) * Time.deltaTime));
        }

        // Behind the character's head, pulled in front of any wall between them
        void WalkPose(out Vector3 pos, out Quaternion rot)
        {
            rot = Quaternion.Euler(pitch, ViewYaw, 0);
            var pivot = Player.transform.position + Vector3.up * CamHeight;
            var back = rot * V(CamShoulder, 0, -CamDistance);
            float d = back.magnitude;
            // the cast starts inside the character's own capsule, which casts ignore
            if (Physics.SphereCast(pivot, 0.2f, back / d, out var hit, d, ~(1 << ItemVisuals.ItemLayer), QueryTriggerInteraction.Ignore))
                d = hit.distance;
            pos = pivot + back.normalized * d;
        }

        // Width of UiRoot's edit panel on the right, in canvas units (1080 = the screen's height)
        public const float EditPanelUnits = 680f;

        // Frames the whole tank; edit mode looks down more so the floor is easy to drag on, and fits the tank into
        // the part of the screen left of the edit panel.
        void FocusPose(TankView t, bool edit, out Vector3 pos, out Vector3 look)
        {
            var inner = t.inner;
            float halfV = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad), halfH = halfV * Cam.aspect;
            float panel = edit ? Mathf.Clamp01(EditPanelUnits / (1080f * Cam.aspect)) * 0.9f : 0; // share of the width
            float dist = Mathf.Max((inner.x / 2 + 0.2f) / (halfH * (1 - panel)), (inner.y / 2 + 0.3f) / halfV) + inner.z / 2;
            var center = t.transform.TransformPoint(V(0, inner.y / 2, 0));
            var shift = t.transform.right * (dist * halfH * panel); // the tank's centre moves to the middle of the free part
            look = center + Vector3.down * inner.y * (edit ? 0.75f : 0.1f) + shift;
            pos = center + t.transform.rotation * V(0, dist * (edit ? 0.55f : 0.12f), -dist) + shift;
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
        public float viewYaw; // the camera's heading: the stick and keys move relative to the view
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
            var move = Quaternion.Euler(0, viewYaw, 0) * new Vector3(input.x, 0, input.y);
            velocity = Vector3.MoveTowards(velocity, move * Speed, Accel * Time.deltaTime);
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
