using NUnit.Framework;
using UnityEngine;

namespace DearOcean.Tests
{
    // The representative models of the graphics overhaul (docs/graphics_overhaul/phase3_pbr.md): each imports with three
    // LOD levels whose last never hides the model, and with the PBR maps the pipeline wrote set on its material
    public class PipelineModelTests
    {
        static readonly string[] Representative = { "fish_clownfish", "coral_branch", "plant_tree_large", "plant_flower_round", "prop_bench", "light_post" };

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
            Assert.IsTrue(Resources.Load<GameObject>("Models/light_post").GetComponentInChildren<Renderer>().sharedMaterial.IsKeywordEnabled("_EMISSION"), "lamp glow");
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
