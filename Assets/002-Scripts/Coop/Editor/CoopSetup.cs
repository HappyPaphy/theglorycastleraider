using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Makes what co-op needs in Assets/Resources/Coop: the settings, the two screens and the body of the other players.
/// Tools > Co-op > Build Missing Parts. A file that exists is never touched, so edit them as you like
/// (delete one and run it again to get the original back).
/// </summary>
public class CoopSetup : IPreprocessBuildWithReport
{
    private const string Folder = "Assets/Resources/Coop";
    private const string SettingsPath = Folder + "/CoopSettings.asset";
    private const string CatalogPath = Folder + "/CoopCatalog.asset";
    private const string MenuPath = Folder + "/CoopMenu.prefab";
    private const string HudPath = Folder + "/CoopHud.prefab";
    private const string AvatarPath = Folder + "/CoopAvatar.prefab";
    private const string Prefabs = "Assets/003-Prefabs";
    private const string ActionsPath = "Assets/020-Others/PlayerInputActions.inputactions";
    private const string HeroController = "Assets/004-Animations/Enemies/Enemy_BigKnight/Enemy_BigKnight_Front_BigKnight/Enemy_BigKnight_Front_Armor_100%_30fps/000-Enemy_BigKnight_Front_Armor_100%_30fps.overrideController";
    private const float HeroHeight = 1.85f; // metres
    private const int HeroFeetRow = 317; // where he stands in his cell

    // ---------- Menu and build ----------

    [MenuItem("Tools/Co-op/Build Missing Parts")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
        if (!AssetDatabase.IsValidFolder(Folder)) { AssetDatabase.CreateFolder("Assets/Resources", "Coop"); }
        UISkinBuilder.EnsureSkin(); // your UI sprites and fonts

        CoopSettings settings = AssetDatabase.LoadAssetAtPath<CoopSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<CoopSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            Debug.Log("[Co-op] created " + SettingsPath);
        }
        Make(AvatarPath, Avatar);
        Make(MenuPath, Menu);
        Make(HudPath, Hud);
        RefreshLists();
        AssetDatabase.SaveAssets();
        Debug.Log("[Co-op] all parts are there");
    }

    [MenuItem("Tools/Co-op/Refresh Lists")]
    public static void RefreshLists()
    {
        CoopSettings settings = AssetDatabase.LoadAssetAtPath<CoopSettings>(SettingsPath);
        if (settings == null) { return; }
        CoopCatalog catalog = AssetDatabase.LoadAssetAtPath<CoopCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<CoopCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        List<GameObject> enemies = Find(IsEnemy);
        List<GameObject> spells = Find(IsSpell);
        string key = enemies.Count + ":" + CoopRandom.Hash(string.Join("|", enemies.Select(e => e.name)));
        if (catalog.enemies.SequenceEqual(enemies) && catalog.spells.SequenceEqual(spells) && settings.catalogKey == key) { return; }
        catalog.enemies = enemies;
        catalog.spells = spells;
        settings.catalogKey = key;
        EditorUtility.SetDirty(catalog);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(settings);
        Debug.Log($"[Co-op] {enemies.Count} enemies and {spells.Count} spells known");
    }

    private static bool IsEnemy(GameObject g) => g.GetComponent<EnemyEntity>() != null;
    private static bool IsSpell(GameObject g) => g.GetComponent<SpellProjectile>() != null || g.GetComponent<SpellContinuous>() != null;

    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => RefreshLists();

    /// <summary>You made a new enemy or spell, or deleted one: it goes on the lists right away.</summary>
    private class Watcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Length > 200 || !File.Exists(CatalogPath)) { return; } // the whole project is being imported
            if (!deleted.Any(IsPrefab) && !imported.Where(IsPrefab).Any(IsNew)) { return; }
            EditorApplication.delayCall -= RefreshIfNeeded;
            EditorApplication.delayCall += RefreshIfNeeded;
        }

        private static bool IsPrefab(string path) => path.StartsWith(Prefabs) && path.EndsWith(".prefab");

        private static bool IsNew(string path)
        {
            GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CoopCatalog catalog = AssetDatabase.LoadAssetAtPath<CoopCatalog>(CatalogPath);
            return g != null && catalog != null && (IsEnemy(g) && !catalog.enemies.Contains(g) || IsSpell(g) && !catalog.spells.Contains(g));
        }

        private static void RefreshIfNeeded()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling) { RefreshLists(); }
        }
    }

    private static List<GameObject> Find(System.Predicate<GameObject> wanted)
    {
        var found = new List<GameObject>();
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal))
        {
            GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (g != null && wanted(g)) { found.Add(g); }
        }
        return found;
    }

    private static void Make(string path, System.Func<GameObject> build)
    {
        if (File.Exists(path)) { return; }
        GameObject root = build();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log("[Co-op] created " + path);
    }

    private static void Set(Object target, params (string field, Object value)[] fields)
    {
        var so = new SerializedObject(target);
        foreach ((string field, Object value) in fields) { so.FindProperty(field).objectReferenceValue = value; }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- Another player ----------

    private static GameObject Avatar()
    {
        var hero = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HeroController);
        CharacterController like = null;
        foreach (GameObject g in Find(g => g.GetComponent<PlayerController>() != null)) { like = g.GetComponent<CharacterController>(); if (like != null) { break; } }

        var root = new GameObject("CoopAvatar") { layer = Coop.AvatarLayer };
        CapsuleCollider body = root.AddComponent<CapsuleCollider>();
        body.height = like != null ? like.height * like.transform.localScale.y : 2f;
        body.radius = like != null ? like.radius * like.transform.localScale.x : 0.5f;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        var pic = new GameObject("Picture") { layer = LayerMask.NameToLayer("Enemy") }; // the layer the second camera draws
        pic.transform.SetParent(root.transform, false);
        SpriteRenderer renderer = pic.AddComponent<SpriteRenderer>();
        Animator animator = pic.AddComponent<Animator>();
        animator.runtimeAnimatorController = hero;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // The same material and shadows as an enemy, his standing picture, and a size that fits a person
        GameObject knight = Find(g => g.GetComponent<EnemyBigKnight>() != null).FirstOrDefault();
        SpriteRenderer model = knight != null ? knight.GetComponentsInChildren<SpriteRenderer>(true).OrderByDescending(r => r.sprite != null ? r.sprite.rect.height : 0f).FirstOrDefault() : null;
        if (model != null)
        {
            renderer.sharedMaterial = model.sharedMaterial;
            renderer.shadowCastingMode = model.shadowCastingMode;
            renderer.receiveShadows = model.receiveShadows;
            renderer.sortingLayerID = model.sortingLayerID;
            renderer.sortingOrder = model.sortingOrder;
        }
        Sprite standing = FirstSprite(hero, "Idle");
        if (standing != null)
        {
            renderer.sprite = standing;
            float headRow = standing.pivot.y * -1f + standing.rect.height; // above the middle of the cell, in pixels
            float feetRow = 362f * 0.5f - HeroFeetRow;                      // below it (negative)
            float metres = HeroHeight / (headRow - feetRow);
            float scale = metres * standing.pixelsPerUnit;
            pic.transform.localScale = new Vector3(scale, scale, scale);
            pic.transform.localPosition = new Vector3(0f, -feetRow * metres, 0f); // from the feet up; CoopAvatar takes off half the body
        }

        FaceToCamera turn = pic.AddComponent<FaceToCamera>();
        Set(turn, ("sprRndr", renderer), ("obj_RotateObject", pic));

        var tag = new GameObject("Name") { layer = pic.layer };
        tag.transform.SetParent(root.transform, false);
        tag.transform.localPosition = new Vector3(0f, body.height * 0.5f + 0.3f, 0f);
        TextMeshPro name = tag.AddComponent<TextMeshPro>();
        GameFontSettings.Apply(name);
        name.rectTransform.sizeDelta = new Vector2(4f, 1f);
        name.text = "Player";
        name.fontSize = 2f;
        name.alignment = TextAlignmentOptions.Bottom;
        name.rectTransform.pivot = new Vector2(0.5f, 0f);

        CoopAvatar avatar = root.AddComponent<CoopAvatar>();
        Set(avatar, ("body", body), ("animator", animator), ("picture", renderer), ("nameTag", name));
        return root;
    }

    private static Sprite FirstSprite(RuntimeAnimatorController controller, string clipName)
    {
        if (controller == null) { return null; }
        foreach (AnimationClip clip in controller.animationClips.OrderByDescending(c => c.name.Contains(clipName)))
        {
            foreach (EditorCurveBinding b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, b);
                if (keys.Length > 0 && keys[0].value is Sprite s) { return s; }
            }
        }
        return null;
    }

    // ---------- The screens ----------

    private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f), TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f);
    private static readonly Vector2 BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);

    private static GameObject Menu()
    {
        GameObject root = MetaUI.NewCanvas("CoopMenu", 110).gameObject;
        CoopMenuUI ui = root.AddComponent<CoopMenuUI>();

        RectTransform shade = MetaUI.Rect("Shade", root.transform);
        MetaUI.Stretch(shade);
        MetaUI.Image(shade, new Color(0f, 0f, 0f, 0.8f), true); // dims the main menu and blocks clicks to it

        const float w = 1180f, h = 900f, side = 60f;
        RectTransform panel = MetaUI.Box("Panel", root.transform, Middle, Vector2.zero, new Vector2(w, h));
        MetaUI.PanelImage(panel);
        ui.titleText = MetaUI.Label(MetaUI.Box("Title", panel, TopLeft, new Vector2(side, -40f), new Vector2(w - side * 2f, 64f)), "CO-OP", 48f, MetaUI.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        ui.noticeText = MetaUI.Label(MetaUI.Box("Notice", panel, BottomLeft, new Vector2(side, 40f), new Vector2(w - side * 2f - 280f, 64f)), "", 22f, MetaUI.Bad);
        ui.backButton = MetaUI.Button(MetaUI.Box("Back", panel, BottomRight, new Vector2(-side, 44f), new Vector2(240f, 58f)), "Back", 26f, out TextMeshProUGUI back);
        ui.backLabel = back;

        // Page 1
        RectTransform start = Page("Page 1 (Start)", panel);
        ui.startPage = start.gameObject;
        const float bw = 700f, bh = 66f, x = side;
        Heading(start, "ON THIS PC", x, -8f);
        ui.splitScreenButton = Wide(start, "Two players on this PC", x, -46f, bw, bh);
        Heading(start, "SAME NETWORK", x, -136f);
        ui.hostNetworkButton = Wide(start, "Host on this network", x, -174f, bw, bh);
        ui.joinNetworkButton = Wide(start, "Join on this network", x, -250f, bw, bh);
        Heading(start, "STEAM", x, -340f);
        ui.hostSteamButton = Wide(start, "Host on Steam", x, -378f, bw, bh);
        ui.joinSteamButton = Wide(start, "Join a Steam friend", x, -454f, bw, bh);
        ui.hintText = MetaUI.Label(MetaUI.Box("Hint", start, TopLeft, new Vector2(x, -540f), new Vector2(w - side * 2f, 60f)), "Choose how you want to play together.", 22f, MetaUI.Text, TextAlignmentOptions.TopLeft);
        MetaUI.Label(MetaUI.Box("Name Label", start, TopLeft, new Vector2(x + bw + 40f, -8f), new Vector2(300f, 32f)), "YOUR NAME", 20f, MetaUI.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        ui.nameField = Field(MetaUI.Box("Name", start, TopLeft, new Vector2(x + bw + 40f, -46f), new Vector2(w - side * 2f - bw - 40f, bh)), "Name");

        // Page 2
        RectTransform find = Page("Page 2 (Games)", panel);
        ui.findPage = find.gameObject;
        ui.findText = MetaUI.Label(MetaUI.Box("Text", find, TopLeft, new Vector2(x, -4f), new Vector2(w - side * 2f, 60f)), "Looking for games...", 24f, MetaUI.Text, TextAlignmentOptions.TopLeft);
        RectTransform view = MetaUI.Box("Games", find, TopLeft, new Vector2(x, -76f), new Vector2(w - side * 2f, 400f));
        MetaUI.Image(view, new Color(0f, 0f, 0f, 0f), true); // lets the mouse wheel scroll over gaps
        view.gameObject.AddComponent<RectMask2D>();
        ui.findList = Column(MetaUI.Rect("Content", view), 8f);
        ui.findList.anchorMin = TopLeft;
        ui.findList.anchorMax = ui.findList.pivot = Vector2.one;
        ui.findList.anchoredPosition = ui.findList.sizeDelta = Vector2.zero;
        ui.findList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ui.findScroll = view.gameObject.AddComponent<ScrollRect>();
        ui.findScroll.content = ui.findList;
        ui.findScroll.viewport = view;
        ui.findScroll.horizontal = false;
        ui.findScroll.movementType = ScrollRect.MovementType.Clamped;
        ui.findScroll.scrollSensitivity = 40f;
        ui.gameTemplate = MetaUI.Button(Row(ui.findList, "Game Template", 60f), "Somebody's game   1 / 4", 26f, out _);
        RectTransform address = MetaUI.Box("Address", find, TopLeft, new Vector2(x, -500f), new Vector2(w - side * 2f, 66f));
        ui.addressRow = address.gameObject;
        MetaUI.Label(MetaUI.Box("Label", address, TopLeft, Vector2.zero, new Vector2(330f, 66f)), "Not in the list? Address:", 24f, MetaUI.Dim);
        ui.addressField = Field(MetaUI.Box("Field", address, TopLeft, new Vector2(340f, 0f), new Vector2(460f, 66f)), "192.168.1.20");
        ui.addressButton = MetaUI.Button(MetaUI.Box("Join", address, TopLeft, new Vector2(820f, 0f), new Vector2(w - side * 2f - 820f, 66f)), "Join", 26f, out _);

        // Page 3
        RectTransform lobby = Page("Page 3 (Lobby)", panel);
        ui.lobbyPage = lobby.gameObject;
        ui.playerList = Column(MetaUI.Box("Players", lobby, TopLeft, new Vector2(x, -4f), new Vector2(w - side * 2f, 270f)), 6f);
        RectTransform row = Row(ui.playerList, "Player Template", 62f);
        MetaUI.Image(row, MetaUI.Row);
        CoopPlayerRow person = row.gameObject.AddComponent<CoopPlayerRow>();
        RectTransform mark = MetaUI.Box("Colour", row, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(38f, 38f));
        person.mark = Head(mark);
        person.playerName = MetaUI.Label(MetaUI.Box("Name", row, new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(640f, 50f)), "Player", 28f, MetaUI.Text, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        person.status = MetaUI.Label(MetaUI.Box("Status", row, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(330f, 50f)), "Ready", 22f, MetaUI.Good, TextAlignmentOptions.MidlineRight);
        ui.playerTemplate = person;

        ui.howToJoinText = MetaUI.Label(MetaUI.Box("How To Join", lobby, TopLeft, new Vector2(x, -288f), new Vector2(w - side * 2f, 40f)), "", 22f, MetaUI.Dim);
        ui.inviteButton = Wide(lobby, "Invite Steam friends", x, -336f, 510f, 58f);
        ui.secondPlayerButton = Wide(lobby, "Add player 2 on this PC", x, -336f, 510f, 58f);

        Heading(lobby, "DIFFICULTY", x, -414f);
        string[] names = { "Assisted", "Normal", "Hard", "Insane" };
        ui.difficultyButtons = new Button[names.Length];
        float dw = (w - side * 2f - 3f * 14f) / 4f;
        for (int i = 0; i < names.Length; i++) { ui.difficultyButtons[i] = Wide(lobby, names[i], x + i * (dw + 14f), -452f, dw, 58f, 24f); }

        ui.startButton = Wide(lobby, "Start the run", x, -540f, w - side * 2f, 72f, 32f);
        ui.startLabel = ui.startButton.GetComponentInChildren<TMP_Text>(true);

        ui.gameTemplate.gameObject.SetActive(false);
        person.gameObject.SetActive(false);
        ui.findPage.SetActive(false);
        ui.lobbyPage.SetActive(false);
        return root;
    }

    private static GameObject Hud()
    {
        Canvas canvas = MetaUI.NewCanvas("CoopHud", 40);
        GameObject root = canvas.gameObject;
        Object.DestroyImmediate(root.GetComponent<GraphicRaycaster>()); // nothing to click
        CoopHud ui = root.AddComponent<CoopHud>();

        // The others, on the left below the middle of the screen's upper half
        ui.list = Column(MetaUI.Box("Teammates", root.transform, new Vector2(0f, 0.5f), new Vector2(28f, 120f), new Vector2(300f, 220f)), 8f);
        RectTransform row = Row(ui.list, "Row Template", 58f);
        CoopPlayerRow view = row.gameObject.AddComponent<CoopPlayerRow>();
        view.mark = Head(MetaUI.Box("Colour", row, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(38f, 38f)));
        view.playerName = Outlined(MetaUI.Label(MetaUI.Box("Name", row, TopLeft, new Vector2(48f, 0f), new Vector2(250f, 30f)), "Player", 21f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold));
        view.status = Outlined(MetaUI.Label(MetaUI.Box("Status", row, new Vector2(1f, 1f), Vector2.zero, new Vector2(120f, 30f)), "", 21f, MetaUI.Bad, TextAlignmentOptions.MidlineRight, FontStyles.Bold));
        view.healthFill = MetaUI.Bar(MetaUI.Box("Health", row, BottomLeft, new Vector2(48f, 8f), new Vector2(230f, 14f)), 1f, new Color(0.85f, 0.2f, 0.2f, 1f)).rectTransform;
        ui.rowTemplate = view;
        row.gameObject.SetActive(false);

        // Short messages
        RectTransform toast = MetaUI.Box("Message", root.transform, Top, new Vector2(0f, -150f), new Vector2(690f, 72f));
        MetaUI.PanelImage(toast);
        ui.toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        ui.toastGroup.blocksRaycasts = false;
        ui.toastText = Shrinks(MetaUI.Label(Inside(toast), "Message", 24f, MetaUI.Text, TextAlignmentOptions.Center));

        // Waiting at the exit
        RectTransform exit = MetaUI.Box("Exit", root.transform, Top, new Vector2(0f, -60f), new Vector2(690f, 72f));
        MetaUI.PanelImage(exit);
        ui.exitPanel = exit.gameObject;
        ui.exitText = Shrinks(MetaUI.Label(Inside(exit), "Waiting for the others at the exit...", 24f, MetaUI.Gold, TextAlignmentOptions.Center, FontStyles.Bold));

        // Down
        RectTransform down = MetaUI.Box("Down", root.transform, Middle, new Vector2(0f, 60f), new Vector2(900f, 170f));
        ui.downPanel = down.gameObject;
        Outlined(MetaUI.Label(MetaUI.Box("Title", down, Top, Vector2.zero, new Vector2(900f, 90f)), "YOU ARE DOWN", 64f, MetaUI.Bad, TextAlignmentOptions.Center, FontStyles.Bold));
        ui.downText = Outlined(MetaUI.Label(MetaUI.Box("Text", down, Bottom, Vector2.zero, new Vector2(900f, 60f)), "A teammate can help you up", 28f, Color.white, TextAlignmentOptions.Center));

        // Helping
        RectTransform help = MetaUI.Box("Help", root.transform, Middle, new Vector2(0f, -190f), new Vector2(620f, 130f));
        ui.helpPanel = help.gameObject;
        InputActionReference interact = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>().FirstOrDefault(r => r.action != null && r.action.name == "Interact");
        RectTransform key = MetaUI.Box("Key", help, Top, Vector2.zero, new Vector2(52f, 52f));
        MetaUI.Image(key, Color.white).preserveAspect = true;
        key.gameObject.SetActive(false); // or it would look for the icon database right here
        UIButtonPrompt prompt = key.gameObject.AddComponent<UIButtonPrompt>();
        Set(prompt, ("actionReference", interact), ("image", key.GetComponent<Image>()));
        var so = new SerializedObject(prompt);
        so.FindProperty("isAlwaysUpdate").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        key.gameObject.SetActive(true);
        ui.helpText = Outlined(MetaUI.Label(MetaUI.Box("Text", help, Top, new Vector2(0f, -56f), new Vector2(620f, 36f)), "Hold to help up", 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold));
        ui.helpFill = MetaUI.Bar(MetaUI.Box("Progress", help, Bottom, new Vector2(0f, 8f), new Vector2(420f, 18f)), 0f, MetaUI.SliderFill).rectTransform;

        exit.gameObject.SetActive(false);
        down.gameObject.SetActive(false);
        help.gameObject.SetActive(false);
        foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true)) { g.raycastTarget = false; }
        return root;
    }

    // ---------- Building blocks ----------

    private static RectTransform Page(string name, RectTransform panel)
    {
        RectTransform page = MetaUI.Rect(name, panel);
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = new Vector2(0f, 120f);
        page.offsetMax = new Vector2(0f, -124f);
        return page;
    }

    private static void Heading(RectTransform page, string text, float x, float y) =>
        MetaUI.Label(MetaUI.Box("Heading " + text, page, TopLeft, new Vector2(x, y), new Vector2(700f, 32f)), text, 20f, MetaUI.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

    private static Button Wide(RectTransform page, string text, float x, float y, float width, float height, float size = 28f) =>
        MetaUI.Button(MetaUI.Box(text, page, TopLeft, new Vector2(x, y), new Vector2(width, height)), text, size, out _);

    private static RectTransform Column(RectTransform rt, float spacing)
    {
        VerticalLayoutGroup layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return rt;
    }

    private static RectTransform Row(RectTransform column, string name, float height)
    {
        RectTransform row = MetaUI.Rect(name, column);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    private static RectTransform Inside(RectTransform panel)
    {
        RectTransform text = MetaUI.Rect("Text", panel);
        MetaUI.Stretch(text);
        text.offsetMin = new Vector2(24f, 6f);
        text.offsetMax = new Vector2(-24f, -6f);
        return text;
    }

    // Your heart icon, in the colour of the player
    private static Image Head(RectTransform rt)
    {
        Image image = MetaUI.Image(rt, Color.white);
        image.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/001-Sprite/001A-MyAsset/UI/PixelArt-HealthIcon.png").OfType<Sprite>().FirstOrDefault();
        image.preserveAspect = true;
        return image;
    }

    // A long name still fits
    private static TextMeshProUGUI Shrinks(TextMeshProUGUI text)
    {
        text.enableAutoSizing = true;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = 15f;
        return text;
    }

    // Readable on any background
    private static TextMeshProUGUI Outlined(TextMeshProUGUI text)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private static TMP_InputField Field(RectTransform rt, string placeholder)
    {
        rt.gameObject.SetActive(false); // the field wakes up when everything is connected
        Image back = MetaUI.Image(rt, new Color(0f, 0f, 0f, 0.55f), true);
        RectTransform area = MetaUI.Rect("Text Area", rt);
        MetaUI.Stretch(area);
        area.offsetMin = new Vector2(16f, 6f);
        area.offsetMax = new Vector2(-16f, -6f);
        area.gameObject.AddComponent<RectMask2D>();
        RectTransform hint = MetaUI.Rect("Placeholder", area), text = MetaUI.Rect("Text", area);
        MetaUI.Stretch(hint);
        MetaUI.Stretch(text);

        TMP_InputField field = rt.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = back;
        field.textViewport = area;
        field.placeholder = MetaUI.Label(hint, placeholder, 24f, new Color(MetaUI.Dim.r, MetaUI.Dim.g, MetaUI.Dim.b, 0.6f));
        TextMeshProUGUI label = MetaUI.Label(text, "", 24f, MetaUI.Text);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        field.textComponent = label;
        field.fontAsset = label.font;
        field.pointSize = 24f;
        field.lineType = TMP_InputField.LineType.SingleLine;
        ColorBlock colors = field.colors;
        colors.highlightedColor = colors.selectedColor = new Color(1f, 1f, 0.75f, 1f);
        field.colors = colors;
        rt.gameObject.SetActive(true);
        return field;
    }
}
