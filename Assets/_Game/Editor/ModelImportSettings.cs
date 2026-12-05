using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DearOcean.EditorTools
{
    // Import rules for pipeline models in Resources/Models (FBX from tools/blender_finalize.py).
    // Legacy animation keeps playback to one Animation component (no controller assets);
    // clips are renamed from Blender's "Armature|walk" to "walk", and walk/run/idle/swim/hover loop.
    public sealed class ModelImportSettings : AssetPostprocessor
    {
        const string Folder = "Assets/_Game/Resources/Models/";
        static readonly string[] Loops = { "walk", "run", "idle", "swim", "hover" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importNormals = ModelImporterNormals.Calculate; // the decimated mesh has no smooth normals left
            importer.normalSmoothingAngle = 180f;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            if (IsStatic(assetPath))
            {
                // tools/blender_static.py writes normals smoothed by angle: keep them so block edges stay crisp
                importer.importNormals = ModelImporterNormals.Import;
                importer.animationType = ModelImporterAnimationType.None;
                importer.isReadable = true; // StaticBatchingUtility.Combine merges only readable meshes (the ~150 hall lamps)
            }
        }

        // models with no rig (tools/blender_static.py); swimmers and the player are rigged
        static readonly string[] StaticKinds = { "tank_", "prop_", "plant_", "coral_", "weed_", "moss_", "stone_", "wood_", "decor_", "light_", "sign_", "door_", "crab_", "other_", "crust_lobster", "crust_crayfish", "fish_manta" };
        static bool IsStatic(string path) => System.Array.Exists(StaticKinds, k => path.StartsWith(Folder + k));

        // Texture sizes (AGENTS.md 6), kept at 1024 in the source PNGs. Native builds (Android, iOS, the Windows dev build):
        // tank items 512, everything else 1024. WebGL keeps its smaller download: items 256, hall props 512, the player and
        // the tank shells (seen up close) 1024. The ~60 tank items at 512 took the web download from 8 to 23 MB (2026-12-03).
        static readonly string[] TankItems = { "fish_", "deep_", "crab_", "crust_", "other_", "coral_", "weed_", "moss_", "stone_", "wood_", "decor_", "plant_anubias", "plant_vallisneria", "plant_ludwigia" };
        static bool IsTankItem(string path) => System.Array.Exists(TankItems, k => path.StartsWith(Folder + k));
        // 2: tank items at 256 without alpha; 3: the players drawn on both sides; 4: material profiles, PBR maps, LODs,
        // native and WebGL sizes apart; 8: maps set via MaterialDescription, metal from gold colours on flat AI maps.
        // Never reuse a number: Unity keeps imports by version and would bring back one made by other code (5-8 were tried)
        public override uint GetVersion() => 9;
        public override int GetPostprocessOrder() => 10; // URP's FBXMaterialDescriptionPreprocessor is 2

        // Models imported before their maps; OnPostprocessAllAssets runs after the whole refresh, when the maps are in
        static readonly HashSet<string> Unmapped = new HashSet<string>();
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Unmapped.Count == 0) return;
            var again = new List<string>(Unmapped);
            Unmapped.Clear();
            foreach (var path in again) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        void OnPreprocessTexture()
        {
            // the water's ripples (tools/water_normal.py)
            if (assetPath.StartsWith("Assets/_Game/Resources/Textures/") && assetPath.EndsWith("_normal.png"))
                ((TextureImporter)assetImporter).textureType = TextureImporterType.NormalMap;
            if (!assetPath.StartsWith(Folder)) return;
            bool close = assetPath.StartsWith(Folder + "player") || assetPath.StartsWith(Folder + "tank_");
            bool item = IsTankItem(assetPath);
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = close ? 1024 : item ? 512 : 1024;
            var web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = close ? 1024 : item ? 256 : 512;
            importer.SetPlatformTextureSettings(web);
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
            else if (assetPath.EndsWith("_metallic.png") || assetPath.EndsWith("_occlusion.png"))
            {
                importer.sRGBTexture = false; // data, not colour
                // the metallic map keeps its alpha: it is the smoothness
                importer.alphaSource = assetPath.EndsWith("_metallic.png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            }
            else importer.alphaSource = TextureImporterAlphaSource.None; // colour of opaque models: the alpha only doubled the size
        }

        // The AI's metallic map (tools/blender_pbr.py: R metallic, A smoothness) corrected by the model's profile
        // (Scripts/Aquarium/MaterialProfiles.cs): no metal where the profile has none, the smoothness spread over the
        // profile's range. The log line records what the AI gave and what the game uses.
        void OnPostprocessTexture(Texture2D texture)
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.EndsWith("_metallic.png")) return;
            var id = Path.GetFileNameWithoutExtension(assetPath);
            id = id.Substring(0, id.Length - "_metallic".Length);
            var profile = MaterialProfiles.ForModel(id);
            var px = texture.GetPixels(0);
            var smooth = new float[px.Length];
            var metals = new float[px.Length];
            for (int i = 0; i < px.Length; i++) { smooth[i] = px[i].a; metals[i] = px[i].r; }
            var (lo, hi) = Spread(smooth);
            var (mlo, mhi) = Spread(metals);
            // a flat AI metallic map says nothing about which parts are metal (the lamp's painted post and glass came out
            // 1.0, and the lamp black): then the gold and brass coloured parts of the base colour are the metal
            Texture2D gilt = null;
            var basePath = Folder + id + "_basecolor.png";
            if (profile.metal && mhi - mlo < 0.1f && File.Exists(basePath))
            {
                context.DependsOnSourceAsset(basePath);
                gilt = new Texture2D(2, 2);
                gilt.LoadImage(File.ReadAllBytes(basePath));
            }
            int w = texture.width, metalCount = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float m = !profile.metal ? 0f
                    : gilt ? (MaterialProfiles.LooksMetal(gilt.GetPixelBilinear((i % w + 0.5f) / w, (i / w + 0.5f) / texture.height)) ? GiltMetal : 0f)
                    : c.r;
                if (m > 0.3f) metalCount++;
                px[i] = new Color(m, 0f, 0f, MaterialProfiles.Remap(profile, c.a, lo, hi));
            }
            bool fromColour = gilt;
            if (gilt) Object.DestroyImmediate(gilt);
            texture.SetPixels(px, 0);
            texture.Apply(true);
            Debug.Log($"[DearOcean] {id}: profile {profile.name}; AI smoothness {lo:0.00}-{hi:0.00}, metallic {mlo:0.00}-{mhi:0.00} -> smoothness {profile.smoothMin:0.00}-{profile.smoothMax:0.00}, metal on {(float)metalCount / px.Length:P0}{(fromColour ? " (gold parts of the base colour)" : "")}");
        }

        // Metal of the colour-read gold: 1 reflected mostly the dark green beyond the railing (the probe at 0.55) and the
        // lamp posts went dark brass; 0.6 keeps some of their colour until the baked probe and background (phases 4, 5)
        const float GiltMetal = 0.6f;

        // the 5th and 95th percentile
        static (float, float) Spread(float[] v)
        {
            System.Array.Sort(v);
            return (v[(int)(0.05f * (v.Length - 1))], v[(int)(0.95f * (v.Length - 1))]);
        }

        // Each model's maps by file name beside its FBX, set as the profile says. Without a metallic map (models made before
        // the maps were kept) the profile's middle smoothness, metal only for metal profiles.
        // Look 2: hair pieces (tools/blender_hair_piece.py, material "Hair") get a soft gloss.
        // Models import "via MaterialDescription", which calls this and never OnPostprocessMaterial (found 2026-12-04: the
        // smoothness set there before had never applied); it runs after URP's own FBX set-up (GetPostprocessOrder).
        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!assetPath.StartsWith(Folder)) return;
            var id = Path.GetFileNameWithoutExtension(assetPath);
            var profile = MaterialProfiles.ForModel(id);
            Texture2D Map(string suffix)
            {
                var path = Folder + id + suffix;
                if (!File.Exists(path)) return null;
                context.DependsOnArtifact(path); // reimport the model when its map changes
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!tex) Unmapped.Add(assetPath); // its map is not imported yet (both new in one refresh): again after it
                return tex;
            }
            var metallic = Map("_metallic.png");
            if (metallic && material.HasProperty("_MetallicGlossMap"))
            {
                material.SetTexture("_MetallicGlossMap", metallic);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Smoothness", 1f); // scales the map's alpha
                material.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            else
            {
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", material.name.StartsWith("Hair") ? 0.45f : profile.Smoothness);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f); // one value would make the painted parts metal too
            }
            var normal = Map("_normal.png");
            if (normal && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", profile.normalScale);
                material.EnableKeyword("_NORMALMAP");
            }
            var occlusion = Map("_occlusion.png");
            if (occlusion && material.HasProperty("_OcclusionMap"))
            {
                material.SetTexture("_OcclusionMap", occlusion);
                material.EnableKeyword("_OCCLUSIONMAP");
            }
            var glow = Map("_emission.png");
            if (glow && profile.emission.maxColorComponent > 0 && material.HasProperty("_EmissionMap"))
            {
                // set here, not at run time: a keyword switched on at run time has no variant in the build (the lamps stayed dark)
                material.SetTexture("_EmissionMap", glow);
                material.SetColor("_EmissionColor", profile.emission);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; // lights baked scenes (Phase 4)
            }
            // image-to-3D clothes have thin open shells (the girl's bunched socks, hems): drawn on one side they are
            // see-through from behind (2026-12-04). The players are close to the camera and few triangles, so draw both.
            if (assetPath.StartsWith(Folder + "player") && material.HasProperty("_Cull")) { material.SetFloat("_Cull", 0f); material.doubleSidedGI = true; }
        }

        // LOD groups Unity makes from <name>_LOD0, _LOD1, ... (tools/blender_pbr.py): when each switches, as a share of the
        // screen's height. The last level never hides the model: far creatures and corals stay on the map (AGENTS.md 9).
        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(Folder)) return;
            var group = root.GetComponentInChildren<LODGroup>();
            if (!group) return;
            // QualitySettings.lodBias scales these (Ultra, the PC: 2; Medium, Android's default: 0.7). Measured 2026-12-04 on
            // the PC: at 0.22 the garden's 6 m trees took LOD0 from the whole-map view (+43k triangles there)
            float[] at = IsTankItem(assetPath) ? new[] { 0.25f, 0.08f } : new[] { 0.6f, 0.2f };
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++) lods[i].screenRelativeTransitionHeight = i < lods.Length - 1 && i < at.Length ? at[i] : 0f;
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.None;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                var name = c.name.Substring(c.name.LastIndexOf('|') + 1).ToLowerInvariant();
                c.name = name;
                bool loop = System.Array.IndexOf(Loops, name) >= 0;
                c.loopTime = loop;
                c.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            }
            importer.clipAnimations = clips;
        }
    }
}
