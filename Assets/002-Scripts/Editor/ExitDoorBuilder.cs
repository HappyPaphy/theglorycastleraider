using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;

/// <summary>
/// Exit doors (Tools > Dungeon > Build Exit Doors). Makes:
///  - Resources/Dungeon/ExitDoor: a door in the wall (your WoodenDoor, a wood frame, darkness behind it). Walk up to
///    it, face it and press Q (the proceed / minimap button) to go down. Built once: edit it freely.
///  - Prison "Small Room (End)": the exit door on its +X wall (the solid one) and the ladder hidden (not deleted).
///    The Castle and Courtyard exit rooms are variants of it, so they get both too.
///  - "Route Exit Room (Prison / Castle / Courtyard)": variants of each area's exit room, without the last-room
///    trigger, whose door is a route door. FloorRoutes adds 1-2 of them at the end of side branches.
///  - their DunGen tile sets, set in Floor Route Settings > Exit Rooms.
/// Things that already exist are kept (never rebuilt). Request file: Library/PrisonDecor/exit_door_request.txt
/// (add "rebuild-door" to rebuild the door prefab, "tune-door" to only soften its glow / switch its own prompt off).
/// Report: Library/PrisonDecor/exit_door.txt
/// </summary>
public static class ExitDoorBuilder
{
    private const string Request = "Library/PrisonDecor/exit_door_request.txt";
    private const string Report = "Library/PrisonDecor/exit_door.txt";
    private const string DoorPath = "Assets/Resources/Dungeon/ExitDoor.prefab";
    private const string OldHatchPath = "Assets/Resources/Dungeon/RouteExit.prefab"; // label / icon / glow settings
    private const string WoodenDoorPath = "Assets/003-Prefabs/WoodenDoor.prefab";
    private const string FrameMatPath = "Assets/006-Materials/Environment/Door/WoodenPlank-1x1.mat";
    private const string DarkMatPath = "Assets/Resources/Dungeon/RouteExit_Hole.mat";
    private const string ActionsPath = "Assets/020-Others/PlayerInputActions.inputactions";
    private const string RouteSettingsPath = "Assets/Resources/Dungeon/FloorRouteSettings.asset";

    private const string BaseExitRoom = "Assets/012-MyDungenAsset/Room/Prison/Small Room (End).prefab";
    private static readonly (string area, string exitRoom)[] Areas =
    {
        ("Prison", BaseExitRoom),
        ("Castle", "Assets/012-MyDungenAsset/Room/Castle/Small Room (End) (Castle).prefab"),
        ("Courtyard", "Assets/012-MyDungenAsset/Room/Courtyard/Small Room (End) Courtyard.prefab"),
    };
    private static string RoomPath(string area) => $"Assets/012-MyDungenAsset/Room/{area}/Route Exit Room ({area}).prefab";
    private static string TileSetPath(string area) => $"Assets/012-MyDungenAsset/Tile Set/{area}/Route Exit Room Set ({area}).asset";

    // Where the door goes in the exit room: the middle of the +X wall (inner face at x = 1.75), on the floor (top 0.09)
    private static readonly Vector3 DoorSpot = new Vector3(1.75f, 0.09f, 0f);
    private static readonly Quaternion DoorFacing = Quaternion.Euler(0f, -90f, 0f); // forward (into the room) = -X
    private static readonly string[] Ladders = { "ladder (1)", "ladder (2)", "ladder (3)" };

    private const float WallGap = 0.015f; // door leaf back face to the wall
    private const float Jamb = 0.1f;      // frame thickness

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            string text = File.ReadAllText(Request);
            File.Delete(Request);
            File.WriteAllText(Report, text.Contains("tune-door") ? TuneDoor() : Build(text.Contains("rebuild-door")));
        };
    }

    [MenuItem("Tools/Dungeon/Build Exit Doors")]
    private static void Menu()
    {
        string log = Build(false);
        Debug.Log("[Exit Doors]\n" + log);
    }

    private static string Build(bool rebuildDoor)
    {
        var log = new StringBuilder();
        try
        {
            GameObject door = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath);
            if (door == null || rebuildDoor) { door = BuildDoor(log); }
            else { log.AppendLine($"kept {DoorPath}"); }
            if (door == null) { return log.ToString(); }

            AddDoorToExitRoom(door, log);

            var sets = new List<(string area, TileSet set)>();
            foreach (var (area, exitRoom) in Areas)
            {
                GameObject room = MakeRouteRoom(area, exitRoom, log);
                if (room == null) { continue; }
                TileSet set = MakeTileSet(area, room, log);
                if (set != null) { sets.Add((area, set)); }
            }
            SetUpSettings(sets, log);
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e)
        {
            log.AppendLine($"!! {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
        }
        return log.ToString();
    }

    // =========================================================
    // THE DOOR
    // =========================================================

    private static GameObject BuildDoor(StringBuilder log)
    {
        var woodenDoor = AssetDatabase.LoadAssetAtPath<GameObject>(WoodenDoorPath);
        var frameMat = AssetDatabase.LoadAssetAtPath<Material>(FrameMatPath);
        var darkMat = AssetDatabase.LoadAssetAtPath<Material>(DarkMatPath);
        var hatch = AssetDatabase.LoadAssetAtPath<GameObject>(OldHatchPath);
        if (woodenDoor == null || frameMat == null) { log.AppendLine($"!! missing {WoodenDoorPath} or {FrameMatPath}"); return null; }

        var root = new GameObject("ExitDoor");
        try
        {
            // The door leaf: a copy of your WoodenDoor, just the looks + collider (no breaking, no opening by itself)
            var leaf = (GameObject)PrefabUtility.InstantiatePrefab(woodenDoor);
            PrefabUtility.UnpackPrefabInstance(leaf, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            leaf.name = "Door";
            Transform prompt = leaf.transform.Find("UIButtonPrompt");
            if (prompt != null) { prompt.SetParent(root.transform, false); }
            StripDoor(leaf, log);
            ProBuilderMesh pb = leaf.GetComponent<ProBuilderMesh>();
            if (pb != null) { pb.ToMesh(); pb.Refresh(); }

            // Its size, in the door's own space
            leaf.transform.SetParent(root.transform, false);
            leaf.transform.localPosition = Vector3.zero;
            leaf.transform.localRotation = Quaternion.identity;
            Bounds b = LocalBounds(root.transform, leaf);
            float w = b.size.x, h = b.size.y, t = b.size.z;
            log.AppendLine($"door leaf {w:0.00} x {h:0.00} m, {t:0.00} m thick");

            // Hinge on the left edge, at the room side of the leaf: it swings into the room, never into the wall
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root.transform, false);
            hinge.localPosition = new Vector3(-w * 0.5f, 0f, WallGap + t);
            leaf.transform.SetParent(hinge, true);
            Bounds inHinge = LocalBounds(hinge, leaf);
            leaf.transform.localPosition += new Vector3(-inHinge.min.x, -inHinge.min.y, -inHinge.max.z);

            // Darkness behind it (seen when it opens) and the frame
            if (darkMat != null) { Box("Darkness", root.transform, new Vector3(0f, h * 0.5f, 0.006f), new Vector3(w, h, 0.01f), darkMat, false); }
            var frame = new GameObject("Frame").transform;
            frame.SetParent(root.transform, false);
            float depth = WallGap + t + 0.03f;
            var tinted = new List<Renderer>
            {
                Box("Jamb L", frame, new Vector3(-(w + Jamb) * 0.5f, h * 0.5f, depth * 0.5f), new Vector3(Jamb, h, depth), frameMat, true),
                Box("Jamb R", frame, new Vector3((w + Jamb) * 0.5f, h * 0.5f, depth * 0.5f), new Vector3(Jamb, h, depth), frameMat, true),
                Box("Lintel", frame, new Vector3(0f, h + Jamb * 0.5f, depth * 0.5f), new Vector3(w + Jamb * 2f, Jamb, depth), frameMat, true),
            };

            // Route icon on the door (swings with it), route name over the frame, glow in front
            Transform hatchLabel = hatch != null ? hatch.transform.Find("Banner/Label") : null;
            Transform hatchIcon = hatch != null ? hatch.transform.Find("Banner/Icon") : null;
            Transform hatchGlow = hatch != null ? hatch.transform.Find("Glow") : null;

            GameObject iconGo = hatchIcon != null ? Object.Instantiate(hatchIcon.gameObject) : new GameObject("Icon", typeof(SpriteRenderer));
            iconGo.name = "Icon";
            iconGo.transform.SetParent(hinge, false);
            iconGo.transform.localPosition = new Vector3(w * 0.5f, h * 0.72f, 0.012f);
            iconGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // readable from the room
            iconGo.transform.localScale = Vector3.one * 0.3f;
            var icon = iconGo.GetComponent<SpriteRenderer>();

            GameObject labelGo;
            if (hatchLabel != null) { labelGo = Object.Instantiate(hatchLabel.gameObject); }
            else { labelGo = new GameObject("Label"); labelGo.AddComponent<TextMeshPro>(); }
            labelGo.name = "Label";
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, h + Jamb + 0.24f, depth + 0.01f);
            labelGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            labelGo.transform.localScale = Vector3.one;
            var label = labelGo.GetComponent<TextMeshPro>();
            label.text = "ROUTE";
            label.enableAutoSizing = true;
            label.fontSizeMax = 2.4f;
            label.fontSizeMin = 1.2f;
            label.fontSize = 2.4f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.rectTransform.sizeDelta = new Vector2(2.6f, 0.42f);

            GameObject glowGo = hatchGlow != null ? Object.Instantiate(hatchGlow.gameObject) : new GameObject("Glow", typeof(Light));
            glowGo.name = "Glow";
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 1.3f, 0.5f);
            var glow = glowGo.GetComponent<Light>();
            glow.type = LightType.Point;
            TuneGlow(glow);

            // [Q] prompt (your WoodenDoor's), on the proceed button
            if (prompt != null)
            {
                prompt.localPosition = new Vector3(0f, 0.95f, depth + 0.25f);
                prompt.localScale = Vector3.one * 0.81f; // the WoodenDoor's was 1.35 under a 0.6-deep root
                InputActionReference proceed = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>()
                    .FirstOrDefault(r => r.action != null && r.action.name == "Minimap");
                UIButtonPrompt p = prompt.GetComponent<UIButtonPrompt>();
                if (p != null && proceed != null)
                {
                    var so = new SerializedObject(p);
                    so.FindProperty("actionReference").objectReferenceValue = proceed;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else { log.AppendLine("!! prompt: Minimap action not found, it shows the door key"); }
            }

            RouteExit exit = root.AddComponent<RouteExit>();
            exit.isRouteDoor = false;
            exit.banner = label;
            exit.icon = icon;
            exit.iconSize = 0.36f;
            exit.glow = glow;
            exit.tinted = tinted.ToArray();
            exit.hinge = hinge;
            // The HUD already says "Press [Q] to proceed" at an exit: the door's own prompt is kept, switched off
            exit.uiButtonPrompt = null;
            if (prompt != null) { prompt.gameObject.SetActive(false); }
            exit.useDistance = 1.8f;

            if (GameFontSettings.Font != null) { GameFontSetup.ApplyTo(root, GameFontSettings.Font); }
            // On the walls' layer (Obstacle), not the WoodenDoor's (Destructable): it can't be broken
            int obstacle = LayerMask.NameToLayer("Obstacle");
            foreach (Transform x in root.GetComponentsInChildren<Transform>(true))
            {
                if (obstacle >= 0 && (prompt == null || !x.IsChildOf(prompt))) { x.gameObject.layer = obstacle; }
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, DoorPath);
            log.AppendLine($"built {DoorPath}");
            return saved;
        }
        finally { Object.DestroyImmediate(root); }
    }

    // A soft glow: the exit rooms are small (3.5 m), with torches already
    private static void TuneGlow(Light glow)
    {
        glow.type = LightType.Point;
        glow.range = 3.5f;
        glow.intensity = 1.2f;
        glow.shadows = LightShadows.None;
    }

    // Changes the built door in place (keeps the exit rooms' links to it): softer glow, own prompt off
    private static string TuneDoor()
    {
        var log = new StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(DoorPath);
        try
        {
            RouteExit exit = root.GetComponent<RouteExit>();
            if (exit.glow != null) { TuneGlow(exit.glow); log.AppendLine($"glow: range {exit.glow.range}, intensity {exit.glow.intensity}"); }
            if (exit.uiButtonPrompt != null) { exit.uiButtonPrompt.SetActive(false); exit.uiButtonPrompt = null; log.AppendLine("door prompt: off (the HUD shows Press Q)"); }
            PrefabUtility.SaveAsPrefabAsset(root, DoorPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return log.ToString();
    }

    // Only the looks and the collider stay
    private static void StripDoor(GameObject leaf, StringBuilder log)
    {
        var keep = new HashSet<System.Type> { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(ProBuilderMesh) };
        for (int pass = 0; pass < 6; pass++) // some need others: remove those nothing needs first
        {
            Component[] all = leaf.GetComponents<Component>();
            foreach (Component c in all)
            {
                if (c == null || keep.Contains(c.GetType())) { continue; }
                bool needed = all.Any(o => o != null && o != c && o.GetType().GetCustomAttributes(typeof(RequireComponent), true)
                    .Cast<RequireComponent>().Any(r => Needs(r, c.GetType())));
                if (!needed) { Object.DestroyImmediate(c); }
            }
        }
        string left = string.Join(", ", leaf.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name));
        log.AppendLine("door leaf keeps: " + left);
        MeshCollider mc = leaf.GetComponent<MeshCollider>();
        if (mc != null) { mc.convex = false; mc.isTrigger = false; }
    }

    private static bool Needs(RequireComponent r, System.Type t) =>
        (r.m_Type0 != null && r.m_Type0.IsAssignableFrom(t)) || (r.m_Type1 != null && r.m_Type1.IsAssignableFrom(t)) || (r.m_Type2 != null && r.m_Type2.IsAssignableFrom(t));

    private static Bounds LocalBounds(Transform space, GameObject go)
    {
        MeshFilter mf = go.GetComponent<MeshFilter>();
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null) { return new Bounds(Vector3.zero, new Vector3(1.02f, 1.73f, 0.06f)); }
        Matrix4x4 m = space.worldToLocalMatrix * go.transform.localToWorldMatrix;
        Bounds b = new Bounds(m.MultiplyPoint3x4(mesh.vertices[0]), Vector3.zero);
        foreach (Vector3 v in mesh.vertices) { b.Encapsulate(m.MultiplyPoint3x4(v)); }
        return b;
    }

    private static Renderer Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        GameObject go = pb.gameObject;
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pb.ToMesh();
        pb.Refresh();
        if (collider) { go.AddComponent<BoxCollider>(); }
        return mr;
    }

    // =========================================================
    // THE EXIT ROOM: door on the solid wall, ladder hidden
    // =========================================================

    private static void AddDoorToExitRoom(GameObject door, StringBuilder log)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(BaseExitRoom);
        try
        {
            bool changed = false;
            foreach (string name in Ladders)
            {
                Transform l = root.transform.Find(name);
                if (l != null && l.gameObject.activeSelf) { l.gameObject.SetActive(false); changed = true; log.AppendLine($"exit room: hid {name}"); }
            }
            if (root.GetComponentInChildren<RouteExit>(true) == null)
            {
                Backup(BaseExitRoom);
                var d = (GameObject)PrefabUtility.InstantiatePrefab(door, root.transform);
                d.name = "Exit Door";
                d.transform.localPosition = DoorSpot;
                d.transform.localRotation = DoorFacing;
                changed = true;
                log.AppendLine($"exit room: exit door at {DoorSpot}");
            }
            else { log.AppendLine("exit room: already has an exit door"); }
            if (changed) { PrefabUtility.SaveAsPrefabAsset(root, BaseExitRoom); }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // =========================================================
    // ROUTE EXIT ROOMS: the exit room of each area, but its door is a route door
    // =========================================================

    private static GameObject MakeRouteRoom(string area, string exitRoomPath, StringBuilder log)
    {
        string path = RoomPath(area);
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) { log.AppendLine($"kept {path}"); return existing; }
        var exitRoom = AssetDatabase.LoadAssetAtPath<GameObject>(exitRoomPath);
        if (exitRoom == null) { log.AppendLine($"!! missing {exitRoomPath}"); return null; }

        // A variant of the area's exit room...
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(exitRoom);
        try
        {
            inst.name = Path.GetFileNameWithoutExtension(path);
            PrefabUtility.SaveAsPrefabAsset(inst, path);
        }
        finally { Object.DestroyImmediate(inst); }

        // ...that isn't the last room, and whose door is a route door
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (LastRoomTrigger trigger in root.GetComponentsInChildren<LastRoomTrigger>(true))
            {
                GameObject go = trigger.gameObject;
                Object.DestroyImmediate(trigger);
                foreach (Collider c in go.GetComponents<Collider>()) { if (c.isTrigger) { Object.DestroyImmediate(c); } }
            }
            RouteExit[] doors = root.GetComponentsInChildren<RouteExit>(true);
            foreach (RouteExit d in doors) { d.isRouteDoor = true; }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine($"built {path} ({doors.Length} route door(s), last-room trigger removed: {root.GetComponentInChildren<LastRoomTrigger>(true) == null})");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static TileSet MakeTileSet(string area, GameObject room, StringBuilder log)
    {
        string path = TileSetPath(area);
        var set = AssetDatabase.LoadAssetAtPath<TileSet>(path);
        if (set != null) { log.AppendLine($"kept {path}"); return set; }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        set = ScriptableObject.CreateInstance<TileSet>();
        set.AddTile(room, 1f, 1f);
        AssetDatabase.CreateAsset(set, path);
        log.AppendLine($"built {path}");
        return set;
    }

    private static void SetUpSettings(List<(string area, TileSet set)> sets, StringBuilder log)
    {
        var s = AssetDatabase.LoadAssetAtPath<FloorRouteSettings>(RouteSettingsPath);
        if (s == null) { log.AppendLine($"!! missing {RouteSettingsPath} (Tools > Dungeon > Build Floor Routes)"); return; }
        bool changed = false;
        foreach (var (area, set) in sets)
        {
            if (s.exitRooms.Any(e => e != null && string.Equals(e.flowNameContains, area, System.StringComparison.OrdinalIgnoreCase))) { continue; }
            s.exitRooms.Add(new FloorRouteSettings.ExitRoom { flowNameContains = area, tileSet = set });
            changed = true;
            log.AppendLine($"settings: {area} floors use {set.name}");
        }
        if (changed) { EditorUtility.SetDirty(s); }
        else { log.AppendLine("settings: exit rooms already set"); }
    }

    private static void Backup(string assetPath)
    {
        string dir = Path.Combine(Path.GetTempPath(), "ExitDoorBuilder_backup");
        Directory.CreateDirectory(dir);
        File.Copy(assetPath, Path.Combine(dir, Path.GetFileName(assetPath)), true);
        if (File.Exists(assetPath + ".meta")) { File.Copy(assetPath + ".meta", Path.Combine(dir, Path.GetFileName(assetPath) + ".meta"), true); }
    }
}
