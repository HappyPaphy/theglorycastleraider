using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-shot: places the Wall Run Alcove into normal rooms of each biome (Prison, Maze Yard, Castle), up to
/// MaxPerBiome per biome, largest rooms first, only where it really fits:
///   - the alcove + a 2.5 m run-up are free of colliders from 15 cm to 5 m above the floor (wall-jump headroom)
///   - it stands on the room's floor level, inside the room, and 3 m+ away from every doorway
/// Boss, shop, shrine, challenge, treasure and start rooms are skipped. Rooms that already contain an alcove
/// (also inherited from a base prefab) are skipped. Each placed alcove takes the room's own wall material.
/// Tools > Secrets > Place Wall Run Alcoves. Report: Library/PrisonDecor/secret_alcoves.txt
/// </summary>
public static class SecretAlcovePlacer
{
    private const string AutoKey = "SecretAlcovePlacer_v2";
    private const string AlcovePath = "Assets/003-Prefabs/Secrets/Wall Run Alcove.prefab";
    private const int MaxPerBiome = 2;

    private static readonly string[] Biomes =
    {
        "Assets/012-MyDungenAsset/Room/Prison",
        "Assets/012-MyDungenAsset/Room/Courtyard",
        "Assets/012-MyDungenAsset/Room/Castle",
    };

    // Alcove footprint in its own space (wall + pedestal + run-up before the wall), metres.
    // Height 4.25 m = pedestal (2.3) + standing room above it; rooms lower than that can't hold one.
    private static readonly Vector3 BoxMin = new Vector3(-1.5f, 0.15f, -0.3f);
    private static readonly Vector3 BoxMax = new Vector3(5.5f, 4.25f, 1.75f);
    private const float DoorClearance = 2f;

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        // Two ticks later: the alcove prefab builder (one tick) must finish first
        EditorApplication.delayCall += () => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Run();
        };
    }

    [MenuItem("Tools/Secrets/Place Wall Run Alcoves")]
    public static void Run()
    {
        var log = new StringBuilder();
        GameObject alcove = AssetDatabase.LoadAssetAtPath<GameObject>(AlcovePath);
        if (alcove == null) { Debug.LogWarning("[Secrets] Missing " + AlcovePath); return; }

        foreach (string folder in Biomes)
        {
            log.AppendLine("== " + folder);
            var rooms = new List<(string path, float area)>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null || go.GetComponent<Tile>() == null) { continue; }
                string skip = SkipReason(go);
                if (skip != null) { log.AppendLine($"   skip {Path.GetFileNameWithoutExtension(path)}: {skip}"); continue; }
                Bounds b = go.GetComponent<Tile>().Placement.Bounds;
                rooms.Add((path, b.size.x * b.size.z));
            }

            int placed = 0;
            foreach (var room in rooms.OrderByDescending(r => r.area))
            {
                if (placed >= MaxPerBiome) { break; }
                string name = Path.GetFileNameWithoutExtension(room.path);
                if (TryPlace(room.path, alcove, out string detail)) { placed++; log.AppendLine($"   PLACED in {name}: {detail}"); }
                else { log.AppendLine($"   no fit  {name}: {detail}"); }
            }
            log.AppendLine($"   -> {placed} placed");
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/secret_alcoves.txt", log.ToString());
        Debug.Log("[Secrets] Placement done. Report: Library/PrisonDecor/secret_alcoves.txt");
    }

    private static string SkipReason(GameObject room)
    {
        string n = room.name.ToLowerInvariant();
        if (n.Contains("start")) { return "start room"; }
        if (room.GetComponentInChildren<BossRoomTrigger>(true) != null || n.Contains("boss")) { return "boss room"; }
        if (room.GetComponentInChildren<LastRoomTrigger>(true) != null) { return "exit room"; }
        if (room.GetComponentInChildren<RouteExit>(true) != null) { return "route exit room"; }
        if (room.GetComponentInChildren<ShopKeeper>(true) != null) { return "shop"; }
        if (room.GetComponentInChildren<ShrineRoom>(true) != null) { return "shrine"; }
        if (room.GetComponentInChildren<ChallengeRoom>(true) != null) { return "challenge room"; }
        if (room.GetComponentInChildren<TreasureChest>(true) != null) { return "treasure room"; }
        if (room.GetComponentInChildren<SecretCache>(true) != null) { return "already has an alcove"; }
        return null;
    }

    private static bool TryPlace(string roomPath, GameObject alcove, out string detail)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(roomPath), scene);
        Vector3 bestPos = Vector3.zero;
        float bestYaw = 0f;
        bool found = false;
        float floorY = 0f;
        try
        {
            Physics.SyncTransforms();
            PhysicsScene ps = scene.GetPhysicsScene();
            Bounds tb = probe.GetComponent<Tile>().Placement.Bounds;
            Doorway[] doors = probe.GetComponentsInChildren<Doorway>(true);
            floorY = doors.Length > 0 ? doors.Min(d => d.transform.position.y) : tb.min.y;
            var hits = new Collider[8];
            float bestScore = float.MinValue;

            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 halfLocal = (BoxMax - BoxMin) * 0.5f;
                Vector3 centreLocal = (BoxMax + BoxMin) * 0.5f;

                for (float x = tb.min.x; x <= tb.max.x; x += 0.5f)
                {
                    for (float z = tb.min.z; z <= tb.max.z; z += 0.5f)
                    {
                        Vector3 origin = new Vector3(x, floorY, z);

                        // Inside the room (all 4 footprint corners)
                        bool inside = true;
                        foreach (Vector3 c in Corners(origin, rot))
                        {
                            if (c.x < tb.min.x + 0.2f || c.x > tb.max.x - 0.2f || c.z < tb.min.z + 0.2f || c.z > tb.max.z - 0.2f) { inside = false; break; }
                        }
                        if (!inside) { continue; }

                        // Away from doorways
                        bool nearDoor = false;
                        foreach (Doorway d in doors)
                        {
                            Vector3 local = Quaternion.Inverse(rot) * (d.transform.position - origin);
                            Vector3 clamped = new Vector3(Mathf.Clamp(local.x, BoxMin.x, BoxMax.x), 0f, Mathf.Clamp(local.z, BoxMin.z, BoxMax.z));
                            if (Vector3.Distance(new Vector3(local.x, 0f, local.z), clamped) < DoorClearance) { nearDoor = true; break; }
                        }
                        if (nearDoor) { continue; }

                        // Empty space (walls, props, ceiling...)
                        Vector3 centre = origin + rot * centreLocal;
                        if (ps.OverlapBox(centre, halfLocal, hits, rot, ~0, QueryTriggerInteraction.Ignore) > 0) { continue; }

                        // Solid floor at the right level under the wall, the pedestal and the run-up
                        bool floorOk = true;
                        foreach (Vector3 lp in new[] { new Vector3(-1.2f, 0f, 0.6f), new Vector3(0.5f, 0f, 0.6f), new Vector3(3f, 0f, 0.6f), new Vector3(4.5f, 0f, 0.7f) })
                        {
                            Vector3 p = origin + rot * lp + Vector3.up * 1f;
                            if (!ps.Raycast(p, Vector3.down, out RaycastHit fh, 1.6f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(fh.point.y - floorY) > 0.2f) { floorOk = false; break; }
                        }
                        if (!floorOk) { continue; }

                        // Prefer spots near the room's edge (out of the main walkway)
                        Vector3 mid = origin + rot * centreLocal;
                        float score = Vector3.Distance(new Vector3(mid.x, 0f, mid.z), new Vector3(tb.center.x, 0f, tb.center.z));
                        if (score > bestScore) { bestScore = score; bestPos = origin; bestYaw = yaw; found = true; }
                    }
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        if (!found) { detail = "no free 7 x 2 m spot with 4.25 m headroom, 2 m from the doors"; return false; }

        // Place it in the room prefab, matching the room's wall material
        GameObject root = PrefabUtility.LoadPrefabContents(roomPath);
        try
        {
            Material wallMat = RoomWallMaterial(root);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(alcove, root.transform);
            inst.name = "Wall Run Alcove";
            inst.transform.position = bestPos;
            inst.transform.rotation = Quaternion.Euler(0f, bestYaw, 0f);
            if (wallMat != null)
            {
                foreach (string part in new[] { "Run Wall", "Pedestal" })
                {
                    Transform t = inst.transform.Find(part);
                    if (t != null) { t.GetComponent<Renderer>().sharedMaterial = wallMat; }
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, roomPath);
            detail = $"at {bestPos:F1}, facing {bestYaw:F0} deg, material {(wallMat != null ? wallMat.name : "default")}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return true;
    }

    private static IEnumerable<Vector3> Corners(Vector3 origin, Quaternion rot)
    {
        yield return origin + rot * new Vector3(BoxMin.x, 0f, BoxMin.z);
        yield return origin + rot * new Vector3(BoxMax.x, 0f, BoxMin.z);
        yield return origin + rot * new Vector3(BoxMin.x, 0f, BoxMax.z);
        yield return origin + rot * new Vector3(BoxMax.x, 0f, BoxMax.z);
    }

    // The most used material on the room's walls (objects with "wall" in their name)
    private static Material RoomWallMaterial(GameObject room)
    {
        var counts = new Dictionary<Material, int>();
        foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial == null || !r.name.ToLowerInvariant().Contains("wall")) { continue; }
            counts.TryGetValue(r.sharedMaterial, out int c);
            counts[r.sharedMaterial] = c + 1;
        }
        return counts.Count > 0 ? counts.OrderByDescending(kv => kv.Value).First().Key : null;
    }
}
