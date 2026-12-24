using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Creates the loadout screen's treasure view, Assets/Resources/Loadout/TreasureView.prefab, from your UI art.
/// It uses the same art as the loadout screen: grey and gold Loadout Frames, the Select Frame cursor, the Null
/// Equipment Frame for slots, Loadout Line dividers, and the UI Skin buttons and fonts.
///
/// Layout, inside the loadout panel's columns, under its tabs:
///  - top left: the list (treasure, or gems while combining)
///  - left: the name, kind and description
///  - bottom left: what it is worth
///  - right: the treasure drawn large with arrows, the gem bonuses, and Remove All / Confirm / Back
///
/// Runs once by itself. The menu item only makes the prefab when it is missing; it never overwrites your edits.
/// Delete the prefab to get the default back. Report: Library/PrisonDecor/treasure_view.txt
/// </summary>
public static class TreasureViewBuilder
{
    private const string AutoKey = "TreasureViewBuilder_v1";
    private const string PrefabPath = "Assets/Resources/Loadout/TreasureView.prefab";
    private const string Request = "Library/PrisonDecor/treasure_view_request.txt";
    private const string Report = "Library/PrisonDecor/treasure_view.txt";

    private static readonly Color Body = new Color(0.93f, 0.91f, 0.85f, 1f);
    private static readonly Color Label = new Color(0.55f, 0.75f, 0.78f, 1f);
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            File.Delete(Request);
            Build();
        };
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Build();
        };
    }

    [MenuItem("Tools/UI/Build Treasure View")]
    public static void Build()
    {
        string report = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null ? "kept " + PrefabPath : BuildPrefab();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, report + "\n");
        Debug.Log("[Treasure View] " + report);
    }

    private static string BuildPrefab()
    {
        UISkinBuilder.EnsureSkin();
        Color gold = MetaUI.Gold;
        Sprite frameGrey = LoadoutScreenBuilder.LoadFrame("LoadoutFrame (White).png");
        Sprite frameGold = LoadoutScreenBuilder.LoadFrame("LoadoutFrame.png");
        Sprite selectFrame = LoadoutScreenBuilder.LoadSprite("SelectFrame.png");
        Sprite slotFrame = LoadoutScreenBuilder.LoadSprite("NullEquipmentFrame.png");
        Sprite line = LoadoutScreenBuilder.LoadSprite("LoadoutLine.png");
        Sprite handle = LoadoutScreenBuilder.LoadSprite("HandleScrollView_Vertical.png");
        Color wellTint = new Color(0.62f, 0.62f, 0.68f, 1f);

        // The view sits over the loadout panel's columns (from x 40, y -116), 1760 x 800
        GameObject root = new GameObject("TreasureView", typeof(RectTransform));
        try
        {
            RectTransform rootRt = (RectTransform)root.transform;
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = new Vector2(40f, -116f);
            rootRt.sizeDelta = new Vector2(1760f, 800f);
            TreasureViewUI ui = root.AddComponent<TreasureViewUI>();
            ui.slotFrame = slotFrame;
            ui.socketSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            // ---------------- LEFT: the list ----------------
            ui.listTitle = Text("Header", rootRt, new Vector2(0f, 1f), Vector2.zero, new Vector2(640f, 44f), "TREASURE", 36f, gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

            RectTransform list = MetaUI.Box("List", rootRt, new Vector2(0f, 1f), new Vector2(0f, -56f), new Vector2(640f, 256f));
            LoadoutScreenBuilder.Frame(list, frameGrey, wellTint, true);
            ScrollRect scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = MetaUI.Rect("Viewport", list);
            MetaUI.Stretch(viewport);
            viewport.offsetMin = new Vector2(10f, 10f);
            viewport.offsetMax = new Vector2(-24f, -10f);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = MetaUI.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(72f, 96f);
            grid.spacing = new Vector2(8f, 12f);
            grid.padding = new RectOffset(10, 10, 14, 14);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 7;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = MetaUI.Box("Scrollbar", list, new Vector2(1f, 1f), new Vector2(-10f, -12f), new Vector2(8f, 256f - 24f));
            MetaUI.Image(bar, new Color(0f, 0f, 0f, 0.45f), true);
            Scrollbar sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            RectTransform area = MetaUI.Rect("Sliding Area", bar);
            MetaUI.Stretch(area);
            RectTransform h = MetaUI.Rect("Handle", area);
            MetaUI.Stretch(h);
            Image hImg = MetaUI.Image(h, Color.white, true);
            if (handle != null) { hImg.sprite = handle; } else { hImg.color = gold; }
            sb.handleRect = h;
            sb.targetGraphic = hImg;
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            ui.listScroll = scroll;
            ui.listContent = content;
            ui.emptyText = Text("Empty", list, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 60f), "No treasure yet", 28f, Label,
                TextAlignmentOptions.Center);

            // ---------------- LEFT: name, kind, words ----------------
            ui.nameText = Text("Name", rootRt, new Vector2(0f, 1f), new Vector2(0f, -330f), new Vector2(640f, 52f), "", 40f, gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            ui.nameText.enableAutoSizing = true;
            ui.nameText.fontSizeMin = 26f;
            ui.nameText.fontSizeMax = 40f;
            ui.typeText = Text("Type", rootRt, new Vector2(0f, 1f), new Vector2(0f, -384f), new Vector2(640f, 32f), "", 24f, Label,
                TextAlignmentOptions.MidlineLeft);
            ui.descriptionText = Text("Description", rootRt, new Vector2(0f, 1f), new Vector2(0f, -424f), new Vector2(640f, 116f), "", 28f, Body,
                TextAlignmentOptions.TopLeft);
            ui.descriptionText.overflowMode = TextOverflowModes.Ellipsis;
            LoadoutScreenBuilder.Divider(rootRt, line, 0f, -548f, 640f);

            // ---------------- LEFT: what it is worth ----------------
            RectTransform breakdown = MetaUI.Box("Breakdown", rootRt, new Vector2(0f, 1f), new Vector2(0f, -566f), new Vector2(640f, 172f));
            VerticalLayoutGroup vl = breakdown.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 2f;
            vl.childControlWidth = false; vl.childControlHeight = false;
            vl.childForceExpandWidth = false; vl.childForceExpandHeight = false;
            ui.breakdownParent = breakdown;
            ui.totalLabel = Text("Total Label", rootRt, new Vector2(0f, 1f), new Vector2(0f, -744f), new Vector2(240f, 52f), "VALUE", 30f, gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            ui.totalValue = Text("Total", rootRt, new Vector2(0f, 1f), new Vector2(240f, -744f), new Vector2(400f, 52f), "", 40f, gold,
                TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            ui.totalValue.textWrappingMode = TextWrappingModes.NoWrap;

            // ---------------- TOP RIGHT: coins ----------------
            ui.coinsText = Text("Coins", rootRt, new Vector2(0f, 1f), new Vector2(1300f, -56f), new Vector2(460f, 52f), "0 COINS", 30f, gold,
                TextAlignmentOptions.MidlineRight, FontStyles.Bold);

            // ---------------- RIGHT: the showcase ----------------
            RectTransform show = MetaUI.Box("Showcase", rootRt, new Vector2(0f, 1f), new Vector2(670f, -122f), new Vector2(1090f, 678f));
            LoadoutScreenBuilder.Frame(show, frameGold, Color.white, false);
            RectTransform art = MetaUI.Box("Art", show, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(600f, 380f));
            ui.showcaseImage = MetaUI.Image(art, Color.white);
            ui.showcaseImage.preserveAspect = true;
            ui.prevButton = Arrow("Prev", show, new Vector2(0f, 1f), new Vector2(24f, -170f), "<", gold);
            ui.nextButton = Arrow("Next", show, new Vector2(1f, 1f), new Vector2(-24f, -170f), ">", gold);
            ui.noteText = Text("Note", show, new Vector2(0.5f, 1f), new Vector2(0f, -408f), new Vector2(1000f, 28f), "", 22f, Label,
                TextAlignmentOptions.Center);
            ui.bannerText = Text("Banner", show, new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(1000f, 56f), "", 44f, gold,
                TextAlignmentOptions.Center, FontStyles.Bold);
            ui.bannerText.textWrappingMode = TextWrappingModes.NoWrap;
            ui.bannerText.alpha = 0f;
            ui.bonusTitle = Text("Bonus Title", show, new Vector2(0f, 1f), new Vector2(40f, -506f), new Vector2(620f, 36f), "GEM BONUSES", 28f, gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            ui.bonusList = Text("Bonuses", show, new Vector2(0f, 1f), new Vector2(40f, -546f), new Vector2(660f, 120f), "", 24f, Body,
                TextAlignmentOptions.TopLeft);
            ui.bonusList.overflowMode = TextOverflowModes.Ellipsis;
            ui.removeAllButton = SkinButton("Remove All", show, new Vector2(-36f, -506f), "REMOVE ALL");
            ui.confirmButton = SkinButton("Confirm", show, new Vector2(-36f, -566f), "CONFIRM");
            ui.backButton = SkinButton("Back", show, new Vector2(-36f, -626f), "BACK");

            // ---------------- TEMPLATES (copied at runtime; style them here) ----------------
            RectTransform templates = MetaUI.Rect("Templates", rootRt);
            templates.gameObject.SetActive(false);
            ui.slotTemplate = LoadoutScreenBuilder.MakeSlot("Slot Template", templates, 1.5f, selectFrame, gold);

            RectTransform row = MetaUI.Box("Row Template", templates, new Vector2(0f, 1f), Vector2.zero, new Vector2(640f, 32f));
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 640f;
            le.preferredHeight = 32f;
            Image rowIcon = MetaUI.Image(MetaUI.Box("Icon", row, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(30f, 30f)), Color.white);
            rowIcon.preserveAspect = true;
            Text("Label", row, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(430f, 32f), "Ruby", 26f, Body, TextAlignmentOptions.MidlineLeft)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Text("Value", row, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(170f, 32f), "+90", 26f, Body, TextAlignmentOptions.MidlineRight)
                .textWrappingMode = TextWrappingModes.NoWrap;
            ui.breakdownRowTemplate = row;

            GameFontSetup.ApplyTo(root, GameFontSettings.Font); // the game font (KnightsQuest), as on the loadout screen
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        return "created " + PrefabPath;
    }

    private static TextMeshProUGUI Text(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text,
        float fontSize, Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
    {
        TextMeshProUGUI t = MetaUI.Label(MetaUI.Box(name, parent, anchor, pos, size), text, fontSize, color, align, style);
        t.raycastTarget = false;
        return t;
    }

    // A big "<" / ">" you can click (keys: Q / E while combining)
    private static Button Arrow(string name, RectTransform parent, Vector2 anchor, Vector2 pos, string glyph, Color gold)
    {
        RectTransform rt = MetaUI.Box(name, parent, anchor, pos, new Vector2(80f, 90f));
        Image hit = MetaUI.Image(rt, new Color(1f, 1f, 1f, 0f), true);
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = hit;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        Text("Label", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 90f), glyph, 72f, gold, TextAlignmentOptions.Center, FontStyles.Bold);
        return b;
    }

    private static Button SkinButton(string name, RectTransform parent, Vector2 pos, string label)
    {
        RectTransform rt = MetaUI.Box(name, parent, new Vector2(1f, 1f), pos, new Vector2(320f, 52f));
        Button b = MetaUI.Button(rt, label, 26f, out _);
        b.navigation = new Navigation { mode = Navigation.Mode.None }; // the mouse clicks it; keys do the same thing
        return b;
    }
}
