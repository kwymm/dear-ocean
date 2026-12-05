using NUnit.Framework;
using UnityEngine;

namespace DearOcean.Tests
{
    // The representative models of the graphics overhaul (docs/graphics_overhaul/phase3_pbr.md): each imports with three
    // LOD levels whose last never hides the model, and with the PBR maps the pipeline wrote set on its material
    public class PipelineModelTests
    {
        // the six of phase 3, then the map's other fixed models (phase 5, docs/graphics_overhaul/phase5_map.md)
        static readonly string[] Representative = { "fish_clownfish", "coral_branch", "plant_tree_large", "plant_flower_round", "prop_bench_slat",
            "light_sconce", "plant_box_long", "plant_leafy_pot", "door_grand", "sign_banner_fish", "stone_basalt", "stone_limestone", "sign_nameplate",
            "light_lantern" }; // the bench, banner and lantern (for the lamp post too) modelled in Blender since the visual polish (tools/blender_props.py)

        [Test]
        public void RepresentativeModelsHaveThreeLods()
        {
            foreach (var id in Representative)
            {
                var prefab = Resources.Load<GameObject>("Models/" + id);
                Assert.IsNotNull(prefab, id);
                var group = prefab.GetComponentInChildren<LODGroup>();
                Assert.IsNotNull(group, id + ": no LOD group");
                var lods = group.GetLODs();
                Assert.AreEqual(3, lods.Length, id);
                foreach (var lod in lods) Assert.IsNotEmpty(lod.renderers, id);
                Assert.AreEqual(0f, lods[lods.Length - 1].screenRelativeTransitionHeight, id + ": the last level must never cull");
            }
        }

        [Test]
        public void RepresentativeModelsUseTheirPbrMaps()
        {
            foreach (var id in Representative)
            {
                var r = Resources.Load<GameObject>("Models/" + id).GetComponentInChildren<Renderer>();
                var m = r.sharedMaterial;
                Assert.IsNotNull(m.GetTexture("_MetallicGlossMap"), id + ": metallic map");
                Assert.IsTrue(m.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), id);
                if (id != "fish_clownfish") Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP") && m.GetTexture("_BumpMap"), id + ": normal map");
            }
            foreach (var lamp in new[] { "light_sconce", "light_lantern" })
                Assert.IsTrue(Resources.Load<GameObject>("Models/" + lamp).GetComponentInChildren<Renderer>().sharedMaterial.IsKeywordEnabled("_EMISSION"), lamp + " glow");
        }

        [Test]
        public void GraphicsProfileNamesParse()
        {
            Assert.AreEqual(Profile.MobileLow, GraphicsProfile.Parse("mobile-low"));
            Assert.AreEqual(Profile.MobileStandard, GraphicsProfile.Parse("MobileStandard"));
            Assert.AreEqual(Profile.WebGLTest, GraphicsProfile.Parse("WebGL Test"));
            Assert.AreEqual(Profile.DesktopDevelopment, GraphicsProfile.Parse("desktop"));
            Assert.AreEqual(Profile.MobileHigh, GraphicsProfile.Parse("mobile"), "the first of its kind");
            Assert.IsNull(GraphicsProfile.Parse("ultra"));
            Assert.IsNull(GraphicsProfile.Parse("-"));
        }

        [Test]
        public void ProfilesKeepPlantsAndWoodNonMetal()
        {
            Assert.IsFalse(MaterialProfiles.ForModel("prop_bench").metal);
            Assert.IsFalse(MaterialProfiles.ForModel("coral_branch").metal);
            Assert.IsTrue(MaterialProfiles.ForModel("light_post").metal);
            Assert.AreEqual(13, MaterialProfiles.All.Length);
            var p = MaterialProfiles.NaturalWood;
            Assert.AreEqual(p.Smoothness, MaterialProfiles.Remap(p, 0.9f, 0.5f, 0.51f), 1e-5f, "a flat AI map takes the middle");
            Assert.AreEqual(p.smoothMax, MaterialProfiles.Remap(p, 0.9f, 0.1f, 0.6f), 1e-5f);
            Assert.AreEqual(p.smoothMin, MaterialProfiles.Remap(p, 0.0f, 0.1f, 0.6f), 1e-5f);
            Assert.IsTrue(MaterialProfiles.LooksMetal(new Color(0.85f, 0.68f, 0.3f)), "gold trim");
            Assert.IsFalse(MaterialProfiles.LooksMetal(new Color(0.95f, 0.9f, 0.8f)), "cream glass");
            Assert.IsFalse(MaterialProfiles.LooksMetal(new Color(0.62f, 0.58f, 0.72f)), "lavender paint");
        }
    }
}
