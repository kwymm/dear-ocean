using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Floor 1 of the aquarium (Floor1's map: halls, corridors and 30 tank slots) seen as a whole from a diagonal camera, roof
    // off: one finger moves the view, two pinch it closer, a tap opens a tank (the user dropped the walking character for
    // this, 2026-12-04, from their two reference images)
    public sealed class AquariumWorld : MonoBehaviour
    {
        public enum Mode { Map, Observe, Edit }

        public Mode CurrentMode { get; private set; }
        public Camera Cam { get; private set; }
        public TankEditor Editor { get; private set; }
        public TankView Focus { get; private set; }
        public readonly List<TankView> Tanks = new List<TankView>();
        public bool InputLocked;
        public event Action ModeChanged;
        public string PlaceName { get; private set; } = Floor1.Halls['L'].name; // the hall in the middle of the view, for the HUD
        public Renderer Ceiling { get; private set; }
        public bool FreeCamera; // dev shots move the camera themselves

        // Tanks farther than this from the camera are switched off (rendering and fish motion); 30 tanks would not fit a phone
        public const float DefaultCullRadius = 22f;
        public float CullRadius = DefaultCullRadius;
        float nextCull;
        static readonly (int dr, int dc)[] Around = { (-1, 0), (1, 0), (0, -1), (0, 1) };

        // Map camera: looks north and down at MapTarget from MapDistance; steeper when far, flatter when close so the tank
        // fronts show. Everything above the walls (ceilings, hung lamps, the tall hall's upper walls) is hidden meanwhile.
        public Vector3 MapTarget = new Vector3(0, 0, -2);
        public float MapDistance = float.MaxValue; // clamped to the whole floor's fit on the first frame
        public const float MapClosest = 9f;
        float mapFarthest = 60f;
        readonly List<Renderer> roof = new List<Renderer>();
        bool gesture, tapping;
        int lastTouches;
        Vector2 gestureLast, tapAt;
        float pinchSpan;

        Game game;
        Vector3 camVelocity;

        public void Init(Game game)
        {
            this.game = game;
            HallLook.Finishes();
            SceneLook.Lighting(transform);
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

            Cam = new GameObject("Main Camera").AddComponent<Camera>();
            Cam.tag = "MainCamera";
            Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Palette.Hex("#211B1A");
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 150f; // the whole floor from the map camera, about 50 m out
            Cam.layerCullSpherical = true; // turning on the spot does not pop decor in and out
            SceneLook.PostProcessing(Cam, transform);

            Editor = gameObject.AddComponent<TankEditor>();
            Editor.Init(game, this);
            game.Changed += RefreshTanks;
            Set(Mode.Map);
            FitMap();
            MapPose(out var camPos, out var camRot);
            Cam.transform.SetPositionAndRotation(camPos, camRot);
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

        // Floor1's map: slab, ceiling, walls, stairs and entrance, dressed by HallLook (no hall signs: the HUD names each place)
        void BuildFloor()
        {
            var room = new GameObject("Floor1").transform;
            room.SetParent(transform, false);
            Color wall = HallLook.Wall, dark = Palette.Hex("#4A413B"), rail = Palette.Hex("#8A7A6A");
            float width = Floor1.Cols * Floor1.Cell, depth = Floor1.Rows * Floor1.Cell;
            P(room, PrimitiveType.Cube, V(0, -0.1f, 0), V(width, 0.2f, depth), Color.white, solid: true).GetComponent<Renderer>().sharedMaterial = HallLook.Floor(width, depth);
            Ceiling = HallLook.Ceilings(room);
            HallLook.UpperWalls(room);
            foreach (var (center, size) in Floor1.Walls())
            {
                P(room, PrimitiveType.Cube, center, size, wall, solid: true);
                HallLook.WallTrim(room, center, size);
            }

            Vector3 atrium = Vector3.zero, doors = Vector3.zero, stairs = Vector3.zero;
            int atriumCells = 0, doorCells = 0, stairCells = 0;
            for (int r = 0; r < Floor1.Rows; r++)
                for (int c = 0; c < Floor1.Cols; c++)
                {
                    var p = Floor1.Center(r, c);
                    float south = p.z - Floor1.Cell / 2;
                    switch (Floor1.At(r, c))
                    {
                        case '@': atrium += p; atriumCells++; break;
                        case '^': // steps rising to the north, each too tall to climb: closed until 2F is built
                            int fromSouth = 0, fromNorth = 0;
                            while (Floor1.At(r + 1 + fromSouth, c) == '^') fromSouth++;
                            while (Floor1.At(r - 1 - fromNorth, c) == '^') fromNorth++;
                            int steps = (fromSouth + fromNorth + 1) * 4;
                            if (fromSouth == 0) { stairs += V(p.x, 0, south); stairCells++; }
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
                        case '=': // the entrance in the outer wall
                            doors += V(p.x, 0, south + 0.2f);
                            doorCells++;
                            break;
                    }
                }
            // the grand doors of the picked signage set (hall_signs_1.png) in the middle of the entrance cells, wall either side;
            // glass panes if the model is missing
            if (doorCells > 0)
            {
                doors /= doorCells;
                float span = doorCells * Floor1.Cell, h = 3.3f;
                var door = Prop(room, "door_grand", doors, h, true, 0, V(2.7f, h, 0.4f));
                float half = door ? 1.35f : 0;
                if (door) foreach (int s in new[] { -1, 1 })
                    P(room, PrimitiveType.Cube, doors + V(s * (half + span / 2) / 2, Floor1.WallHeight / 2, 0), V(span / 2 - half, Floor1.WallHeight, 0.3f), wall, solid: true);
                else for (int i = 0; i < doorCells; i++)
                    P(room, PrimitiveType.Cube, doors + V((i - (doorCells - 1) / 2f) * Floor1.Cell, 1.3f, 0), V(Floor1.Cell - 0.15f, 2.6f, 0.1f), Palette.Hex("#9FD3E0"));
            }
            // a small standing sign before the closed stairs up (2F is not built yet)
            if (stairCells > 0) Prop(room, "sign_stand", stairs / stairCells + V(0, 0, -0.7f), 1.0f, true, 180, V(0.6f, 1f, 0.3f));

            // the atrium's main tank: a glowing cylinder on a planter, to be made a real tank later; wider than its '@' cells
            // (the user asked for a huge one, 2026-12-03)
            atrium /= Mathf.Max(1, atriumCells);
            float radius = Mathf.Sqrt(atriumCells) * Floor1.Cell / 2 + 0.4f;
            // a capsule much taller than the room is a plain cylinder wherever anyone walks (named here, so web stripping keeps it)
            var solid = new GameObject("AtriumTankCollider").AddComponent<CapsuleCollider>();
            solid.transform.SetParent(room, false);
            solid.center = atrium;
            solid.radius = radius + 0.9f; // the planter
            solid.height = 20f;
            HallLook.Atrium(room, transform, atrium, radius);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
            {
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Prop(room, "prop_bench", atrium + dir * (radius + 2.2f), 0.85f, false, a + 180, V(1.7f, 0.75f, 0.55f));
                HallLook.Shade(atrium + dir * (radius + 2.2f), new Vector2(1.05f, 0.45f), a + 180);
            }
            HallLook.Build(room, atrium, radius);
            HallLook.Surfaces(room);
            // One reflection of the hall from the atrium, rendered once: polished floors and glass pick it up at no cost per frame
            var probe = new GameObject("Hall reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(room, false);
            probe.transform.position = atrium + V(0, 1.6f, 0);
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = false;
            probe.intensity = 0.55f; // a sheen: at full strength the pale ceiling washed the floor out
            probe.size = V(width + 2, HallLook.HighCeiling * 2 + 2, depth + 2);
            probe.farClipPlane = 60f;
            probe.cullingMask = ~(1 << ItemVisuals.ItemLayer);
            probe.RenderProbe();
            foreach (var r in room.GetComponentsInChildren<Renderer>())
                if (r.bounds.min.y > Floor1.WallHeight - 0.6f) roof.Add(r); // near the top of the walls or above: the roof the map lifts off, with its downlights (3.44 m)
            StaticBatchingUtility.Combine(room.gameObject);
        }

        internal static Transform Prop(Transform room, string id, Vector3 position, float size, bool byHeight, float angle, Vector3 colliderSize = default)
        {
            var prefab = ModelLibrary.Get(id);
            if (!prefab) { Debug.LogWarning("Missing hall model: " + id); return null; }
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
            return root;
        }

        void Update()
        {
            var place = Floor1.PlaceAt(Focus ? Focus.transform.position : MapTarget); // a watched tank's hall
            if (place != null) PlaceName = place;
            CullTanks(false);
            if (CurrentMode == Mode.Map && !InputLocked && !FreeCamera) MapInput();
            else { gesture = false; lastTouches = 0; }
        }

        // One finger pans (the ground under it stays under it), two pinch and pan, the wheel zooms; a short still tap
        // opens the tank under it. A gesture that starts on the UI is left to the UI.
        void MapInput()
        {
            int n = Input.touchCount;
            if (n > 0)
            {
                var first = Input.GetTouch(0);
                if (lastTouches == 0)
                {
                    var es = EventSystem.current;
                    gesture = tapping = !(es && es.IsPointerOverGameObject(first.fingerId));
                    tapAt = first.position;
                }
                var at = n == 1 ? first.position : (first.position + Input.GetTouch(1).position) / 2;
                float span = n >= 2 ? (first.position - Input.GetTouch(1).position).magnitude : 0;
                if (gesture && n == lastTouches) // a finger coming or going starts the gesture over from where they are
                {
                    if (span > 1 && pinchSpan > 1) Zoom(pinchSpan / span, at);
                    Pan(gestureLast, at);
                }
                if (n >= 2 || (at - tapAt).magnitude > Screen.height * 0.02f) tapping = false;
                gestureLast = at;
                pinchSpan = span;
                lastTouches = n;
                if (n == 1 && (first.phase == TouchPhase.Ended || first.phase == TouchPhase.Canceled))
                {
                    if (gesture && tapping && first.phase == TouchPhase.Ended) Tap(at);
                    gesture = false; // the mouse events touches also raise must not tap again
                }
                return;
            }
            lastTouches = 0;
            Vector2 m = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                gesture = tapping = !UIKit.PointerOverUI();
                tapAt = gestureLast = m;
            }
            else if (gesture && Input.GetMouseButton(0))
            {
                Pan(gestureLast, m);
                gestureLast = m;
                if ((m - tapAt).magnitude > Screen.height * 0.02f) tapping = false;
            }
            else if (gesture && Input.GetMouseButtonUp(0))
            {
                if (tapping) Tap(m);
                gesture = false;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0 && !UIKit.PointerOverUI()) Zoom(Mathf.Pow(0.88f, wheel), m);
        }

        float MapPitch => Mathf.Lerp(30f, 48f, Mathf.InverseLerp(MapClosest, mapFarthest, MapDistance));

        void MapPose(out Vector3 pos, out Quaternion rot)
        {
            rot = Quaternion.Euler(MapPitch, 0, 0);
            pos = MapTarget - rot * Vector3.forward * MapDistance;
        }

        // Where a screen point meets the floor, seen from the map pose the camera is heading to (not its smoothed one, so a
        // drag does not feed back on itself)
        Vector3 Ground(Vector2 screen)
        {
            MapPose(out var pos, out var rot);
            float halfV = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var ndc = new Vector2(screen.x / Screen.width * 2 - 1, screen.y / Screen.height * 2 - 1);
            var dir = rot * new Vector3(ndc.x * halfV * Cam.aspect, ndc.y * halfV, 1);
            return dir.y < -1e-3f ? pos - dir * (pos.y / dir.y) : MapTarget;
        }

        void Pan(Vector2 from, Vector2 to) => MoveTarget(Ground(from) - Ground(to));

        // Closer by `factor` < 1, keeping the ground under `at` where it is
        void Zoom(float factor, Vector2 at)
        {
            var before = Ground(at);
            MapDistance = Mathf.Clamp(MapDistance * factor, MapClosest, mapFarthest);
            MoveTarget(before - Ground(at));
        }

        // The middle of the view stays over the floor
        void MoveTarget(Vector3 by)
        {
            float hx = Floor1.Cols * Floor1.Cell / 2, hz = Floor1.Rows * Floor1.Cell / 2;
            MapTarget = new Vector3(Mathf.Clamp(MapTarget.x + by.x, -hx, hx), 0, Mathf.Clamp(MapTarget.z + by.z, -hz, hz));
        }

        void Tap(Vector2 screen)
        {
            var t = PickTank(screen);
            if (t) Observe(t);
        }

        // The tank at a screen point: the one hit, else the nearest within 2.5 m of what was hit (a wall by a small tank)
        public TankView PickTank(Vector2 screen)
        {
            var hits = Physics.RaycastAll(Cam.ScreenPointToRay(screen), 200f, ~(1 << ItemVisuals.ItemLayer | 1 << HallLook.DecorLayer), QueryTriggerInteraction.Ignore);
            if (hits.Length == 0) return null;
            var hit = hits[0];
            foreach (var h in hits) if (h.distance < hit.distance) hit = h;
            var direct = hit.collider.GetComponentInParent<TankView>();
            if (direct) return direct;
            TankView best = null;
            float bestDistance = 2.5f;
            foreach (var t in Tanks)
            {
                var d = t.transform.position - hit.point;
                d.y = 0;
                if (d.magnitude < bestDistance) { best = t; bestDistance = d.magnitude; }
            }
            return best;
        }

        void FitMap()
        {
            Cam.fieldOfView = Cam.aspect < 1 ? 62f : 48f; // portrait needs a taller view to keep some width
            mapFarthest = Mathf.Max(MapClosest, FitDistance());
            MapDistance = Mathf.Clamp(MapDistance, MapClosest, mapFarthest);
        }

        // Back out to the whole floor ("전체 보기")
        public void ShowWholeFloor()
        {
            MapTarget = new Vector3(0, 0, -2);
            MapDistance = float.MaxValue; // FitMap clamps it to the fit
        }

        // The distance that fits the whole floor in the view
        float FitDistance()
        {
            float halfV = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad), halfH = halfV * Cam.aspect, pitch = 48f * Mathf.Deg2Rad;
            float w = Floor1.Cols * Floor1.Cell / 2 + 1, d = Floor1.Rows * Floor1.Cell / 2 + 1;
            return Mathf.Max(w / halfH, d * Mathf.Sin(pitch) / halfV) * 1.05f;
        }

        void CullTanks(bool now)
        {
            if (!now && Time.unscaledTime < nextCull) return;
            nextCull = Time.unscaledTime + 0.25f;
            var eye = Cam.transform.position;
            bool map = CurrentMode == Mode.Map;
            var middle = map ? MapTarget : eye; // the map shows what is round the middle of the view, however far out it is
            float radius = map ? Mathf.Max(CullRadius, MapDistance * 1.4f + 4) : CullRadius;
            foreach (var view in Tanks)
            {
                var d = view.transform.position - middle;
                d.y = 0;
                float r = view.gameObject.activeSelf ? radius + 2 : radius; // a margin, so a tank at the edge does not flicker
                bool show = view == Focus || d.sqrMagnitude < r * r;
                if (show != view.gameObject.activeSelf) view.gameObject.SetActive(show);
                // the creatures show only through the window: from behind the tank's wall (a corridor, the next hall) they
                // are draw calls nobody sees. The front is local -Z
                bool inside = show && (view == Focus || view.transform.InverseTransformPoint(eye).z < 0);
                if (inside != view.items.gameObject.activeSelf) view.items.gameObject.SetActive(inside);
            }
        }

        void LateUpdate()
        {
            if (FreeCamera) return;
            FitMap(); // the screen may turn
            Vector3 pos;
            Quaternion rot;
            bool map = CurrentMode == Mode.Map || !Focus;
            if (map) MapPose(out pos, out rot);
            else
            {
                FocusPose(Focus, CurrentMode == Mode.Edit, out pos, out var look);
                rot = Quaternion.LookRotation(look - pos);
            }
            var cam = Cam.transform;
            cam.position = Vector3.SmoothDamp(cam.position, pos, ref camVelocity, map ? 0.08f : 0.28f);
            cam.rotation = Quaternion.Slerp(cam.rotation, rot, 1 - Mathf.Exp((map ? -20f : -8f) * Time.deltaTime));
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

        public void ExitToMap()
        {
            if (CurrentMode == Mode.Edit) Editor.End();
            Focus = null;
            Set(Mode.Map);
        }

        public TankView ViewOf(string tankId) => Tanks.Find(t => t.tankId == tankId);

        void Set(Mode m)
        {
            CurrentMode = m;
            bool map = m == Mode.Map;
            foreach (var view in Tanks) view.SetHallPresentation(map || view != Focus);
            foreach (var r in roof) r.enabled = !map;
            var cull = new float[32];
            cull[HallLook.DecorLayer] = map ? 0 : HallLook.DecorDistance; // the map shows the lamps and plants all over (0: no limit)
            cull[ItemVisuals.ItemLayer] = 14f; // creatures in tanks: from further away they are a few pixels, and every tank is stocked
            Cam.layerCullDistances = cull;
            ModeChanged?.Invoke();
        }
    }
}
