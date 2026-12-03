using UnityEditor;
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
            }
        }

        static bool IsStatic(string path) => path.StartsWith(Folder + "tank_") || path.StartsWith(Folder + "prop_");

        // Creatures and props fill at most a few hundred pixels on a phone; the player and the tank shells
        // (which fill the screen when looking into a tank) are seen up close.
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            bool close = assetPath.StartsWith(Folder + "player") || assetPath.StartsWith(Folder + "tank_");
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = close ? 1024 : 512;
            // the surface detail tools/blender_retopo.py bakes; the FBX material links it as its normal map
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
        }

        // TRELLIS bakes a matte surface (roughness ~0.98); the FBX carries no roughness Unity reads, so set it here.
        // Look 2: hair pieces (tools/blender_hair_piece.py, material "Hair") get a soft gloss, the rest stays matte.
        void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith(Folder)) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", material.name.StartsWith("Hair") ? 0.45f : 0.1f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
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
