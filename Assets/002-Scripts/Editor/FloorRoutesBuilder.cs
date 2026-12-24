using System.IO;
using System.Text;
using DunGen.Graph;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-time setup for the new floor layout (pick-a-route exits + loop corridors). Creates in Resources/Dungeon:
///  - FloorRouteSettings: 6 routes (Vault, Market, Sanctum, Bloodpath, Respite, Hunt), 1-2 route exits per floor.
///  - (exit doors and route exit rooms: ExitDoorBuilder)
///  - RouteHUD prefab: the panel shown on an exit and the arrival banner (from your UI Skin).
///  - LoopCorridorSettings: up to 3 corridors per floor, lit with your Torch (1) prefab.
/// Never overwrites: existing assets / prefabs are kept. Tools > Dungeon > Build Floor Routes runs it again.
/// Report: Library/PrisonDecor/floor_routes.txt
/// </summary>
public static class FloorRoutesBuilder
{
    private const string AutoKey = "FloorRoutesBuilder_v1";
    private const string Folder = "Assets/Resources/Dungeon";
    private const string RouteSettingsPath = Folder + "/FloorRouteSettings.asset";
    private const string LoopSettingsPath = Folder + "/LoopCorridorSettings.asset";
    private const string ExitPath = Folder + "/RouteExit.prefab";
    private const string HudPath = Folder + "/RouteHUD.prefab";
    private const string HoleMatPath = Folder + "/RouteExit_Hole.mat";
    private const string FrameMatPath = "Assets/006-Materials/Environment/Door/WoodenPlank-1x1.mat"; // your door wood
    private const string SkinPath = "Assets/Resources/UI/UISkin.asset";
    private const string TorchPath = "Assets/003-Prefabs/Torch (1).prefab";
    private const string RoomWallMatPath = "Assets/006-Materials/Material_Wall_Prison.mat"; // corridor fallback
    private const string FlowFolder = "Assets/012-MyDungenAsset";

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

    [MenuItem("Tools/Dungeon/Build Floor Routes")]
    public static void Build()
    {
        var log = new StringBuilder();
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
        if (!AssetDatabase.IsValidFolder(Folder)) { AssetDatabase.CreateFolder("Assets/Resources", "Dungeon"); }

        Material roomWall = AssetDatabase.LoadAssetAtPath<Material>(RoomWallMatPath);
        if (roomWall == null) { log.AppendLine("room wall material not found (corridors use the rooms' own materials anyway)"); }

        // Exit doors and route exit rooms: Tools > Dungeon > Build Exit Doors (ExitDoorBuilder)

        RouteHUD hud = AssetDatabase.LoadAssetAtPath<RouteHUD>(HudPath);
        if (hud == null) { hud = BuildHud(); log.AppendLine("created " + HudPath); } else { log.AppendLine("kept " + HudPath); }

        FloorRouteSettings routes = AssetDatabase.LoadAssetAtPath<FloorRouteSettings>(RouteSettingsPath);
        if (routes == null)
        {
            routes = ScriptableObject.CreateInstance<FloorRouteSettings>();
            routes.hudPrefab = hud;
            AddDefaultRoutes(routes);
            AssetDatabase.CreateAsset(routes, RouteSettingsPath);
            log.AppendLine("created " + RouteSettingsPath + " (" + routes.routes.Count + " routes)");
        }
        else { log.AppendLine("kept " + RouteSettingsPath); }

        LoopCorridorSettings loops = AssetDatabase.LoadAssetAtPath<LoopCorridorSettings>(LoopSettingsPath);
        if (loops == null)
        {
            loops = ScriptableObject.CreateInstance<LoopCorridorSettings>();
            loops.fallbackMaterial = roomWall;
            loops.torchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TorchPath);
            AssetDatabase.CreateAsset(loops, LoopSettingsPath);
            log.AppendLine("created " + LoopSettingsPath + (loops.torchPrefab == null ? " (torch not found)" : ""));
        }
        else { log.AppendLine("kept " + LoopSettingsPath); }

        // Which floors get loops (Doorway Connection Chance > 0 on their Dungeon Flow)
        foreach (string guid in AssetDatabase.FindAssets("t:DungeonFlow", new[] { FlowFolder }))
        {
            DungeonFlow flow = AssetDatabase.LoadAssetAtPath<DungeonFlow>(AssetDatabase.GUIDToAssetPath(guid));
            if (flow != null) { log.AppendLine($"  {flow.name}: loops {(flow.DoorwayConnectionChance > 0f ? "on" : "off")}"); }
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/floor_routes.txt", log.ToString());
        Debug.Log("[Floor Routes]\n" + log);
    }

    private static Sprite LoadSprite(string path)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) { if (o is Sprite s) { return s; } }
        return null;
    }

    private static void AddDefaultRoutes(FloorRouteSettings s)
    {
        Sprite lockIcon = LoadSprite("Assets/001-Sprite/001A-MyAsset/UI/Pixel_Icon_BronzeLock.png");
        Sprite potion = LoadSprite("Assets/001-Sprite/001A-MyAsset/UI/HealthPotionIcon_NoFrame.png");
        Sprite sword = LoadSprite("Assets/001-Sprite/001A-MyAsset/WeaponIcon_Sword.png");
        var gold = new Color(1f, 0.82f, 0.35f);
        var blue = new Color(0.55f, 0.85f, 1f);
        var green = new Color(0.6f, 1f, 0.65f);
        var red = new Color(1f, 0.38f, 0.32f);

        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "VAULT", description = "+1 treasure room\nMore elites (+15%)", icon = lockIcon, color = gold,
            extraRoom = FloorRouteSettings.ExtraRoom.Treasure, eliteChanceBonus = 0.15f,
        });
        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "MARKET", description = "+1 shop\nEnemies drop fewer coins (-20%)", color = blue,
            extraRoom = FloorRouteSettings.ExtraRoom.Shop, coinMultiplier = 0.8f,
        });
        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "SANCTUM", description = "+1 shrine, heal 35% on arrival\nFewer coins (-30%)", icon = potion, color = green,
            extraRoom = FloorRouteSettings.ExtraRoom.Shrine, healOnArrival = 0.35f, coinMultiplier = 0.7f,
        });
        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "BLOODPATH", description = "+1 challenge room, coins x1.75\nMore elites (+25%)", icon = sword, color = red,
            extraRoom = FloorRouteSettings.ExtraRoom.Challenge, coinMultiplier = 1.75f, eliteChanceBonus = 0.25f,
        });
        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "RESPITE", description = "Heal 50% on arrival\nFewer coins (-25%)", icon = potion, color = green,
            healOnArrival = 0.5f, coinMultiplier = 0.75f,
        });
        s.routes.Add(new FloorRouteSettings.Route
        {
            title = "HUNT", description = "Coins x2\nMore elites (+30%)", icon = sword, color = red,
            coinMultiplier = 2f, eliteChanceBonus = 0.3f,
        });
    }

    // A dark hatch in the floor with a wooden frame, a coloured glow and the route name floating above
    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) { Object.DestroyImmediate(c); } // walk over it: no collider
        go.transform.SetParent(parent, false);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // Exit panel (bottom of the screen) + arrival banner (upper middle), from your UI Skin
    private static RouteHUD BuildHud()
    {
        UISkinBuilder.EnsureSkin();
        Canvas canvas = MetaUI.NewCanvas("RouteHUD", 40);
        GameObject root = canvas.gameObject;
        try
        {
            RouteHUD hud = root.AddComponent<RouteHUD>();

            RectTransform panel = MetaUI.Box("Exit Panel", root.transform, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(780f, 170f));
            MetaUI.PanelImage(panel);
            hud.panel = Group(panel);

            RectTransform iconRt = MetaUI.Box("Icon", panel, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(110f, 110f));
            hud.panelIcon = MetaUI.Image(iconRt, Color.white);
            hud.panelIcon.preserveAspect = true;

            hud.panelTitle = MetaUI.Label(MetaUI.Box("Title", panel, new Vector2(0f, 1f), new Vector2(156f, -14f), new Vector2(600f, 62f)),
                "ROUTE", 44f, MetaUI.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            hud.panelDescription = MetaUI.Label(MetaUI.Box("Description", panel, new Vector2(0f, 0f), new Vector2(156f, 14f), new Vector2(600f, 84f)),
                "What the next floor gives", 26f, MetaUI.Text, TextAlignmentOptions.TopLeft);

            RectTransform arrival = MetaUI.Box("Arrival", root.transform, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1300f, 210f));
            hud.arrival = Group(arrival);
            hud.arrivalTitle = MetaUI.Label(MetaUI.Box("Title", arrival, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1300f, 100f)),
                "ROUTE", 66f, MetaUI.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            hud.arrivalDescription = MetaUI.Label(MetaUI.Box("Description", arrival, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1300f, 100f)),
                "", 30f, MetaUI.Text, TextAlignmentOptions.Top);
            GameFontSetup.ApplyTo(root, GameFontSettings.Font); // the game font (KnightsQuest), not the skin's

            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally { Object.DestroyImmediate(root); }
        return AssetDatabase.LoadAssetAtPath<RouteHUD>(HudPath);
    }

    private static CanvasGroup Group(RectTransform rt)
    {
        CanvasGroup g = rt.gameObject.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        g.interactable = false;
        return g;
    }
}
