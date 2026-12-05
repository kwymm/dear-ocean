using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DearOcean
{
    // The look every floor shares, set from the lobby and its atrium tank (the golden scene, 2026-12-03):
    // - post-processing (URP volume): bloom only on lamps and water (its threshold is over the lit cream walls, so the
    //   room does not haze), no tonemapping (Neutral washed the pastels out), a slightly warm white balance, contrast and
    //   saturation, a faint vignette. No motion blur or chromatic aberration. Phones have no HDR buffer: MatchBuffer.
    // - light layers: a warm-white key light (~4800 K) that gives the character its shadow, a lavender trilight ambient kept
    //   darker at the ground so things do not all look equally bright, and one real light, the atrium tank's blue on what
    //   stands round it (each point light splits the static batches it touches: 3 lights cost 44 draws in the lobby). Lamps and downlights are emission (bloom) plus light pools on the
    //   floor, and objects get soft contact shadows in the same mesh (HallLook, WaterLook.FloorShine).
    // The level is built at run time, so nothing can be baked: no lightmaps or light probes until it is built in an
    // edit-time scene. Additional lights are per pixel in forward rendering, at most 4 per object (URP.asset).
    public static class SceneLook
    {
        public static GameObject Volume { get; private set; }
        static Bloom bloom;

        // Phones run without an HDR buffer (GameBootstrap): colours stop at 1 there, so the bloom threshold must sit
        // under 1 for lamps and water to glow at all. Call again after changing the buffer.
        public static void MatchBuffer()
        {
            bool hdr = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.supportsHDR;
            bloom.threshold.Override(hdr ? 1.15f : 0.93f);
            bloom.intensity.Override(hdr ? 0.6f : 0.45f);
        }

        public static void Lighting(Transform parent)
        {
            var key = new GameObject("Key light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.useColorTemperature = true;
            // early evening, as the picked picture (visual polish 2026-12-05): at 1.0 and 52 degrees (midday) the key alone
            // took the map from 139 to 182 mean brightness and clipped 37% of it to white. Lower and a little warmer; the
            // lamps and the tanks' water carry the light (3800 K turned the lavender floor peach)
            key.colorTemperature = 4400f;
            key.color = Color.white;
            key.intensity = 0.62f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.85f;
            key.transform.rotation = Quaternion.Euler(40f, -28f, 0);
            key.transform.SetParent(parent, true);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // lavender, after the chosen map mockup (2-1); the ground colour sets how dark the undersides stay
            // dusk: a little bluer and lower than the day's (#BDB4D2 / #9A92B2 / #4F4862)
            RenderSettings.ambientSkyColor = Palette.Hex("#A89FC8");
            RenderSettings.ambientEquatorColor = Palette.Hex("#8A82A8");
            RenderSettings.ambientGroundColor = Palette.Hex("#433C58");
        }

        public static void PostProcessing(Camera cam, Transform parent)
        {
            Volume = new GameObject("Post-processing");
            Volume.transform.SetParent(parent, false);
            var volume = Volume.AddComponent<Volume>();
            volume.isGlobal = true;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = p.Add<Bloom>(true);
            MatchBuffer();
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.95f, 0.9f));
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter); // cheap on phones, and soft is the look
            bloom.maxIterations.Override(4); // fewer passes; the glow stays short and soft
            // no tonemapping: the scene is lit to stay under 1, and Neutral washed the pastels out (tried 2026-12-03)
            var grade = p.Add<ColorAdjustments>(true);
            // visual polish 2026-12-05: contrast 12 and saturation 14 pushed a quarter of the clipped pixels to white and
            // oversaturated the garden; a touch under the light's own level keeps the floor's highlights (Neutral
            // tonemapping kept them too, but greyed the tanks' blue)
            grade.postExposure.Override(-0.1f);
            grade.contrast.Override(6f);
            grade.saturation.Override(6f);
            p.Add<WhiteBalance>(true).temperature.Override(3f);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.45f);
            volume.sharedProfile = p;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // A real light where a big tank or a group of lamps lights the room around it (no shadows: they cost a pass)
        public static Light Point(Transform parent, Vector3 at, Color color, float range, float intensity)
        {
            var l = new GameObject("Point light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = at;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
