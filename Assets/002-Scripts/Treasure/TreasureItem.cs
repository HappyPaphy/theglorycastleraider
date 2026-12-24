using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One named treasure (Silver Ring, Golden Goblet, Diamond...). A drop first rolls the tier (TreasureSettings drop
/// tables), then picks one of that tier's items from TreasureSettings.items, weighted by <see cref="weight"/>.
/// Every item drops on every floor. Make more with Create > Treasure > Treasure Item and add them to the settings list.
///
/// Gems and sockets: a <see cref="gem"/> (Pearl, Ruby, Diamond...) can be set into a treasure that has
/// <see cref="sockets"/> (Ring, Goblet, Crown) in the loadout screen's Treasure tab. A set gem adds to the treasure's price, and some
/// gem combinations multiply it (TreasureSettings.combos). Set gems can't be taken back out.
///
/// The icons the generated items start with are PLACEHOLDERS (Assets/013-Datas/Treasure/Placeholder/PLACEHOLDER_Item_*).
/// </summary>
[CreateAssetMenu(fileName = "Treasure_", menuName = "Treasure/Treasure Item")]
public class TreasureItem : ScriptableObject
{
    public string displayName = "Treasure";
    [TextArea] public string description = "";
    [Tooltip("Which tier it belongs to: sets its drop chance, colour and floor shimmer.")]
    public TreasureTier tier = TreasureTier.Regular;
    [Tooltip("Shown on the floor and in the pickup popup.")]
    public Sprite icon;
    [Tooltip("Coins the shop pays for one.")]
    [Min(0)] public int sellValue = 20;
    [Tooltip("How often it is picked among the items of its tier (2 = twice as often as 1, 0 = never).")]
    [Min(0f)] public float weight = 1f;

    [Header("Gems and sockets")]
    [Tooltip("A loose gem: can be set into a treasure's socket (loadout screen, Treasure tab) and is drawn in that socket.")]
    public bool gem;
    [Tooltip("This treasure's gem sockets: one entry per socket, where it sits on the icon " +
             "(0-1 from the left, 0-1 from the bottom). Set gems are drawn there. Empty = no sockets.")]
    public List<Vector2> sockets = new List<Vector2>();

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    /// <summary>How many gems it can hold (gems themselves hold none).</summary>
    public int SocketCount => gem || sockets == null ? 0 : sockets.Count;
}
