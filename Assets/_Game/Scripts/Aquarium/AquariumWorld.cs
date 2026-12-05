using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static DearOcean.Shapes;

namespace DearOcean
{
    // Floor 1 of the aquarium (the terrace of Floor1 and HallLook) seen whole from a low diagonal camera, as in the picked
    // picture: one finger moves the view, two pinch it closer, a tap opens a tank (the user dropped the walking character
    // for this, 2026-12-04, from their two reference images)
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
        public string PlaceName => Floor1.HallName; // for the HUD
        public bool FreeCamera; // dev shots move the camera themselves

        // Tanks farther than this from the camera are switched off (rendering and fish motion); 30 tanks would not fit a phone
        public const float DefaultCullRadius = 22f;
        public float CullRadius = DefaultCullRadius;
        float nextCull;

        // Map camera: looks north and down at MapTarget from MapDistance, through a narrow lens. It opens low as in the
        // picture, on the terrace's width (A: 19 degrees down; fitted to art/mockups/2026-12-04/overview_2.png), is a
        // little steeper when close so the tanks' insides show, and pulled out past the opening view it rises to the
        // picture's floor angle, 28 degrees, and frames the whole terrace with the gate's steps (B). The user's pick of
        // the camera comparison, 2026-12-05: open on A, zoomed out B (docs/graphics_overhaul/phase5_map.md)
        public Vector3 MapTarget = HomeTarget;
        public float MapDistance = -1; // below zero: the opening view (FitMap)
        // 1.7 m north of the middle before the visual polish (2026-12-05): A cut the gate's steps off the bottom
        static readonly Vector3 HomeTarget = new Vector3(0, 0, -0.8f);
        float MapFov => Cam.aspect < 1 ? 40f : 19f; // portrait needs a taller view to keep the width
        float ViewFov => Cam.aspect < 1 ? 62f : 48f; // watching a tank
        public float MapClosest => 4f / Mathf.Tan(MapFov * 0.5f * Mathf.Deg2Rad); // 4 m from the middle of the view to its top
        float homeDistance, mapFarthest = 60f;
        Vector3 wholeTarget;
        bool gesture, tapping;
        int lastTouches;
        Vector2 gestureLast, tapAt;
        float pinchSpan;

        Game game;
        Vector3 camVelocity;

        // The golden scene (Scenes/Golden_Terrace.unity, Editor/GoldenSceneBuilder.cs): the terrace's fixed parts with
        // baked light, in place of building them here (docs/graphics_overhaul/phase4_lighting.md). A build without it,
        // or -runtime, builds the terrace here with the drawn light pools, as before phase 4
        public const string GoldenScene = "Golden_Terrace";
        public static bool Golden { get; private set; }

        public void Init(Game game)
        {
            this.game = game;
            HallLook.Finishes();
            Golden = Array.IndexOf(Environment.GetCommandLineArgs(), "-runtime") < 0 && Application.CanStreamedLevelBeLoaded(GoldenScene);
            HallLook.Baked = Golden;
            if (!Golden) SceneLook.Lighting(transform); // the golden scene has its own lights and ambient
            BuildFloor();
            foreach (var tank in game.Data.tanks)
            {
                var slot = Floor1.SlotOf(tank.id);
                if (slot == null) continue; // Game.DropTanksOffFloor leaves none
                var view = TankView.Create(tank, transform, slot.ground, slot.yaw);
                view.ShowSaved(game);
                Tanks.Add(view);
            }

            Cam = new GameObject("Main Camera").AddComponent<Camera>();
            Cam.tag = "MainCamera";
            Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            // the garden's far grey-green past the lawn and trees, where the far trees fade to (Shaders/GardenCard: haze);
            // #2C4A40 before the visual polish read as dark gaps over the map
            Cam.backgroundColor = Palette.Hex("#557069");
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 150f; // the whole floor from the map camera, about 50 m out
            Cam.layerCullSpherical = true; // turning on the spot does not pop decor in and out
            SceneLook.PostProcessing(Cam, transform);

            Editor = gameObject.AddComponent<TankEditor>();
            Editor.Init(game, this);
            game.Changed += RefreshTanks;
            Set(Mode.Map);
            FitMap();
            Cam.fieldOfView = MapFov;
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

        // The terrace (HallLook), its stone texture, one reflection of it, then batched
        void BuildFloor()
        {
            HallLook.GardenCards(transform); // painted, unlit: not part of the baked scene
            if (Golden)
            {
                // its lighting (ambient, probes, reflection) is the scene's own: made active once loaded
                SceneManager.sceneLoaded += GoldenLoaded;
                SceneManager.LoadScene(GoldenScene, LoadSceneMode.Additive);
                HallLook.AtriumLife(transform, Vector3.zero, Floor1.MainTankRadius);
                return;
            }
            var room = new GameObject("Floor1").transform;
            room.SetParent(transform, false);
            HallLook.Terrace(room, transform);
            FloorColliders(room);
            HallLook.Surfaces(room);
            // One reflection of the terrace from the main tank, rendered once: the polished floor and glass pick it up
            var probe = new GameObject("Hall reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(room, false);
            probe.transform.position = V(0, 1.6f, 0);
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = false;
            probe.intensity = 0.55f;
            probe.size = V(2 * Floor1.Radius + 4, 10, 2 * Floor1.Radius + 4);
            probe.farClipPlane = 60f;
            probe.cullingMask = ~(1 << ItemVisuals.ItemLayer);
            probe.RenderProbe();
            StaticBatchingUtility.Combine(room.gameObject);
        }

        void GoldenLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GoldenScene) return;
            SceneManager.sceneLoaded -= GoldenLoaded;
            SceneManager.SetActiveScene(scene);
            LightProbes.Tetrahedralize(); // probes of an additively loaded scene join only after this
            Debug.Log($"[DearOcean] golden scene in: active {SceneManager.GetActiveScene().name}, ambient {RenderSettings.ambientMode} {RenderSettings.ambientEquatorColor}, " +
                      $"lightmaps {LightmapSettings.lightmaps.Length}, probes {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}");
        }

        // the main tank and its planter: a capsule much taller than the room is a plain cylinder (named here, so web
        // stripping keeps it); a slab under the terrace for taps (PickTank)
        public static void FloorColliders(Transform room)
        {
            var solid = new GameObject("AtriumTankCollider").AddComponent<CapsuleCollider>();
            solid.transform.SetParent(room, false);
            solid.radius = Floor1.MainTankRadius + 1.2f;
            solid.height = 20f;
            Kill(P(room, PrimitiveType.Cube, V(0, -0.1f, 0), V(2 * Floor1.Radius + 1, 0.2f, 2 * Floor1.Radius + 1), Color.white, solid: true).GetComponent<Renderer>());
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
            CullTanks(false);
            if (CurrentMode == Mode.Map && !InputLocked && !FreeCamera) MapInput();
            // fingers keep being counted: the one lifting off "나가기" (or a closing window) is still down when the map
            // takes over, and must not tap the tank under it (it opened the same tank again on phones, 2026-12-05)
            else { gesture = false; lastTouches = Input.touchCount; }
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

        const float WholePitch = 28f;
        float Out => Mathf.InverseLerp(homeDistance, mapFarthest, MapDistance); // 0 up to the opening view, 1 at B
        float MapPitch => MapDistance <= homeDistance ? Mathf.Lerp(WholePitch, 19f, Mathf.InverseLerp(MapClosest, homeDistance, MapDistance)) : Mathf.Lerp(19f, WholePitch, Out);

        // Past the opening view the middle slides to B's, so the whole terrace is in view at the end
        void MapPose(out Vector3 pos, out Quaternion rot)
        {
            rot = Quaternion.Euler(MapPitch, 0, 0);
            pos = Vector3.Lerp(MapTarget, wholeTarget, Out) - rot * Vector3.forward * MapDistance;
        }

        // Where a screen point meets the floor, seen from the map pose the camera is heading to (not its smoothed one, so a
        // drag does not feed back on itself)
        Vector3 Ground(Vector2 screen)
        {
            MapPose(out var pos, out var rot);
            float halfV = Mathf.Tan(MapFov * 0.5f * Mathf.Deg2Rad);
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
            float r = Floor1.Radius;
            MapTarget = new Vector3(Mathf.Clamp(MapTarget.x + by.x, -r, r), 0, Mathf.Clamp(MapTarget.z + by.z, -r, r));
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
            homeDistance = Mathf.Max(MapClosest, FitDistance());
            mapFarthest = Mathf.Max(homeDistance, WholeFit(out wholeTarget));
            if (MapDistance < 0) MapDistance = homeDistance;
            MapDistance = Mathf.Clamp(MapDistance, MapClosest, mapFarthest);
        }

        // The view the game opens on (A)
        public void ShowOpening()
        {
            MapTarget = HomeTarget;
            MapDistance = -1;
        }

        // Out to the whole terrace ("전체 보기": B)
        public void ShowWholeFloor()
        {
            MapTarget = HomeTarget;
            MapDistance = float.MaxValue; // FitMap clamps it to B's
        }

        // The distance that frames the whole terrace as the picture does: the railing to the sides, the back wall's top to
        // the gate's last step up and down (7.7 m either side of the middle, across the view; 7 cut the steps)
        float FitDistance()
        {
            float halfV = Mathf.Tan(MapFov * 0.5f * Mathf.Deg2Rad), halfH = halfV * Cam.aspect;
            return Mathf.Max((Floor1.Radius + 1.4f) / halfH, 7.7f / halfV);
        }

        // B's: the terrace's rim and railing, the back wall's top, the gate's steps down to the garden
        static readonly Vector3[] WholePoints = Enumerable.Range(0, 32).Select(i => Quaternion.Euler(0, i * 360f / 32, 0) * Vector3.forward * (Floor1.Radius + 0.6f))
            .SelectMany(p => p.z > 4 ? new[] { p, p + Vector3.up * 1.2f, p + Vector3.up * 6f } : new[] { p, p + Vector3.up * 1.2f })
            .Concat(new[] { new Vector3(-1.8f, HallLook.Garden, -Floor1.Radius - 2.7f), new Vector3(1.8f, HallLook.Garden, -Floor1.Radius - 2.7f) }).ToArray();

        // The closest camera at B's angle that has all of WholePoints inside 97% of the view, and the ground point it
        // looks at. Each edge of the view is a plane through the camera, so in the camera's axes every point bounds
        // the camera's place linearly; the tighter of the width and the height sets how far back it stands.
        float WholeFit(out Vector3 target)
        {
            var rot = Quaternion.Euler(WholePitch, 0, 0);
            var inv = Quaternion.Inverse(rot);
            float kv = Mathf.Tan(MapFov * 0.5f * Mathf.Deg2Rad) * 0.97f, kh = kv * Cam.aspect;
            float x0 = float.MinValue, x1 = float.MaxValue, y0 = float.MinValue, y1 = float.MaxValue;
            foreach (var p in WholePoints)
            {
                var q = inv * p;
                x0 = Mathf.Max(x0, q.x - kh * q.z);
                x1 = Mathf.Min(x1, q.x + kh * q.z);
                y0 = Mathf.Max(y0, q.y - kv * q.z);
                y1 = Mathf.Min(y1, q.y + kv * q.z);
            }
            var eye = rot * new Vector3((x0 + x1) / 2, (y0 + y1) / 2, Mathf.Min((x1 - x0) / (2 * kh), (y1 - y0) / (2 * kv)));
            float d = eye.y / Mathf.Sin(WholePitch * Mathf.Deg2Rad);
            target = eye + rot * Vector3.forward * d;
            return d;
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
                // up close the creatures show only through the window (the front is local -Z); the map sees every tank
                // through its glass, and keeps what the user put in them (AGENTS.md 9)
                bool inside = show && (map || view == Focus || view.transform.InverseTransformPoint(eye).z < 0);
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
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, map ? MapFov : ViewFov, 1 - Mathf.Exp(-8f * Time.deltaTime));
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
            var cull = new float[32];
            cull[HallLook.DecorLayer] = map ? 0 : HallLook.DecorDistance; // the map shows the lamps and plants all over (0: no limit)
            Cam.layerCullDistances = cull;
            // creatures are never hidden for distance (their renderers are not on ItemLayer anyway): on the map they
            // move at a lower rate instead (AGENTS.md 9)
            CreatureMotion.Far = map;
            Debug.Log($"[DearOcean] mode {m}{(Focus ? " " + Focus.tankId : "")}");
            ModeChanged?.Invoke();
        }
    }
}
