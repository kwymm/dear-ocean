using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
            Ssao()?.SetActive(false);
            StartCoroutine(Array.IndexOf(Environment.GetCommandLineArgs(), "-polish") >= 0 ? Polish() : Flow());
        }

        // Visual polish (docs/graphics_overhaul/polish.md): run with "-shots <dir> -polish". The same fixed views every
        // step (same camera, same 1280x720), the lighting and materials actually in force, and each light source turned
        // off on its own on three views, to see what makes the terrace too bright. Ends the run.
        IEnumerator Polish()
        {
            var world = boot.World;
            yield return new WaitForSeconds(1.5f);
            Settings();
            Transform drum = world.ViewOf("tank_a").transform, curve = world.ViewOf("tank_c").transform;
            IEnumerator Map(Vector3 target, float distance)
            {
                if (world.CurrentMode != AquariumWorld.Mode.Map) world.ExitToMap();
                world.FreeCamera = false;
                world.MapTarget = target;
                world.MapDistance = distance;
                yield return new WaitForSeconds(1.5f);
            }
            IEnumerator Free(Vector3 pos, Vector3 look, float fov)
            {
                if (world.CurrentMode != AquariumWorld.Mode.Map) world.ExitToMap();
                world.FreeCamera = false;
                world.MapTarget = Vector3.zero; // every tank shown (CullTanks counts from the map's middle)
                world.MapDistance = world.MapClosest;
                yield return new WaitForSeconds(0.6f);
                world.FreeCamera = true;
                world.Cam.fieldOfView = fov;
                world.Cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                yield return new WaitForSeconds(0.5f);
            }
            IEnumerator Watch(string tank)
            {
                world.FreeCamera = false;
                world.Observe(world.ViewOf(tank));
                yield return new WaitForSeconds(2.5f);
            }
            var views = new (string name, Func<IEnumerator> pose)[]
            {
                ("p01_map_open", () => { world.ShowOpening(); return Map(world.MapTarget, world.MapDistance); }),
                ("p02_map_whole", () => { world.ShowWholeFloor(); return Map(world.MapTarget, world.MapDistance); }),
                ("p03_map_atrium", () => Map(Vector3.zero, 32f)),
                ("p04_map_closest", () => Map(new Vector3(-2.9f, 0, -6.2f), world.MapClosest)),
                ("p05_gate", () => Free(new Vector3(0, 3.4f, -19.5f), new Vector3(0, 1.4f, -10.5f), 40f)),
                ("p06_hall_props", () => Free(Bearing(122f) * 5.4f + Vector3.up * 2.2f, Bearing(80f) * 8.4f + Vector3.up * 0.8f, 48f)),
                ("p07_main_tank", () => Free(new Vector3(0, 5.2f, -13f), new Vector3(0, 2.4f, 0), 34f)),
                ("p08_main_tank_close", () => Free(new Vector3(0, 2.1f, -6.6f), new Vector3(0, 1.5f, 0), 40f)),
                ("p09_surface", () => Free(new Vector3(0, 9.5f, -8.5f), new Vector3(0, 4.2f, 0), 38f)),
                ("p10_drum_tank", () => Free(drum.TransformPoint(new Vector3(0, 2.2f, -4.2f)), drum.TransformPoint(new Vector3(0, 0.5f, 0)), 38f)),
                ("p11_curved_tank", () => Free(curve.TransformPoint(new Vector3(0, 2.6f, -5.2f)), curve.TransformPoint(new Vector3(0, 0.5f, 0.6f)), 40f)),
                ("p12_garden_edge", () => Free(Bearing(-120f) * 14.5f + Vector3.up * 4.5f, Bearing(-100f) * 8f, 44f)),
                ("p13_observe_b", () => Watch("tank_b")),
                ("p14_observe_c", () => Watch("tank_c")),
            };
            foreach (var (name, pose) in views)
            {
                yield return pose();
                yield return Shot(name);
            }

            // each source off on its own, on the opening map, the gate and a watched tank
            var key = FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            var post = SceneLook.Volume.GetComponent<Volume>().profile;
            post.TryGet(out Bloom bloom);
            var grade = post.components.Where(c => !(c is Bloom)).ToList();
            var probes = FindObjectsOfType<ReflectionProbe>();
            LightmapData[] maps = null;
            float reflection = RenderSettings.reflectionIntensity;
            var parts = new (string name, Action off, Action on)[]
            {
                ("base", () => { }, () => { }),
                ("key_off", () => key.enabled = false, () => key.enabled = true),
                ("baked_off", () => { maps = LightmapSettings.lightmaps; LightmapSettings.lightmaps = new LightmapData[0]; }, () => LightmapSettings.lightmaps = maps),
                ("reflections_off", () => { foreach (var p in probes) p.enabled = false; RenderSettings.reflectionIntensity = 0; },
                    () => { foreach (var p in probes) p.enabled = true; RenderSettings.reflectionIntensity = reflection; }),
                ("bloom_off", () => bloom.active = false, () => bloom.active = true),
                ("grade_off", () => grade.ForEach(c => c.active = false), () => grade.ForEach(c => c.active = true)),
                ("post_off", () => SceneLook.Volume.SetActive(false), () => SceneLook.Volume.SetActive(true)),
            };
            foreach (var i in new[] { 0, 4, 12 })
            {
                yield return views[i].pose();
                foreach (var (name, off, on) in parts)
                {
                    off();
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot($"x_{views[i].name.Substring(4)}_{name}");
                    on();
                }
            }
            // what veils a tank's life (step 4): each layer in front of it or over it off on its own
            Renderer[] With(string shader) => FindObjectsOfType<Renderer>().Where(r => r.enabled && r.sharedMaterials.Any(m => m && m.shader.name == shader)).ToArray();
            var glassMats = With("DearOcean/TankGlass").SelectMany(r => r.sharedMaterials).Where(m => m && m.shader.name == "DearOcean/TankGlass").Distinct().ToList();
            var glassSaved = glassMats.Select(m => (m, tint: m.GetColor("_BaseColor"), far: m.GetColor("_FarTint"))).ToList();
            Renderer[] hidden = null;
            var layers = new (string name, Action off, Action on)[]
            {
                ("base", () => { }, () => { }),
                ("glass_off", () => { hidden = With("DearOcean/TankGlass"); foreach (var r in hidden) r.enabled = false; }, () => { foreach (var r in hidden) r.enabled = true; }),
                ("glass_tint_off", () => glassSaved.ForEach(g => g.m.SetColor("_BaseColor", new Color(g.tint.r, g.tint.g, g.tint.b, 0))), () => glassSaved.ForEach(g => g.m.SetColor("_BaseColor", g.tint))),
                ("glass_far_off", () => glassSaved.ForEach(g => g.m.SetColor("_FarTint", new Color(g.far.r, g.far.g, g.far.b, 0))), () => glassSaved.ForEach(g => g.m.SetColor("_FarTint", g.far))),
                ("surface_off", () => { hidden = With("DearOcean/WaterSurface"); foreach (var r in hidden) r.enabled = false; }, () => { foreach (var r in hidden) r.enabled = true; }),
                ("rays_off", () => { hidden = With("DearOcean/LightShaft"); foreach (var r in hidden) r.enabled = false; }, () => { foreach (var r in hidden) r.enabled = true; }),
                ("caustics_off", () => { hidden = With("DearOcean/Caustics"); foreach (var r in hidden) r.enabled = false; }, () => { foreach (var r in hidden) r.enabled = true; }),
            };
            foreach (var i in new[] { 1, 3, 12 })
            {
                yield return views[i].pose();
                foreach (var (name, layerOff, layerOn) in layers)
                {
                    layerOff();
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot($"z_{views[i].name.Substring(4)}_{name}");
                    layerOn();
                }
            }
            // the map camera's framings beside the picked map (directive 8; runtime only, nothing kept): A moved back and
            // down to take in the gate's steps, and B's framing in orthographic and in a narrow perspective (A and B as
            // they are: p01, p02)
            IEnumerator Frame(Vector3 pos, Vector3 forward, float fov, float ortho)
            {
                yield return Free(pos, pos + forward, fov);
                world.Cam.orthographic = ortho > 0;
                world.Cam.orthographicSize = ortho;
                yield return new WaitForSeconds(0.3f);
            }
            var a = Quaternion.Euler(19f, 0, 0) * Vector3.forward;
            yield return Frame(new Vector3(0, 0, -0.8f) - a * 46f, a, 19f, 0);
            yield return Shot("c_map_open_with_steps");
            yield return views[1].pose();
            var b = world.Cam.transform.forward;
            var eye = world.Cam.transform.position;
            float toGround = eye.y / -b.y, half = Mathf.Tan(19f * 0.5f * Mathf.Deg2Rad);
            var middle = eye + b * toGround;
            yield return Frame(eye, b, 19f, toGround * half);
            yield return Shot("c_map_whole_ortho");
            yield return Frame(middle - b * toGround * half / Mathf.Tan(5.5f * Mathf.Deg2Rad), b, 11f, 0);
            yield return Shot("c_map_whole_narrow11");
            world.Cam.orthographic = false;
            yield return views[0].pose();
            yield return Perf("map_open");
            yield return views[1].pose();
            yield return Perf("map_whole");
            yield return views[12].pose();
            yield return Perf("observe_b");
            Application.Quit();
        }

        // The lighting, post-processing and materials in force (settings.txt, materials.txt): read before changing them
        void Settings()
        {
            var s = new System.Text.StringBuilder();
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            s.AppendLine($"quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, shadowmask {QualitySettings.shadowmaskMode}, lod bias {QualitySettings.lodBias}; " +
                         $"URP HDR {urp.supportsHDR}, render scale {urp.renderScale}, MSAA {urp.msaaSampleCount}, shadow distance {urp.shadowDistance}, color space {QualitySettings.activeColorSpace}");
            var lights = FindObjectsOfType<Light>();
            foreach (var l in lights.Where(l => l.type == LightType.Directional || !l.bakingOutput.isBaked))
                s.AppendLine($"light {l.name} {l.type} {l.bakingOutput.lightmapBakeType} baked {l.bakingOutput.isBaked} {l.bakingOutput.mixedLightingMode}: intensity {l.intensity}, " +
                             $"colour {l.color} temp {(l.useColorTemperature ? l.colorTemperature : 0)}, euler {l.transform.eulerAngles}, shadows {l.shadows} strength {l.shadowStrength}, range {l.range}");
            var baked = lights.Where(l => l.bakingOutput.isBaked && l.type != LightType.Directional).ToList();
            s.AppendLine($"baked point lights {baked.Count}: " + string.Join("; ", baked.GroupBy(l => (l.color, l.intensity, l.range)).Select(g => $"{g.Count()} x colour {g.Key.color} intensity {g.Key.intensity} range {g.Key.range}")));
            s.AppendLine($"ambient {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} equator {RenderSettings.ambientEquatorColor} ground {RenderSettings.ambientGroundColor} " +
                         $"intensity {RenderSettings.ambientIntensity}; reflection {RenderSettings.defaultReflectionMode} intensity {RenderSettings.reflectionIntensity} bounces {RenderSettings.reflectionBounces}; fog {RenderSettings.fog}");
            s.AppendLine($"lightmaps {LightmapSettings.lightmaps.Length} ({string.Join(", ", LightmapSettings.lightmaps.Select(m => m.lightmapColor ? $"{m.lightmapColor.width} {m.lightmapColor.graphicsFormat}" : "-"))}), " +
                         $"mode {LightmapSettings.lightmapsMode}, probes {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}");
            var renderers = FindObjectsOfType<Renderer>();
            s.AppendLine($"renderers {renderers.Length}: lightmapped {renderers.Count(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65534)}, " +
                         $"probe-lit {renderers.Count(r => r.lightProbeUsage != LightProbeUsage.Off && (r.lightmapIndex < 0 || r.lightmapIndex >= 65534))}");
            foreach (var p in FindObjectsOfType<ReflectionProbe>())
                s.AppendLine($"reflection probe {p.name} {p.mode} intensity {p.intensity} resolution {p.resolution} hdr {p.hdr} size {p.size} baked {(p.bakedTexture ? p.bakedTexture.name : "-")}");
            foreach (var c in SceneLook.Volume.GetComponent<Volume>().profile.components)
                s.AppendLine($"post {c.GetType().Name} active {c.active}: " + string.Join(", ", c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)
                    .Where(f => typeof(VolumeParameter).IsAssignableFrom(f.FieldType)).Select(f => (f.Name, p: (VolumeParameter)f.GetValue(c)))
                    .Where(x => x.p.overrideState).Select(x => $"{x.Name} {x.p.GetType().GetProperty("value")?.GetValue(x.p)}")));
            var cam = boot.World.Cam;
            s.AppendLine($"camera fov {cam.fieldOfView}, position {cam.transform.position}, euler {cam.transform.eulerAngles}, post {cam.GetUniversalAdditionalCameraData().renderPostProcessing}, " +
                         $"AA {cam.GetUniversalAdditionalCameraData().antialiasing}, clear {cam.clearFlags} {cam.backgroundColor}");
            File.WriteAllText(Path.Combine(dir, "settings.txt"), s.ToString());

            // every material on screen once: shader, base colour, texture, smoothness, metallic, emission
            var m = new System.Text.StringBuilder();
            foreach (var g in renderers.SelectMany(r => r.sharedMaterials.Where(x => x).Select(x => (x, r))).GroupBy(x => x.x).OrderBy(g => g.Key.shader.name))
            {
                var mat = g.Key;
                string F(string p) => mat.HasProperty(p) ? mat.GetFloat(p).ToString("F2") : "-";
                string C(string p) => mat.HasProperty(p) ? "#" + ColorUtility.ToHtmlStringRGB(mat.GetColor(p)) : "-";
                m.AppendLine($"{mat.name} | {mat.shader.name} | base {C("_BaseColor")} tex {(mat.mainTexture ? mat.mainTexture.name : "-")} | smooth {F("_Smoothness")} metal {F("_Metallic")} " +
                             $"metalmap {(mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") ? "yes" : "no")} | emission {(mat.IsKeywordEnabled("_EMISSION") ? C("_EmissionColor") : "off")} | " +
                             $"{g.Count()} renderers, e.g. {g.First().r.name}");
            }
            File.WriteAllText(Path.Combine(dir, "materials.txt"), m.ToString());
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
            var gpu = new System.Collections.Generic.List<double>();
            var timing = new FrameTiming[1];
            long b = 0, s = 0, t = 0, g = 0;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                FrameTimingManager.CaptureFrameTimings(); // GPU time where the platform reports it (Player Settings: frame timing stats)
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) gpu.Add(timing[0].gpuFrameTime);
                sum += Time.unscaledDeltaTime;
                max = Mathf.Max(max, Time.unscaledDeltaTime);
                b = Math.Max(b, batches.LastValue); s = Math.Max(s, setPass.LastValue); t = Math.Max(t, tris.LastValue); g = Math.Max(g, gc.LastValue);
            }
            File.AppendAllText(Path.Combine(dir, "perf.txt"),
                $"{name}: frame avg {sum / 60 * 1000:F1} ms max {max * 1000:F1} ms, gpu {(gpu.Count > 0 ? $"{gpu.Average():F2} ms (median {gpu.OrderBy(x => x).ElementAt(gpu.Count / 2):F2})" : "n/a")}, batches {b}, setpass {s}, tris {t}, gc/frame {g} B\n");
        }

        // GPU memory of the textures loaded now, worked out from their sizes, formats and mip levels (works in release
        // builds, unlike the profiler's per-object sizes). Download size is measured apart, on the web build's files.
        void TextureMemory()
        {
            long Size(Texture2D tex)
            {
                long n = 0;
                for (int m = 0; m < tex.mipmapCount; m++)
                    n += UnityEngine.Experimental.Rendering.GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, tex.width >> m), Mathf.Max(1, tex.height >> m), tex.graphicsFormat);
                return n;
            }
            var all = Resources.FindObjectsOfTypeAll<Texture2D>();
            // the baked light's share (golden scene): lightmaps and shadowmasks
            var baked = LightmapSettings.lightmaps.SelectMany(m => new[] { m.lightmapColor, m.shadowMask }).Where(x => x).ToArray();
            File.AppendAllText(Path.Combine(dir, "perf.txt"), $"textures loaded: {all.Length}, about {all.Sum(Size) / 1048576f:F1} MB of GPU memory; " +
                $"lightmaps {baked.Sum(Size) / 1048576f:F1} MB ({string.Join(", ", baked.Select(x => $"{x.width} {x.graphicsFormat}"))})\n");
            Debug.Log("[DearOcean] biggest textures: " + string.Join("; ", all.OrderByDescending(Size).Take(10).Select(x => $"{x.name} {x.width} {x.graphicsFormat} {Size(x) / 1048576f:F1}")));
        }

        // The map as the game opens (the whole floor), as a phone draws it, closer in, and whether a tap on each tank
        // opens that tank. The whole-floor view is the golden scene since the walking character went (2026-12-04).
        IEnumerator MapShots()
        {
            var world = boot.World;
            yield return Shot("00_map");
            yield return Perf("map_whole");
            TextureMemory();
            SceneLook.Volume.SetActive(false); // what the post-processing costs here
            yield return Perf("map_whole_without_post");
            SceneLook.Volume.SetActive(true);
            // pulled all the way out ("전체 보기"): the whole terrace with the gate's steps (camera B, the user's pick)
            world.ShowWholeFloor();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("00b_map_zoomed_out");
            yield return Perf("map_zoomed_out");
            world.ShowOpening();
            yield return new WaitForSeconds(1.5f);
            // what the hall's decor (lamps, plants, signs, the atrium's rocks and fish) and the tanks each cost here
            var cull = world.Cam.layerCullDistances;
            var keep = cull[HallLook.DecorLayer];
            cull[HallLook.DecorLayer] = 0.01f;
            world.Cam.layerCullDistances = cull;
            yield return Perf("map_whole_without_decor");
            cull[HallLook.DecorLayer] = keep;
            world.Cam.layerCullDistances = cull;
            var tankParts = world.Tanks.SelectMany(v => v.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
            tankParts.ForEach(r => r.enabled = false);
            yield return Perf("map_whole_without_tanks");
            tankParts.ForEach(r => r.enabled = true);
            foreach (var view in world.Tanks)
            {
                var at = world.Cam.WorldToScreenPoint(view.transform.position + Vector3.up * 0.8f);
                var picked = at.z > 0 ? world.PickTank(at) : null;
                File.AppendAllText(Path.Combine(dir, "perf.txt"), $"tap {view.tankId} from the whole map: {(picked == view ? "ok" : "picked " + (picked ? picked.tankId : "nothing"))}\n");
            }
            foreach (var (name, target, distance) in new[]
            {
                ("01_map_atrium", new Vector3(0, 0, 0), 32f), ("01b_map_left_tanks", new Vector3(-7, 0, 1), 27f),
                ("01c_map_closest", new Vector3(-2.9f, 0, -6.2f), world.MapClosest),
            })
            {
                world.MapTarget = target;
                world.MapDistance = distance;
                yield return new WaitForSeconds(1.2f);
                yield return Shot(name);
                yield return Perf(name.Substring(name.IndexOf('_') + 1));
            }
            yield return GoldenShots(world);
            world.ShowOpening();
            yield return new WaitForSeconds(1.2f);
        }

        // URP's screen-space AO: the dev build ships it switched on to keep its shaders (ProjectSetup.BuildWindows); it
        // stays off except in Features. The renderer list is not public in URP 14.
        static ScriptableRendererFeature Ssao()
        {
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var data = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(urp);
            return data[0].rendererFeatures.FirstOrDefault(f => f && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
        }

        // Phase 6 (docs/graphics_overhaul/phase6_perf.md): each runtime profile, then each effect on its own from
        // Desktop Development, on the filled map and in a watched tank. PC numbers: they rank the costs, not phone costs.
        IEnumerator Features(AquariumWorld world)
        {
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var post = SceneLook.Volume.GetComponent<Volume>().profile;
            post.TryGet(out Bloom bloom);
            var cam = world.Cam.GetUniversalAdditionalCameraData();
            var ao = Ssao();
            void Aa(int msaa, AntialiasingMode mode) { urp.msaaSampleCount = msaa; cam.antialiasing = mode; }
            // GPU time again at twice the resolution: at 1280x720 this PC's GPU idles, and its clocks, not the effect, set the time
            IEnumerator Loaded(string name)
            {
                float scale = urp.renderScale;
                urp.renderScale = Mathf.Min(2f, scale * 2f);
                yield return new WaitForSeconds(0.3f);
                yield return Perf(name + "_x2");
                urp.renderScale = scale;
            }
            void Hdr(bool on) { urp.supportsHDR = on; SceneLook.MatchBuffer(); }
            var effects = new (string name, Action on, Action off)[]
            {
                ("base", () => { }, () => { }),
                ("hdr_off", () => Hdr(false), () => Hdr(true)),
                ("bloom_off", () => bloom.active = false, () => bloom.active = true),
                ("tonemap_neutral", () => post.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral), () => post.Remove<Tonemapping>()),
                ("tonemap_aces", () => post.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES), () => post.Remove<Tonemapping>()),
                ("post_off", () => SceneLook.Volume.SetActive(false), () => SceneLook.Volume.SetActive(true)),
                ("ssao", () => ao?.SetActive(true), () => ao?.SetActive(false)),
                ("msaa_off", () => Aa(1, AntialiasingMode.None), () => Aa(2, AntialiasingMode.None)),
                ("msaa_4", () => Aa(4, AntialiasingMode.None), () => Aa(2, AntialiasingMode.None)),
                ("fxaa", () => Aa(1, AntialiasingMode.FastApproximateAntialiasing), () => Aa(2, AntialiasingMode.None)),
                ("smaa", () => Aa(1, AntialiasingMode.SubpixelMorphologicalAntiAliasing), () => Aa(2, AntialiasingMode.None)),
                ("base_again", () => { }, () => { }), // how far the same frame drifts between runs
            };
            foreach (var (pose, show) in new (string, Action)[] { ("map", world.ShowOpening), ("tank", () => world.Observe(world.ViewOf("tank_b"))) })
            {
                show();
                yield return new WaitForSeconds(2f);
                foreach (Profile p in Enum.GetValues(typeof(Profile)))
                {
                    GraphicsProfile.Apply(p);
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot($"20_{pose}_profile_{p}");
                    yield return Perf($"{pose}_profile_{p}");
                    yield return Loaded($"{pose}_profile_{p}");
                }
                GraphicsProfile.Apply(Profile.DesktopDevelopment);
                foreach (var (name, on, off) in effects)
                {
                    on();
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot($"21_{pose}_{name}");
                    yield return Perf($"{pose}_{name}");
                    yield return Loaded($"{pose}_{name}");
                    off();
                }
            }
            world.ExitToMap();
        }

        static Vector3 Bearing(float deg) => Quaternion.Euler(0, deg, 0) * Vector3.forward; // 0 north, 90 east (as HallLook)

        // Golden scene close-ups for the graphics overhaul (docs/graphics_overhaul): fixed poses, so every run compares
        // the same frame: the main tank, its water from above, and a drum and a curved tank of the terrace
        IEnumerator GoldenShots(AquariumWorld world)
        {
            world.MapTarget = Vector3.zero; // keeps every tank shown (CullTanks counts from the map's middle)
            world.MapDistance = world.MapClosest;
            yield return new WaitForSeconds(0.6f);
            world.FreeCamera = true;
            Transform drum = world.ViewOf("tank_a").transform, curve = world.ViewOf("tank_c").transform;
            foreach (var (name, pos, look, fov) in new[]
            {
                ("g1_main_tank", new Vector3(0, 5.2f, -13f), new Vector3(0, 2.4f, 0), 34f),
                ("g2_main_tank_surface", new Vector3(0, 9.5f, -8.5f), new Vector3(0, 4.2f, 0), 38f),
                ("g3_drum_tank", drum.TransformPoint(new Vector3(0, 2.2f, -4.2f)), drum.TransformPoint(new Vector3(0, 0.5f, 0)), 38f),
                ("g4_curved_tank", curve.TransformPoint(new Vector3(0, 2.6f, -5.2f)), curve.TransformPoint(new Vector3(0, 0.5f, 0.6f)), 40f),
                // Phase 3 (PBR, LODs): the east side's bench, hydrangea, trees and lanterns; the main tank's corals and fish
                ("g5_hall_props", Bearing(122f) * 5.4f + Vector3.up * 2.2f, Bearing(80f) * 8.4f + Vector3.up * 0.8f, 48f),
                ("g6_main_tank_close", new Vector3(0, 2.1f, -6.6f), new Vector3(0, 1.5f, 0), 40f),
            })
            {
                world.Cam.fieldOfView = fov;
                world.Cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                yield return new WaitForSeconds(0.5f);
                yield return Shot(name);
                yield return Perf(name.Substring(3));
            }
            world.FreeCamera = false;
        }

        IEnumerator Flow()
        {
            var game = boot.Game;
            var world = boot.World;
            var ui = boot.Ui;
            yield return new WaitForSeconds(1.5f);
            yield return MapShots();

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
            ui.bag.ShowDetail(game.Data.items.First(i => i.location == ItemLocation.BAG));
            yield return new WaitForSeconds(0.3f);
            yield return Shot("06_item");
            FindObjectsOfType<Button>().First(b => b.name == "Button:닫기" && b.gameObject.activeInHierarchy).onClick.Invoke();
            ui.bag.Close();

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
            world.ExitToMap();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("10b_map_full");
            yield return Perf("map_full");
            // what keeping every creature in sight on the map costs (AGENTS.md 9): the rule before 2026-12-05 hid them
            // past 1.25 x the closest map distance
            var hide = world.Cam.layerCullDistances;
            hide[ItemVisuals.ItemLayer] = world.MapClosest * 1.25f;
            world.Cam.layerCullDistances = hide;
            yield return Perf("map_full_creatures_hidden_old_rule");
            hide[ItemVisuals.ItemLayer] = 0;
            world.Cam.layerCullDistances = hide;
            world.MapTarget = new Vector3(-7, 0, 1); // the left tanks, closer: creatures show from here
            world.MapDistance = 27;
            yield return new WaitForSeconds(1.2f);
            yield return Shot("10c_map_left_full");
            yield return Perf("map_left_full");
            yield return Features(world);
            world.Observe(world.ViewOf("tank_b"));
            yield return new WaitForSeconds(2f);
            yield return Shot("12_observe_b");
            // the second button style the user picked (설정 → 버튼 모양), then back to the first
            UIKit.SetStyle(1);
            yield return Shot("12b_observe_b_pearl");
            world.BeginEdit();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("12c_edit_pearl");
            world.EndEdit();
            world.ExitToMap();
            world.ShowOpening();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("12d_map_pearl");
            Click("가방");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("12e_bag_pearl");
            ui.bag.Close();
            UIKit.SetStyle(0);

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
            world.ExitToMap();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("16_map_restyled");

            Click("도감");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("11_dex");
            Click("설정");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("13_settings");
            ui.Confirm("이 기록을 지울까요?\n글과 감정은 사라지고, 아이템은 가방과 수조에 그대로 남아요.", "지우기", () => { });
            yield return new WaitForSeconds(0.3f);
            yield return Shot("14_confirm");
            Application.Quit();
        }
    }
}
