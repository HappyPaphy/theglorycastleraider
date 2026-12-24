using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;

/// <summary>
/// One-shot: Challenge Rooms from 16 x 16 m to 12 x 12 m (same centre, the altar).
/// Each side: one Long Wall (1) in the middle with the door (bar gate) + a 2 m wall block at each end, sized from
/// the Long Wall itself (same height / thickness / material). New 12 x 12 floor and ceiling at the same heights.
/// Pillars, cabinets and spawn points move back in (1.5x their original 8 x 8 distance from the altar).
/// Done on Challenge Room (Prison); the Maze Yard / Castle variants get their materials back and keep their ceiling.
/// Report: Library/PrisonDecor/challenge_rooms_12.txt
/// </summary>
public static class ChallengeRoomResize12
{
    private const string AutoKey = "ChallengeRoomResize12_v1";
    private const string BasePath = "Assets/012-MyDungenAsset/Room/Prison/Challenge Room (Prison).prefab";
    private const string WallPath = "Assets/012-MyDungenAsset/Wall/Long Wall (1).prefab";
    private const string GatePath = "Assets/003-Prefabs/Challenges/ChallengeGate.prefab";
    private const string Mats = "Assets/006-Materials/";

    private static readonly (string path, string wall, string floor)[] Variants =
    {
        ("Assets/012-MyDungenAsset/Room/Courtyard/Challenge Room (Courtyard).prefab", "Material_Wall_Leaf.mat", "Material_Floor_Courtyard.mat"),
        ("Assets/012-MyDungenAsset/Room/Castle/Challenge Room (Castle).prefab", "Material_Wall_Ceramic.mat", "Material_Floor_Ceramic.mat"),
    };

    private const float Half = 6f;                 // 12 x 12
    private const float FromSixteen = 0.75f;       // 16 m layout was 2x the original; 12 m = 1.5x
    private const float CabinetScale = 1.4f / 1.9f;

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

    public static void Run()
    {
        var log = new StringBuilder();

        // Variant ceiling state (activeSelf up the chain: activeInHierarchy is false on prefab assets)
        var ceilingOn = new Dictionary<string, bool>();
        foreach (var v in Variants)
        {
            GameObject vr = AssetDatabase.LoadAssetAtPath<GameObject>(v.path);
            Transform ceiling = vr != null ? vr.transform.Find("Environment/Ceiling") : null;
            bool on = true;
            for (Transform t = ceiling; t != null; t = t.parent) { if (!t.gameObject.activeSelf) { on = false; break; } }
            ceilingOn[v.path] = on;
        }

        if (Resize(log))
        {
            foreach (var v in Variants) { FixVariant(v.path, v.wall, v.floor, ceilingOn[v.path], log); }
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/challenge_rooms_12.txt", log.ToString());
        Debug.Log("[ChallengeRooms12] Done. Report: Library/PrisonDecor/challenge_rooms_12.txt");
    }

    private static bool Resize(StringBuilder log)
    {
        GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPath);
        GameObject gate = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
        GameObject root = PrefabUtility.LoadPrefabContents(BasePath);
        try
        {
            Tile tile = root.GetComponent<Tile>();
            ChallengeRoom room = root.GetComponentInChildren<ChallengeRoom>(true);
            Bounds b = tile.TileBoundsOverride;
            if (Mathf.Abs(b.extents.x - 8f) > 0.5f) { log.AppendLine($"!! room is {b.size.x} m, expected 16 m - nothing changed"); return false; }
            Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
            Transform env = root.transform.Find("Environment");

            // Current floor / ceiling (heights, materials, layer, tag, static flags)
            Transform floor = env.Find("Floor"), ceiling = env.Find("Ceiling");
            Renderer fr = floor.GetComponent<Renderer>(), cr = ceiling.GetComponent<Renderer>();
            float floorY = floor.position.y, ceilY = ceiling.position.y;
            Material floorMat = fr.sharedMaterial, ceilMat = cr.sharedMaterial;
            int layer = floor.gameObject.layer;
            string tag = floor.tag;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(floor.gameObject);
            Doorway refDoor = root.GetComponentsInChildren<Doorway>(true).FirstOrDefault();
            int priority = refDoor != null ? refDoor.DoorPrefabPriority : 150;

            // Remove the 16 m walls, floor and ceiling
            var walls = env.Cast<Transform>().Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == wallPrefab).ToList();
            foreach (Transform t in walls) { Object.DestroyImmediate(t.gameObject); }
            Object.DestroyImmediate(floor.gameObject);
            Object.DestroyImmediate(ceiling.gameObject);
            log.AppendLine($"removed {walls.Count} wall piece(s) and the 16 m floor / ceiling");

            GameObject Box(string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat, int lay, bool floorTag)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
                GameObject go = pb.gameObject;
                go.name = name;
                go.transform.SetParent(env, false);
                go.transform.SetPositionAndRotation(pos, rot);
                pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
                pb.ToMesh();
                pb.Refresh();
                go.AddComponent<BoxCollider>();
                go.layer = lay;
                if (floorTag) { try { go.tag = tag; } catch { } }
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                return go;
            }
            Box("Floor", new Vector3(c.x, floorY, c.z), Quaternion.identity, new Vector3(Half * 2f, 0.18f, Half * 2f), floorMat, layer, true);
            Box("Ceiling", new Vector3(c.x, ceilY, c.z), Quaternion.identity, new Vector3(Half * 2f, 0.18f, Half * 2f), ceilMat, layer, true);

            // Measure a Long Wall at yaw 0 (north side): size and where its body sits relative to its pivot
            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, env);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Renderer[] wr = probe.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            // Size from the wall's solid colliders (torches / trim sticking out don't count)
            Collider[] wc = probe.GetComponentsInChildren<Collider>(true).Where(col => !col.isTrigger && col.GetComponentInParent<Doorway>() == null).ToArray();
            Physics.SyncTransforms();
            Bounds wb = wc.Length > 0 ? wc[0].bounds : wr[0].bounds;
            if (wc.Length > 0) { foreach (Collider col in wc) { wb.Encapsulate(col.bounds); } }
            else { foreach (Renderer r in wr) { wb.Encapsulate(r.bounds); } }
            Material wallMat = wr.OrderByDescending(r => r.bounds.size.x * r.bounds.size.y).First().sharedMaterial;
            int wallLayer = probe.layer;
            Object.DestroyImmediate(probe);
            log.AppendLine($"Long Wall: {wb.size.x:0.00} wide, {wb.size.y:0.00} high, {wb.size.z:0.00} thick, body offset {wb.center:F2}");

            // Per side: Long Wall (door) in the middle, 2 m blocks at both ends
            int doors = 0, blocks = 0;
            float inset = Half - 2f; // Long Wall pivot sits 2 m inside the edge
            foreach (float yaw in new[] { 0f, 90f, -180f, -90f })
            {
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 pivot = c + rot * new Vector3(0f, 0f, inset); // yaw 0 = north side
                GameObject w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, env);
                w.transform.SetPositionAndRotation(pivot, rot);
                w.name = $"Wall ({yaw:0}) Door";
                foreach (Doorway d in w.GetComponentsInChildren<Doorway>(true))
                {
                    var table = new DunGen.Weighting.WeightedTable<GameObject>();
                    table.Entries.Add(new DunGen.Weighting.WeightedEntry<GameObject>(gate));
                    d.ConnectorPrefabs = table;
                    d.ConnectorPrefabWeights?.Clear();
                    d.DoorPrefabPriority = priority;
                    doors++;
                }
                foreach (float end in new[] { -1f, 1f })
                {
                    // Block right next to the Long Wall's end, same height / thickness / face
                    float along = end * (wb.size.x * 0.5f + 1f);
                    Vector3 local = new Vector3(wb.center.x + along, wb.center.y, wb.center.z);
                    Box($"Wall Block ({yaw:0}, {(end < 0 ? "L" : "R")})", pivot + rot * local, rot, new Vector3(2f, wb.size.y, wb.size.z), wallMat, wallLayer, false);
                    blocks++;
                }
            }
            log.AppendLine($"built 4 Long Walls ({doors} door(s), bar gates), {blocks} end block(s)");

            // Move things back in
            Vector3 In(Vector3 p, float k) { Vector3 o = p - c; return new Vector3(c.x + o.x * k, p.y, c.z + o.z * k); }
            int moved = 0;
            foreach (Transform t in env.Cast<Transform>().Where(t => t.name.StartsWith("Cylinder")).ToList()) { t.position = In(t.position, FromSixteen); moved++; }
            foreach (Transform t in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("WoodenCabinet")).ToList()) { t.position = In(t.position, CabinetScale); moved++; }
            var so = new SerializedObject(room);
            SerializedProperty points = so.FindProperty("spawnPoints");
            for (int i = 0; i < points.arraySize; i++)
            {
                if (points.GetArrayElementAtIndex(i).objectReferenceValue is Transform p && p != null) { p.position = In(p.position, FromSixteen); moved++; }
            }
            log.AppendLine($"moved {moved} object(s) back in; {points.arraySize} spawn points");

            tile.TileBoundsOverride = new Bounds(new Vector3(c.x, b.center.y, c.z), new Vector3(Half * 2f, b.size.y, Half * 2f));
            PrefabUtility.SaveAsPrefabAsset(root, BasePath);
            log.AppendLine("saved " + BasePath + " (12 x 12 m)");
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
            if (ceiling != null) { ceiling.gameObject.SetActive(ceilingOn); }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {swapped} material slot(s) -> {wallMatName} / {floorMatName}, ceiling {(ceilingOn ? "on" : "off")}");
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
}
