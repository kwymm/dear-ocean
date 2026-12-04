using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DearOcean
{
    public enum Profile { DesktopDevelopment, WebGLTest, MobileHigh, MobileStandard, MobileLow }

    // Runtime graphics profiles (AGENTS.md 11, docs/graphics_overhaul/phase6_perf.md). Picked once at start:
    // "-profile <name>" on the command line or "?profile=<name>" in the web page's address (e.g. mobile-low), otherwise
    // by platform. Phones start at Mobile High: nothing is lowered only because it is a phone. A phone that measures
    // under 25 fps for two 5-second windows steps down one profile (High → Standard → Low), and says so in the log.
    // The quality level carries the LOD bias and the shadowmask mode (Shadowmask: the baked shadows stand in for the
    // real-time ones of fixed things); the URP asset carries resolution, HDR, MSAA and shadow distance.
    public sealed class GraphicsProfile : MonoBehaviour
    {
        public static Profile Current { get; private set; }

        readonly struct Spec
        {
            public readonly string quality;
            public readonly int fps, msaa;
            public readonly float scale, shadows;
            public readonly bool hdr;
            public Spec(string quality, int fps, float scale, bool hdr, int msaa, float shadows)
            { this.quality = quality; this.fps = fps; this.scale = scale; this.hdr = hdr; this.msaa = msaa; this.shadows = shadows; }
        }

        // Mobile Low is what phones got before the overhaul (2026-12-04): 80% resolution, no HDR buffer
        static Spec SpecOf(Profile p) => p switch
        {
            Profile.DesktopDevelopment => new Spec("Ultra", 60, 1f, true, 2, 12f),
            Profile.WebGLTest => new Spec("High", 60, 1f, true, 2, 12f),
            Profile.MobileHigh => new Spec("High", 30, 1f, true, 2, 12f),
            Profile.MobileStandard => new Spec("Medium", 30, 0.85f, true, 2, 10f),
            _ => new Spec("Low", 30, 0.8f, false, 2, 8f),
        };

        public static bool IsPhone { get; private set; }
        static bool chosen; // named on the command line or in the address: never stepped down
        static string reason;

        // Before the world is built (GameBootstrap.Awake)
        public static void Init()
        {
            // iPadOS Safari reports a Mac (desktop) browser, so Unity's isMobilePlatform says false there: a Mac with a touch screen is an iPad
            IsPhone = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer && Input.touchSupported && SystemInfo.operatingSystem.Contains("Mac");
            var named = Named();
            chosen = named.HasValue;
            reason = chosen ? "named" : IsPhone ? "phone, by platform" : "by platform";
            var p = named ?? (IsPhone ? Profile.MobileHigh : Application.platform == RuntimePlatform.WebGLPlayer ? Profile.WebGLTest : Profile.DesktopDevelopment);
            Apply(p);
            if (IsPhone && !chosen) new GameObject("Graphics profile").AddComponent<GraphicsProfile>();
        }

        static Profile? Named()
        {
            string value = null;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-profile");
            if (i >= 0 && i + 1 < args.Length) value = args[i + 1];
            var url = Application.absoluteURL ?? "";
            int q = url.IndexOf("profile=", StringComparison.OrdinalIgnoreCase);
            if (q >= 0) value = url.Substring(q + 8).Split('&', '#')[0];
            if (string.IsNullOrEmpty(value)) return null;
            var p = Parse(value);
            if (p == null) Debug.LogWarning("[DearOcean] unknown graphics profile: " + value);
            return p;
        }

        // "mobile-low", "Mobile Low", "mobilelow" and the first part of a name ("desktop", "mobile": the first such)
        public static Profile? Parse(string value)
        {
            var key = new string(value.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            if (key.Length == 0) return null;
            foreach (Profile p in Enum.GetValues(typeof(Profile)))
                if (p.ToString().ToLowerInvariant().StartsWith(key)) return p;
            return null;
        }

        // Also used by DevShots to draw each profile. In the editor it leaves the quality level and the URP asset alone
        // (both would be saved into the project).
        public static void Apply(Profile p)
        {
            Current = p;
            var s = SpecOf(p);
            int level = Array.IndexOf(QualitySettings.names, s.quality);
            if (!Application.isEditor && level >= 0 && level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, true);
            QualitySettings.vSyncCount = 0; // after the level, which has its own; with vsync on, desktop and web ignore targetFrameRate
            Application.targetFrameRate = s.fps;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp && !Application.isEditor)
            {
                urp.renderScale = s.scale;
                urp.supportsHDR = s.hdr;
                urp.msaaSampleCount = s.msaa;
                urp.shadowDistance = s.shadows;
            }
            if (SceneLook.Volume) SceneLook.MatchBuffer();
            Debug.Log($"[DearOcean] graphics profile {p} ({reason}): quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, " +
                $"{s.fps} fps, render scale {(urp ? urp.renderScale : 0):F2}, HDR {(urp && urp.supportsHDR ? "on" : "off")}, MSAA {(urp ? urp.msaaSampleCount : 0)}, " +
                $"shadows {(urp ? urp.shadowDistance : 0)} m, LOD bias {QualitySettings.lodBias}, shadowmask {QualitySettings.shadowmaskMode}; " +
                $"platform {Application.platform}, isMobilePlatform {Application.isMobilePlatform}, touch {Input.touchSupported}, " +
                $"os {SystemInfo.operatingSystem}, gpu {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), screen {Screen.width}x{Screen.height}");
        }

        // The step-down watch, phones only: frames over half a second (the app paused, a level loading) do not count.
        float window, frames, since;
        int slow;

        void Update()
        {
            since += Time.unscaledDeltaTime;
            float dt = Time.unscaledDeltaTime;
            if (since < 8f || dt > 0.5f) return; // the first seconds load the hall
            window += dt;
            frames++;
            if (window < 5f) return;
            float fps = frames / window;
            window = frames = 0;
            slow = fps < 25f ? slow + 1 : 0;
            if (slow == 0) return;
            Debug.Log($"[DearOcean] graphics profile {Current}: {fps:F1} fps over 5 s");
            if (slow < 2) return;
            slow = 0;
            since = 0;
            reason = $"stepped down at {fps:F1} fps";
            Apply(Current + 1);
            enabled = Current != Profile.MobileLow;
        }
    }
}
