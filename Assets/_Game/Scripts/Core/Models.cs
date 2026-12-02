using System;
using System.Collections.Generic;
using UnityEngine;

// Save-data model (PRD §16). Single local player, so ownerId is omitted.
// Times are UTC ISO 8601; "" stands for "none" because JsonUtility has no nulls.
namespace DearOcean
{
    public enum ItemLocation { BAG = 0, PLACED = 1 }

    [Serializable]
    public class Appearance
    {
        public string primaryColor;
        public string secondaryColor;
        public string pattern;
        public float scale = 1f;
        public string effectId;
    }

    [Serializable]
    public class ItemInstance
    {
        public string id;
        public string templateId;
        public string category;
        public string name;
        public string description;
        public string sourceDiaryId;   // "" once the diary is deleted
        public string rewardBatchId;
        public string createdAt;
        public int appearanceSeed;
        public Appearance appearance;
        public ItemLocation location;
        public string tankId;          // "" while in the bag
        public bool isNew = true;
        public bool isFavorite;
    }

    [Serializable]
    public class DiaryEntry
    {
        public string id;
        public string createdAt;
        public string updatedAt;
        public string localDate;
        public string title;
        public string content;
        public List<string> selectedMoods = new List<string>();
        public string rewardBatchId;
    }

    [Serializable]
    public class RewardBatch
    {
        public string id;
        public string diaryId;
        public string requestId;
        public int configVersion;
        public string quantityTier;
        public int quantity;
        public string effectId;
        public List<string> itemIds = new List<string>();
        public bool revealSeen;
        public string createdAt;
    }

    [Serializable]
    public class Placement
    {
        public string itemId;
        public Vector3 position;       // tank-local; origin is the centre of the tank floor
        public Vector3 rotationEuler;
        public float scale = 1f;
        public Placement Clone() => (Placement)MemberwiseClone();
    }

    [Serializable]
    public class Tank
    {
        public string id;
        public string roomId;
        public string name;
        public string tankType = "RECTANGULAR";
        public string sizeId;
        public int capacity;
        public string themeId;
        public string styleId = TankStyles.Default; // saves from before tank styles have none: they get the default
        public List<Placement> placements = new List<Placement>();
        public int revision;
    }

    [Serializable]
    public class CollectionEntry
    {
        public string templateId;
        public string firstFoundAt;
        public int totalCount;
        public bool seen;
    }

    [Serializable]
    public class DiaryDraft
    {
        public string title = "";
        public string content = "";
        public List<string> moods = new List<string>();
        public bool IsEmpty => string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(content) && moods.Count == 0;
    }

    [Serializable]
    public class GameSettings
    {
        public bool soundOn = true;
        public bool reduceEffects;
        public string character = Characters.Default;
    }

    // Player bodies: model ids under Resources/Models.
    public static class Characters
    {
        public const string Default = "player";
        public static readonly (string id, string label)[] All = { ("player", "여자아이"), ("player_male", "남자아이") };

        public static string Label(string id)
        {
            foreach (var c in All) if (c.id == id) return c.label;
            return All[0].label;
        }
    }

    [Serializable]
    public class SaveData
    {
        public int schemaVersion = 1;
        public List<DiaryEntry> diaries = new List<DiaryEntry>();
        public List<RewardBatch> batches = new List<RewardBatch>();
        public List<ItemInstance> items = new List<ItemInstance>();
        public List<Tank> tanks = new List<Tank>();
        public List<CollectionEntry> collection = new List<CollectionEntry>();
        public DiaryDraft draft = new DiaryDraft();
        public GameSettings settings = new GameSettings();
        public int unseenBagCount;
    }

    public static class Categories
    {
        public static readonly string[] All =
            { "FISH", "DEEP_FISH", "CRUSTACEAN", "OTHER_CREATURE", "CORAL", "SEAWEED", "PLANT_MOSS", "STONE_MINERAL", "WOOD", "DECOR" };

        public static string Label(string id) => id switch
        {
            "FISH" => "물고기",
            "DEEP_FISH" => "심해어",
            "CRUSTACEAN" => "갑각류",
            "OTHER_CREATURE" => "해양 생물",
            "CORAL" => "산호",
            "SEAWEED" => "해조류",
            "PLANT_MOSS" => "수초·이끼",
            "STONE_MINERAL" => "돌·광물",
            "WOOD" => "유목",
            "DECOR" => "장식",
            _ => id,
        };

        // Top-level groups used by the bag and the collection on small screens (PRD §8.2).
        public static readonly (string id, string label)[] Groups =
            { ("ALL", "전체"), ("CREATURE", "생물"), ("PLANT", "식물/산호"), ("DECO", "장식") };

        public static string Group(string category) => category switch
        {
            "FISH" or "DEEP_FISH" or "CRUSTACEAN" or "OTHER_CREATURE" => "CREATURE",
            "CORAL" or "SEAWEED" or "PLANT_MOSS" => "PLANT",
            _ => "DECO",
        };

        public static bool InGroup(string category, string group) => group == "ALL" || Group(category) == group;
    }

    public static class Moods
    {
        public static readonly (string id, string label)[] All =
            { ("happy", "기쁨"), ("calm", "평온"), ("neutral", "보통"), ("sad", "슬픔"), ("angry", "화남"), ("worried", "걱정") };

        public static string Label(string id)
        {
            foreach (var m in All) if (m.id == id) return m.label;
            return id;
        }
    }

    public static class Themes
    {
        public static readonly (string id, string label)[] All = { ("ocean", "기본 바다"), ("winter", "겨울 설원") };

        public static bool Exists(string id)
        {
            foreach (var t in All) if (t.id == id) return true;
            return false;
        }

        public static string Label(string id)
        {
            foreach (var t in All) if (t.id == id) return t.label;
            return id;
        }
    }

    // How a tank's shell looks (frame, stand, glass shape), chosen per tank in edit mode like the theme.
    public static class TankStyles
    {
        public const string Default = "round";
        public static readonly (string id, string label)[] All = { ("round", "라운드"), ("stone", "사암") };

        public static bool Exists(string id)
        {
            foreach (var t in All) if (t.id == id) return true;
            return false;
        }

        public static string Resolve(string id) => Exists(id) ? id : Default;

        public static string Label(string id)
        {
            foreach (var t in All) if (t.id == id) return t.label;
            return id;
        }
    }

    public static class TankSpecs
    {
        public static int SizeRank(string sizeId) => sizeId == "LARGE" ? 2 : sizeId == "MEDIUM" ? 1 : 0;

        // Inner water volume (width, height, depth) in metres.
        public static Vector3 Inner(string sizeId) => sizeId switch
        {
            "LARGE" => new Vector3(3.2f, 1.4f, 1.1f),
            "MEDIUM" => new Vector3(2.1f, 1.1f, 0.9f),
            _ => new Vector3(1.3f, 0.85f, 0.7f),
        };

        // Creature + decor capacity (PRD §10.4 proposed test values; tune after device profiling).
        public static int Capacity(string sizeId) => sizeId switch { "LARGE" => 48, "MEDIUM" => 24, _ => 12 };
    }
}
