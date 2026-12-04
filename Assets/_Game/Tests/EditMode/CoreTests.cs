using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DearOcean.Tests
{
    public class CoreTests
    {
        string dir;

        static RewardConfig Config() => RewardConfig.Parse(Resources.Load<TextAsset>("RewardConfig").text);
        static ItemCatalog Catalog(RewardConfig c) => ItemCatalog.Parse(Resources.Load<TextAsset>("ItemCatalog").text, c);

        [SetUp] public void SetUp() => dir = Path.Combine(Path.GetTempPath(), "dearocean_test_" + Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        Game NewGame(int seed, string file = "save.json")
        {
            var c = Config();
            return new Game(c, Catalog(c), new SaveRepository(Path.Combine(dir, file)), new SeededRandom(seed),
                () => new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));
        }

        // Test fixture: puts an item of a chosen species straight into the bag.
        static ItemInstance AddItem(Game g, string templateId)
        {
            var t = g.Catalog.Get(templateId);
            var item = new ItemInstance
            {
                id = "test_" + Guid.NewGuid().ToString("N"), templateId = t.id, category = t.category, name = t.baseName,
                description = t.description, appearance = new Appearance { primaryColor = "#FFFFFF", secondaryColor = "#FFFFFF", scale = 1f },
                location = ItemLocation.BAG, tankId = "", sourceDiaryId = "",
            };
            g.Data.items.Add(item);
            return item;
        }

        // ---------- Probabilities (PRD §19.2) ----------

        [Test]
        public void TierBoundariesMatchSpec()
        {
            var w = Config().quantityTiers.Select(t => t.weight).ToList();
            Assert.AreEqual(0, Weighted.Index(w, 0));
            Assert.AreEqual(0, Weighted.Index(w, 34));
            Assert.AreEqual(1, Weighted.Index(w, 35));
            Assert.AreEqual(1, Weighted.Index(w, 79));
            Assert.AreEqual(2, Weighted.Index(w, 80));
            Assert.AreEqual(2, Weighted.Index(w, 94));
            Assert.AreEqual(3, Weighted.Index(w, 95));
            Assert.AreEqual(3, Weighted.Index(w, 99));
            Assert.Throws<ArgumentOutOfRangeException>(() => Weighted.Index(w, 100));
        }

        [Test]
        public void ShippedDataIsValid()
        {
            var c = Config();
            Assert.IsEmpty(c.Validate());
            CollectionAssert.AreEqual(new[] { 35, 45, 15, 5 }, c.quantityTiers.Select(t => t.weight));
            CollectionAssert.AreEqual(new[] { "WHITE", "BLUE", "GOLD", "RAINBOW" }, c.quantityTiers.Select(t => t.id));
            Assert.GreaterOrEqual(Catalog(c).EnabledCount, 60);
        }

        [Test]
        public void BadConfigIsRejected()
        {
            var c = Config();
            c.quantityTiers[0].weight = 30;
            Assert.IsNotEmpty(c.Validate(), "tier sum != 100");

            c = Config();
            c.quantityTiers[1].min = 7;
            Assert.IsNotEmpty(c.Validate(), "min > max");

            c = Config();
            c.categoryWeights[0].weight -= 1;
            Assert.IsNotEmpty(c.Validate(), "category sum != 100");

            Assert.Throws<InvalidOperationException>(() => RewardConfig.Parse("{\"quantityTiers\":[],\"categoryWeights\":[]}"));
        }

        [Test]
        public void BadCatalogIsRejected()
        {
            var c = Config();
            var cat = Catalog(c);
            foreach (var t in cat.templates.Where(t => t.category == "DECOR")) t.enabled = false;
            Assert.IsTrue(cat.Validate(c).Any(e => e.Contains("DECOR")), "empty active category");

            cat = Catalog(c);
            cat.templates.Add(cat.templates[0]);
            Assert.IsTrue(cat.Validate(c).Any(e => e.Contains("duplicate")));
        }

        [Test]
        public void DistributionMatchesConfig()
        {
            var c = Config();
            var service = new RewardService(c, Catalog(c), new SeededRandom(12345));
            const int draws = 100000;
            var tiers = new Dictionary<string, int>();
            var categories = new Dictionary<string, int>();
            var counts = new HashSet<int>();
            int items = 0;
            for (int i = 0; i < draws; i++)
            {
                var d = service.Draw();
                Assert.That(d.slots.Count, Is.InRange(d.tier.min, d.tier.max));
                tiers[d.tier.id] = (tiers.TryGetValue(d.tier.id, out var n) ? n : 0) + 1;
                counts.Add(d.slots.Count);
                foreach (var (t, _) in d.slots)
                    categories[t.category] = (categories.TryGetValue(t.category, out var m) ? m : 0) + 1;
                items += d.slots.Count;
            }
            foreach (var t in c.quantityTiers)
                Assert.AreEqual(t.weight / 100.0, tiers[t.id] / (double)draws, 0.007, t.id);
            foreach (var w in c.categoryWeights)
                Assert.AreEqual(w.weight / 100.0, categories[w.id] / (double)items, 0.007, w.id);
            CollectionAssert.AreEquivalent(Enumerable.Range(2, 11), counts, "every count 2..12 occurs");
        }

        [Test]
        public void RewardsIgnoreDiaryContent()
        {
            var a = NewGame(7, "a.json");
            var b = NewGame(7, "b.json");
            var ba = a.WriteDiary("r1", "비 오는 하루", "오늘은 비가 내렸다.", new[] { "calm" }, "2026-12-02");
            var bb = b.WriteDiary("r1", "", new string('가', Game.MaxDiaryLength), new[] { "sad", "angry", "worried" }, "2025-01-01");
            Assert.AreEqual(ba.quantityTier, bb.quantityTier);
            Assert.AreEqual(ba.quantity, bb.quantity);
            for (int i = 0; i < ba.quantity; i++)
            {
                var x = a.FindItem(ba.itemIds[i]);
                var y = b.FindItem(bb.itemIds[i]);
                Assert.AreEqual(x.templateId, y.templateId);
                Assert.AreEqual(x.name, y.name);
                Assert.AreEqual(x.description, y.description);
                Assert.AreEqual(JsonUtility.ToJson(x.appearance), JsonUtility.ToJson(y.appearance));
            }
        }

        // ---------- Diary → bag (T02, T03, T06, T07) ----------

        [Test]
        public void WritingADiaryFillsTheBag()
        {
            var g = NewGame(3);
            var batch = g.WriteDiary("r", "", "오늘", new string[0], "2026-12-02");
            var diary = g.Data.diaries.Single();
            Assert.That(batch.quantity, Is.InRange(2, 12));
            Assert.AreEqual(batch.quantity, batch.itemIds.Count);
            var tier = g.Config.quantityTiers.Single(t => t.id == batch.quantityTier);
            Assert.That(batch.quantity, Is.InRange(tier.min, tier.max));
            Assert.AreEqual(diary.rewardBatchId, batch.id);
            foreach (var item in batch.itemIds.Select(g.FindItem))
            {
                Assert.AreEqual(ItemLocation.BAG, item.location);
                Assert.AreEqual(diary.id, item.sourceDiaryId);
                Assert.IsTrue(item.isNew);
            }
            Assert.AreEqual(batch.quantity, g.Data.collection.Sum(c => c.totalCount));
            Assert.AreEqual(batch.quantity, g.Data.unseenBagCount);
            Assert.AreEqual("오늘", NewGame(99).Data.diaries.Single().content, "persisted");
        }

        [Test]
        public void EmptyDiaryIsRejectedButMoodOnlyIsAllowed()
        {
            var g = NewGame(4);
            Assert.Throws<ArgumentException>(() => g.WriteDiary("a", "제목", "   ", null, "d"));
            Assert.IsEmpty(g.Data.items);
            Assert.DoesNotThrow(() => g.WriteDiary("b", "", "", new[] { "happy" }, "d"));
        }

        [Test]
        public void SameRequestIsPaidOnceEvenAfterRestart()
        {
            var g = NewGame(1);
            var first = g.WriteDiary("req", "", "hi", null, "d");
            Assert.AreSame(first, g.WriteDiary("req", "", "hi", null, "d"));
            Assert.AreEqual(1, g.Data.diaries.Count);

            var restarted = NewGame(2);
            Assert.AreEqual(first.id, restarted.WriteDiary("req", "", "hi", null, "d").id);
            Assert.AreEqual(first.quantity, restarted.Data.items.Count);
        }

        [Test]
        public void EditingDoesNotPayAgain()
        {
            var g = NewGame(5);
            g.WriteDiary("r", "", "처음", null, "d");
            int items = g.Data.items.Count;
            g.EditDiary(g.Data.diaries[0].id, "새 제목", "고친 내용", new[] { "calm" });
            Assert.AreEqual(items, g.Data.items.Count);
            Assert.AreEqual("고친 내용", g.Data.diaries[0].content);
        }

        [Test]
        public void DeletingADiaryKeepsItemsAndRemovesText()
        {
            var g = NewGame(6);
            var batch = g.WriteDiary("r", "비밀 제목", "아무도 몰랐으면 하는 이야기", new[] { "worried" }, "d");
            g.DeleteDiary(g.Data.diaries[0].id);

            var reloaded = NewGame(0);
            Assert.IsEmpty(reloaded.Data.diaries);
            Assert.AreEqual(batch.quantity, reloaded.Data.items.Count);
            Assert.IsTrue(reloaded.Data.items.All(i => i.sourceDiaryId == ""));
            Assert.AreEqual(batch.quantity, reloaded.Data.collection.Sum(c => c.totalCount), "collection survives deletion");
            var file = File.ReadAllText(Path.Combine(dir, "save.json"));
            StringAssert.DoesNotContain("아무도 몰랐으면", file);
            StringAssert.DoesNotContain("비밀 제목", file);
        }

        // ---------- Tanks (T08, T09, T10) ----------

        [Test]
        public void CancelledEditChangesNothing()
        {
            var g = NewGame(8);
            var item = AddItem(g, "coral_brain");
            var tank = g.FindTank("tank_a");
            var session = new TankEditSession(tank);
            session.placements.Add(new Placement { itemId = item.id });
            session.themeId = "winter";
            // dropping the session is the cancel
            Assert.IsEmpty(tank.placements);
            Assert.AreEqual("ocean", tank.themeId);
            Assert.AreEqual(ItemLocation.BAG, item.location);
        }

        [Test]
        public void CommitPlacesMovesAndRecallsAtomically()
        {
            var g = NewGame(9);
            var fish = AddItem(g, "fish_guppy");
            var rock = AddItem(g, "stone_basalt");
            var a = g.FindTank("tank_a");
            var b = g.FindTank("tank_b");

            var s = new TankEditSession(a) { themeId = "winter" };
            s.placements.Add(new Placement { itemId = fish.id, position = new Vector3(0, 0.4f, 0) });
            s.placements.Add(new Placement { itemId = rock.id, position = Vector3.zero, rotationEuler = new Vector3(0, 45, 0) });
            Assert.IsNull(g.CommitTank(s));
            Assert.AreEqual(ItemLocation.PLACED, fish.location);
            Assert.AreEqual("tank_a", fish.tankId);
            Assert.AreEqual("winter", a.themeId);

            var move = new TankEditSession(b);
            move.placements.Add(new Placement { itemId = fish.id, position = new Vector3(0.5f, 0.5f, 0) });
            Assert.IsNull(g.CommitTank(move));
            Assert.AreEqual("tank_b", fish.tankId);
            Assert.IsFalse(a.placements.Any(p => p.itemId == fish.id), "moved out of the first tank");

            var recall = new TankEditSession(g.FindTank("tank_a"));
            recall.placements.Clear();
            Assert.IsNull(g.CommitTank(recall));
            Assert.AreEqual(ItemLocation.BAG, rock.location);
            Assert.AreEqual("", rock.tankId);

            var restarted = NewGame(0);
            Assert.AreEqual("tank_b", restarted.FindItem(fish.id).tankId);
            Assert.AreEqual(1, restarted.FindTank("tank_b").placements.Count);
            Assert.AreEqual("winter", restarted.FindTank("tank_a").themeId);
        }

        [Test]
        public void TankStyleIsSavedPerTankAndOldSavesGetTheDefault()
        {
            var g = NewGame(11);
            var a = g.FindTank("tank_a");
            Assert.AreEqual(TankStyles.Default, a.styleId);
            Assert.IsNull(g.CommitTank(new TankEditSession(a) { styleId = "stone" }));
            var restarted = NewGame(0);
            Assert.AreEqual("stone", restarted.FindTank("tank_a").styleId);
            Assert.AreEqual(TankStyles.Default, restarted.FindTank("tank_b").styleId, "other tanks keep their own style");
            Assert.IsNotNull(g.CommitTank(new TankEditSession(g.FindTank("tank_b")) { styleId = "no_such_style" }));

            var old = JsonUtility.FromJson<Tank>("{\"id\":\"tank_x\",\"themeId\":\"ocean\"}"); // a tank saved before styles existed
            Assert.AreEqual(TankStyles.Default, new TankEditSession(old).styleId);
        }

        [Test]
        public void InvalidPlacementsAreRejected()
        {
            var g = NewGame(10);
            var small = g.FindTank("tank_a");
            var rock1 = AddItem(g, "stone_basalt");
            var rock2 = AddItem(g, "stone_basalt");
            var shark = AddItem(g, "fish_whaleshark");

            string Try(params Placement[] ps)
            {
                var s = new TankEditSession(g.FindTank("tank_a"));
                s.placements.AddRange(ps);
                return g.CommitTank(s);
            }

            Assert.IsNotNull(Try(new Placement { itemId = rock1.id, position = new Vector3(5, 0, 0) }), "outside");
            Assert.IsNotNull(Try(new Placement { itemId = rock1.id, position = new Vector3(0, 0.3f, 0) }), "floating decor");
            Assert.IsNotNull(Try(new Placement { itemId = rock1.id }, new Placement { itemId = rock2.id }), "overlap");
            Assert.IsNotNull(Try(new Placement { itemId = rock1.id }, new Placement { itemId = rock1.id, position = new Vector3(0.4f, 0, 0) }), "duplicate");
            Assert.IsNotNull(Try(new Placement { itemId = rock1.id, scale = 2f }), "scale");
            Assert.IsNotNull(Try(new Placement { itemId = shark.id, position = new Vector3(0, 0.4f, 0) }), "too big for a small tank");
            Assert.IsNotNull(Try(Enumerable.Range(0, small.capacity + 1).Select(_ => new Placement { itemId = AddItem(g, "fish_neon").id, position = new Vector3(0, 0.4f, 0) }).ToArray()), "capacity");
            Assert.IsEmpty(small.placements);
            Assert.AreEqual(ItemLocation.BAG, rock1.location);

            var stale = new TankEditSession(small);
            Assert.IsNull(Try(new Placement { itemId = rock1.id }));
            Assert.IsNotNull(g.CommitTank(stale), "stale revision");
        }

        [Test]
        public void BagQueriesFilterAndSort()
        {
            var g = NewGame(11);
            var fish = AddItem(g, "fish_guppy");
            var coral = AddItem(g, "coral_brain");
            var s = new TankEditSession(g.FindTank("tank_a"));
            s.placements.Add(new Placement { itemId = coral.id });
            Assert.IsNull(g.CommitTank(s));

            CollectionAssert.AreEqual(new[] { fish }, g.QueryItems(BagView.BAG, "ALL", BagSort.NEWEST));
            CollectionAssert.AreEqual(new[] { coral }, g.QueryItems(BagView.PLACED, "ALL", BagSort.NEWEST));
            CollectionAssert.AreEqual(new[] { coral, fish }, g.QueryItems(BagView.ALL, "ALL", BagSort.NEWEST));
            CollectionAssert.AreEqual(new[] { fish }, g.QueryItems(BagView.ALL, "CREATURE", BagSort.NAME));
            Assert.IsNotNull(g.RenameItem(fish.id, "   "));
            Assert.IsNull(g.RenameItem(fish.id, "나의 구피"));
            Assert.AreEqual("나의 구피", fish.name);
        }

        [Test]
        public void InterruptedSaveIsRecovered()
        {
            var g = NewGame(12);
            g.WriteDiary("r1", "", "첫 기록", null, "d");
            var save = Path.Combine(dir, "save.json");
            File.Move(save, save + ".tmp"); // crash after deleting the old file, before moving the new one in
            Assert.AreEqual(1, NewGame(0).Data.diaries.Count);
            File.Delete(save + ".tmp");
            File.WriteAllText(save, "{ not json");
            Assert.AreEqual(Floor1.Slots.Count, NewGame(0).Data.tanks.Count, "unreadable save starts fresh instead of crashing");
            Assert.AreEqual("{ not json", File.ReadAllText(save + ".corrupt"), "and the unreadable file is kept");
        }

        // tools/blender_retopo.py bakes the dense model's surface into <id>_normal.png; without it the low-poly mesh looks faceted
        [Test]
        public void BakedNormalMapsReachTheMaterials()
        {
            var maps = Directory.GetFiles("Assets/_Game/Resources/Models", "*_normal.png");
            Assert.IsNotEmpty(maps);
            foreach (var path in maps)
            {
                var id = Path.GetFileName(path).Replace("_normal.png", "");
                var model = Resources.Load<GameObject>("Models/" + id);
                Assert.IsNotNull(model, id);
                var mat = model.GetComponentInChildren<Renderer>().sharedMaterial;
                Assert.IsNotNull(mat.GetTexture("_BumpMap"), id + " has no normal map");
                Assert.IsTrue(mat.IsKeywordEnabled("_NORMALMAP"), id + " normal map keyword off");
            }
        }

        // Floor 1 is the picked terrace (overview_2): 10 tanks inside the railing, clear of the main tank's planter and of
        // each other (their stands' outlines), the first three kept in their sizes
        [Test]
        public void FloorOneTanksStandOnTheTerrace()
        {
            Assert.AreEqual(10, Floor1.Slots.Count);
            Assert.AreEqual(10, Floor1.Slots.Select(s => s.id).Distinct().Count());
            Assert.AreEqual("SMALL", Floor1.SlotOf("tank_a").sizeId);
            Assert.AreEqual("MEDIUM", Floor1.SlotOf("tank_b").sizeId);
            Assert.AreEqual("LARGE", Floor1.SlotOf("tank_c").sizeId);
            Vector2[] Footprint(Floor1.Slot s) // the stand's outline on the floor, a point every 10 cm or less along its straight sides
            {
                var o = TankShell.Outline(s.shape, TankSpecs.Inner(s.sizeId), TankShell.Stand)
                    .Select(p => Quaternion.Euler(0, s.yaw, 0) * new Vector3(p.x, 0, p.y) + s.ground).Select(p => new Vector2(p.x, p.z)).ToArray();
                return o.SelectMany((a, i) =>
                {
                    var b = o[(i + 1) % o.Length];
                    int n = Mathf.Max(1, (int)((b - a).magnitude / 0.1f));
                    return Enumerable.Range(0, n).Select(k => Vector2.Lerp(a, b, (float)k / n));
                }).ToArray();
            }
            foreach (var s in Floor1.Slots)
            {
                var f = Footprint(s);
                Assert.Less(f.Max(p => p.magnitude), Floor1.Radius - 0.1f, s.id + " pokes through the railing");
                Assert.Greater(f.Min(p => p.magnitude), Floor1.MainTankRadius + 1.6f, s.id + " is on the main tank's planter");
                foreach (var o in Floor1.Slots)
                    if (o != s) Assert.Greater(Footprint(o).Min(p => f.Min(q => (p - q).magnitude)), 0.6f, s.id + " is against " + o.id);
            }
        }

        // Every tank shape's outline goes round its water's box, and the curved one is fanned whole from the middle
        [Test]
        public void TankOutlinesHoldTheirWater()
        {
            foreach (var size in new[] { "SMALL", "MEDIUM", "LARGE" })
                foreach (var shape in new[] { "drum", "box", "curve" })
                {
                    var inner = TankSpecs.Inner(size);
                    var o = TankShell.Outline(shape, inner, 0.05f);
                    Assert.AreEqual(o.Length, TankShell.Outline(shape, inner, 0.3f).Length, shape + " outlines can be joined");
                    for (int i = 0; i < o.Length; i++)
                    {
                        var a = o[i];
                        var b = o[(i + 1) % o.Length];
                        Assert.Greater((b - a).magnitude, 1e-3f, shape + " has a repeated point");
                        Assert.Greater(a.x * b.y - a.y * b.x, 0f, shape + " is not seen whole from its middle at " + i); // turning one way round the middle
                    }
                    foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                    {
                        var corner = Vector2.Scale(c, new Vector2(inner.x / 2, inner.z / 2));
                        bool inside = false; // crossings of a ray to +x
                        for (int i = 0; i < o.Length; i++)
                        {
                            var a = o[i];
                            var b = o[(i + 1) % o.Length];
                            if ((a.y > corner.y) != (b.y > corner.y) && corner.x < a.x + (corner.y - a.y) / (b.y - a.y) * (b.x - a.x)) inside = !inside;
                        }
                        Assert.IsTrue(inside, shape + " " + size + " leaves its water's corner " + c + " out");
                    }
                }
        }

        [Test]
        public void OldSavesGetTheFloorTanksAndKeepTheirOwn()
        {
            var data = new SaveData();
            data.tanks.Add(new Tank { id = "tank_b", name = "산호의 정원", sizeId = "MEDIUM", capacity = 24, themeId = "winter", revision = 5 });
            Game.AddFloorTanks(data);
            Assert.AreEqual(10, data.tanks.Count);
            var kept = data.tanks.Single(t => t.id == "tank_b");
            Assert.AreEqual("winter", kept.themeId);
            Assert.AreEqual(5, kept.revision);
            Game.AddFloorTanks(data);
            Assert.AreEqual(10, data.tanks.Count, "adding twice changes nothing");
        }

        // A tank of the old 30-tank floor goes, and what was in it goes back to the bag
        [Test]
        public void TanksOffTheFloorGoAndTheirItemsReturnToTheBag()
        {
            var data = new SaveData();
            data.items.Add(new ItemInstance { id = "i1", location = ItemLocation.PLACED, tankId = "f1_A1" });
            var old = new Tank { id = "f1_A1", sizeId = "SMALL" };
            old.placements.Add(new Placement { itemId = "i1" });
            data.tanks.Add(old);
            Game.AddFloorTanks(data);
            Game.DropTanksOffFloor(data);
            Assert.AreEqual(10, data.tanks.Count);
            Assert.IsFalse(data.tanks.Exists(t => t.id == "f1_A1"));
            Assert.AreEqual(ItemLocation.BAG, data.items[0].location);
            Assert.AreEqual("", data.items[0].tankId);
        }
    }
}
