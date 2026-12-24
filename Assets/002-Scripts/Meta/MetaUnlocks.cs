using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the Camp sells: the Camp Unlock assets listed in the Camp Catalog (Resources/Meta/CampCatalog), so they
/// are edited in the Inspector. Gameplay asks for the total of an effect (e.g. all MaxHP unlocks together).
/// BuildDefaults() is the original set; it is used when there is no catalog and to create the first one.
/// </summary>
public static class MetaUnlocks
{
    /// <summary>Everything for sale, in Camp order (nulls skipped).</summary>
    public static IReadOnlyList<CampUnlock> All
    {
        get
        {
            CampCatalog catalog = CampCatalog.Load();
            var list = new List<CampUnlock>();
            if (catalog != null && catalog.unlocks != null)
            {
                foreach (CampUnlock u in catalog.unlocks) { if (u != null && u.MaxLevel > 0) { list.Add(u); } }
            }
            return list;
        }
    }

    // ---------- Queries used by gameplay ----------

    /// <summary>Sum of (bought level x Value Per Level) over every unlock with this effect.</summary>
    public static float Total(CampUnlock.Effect effect)
    {
        float total = 0f;
        foreach (CampUnlock u in All)
        {
            if (u.effect == effect) { total += MetaProgress.GetLevel(u.id) * u.valuePerLevel; }
        }
        return total;
    }

    /// <summary>Whole-number total (counts of items, slots, totems).</summary>
    public static int Count(CampUnlock.Effect effect) => Mathf.RoundToInt(Total(effect));

    /// <summary>True once any Wall Run unlock has been bought.</summary>
    public static bool HasWallRun
    {
        get
        {
            foreach (CampUnlock u in All) { if (u.effect == CampUnlock.Effect.WallRun && MetaProgress.GetLevel(u.id) > 0) { return true; } }
            return false;
        }
    }

    /// <summary>False for perks in a perk pack that hasn't been bought yet.</summary>
    public static bool IsPerkUnlocked(PerkType perk)
    {
        foreach (CampUnlock u in All)
        {
            if (u.effect != CampUnlock.Effect.PerkPack || u.perks == null) { continue; }
            foreach (PerkType p in u.perks)
            {
                if (p == perk) { return MetaProgress.GetLevel(u.id) > 0; }
            }
        }
        return true; // not in any pack = always available
    }

    public static float ShopPriceMultiplier => Mathf.Max(0f, 1f - Total(CampUnlock.Effect.ShopDiscount));
    public static float EmeraldMultiplier => 1f + Total(CampUnlock.Effect.EmeraldBonus);

    /// <summary>The cheapest unlock not yet maxed (for the "next unlock" bar), or null.</summary>
    public static CampUnlock NextGoal()
    {
        CampUnlock best = null;
        int bestCost = int.MaxValue;
        foreach (CampUnlock u in All)
        {
            int c = MetaProgress.NextCost(u);
            if (c >= 0 && c < bestCost) { best = u; bestCost = c; }
        }
        return best;
    }

    // ---------- The original Camp (ids match existing saves) ----------

    public static List<CampUnlock> BuildDefaults()
    {
        MetaProgressionSettings s = MetaProgressionSettings.Load();
        return new List<CampUnlock>
        {
            Make("pack_brawler", "Brawler's Manual", CampUnlock.Section.NewPerks, new[] { 150 }, CampUnlock.Effect.PerkPack, 0f,
                "Adds Warden's Boot, Battering Ram and Greased Slide to the perk orbs.",
                new[] { PerkType.WardensBoot, PerkType.BatteringRam, PerkType.GreasedSlide }),
            Make("pack_duelist", "Duelist's Codex", CampUnlock.Section.NewPerks, new[] { 200 }, CampUnlock.Effect.PerkPack, 0f,
                "Adds Riposte Echo, Headsman's Toll and Glass Jaw to the perk orbs.",
                new[] { PerkType.RiposteEcho, PerkType.HeadsmansToll, PerkType.GlassJaw }),
            Make("pack_pyre", "Pyre Rites", CampUnlock.Section.NewPerks, new[] { 250 }, CampUnlock.Effect.PerkPack, 0f,
                "Adds Ember Guard, Splinter Storm and Last Stand to the perk orbs.",
                new[] { PerkType.EmberGuard, PerkType.SplinterStorm, PerkType.LastStand }),

            Make("wall_run", "Wall Run", CampUnlock.Section.Abilities, new[] { 300 }, CampUnlock.Effect.WallRun, 1f,
                "Jump onto a marked wall while moving forward to run along it; Jump again to leap off."),

            Make("vitality", "Vitality", CampUnlock.Section.Boosts, new[] { 60, 120, 200 }, CampUnlock.Effect.MaxHP, s.hpPerVitalityLevel,
                "+10 max HP per level at the start of each run."),
            Make("satchel", "Packed Satchel", CampUnlock.Section.Boosts, new[] { 50, 120 }, CampUnlock.Effect.StartItem, 1f,
                "Start each run with a small health potion per level.", null, s.startingPotion),
            Make("purse", "Coin Purse", CampUnlock.Section.Boosts, new[] { 40, 80, 140 }, CampUnlock.Effect.StartCoins, s.coinsPerPurseLevel,
                "Start each run with +50 coins per level."),
            Make("haggler", "Haggler", CampUnlock.Section.Boosts, new[] { 100, 200 }, CampUnlock.Effect.ShopDiscount, 0.1f,
                "Shop prices -10% per level."),
            Make("perk_slot", "Extra Perk Slot", CampUnlock.Section.Boosts, new[] { 250 }, CampUnlock.Effect.ExtraPerkSlot, 1f,
                "Start each run with one more perk card slot unlocked."),
            Make("totem", "Spare Totem", CampUnlock.Section.Boosts, new[] { 400 }, CampUnlock.Effect.ReviveTotem, 1f,
                "Start each run with a Revive Totem."),
            Make("glory_hunter", "Emerald Hunter", CampUnlock.Section.Boosts, new[] { 120, 240 }, CampUnlock.Effect.EmeraldBonus, 0.1f,
                "+10% Emeralds per level."),
        };
    }

    private static CampUnlock Make(string id, string displayName, CampUnlock.Section section, int[] costs, CampUnlock.Effect effect,
        float valuePerLevel, string description, PerkType[] perks = null, Item item = null)
    {
        CampUnlock u = ScriptableObject.CreateInstance<CampUnlock>();
        u.name = displayName;
        u.id = id;
        u.displayName = displayName;
        u.section = section;
        u.costs = costs;
        u.effect = effect;
        u.valuePerLevel = valuePerLevel;
        u.description = description;
        u.perks = perks;
        u.item = item;
        return u;
    }
}
