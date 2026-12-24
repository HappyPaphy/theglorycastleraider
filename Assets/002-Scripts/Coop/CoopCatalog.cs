using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every enemy and spell of the game, so that the PCs can name them by a number: Assets/Resources/Coop/CoopCatalog.
/// Fills itself (Tools > Co-op > Refresh Lists, before every build, and when you make a new enemy).
/// Kept apart from the settings because it brings all enemies into memory: only a co-op run loads it.
/// </summary>
public class CoopCatalog : ScriptableObject
{
    public List<GameObject> enemies = new List<GameObject>();
    public List<GameObject> spells = new List<GameObject>();

    private static CoopCatalog loaded;

    public static CoopCatalog Load()
    {
        if (loaded == null) { loaded = Resources.Load<CoopCatalog>("Coop/CoopCatalog"); }
        if (loaded == null) { loaded = CreateInstance<CoopCatalog>(); }
        return loaded;
    }

    /// <summary>The run is over: Unity may take the enemies out of memory again.</summary>
    public static void Forget() => loaded = null;
}
