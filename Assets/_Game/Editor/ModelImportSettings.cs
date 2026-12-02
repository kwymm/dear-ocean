using UnityEditor;
using UnityEngine;

namespace DearOcean.EditorTools
{
    // Import rules for pipeline models in Resources/Models (FBX from tools/blender_finalize.py).
    // Legacy animation keeps playback to one Animation component (no controller assets);
    // clips are renamed from Blender's "Armature|walk" to "walk", and walk/idle/swim loop.
    public sealed class ModelImportSettings : AssetPostprocessor
    {
        const string Folder = "Assets/_Game/Resources/Models/";
        static readonly string[] Loops = { "walk", "idle", "swim" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importNormals = ModelImporterNormals.Calculate; // the decimated mesh has no smooth normals left
            importer.normalSmoothingAngle = 180f;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        // Creatures fill at most a few hundred pixels on a phone; the player is the one model seen up close.
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            ((TextureImporter)assetImporter).maxTextureSize = assetPath.StartsWith(Folder + "player") ? 1024 : 512;
        }

        // TRELLIS bakes a matte surface (roughness ~0.98); the FBX carries no roughness Unity reads, so set it here.
        void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith(Folder)) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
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
