using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the Camp (main menu shop) sells, top to bottom: drag Camp Unlock assets in to reorder / add / remove.
/// Lives at Resources/Meta/CampCatalog. The Camp's look is the prefab Resources/Meta/CampMenu.
/// </summary>
[CreateAssetMenu(fileName = "CampCatalog", menuName = "Meta/Camp Catalog")]
public class CampCatalog : ScriptableObject
{
    public const string ResourcePath = "Meta/CampCatalog";

    [Header("For sale (top to bottom)")]
    public List<CampUnlock> unlocks = new List<CampUnlock>();

    private static CampCatalog cached;

    /// <summary>The catalog in Resources, or one with the built-in unlocks if it doesn't exist yet.</summary>
    public static CampCatalog Load()
    {
        if (cached != null) { return cached; }
        cached = Resources.Load<CampCatalog>(ResourcePath);
        if (cached == null)
        {
            cached = CreateInstance<CampCatalog>();
            cached.unlocks = MetaUnlocks.BuildDefaults();
        }
        return cached;
    }
}
