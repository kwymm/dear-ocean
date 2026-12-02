using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Floor 1 of the aquarium (Floor1's map: halls, corridors and 30 tank slots), a walkable character and a following camera.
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
        public string PlaceName { get; private set; } = Floor1.Halls['L'].name; // the hall the character is in, for the HUD
        public Renderer Ceiling { get; private set; }
        public bool FreeCamera; // dev shots move the camera themselves

        // Tanks farther than this from the camera are switched off (rendering and fish motion); 30 tanks would not fit a phone
        public const float DefaultCullRadius = 22f;
        public float CullRadius = DefaultCullRadius;
        float nextCull;
        readonly List<Transform> signs = new List<Transform>();
        GameObject signRoot;
        Material signMaterial;
        static readonly (int dr, int dc)[] Around = { (-1, 0), (1, 0), (0, -1), (0, 1) };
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
            BuildFloor();
            int extra = 0;
            foreach (var tank in game.Data.tanks)
            {
                var slot = Floor1.SlotOf(tank.id);
                var view = slot != null
                    ? TankView.Create(tank, transform, slot.ground, slot.yaw)
                    : TankView.Create(tank, transform, new Vector3(-8.5f + 2.5f * extra++, 0, -21), 180); // not on the map: along the lobby's south wall
                view.ShowSaved(game);
                Tanks.Add(view);
            }
            Player = PlayerController.Create(transform, Floor1.Start, game.Data.settings.character);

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

        // Grey-box floor from Floor1's map: slab, ceiling, walls, stairs, entrance and hall signs (the look comes later)
        void BuildFloor()
        {
            var room = new GameObject("Floor1").transform;
            room.SetParent(transform, false);
            Color wall = Palette.Hex("#CDBFAF"), floor = Palette.Hex("#E9E1D5"), dark = Palette.Hex("#4A413B"), rail = Palette.Hex("#8A7A6A");
            float width = Floor1.Cols * Floor1.Cell, depth = Floor1.Rows * Floor1.Cell;
            P(room, PrimitiveType.Cube, V(0, -0.1f, 0), V(width, 0.2f, depth), floor, solid: true);
            Ceiling = P(room, PrimitiveType.Cube, V(0, Floor1.WallHeight + 0.05f, 0), V(width, 0.1f, depth), dark).GetComponent<Renderer>();
            foreach (var (center, size) in Floor1.Walls()) P(room, PrimitiveType.Cube, center, size, wall, solid: true);

            Vector3 atrium = Vector3.zero, stairsUp = Vector3.zero, entrance = Vector3.zero;
            int atriumCells = 0, upCells = 0, doorCells = 0;
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    var p = Floor1.Center(r, c);
                    float south = p.z - Floor1.Cell / 2;
                    switch (Floor1.At(r, c))
                    {
                        case '@': atrium += p; atriumCells++; break;
                        case '^': // steps rising to the north, each too tall to climb: closed until 2F is built
                            stairsUp += p; upCells++;
                            int fromSouth = 0, fromNorth = 0;
                            while (Floor1.At(r + 1 + fromSouth, c) == '^') fromSouth++;
                            while (Floor1.At(r - 1 - fromNorth, c) == '^') fromNorth++;
                            int steps = (fromSouth + fromNorth + 1) * 4;
                            for (int k = 0; k < 4; k++)
                            {
                                float h = 3.4f * (fromSouth * 4 + k + 1) / steps;
                                P(room, PrimitiveType.Cube, V(p.x, h / 2, south + k * 0.5f + 0.25f), V(Floor1.Cell, h, 0.5f), wall, solid: true);
                            }
                            break;
                        case 'v': // a stairwell down, railed off: closed until B1 is built
                            P(room, PrimitiveType.Cube, V(p.x, 0.003f, p.z), V(Floor1.Cell, 0.004f, Floor1.Cell), dark, solid: true);
                            foreach (var (dr, dc) in Around)
                            {
                                char n = Floor1.At(r + dr, c + dc);
                                if (n == 'v' || Floor1.Walled(r, c, r + dr, c + dc)) continue;
                                var edge = p + V(dc, 0, -dr) * (Floor1.Cell / 2);
                                P(room, PrimitiveType.Cube, edge + V(0, 0.55f, 0), dr != 0 ? V(Floor1.Cell, 1.1f, 0.1f) : V(0.1f, 1.1f, Floor1.Cell), rail, solid: true);
                            }
                            break;
                        case '=': // glass doors in the outer wall
                            entrance += p; doorCells++;
                            P(room, PrimitiveType.Cube, V(p.x, 1.3f, south + 0.2f), V(Floor1.Cell - 0.15f, 2.6f, 0.1f), Palette.Hex("#9FD3E0"));
                            break;
                    }
                }
            // the atrium's main tank: a glass cylinder on a plinth, to be made a real tank later
            atrium /= Mathf.Max(1, atriumCells);
            float radius = Mathf.Sqrt(atriumCells) * Floor1.Cell / 2 - 0.6f;
            P(room, PrimitiveType.Cylinder, atrium + V(0, 0.3f, 0), V(radius * 2 + 0.4f, 0.3f, radius * 2 + 0.4f), rail);
            // a capsule much taller than the room is a plain cylinder wherever anyone walks (named here, so web stripping keeps it)
            var solid = new GameObject("AtriumTankCollider").AddComponent<CapsuleCollider>();
            solid.transform.SetParent(room, false);
            solid.center = atrium;
            solid.radius = radius + 0.2f;
            solid.height = 20f;
            P(room, PrimitiveType.Cylinder, atrium + V(0, 1.95f, 0), V(radius * 2, 1.35f, radius * 2), Palette.A(Palette.Hex("#5FB8D6"), 0.55f), glass: true);
            P(room, PrimitiveType.Cylinder, atrium + V(0, 3.35f, 0), V(radius * 2 + 0.3f, 0.06f, radius * 2 + 0.3f), rail);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
            {
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Prop(room, "prop_bench", atrium + dir * (radius + 2.2f), 0.85f, false, a + 180, V(1.7f, 0.75f, 0.55f));
            }
            StaticBatchingUtility.Combine(room.gameObject);

            var signs = new GameObject("Signs").transform; // apart from the batched floor: signs turn to the camera
            signs.SetParent(transform, false);
            signRoot = signs.gameObject;
            // the font's own material ignores depth in URP and shows through walls; this one is depth-tested
            signMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = UIKit.Font.material.mainTexture };
            Font.textureRebuilt += OnFontRebuilt;
            foreach (var pair in Floor1.Halls)
            {
                if (".OL".IndexOf(pair.Key) >= 0) continue; // open areas need none: the HUD names them
                // over the hall's doorways, hung a little out into the corridor where visitors look for it
                Vector3 doors = Vector3.zero, inside = Vector3.zero;
                int doorCount = 0, insideCount = 0;
                for (int r = 0; r < Floor1.Rows; r++)
                    for (int c = 0; c < Floor1.Cols; c++)
                    {
                        if (Floor1.At(r, c) != '+') continue;
                        int before = insideCount;
                        foreach (var (dr, dc) in Around)
                            if (Floor1.Zone(r + dr, c + dc) == pair.Key) { inside += Floor1.Center(r + dr, c + dc); insideCount++; }
                        if (insideCount > before) { doors += Floor1.Center(r, c); doorCount++; }
                    }
                if (doorCount == 0) continue;
                doors /= doorCount;
                Sign(signs, pair.Value.name, pair.Value.note, doors + (doors - inside / insideCount).normalized * 1.2f + V(0, 2.9f, 0));
            }
            Sign(signs, "2층 · 열대우림·민물관", "준비 중", stairsUp / Mathf.Max(1, upCells) + V(0, 2.9f, -1.5f));
            Sign(signs, "입구", "", entrance / Mathf.Max(1, doorCells) + V(0, 2.9f, 0));
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                    if (Floor1.At(r, c) == 'v' && Floor1.At(r - 1, c) != 'v' && Floor1.At(r, c - 1) != 'v') // one sign per stairwell
                        Sign(signs, "B1 · 해저터널·대형해양관", "준비 중", Floor1.Center(r, c) + V(Floor1.Cell / 2, 2.6f, -Floor1.Cell / 2));
        }

        void Sign(Transform parent, string title, string note, Vector3 position)
        {
            var root = new GameObject("Sign " + title).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            int chars = Mathf.Max(title.Length, note.Length);
            P(root, PrimitiveType.Cube, V(0, 0, 0.03f), V(chars * 0.34f + 0.5f, note.Length > 0 ? 0.95f : 0.6f, 0.04f), Palette.Hex("#F3EBDD"));
            var text = new GameObject("Text").AddComponent<TextMesh>();
            text.transform.SetParent(root, false);
            text.font = UIKit.Font;
            text.GetComponent<MeshRenderer>().sharedMaterial = signMaterial;
            text.text = note.Length > 0 ? $"{title}\n<size=32>{note}</size>" : title;
            text.fontSize = 48;
            text.characterSize = 0.07f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Palette.Hex("#3A3431"); // dark on a light plate: the sprite shader may draw the font atlas's colour as black
            signs.Add(root);
        }

        void OnFontRebuilt(Font font)
        {
            if (font == UIKit.Font && signMaterial) signMaterial.mainTexture = font.material.mainTexture;
        }

        void OnDestroy() => Font.textureRebuilt -= OnFontRebuilt;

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
            var place = Floor1.PlaceAt(Focus ? Focus.transform.position : Player.transform.position); // a watched tank's hall
            if (place != null) PlaceName = place;
            CullTanks(false);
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

        void CullTanks(bool now)
        {
            if (!now && Time.unscaledTime < nextCull) return;
            nextCull = Time.unscaledTime + 0.25f;
            var eye = Cam.transform.position;
            foreach (var view in Tanks)
            {
                var d = view.transform.position - eye;
                d.y = 0;
                float r = view.gameObject.activeSelf ? CullRadius + 2 : CullRadius; // a margin, so a tank at the edge does not flicker
                bool show = view == Focus || d.sqrMagnitude < r * r;
                if (show != view.gameObject.activeSelf) view.gameObject.SetActive(show);
            }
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
            var facing = Quaternion.Euler(0, Cam.transform.eulerAngles.y, 0);
            foreach (var sign in signs) sign.rotation = facing;
            if (FreeCamera) return;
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
            t.gameObject.SetActive(true); // it may be far away (chosen from the bag) and switched off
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
            signRoot.SetActive(m == Mode.Walk); // signs float in the way of the close-up cameras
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
