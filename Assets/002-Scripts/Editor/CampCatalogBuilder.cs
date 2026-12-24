using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Creates the editable Camp:
///  - Assets/Resources/Meta/CampCatalog.asset: what is for sale (the Camp Unlock assets, top to bottom)
///  - Assets/Resources/Meta/Camp Unlocks/*.asset: one per original unlock
///  - Assets/Resources/Meta/CampMenu.prefab: the Camp screen (edit it like any UI prefab)
/// Runs once automatically; the menu item only adds what is missing and never overwrites your edits
/// (delete the prefab to get the default one back).
/// Report: Library/PrisonDecor/camp_catalog.txt
/// </summary>
public static class CampCatalogBuilder
{
    private const string AutoKey = "CampCatalogBuilder_v2";
    private const string CatalogPath = "Assets/Resources/Meta/CampCatalog.asset";
    private const string UnlockFolder = "Assets/Resources/Meta/Camp Unlocks";
    private const string PrefabPath = "Assets/Resources/Meta/CampMenu.prefab";

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Build();
        };
    }

    [MenuItem("Tools/Meta/Build Camp Catalog")]
    public static void Build()
    {
        var log = new StringBuilder();
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Meta")) { AssetDatabase.CreateFolder("Assets/Resources", "Meta"); }
        if (!AssetDatabase.IsValidFolder(UnlockFolder)) { AssetDatabase.CreateFolder("Assets/Resources/Meta", "Camp Unlocks"); }

        CampCatalog catalog = AssetDatabase.LoadAssetAtPath<CampCatalog>(CatalogPath);
        bool newCatalog = catalog == null;
        if (newCatalog)
        {
            catalog = ScriptableObject.CreateInstance<CampCatalog>();
            catalog.unlocks.Clear();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            log.AppendLine("created " + CatalogPath);
        }

        int created = 0, kept = 0;
        foreach (CampUnlock def in MetaUnlocks.BuildDefaults())
        {
            string path = $"{UnlockFolder}/{Safe(def.displayName)}.asset";
            CampUnlock asset = AssetDatabase.LoadAssetAtPath<CampUnlock>(path);
            if (asset == null)
            {
                asset = Object.Instantiate(def);
                asset.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(asset, path);
                created++;
                log.AppendLine("created " + path);
            }
            else { kept++; }
            Object.DestroyImmediate(def);

            // A new catalog lists every original unlock; an existing one is left exactly as you set it
            if (newCatalog && !catalog.unlocks.Contains(asset)) { catalog.unlocks.Add(asset); }
        }
        EditorUtility.SetDirty(catalog);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) { BuildPrefab(); log.AppendLine("created " + PrefabPath); }
        else { log.AppendLine("kept " + PrefabPath); }

        AssetDatabase.SaveAssets();
        log.AppendLine($"{created} unlock asset(s) created, {kept} kept; catalog lists {catalog.unlocks.Count}.");

        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/camp_catalog.txt", log.ToString());
        Debug.Log("[Camp] " + log.ToString().Trim().Replace("\n", " | "));
    }

    // ---------- The Camp screen prefab (same look as the old code-built Camp) ----------

    private static void BuildPrefab()
    {
        UISkinBuilder.EnsureSkin(); // your UI sprites / fonts
        Color gold = MetaUI.Gold, text = MetaUI.Text, dim = MetaUI.Dim;
        Canvas canvas = MetaUI.NewCanvas("CampMenu", 100);
        GameObject root = canvas.gameObject;
        try
        {
            CampMenuUI ui = root.AddComponent<CampMenuUI>();

            RectTransform bg = MetaUI.Rect("Background", root.transform);
            MetaUI.Stretch(bg);
            MetaUI.Image(bg, new Color(1f, 1f, 1f, 0f)); // give it a sprite and raise its alpha for a background picture

            RectTransform shade = MetaUI.Rect("Shade", root.transform);
            MetaUI.Stretch(shade);
            MetaUI.Image(shade, new Color(0f, 0f, 0f, 0.8f), true); // dims the main menu and blocks clicks to it

            const float w = 1180f, h = 990f;
            RectTransform panel = MetaUI.Box("Panel", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
            MetaUI.PanelImage(panel);

            MetaUI.Label(MetaUI.Box("Title", panel, new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(600f, 60f)),
                "CAMP", 46f, gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            MetaUI.Label(MetaUI.Box("Subtitle", panel, new Vector2(0f, 1f), new Vector2(40f, -82f), new Vector2(708f, 30f)),
                "Spend the Emeralds enemies drop on permanent unlocks.", 20f, dim);

            RectTransform currencyIcon = MetaUI.Box("Currency Icon", panel, new Vector2(1f, 1f), new Vector2(-408f, -30f), new Vector2(48f, 48f));
            MetaUI.Image(currencyIcon, Color.white).preserveAspect = true;
            currencyIcon.gameObject.SetActive(false); // switch on and give it a sprite for an Emerald icon
            ui.currencyText = MetaUI.Label(MetaUI.Box("Currency", panel, new Vector2(1f, 1f), new Vector2(-40f, -24f), new Vector2(360f, 60f)),
                "Emeralds  0", 34f, gold, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            ui.statsText = MetaUI.Label(MetaUI.Box("Stats", panel, new Vector2(1f, 1f), new Vector2(-40f, -82f), new Vector2(560f, 30f)),
                "Runs 0   Wins 0   Best -", 18f, dim, TextAlignmentOptions.MidlineRight);

            // Scrolling list
            RectTransform viewport = MetaUI.Rect("List", panel);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(40f, 90f);
            viewport.offsetMax = new Vector2(-40f, -125f);
            viewport.gameObject.AddComponent<RectMask2D>();
            MetaUI.Image(viewport, new Color(0f, 0f, 0f, 0f), true); // lets the mouse wheel scroll over gaps

            RectTransform content = MetaUI.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            ui.scroll = scroll;
            ui.listContent = content;

            // Section heading template
            RectTransform section = MetaUI.Rect("Section Template", content);
            section.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
            ui.sectionTemplate = MetaUI.Label(section, "SECTION", 18f, gold, TextAlignmentOptions.BottomLeft, FontStyles.Bold);

            // Unlock row template
            RectTransform row = MetaUI.Rect("Row Template", content);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
            MetaUI.Image(row, new Color(1f, 1f, 1f, 0.04f));
            CampRowView view = row.gameObject.AddComponent<CampRowView>();

            RectTransform icon = MetaUI.Box("Icon", row, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(46f, 46f));
            view.icon = MetaUI.Image(icon, Color.white);
            view.icon.preserveAspect = true;

            RectTransform title = MetaUI.Rect("Name", row);
            title.anchorMin = new Vector2(0f, 1f); title.anchorMax = new Vector2(1f, 1f); title.pivot = new Vector2(0f, 1f);
            title.offsetMin = new Vector2(68f, -32f); title.offsetMax = new Vector2(-360f, -2f);
            view.title = MetaUI.Label(title, "Unlock name", 24f, text, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

            RectTransform desc = MetaUI.Rect("Description", row);
            desc.anchorMin = new Vector2(0f, 0f); desc.anchorMax = new Vector2(1f, 0f); desc.pivot = new Vector2(0f, 0f);
            desc.offsetMin = new Vector2(68f, 2f); desc.offsetMax = new Vector2(-360f, 26f);
            view.description = MetaUI.Label(desc, "What it does.", 17f, dim);

            view.level = MetaUI.Label(MetaUI.Box("Level", row, new Vector2(1f, 0.5f), new Vector2(-230f, 0f), new Vector2(120f, 40f)),
                "Lv 0 / 3", 20f, dim, TextAlignmentOptions.MidlineRight);

            RectTransform buy = MetaUI.Box("Buy", row, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(200f, 44f));
            view.buyButton = MetaUI.Button(buy, "Buy  100", 20f, out TextMeshProUGUI buyLabel);
            view.buyLabel = buyLabel;
            ui.rowTemplate = view;

            ui.messageText = MetaUI.Label(MetaUI.Box("Message", panel, new Vector2(0f, 0f), new Vector2(40f, 30f), new Vector2(w - 340f, 40f)),
                "", 22f, MetaUI.Bad);
            RectTransform back = MetaUI.Box("Back", panel, new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(220f, 52f));
            ui.backButton = MetaUI.Button(back, "Back", 24f, out _);

            section.gameObject.SetActive(false);
            row.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) { s = s.Replace(c, '_'); }
        return s.Replace("'", "");
    }
}
