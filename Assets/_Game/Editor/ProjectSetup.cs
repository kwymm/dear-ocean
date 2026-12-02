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
                urp.shadowDistance = 30f;
                urp.msaaSampleCount = 2;
                AssetDatabase.CreateAsset(urp, $"{Root}/Settings/URP.asset");
            }
            GraphicsSettings.defaultRenderPipeline = urp;

            MakeMaterial("Lit", "Universal Render Pipeline/Lit", false);
            MakeMaterial("Glass", "Universal Render Pipeline/Lit", true);
            MakeMaterial("Particle", "Universal Render Pipeline/Particles/Unlit", true);

            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Game").AddComponent<GameBootstrap>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "Dear Ocean";
            PlayerSettings.companyName = "DearOcean";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.dearocean.prototype");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.dearocean.prototype");
            // desktop builds open as a phone-shaped window for quick testing
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[DearOcean] project setup done");
        }

        static void MakeMaterial(string name, string shader, bool transparent)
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
            PlayerSettings.defaultWebScreenWidth = 432; // portrait, fits a 1080p browser window
            PlayerSettings.defaultWebScreenHeight = 768;
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/WebGL", BuildTarget.WebGL, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("WebGL build failed: " + report.summary.result);
        }

        [MenuItem("Dear Ocean/Build Windows (dev)")]
        public static void BuildWindows()
        {
            Run();
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/Windows/DearOcean.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed: " + report.summary.result);
        }
    }
}
