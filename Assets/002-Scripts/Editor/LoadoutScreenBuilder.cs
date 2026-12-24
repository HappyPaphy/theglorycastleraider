using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Creates the loadout + inventory screen prefab Assets/Resources/Loadout/LoadoutScreen.prefab from your UI art
/// (UI Skin panel / buttons / fonts, Loadout Frame (grey + gold) as framed panels, Select Frame for the cursor,
/// Null Weapon / Equipment Frames for empty slots, Loadout Line dividers, the scroll handle).
///
/// Layout (1920x1080): three columns, LOADOUT | INVENTORY | DETAILS, title bar on top, control hints at the bottom.
///
/// Runs once automatically; the menu item only creates it when it is missing, it never overwrites your edits
/// (delete the prefab to get the default back). Report: Library/PrisonDecor/loadout_screen.txt
/// </summary>
public static class LoadoutScreenBuilder
{
    private const string AutoKey = "LoadoutScreenBuilder_v2";
    private const string Folder = "Assets/Resources/Loadout";
    private const string PrefabPath = Folder + "/LoadoutScreen.prefab";
    private const string Art = "Assets/001-Sprite/001A-MyAsset/UI/";

    // Loadout Frame art: 9-slice border (pixels) so it stretches to any panel size without thickening the frame
    private const int FrameBorder = 8;
    private const float FrameScale = 0.5f; // < 1 draws the border bigger (2x, like the rest of the pixel art)

    // Your icon sprites are cut to the card (48 x 64 for weapons, a bit shorter for items / spells / rings):
    // a slot is the size of the card, so the cursor hugs it and slots can sit close together.
    private const float CardW = 48f, CardH = 64f;
    private const float LoadoutScale = 1.5f; // loadout slots: card 72 x 96
    private const float GridScale = 1.25f;   // inventory slots: card 60 x 80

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

    [MenuItem("Tools/UI/Build Loadout Screen")]
    public static void Build()
    {
        string report;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) { report = "kept " + PrefabPath; }
        else
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
            if (!AssetDatabase.IsValidFolder(Folder)) { AssetDatabase.CreateFolder("Assets/Resources", "Loadout"); }
            report = BuildPrefab();
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/loadout_screen.txt", report + "\n");
        Debug.Log("[Loadout] " + report);
    }

    internal static Sprite LoadSprite(string file)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Art + file))
        {
            if (o is Sprite s) { return s; }
        }
        return null;
    }

    // Gives a single-sprite frame a 9-slice border (only if it has none yet), so panels can use it Sliced
    internal static Sprite LoadFrame(string file)
    {
        string path = Art + file;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && ti.spriteImportMode == SpriteImportMode.Single && ti.spriteBorder == Vector4.zero)
        {
            ti.spriteBorder = new Vector4(FrameBorder, FrameBorder, FrameBorder, FrameBorder);
            ti.SaveAndReimport();
        }
        return LoadSprite(file);
    }

    private static string BuildPrefab()
    {
        UISkinBuilder.EnsureSkin(); // your panel / button sprites and fonts
        Color gold = MetaUI.Gold, text = MetaUI.Text, dim = MetaUI.Dim, good = MetaUI.Good;

        Sprite frameGrey = LoadFrame("LoadoutFrame (White).png");
        Sprite frameGold = LoadFrame("LoadoutFrame.png");
        Sprite selectFrame = LoadSprite("SelectFrame.png");
        Sprite emptyWeapon = LoadSprite("NullWeaponFrame.png");
        Sprite emptyEquip = LoadSprite("NullEquipmentFrame.png");
        Sprite line = LoadSprite("LoadoutLine.png");
        Sprite handle = LoadSprite("HandleScrollView_Vertical.png");
        string missing = "";
        foreach (var (s, n) in new (Sprite, string)[] { (frameGrey, "LoadoutFrame (White)"), (frameGold, "LoadoutFrame"),
                     (selectFrame, "SelectFrame"), (emptyWeapon, "NullWeaponFrame"), (emptyEquip, "NullEquipmentFrame"), (line, "LoadoutLine") })
        {
            if (s == null) { missing += " " + n; }
        }

        Color wellTint = new Color(0.62f, 0.62f, 0.68f, 1f); // the grey frame, a little darker

        Canvas canvas = MetaUI.NewCanvas("LoadoutScreen", 105);
        GameObject root = canvas.gameObject;
        try
        {
            LoadoutScreenUI ui = root.AddComponent<LoadoutScreenUI>();
            ui.emptyWeaponSprite = emptyWeapon;
            ui.emptyItemSprite = emptyEquip;
            ui.emptySpellSprite = emptyEquip;
            ui.emptyRingSprite = emptyEquip;
            ui.hintBrowsing = "ENTER  Choose      X  Unequip      Q / E  Tabs      ESC  Close";
            ui.hintPicking = "ENTER  Equip      ESC  Back";

            RectTransform shade = MetaUI.Rect("Shade", root.transform);
            MetaUI.Stretch(shade);
            MetaUI.Image(shade, new Color(0f, 0f, 0f, 0.82f), true); // dims the game, blocks clicks behind

            RectTransform panel = MetaUI.Box("Panel", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1840f, 1010f));
            MetaUI.PanelImage(panel);

            // ---------------- TITLE BAR ----------------
            MetaUI.Label(MetaUI.Box("Title", panel, new Vector2(0f, 1f), new Vector2(44f, -20f), new Vector2(900f, 70f)),
                "EQUIPMENT", 56f, gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            Divider(panel, line, 40f, -96f, 1760f);

            // ---------------- COLUMN 1: LOADOUT ----------------
            const float colTop = -116f, colH = 800f;
            RectTransform left = MetaUI.Box("Loadout", panel, new Vector2(0f, 1f), new Vector2(40f, colTop), new Vector2(860f, colH));
            Header(left, "LOADOUT", gold);

            RectTransform rows = MetaUI.Box("Rows", left, new Vector2(0f, 1f), new Vector2(0f, -56f), new Vector2(860f, colH - 56f));
            VerticalLayoutGroup vl = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 14f;
            vl.childControlWidth = false; vl.childControlHeight = false;
            vl.childForceExpandWidth = false; vl.childForceExpandHeight = false;
            ui.rowsParent = rows;

            // ---------------- COLUMN 2: INVENTORY ----------------
            RectTransform mid = MetaUI.Box("Inventory", panel, new Vector2(0f, 1f), new Vector2(930f, colTop), new Vector2(530f, colH));
            ui.inventoryTitle = Header(mid, "INVENTORY", gold);

            RectTransform tabs = MetaUI.Box("Tabs", mid, new Vector2(0f, 1f), new Vector2(0f, -56f), new Vector2(530f, 52f));
            HorizontalLayoutGroup tl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            tl.spacing = 8f;
            tl.childControlWidth = false; tl.childControlHeight = false;
            tl.childForceExpandWidth = false; tl.childForceExpandHeight = false;
            tl.childAlignment = TextAnchor.MiddleLeft;
            ui.tabsParent = tabs;

            // Grid well (scrolls)
            RectTransform scrollRt = MetaUI.Box("Grid", mid, new Vector2(0f, 1f), new Vector2(0f, -122f), new Vector2(530f, colH - 122f));
            Frame(scrollRt, frameGrey, wellTint, true); // also catches the mouse wheel
            ScrollRect scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            RectTransform viewport = MetaUI.Rect("Viewport", scrollRt);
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
            grid.cellSize = new Vector2(CardW * GridScale, CardH * GridScale); // the card part of your icon art
            grid.spacing = new Vector2(10f, 12f);
            grid.padding = new RectOffset(14, 14, 16, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = MetaUI.Box("Scrollbar", scrollRt, new Vector2(1f, 1f), new Vector2(-10f, -12f), new Vector2(8f, colH - 122f - 24f));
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
            ui.gridScroll = scroll;
            ui.gridContent = content;

            ui.emptyText = MetaUI.Label(MetaUI.Box("Empty", scrollRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 60f)),
                "Nothing here yet", 28f, dim, TextAlignmentOptions.Center);

            // ---------------- COLUMN 3: DETAILS ----------------
            RectTransform right = MetaUI.Box("Details", panel, new Vector2(0f, 1f), new Vector2(1490f, colTop), new Vector2(310f, colH));
            Frame(right, frameGold, Color.white, false);

            RectTransform iconRt = MetaUI.Box("Icon", right, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(208f, 154f));
            Image icon = MetaUI.Image(iconRt, Color.white);
            icon.preserveAspect = true;
            icon.enabled = false;
            ui.detailIcon = icon;

            ui.detailName = MetaUI.Label(MetaUI.Box("Name", right, new Vector2(0.5f, 1f), new Vector2(0f, -192f), new Vector2(270f, 80f)),
                "", 32f, gold, TextAlignmentOptions.Center, FontStyles.Bold);
            ui.detailCategory = MetaUI.Label(MetaUI.Box("Category", right, new Vector2(0.5f, 1f), new Vector2(0f, -272f), new Vector2(270f, 30f)),
                "", 22f, dim, TextAlignmentOptions.Center);
            Divider(right, line, 20f, -310f, 270f);
            ui.detailDescription = MetaUI.Label(MetaUI.Box("Description", right, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(270f, 230f)),
                "", 24f, text, TextAlignmentOptions.TopLeft);
            ui.detailDescription.overflowMode = TextOverflowModes.Ellipsis;
            ui.detailStats = MetaUI.Label(MetaUI.Box("Stats", right, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(270f, 220f)),
                "", 24f, good, TextAlignmentOptions.BottomLeft);
            ui.detailStats.lineSpacing = 6f;

            // ---------------- HINT BAR ----------------
            Divider(panel, line, 40f, -932f, 1760f);
            ui.hintText = MetaUI.Label(MetaUI.Box("Hint", panel, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1760f, 50f)),
                ui.hintBrowsing, 26f, dim, TextAlignmentOptions.Center);

            // ---------------- TEMPLATES (copied at runtime; style them here) ----------------
            RectTransform templates = MetaUI.Rect("Templates", root.transform);
            templates.gameObject.SetActive(false);

            // Row: a framed band, the label on the left, the slots on the right
            RectTransform row = MetaUI.Box("Row Template", templates, new Vector2(0f, 1f), Vector2.zero, new Vector2(860f, 126f));
            Frame(row, frameGrey, wellTint, false);
            MetaUI.Label(MetaUI.Box("Label", row, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(150f, 90f)),
                "RIGHT HAND", 26f, gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            RectTransform slots = MetaUI.Box("Slots", row, new Vector2(0f, 0.5f), new Vector2(186f, 0f), new Vector2(660f, 104f));
            HorizontalLayoutGroup sl = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
            sl.spacing = 12f;
            sl.childControlWidth = false; sl.childControlHeight = false;
            sl.childForceExpandWidth = false; sl.childForceExpandHeight = false;
            sl.childAlignment = TextAnchor.MiddleLeft;
            ui.rowTemplate = row;

            ui.loadoutSlotTemplate = MakeSlot("Loadout Slot Template", templates, LoadoutScale, selectFrame, gold);
            ui.gridSlotTemplate = MakeSlot("Grid Slot Template", templates, GridScale, selectFrame, gold);

            RectTransform tabRt = MetaUI.Box("Tab Template", templates, new Vector2(0f, 1f), Vector2.zero, new Vector2(126f, 52f));
            ui.tabTemplate = MetaUI.Button(tabRt, "TAB", 22f, out _);
            LoadoutReadability.Apply(root, new System.Text.StringBuilder()); // wider details, bigger text, a message line
            GameFontSetup.ApplyTo(root, GameFontSettings.Font); // the game font (KnightsQuest), not the skin's

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        return "created " + PrefabPath + (missing.Length > 0 ? " (art not found:" + missing + ")" : "");
    }

    // Column heading with your Loadout Line under it. Returns the text.
    internal static TextMeshProUGUI Header(RectTransform col, string title, Color gold)
    {
        float w = col.sizeDelta.x;
        TextMeshProUGUI t = MetaUI.Label(MetaUI.Box("Header", col, new Vector2(0f, 1f), Vector2.zero, new Vector2(w, 44f)),
            title, 36f, gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        return t;
    }

    internal static void Divider(RectTransform parent, Sprite line, float x, float y, float width)
    {
        // The line art is a thin stroke in the middle of a 160x90 sprite: keep enough height for it to show
        RectTransform d = MetaUI.Box("Line", parent, new Vector2(0f, 1f), new Vector2(x, y + 22f), new Vector2(width, 48f));
        Image img = MetaUI.Image(d, line != null ? Color.white : MetaUI.Gold);
        if (line != null) { img.sprite = line; }
        else { d.sizeDelta = new Vector2(width, 3f); }
    }

    // A framed panel from your Loadout Frame art (9-sliced), or a dark box without it
    internal static Image Frame(RectTransform rt, Sprite frame, Color tint, bool raycast)
    {
        Image img = MetaUI.Image(rt, frame != null ? tint : new Color(0f, 0f, 0f, 0.35f), raycast);
        if (frame != null)
        {
            img.sprite = frame;
            img.type = frame.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = FrameScale;
        }
        return img;
    }

    // A slot: the item's framed icon (or the empty art), your Select Frame while selected,
    // a small gold "E" badge when equipped, a count for consumables.
    internal static LoadoutSlotView MakeSlot(string name, Transform parent, float scale, Sprite selectFrame, Color gold)
    {
        Vector2 size = new Vector2(CardW * scale, CardH * scale);
        RectTransform rt = MetaUI.Box(name, parent, new Vector2(0f, 1f), Vector2.zero, size);
        LayoutElement le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;
        MetaUI.Image(rt, new Color(1f, 1f, 1f, 0f), true); // invisible: the clickable area is the card

        // The card art fills the slot (your sprites are cropped to the card; shorter cards keep their shape)
        RectTransform iconRt = MetaUI.Rect("Icon", rt);
        MetaUI.Stretch(iconRt);
        Image icon = MetaUI.Image(iconRt, Color.white, false);
        icon.preserveAspect = true;

        // Cursor: your yellow Select Frame around the slot
        RectTransform hl = MetaUI.Rect("Highlight", rt);
        MetaUI.Stretch(hl);
        hl.offsetMin = new Vector2(-6f, -6f);
        hl.offsetMax = new Vector2(6f, 6f);
        Image hlImg = MetaUI.Image(hl, selectFrame != null ? Color.white : new Color(gold.r, gold.g, gold.b, 0.35f));
        if (selectFrame != null) { hlImg.sprite = selectFrame; }

        // Equipped: a small badge in the corner
        RectTransform eq = MetaUI.Box("Equipped", rt, new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(24f, 24f));
        MetaUI.Image(eq, new Color(0.08f, 0.06f, 0.07f, 0.95f));
        MetaUI.Label(eq, "E", 22f, gold, TextAlignmentOptions.Center, FontStyles.Bold);
        eq.gameObject.SetActive(false);

        TextMeshProUGUI count = MetaUI.Label(MetaUI.Box("Count", rt, new Vector2(1f, 0f), new Vector2(6f, -4f), new Vector2(60f, 30f)),
            "0", 24f, Color.white, TextAlignmentOptions.BottomRight, FontStyles.Bold);
        count.gameObject.SetActive(false);

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = icon;
        ColorBlock c = b.colors;
        c.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        c.highlightedColor = Color.white;
        c.selectedColor = Color.white;
        c.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        c.fadeDuration = 0.05f;
        b.colors = c;

        LoadoutSlotView v = rt.gameObject.AddComponent<LoadoutSlotView>();
        v.button = b;
        v.icon = icon;
        v.countText = count;
        v.equippedMarker = eq.gameObject;
        v.highlight = hl.gameObject;
        hl.gameObject.SetActive(false);
        return v;
    }
}
