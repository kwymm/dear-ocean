using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DearOcean
{
    // shortcut: test stock the user asked for (2026-12-03) so every tank shows the new models without writing diaries;
    // delete this file once players fill their tanks themselves. Runs once per save (items "stock_*"), fills only tanks
    // the player has not touched (empty, or holding just the old clownfish gift), and leaves the collection alone.
    public static class PreviewStock
    {
        // per hall of the old floor (its FloorLayout letter): what lives there; swimmers and floor items are told apart by the catalog
        static readonly Dictionary<char, string[]> Sets = new Dictionary<char, string[]>
        {
            ['A'] = new[] { "crust_shrimp", "fish_puffer", "crab_hermit", "crab_bluecrab", "other_clam", "other_starfish", "other_seacucumber", "stone_pebble", "weed_sealettuce", "stone_limestone" },
            ['B'] = new[] { "fish_butterfly", "crust_shrimp", "other_urchin", "other_starfish", "crab_spider", "crust_lobster", "other_nudibranch", "stone_basalt", "weed_agar", "stone_pebble" },
            ['C'] = new[] { "other_seahorse", "fish_butterfly", "crust_krill", "weed_wakame", "weed_sargassum", "weed_agar", "weed_sealettuce", "stone_limestone", "other_nudibranch" },
            ['D'] = new[] { "crust_krill", "other_seahorse", "other_octopus", "weed_kelp", "weed_wakame", "weed_kelp", "other_urchin", "stone_basalt", "crab_spider" },
            ['E'] = new[] { "fish_clownfish", "fish_bluetang", "other_moonjelly", "other_turtle", "coral_brain", "coral_branch", "other_starfish", "other_clam", "stone_limestone", "decor_chest", "weed_agar" },
            ['S'] = new[] { "fish_lionfish", "fish_angelfish", "fish_bluetang", "other_turtle", "coral_soft", "coral_fan", "stone_limestone", "other_urchin", "weed_sargassum", "decor_lighthouse" },
            ['P'] = new[] { "fish_clownfish", "fish_mandarin", "fish_butterfly", "coral_branch", "coral_soft", "coral_mushroom", "coral_brain", "other_clam", "other_starfish" },
            ['Q'] = new[] { "fish_bluetang", "fish_clownfish", "fish_lionfish", "fish_puffer", "coral_table", "coral_fan", "coral_brain", "coral_branch", "coral_soft", "other_nudibranch" },
            ['R'] = new[] { "fish_butterfly", "fish_mandarin", "fish_angelfish", "other_moonjelly", "coral_fan", "coral_table", "coral_mushroom", "coral_branch", "decor_shipwreck", "stone_crystal" },
            ['F'] = new[] { "fish_neon", "fish_guppy", "fish_goldfish", "fish_betta", "fish_discus", "fish_corydoras", "fish_medaka", "fish_koi", "fish_arowana", "plant_vallisneria", "plant_anubias", "plant_ludwigia", "moss_java", "moss_marimo", "wood_root", "wood_branch", "crust_crayfish" },
            ['K'] = new[] { "fish_lionfish", "other_octopus", "crust_shrimp", "decor_cave", "stone_basalt", "stone_limestone", "crust_lobster", "crab_spider", "other_urchin", "wood_log" },
            ['X'] = new[] { "deep_angler", "deep_blobfish", "deep_barreleye", "deep_viperfish", "deep_lanternfish", "deep_lizardfish", "stone_crystal", "stone_basalt", "decor_shipwreck", "decor_chest", "stone_pebble" },
            ['W'] = new[] { "fish_whaleshark", "fish_manta", "fish_hammerhead", "other_turtle", "fish_bluetang", "coral_table", "coral_fan", "stone_limestone", "decor_shipwreck", "decor_cave", "weed_kelp" },
        };

        public static void Apply(Game game)
        {
            if (game.Data.items.Exists(i => i.id.StartsWith("stock_"))) return;
            var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            int n = 0;
            for (int si = 0; si < Floor1.Slots.Count; si++)
            {
                var slot = Floor1.Slots[si];
                var tank = game.FindTank(slot.id);
                if (tank == null || tank.placements.Exists(p => !p.itemId.StartsWith("gift_"))) continue; // the player's own tank
                if (!Sets.TryGetValue("AREPWQCDSX"[si % 10], out var ids)) continue; // a hall's set per slot, the jellies in the jelly tank
                var templates = ids.Select(game.Catalog.Get).Where(t => t != null && TankSpecs.SizeRank(tank.sizeId) >= t.minTank).ToList();
                var rng = new System.Random(slot.id.GetHashCode());
                var session = new TankEditSession(tank);
                var inner = TankSpecs.Inner(tank.sizeId);
                int rank = TankSpecs.SizeRank(tank.sizeId);
                int swimmers = new[] { 5, 8, 12 }[rank], floor = new[] { 4, 6, 9 }[rank];

                Placement Add(ItemTemplate t)
                {
                    var item = new ItemInstance
                    {
                        id = $"stock_{n++}", templateId = t.id, category = t.category, name = t.baseName, description = t.description,
                        createdAt = now, appearanceSeed = n, appearance = RewardService.BuildAppearance(t, n),
                        location = ItemLocation.BAG, tankId = "", sourceDiaryId = "", isNew = false,
                    };
                    game.Data.items.Add(item);
                    var p = new Placement { itemId = item.id, rotationEuler = new Vector3(0, rng.Next(-40, 41), 0) };
                    session.placements.Add(p);
                    return p;
                }
                float R(ItemTemplate t, Placement p) => Game.Radius(t, game.FindItem(p.itemId), p);
                float Range(float half, float r) => (float)(rng.NextDouble() * 2 - 1) * Mathf.Max(0, half - r);

                var swim = templates.Where(t => t.IsSwimmer).ToList();
                for (int k = 0, added = 0; swim.Count > 0 && added < swimmers; k++)
                {
                    var t = swim[k % swim.Count];
                    for (int school = t.size < 0.07f ? 3 : 1; school > 0 && added < swimmers; school--, added++) // small fish in threes
                    {
                        var p = Add(t);
                        float r = R(t, p);
                        p.position = new Vector3(Range(inner.x / 2, r), r + (float)rng.NextDouble() * Mathf.Max(0, inner.y - 2 * r), Range(inner.z / 2, r));
                        p.rotationEuler = new Vector3(0, rng.Next(0, 360), 0);
                        if (game.CheckPlacement(tank, session.placements, p) == null) continue;
                        session.placements.Remove(p); // too big for this tank: one bad fish must not fail the whole commit
                        game.Data.items.RemoveAll(i => i.id == p.itemId);
                    }
                }

                // floor items in two rows, tall ones at the back; one that does not fit is dropped
                var ground = templates.Where(t => !t.IsSwimmer).ToList();
                for (int k = 0; ground.Count > 0 && k < floor; k++)
                {
                    var t = ground[k % ground.Count];
                    var p = Add(t);
                    float r = R(t, p);
                    bool back = k % 2 == 0;
                    int perRow = (floor + 1) / 2, slotInRow = k / 2;
                    float x = -inner.x / 2 + r + (inner.x - 2 * r) * (slotInRow + 0.5f) / perRow;
                    p.position = new Vector3(x + Range(0.08f, 0), 0, back ? inner.z / 2 - r - 0.02f : -inner.z / 2 + r + 0.08f);
                    if (game.CheckPlacement(tank, session.placements, p) == null) continue;
                    p.scale = Game.MinPlacementScale;
                    if (game.CheckPlacement(tank, session.placements, p) == null) continue;
                    session.placements.Remove(p);
                    game.Data.items.RemoveAll(i => i.id == p.itemId);
                }

                var error = game.CommitTank(session); // saves; on failure this tank's items stay in the bag
                if (error != null) Debug.LogWarning($"[PreviewStock] {slot.id}: {error}");
            }
        }
    }
}
