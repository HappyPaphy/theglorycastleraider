using UnityEngine;

/// <summary>
/// One thing the Camp (main menu) sells for Emeralds. One asset per unlock; the Camp Catalog
/// (Resources/Meta/CampCatalog) lists which ones are for sale and in what order.
/// Create a new one with Create > Meta > Camp Unlock, then add it to the catalog.
/// </summary>
[CreateAssetMenu(fileName = "Camp Unlock", menuName = "Meta/Camp Unlock")]
public class CampUnlock : ScriptableObject
{
    public enum Section { NewPerks, Abilities, Boosts }

    /// <summary>What buying it does in a run. Several unlocks can share an effect (their values add up).</summary>
    public enum Effect
    {
        None,          // just for show / not hooked up yet
        PerkPack,      // the Perks below only appear in perk orbs once bought
        WallRun,       // the Wall Run ability (marked walls lead to secret alcoves)
        MaxHP,         // + Value Per Level max HP at the start of each run
        StartItem,     // start each run with Item (Value Per Level copies per level, at least 1)
        StartCoins,    // + Value Per Level coins at the start of each run
        ShopDiscount,  // shop prices - Value Per Level (0.1 = 10%) per level
        ExtraPerkSlot, // Value Per Level more perk slots unlocked at the start of each run
        ReviveTotem,   // Value Per Level Revive Totems at the start of each run
        EmeraldBonus,  // + Value Per Level (0.1 = 10%) Emeralds per level
    }

    [Tooltip("Save key of this unlock (the player's bought level is stored under it). Keep it the same once players have saves; two unlocks must never share one.")]
    public string id;
    [Tooltip("Name shown in the Camp.")]
    public string displayName;
    [Tooltip("Shown under the name.")]
    [TextArea(2, 4)] public string description;
    [Tooltip("Picture shown at the left of the row (optional).")]
    public Sprite icon;
    [Tooltip("Which heading it appears under.")]
    public Section section = Section.Boosts;

    [Tooltip("Emerald price of each level. The number of entries is the max level (1 entry = buy once).")]
    public int[] costs = { 100 };

    [Header("Effect")]
    public Effect effect = Effect.None;
    [Tooltip("Per bought level. MaxHP: HP; StartCoins: coins; ShopDiscount / EmeraldBonus: 0.1 = 10%; StartItem / ExtraPerkSlot / ReviveTotem: how many.")]
    public float valuePerLevel = 1f;
    [Tooltip("StartItem: the item given at the start of each run (e.g. a potion prefab).")]
    public Item item;
    [Tooltip("PerkPack: perks that stay out of the perk orbs until this is bought.")]
    public PerkType[] perks;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public int MaxLevel => costs != null ? costs.Length : 0;
}
