using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds what the treasure (Regular / Gold / Rainbow, sold at the shop) needs. Never overwrites anything that exists:
///  1. PLACEHOLDER gem icons: Assets/013-Datas/Treasure/Placeholder/PLACEHOLDER_Treasure_*.png (drawn in code; there
///     was no treasure art in 001-Sprite yet). Swap them by putting your own sprites into the TreasureSettings tiers.
///  2. The floor pickup: Resources/Pickups/TreasurePickup.prefab (one prefab for every tier).
///  3. The tuning: Resources/Treasure/TreasureSettings.asset (names, colours, sell prices, drop chances).
///  4. The named items (Silver Ring ... Diamond): Assets/013-Datas/Treasure/Items/Treasure_*.asset, each with a
///     PLACEHOLDER icon (Placeholder/PLACEHOLDER_Item_*.png, drawn by TreasureItemArt). Items made by this run are
///     added to the settings' item list; an item that already exists is left alone (and not re-added if you took it
///     out of the list).
/// Runs once by itself after it is first compiled; again from Tools > Treasure > Build Treasure Assets, or by creating
/// Library/PrisonDecor/treasure_build_request.txt. Report: Library/PrisonDecor/treasure_build.txt.
/// (Not to be confused with TreasureSetupBuilder, which builds the locked treasure rooms and their chests.)
/// </summary>
public static class TreasureLootSetup
{
    private const string AutoKey = "TreasureLootSetup_v3"; // v2: the named items, v3: gems and sockets
    private const string Request = "Library/PrisonDecor/treasure_build_request.txt";
    private const string Report = "Library/PrisonDecor/treasure_build.txt";

    private const string IconFolder = "Assets/013-Datas/Treasure/Placeholder";
    private const string PrefabPath = "Assets/Resources/Pickups/TreasurePickup.prefab";
    private const string CoinPrefabPath = "Assets/Resources/Pickups/CoinPickup.prefab";
    private const string SettingsPath = "Assets/Resources/Treasure/TreasureSettings.asset";
    private const int ItemLayer = 14; // same layer as the coin pickups

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += Poll;
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Build();
        };
    }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
        File.Delete(Request);
        Build();
    }

    [MenuItem("Tools/Treasure/Build Treasure Assets")]
    public static void Build()
    {
        var log = new StringBuilder();

        Sprite regular = IconOrMake("Regular", log);
        Sprite gold = IconOrMake("Gold", log);
        Sprite rainbow = IconOrMake("Rainbow", log);

        TreasurePickup pickup = PrefabOrMake(regular, log);
        SettingsOrMake(regular, gold, rainbow, pickup, log);
        ItemsOrMake(log);

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, log.ToString());
        Debug.Log("[Treasure] " + log.ToString().Replace("\n", " | "));
    }

    // =========================================================
    // ICONS (placeholder pixel art, 32x32)
    // =========================================================

    private static Sprite IconOrMake(string tier, StringBuilder log)
    {
        string path = $"{IconFolder}/PLACEHOLDER_Treasure_{tier}.png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) { log.AppendLine("kept " + path); return existing; }

        ShopPixelArt.Canvas c;
        switch (tier)
        {
            case "Gold": c = Gem(1f, Facets(ShopPixelArt.Hex("#f0c040")), true); break;
            case "Rainbow":
                c = Gem(1f, new[]
                {
                    ShopPixelArt.Hex("#ff6a6a"), ShopPixelArt.Hex("#fff07a"), ShopPixelArt.Hex("#7dff8f"),
                    ShopPixelArt.Hex("#5ad1ff"), ShopPixelArt.Hex("#6f6dff"), ShopPixelArt.Hex("#d65aff"),
                    ShopPixelArt.Hex("#ffffff")
                }, true);
                break;
            default: c = Gem(0.8f, Facets(ShopPixelArt.Hex("#8fb3d9")), false); break;
        }

        Sprite sprite = ShopPixelArt.SaveSprite(c, path);
        log.AppendLine("made placeholder " + path);
        return sprite;
    }

    // Six facet shades and a girdle highlight from one base colour
    internal static Color[] Facets(Color b)
    {
        return new[]
        {
            Color.Lerp(b, Color.white, 0.25f), Color.Lerp(b, Color.white, 0.5f), b,
            Color.Lerp(b, Color.black, 0.1f), Color.Lerp(b, Color.black, 0.28f), Color.Lerp(b, Color.black, 0.45f),
            Color.Lerp(b, Color.white, 0.7f)
        };
    }

    /// <summary>A cut gem: crown (3 facets) over a pointed pavilion (3 facets). facets[6] = girdle line.</summary>
    internal static ShopPixelArt.Canvas Gem(float scale, Color[] facets, bool sparkle)
    {
        var c = new ShopPixelArt.Canvas(32, 32);
        const float cx = 16f, girdle = 17.5f;
        float crownH = 7f * scale, topHalf = 6f * scale, girdleHalf = 12.5f * scale, pavilionH = 14f * scale;

        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            float px = x + 0.5f, py = y + 0.5f, dx = px - cx;
            if (py >= girdle && py <= girdle + crownH)
            {
                float hw = topHalf + (girdleHalf - topHalf) * (1f - (py - girdle) / crownH);
                if (Mathf.Abs(dx) > hw) { continue; }
                float t = dx / hw;
                int f = t < -0.45f ? 0 : t > 0.45f ? 2 : 1;
                c.Set(x, y, py - girdle < 1f ? facets[6] : facets[f]);
            }
            else if (py < girdle && py >= girdle - pavilionH)
            {
                float hw = girdleHalf * (py - (girdle - pavilionH)) / pavilionH;
                if (Mathf.Abs(dx) > hw) { continue; }
                float t = hw > 0.01f ? dx / hw : 0f;
                int f = t < -0.33f ? 3 : t > 0.33f ? 5 : 4;
                c.Set(x, y, facets[f]);
            }
        }

        // Glint on the table
        int gy = Mathf.RoundToInt(girdle + crownH * 0.6f);
        c.Set(13, gy, Color.white);
        c.Set(14, gy, Color.white);
        c.Set(13, gy - 1, Color.white);

        c.Outline(ShopPixelArt.Hex("#1a1210"));

        if (sparkle)
        {
            Color s = ShopPixelArt.Hex("#fffbe0");
            c.Set(27, 28, s); c.Set(27, 29, s); c.Set(27, 27, s); c.Set(26, 28, s); c.Set(28, 28, s);
            c.Set(27, 30, Color.white); c.Set(25, 28, Color.white); c.Set(29, 28, Color.white); c.Set(27, 26, Color.white);
            c.Set(4, 9, s); c.Set(4, 10, s); c.Set(3, 9, s); c.Set(5, 9, s); c.Set(4, 8, s);
        }
        return c;
    }

    // =========================================================
    // PICKUP PREFAB
    // =========================================================

    private static TreasurePickup PrefabOrMake(Sprite sprite, StringBuilder log)
    {
        TreasurePickup existing = AssetDatabase.LoadAssetAtPath<TreasurePickup>(PrefabPath);
        if (existing != null) { log.AppendLine("kept " + PrefabPath); return existing; }

        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        GameObject root = new GameObject("TreasurePickup");
        try
        {
            root.layer = ItemLayer;

            GameObject visual = new GameObject("Visual");
            visual.layer = ItemLayer;
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * 0.42f; // 32 px icon at 32 px/unit = 1 m: a ~0.4 m gem

            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            // Same material as the coins, so it is lit / rendered the same way
            GameObject coin = AssetDatabase.LoadAssetAtPath<GameObject>(CoinPrefabPath);
            SpriteRenderer coinSr = coin != null ? coin.GetComponentInChildren<SpriteRenderer>(true) : null;
            if (coinSr != null && coinSr.sharedMaterial != null) { sr.sharedMaterial = coinSr.sharedMaterial; }

            TreasurePickup pickup = root.AddComponent<TreasurePickup>();
            var so = new SerializedObject(pickup);
            so.FindProperty("visual").objectReferenceValue = sr;
            CoinPickup coinPickup = coin != null ? coin.GetComponent<CoinPickup>() : null;
            if (coinPickup != null)
            {
                Object sound = new SerializedObject(coinPickup).FindProperty("collectSound").objectReferenceValue;
                so.FindProperty("collectSound").objectReferenceValue = sound;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            log.AppendLine("made " + PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        return AssetDatabase.LoadAssetAtPath<TreasurePickup>(PrefabPath);
    }

    // =========================================================
    // SETTINGS
    // =========================================================

    // =========================================================
    // NAMED ITEMS
    // =========================================================

    private const string ItemFolder = "Assets/013-Datas/Treasure/Items";

    private struct ItemSpec
    {
        public string id, name, description;
        public TreasureTier tier;
        public int value;
        public float weight;
        public bool gem;
        /// <summary>Socket centres in icon pixels (32x32, y up), from TreasureItemArt.</summary>
        public Vector2[] sockets;
        /// <summary>The description the first version of this item was made with (replaced only if still unchanged).</summary>
        public string oldDescription;

        public ItemSpec(string id, string name, TreasureTier tier, int value, float weight, string description,
                        bool gem = false, Vector2[] sockets = null, string oldDescription = null)
        {
            this.id = id; this.name = name; this.tier = tier; this.value = value; this.weight = weight; this.description = description;
            this.gem = gem; this.sockets = sockets; this.oldDescription = oldDescription;
        }
    }

    // Prices average out near the tier prices the drop balance was set for (about 20 / 60 / 220);
    // the priciest item of each tier is a little rarer. Gems: Amethyst, Pearl, Sapphire, Ruby, Diamond.
    // Sockets: Silver Ring 1, Golden Goblet 2, King's Crown 3.
    private static readonly ItemSpec[] ItemSpecs =
    {
        new ItemSpec("SilverRing", "Silver Ring", TreasureTier.Regular, 15, 1.2f, "A silver band with an empty setting. A gem would suit it.",
                     sockets: TreasureItemArt.RingSockets, oldDescription: "A plain silver band. Someone's keepsake, now yours."),
        new ItemSpec("BoneDice", "Bone Dice", TreasureTier.Regular, 18, 1.2f, "Carved by a bored guard. Still rolls true."),
        new ItemSpec("Amethyst", "Amethyst", TreasureTier.Regular, 20, 1f, "A purple stone, popular with fortune tellers.", gem: true),
        new ItemSpec("Pearl", "Pearl", TreasureTier.Regular, 22, 0.9f, "A small pearl, smooth and cool to the touch.", gem: true),
        new ItemSpec("SilverCandlestick", "Silver Candlestick", TreasureTier.Regular, 28, 0.7f, "Heavy silver, a little bent. Shopkeepers melt these down."),
        new ItemSpec("GoldIngot", "Gold Ingot", TreasureTier.Gold, 50, 1.2f, "A stamped bar from the royal treasury."),
        new ItemSpec("Sapphire", "Sapphire", TreasureTier.Gold, 55, 1f, "A clear blue sapphire, cold as a winter sky.", gem: true),
        new ItemSpec("Ruby", "Ruby", TreasureTier.Gold, 60, 1f, "A deep red ruby the size of a thumbnail.", gem: true),
        new ItemSpec("GoldenGoblet", "Golden Goblet", TreasureTier.Gold, 75, 0.8f, "The king's wine cup, with two empty settings for gems.",
                     sockets: TreasureItemArt.GobletSockets, oldDescription: "The king's wine cup. It still smells of wine."),
        new ItemSpec("PhoenixFeather", "Phoenix Feather", TreasureTier.Rainbow, 160, 1.2f, "Warm to the touch, shimmering with every colour."),
        new ItemSpec("KingsCrown", "King's Crown", TreasureTier.Rainbow, 220, 1f, "Someone pried its three gems out. Put them back and it's worth a fortune.",
                     sockets: TreasureItemArt.CrownSockets, oldDescription: "Set with gems. The king won't miss it... probably."),
        new ItemSpec("Diamond", "Diamond", TreasureTier.Rainbow, 300, 0.8f, "A flawless diamond that throws rainbows across the walls.", gem: true),
    };

    private static void ItemsOrMake(StringBuilder log)
    {
        TreasureSettings settings = AssetDatabase.LoadAssetAtPath<TreasureSettings>(SettingsPath);
        Directory.CreateDirectory(ItemFolder);
        int made = 0;

        foreach (ItemSpec spec in ItemSpecs)
        {
            string path = $"{ItemFolder}/Treasure_{spec.id}.asset";
            string iconPath = $"{IconFolder}/PLACEHOLDER_Item_{spec.id}.png";
            TreasureItem existing = AssetDatabase.LoadAssetAtPath<TreasureItem>(path);
            if (existing != null)
            {
                log.AppendLine("kept " + path + Upgrade(existing, spec, iconPath));
                continue;
            }

            Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (icon == null)
            {
                icon = ShopPixelArt.SaveSprite(TreasureItemArt.Draw(spec.id), iconPath);
                log.AppendLine("made placeholder " + iconPath);
            }

            TreasureItem item = ScriptableObject.CreateInstance<TreasureItem>();
            item.displayName = spec.name;
            item.description = spec.description;
            item.tier = spec.tier;
            item.icon = icon;
            item.sellValue = spec.value;
            item.weight = spec.weight;
            item.gem = spec.gem;
            item.sockets = SocketSpots(spec.sockets);
            AssetDatabase.CreateAsset(item, path);
            log.AppendLine("made " + path);
            made++;

            if (settings != null && !settings.items.Contains(item)) { settings.items.Add(item); }
        }

        if (settings != null && made > 0)
        {
            EditorUtility.SetDirty(settings);
            log.AppendLine($"added {made} item(s) to {SettingsPath} (now {settings.items.Count})");
        }

        // The Royal Set combo names its gems (Ruby + Sapphire + Diamond): fill them in if still empty
        if (settings != null)
        {
            foreach (TreasureSettings.GemCombo c in settings.combos)
            {
                if (c == null || c.rule != GemComboRule.ExactGems || c.gems.Count > 0 || c.displayName != "Royal Set") { continue; }
                foreach (string id in new[] { "Ruby", "Sapphire", "Diamond" })
                {
                    TreasureItem g = AssetDatabase.LoadAssetAtPath<TreasureItem>($"{ItemFolder}/Treasure_{id}.asset");
                    if (g != null) { c.gems.Add(g); }
                }
                EditorUtility.SetDirty(settings);
                log.AppendLine($"Royal Set combo gems: {string.Join(" + ", c.gems.ConvertAll(g => g.DisplayName))}");
            }
            EditorUtility.SetDirty(settings); // also saves the default combos into an asset made before they existed
        }
    }

    // Brings an item made by an earlier version of this builder up to date, but only fills in what is still unset
    // (gem flag, sockets, the first description). The PLACEHOLDER icon is redrawn in place when sockets are added,
    // so the empty sockets show (same file and GUID; the user's own sprites are never touched).
    private static string Upgrade(TreasureItem item, ItemSpec spec, string placeholderPath)
    {
        var changed = new List<string>();
        if (spec.gem && !item.gem) { item.gem = true; changed.Add("gem"); }
        if (spec.sockets != null && spec.sockets.Length > 0 && item.SocketCount == 0)
        {
            item.sockets = SocketSpots(spec.sockets);
            changed.Add(spec.sockets.Length + " socket(s)");
            if (item.icon != null && AssetDatabase.GetAssetPath(item.icon) == placeholderPath)
            {
                item.icon = ShopPixelArt.SaveSprite(TreasureItemArt.Draw(spec.id), placeholderPath);
                changed.Add("redrew placeholder icon");
            }
        }
        if (spec.oldDescription != null && item.description == spec.oldDescription)
        {
            item.description = spec.description;
            changed.Add("description");
        }
        if (changed.Count == 0) { return string.Empty; }
        EditorUtility.SetDirty(item);
        return " (updated: " + string.Join(", ", changed) + ")";
    }

    private static List<Vector2> SocketSpots(Vector2[] pixels)
    {
        var spots = new List<Vector2>();
        if (pixels != null) { foreach (Vector2 p in pixels) { spots.Add(p / 32f); } }
        return spots;
    }

    private static void SettingsOrMake(Sprite regular, Sprite gold, Sprite rainbow, TreasurePickup pickup, StringBuilder log)
    {
        if (AssetDatabase.LoadAssetAtPath<TreasureSettings>(SettingsPath) != null) { log.AppendLine("kept " + SettingsPath); return; }

        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
        TreasureSettings s = ScriptableObject.CreateInstance<TreasureSettings>();
        s.regular.icon = regular;
        s.gold.icon = gold;
        s.rainbow.icon = rainbow;
        s.pickupPrefab = pickup;
        AssetDatabase.CreateAsset(s, SettingsPath);
        log.AppendLine("made " + SettingsPath);
    }
}
