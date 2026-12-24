using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

/// <summary>
/// One-shot: Challenge Rooms go from 8 x 8 m to 16 x 16 m (4 x 4 cells), around the same centre (the altar).
///  - Walls: two Long Wall (1) pieces per side (8 m each); one keeps its doorway (bar gate, like before), the other
///    has its doorway removed so it stays a solid wall. One door per side, as before.
///  - New floor and ceiling slabs (16 x 16) with the room's own materials, ceiling at the old height.
///  - Pillars, cabinets and the 8 spawn points move twice as far from the altar; 4 more spawn points near the
///    walls (12 in total). The chest point stays by the altar.
/// Done on Challenge Room (Prison); the Maze Yard and Castle rooms are variants of it, so they get the new layout,
/// then their hedge / ceramic materials are put back and their ceiling kept on / off as it was.
/// Tools > Dungeon > Enlarge Challenge Rooms. Report: Library/PrisonDecor/challenge_rooms.txt
/// </summary>
public static class ChallengeRoomEnlarger
{
    private const string AutoKey = "ChallengeRoomEnlarger_v1";
    private const string BasePath = "Assets/012-MyDungenAsset/Room/Prison/Challenge Room (Prison).prefab";
    private const string WallPath = "Assets/012-MyDungenAsset/Wall/Long Wall (1).prefab";
    private const string GatePath = "Assets/003-Prefabs/Challenges/ChallengeGate.prefab";
    private const string Mats = "Assets/006-Materials/";

    private static readonly (string path, string wall, string floor)[] Variants =
    {
        ("Assets/012-MyDungenAsset/Room/Courtyard/Challenge Room (Courtyard).prefab", "Material_Wall_Leaf.mat", "Material_Floor_Courtyard.mat"),
        ("Assets/012-MyDungenAsset/Room/Castle/Challenge Room (Castle).prefab", "Material_Wall_Ceramic.mat", "Material_Floor_Ceramic.mat"),
    };

    private const float Half = 8f;           // new half size (16 x 16)
    private const float OldHalf = 4f;
    private const float Spread = 2f;         // things inside move this many times farther from the centre

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Run();
        };
    }

    [MenuItem("Tools/Dungeon/Enlarge Challenge Rooms")]
    public static void Run()
    {
        var log = new StringBuilder();

        // Remember each variant's ceiling state before the base changes
        var variantCeilingOn = new Dictionary<string, bool>();
        foreach (var v in Variants)
        {
            GameObject vr = AssetDatabase.LoadAssetAtPath<GameObject>(v.path);
            Transform ceiling = vr != null ? vr.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Ceiling") : null;
            // activeSelf up the chain (activeInHierarchy is always false on prefab assets)
            bool on = ceiling == null;
            if (ceiling != null)
            {
                on = true;
                for (Transform t = ceiling; t != null; t = t.parent) { if (!t.gameObject.activeSelf) { on = false; break; } }
                on = on && ceiling.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled);
            }
            variantCeilingOn[v.path] = on;
        }

        if (!EnlargeBase(log)) { Finish(log); return; }

        foreach (var v in Variants) { FixVariant(v.path, v.wall, v.floor, variantCeilingOn[v.path], log); }
        Finish(log);
    }

    private static bool EnlargeBase(StringBuilder log)
    {
        GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPath);
        GameObject gate = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
        if (wallPrefab == null || gate == null) { log.AppendLine("!! missing wall or gate prefab"); return false; }

        GameObject root = PrefabUtility.LoadPrefabContents(BasePath);
        try
        {
            Tile tile = root.GetComponent<Tile>();
            ChallengeRoom room = root.GetComponentInChildren<ChallengeRoom>(true);
            if (tile == null || room == null) { log.AppendLine("!! not a challenge room tile"); return false; }

            Bounds old = tile.TileBoundsOverride;
            if (old.extents.x > OldHalf + 0.5f) { log.AppendLine("room is already enlarged - nothing changed"); return false; }
            Vector3 c = new Vector3(old.center.x, 0f, old.center.z);
            Transform env = root.transform.Find("Environment");

            // Reference doorway (gate connector settings) from an old wall
            Doorway refDoor = root.GetComponentsInChildren<Doorway>(true).FirstOrDefault();
            int doorPriority = refDoor != null ? refDoor.DoorPrefabPriority : 150;

            // Old floor / ceiling: materials, layer, heights
            Transform oldFloor = env.Find("Floor & Poles");
            Transform oldCeiling = env.Find("Ceiling");
            Renderer floorR = oldFloor != null ? oldFloor.GetComponentInChildren<Renderer>(true) : null;
            Renderer ceilR = oldCeiling != null ? oldCeiling.GetComponentInChildren<Renderer>(true) : null;
            Material floorMat = floorR != null ? floorR.sharedMaterial : null;
            Material ceilMat = ceilR != null ? ceilR.sharedMaterial : floorMat;
            float floorTop = floorR != null ? floorR.bounds.max.y : 0.09f;
            float ceilBottom = ceilR != null ? ceilR.bounds.min.y : old.max.y - 0.2f;
            int floorLayer = oldFloor != null ? oldFloor.gameObject.layer : 0;
            string floorTag = oldFloor != null ? oldFloor.tag : "Untagged";
            StaticEditorFlags flags = oldFloor != null ? GameObjectUtility.GetStaticEditorFlags(oldFloor.gameObject) : 0;
            log.AppendLine($"old room: centre {c}, floor top {floorTop:0.00}, ceiling {ceilBottom:0.00}, door priority {doorPriority}");

            // Remove the old walls, floor and ceiling
            var oldWalls = env.Cast<Transform>().Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == wallPrefab).ToList();
            foreach (Transform t in oldWalls) { Object.DestroyImmediate(t.gameObject); }
            if (oldFloor != null) { Object.DestroyImmediate(oldFloor.gameObject); }
            if (oldCeiling != null) { Object.DestroyImmediate(oldCeiling.gameObject); }
            log.AppendLine($"removed {oldWalls.Count} wall(s), old floor and ceiling");

            GameObject Slab(string name, Vector3 pos, Vector3 size, Material mat)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
                GameObject go = pb.gameObject;
                go.name = name;
                go.transform.SetParent(env, false);
                go.transform.position = pos;
                pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
                pb.ToMesh();
                pb.Refresh();
                go.AddComponent<BoxCollider>();
                go.layer = floorLayer;
                try { go.tag = floorTag; } catch { }
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                return go;
            }
            const float slab = 0.18f;
            Slab("Floor", c + Vector3.up * (floorTop - slab * 0.5f), new Vector3(Half * 2f, slab, Half * 2f), floorMat);
            Slab("Ceiling", c + Vector3.up * (ceilBottom + slab * 0.5f), new Vector3(Half * 2f, slab, Half * 2f), ceilMat);

            // New walls: two Long Wall (1) per side, one keeps its doorway (bar gate)
            int walls = 0, doors = 0;
            void Wall(Vector3 localPos, float yaw, bool door)
            {
                GameObject w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, env);
                w.transform.position = c + localPos;
                w.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                w.name = $"Wall ({walls + 1})" + (door ? " Door" : "");
                foreach (Doorway d in w.GetComponentsInChildren<Doorway>(true))
                {
                    if (!door) { Object.DestroyImmediate(d); continue; }
                    var table = new DunGen.Weighting.WeightedTable<GameObject>();
                    table.Entries.Add(new DunGen.Weighting.WeightedEntry<GameObject>(gate));
                    d.ConnectorPrefabs = table;
                    d.ConnectorPrefabWeights?.Clear();
                    d.DoorPrefabPriority = doorPriority;
                    doors++;
                }
                walls++;
            }
            float inset = Half - 2f; // Long Wall pivot sits 2 m inside the edge (as in the old room)
            Wall(new Vector3(-4f, 0f, -inset), -180f, false); Wall(new Vector3(4f, 0f, -inset), -180f, true);   // south
            Wall(new Vector3(-4f, 0f, inset), 0f, true);       Wall(new Vector3(4f, 0f, inset), 0f, false);     // north
            Wall(new Vector3(inset, 0f, -4f), 90f, false);     Wall(new Vector3(inset, 0f, 4f), 90f, true);     // east
            Wall(new Vector3(-inset, 0f, -4f), -90f, true);    Wall(new Vector3(-inset, 0f, 4f), -90f, false);  // west
            log.AppendLine($"built {walls} wall pieces, {doors} door(s) with bar gates");

            // Spread things out from the centre (pillars, cabinets, spawn points)
            Vector3 Out(Vector3 p) { Vector3 o = p - c; return new Vector3(c.x + o.x * Spread, p.y, c.z + o.z * Spread); }
            int moved = 0;
            foreach (Transform t in env.Cast<Transform>().Where(t => t.name.StartsWith("Cylinder")).ToList()) { t.position = Out(t.position); moved++; }
            foreach (Transform t in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("WoodenCabinet")).ToList())
            {
                Vector3 o = t.position - c;
                t.position = new Vector3(c.x + o.x * 1.9f, t.position.y, c.z + o.z * 1.9f); // stays just inside the walls
                moved++;
            }

            var so = new SerializedObject(room);
            SerializedProperty points = so.FindProperty("spawnPoints");
            Transform parent = null;
            for (int i = 0; i < points.arraySize; i++)
            {
                if (points.GetArrayElementAtIndex(i).objectReferenceValue is Transform p && p != null)
                {
                    p.position = Out(p.position);
                    parent = p.parent;
                    moved++;
                }
            }
            // 4 more points near the walls (mid-sides)
            float y = floorTop;
            foreach (Vector3 o in new[] { new Vector3(0f, 0f, 6.8f), new Vector3(0f, 0f, -6.8f), new Vector3(6.8f, 0f, 0f), new Vector3(-6.8f, 0f, 0f) })
            {
                var sp = new GameObject("Spawn Point");
                sp.transform.SetParent(parent != null ? parent : room.transform, false);
                sp.transform.position = new Vector3(c.x + o.x, y, c.z + o.z);
                points.arraySize++;
                points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = sp.transform;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"moved {moved} object(s) outward, {points.arraySize} spawn points now");

            // Tile bounds: 16 x 16, same height
            tile.OverrideAutomaticTileBounds = true;
            tile.TileBoundsOverride = new Bounds(new Vector3(c.x, old.center.y, c.z), new Vector3(Half * 2f, old.size.y, Half * 2f));

            PrefabUtility.SaveAsPrefabAsset(root, BasePath);
            log.AppendLine("saved " + BasePath);
            return true;
        }
        catch (System.Exception e)
        {
            log.AppendLine("!! " + e);
            return false;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Variants got the new geometry with prison materials: put their own materials back, keep the ceiling state
    private static void FixVariant(string path, string wallMatName, string floorMatName, bool ceilingOn, StringBuilder log)
    {
        Material prisonWall = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Wall_Prison.mat");
        Material prisonFloor = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Floor_Prison.mat");
        Material ironBar = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");
        Material wall = AssetDatabase.LoadAssetAtPath<Material>(Mats + wallMatName);
        Material floor = AssetDatabase.LoadAssetAtPath<Material>(Mats + floorMatName);
        var swap = new Dictionary<Material, Material>();
        if (prisonWall && wall) { swap[prisonWall] = wall; }
        if (ironBar && wall) { swap[ironBar] = wall; }
        if (prisonFloor && floor) { swap[prisonFloor] = floor; }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            int swapped = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < m.Length; i++)
                {
                    if (m[i] != null && swap.TryGetValue(m[i], out Material to)) { m[i] = to; changed = true; swapped++; }
                }
                if (changed) { r.sharedMaterials = m; }
            }
            Transform ceiling = root.transform.Find("Environment/Ceiling");
            if (ceiling != null && !ceilingOn) { ceiling.gameObject.SetActive(false); }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {swapped} material slot(s) set to {wallMatName} / {floorMatName}, ceiling {(ceilingOn ? "on" : "off")}");
        }
        catch (System.Exception e)
        {
            log.AppendLine($"!! {path}: {e.Message}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Finish(StringBuilder log)
    {
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/challenge_rooms.txt", log.ToString());
        Debug.Log("[ChallengeRooms] Done. Report: Library/PrisonDecor/challenge_rooms.txt");
    }
}
