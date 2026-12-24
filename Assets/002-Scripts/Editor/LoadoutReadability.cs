using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the loadout screen easier to read. It changes only these things in Resources/Loadout/LoadoutScreen.prefab
/// (the rest of your styling stays):
///  - Column widths: Loadout 860 -> 640 (its rows only use about 600), Inventory 530 -> 620, Details 310 -> 440.
///  - Five tabs at full size; inventory slots at the loadout slots' size (72 x 96, 7 across).
///  - Details: bigger text (28), one off-white body colour, the numbers right under the name, the description under them.
///  - A "Message" line under the grid for what just happened (so the INVENTORY heading never changes).
/// Run: Tools/UI/Loadout Screen - Readability Pass (or create Library/PrisonDecor/loadout_readability_request.txt).
/// A fresh prefab from Tools/UI/Build Loadout Screen gets the same pass. Report: Library/PrisonDecor/loadout_readability.txt
/// </summary>
public static class LoadoutReadability
{
    private const string PrefabPath = "Assets/Resources/Loadout/LoadoutScreen.prefab";
    private const string Request = "Library/PrisonDecor/loadout_readability_request.txt";
    private const string Report = "Library/PrisonDecor/loadout_readability.txt";

    // Panel: 1840 wide, columns from x 40 to 1800 with 30 between them
    private const float ColTop = -116f, ColH = 800f;
    private const float LoadoutW = 640f, InventoryX = 710f, InventoryW = 620f, DetailsX = 1360f, DetailsW = 440f;
    private const float GridTop = -122f, GridH = 630f, MessageTop = -760f, MessageH = 40f;
    private const float TextW = 392f; // the details' text column (24 px from each side)

    public static readonly Color Body = new Color(0.93f, 0.91f, 0.85f, 1f); // off-white for words and values

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            File.Delete(Request);
            Run();
        };
    }

    [MenuItem("Tools/UI/Loadout Screen - Readability Pass")]
    public static void Run()
    {
        var log = new StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null) { log.AppendLine("missing " + PrefabPath); }
        else
        {
            try
            {
                Apply(root, log);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                log.AppendLine("saved " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, log.ToString());
        Debug.Log("[Loadout] readability pass:\n" + log);
    }

    /// <summary>Applies the layout to a loadout screen (prefab contents or a freshly built one).</summary>
    public static void Apply(GameObject root, StringBuilder log)
    {
        LoadoutScreenUI ui = root.GetComponent<LoadoutScreenUI>();
        Transform panel = root.transform.Find("Panel");
        if (ui == null || panel == null) { log.AppendLine("not a loadout screen (no LoadoutScreenUI / Panel)"); return; }

        // ---- Column 1: loadout (narrower; the rows' slots end at about x 594) ----
        Transform left = panel.Find("Loadout");
        Place(left, new Vector2(40f, ColTop), new Vector2(LoadoutW, ColH), log);
        Width(left?.Find("Header"), LoadoutW, log);
        Width(left?.Find("Rows"), LoadoutW, log);
        Transform rowT = ui.rowTemplate != null ? ui.rowTemplate.transform : null;
        Width(rowT, LoadoutW, log);
        Width(rowT?.Find("Slots"), LoadoutW - 200f, log);

        // ---- Column 2: inventory (wider: full-size tabs, bigger slots, a message line under the grid) ----
        Transform mid = panel.Find("Inventory");
        Place(mid, new Vector2(InventoryX, ColTop), new Vector2(InventoryW, ColH), log);
        Width(mid?.Find("Header"), InventoryW, log);
        Transform tabs = mid?.Find("Tabs");
        Width(tabs, InventoryW, log);
        HorizontalLayoutGroup tl = tabs != null ? tabs.GetComponent<HorizontalLayoutGroup>() : null;
        float gap = tl != null ? tl.spacing : 8f;
        float tabW = Mathf.Floor((InventoryW - gap * 4f) / 5f); // five tabs fill the bar
        if (ui.tabTemplate != null)
        {
            RectTransform tab = (RectTransform)ui.tabTemplate.transform;
            tab.sizeDelta = new Vector2(tabW, tab.sizeDelta.y);
            TMP_Text label = ui.tabTemplate.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.rectTransform.offsetMin = new Vector2(5f, label.rectTransform.offsetMin.y);
                label.rectTransform.offsetMax = new Vector2(-5f, label.rectTransform.offsetMax.y);
                label.fontSize = 22f;
            }
            log.AppendLine($"tabs {tabW} wide, label 22");
        }

        Transform grid = mid?.Find("Grid");
        Place(grid, new Vector2(0f, GridTop), new Vector2(InventoryW, GridH), log);
        Transform bar = grid?.Find("Scrollbar");
        if (bar != null) { ((RectTransform)bar).sizeDelta = new Vector2(((RectTransform)bar).sizeDelta.x, GridH - 24f); }
        if (ui.gridContent != null)
        {
            GridLayoutGroup g = ui.gridContent.GetComponent<GridLayoutGroup>();
            if (g != null)
            {
                g.cellSize = new Vector2(72f, 96f); // as big as the loadout slots
                g.spacing = new Vector2(8f, 12f);
                g.padding = new RectOffset(10, 10, 14, 14);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 7;
                log.AppendLine("grid: 72 x 96 slots, 7 across");
            }
        }
        if (ui.gridSlotTemplate != null) { ((RectTransform)ui.gridSlotTemplate.transform).sizeDelta = new Vector2(72f, 96f); }
        if (ui.emptyText != null) { Width(ui.emptyText.transform, InventoryW - 60f, log); }

        // Message line (what just happened), under the grid
        if (mid != null)
        {
            Transform msg = mid.Find("Message");
            TextMeshProUGUI m;
            if (msg == null)
            {
                RectTransform rt = new GameObject("Message", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(mid, false);
                m = rt.gameObject.AddComponent<TextMeshProUGUI>();
                log.AppendLine("added Inventory/Message");
            }
            else { m = msg.GetComponent<TextMeshProUGUI>(); }
            if (m != null)
            {
                RectTransform rt = m.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(0f, MessageTop);
                rt.sizeDelta = new Vector2(InventoryW, MessageH);
                TMP_Text like = ui.inventoryTitle != null ? ui.inventoryTitle : ui.emptyText;
                if (like != null) { m.font = like.font; m.fontSharedMaterial = like.fontSharedMaterial; }
                m.fontSize = 30f;
                m.fontStyle = FontStyles.Bold;
                m.alignment = TextAlignmentOptions.Center;
                m.textWrappingMode = TextWrappingModes.NoWrap;
                m.overflowMode = TextOverflowModes.Ellipsis;
                m.raycastTarget = false;
                m.color = Body;
                m.text = "";
                ui.messageText = m;
            }
        }

        // ---- Column 3: details (wider, bigger text, numbers under the name) ----
        Transform right = panel.Find("Details");
        Place(right, new Vector2(DetailsX, ColTop), new Vector2(DetailsW, ColH), log);
        if (ui.detailIcon != null) { Top(ui.detailIcon.transform, -26f, new Vector2(240f, 170f)); }
        if (ui.detailName != null)
        {
            Top(ui.detailName.transform, -204f, new Vector2(TextW, 52f));
            ui.detailName.enableAutoSizing = true; // long names shrink instead of running into the type line
            ui.detailName.fontSizeMax = 36f;
            ui.detailName.fontSizeMin = 24f;
            ui.detailName.fontSize = 36f;
        }
        if (ui.detailCategory != null)
        {
            Top(ui.detailCategory.transform, -258f, new Vector2(TextW, 32f));
            ui.detailCategory.fontSize = 24f;
        }
        Transform line = right != null ? right.Find("Line") : null;
        if (line != null)
        {
            RectTransform lr = (RectTransform)line;
            lr.anchoredPosition = new Vector2((DetailsW - TextW) * 0.5f, -278f);
            lr.sizeDelta = new Vector2(TextW, lr.sizeDelta.y);
        }
        if (ui.detailStats != null)
        {
            Top(ui.detailStats.transform, -318f, new Vector2(TextW, 40f)); // grows to fit its lines at runtime
            ui.detailStats.fontSize = 28f;
            ui.detailStats.color = Body;
            ui.detailStats.alignment = TextAlignmentOptions.TopLeft;
            ui.detailStats.lineSpacing = 4f;
        }
        if (ui.detailDescription != null)
        {
            Top(ui.detailDescription.transform, -330f, new Vector2(TextW, 446f)); // bottom edge 24 px above the frame's
            ui.detailDescription.fontSize = 28f;
            ui.detailDescription.color = Body;
            ui.detailDescription.alignment = TextAlignmentOptions.TopLeft;
            ui.detailDescription.overflowMode = TextOverflowModes.Ellipsis;
        }
        ui.stackDetails = true;
        ui.tabLabelColor = Body; // the open tab's name stays yellow
        log.AppendLine("details: text 28, off-white, numbers under the name");
        EditorUtility.SetDirty(ui);
    }

    private static void Place(Transform t, Vector2 pos, Vector2 size, StringBuilder log)
    {
        if (t == null) { log.AppendLine("missing a column"); return; }
        RectTransform rt = (RectTransform)t;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        log.AppendLine($"{t.name}: x {pos.x}, {size.x} x {size.y}");
    }

    private static void Width(Transform t, float w, StringBuilder log)
    {
        if (t == null) { return; }
        RectTransform rt = (RectTransform)t;
        rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
    }

    // Hang a details element from the top middle of its column
    private static void Top(Transform t, float y, Vector2 size)
    {
        RectTransform rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = size;
    }
}
