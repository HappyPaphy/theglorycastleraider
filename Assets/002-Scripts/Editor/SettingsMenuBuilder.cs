using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Creates the Settings screen prefab Assets/Resources/Settings/SettingsMenu.prefab (edit it like any UI prefab).
/// Runs once automatically; the menu item only creates it when it is missing (delete it to get the default back).
/// Report: Library/PrisonDecor/settings_menu.txt
/// </summary>
public static class SettingsMenuBuilder
{
    private const string AutoKey = "SettingsMenuBuilder_v2"; // v2: built with the UI Skin (your sprites / fonts)
    private const string Folder = "Assets/Resources/Settings";
    private const string PrefabPath = Folder + "/SettingsMenu.prefab";
    private const string MixerGuid = "88a5a1addff0c854681849b35a5df558"; // the main mixer the old settings used

    private static Color RowColor => MetaUI.Row;
    private static Color SliderBack => MetaUI.SliderBack;
    private static Color HandleColor => MetaUI.Text;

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

    [MenuItem("Tools/Settings/Build Settings Menu")]
    public static void Build()
    {
        string report;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) { report = "kept " + PrefabPath; }
        else
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
            if (!AssetDatabase.IsValidFolder(Folder)) { AssetDatabase.CreateFolder("Assets/Resources", "Settings"); }
            BuildPrefab();
            report = "created " + PrefabPath;
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/settings_menu.txt", report + "\n");
        Debug.Log("[Settings] " + report);
    }

    private static void BuildPrefab()
    {
        UISkinBuilder.EnsureSkin(); // your UI sprites / fonts
        Color gold = MetaUI.Gold, text = MetaUI.Text, dim = MetaUI.Dim;
        Canvas canvas = MetaUI.NewCanvas("SettingsMenu", 110);
        GameObject root = canvas.gameObject;
        try
        {
            SettingsMenuUI ui = root.AddComponent<SettingsMenuUI>();
            ui.mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(MixerGuid));
            ui.tabSelectedColor = new Color(1f, 1f, 0.7f, 1f);   // multiplies the button sprite
            ui.tabColor = new Color(0.65f, 0.65f, 0.65f, 1f);

            RectTransform shade = MetaUI.Rect("Shade", root.transform);
            MetaUI.Stretch(shade);
            MetaUI.Image(shade, new Color(0f, 0f, 0f, 0.8f), true); // dims what's behind and blocks clicks to it

            const float w = 1180f, h = 900f;
            RectTransform panel = MetaUI.Box("Panel", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
            MetaUI.PanelImage(panel);
            RectTransform accent = MetaUI.Box("Accent", panel, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(w, 5f));
            MetaUI.Image(accent, gold);

            MetaUI.Label(MetaUI.Box("Title", panel, new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(600f, 60f)),
                "SETTINGS", 44f, gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            MetaUI.Label(MetaUI.Box("Tab Hint", panel, new Vector2(1f, 1f), new Vector2(-40f, -22f), new Vector2(500f, 60f)),
                "LB / RB  or  Q / E : switch tab", 18f, dim, TextAlignmentOptions.MidlineRight);

            // Tabs
            RectTransform tabs = MetaUI.Rect("Tabs", panel);
            tabs.anchorMin = new Vector2(0f, 1f); tabs.anchorMax = new Vector2(1f, 1f); tabs.pivot = new Vector2(0.5f, 1f);
            tabs.offsetMin = new Vector2(40f, -150f); tabs.offsetMax = new Vector2(-40f, -96f);
            HorizontalLayoutGroup hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            RectTransform tab = MetaUI.Rect("Tab Template", tabs);
            ui.tabTemplate = MetaUI.Button(tab, "Tab", 24f, out _);
            ui.tabBar = tabs;

            // Scrolling list
            RectTransform viewport = MetaUI.Rect("List", panel);
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(40f, 90f); viewport.offsetMax = new Vector2(-40f, -170f);
            viewport.gameObject.AddComponent<RectMask2D>();
            MetaUI.Image(viewport, new Color(0f, 0f, 0f, 0f), true);

            RectTransform content = MetaUI.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 6f; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;
            ui.scroll = scroll;
            ui.listContent = content;

            // --- Templates ---
            RectTransform section = Row(content, "Section Template", 36f, false);
            ui.sectionTemplate = MetaUI.Label(section, "SECTION", 20f, gold, TextAlignmentOptions.BottomLeft, FontStyles.Bold);

            // Slider row: label | slider | value
            RectTransform sliderRow = Row(content, "Slider Row Template", 56f, true);
            SettingsRowView sv = sliderRow.gameObject.AddComponent<SettingsRowView>();
            sv.label = RowLabel(sliderRow, "Option", text);
            RectTransform sliderRt = MetaUI.Rect("Slider", sliderRow);
            sliderRt.anchorMin = new Vector2(0f, 0.5f); sliderRt.anchorMax = new Vector2(1f, 0.5f); sliderRt.pivot = new Vector2(0.5f, 0.5f);
            sliderRt.offsetMin = new Vector2(460f, -14f); sliderRt.offsetMax = new Vector2(-150f, 14f);
            sv.slider = MakeSlider(sliderRt, MetaUI.SliderFill);
            sv.valueText = MetaUI.Label(MetaUI.Box("Value", sliderRow, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(120f, 40f)),
                "100%", 22f, text, TextAlignmentOptions.MidlineRight, FontStyles.Bold);

            // Choice row: label | <  value  >   (the row itself is the selectable; Left / Right change it)
            RectTransform choiceRow = Row(content, "Choice Row Template", 56f, false);
            Image choiceBg = MetaUI.Image(choiceRow, Color.white, true);
            Button choiceButton = choiceRow.gameObject.AddComponent<Button>();
            choiceButton.targetGraphic = choiceBg;
            ColorBlock cb = choiceButton.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0.04f);
            cb.highlightedColor = new Color(1f, 1f, 1f, 0.12f);
            cb.selectedColor = new Color(gold.r, gold.g, gold.b, 0.22f);
            cb.pressedColor = new Color(1f, 1f, 1f, 0.2f);
            cb.colorMultiplier = 1f;
            choiceButton.colors = cb;
            SettingsRowView cv = choiceRow.gameObject.AddComponent<SettingsRowView>();
            cv.rowSelectable = choiceButton;
            cv.label = RowLabel(choiceRow, "Option", text);
            cv.leftButton = MetaUI.Button(MetaUI.Box("Left", choiceRow, new Vector2(1f, 0.5f), new Vector2(-420f, 0f), new Vector2(46f, 42f)), "<", 24f, out _);
            cv.valueText = MetaUI.Label(MetaUI.Box("Value", choiceRow, new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(300f, 40f)),
                "Value", 22f, text, TextAlignmentOptions.Center, FontStyles.Bold);
            cv.rightButton = MetaUI.Button(MetaUI.Box("Right", choiceRow, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(46f, 42f)), ">", 24f, out _);
            // The arrows are for the mouse; gamepad focus stays on the row
            cv.leftButton.navigation = cv.rightButton.navigation = new Navigation { mode = Navigation.Mode.None };

            // Key row: action | keyboard key | gamepad button
            RectTransform keyRow = Row(content, "Key Row Template", 52f, true);
            SettingsRowView kv = keyRow.gameObject.AddComponent<SettingsRowView>();
            kv.label = RowLabel(keyRow, "Action", text);
            kv.keyboardButton = MetaUI.Button(MetaUI.Box("Keyboard", keyRow, new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(260f, 42f)), "Key", 20f, out TextMeshProUGUI kl);
            kv.keyboardLabel = kl;
            kv.gamepadButton = MetaUI.Button(MetaUI.Box("Gamepad", keyRow, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(260f, 42f)), "Button", 20f, out TextMeshProUGUI gl);
            kv.gamepadLabel = gl;

            // Button row (e.g. reset keys)
            RectTransform buttonRow = Row(content, "Button Row Template", 64f, false);
            SettingsRowView bv = buttonRow.gameObject.AddComponent<SettingsRowView>();
            bv.button = MetaUI.Button(MetaUI.Box("Button", buttonRow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 48f)), "Button", 22f, out TextMeshProUGUI bl);
            bv.buttonLabel = bl;

            ui.sliderRowTemplate = sv;
            ui.choiceRowTemplate = cv;
            ui.keyRowTemplate = kv;
            ui.buttonRowTemplate = bv;

            // Footer
            ui.hintText = MetaUI.Label(MetaUI.Box("Hint", panel, new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(w - 340f, 44f)),
                "", 20f, dim);
            ui.backButton = MetaUI.Button(MetaUI.Box("Back", panel, new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(220f, 52f)), "Back", 24f, out _);

            tab.gameObject.SetActive(false);
            section.gameObject.SetActive(false);
            sliderRow.gameObject.SetActive(false);
            choiceRow.gameObject.SetActive(false);
            keyRow.gameObject.SetActive(false);
            buttonRow.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // A list row of a fixed height, with the faint row background when wanted
    private static RectTransform Row(RectTransform parent, string name, float height, bool background)
    {
        RectTransform r = MetaUI.Rect(name, parent);
        r.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        if (background) { MetaUI.Image(r, RowColor); }
        return r;
    }

    private static TMP_Text RowLabel(RectTransform row, string text, Color color)
    {
        RectTransform l = MetaUI.Rect("Label", row);
        l.anchorMin = new Vector2(0f, 0f); l.anchorMax = new Vector2(0f, 1f); l.pivot = new Vector2(0f, 0.5f);
        l.offsetMin = new Vector2(18f, 0f); l.offsetMax = new Vector2(440f, 0f);
        return MetaUI.Label(l, text, 24f, color, TextAlignmentOptions.MidlineLeft);
    }

    private static Slider MakeSlider(RectTransform rt, Color fillColor)
    {
        RectTransform bg = MetaUI.Rect("Background", rt);
        bg.anchorMin = new Vector2(0f, 0.3f); bg.anchorMax = new Vector2(1f, 0.7f); bg.offsetMin = bg.offsetMax = Vector2.zero;
        MetaUI.Image(bg, SliderBack, true);

        RectTransform fillArea = MetaUI.Rect("Fill Area", rt);
        fillArea.anchorMin = new Vector2(0f, 0.3f); fillArea.anchorMax = new Vector2(1f, 0.7f);
        fillArea.offsetMin = new Vector2(4f, 0f); fillArea.offsetMax = new Vector2(-4f, 0f);
        RectTransform fill = MetaUI.Rect("Fill", fillArea);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.sizeDelta = Vector2.zero;
        MetaUI.Image(fill, fillColor);

        RectTransform handleArea = MetaUI.Rect("Handle Slide Area", rt);
        handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(10f, 0f); handleArea.offsetMax = new Vector2(-10f, 0f);
        RectTransform handle = MetaUI.Rect("Handle", handleArea);
        handle.anchorMin = Vector2.zero; handle.anchorMax = new Vector2(0f, 1f); handle.sizeDelta = new Vector2(20f, 0f);
        Image handleImage = MetaUI.Image(handle, HandleColor, true);

        Slider s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handleImage;
        s.direction = Slider.Direction.LeftToRight;
        ColorBlock c = s.colors;
        c.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        c.highlightedColor = Color.white;
        c.selectedColor = new Color(0.95f, 0.78f, 0.42f, 1f);
        c.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        s.colors = c;
        return s;
    }
}
