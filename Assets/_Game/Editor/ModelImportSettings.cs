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
                importer.isReadable = true; // StaticBatchingUtility.Combine merges only readable meshes (the ~150 hall lamps)
            }
        }

        // models with no rig (tools/blender_static.py); swimmers and the player are rigged
        static readonly string[] StaticKinds = { "tank_", "prop_", "plant_", "coral_", "weed_", "moss_", "stone_", "wood_", "decor_", "light_", "sign_", "door_", "crab_", "other_", "crust_lobster", "crust_crayfish", "fish_manta" };
        static bool IsStatic(string path) => System.Array.Exists(StaticKinds, k => path.StartsWith(Folder + k));

        // Hall props fill at most a few hundred pixels on a phone, tank items 20-40 px; the player and the tank shells
        // (which fill the screen when looking into a tank) are seen up close. The ~60 tank items at 512 took the web
        // download from 8 to 23 MB (2026-12-03).
        static readonly string[] TankItems = { "fish_", "deep_", "crab_", "crust_", "other_", "coral_", "weed_", "moss_", "stone_", "wood_", "decor_", "plant_anubias", "plant_vallisneria", "plant_ludwigia" };
        public override uint GetVersion() => 3; // 2: tank items at 256 without alpha; 3: the players drawn on both sides

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            bool close = assetPath.StartsWith(Folder + "player") || assetPath.StartsWith(Folder + "tank_");
            bool item = System.Array.Exists(TankItems, k => assetPath.StartsWith(Folder + k));
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = close ? 1024 : item ? 256 : 512;
            // the surface detail tools/blender_retopo.py bakes; the FBX material links it as its normal map
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
            else importer.alphaSource = TextureImporterAlphaSource.None; // the models are opaque: the alpha only doubled the size
        }

        // TRELLIS bakes a matte surface (roughness ~0.98); the FBX carries no roughness Unity reads, so set it here.
        // Look 2: hair pieces (tools/blender_hair_piece.py, material "Hair") get a soft gloss, the rest stays matte.
        void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith(Folder)) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", material.name.StartsWith("Hair") ? 0.45f : 0.1f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            // image-to-3D clothes have thin open shells (the girl's bunched socks, hems): drawn on one side they are
            // see-through from behind (2026-12-04). The players are close to the camera and few triangles, so draw both.
            if (assetPath.StartsWith(Folder + "player") && material.HasProperty("_Cull")) { material.SetFloat("_Cull", 0f); material.doubleSidedGI = true; }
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
