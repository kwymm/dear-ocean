using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DearOcean.EditorTools
{
    // One-time project wiring: URP asset, base materials, the bootstrap scene and player settings.
    // Safe to run again; it only creates what is missing.
    public static class ProjectSetup
    {
        const string Root = "Assets/_Game";
        const string ScenePath = Root + "/Scenes/Bootstrap.unity";

        [MenuItem("Dear Ocean/Project Setup")]
        public static void Run()
        {
            foreach (var d in new[] { "Settings", "Resources/Materials", "Scenes" }) Directory.CreateDirectory($"{Root}/{d}");
            AssetDatabase.Refresh();

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{Root}/Settings/URP.asset");
            if (!urp)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, $"{Root}/Settings/URP_Renderer.asset");
                urp = UniversalRenderPipelineAsset.Create(renderer);
                urp.shadowDistance = 12f; // the eye-level camera: shadows past the near half of the hall are too small to see
                urp.msaaSampleCount = 2;
                AssetDatabase.CreateAsset(urp, $"{Root}/Settings/URP.asset");
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            Ssao();
            PlainRenderer(urp);

            MakeMaterial("Lit", "Universal Render Pipeline/Lit", false);
            MakeMaterial("Glass", "Universal Render Pipeline/Lit", true);
            MakeMaterial("Particle", "Universal Render Pipeline/Particles/Unlit", true);
            MakeMaterial("LitGlow", "Universal Render Pipeline/Lit", false, glow: true);
            // our own shaders (Shaders/): a material each in Resources, so the shader ships and WaterLook copies it
            foreach (var own in new[] { "TankGlass", "TankWater", "WaterSurface", "Caustics", "LightShaft", "GardenCard" })
            {
                var path = $"{Root}/Resources/Materials/{own}.mat";
                if (!File.Exists(path)) AssetDatabase.CreateAsset(new Material(Shader.Find("DearOcean/" + own)), path);
            }

            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Game").AddComponent<GameBootstrap>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = Scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();

            PlayerSettings.productName = "Dear Ocean";
            PlayerSettings.companyName = "DearOcean";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; // either landscape side, never upright
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.dearocean.prototype");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.dearocean.prototype");
            // desktop builds open as a landscape phone-shaped window for quick testing
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 960;
            PlayerSettings.defaultScreenHeight = 540;
            PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[DearOcean] project setup done");
        }

        // glow: emission on, so builds keep the Lit variant that Mats.Lit(colour, glow) switches on at run time
        static void MakeMaterial(string name, string shader, bool transparent, bool glow = false)
        {
            var path = $"{Root}/Resources/Materials/{name}.mat";
            if (File.Exists(path)) return;
            var m = new Material(Shader.Find(shader));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", transparent ? 0.85f : 0.25f);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
            }
            BaseShaderGUI.SetupMaterialBlendMode(m);
            if (glow)
            {
                // a new material says "emission is black", and URP's import check would switch the keyword back off
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
            }
            AssetDatabase.CreateAsset(m, path);
        }

        // Output in Builds/WebGL is a static site; it is what gets published to GitHub Pages.
        [MenuItem("Dear Ocean/Build WebGL")]
        public static void BuildWebGL()
        {
            Run();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true; // GitHub Pages cannot send Content-Encoding headers
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.defaultWebScreenWidth = 960; // landscape, fits a 1080p browser window
            PlayerSettings.defaultWebScreenHeight = 540;
            // Two texture formats (AGENTS.md 6: the web apart from the native builds). Desktop browsers read DXT; phone GPUs do
            // not, and the browser would unpack every DXT texture to raw RGBA in memory, so phones that read ASTC get a
            // second data file with the same textures in ASTC. The code (wasm, framework) is the same in both builds.
            // "?textures=astc" in the address loads the phones' file anywhere (a browser without ASTC unpacks it), to test it.
            var subtarget = EditorUserBuildSettings.webGLBuildSubtarget;
            try
            {
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
                GoldenSceneBuilder.WebShadowmasks(TextureImporterFormat.ASTC_6x6);
                Build("Builds/WebGL_astc/WebGL"); // Unity names the files after the folder: WebGL.*
            }
            finally
            {
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT;
                GoldenSceneBuilder.WebShadowmasks(TextureImporterFormat.DXT1);
            }
            Build("Builds/WebGL");
            EditorUserBuildSettings.webGLBuildSubtarget = subtarget;
            foreach (var f in new[] { "WebGL.wasm.unityweb", "WebGL.framework.js.unityweb" }) // only the data may differ
                if (!File.ReadAllBytes("Builds/WebGL_astc/WebGL/Build/" + f).SequenceEqual(File.ReadAllBytes("Builds/WebGL/Build/" + f)))
                    throw new System.Exception("WebGL: the ASTC build's " + f + " differs from the DXT build's; cannot share it");
            File.Copy("Builds/WebGL_astc/WebGL/Build/WebGL.data.unityweb", "Builds/WebGL/Build/WebGL.astc.data.unityweb", true);
            var page = File.ReadAllText("Builds/WebGL/index.html");
            if (page.Contains("WebGL.astc.data.unityweb")) return; // Unity keeps an index.html it wrote before: switched already
            const string data = "dataUrl: buildUrl + \"/WebGL.data.unityweb\",";
            if (!page.Contains(data)) throw new System.Exception("WebGL: index.html has no data URL to switch");
            page = page.Replace(data, "dataUrl: buildUrl + (astc() ? \"/WebGL.astc.data.unityweb\" : \"/WebGL.data.unityweb\"),")
                .Replace("      var buildUrl = \"Build\";", "      function astc() { if (/[?&]textures=astc/.test(location.search)) return true; var c = document.createElement(\"canvas\"), gl = c.getContext(\"webgl2\") || c.getContext(\"webgl\"); return !!(gl && gl.getExtension(\"WEBGL_compressed_texture_astc\")); }\n      var buildUrl = \"Build\";");
            File.WriteAllText("Builds/WebGL/index.html", page);

            static void Build(string path)
            {
                var report = BuildPipeline.BuildPlayer(Scenes, path, BuildTarget.WebGL, BuildOptions.None);
                if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("WebGL build failed: " + report.summary.result);
            }
        }

        // the bootstrap, and the golden scene (the terrace with baked light) once GoldenSceneBuilder has made it
        static string[] Scenes => File.Exists(GoldenSceneBuilder.ScenePath) ? new[] { ScenePath, GoldenSceneBuilder.ScenePath } : new[] { ScenePath };

        // The dev build measures screen-space AO (DevShots.Features), so it ships the feature switched on (shader stripping
        // drops an inactive feature's variants) and DevShots switches it off for every other shot. PlainRenderer keeps
        // the AO-off variants in it too.
        [MenuItem("Dear Ocean/Build Windows (dev)")]
        public static void BuildWindows()
        {
            Run();
            var ao = Ssao();
            ao.SetActive(true);
            try
            {
                var report = BuildPipeline.BuildPlayer(Scenes, "Builds/Windows/DearOcean.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
                if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed: " + report.summary.result);
            }
            finally
            {
                ao.SetActive(false);
                EditorUtility.SetDirty(ao);
                AssetDatabase.SaveAssets();
            }
        }

        // A second renderer with no features, which no camera uses. When every renderer has AO on, URP's shader prefiltering
        // keeps only the AO-on variants: the dev build then drew everything with AO from a stale texture, AO switched off
        // or not (every shot darker, 2026-12-05).
        static void PlainRenderer(UniversalRenderPipelineAsset urp)
        {
            const string path = Root + "/Settings/URP_Renderer_Plain.asset";
            var plain = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (!plain)
            {
                plain = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(plain, path);
            }
            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            if (list.arraySize >= 2 && list.GetArrayElementAtIndex(1).objectReferenceValue == plain) return;
            list.arraySize = 2;
            list.GetArrayElementAtIndex(1).objectReferenceValue = plain;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // URP's screen-space AO on the renderer, kept off: the golden scene's lightmaps carry baked AO, and phase 6 measures
        // what the real-time one would add (docs/graphics_overhaul/phase6_perf.md). The class is internal to URP.
        static ScriptableRendererFeature Ssao()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>($"{Root}/Settings/URP_Renderer.asset");
            var ao = data.rendererFeatures.FirstOrDefault(f => f && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            if (ao) return ao;
            ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion"));
            ao.name = "ScreenSpaceAmbientOcclusion";
            ao.SetActive(false);
            AssetDatabase.AddObjectToAsset(ao, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id);
            var settings = new SerializedObject(ao);
            settings.FindProperty("m_Settings.Radius").floatValue = 0.3f; // metres: the default 0.035 suits a room seen up close, not a terrace
            settings.FindProperty("m_Settings.Intensity").floatValue = 1.5f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(data); // as URP's own renderer editor adds a feature: the list and its id map together
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ao;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return ao;
        }
    }
}
