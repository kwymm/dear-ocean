using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DearOcean
{
    // Dev only: run a player build with "-shots <dir>" to play the main loop on a throwaway save and save screenshots.
    public sealed class DevShots : MonoBehaviour
    {
        string dir;
        GameBootstrap boot;

        public static bool Requested(out string dir)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shots");
            dir = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            return dir != null;
        }

        public void Run(GameBootstrap boot, string dir)
        {
            this.boot = boot;
            this.dir = dir;
            StartCoroutine(Flow());
        }

        static void Click(string label) => FindObjectsOfType<Button>(true).First(b => b.name == "Button:" + label).onClick.Invoke();

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
        }

        // Render cost of the current view over 60 frames, appended to perf.txt to hold against the phone budget.
        // Desktop frame times say little about phones; batches, triangles and GC per frame carry over.
        IEnumerator Perf(string name)
        {
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            float sum = 0, max = 0;
            double gpu = 0;
            int gpuFrames = 0;
            var timing = new FrameTiming[1];
            long b = 0, s = 0, t = 0, g = 0;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                FrameTimingManager.CaptureFrameTimings(); // GPU time where the platform reports it (Player Settings: frame timing stats)
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) { gpu += timing[0].gpuFrameTime; gpuFrames++; }
                sum += Time.unscaledDeltaTime;
                max = Mathf.Max(max, Time.unscaledDeltaTime);
                b = Math.Max(b, batches.LastValue); s = Math.Max(s, setPass.LastValue); t = Math.Max(t, tris.LastValue); g = Math.Max(g, gc.LastValue);
            }
            File.AppendAllText(Path.Combine(dir, "perf.txt"),
                $"{name}: frame avg {sum / 60 * 1000:F1} ms max {max * 1000:F1} ms, gpu {(gpuFrames > 0 ? (gpu / gpuFrames).ToString("F2") + " ms" : "n/a")}, batches {b}, setpass {s}, tris {t}, gc/frame {g} B\n");
        }

        void Teleport(Vector3 ground)
        {
            var cc = boot.World.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            boot.World.Player.transform.position = new Vector3(ground.x, 0, ground.z);
            cc.enabled = true;
        }

        // The whole floor from straight above with the ceiling off and every tank shown, to hold against the map
        IEnumerator MapShot()
        {
            var world = boot.World;
            var cam = world.Cam;
            world.FreeCamera = true;
            world.CullRadius = 1000;
            world.Ceiling.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = Floor1.Rows * Floor1.Cell / 2 + 1;
            cam.transform.SetPositionAndRotation(new Vector3(0, 30, 0), Quaternion.Euler(90, 0, 0));
            yield return new WaitForSeconds(0.6f);
            yield return Shot("00_map");
            yield return Perf("map_all_tanks");
            cam.orthographic = false;
            world.Ceiling.enabled = true;
            world.CullRadius = AquariumWorld.DefaultCullRadius;
            world.FreeCamera = false;
        }

        IEnumerator Flow()
        {
            var game = boot.Game;
            var world = boot.World;
            var ui = boot.Ui;
            yield return new WaitForSeconds(1.5f);
            yield return MapShot();
            yield return new WaitForSeconds(0.8f);
            yield return Shot("01_hall");
            yield return Perf("hall_start");
            // the golden scene (lobby and atrium tank) from a fixed camera: the walk camera's pose here before the look
            // pass of 2026-12-03, so looks can be compared at the same pose; then its cost without the look's extras
            world.FreeCamera = true;
            var fixedRot = Quaternion.Euler(12, 0, 0);
            world.Cam.fieldOfView = 48;
            world.Cam.transform.SetPositionAndRotation(Floor1.Start + Vector3.up * 1.25f + fixedRot * new Vector3(0.45f, 0, -3.2f), fixedRot);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("01g_golden_fixed");
            yield return Perf("golden_fixed");
            var extras = FindObjectsOfType<Light>().Where(l => l.type == LightType.Point).ToList();
            SceneLook.Volume.SetActive(false);
            extras.ForEach(l => l.enabled = false);
            yield return new WaitForSeconds(0.2f);
            yield return Shot("01h_golden_fixed_plain");
            yield return Perf("golden_fixed_without_post_and_point_lights");
            SceneLook.Volume.SetActive(true);
            extras.ForEach(l => l.enabled = true);
            // as a phone draws it (GameBootstrap): no HDR buffer, 80% resolution
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            urp.supportsHDR = false;
            urp.renderScale = 0.8f;
            SceneLook.MatchBuffer();
            yield return new WaitForSeconds(0.2f);
            yield return Shot("01i_golden_fixed_phone");
            yield return Perf("golden_fixed_phone_buffer");
            urp.supportsHDR = true;
            urp.renderScale = 1;
            SceneLook.MatchBuffer();
            // the tall hall: the tank, its crown and the ring of ceiling, looked up at from the plaza's south side
            world.Cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, -13.5f), Quaternion.Euler(-14, 0, 0));
            yield return new WaitForSeconds(0.3f);
            yield return Shot("01j_rotunda_up");
            yield return Perf("rotunda_up");
            world.FreeCamera = false;
            // the walk camera turns round: the side and the front of the hall must be closed too
            foreach (var turn in new[] { 90f, 180f })
            {
                world.ViewYaw = turn;
                yield return new WaitForSeconds(0.6f);
                yield return Shot($"01b_hall_turned_{turn:0}");
            }
            // more of the floor at walking height: the atrium, the long corridor, inside a hall, the lobby from the back
            foreach (var (name, spot, yaw) in new[]
            {
                ("01c_atrium", new Vector3(0, 0, -8.5f), 0f), ("01d_corridor", new Vector3(-33, 0, 6), 90f),
                ("01e_hall_subtropical", new Vector3(-29, 0, -2), -90f), ("01f_lobby_entrance", new Vector3(0, 0, -12), 180f),
            })
            {
                Teleport(spot);
                world.ViewYaw = yaw;
                yield return new WaitForSeconds(1.2f);
                yield return Shot(name);
                yield return Perf("floor_" + name.Substring(4));
                SceneLook.Volume.SetActive(false); // what the post-processing costs in this view
                yield return Perf("floor_" + name.Substring(4) + "_without_post");
                SceneLook.Volume.SetActive(true);
                if (name != "01d_corridor") continue;
                var points = FindObjectsOfType<Light>().Where(l => l.type == LightType.Point).ToList();
                points.ForEach(l => l.enabled = false);
                yield return Perf("floor_corridor_without_point_lights");
                points.ForEach(l => l.enabled = true);
                world.Pitch = 12;
                yield return new WaitForSeconds(0.6f);
                yield return Perf("floor_corridor_pitch12");
                world.Pitch = 7;
            }
            Teleport(Floor1.Start);
            world.ViewYaw = 0;
            yield return new WaitForSeconds(1f);

            Click("일기장");
            var fields = FindObjectsOfType<InputField>();
            fields.First(f => f.lineType == InputField.LineType.SingleLine).text = "비 오는 하루";
            fields.First(f => f.lineType != InputField.LineType.SingleLine).text = "오늘은 비가 내렸다.\n창밖을 오래 바라봤다.";
            Click("평온");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("02_diary");

            Click("나의 바다에 담기");
            yield return new WaitForSeconds(1.45f);
            yield return Shot("03_burst");
            yield return new WaitForSeconds(5f);
            yield return Shot("04_result");
            Click("돌아가기");

            // a few more entries so the bag and tanks have something in them
            for (int i = 0; i < 6; i++) game.WriteDiary(Guid.NewGuid().ToString("N"), "", "기록 " + i, new[] { "happy" }, "2026-12-02");
            foreach (var b in game.Data.batches) game.MarkRevealSeen(b.id);
            Click("가방");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("05_bag");
            ui.bag.Close();

            var cc = world.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            var tankC = world.ViewOf("tank_c");
            var front = tankC.transform.TransformPoint(new Vector3(0, 0, -tankC.inner.z / 2 - 0.8f));
            world.Player.transform.position = new Vector3(front.x, 0, front.z);
            cc.enabled = true;
            yield return new WaitForSeconds(1.2f);
            yield return Shot("06_near_tank");
            world.Player.transform.rotation = Quaternion.LookRotation(Vector3.back); // face the camera to check the model's facing
            yield return new WaitForSeconds(0.8f);
            yield return Shot("06b_player_front");
            world.Player.SetModel("player_male");
            yield return new WaitForSeconds(0.8f);
            yield return Shot("06c_player_male_front");
            world.Player.SetModel(game.Data.settings.character);

            world.Observe(world.ViewOf("tank_c"));
            world.BeginEdit();
            // make sure a species with a finished pipeline model is in the tank
            var t = game.Catalog.Get("fish_clownfish");
            for (int k = 0; k < 3; k++)
                game.Data.items.Add(new ItemInstance
                {
                    id = "dev_clownfish_" + k, templateId = t.id, category = t.category, name = t.baseName, description = t.description,
                    appearance = RewardService.BuildAppearance(t, k), location = ItemLocation.BAG, tankId = "", sourceDiaryId = "",
                });
            foreach (var item in game.Data.items.Where(i => i.templateId == "fish_clownfish").Concat(game.Data.items.Take(11))) world.Editor.Add(item);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("07_edit");
            world.Editor.NextTheme();
            yield return new WaitForSeconds(0.6f);
            yield return Shot("08_edit_winter");
            world.Editor.NextTheme();
            var error = world.Editor.Save();
            if (error != null) Debug.LogError("[DevShots] save failed: " + error);
            world.EndEdit();
            yield return new WaitForSeconds(2.5f);
            yield return Shot("09_observe");
            yield return Perf("observe_tank_c");

            // stress: extra clownfish (a finished, skinned pipeline model) in the watched tank, to see how far
            // the phone budget stretches; visuals only, the save is untouched
            var stressTank = world.ViewOf("tank_c");
            var fish = game.Catalog.Get("fish_clownfish");
            var look = game.Data.items.First(i => i.templateId == fish.id).appearance;
            var extra = new System.Collections.Generic.List<GameObject>();
            foreach (int n in new[] { 10, 30, 50 })
            {
                while (extra.Count < n)
                {
                    var go = ItemVisuals.Build(fish, look, 1f);
                    go.transform.SetParent(stressTank.items, false);
                    go.transform.localPosition = Vector3.Scale(stressTank.inner, new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f),
                        UnityEngine.Random.Range(0.2f, 0.8f), UnityEngine.Random.Range(-0.4f, 0.4f)));
                    go.AddComponent<CreatureMotion>().Setup(fish.animationProfile, stressTank.inner, fish.size * look.scale);
                    extra.Add(go);
                }
                yield return new WaitForSeconds(1.5f);
                if (n == 30) yield return Shot("09b_stress_30_fish");
                yield return Perf($"stress_plus_{n}_fish");
            }
            foreach (var go in extra) Destroy(go);

            world.Observe(world.ViewOf("tank_a"));
            world.BeginEdit();
            foreach (var item in game.QueryItems(BagView.BAG, "ALL", BagSort.NEWEST).Take(8)) world.Editor.Add(item);
            world.Editor.NextTheme();
            world.Editor.Save();
            world.EndEdit();
            yield return new WaitForSeconds(2.5f);
            yield return Shot("10_winter_tank");
            world.Observe(world.ViewOf("tank_b"));
            world.BeginEdit();
            foreach (var item in game.QueryItems(BagView.BAG, "ALL", BagSort.NEWEST).Take(10)) world.Editor.Add(item);
            world.Editor.Save();
            world.EndEdit();
            world.ExitToWalk();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("10b_hall_full");
            yield return Perf("hall_full");
            // From a couple of metres out in the hall, walk up to each tank's front: can the button be reached at every tank?
            foreach (var view in world.Tanks)
            {
                view.gameObject.SetActive(true); // a far tank is switched off, and so is its collider
                Teleport(view.transform.TransformPoint(new Vector3(0, 0, -view.inner.z / 2 - 2.2f)));
                var goal = view.transform.TransformPoint(new Vector3(0, 0, -view.inner.z / 2 - 0.6f));
                for (int i = 0; i < 600; i++)
                {
                    var d = goal - world.Player.transform.position;
                    d.y = 0;
                    if (d.magnitude < 0.05f) break;
                    cc.Move(Vector3.ClampMagnitude(d, 0.04f) + Vector3.down * 0.01f);
                }
                File.AppendAllText(Path.Combine(dir, "perf.txt"), $"walk to {view.tankId}: front distance {view.FrontDistance(world.Player.transform.position):F2} (button shows under 1.6)\n");
            }
            world.Observe(world.ViewOf("tank_b"));
            yield return new WaitForSeconds(2f);
            yield return Shot("12_observe_b");
            world.ExitToWalk();
            Teleport(new Vector3(14, 0, 0)); // the coral hall A, facing tank_b
            world.ViewYaw = 90;
            yield return new WaitForSeconds(1.5f);
            yield return Shot("13_coral_hall");

            // the three first tanks (one per size) in every shell style, then once more
            foreach (var pass in new[] { TankStyles.All.Length, 1 })
                foreach (var view in world.Tanks.Where(v => v.tankId.StartsWith("tank_")))
                    for (int k = 0; k < pass; k++)
                    {
                        world.Observe(view);
                        world.BeginEdit();
                        world.Editor.NextStyle();
                        world.Editor.Save();
                        world.EndEdit();
                        yield return new WaitForSeconds(1.2f);
                        if (pass > 1) yield return Shot($"15_{view.tankId}_{game.FindTank(view.tankId).styleId}");
                    }
            world.ExitToWalk();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("16_hall_restyled");

            Click("도감");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("11_dex");
            Application.Quit();
        }
    }
}
