using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DearOcean
{
    public sealed class SaveFailedException : Exception
    {
        public SaveFailedException(Exception inner) : base("save failed", inner) { }
    }

    // Whole-file JSON save. Never log the contents: they hold diary text.
    // No backup copy on purpose: it would keep a deleted diary's text on disk.
    // shortcut: plain JSON in persistentDataPath, encrypt with the platform keystore before shipping real diaries (PRD §17).
    public sealed class SaveRepository
    {
        readonly string path;
        public SaveRepository(string path) { this.path = path; }

        public SaveData Load()
        {
            // The .tmp copy is complete before the old file is deleted, so it covers a crash between delete and move.
            foreach (var p in new[] { path, path + ".tmp" })
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(p));
                    if (data != null) return data;
                }
                catch (ArgumentException) { } // half-written: try the other copy
            }
            // Unreadable: keep it aside so starting fresh never overwrites the only copy.
            if (File.Exists(path)) File.Copy(path, path + ".corrupt", true);
            return null;
        }

        public void Save(SaveData data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            WebPlatform.FlushSaves();
        }
    }

    public sealed class TankEditSession
    {
        public readonly string tankId;
        public readonly int baseRevision;
        public string themeId;
        public string styleId;
        public readonly List<Placement> placements;

        public TankEditSession(Tank tank)
        {
            tankId = tank.id;
            baseRevision = tank.revision;
            themeId = tank.themeId;
            styleId = TankStyles.Resolve(tank.styleId);
            placements = tank.placements.Select(p => p.Clone()).ToList();
        }
    }

    public enum BagView { BAG, PLACED, ALL }
    public enum BagSort { NEWEST, NAME, CATEGORY }

    // Every screen reads and writes through this one object, so there is a single inventory (PRD §15.1).
    // Each mutation is applied in memory and written in one file save; if the write fails the last good save is reloaded.
    public sealed class Game
    {
        public const int MaxDiaryLength = 2000;
        public const int MaxNameLength = 20;
        public const float MinPlacementScale = 0.8f, MaxPlacementScale = 1.2f;
        const float Eps = 0.001f, OverlapFactor = 0.7f;

        public SaveData Data { get; private set; }
        public readonly RewardConfig Config;
        public readonly ItemCatalog Catalog;
        public event Action Changed;

        readonly SaveRepository repo;
        readonly RewardService rewards;
        readonly Func<DateTime> utcNow;
        Dictionary<string, ItemInstance> itemIndex;
        SaveData indexedData;

        public Game(RewardConfig config, ItemCatalog catalog, SaveRepository repo, IRandom rng, Func<DateTime> utcNow)
        {
            Config = config;
            Catalog = catalog;
            this.repo = repo;
            this.utcNow = utcNow;
            rewards = new RewardService(config, catalog, rng);
            Data = LoadOrNew();
        }

        SaveData LoadOrNew()
        {
            var data = repo.Load();
            if (data == null) return NewSave();
            AddFloorTanks(data);
            DropTanksOffFloor(data);
            return data;
        }

        public static SaveData NewSave()
        {
            var data = new SaveData();
            AddFloorTanks(data);
            return data;
        }

        // Gives a save every tank slot of the floor it lacks (saves from before the floor map had only tank_a~c);
        // tanks already there keep everything
        public static void AddFloorTanks(SaveData data)
        {
            foreach (var s in Floor1.Slots)
                if (!data.tanks.Exists(t => t.id == s.id))
                    data.tanks.Add(new Tank { id = s.id, roomId = s.roomId, name = s.name, sizeId = s.sizeId, capacity = TankSpecs.Capacity(s.sizeId), themeId = "ocean" });
        }

        // The floor went from 30 walled-in tanks to one terrace of 10 (2026-12-04, the user chose to drop the rest): a tank
        // with no place on the floor goes, and its items go back to the bag
        public static void DropTanksOffFloor(SaveData data)
        {
            foreach (var tank in data.tanks.Where(t => Floor1.SlotOf(t.id) == null).ToList())
            {
                foreach (var p in tank.placements)
                {
                    var item = data.items.Find(i => i.id == p.itemId);
                    if (item == null) continue;
                    item.location = ItemLocation.BAG;
                    item.tankId = "";
                }
                data.tanks.Remove(tank);
            }
        }

        string Now() => utcNow().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        static string NewId(string prefix) => prefix + "_" + Guid.NewGuid().ToString("N").Substring(0, 12);

        void Persist()
        {
            try { repo.Save(Data); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Data = LoadOrNew(); // roll back to the last good save
                Changed?.Invoke();
                throw new SaveFailedException(e);
            }
            Changed?.Invoke();
        }

        // ---------- Diary ----------

        public static string ValidateDiary(string content, IList<string> moods)
        {
            if (string.IsNullOrWhiteSpace(content) && (moods == null || moods.Count == 0)) return "내용을 쓰거나 감정을 골라 주세요.";
            if (content != null && content.Length > MaxDiaryLength) return $"최대 {MaxDiaryLength}자까지 쓸 수 있어요.";
            return null;
        }

        // requestId identifies one press of the save button: a repeat returns the first result instead of paying again.
        public RewardBatch WriteDiary(string requestId, string title, string content, IList<string> moods, string localDate)
        {
            var existing = Data.batches.Find(b => b.requestId == requestId);
            if (existing != null) return existing;
            var error = ValidateDiary(content, moods);
            if (error != null) throw new ArgumentException(error);

            var now = Now();
            var entry = new DiaryEntry
            {
                id = NewId("diary"),
                createdAt = now,
                updatedAt = now,
                localDate = localDate,
                title = (title ?? "").Trim(),
                content = content ?? "",
                selectedMoods = (moods ?? Array.Empty<string>()).ToList(),
            };
            var batch = Grant(entry.id, requestId, now);
            entry.rewardBatchId = batch.id;
            Data.diaries.Add(entry);
            Data.draft = new DiaryDraft();
            Persist();
            return batch;
        }

        RewardBatch Grant(string diaryId, string requestId, string now)
        {
            var draw = rewards.Draw();
            var batch = new RewardBatch
            {
                id = NewId("batch"),
                diaryId = diaryId,
                requestId = requestId,
                configVersion = Config.configVersion,
                quantityTier = draw.tier.id,
                quantity = draw.slots.Count,
                effectId = draw.tier.effectId,
                createdAt = now,
            };
            foreach (var (t, seed) in draw.slots)
            {
                var item = new ItemInstance
                {
                    id = NewId("item"),
                    templateId = t.id,
                    category = t.category,
                    name = t.baseName,
                    description = t.description,
                    sourceDiaryId = diaryId,
                    rewardBatchId = batch.id,
                    createdAt = now,
                    appearanceSeed = seed,
                    appearance = RewardService.BuildAppearance(t, seed),
                    location = ItemLocation.BAG,
                    tankId = "",
                };
                Data.items.Add(item);
                batch.itemIds.Add(item.id);
                RecordDiscovery(t.id, now);
            }
            Data.batches.Add(batch);
            Data.unseenBagCount += batch.quantity;
            return batch;
        }

        // Editing never pays out again (PRD §4.2).
        public void EditDiary(string diaryId, string title, string content, IList<string> moods)
        {
            var error = ValidateDiary(content, moods);
            if (error != null) throw new ArgumentException(error);
            var d = FindDiary(diaryId) ?? throw new ArgumentException("기록을 찾을 수 없어요.");
            d.title = (title ?? "").Trim();
            d.content = content ?? "";
            d.selectedMoods = (moods ?? Array.Empty<string>()).ToList();
            d.updatedAt = Now();
            Persist();
        }

        // Removes the text and moods; items stay but lose the link (PRD §4.3).
        public void DeleteDiary(string diaryId)
        {
            var d = FindDiary(diaryId);
            if (d == null) return;
            Data.diaries.Remove(d);
            foreach (var i in Data.items) if (i.sourceDiaryId == diaryId) i.sourceDiaryId = "";
            foreach (var b in Data.batches) if (b.diaryId == diaryId) b.diaryId = "";
            Persist();
        }

        public void SaveDraft(DiaryDraft draft)
        {
            Data.draft = draft;
            Persist();
        }

        public DiaryEntry FindDiary(string id) => string.IsNullOrEmpty(id) ? null : Data.diaries.Find(d => d.id == id);
        public RewardBatch FindBatch(string id) => Data.batches.Find(b => b.id == id);
        public RewardBatch PendingReveal => Data.batches.Find(b => !b.revealSeen);

        public void MarkRevealSeen(string batchId)
        {
            var b = FindBatch(batchId);
            if (b == null || b.revealSeen) return;
            b.revealSeen = true;
            Persist();
        }

        // ---------- Bag ----------

        public ItemInstance FindItem(string id)
        {
            if (itemIndex == null || indexedData != Data || itemIndex.Count != Data.items.Count)
            {
                itemIndex = Data.items.ToDictionary(i => i.id); // items are never removed, so a count change means new items
                indexedData = Data;
            }
            return id != null && itemIndex.TryGetValue(id, out var item) ? item : null;
        }

        public Tank FindTank(string id) => string.IsNullOrEmpty(id) ? null : Data.tanks.Find(t => t.id == id);

        public List<ItemInstance> QueryItems(BagView view, string group, BagSort sort)
        {
            var q = Data.items.Where(i => Categories.InGroup(i.category, group));
            if (view == BagView.BAG) q = q.Where(i => i.location == ItemLocation.BAG);
            if (view == BagView.PLACED) q = q.Where(i => i.location == ItemLocation.PLACED);
            q = sort switch
            {
                BagSort.NAME => q.OrderBy(i => i.name, StringComparer.Ordinal),
                BagSort.CATEGORY => q.OrderBy(i => Array.IndexOf(Categories.All, i.category)).ThenBy(i => i.name, StringComparer.Ordinal),
                _ => q.Reverse(), // items are appended in grant order, so reversed is newest first
            };
            return q.ToList();
        }

        public void ClearBagBadge()
        {
            if (Data.unseenBagCount == 0) return;
            Data.unseenBagCount = 0;
            Persist();
        }

        public void MarkItemSeen(string itemId)
        {
            var i = FindItem(itemId);
            if (i == null || !i.isNew) return;
            i.isNew = false;
            Persist();
        }

        public string RenameItem(string itemId, string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > MaxNameLength) return $"이름은 1~{MaxNameLength}자로 지어 주세요.";
            FindItem(itemId).name = name;
            Persist();
            return null;
        }

        // ---------- Collection ----------

        void RecordDiscovery(string templateId, string now)
        {
            var c = Data.collection.Find(x => x.templateId == templateId);
            if (c == null) Data.collection.Add(c = new CollectionEntry { templateId = templateId, firstFoundAt = now });
            c.totalCount++;
        }

        public CollectionEntry Discovery(string templateId) => Data.collection.Find(c => c.templateId == templateId);

        public void MarkDiscoverySeen(string templateId)
        {
            var c = Discovery(templateId);
            if (c == null || c.seen) return;
            c.seen = true;
            Persist();
        }

        // ---------- Tanks ----------

        // null when the placement is allowed, otherwise a reason to show the player.
        public string CheckPlacement(Tank tank, IList<Placement> all, Placement p)
        {
            var item = FindItem(p.itemId);
            var t = item == null ? null : Catalog.Get(item.templateId);
            if (t == null) return "알 수 없는 아이템이에요.";
            if (TankSpecs.SizeRank(tank.sizeId) < t.minTank) return "더 큰 수조가 필요해요.";
            if (p.scale < MinPlacementScale - Eps || p.scale > MaxPlacementScale + Eps) return "크기 범위를 벗어났어요.";

            float r = Radius(t, item, p);
            var inner = TankSpecs.Inner(tank.sizeId);
            if (Mathf.Abs(p.position.x) > inner.x / 2 - r + Eps || Mathf.Abs(p.position.z) > inner.z / 2 - r + Eps) return "수조 밖이에요.";
            if (t.IsSwimmer)
            {
                if (p.position.y < r - Eps || p.position.y > inner.y - r + Eps) return "수조 밖이에요.";
                return null;
            }
            if (Mathf.Abs(p.position.y) > Eps) return "바닥에 놓아 주세요.";
            foreach (var o in all)
            {
                if (o.itemId == p.itemId) continue;
                var oi = FindItem(o.itemId);
                var ot = oi == null ? null : Catalog.Get(oi.templateId);
                if (ot == null || ot.IsSwimmer) continue;
                float d = new Vector2(p.position.x - o.position.x, p.position.z - o.position.z).magnitude;
                if (d < (r + Radius(ot, oi, o)) * OverlapFactor) return "다른 장식과 겹쳐요.";
            }
            return null;
        }

        public static float Radius(ItemTemplate t, ItemInstance i, Placement p) => t.size * i.appearance.scale * p.scale;

        // Applies a whole edit at once: removed items go back to the bag, items taken from another tank leave it (PRD §8.3).
        public string CommitTank(TankEditSession s)
        {
            var tank = FindTank(s.tankId);
            if (tank == null) return "수조를 찾을 수 없어요.";
            if (tank.revision != s.baseRevision) return "수조가 이미 바뀌었어요. 다시 열어 주세요.";
            if (s.placements.Count > tank.capacity) return $"수조가 가득 찼어요. (최대 {tank.capacity}개)";
            if (s.placements.Select(p => p.itemId).Distinct().Count() != s.placements.Count) return "같은 아이템이 두 번 들어 있어요.";
            if (!Themes.Exists(s.themeId)) return "알 수 없는 테마예요.";
            if (!TankStyles.Exists(s.styleId)) return "알 수 없는 수조 모양이에요.";
            foreach (var p in s.placements)
            {
                var error = CheckPlacement(tank, s.placements, p);
                if (error != null) return error;
            }

            var keep = new HashSet<string>(s.placements.Select(p => p.itemId));
            foreach (var p in tank.placements)
            {
                if (keep.Contains(p.itemId)) continue;
                var i = FindItem(p.itemId);
                i.location = ItemLocation.BAG;
                i.tankId = "";
            }
            foreach (var id in keep)
            {
                var i = FindItem(id);
                if (i.location == ItemLocation.PLACED && i.tankId != tank.id)
                {
                    var other = FindTank(i.tankId);
                    if (other != null && other.placements.RemoveAll(x => x.itemId == id) > 0) other.revision++;
                }
                i.location = ItemLocation.PLACED;
                i.tankId = tank.id;
                i.isNew = false;
            }
            tank.placements = s.placements.Select(p => p.Clone()).ToList();
            tank.themeId = s.themeId;
            tank.styleId = s.styleId;
            tank.revision++;
            try { Persist(); }
            catch (SaveFailedException) { return "저장하지 못했어요. 다시 시도해 주세요."; }
            return null;
        }

        public void SaveSettings()
        {
            Persist();
        }
    }
}
