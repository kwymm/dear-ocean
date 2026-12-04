using UnityEngine;

namespace DearOcean
{
    // One kind of surface (AGENTS.md 7): how glossy it may be and whether it may be metal.
    public sealed class MaterialProfile
    {
        public readonly string name;
        public readonly float smoothMin, smoothMax; // the AI's roughness is spread over this smoothness range
        public readonly bool metal;                 // false: the AI's metallic is dropped to 0 (plants, stone, fish)
        public readonly float normalScale;          // how strongly a baked normal map shows (leaf normals are noisy)
        public readonly Color emission;             // HDR emission of the glowing parts (<id>_emission.png); black: none

        public MaterialProfile(string name, float smoothMin, float smoothMax, bool metal, float normalScale = 1f, Color emission = default)
        {
            this.name = name;
            this.smoothMin = smoothMin;
            this.smoothMax = smoothMax;
            this.metal = metal;
            this.normalScale = normalScale;
            this.emission = emission;
        }

        public float Smoothness => (smoothMin + smoothMax) / 2;
    }

    // The material profiles in one table: no model gets one value for everything, and an AI-made map cannot turn a
    // plant into metal. Editor/ModelImportSettings.cs applies them to the pipeline's models on import (it corrects their
    // metallic maps per profile); the source PNGs keep the AI values, so changing a row and reimporting tries another
    // look. Glass and water are drawn by our own shaders (Shaders/TankGlass, TankWater, WaterSurface): their rows record
    // the target the shaders are tuned to.
    public static class MaterialProfiles
    {
        public static readonly MaterialProfile PolishedTile = new MaterialProfile("Polished Tile", 0.70f, 0.88f, false);
        public static readonly MaterialProfile MatteStone = new MaterialProfile("Matte Stone", 0.08f, 0.28f, false);
        public static readonly MaterialProfile PaintedWall = new MaterialProfile("Painted Wall", 0.12f, 0.30f, false);
        public static readonly MaterialProfile NaturalWood = new MaterialProfile("Natural Wood", 0.22f, 0.42f, false);
        public static readonly MaterialProfile Metal = new MaterialProfile("Metal", 0.45f, 0.80f, true);
        public static readonly MaterialProfile PlantLeaf = new MaterialProfile("Plant Leaf", 0.30f, 0.55f, false, 0.6f);
        public static readonly MaterialProfile FlowerPetal = new MaterialProfile("Flower Petal", 0.22f, 0.45f, false, 0.6f);
        public static readonly MaterialProfile FishSkin = new MaterialProfile("Fish Skin", 0.50f, 0.75f, false, 0.5f);
        public static readonly MaterialProfile Coral = new MaterialProfile("Coral", 0.15f, 0.40f, false, 0.8f);
        public static readonly MaterialProfile Sand = new MaterialProfile("Sand", 0.02f, 0.15f, false);
        public static readonly MaterialProfile AquariumGlass = new MaterialProfile("Aquarium Glass", 0.95f, 0.98f, false);
        public static readonly MaterialProfile AquariumWater = new MaterialProfile("Aquarium Water", 0.90f, 0.98f, false);
        public static readonly MaterialProfile EmissiveLight = new MaterialProfile("Emissive Light", 0.40f, 0.75f, true, 1f,
            new Color(1f, 0.85f, 0.63f) * 2.4f); // warm lamp glass, over the bloom threshold

        public static readonly MaterialProfile[] All =
        {
            PolishedTile, MatteStone, PaintedWall, NaturalWood, Metal, PlantLeaf, FlowerPetal, FishSkin, Coral, Sand,
            AquariumGlass, AquariumWater, EmissiveLight,
        };

        // A pipeline model's profile by its id (Resources/Models/<id>.fbx): exact ids and longer prefixes first.
        // One texture covers a whole model, so a model takes the profile of what most of it is (a flower pot: petals).
        static readonly (string prefix, MaterialProfile profile)[] ByModel =
        {
            ("light_", EmissiveLight),
            ("prop_bench", NaturalWood),
            ("door_", NaturalWood),
            ("sign_banner", PaintedWall),
            ("sign_", NaturalWood),
            ("plant_flower", FlowerPetal),
            ("plant_", PlantLeaf),
            ("weed_", PlantLeaf),
            ("moss_", PlantLeaf),
            ("coral_", Coral),
            ("fish_", FishSkin),
            ("deep_", FishSkin),
            ("other_", FishSkin),
            ("crab_", FishSkin), // hard wet shells: as glossy as fish
            ("crust_", FishSkin),
            ("stone_", MatteStone),
            ("wood_", NaturalWood),
            ("decor_", NaturalWood),
            ("tank_", PolishedTile),
        };

        public static MaterialProfile ForModel(string id)
        {
            foreach (var (prefix, profile) in ByModel)
                if (id.StartsWith(prefix)) return profile;
            return MatteStone;
        }

        // Gold and brass as the concept art paints them (warm yellow, saturated, not dark): the metal of a metal profile's
        // model when its AI metallic map is flat. Cream glass and lavender paint stay out.
        public static bool LooksMetal(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return h >= 0.08f && h <= 0.16f && s >= 0.25f && v >= 0.45f; // the lamp's gold came out a muted tan (s 0.25-0.35)
        }

        // An AI smoothness spread over the profile's range: its own spread (the 5th to 95th percentile of the map) is
        // stretched to the range, so the map's variation stays and its level comes from the profile. A map with no
        // spread (TRELLIS often bakes one roughness for the whole model) takes the middle of the range.
        public static float Remap(MaterialProfile p, float smoothness, float lo, float hi)
        {
            float t = hi - lo < 0.04f ? 0.5f : Mathf.Clamp01((smoothness - lo) / (hi - lo));
            return Mathf.Lerp(p.smoothMin, p.smoothMax, t);
        }
    }
}
