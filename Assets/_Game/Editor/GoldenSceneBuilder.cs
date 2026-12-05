using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using UnityEngine.Rendering;
using GI = UnityEngine.Experimental.GlobalIllumination;
using Lightmapping = UnityEditor.Lightmapping;

namespace DearOcean.EditorTools
{
    // Phase 4 of the graphics overhaul (docs/graphics_overhaul/phase4_lighting.md, AGENTS.md 8): the terrace's fixed
    // parts, built by the same code as at run time (HallLook), saved in a scene of their own and lit by baked light:
    // - the key light mixed (shadowmask): it still lights everything in real time (the polished floor keeps its
    //   highlights; subtractive baked them away and the floor went matte, 2026-12-05), the static parts' shadows and
    //   bounce are baked: soft and seen from the map's distance too, past the real-time shadows' 12 m
    // - a baked light where each lamp and each tank's water lit the floor (HallLook.BakedLights), in place of the drawn
    //   pools and contact shadows; lamp glass and glowing bands add their emission. Their falloff is linear: wide soft
    //   pools as the concept paints them; the physical inverse square burnt the pillars beside the gate lamps white
    // - light probes over the terrace for what moves and for the small parts; one baked reflection
    // Large procedural surfaces get lightmap UVs here; models (FBX) and small decor take their light from the probes.
    // AquariumWorld loads it additively in place of building the terrace (with -runtime it builds it as before). Rebuild
    // it (menu Dear Ocean/Build golden scene) after changing the terrace in HallLook: the scene keeps what was baked.
    public static class GoldenSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Golden_Terrace.unity";
        const string LightingPath = "Assets/_Game/Scenes/Golden_Terrace.lighting";

        [MenuItem("Dear Ocean/Build golden scene (baked terrace)")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HallLook.Baked = true;
            try
            {
                HallLook.Finishes();
                var root = new GameObject("Golden terrace").transform;
                SceneLook.Lighting(root);
                var key = root.GetComponentInChildren<Light>();
                key.lightmapBakeType = LightmapBakeType.Mixed;
                key.shadowAngle = 2.5f; // soft baked shadows
                var room = new GameObject("Floor1").transform;
                room.SetParent(root, false);
                HallLook.Terrace(room, room);
                AquariumWorld.FloorColliders(room);
                HallLook.Surfaces(room);
                var lights = new GameObject("Baked lights").transform;
                lights.SetParent(root, false);
                foreach (var (at, color, range, intensity) in HallLook.BakedLights)
                {
                    var l = SceneLook.Point(lights, at, color, range, intensity);
                    l.lightmapBakeType = LightmapBakeType.Baked;
                    l.shadows = LightShadows.Soft;
                    l.shadowRadius = 0.12f;
                }
                MarkStatic(room);
                Probes(root, room);
                Reflection(root);
                Settings();
                EditorSceneManager.SaveScene(scene, ScenePath);
                // URP hands the lightmapper its lights when it starts (inverse square): start it, then replace that
                var probeCam = new GameObject("start the pipeline").AddComponent<Camera>();
                probeCam.Render();
                Object.DestroyImmediate(probeCam.gameObject);
                GI.Lightmapping.SetDelegate(LinearPoints);
                Debug.Log($"[DearOcean] golden scene: lights delegate set, pipeline {RenderPipelineManager.currentPipeline?.GetType().Name}");
                if (!Lightmapping.Bake()) throw new System.Exception("Golden scene: the bake failed");
                CompressShadowmasks();
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log($"[DearOcean] golden scene: {HallLook.BakedLights.Count} baked lights, {LightmapSettings.lightmaps.Length} lightmaps " +
                          string.Join(", ", LightmapSettings.lightmaps.Select(m => m.lightmapColor ? $"{m.lightmapColor.width}x{m.lightmapColor.height}" : "-")));
            }
            finally
            {
                HallLook.Baked = false;
                GI.Lightmapping.ResetDelegate();
            }
        }

        // The lights as the lightmapper sees them (as URP's own delegate gives them), point lights with linear falloff
        static readonly GI.Lightmapping.RequestLightsDelegate LinearPoints = (requests, output) =>
        {
            for (int i = 0; i < requests.Length; i++)
            {
                var l = requests[i];
                var ld = new LightDataGI();
                LightmapperUtils.Extract(l, out Cookie cookie);
                switch (l.type)
                {
                    case UnityEngine.LightType.Directional:
                        var d = new DirectionalLight();
                        LightmapperUtils.Extract(l, ref d);
                        ld.Init(ref d, ref cookie);
                        break;
                    case UnityEngine.LightType.Point:
                        var p = new PointLight();
                        LightmapperUtils.Extract(l, ref p);
                        ld.Init(ref p, ref cookie);
                        break;
                    case UnityEngine.LightType.Spot:
                        var s = new SpotLight();
                        LightmapperUtils.Extract(l, ref s);
                        ld.Init(ref s, ref cookie);
                        break;
                    default:
                        ld.InitNoBake(l.GetInstanceID());
                        break;
                }
                ld.falloff = l.type == UnityEngine.LightType.Point ? GI.FalloffType.Linear : GI.FalloffType.InverseSquared;
                if (i == 0) Debug.Log($"[DearOcean] golden scene: the lightmapper takes {requests.Length} lights, point falloff linear");
                output[i] = ld;
            }
        };

        static void MarkStatic(Transform room)
        {
            var unwrapped = new HashSet<Mesh>();
            var builtins = new Dictionary<Mesh, Mesh>();
            int mapped = 0, probed = 0;
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                // opaque URP surfaces take part in the bake; glass, water, beams and caustics (our shaders) do not
                bool lit = r.sharedMaterials.All(m => m && m.shader.name.StartsWith("Universal Render Pipeline/") && m.renderQueue < 2450);
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (lit) flags |= StaticEditorFlags.ContributeGI;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                if (!lit) continue;
                foreach (var m in r.sharedMaterials)
                    if (m.IsKeywordEnabled("_EMISSION")) m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                var f = r.GetComponent<MeshFilter>();
                var mesh = f ? f.sharedMesh : null;
                // the walls, piers and posts are Unity's own cube and cylinder: one copy of each with lightmap UVs
                if (mesh && AssetDatabase.GetAssetPath(mesh).StartsWith("Library/unity default resources"))
                {
                    if (!builtins.TryGetValue(mesh, out var copy))
                    {
                        copy = Object.Instantiate(mesh);
                        copy.name = mesh.name + " (lightmapped)";
                        builtins[mesh] = copy;
                    }
                    f.sharedMesh = mesh = copy;
                }
                // procedural surfaces get lightmap UVs; models (FBX) and small decor use the probes
                bool own = mesh && !AssetDatabase.Contains(mesh);
                if (own && r.gameObject.layer != HallLook.DecorLayer)
                {
                    if (unwrapped.Add(mesh)) Unwrapping.GenerateSecondaryUVSet(mesh);
                    r.receiveGI = ReceiveGI.Lightmaps;
                    mapped++;
                }
                else
                {
                    r.receiveGI = ReceiveGI.LightProbes;
                    probed++;
                }
            }
            Debug.Log($"[DearOcean] golden scene: {mapped} surfaces in lightmaps ({unwrapped.Count} meshes unwrapped), {probed} lit by probes");
        }

        // a grid over the terrace at the heights things stand, swim and hang (2 m apart), less the points inside something
        // solid (a probe inside a planter sees its back faces: black). The lowest layer is just over the floor: below the
        // lowest layer the probes give nothing (the tank stands' centres, 0.22 m up, went dark brown under a 0.3 m layer)
        static void Probes(Transform root, Transform room)
        {
            var temp = new List<MeshCollider>();
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>())
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || !GameObjectUtility.GetStaticEditorFlags(r.gameObject).HasFlag(StaticEditorFlags.ContributeGI)) continue;
                var c = r.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = f.sharedMesh;
                temp.Add(c);
            }
            Physics.SyncTransforms();
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var axes = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            bool Inside(Vector3 p) => axes.Count(d => Physics.Raycast(p, d, out var hit, 40f) && Vector3.Dot(hit.normal, d) > 0) >= 3;
            var points = new List<Vector3>();
            int dropped = 0;
            void Add(Vector3 p)
            {
                if (Inside(p)) dropped++;
                else points.Add(p);
            }
            float r0 = Floor1.Radius + 0.5f;
            for (float x = -r0; x <= r0; x += 2f)
                for (float z = -r0; z <= r0; z += 2f)
                {
                    if (x * x + z * z > r0 * r0) continue;
                    foreach (float y in new[] { 0.08f, 0.6f, 1.3f, 2.8f, 4.8f }) Add(new Vector3(x, y, z));
                }
            // a ring at the terrace's edge (the railing, its lanterns and the pots and trees by it) and over the garden
            // just outside, and the gate and its stairs: past the grid these sampled outside the probes' hull and went
            // black in the key light's shadow (visual polish 2026-12-05: the gate's pots and banners, a tree by the railing)
            for (int i = 0; i < 48; i++)
            {
                var d = Quaternion.Euler(0, i * 7.5f, 0) * Vector3.forward;
                foreach (float y in new[] { 0.08f, 0.6f, 1.3f, 2.8f }) Add(d * (Floor1.Radius - 0.4f) + Vector3.up * y);
                foreach (float y in new[] { 0.3f, 1.4f, 2.6f }) Add(d * (Floor1.Radius + 2.2f) + Vector3.up * (HallLook.Garden + y));
            }
            for (float x = -3f; x <= 3f; x += 1.5f)
                for (float z = -15f; z <= -11f; z += 1.3f)
                    foreach (float y in new[] { 0.4f, 1.3f, 2.4f, 3.6f }) Add(new Vector3(x, HallLook.Garden + y, z));
            Physics.queriesHitBackfaces = backfaces;
            foreach (var c in temp) Object.DestroyImmediate(c);
            var group = new GameObject("Light probes").AddComponent<LightProbeGroup>();
            group.transform.SetParent(root, false);
            group.probePositions = points.ToArray();
            Debug.Log($"[DearOcean] golden scene: {points.Count} light probes ({dropped} inside solid parts left out)");
        }

        // A shadowmask holds the key light's mask in its red channel (the one mixed light): one compressed channel per
        // platform. The importer left them RGBA4444, 13.4 MB of the 20 MB of lightmaps (2026-12-05)
        static void CompressShadowmasks()
        {
            var formats = new[]
            {
                ("Standalone", TextureImporterFormat.BC4), ("WebGL", TextureImporterFormat.DXT1),
                ("Android", TextureImporterFormat.EAC_R), ("iPhone", TextureImporterFormat.EAC_R),
            };
            foreach (var m in LightmapSettings.lightmaps)
            {
                if (!m.shadowMask) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(m.shadowMask));
                foreach (var (platform, format) in formats)
                {
                    var s = importer.GetPlatformTextureSettings(platform);
                    s.overridden = true;
                    s.format = format;
                    s.maxTextureSize = Mathf.Max(m.shadowMask.width, m.shadowMask.height);
                    importer.SetPlatformTextureSettings(s);
                }
                importer.SaveAndReimport();
            }
        }

        // The web build's shadowmask format: DXT1 for desktop browsers, ASTC in the phones' data file (ProjectSetup.BuildWebGL).
        // A texture's own format wins over the build's texture format, so it is switched for each of the two builds.
        public static void WebShadowmasks(TextureImporterFormat format)
        {
            foreach (var guid in AssetDatabase.FindAssets("shadowmask t:Texture2D", new[] { ScenePath.Replace(".unity", "") }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                var s = importer.GetPlatformTextureSettings("WebGL");
                if (s.overridden && s.format == format) continue;
                s.overridden = true;
                s.format = format;
                importer.SetPlatformTextureSettings(s);
                importer.SaveAndReimport();
            }
        }

        // as the run-time one (AquariumWorld), baked
        static void Reflection(Transform root)
        {
            var probe = new GameObject("Hall reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = new Vector3(0, 1.6f, 0);
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 128;
            probe.hdr = false;
            probe.intensity = 0.55f;
            probe.size = new Vector3(2 * Floor1.Radius + 4, 10, 2 * Floor1.Radius + 4);
            probe.farClipPlane = 60f;
        }

        static void Settings()
        {
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (!s)
            {
                s = new LightingSettings();
                AssetDatabase.CreateAsset(s, LightingPath);
            }
            s.bakedGI = true;
            s.realtimeGI = false;
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            s.mixedBakeMode = MixedLightingMode.Shadowmask;
            s.indirectScale = 0.75f; // the pale floor bounces a lot: at 1 the terrace washed out against the run-time look
            s.lightmapResolution = 20; // texels a metre: contact shadows under benches and planters
            s.lightmapPadding = 2;
            s.lightmapMaxSize = 2048;
            s.directionalityMode = LightmapsMode.NonDirectional; // half the memory; the surfaces are smooth
            s.lightmapCompression = LightmapCompression.NormalQuality;
            s.ao = true;
            // contact shadows where things stand on the floor and meet the walls (visual polish 2026-12-05: 0.8 m, 1, 0.3)
            s.aoMaxDistance = 1.0f;
            s.aoExponentIndirect = 1.5f;
            s.aoExponentDirect = 0.6f;
            s.maxBounces = 2;
            s.directSampleCount = 32;
            s.indirectSampleCount = 256;
            s.environmentSampleCount = 256;
            s.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(s);
            Lightmapping.lightingSettings = s;
        }
    }
}
