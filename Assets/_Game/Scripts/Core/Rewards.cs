using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Reward config, item catalog and the draw itself (PRD §5, §7).
// Nothing here ever sees diary text, moods or titles: the draw only depends on the RNG.
namespace DearOcean
{
    public interface IRandom
    {
        int Next(int minInclusive, int maxExclusive);
    }

    public sealed class SeededRandom : IRandom
    {
        readonly System.Random random;
        public SeededRandom(int seed) { random = new System.Random(seed); }
        public int Next(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

        // Seed from the OS CSPRNG, never from diary content or the write time (PRD §7.1).
        public static SeededRandom FromEntropy()
        {
            var bytes = new byte[4];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return new SeededRandom(BitConverter.ToInt32(bytes, 0));
        }
    }

    public static class Weighted
    {
        // roll is in [0, sum). Weights 35/45/15/5 map rolls 0-34, 35-79, 80-94, 95-99 (PRD §19.2).
        public static int Index(IReadOnlyList<int> weights, int roll)
        {
            int acc = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                acc += weights[i];
                if (roll < acc) return i;
            }
            throw new ArgumentOutOfRangeException(nameof(roll));
        }

        public static int Pick(IRandom rng, IReadOnlyList<int> weights) => Index(weights, rng.Next(0, weights.Sum()));
    }

    [Serializable]
    public class QuantityTier
    {
        public string id;
        public int weight;
        public int min;
        public int max;
        public string effectId;
    }

    [Serializable]
    public class CategoryWeight
    {
        public string id;
        public int weight;
    }

    [Serializable]
    public class RevealTiming
    {
        public float gather = 0.5f, ripple = 0.6f, burst = 0.5f, perItem = 0.35f, badge = 0.3f;
    }

    [Serializable]
    public class RewardConfig
    {
        public int configVersion;
        public List<QuantityTier> quantityTiers = new List<QuantityTier>();
        public List<CategoryWeight> categoryWeights = new List<CategoryWeight>();
        public RevealTiming reveal = new RevealTiming();

        // Rejects the whole config on any problem, so a bad file is never half-applied (PRD §5.4).
        public static RewardConfig Parse(string json)
        {
            var config = JsonUtility.FromJson<RewardConfig>(json);
            var errors = config.Validate();
            if (errors.Count > 0) throw new InvalidOperationException("RewardConfig invalid: " + string.Join("; ", errors));
            return config;
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (quantityTiers.Count == 0) errors.Add("no quantity tiers");
            if (quantityTiers.Sum(t => t.weight) != 100) errors.Add("tier weights must sum to 100");
            foreach (var t in quantityTiers)
                if (t.weight < 0 || t.min < 1 || t.min > t.max) errors.Add($"bad tier {t.id}");
            if (quantityTiers.Select(t => t.id).Distinct().Count() != quantityTiers.Count) errors.Add("duplicate tier id");

            if (categoryWeights.Count == 0) errors.Add("no categories");
            if (categoryWeights.Sum(c => c.weight) != 100) errors.Add("category weights must sum to 100");
            foreach (var c in categoryWeights)
                if (c.weight < 0) errors.Add($"bad category weight {c.id}");
            if (categoryWeights.Select(c => c.id).Distinct().Count() != categoryWeights.Count) errors.Add("duplicate category id");
            return errors;
        }
    }

    [Serializable]
    public class ItemTemplate
    {
        public string id;
        public string category;
        public string baseName;
        public string description;
        public string habitat;
        public string prefabKey;          // placeholder model key today, real prefab path later
        public string animationProfile;   // swim, float, crawl, sway, static
        public string placementType;      // SWIM or SURFACE
        public List<string> palette = new List<string>();
        public List<string> patterns = new List<string>();
        public List<string> effects = new List<string>();
        public float minScale = 0.9f;
        public float maxScale = 1.1f;
        public float size = 0.1f;         // rough radius in metres at scale 1
        public int minTank;               // 0 small, 1 medium, 2 large
        public int weight = 1;
        public bool enabled = true;

        public bool IsSwimmer => placementType == "SWIM";
    }

    [Serializable]
    public class ItemCatalog
    {
        public int catalogVersion;
        public List<ItemTemplate> templates = new List<ItemTemplate>();

        [NonSerialized] Dictionary<string, ItemTemplate> byId;
        [NonSerialized] Dictionary<string, List<ItemTemplate>> enabledByCategory;

        public static ItemCatalog Parse(string json, RewardConfig config)
        {
            var catalog = JsonUtility.FromJson<ItemCatalog>(json);
            var errors = catalog.Validate(config);
            if (errors.Count > 0) throw new InvalidOperationException("ItemCatalog invalid: " + string.Join("; ", errors));
            return catalog;
        }

        public List<string> Validate(RewardConfig config)
        {
            var errors = new List<string>();
            var known = new HashSet<string>(config.categoryWeights.Select(c => c.id));
            foreach (var dup in templates.GroupBy(t => t.id).Where(g => g.Count() > 1)) errors.Add($"duplicate id {dup.Key}");
            foreach (var t in templates)
            {
                if (!known.Contains(t.category)) errors.Add($"{t.id}: unknown category {t.category}");
                if (t.placementType != "SWIM" && t.placementType != "SURFACE") errors.Add($"{t.id}: bad placementType");
                if (t.palette.Count == 0) errors.Add($"{t.id}: empty palette");
                if (t.palette.Any(c => !ColorUtility.TryParseHtmlString(c, out _))) errors.Add($"{t.id}: bad colour");
                if (t.minScale <= 0 || t.minScale > t.maxScale) errors.Add($"{t.id}: bad scale range");
                if (t.size <= 0 || t.weight < 0) errors.Add($"{t.id}: bad size or weight");
                if (string.IsNullOrEmpty(t.baseName) || string.IsNullOrEmpty(t.description)) errors.Add($"{t.id}: missing name or description");
            }
            foreach (var c in config.categoryWeights.Where(c => c.weight > 0))
                if (!templates.Any(t => t.category == c.id && t.enabled && t.weight > 0)) errors.Add($"category {c.id} has no enabled template");
            return errors;
        }

        public ItemTemplate Get(string id)
        {
            byId ??= templates.ToDictionary(t => t.id);
            return byId.TryGetValue(id, out var t) ? t : null;
        }

        public List<ItemTemplate> Enabled(string category)
        {
            enabledByCategory ??= templates.Where(t => t.enabled && t.weight > 0).GroupBy(t => t.category).ToDictionary(g => g.Key, g => g.ToList());
            return enabledByCategory.TryGetValue(category, out var list) ? list : new List<ItemTemplate>();
        }

        public int EnabledCount => templates.Count(t => t.enabled);
    }

    public sealed class RewardDraw
    {
        public QuantityTier tier;
        public readonly List<(ItemTemplate template, int seed)> slots = new List<(ItemTemplate, int)>();
    }

    public sealed class RewardService
    {
        readonly RewardConfig config;
        readonly ItemCatalog catalog;
        readonly IRandom rng;

        public RewardService(RewardConfig config, ItemCatalog catalog, IRandom rng)
        {
            this.config = config;
            this.catalog = catalog;
            this.rng = rng;
        }

        // Takes no diary data on purpose (PRD §1.2, §7.1).
        public RewardDraw Draw()
        {
            var draw = new RewardDraw();
            draw.tier = config.quantityTiers[Weighted.Pick(rng, config.quantityTiers.Select(t => t.weight).ToList())];
            int count = rng.Next(draw.tier.min, draw.tier.max + 1); // uniform within the tier, both ends inclusive
            var categoryWeights = config.categoryWeights.Select(c => c.weight).ToList();
            for (int i = 0; i < count; i++)
            {
                var category = config.categoryWeights[Weighted.Pick(rng, categoryWeights)].id;
                var pool = catalog.Enabled(category);
                var template = pool[Weighted.Pick(rng, pool.Select(t => t.weight).ToList())];
                draw.slots.Add((template, rng.Next(0, int.MaxValue)));
            }
            return draw;
        }

        // Appearance comes only from the item's own seed, so it can be rebuilt and tested in isolation.
        public static Appearance BuildAppearance(ItemTemplate t, int seed)
        {
            var r = new System.Random(seed);
            string Pick(List<string> list, string fallback) => list.Count == 0 ? fallback : list[r.Next(list.Count)];
            var primary = Pick(t.palette, "#FFFFFF");
            return new Appearance
            {
                primaryColor = primary,
                secondaryColor = Pick(t.palette, primary),
                pattern = Pick(t.patterns, "plain"),
                effectId = Pick(t.effects, "none"),
                scale = (float)Math.Round(t.minScale + r.NextDouble() * (t.maxScale - t.minScale), 2),
            };
        }
    }
}
