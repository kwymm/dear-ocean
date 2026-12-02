using System;
using UnityEngine;

namespace DearOcean
{
    // shortcut: one-time gift of 3 clownfish in the tank next to the start point, so the web build shows the
    // pipeline model without writing diaries first; delete this file once more species have models.
    public static class PreviewGift
    {
        const string TemplateId = "fish_clownfish", TankId = "tank_c";

        public static void Apply(Game game)
        {
            if (game.Data.items.Exists(i => i.templateId == TemplateId)) return; // already gifted, or found by playing
            var t = game.Catalog.Get(TemplateId);
            var tank = game.FindTank(TankId);
            if (t == null || tank == null || tank.placements.Count + 3 > tank.capacity) return;

            var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var session = new TankEditSession(tank);
            for (int k = 0; k < 3; k++)
            {
                var item = new ItemInstance
                {
                    id = "gift_clownfish_" + k, templateId = t.id, category = t.category, name = t.baseName, description = t.description,
                    createdAt = now, appearanceSeed = k, appearance = RewardService.BuildAppearance(t, k),
                    location = ItemLocation.BAG, tankId = "", sourceDiaryId = "",
                };
                game.Data.items.Add(item);
                session.placements.Add(new Placement { itemId = item.id, position = new Vector3(-0.6f + 0.6f * k, 0.45f + 0.2f * k, 0f) });
            }
            if (game.Discovery(t.id) == null) game.Data.collection.Add(new CollectionEntry { templateId = t.id, firstFoundAt = now, totalCount = 3 });
            var error = game.CommitTank(session); // saves; on failure the fish stay in the bag
            if (error != null) Debug.LogWarning("[PreviewGift] " + error);
        }
    }
}
