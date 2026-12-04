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

            MakeMaterial("Lit", "Universal Render Pipeline/Lit", false);
            MakeMaterial("Glass", "Universal Render Pipeline/Lit", true);
            MakeMaterial("Particle", "Universal Render Pipeline/Particles/Unlit", true);
            MakeMaterial("LitGlow", "Universal Render Pipeline/Lit", false, glow: true);
            // our own shaders (Shaders/): a material each in Resources, so the shader ships and WaterLook copies it
            foreach (var own in new[] { "TankGlass", "TankWater", "WaterSurface", "Caustics", "LightShaft" })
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
            var report = BuildPipeline.BuildPlayer(Scenes, "Builds/WebGL", BuildTarget.WebGL, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("WebGL build failed: " + report.summary.result);
        }

        // the bootstrap, and the golden scene (the terrace with baked light) once GoldenSceneBuilder has made it
        static string[] Scenes => File.Exists(GoldenSceneBuilder.ScenePath) ? new[] { ScenePath, GoldenSceneBuilder.ScenePath } : new[] { ScenePath };

        [MenuItem("Dear Ocean/Build Windows (dev)")]
        public static void BuildWindows()
        {
            Run();
            var report = BuildPipeline.BuildPlayer(Scenes, "Builds/Windows/DearOcean.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed: " + report.summary.result);
        }
    }
}
