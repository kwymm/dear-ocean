using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DearOcean
{
    // The only object in the scene: loads data, then builds the world and the UI in code.
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static string SavePathOverride; // tests and dev screenshots use a throwaway save

        public Game Game { get; private set; }
        public AquariumWorld World { get; private set; }
        public UiRoot Ui { get; private set; }

        void Awake()
        {
            QualitySettings.vSyncCount = 0; // with vsync on, desktop and web ignore targetFrameRate (a 120 Hz phone browser would render 120 fps)
            // Phones (and phone browsers): 30 fps, the 3D view at 80% resolution and no HDR buffer keep the GPU cool;
            // UI canvases still draw at full resolution.
            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = 30;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                {
                    urp.renderScale = 0.8f;
                    urp.supportsHDR = false;
                }
            }
            else Application.targetFrameRate = 60;
            WebPlatform.Init();
            bool shots = DevShots.Requested(out var shotDir);
            if (shots) SavePathOverride = Path.Combine(shotDir, "save.json");

            var config = RewardConfig.Parse(Resources.Load<TextAsset>("RewardConfig").text);
            var catalog = ItemCatalog.Parse(Resources.Load<TextAsset>("ItemCatalog").text, config);
            var path = SavePathOverride ?? Path.Combine(Application.persistentDataPath, "save.json");
            Game = new Game(config, catalog, new SaveRepository(path), SeededRandom.FromEntropy(), () => DateTime.UtcNow);
            PreviewStock.Apply(Game);
            Sfx.Enabled = Game.Data.settings.soundOn;

            World = new GameObject("World").AddComponent<AquariumWorld>();
            World.Init(Game);
            Ui = new GameObject("UI").AddComponent<UiRoot>();
            Ui.Init(Game, World);

            if (shots) gameObject.AddComponent<DevShots>().Run(this, shotDir);
        }
    }
}
