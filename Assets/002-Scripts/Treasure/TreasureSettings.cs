using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The three kinds of treasure, cheapest first.</summary>
public enum TreasureTier
{
    Regular = 0,
    Gold = 1,
    Rainbow = 2
}

/// <summary>How a gem combo is recognised among the gems set in one treasure.</summary>
public enum GemComboRule
{
    /// <summary>At least 'count' of the very same gem (Pair, Three of a Kind).</summary>
    MatchingGems = 0,
    /// <summary>At least one Regular, one Gold and one Rainbow gem.</summary>
    OneOfEachTier = 1,
    /// <summary>All the listed gems, in any order (Royal Set: Ruby + Sapphire + Diamond).</summary>
    ExactGems = 2
}

/// <summary>
/// Tuning for the treasure the player finds in breakable boxes and on enemies and sells at the shop:
/// per tier its name, icon, colour and sell price, and the drop chances for each source.
/// Lives at Resources/Treasure/TreasureSettings (Tools > Treasure > Build Treasure Assets makes it).
/// Each tier holds named items (<see cref="items"/>: Silver Ring, Ruby, Diamond...): a drop rolls the tier, then picks
/// one of its items. The tier icon is the symbol in the HUD, loadout screen and shop rows; an item's own icon is what
/// lies on the floor and shows in the pickup popup.
/// Gems (items marked 'gem') can be set into treasures with sockets (loadout screen, Treasure tab): each set gem adds
/// <see cref="setGemValueMultiplier"/> times its own price, and the best matching <see cref="combos"/> entry
/// multiplies the whole treasure's price.
/// The icons it starts with are PLACEHOLDERS (Assets/013-Datas/Treasure/Placeholder): drop your own sprites in.
/// </summary>
[CreateAssetMenu(fileName = "TreasureSettings", menuName = "Treasure/Treasure Settings")]
public class TreasureSettings : ScriptableObject
{
    public const string ResourcePath = "Treasure/TreasureSettings";

    [Serializable]
    public class Tier
    {
        public string displayName = "Treasure";
        [TextArea] public string description = "";
        [Tooltip("The tier's symbol in the HUD, the loadout screen and the shop's sell rows " +
                 "(and on the floor if the tier has no items).")]
        public Sprite icon;
        [Tooltip("Text colour for this tier (pickup text, HUD count, shop name).")]
        public Color color = Color.white;
        [Tooltip("Coins the shop pays for one, used only when this tier has no items (each item has its own price).")]
        [Min(0)] public int sellValue = 10;
        [Tooltip("The pickup on the floor slowly cycles through colours and pulses (for the rare tier).")]
        public bool shimmer;
    }

    [Serializable]
    public class DropTable
    {
        [Tooltip("Chance (0-100) for each roll to give a Rainbow treasure. Checked first.")]
        [Range(0f, 100f)] public float rainbowChance;
        [Tooltip("Chance (0-100) for each roll to give a Gold treasure.")]
        [Range(0f, 100f)] public float goldChance;
        [Tooltip("Chance (0-100) for each roll to give a Regular treasure.")]
        [Range(0f, 100f)] public float regularChance;
        [Tooltip("How many times to roll. Each roll gives at most one treasure.\n" +
                 "The chances add up: Rainbow 1 + Gold 4 + Regular 10 = 15% to get something per roll.")]
        [Min(0)] public int rolls = 1;
    }

    [Header("Tiers (cheapest first)")]
    public Tier regular = new Tier
    {
        displayName = "Regular Treasure",
        description = "A trinket worth a few coins. Sell it at a shop.",
        color = new Color(0.78f, 0.86f, 0.95f, 1f),
        sellValue = 20
    };
    public Tier gold = new Tier
    {
        displayName = "Gold Treasure",
        description = "Heavy and shiny. A shopkeeper will pay well for it.",
        color = new Color(1f, 0.82f, 0.3f, 1f),
        sellValue = 60
    };
    public Tier rainbow = new Tier
    {
        displayName = "Rainbow Treasure",
        description = "A rare prismatic gem. Worth a fortune at any shop.",
        color = new Color(1f, 0.55f, 0.95f, 1f),
        sellValue = 200,
        shimmer = true
    };

    [Header("Items (every tier's named treasures, any order)")]
    [Tooltip("A drop picks one item of the rolled tier, weighted by each item's 'weight'.\n" +
             "Make more with Create > Treasure > Treasure Item.")]
    public List<TreasureItem> items = new List<TreasureItem>();

    [Serializable]
    public class GemCombo
    {
        public string displayName = "Combo";
        [Tooltip("Short rule shown while choosing a gem (loadout, Treasure tab), e.g. 'two matching gems'.")]
        public string description = "";
        public GemComboRule rule = GemComboRule.MatchingGems;
        [Tooltip("Matching Gems only: how many of the same gem it takes.")]
        [Min(2)] public int count = 2;
        [Tooltip("Exact Gems only: every gem that must be set, in any order (list a gem twice to need two).")]
        public List<TreasureItem> gems = new List<TreasureItem>();
        [Tooltip("The treasure's whole price (with its gems) is multiplied by this.")]
        [Min(1f)] public float multiplier = 1.5f;

        /// <summary>How many sockets a treasure needs for this combo to be possible at all.</summary>
        public int GemsNeeded => rule == GemComboRule.MatchingGems ? count : rule == GemComboRule.OneOfEachTier ? 3 : gems.Count;
    }

    [Header("Gems in sockets (set in the loadout's Treasure tab)")]
    [Tooltip("A gem set into a socket adds this many times its own price to the treasure (1.5 = a Ruby worth 60 adds 90).")]
    [Min(0f)] public float setGemValueMultiplier = 1.5f;
    [Tooltip("How big a set gem is drawn over its treasure's icon (part of the icon's width).")]
    [Range(0.1f, 0.8f)] public float setGemIconSize = 0.28f;
    [Tooltip("Gem combos. When several match, only the biggest multiplier counts.")]
    public List<GemCombo> combos = new List<GemCombo>
    {
        new GemCombo { displayName = "Pair", description = "two matching gems", rule = GemComboRule.MatchingGems, count = 2, multiplier = 1.5f },
        new GemCombo { displayName = "Three of a Kind", description = "three matching gems", rule = GemComboRule.MatchingGems, count = 3, multiplier = 2.5f },
        new GemCombo { displayName = "One of Each", description = "a Regular, a Gold and a Rainbow gem", rule = GemComboRule.OneOfEachTier, multiplier = 2f },
        new GemCombo { displayName = "Royal Set", description = "Ruby + Sapphire + Diamond", rule = GemComboRule.ExactGems, multiplier = 3f }
    };

    [Header("Drops: breakable boxes, barrels, pots and furniture")]
    [Tooltip("Each breakable can scale this with its own 'Treasure Chance Multiplier' (DropItemOnDead).")]
    public DropTable boxes = new DropTable { rainbowChance = 0.25f, goldChance = 1.5f, regularChance = 6f, rolls = 1 };

    [Header("Drops: enemies")]
    public DropTable enemies = new DropTable { rainbowChance = 0.4f, goldChance = 2f, regularChance = 8f, rolls = 1 };
    [Tooltip("Elites and Brutes.")]
    public DropTable elites = new DropTable { rainbowChance = 5f, goldChance = 35f, regularChance = 45f, rolls = 2 };
    public DropTable bosses = new DropTable { rainbowChance = 30f, goldChance = 70f, regularChance = 0f, rolls = 2 };

    [Header("Pickup")]
    [Tooltip("The floor pickup (Resources/Pickups/TreasurePickup). Leave empty to use that path.")]
    public TreasurePickup pickupPrefab;

    // =========================================================

    public Tier Get(TreasureTier tier)
    {
        switch (tier)
        {
            case TreasureTier.Gold: return gold;
            case TreasureTier.Rainbow: return rainbow;
            default: return regular;
        }
    }

    /// <summary>Price of a plain treasure of the tier (one with no item: the tier has no items).</summary>
    public int SellValue(TreasureTier tier) => Mathf.Max(0, Get(tier).sellValue);

    /// <summary>What the shop pays for one: the item's own price, or the tier's when there is no item.</summary>
    public int SellValue(TreasureTier tier, TreasureItem item) => item != null ? Mathf.Max(0, item.sellValue) : SellValue(tier);

    /// <summary>
    /// What the shop pays for one treasure with these gems set in it: its own price, plus each gem's price times
    /// <see cref="setGemValueMultiplier"/>, all times the best matching combo's multiplier.
    /// </summary>
    public int SellValue(TreasureTier tier, TreasureItem item, IReadOnlyList<TreasureItem> setGems)
    {
        float value = SellValue(tier, item);
        if (setGems == null || setGems.Count == 0) { return Mathf.RoundToInt(value); }

        foreach (TreasureItem g in setGems)
        {
            if (g != null) { value += Mathf.RoundToInt(Mathf.Max(0, g.sellValue) * setGemValueMultiplier); }
        }
        GemCombo combo = BestCombo(setGems);
        if (combo != null) { value *= combo.multiplier; }
        return Mathf.RoundToInt(value);
    }

    /// <summary>The matching combo with the biggest multiplier for these set gems (null = none).</summary>
    public GemCombo BestCombo(IReadOnlyList<TreasureItem> setGems)
    {
        GemCombo best = null;
        if (setGems == null || setGems.Count < 2) { return null; }
        foreach (GemCombo c in combos)
        {
            if (c != null && Matches(c, setGems) && (best == null || c.multiplier > best.multiplier)) { best = c; }
        }
        return best;
    }

    public static bool Matches(GemCombo combo, IReadOnlyList<TreasureItem> setGems)
    {
        if (combo == null || setGems == null) { return false; }
        switch (combo.rule)
        {
            case GemComboRule.MatchingGems:
                foreach (TreasureItem g in setGems)
                {
                    if (g == null) { continue; }
                    int same = 0;
                    foreach (TreasureItem o in setGems) { if (o == g) { same++; } }
                    if (same >= combo.count) { return true; }
                }
                return false;

            case GemComboRule.OneOfEachTier:
                foreach (TreasureTier t in AllTiers)
                {
                    bool found = false;
                    foreach (TreasureItem g in setGems) { if (g != null && g.tier == t) { found = true; break; } }
                    if (!found) { return false; }
                }
                return true;

            case GemComboRule.ExactGems:
                if (combo.gems == null || combo.gems.Count == 0 || combo.gems.Contains(null)) { return false; }
                var left = new List<TreasureItem>(setGems);
                foreach (TreasureItem need in combo.gems)
                {
                    if (!left.Remove(need)) { return false; }
                }
                return true;
        }
        return false;
    }

    /// <summary>One random item of the tier, weighted. Null if the tier has none (then a plain tier treasure drops).</summary>
    public TreasureItem PickItem(TreasureTier tier)
    {
        float total = 0f;
        foreach (TreasureItem item in items)
        {
            if (item != null && item.tier == tier && item.weight > 0f) { total += item.weight; }
        }
        if (total <= 0f) { return null; }

        float roll = UnityEngine.Random.Range(0f, total);
        TreasureItem last = null;
        foreach (TreasureItem item in items)
        {
            if (item == null || item.tier != tier || item.weight <= 0f) { continue; }
            last = item;
            roll -= item.weight;
            if (roll < 0f) { return item; }
        }
        return last;
    }

    /// <summary>
    /// One roll on a table: Rainbow, then Gold, then Regular (the chances add up). False = nothing this time.
    /// <paramref name="chanceMultiplier"/> scales every chance (e.g. a breakable that drops less often).
    /// </summary>
    public static bool Roll(DropTable table, float chanceMultiplier, out TreasureTier tier)
    {
        tier = TreasureTier.Regular;
        if (table == null || chanceMultiplier <= 0f) { return false; }

        float roll = UnityEngine.Random.Range(0f, 100f);
        float cumulative = table.rainbowChance * chanceMultiplier;
        if (roll < cumulative) { tier = TreasureTier.Rainbow; return true; }
        cumulative += table.goldChance * chanceMultiplier;
        if (roll < cumulative) { tier = TreasureTier.Gold; return true; }
        cumulative += table.regularChance * chanceMultiplier;
        if (roll < cumulative) { tier = TreasureTier.Regular; return true; }
        return false;
    }

    public static readonly TreasureTier[] AllTiers = { TreasureTier.Regular, TreasureTier.Gold, TreasureTier.Rainbow };

    private static TreasureSettings cached;
    private static bool warnedMissing;

    /// <summary>The settings in Resources (null if missing: treasure then never drops).</summary>
    public static TreasureSettings Load()
    {
        if (cached == null) { cached = Resources.Load<TreasureSettings>(ResourcePath); }
        if (cached == null && !warnedMissing)
        {
            warnedMissing = true;
            Debug.LogWarning("[Treasure] Missing Resources/" + ResourcePath + " (Tools > Treasure > Build Treasure Assets). No treasure will drop.");
        }
        return cached;
    }
}
