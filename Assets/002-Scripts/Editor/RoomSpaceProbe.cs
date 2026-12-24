using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Read-only diagnosis for the alcove placer: for the larger rooms of each biome, prints the floor level, the
/// ceiling height at a few points, and what is in the room's free floor space (centre box 3x2x3 m).
/// Report: Library/PrisonDecor/room_space.txt. Tools > Secrets > Probe Room Space.
/// </summary>
public static class RoomSpaceProbe
{
    private const string AutoKey = "RoomSpaceProbe_v1";

    private static readonly string[] Rooms =
    {
        "Assets/012-MyDungenAsset/Room/Prison/Large Room (8 Doors).prefab",
        "Assets/012-MyDungenAsset/Room/Prison/Large Room (4 Doors).prefab",
        "Assets/012-MyDungenAsset/Room/Courtyard/Large Room (8 Doors) Courtyard.prefab",
        "Assets/012-MyDungenAsset/Room/Courtyard/Ambush Room (1) Courtyard.prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Great Hall (Castle).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Banquet Hall (Castle).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Stair Hall (Castle).prefab",
    };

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

    [MenuItem("Tools/Secrets/Probe Room Space")]
    public static void Run()
    {
        var log = new StringBuilder();
        foreach (string path in Rooms)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { log.AppendLine("!! missing " + path); continue; }
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            try
            {
                Physics.SyncTransforms();
                PhysicsScene ps = scene.GetPhysicsScene();
                Bounds tb = room.GetComponent<Tile>().Placement.Bounds;
                Doorway[] doors = room.GetComponentsInChildren<Doorway>(true);
                float floorY = doors.Length > 0 ? doors.Min(d => d.transform.position.y) : tb.min.y;
                log.AppendLine($"== {Path.GetFileNameWithoutExtension(path)}  bounds min {tb.min:F1} max {tb.max:F1}  floorY(doors) {floorY:F2}  doors {doors.Length}");

                // Floor and ceiling at 5 points
                foreach (Vector2 f in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.25f, 0.25f), new Vector2(0.75f, 0.25f), new Vector2(0.25f, 0.75f), new Vector2(0.75f, 0.75f) })
                {
                    Vector3 p = new Vector3(Mathf.Lerp(tb.min.x, tb.max.x, f.x), floorY + 1.2f, Mathf.Lerp(tb.min.z, tb.max.z, f.y));
                    string down = ps.Raycast(p, Vector3.down, out RaycastHit dh, 5f, ~0, QueryTriggerInteraction.Ignore) ? $"{dh.point.y:F2} ({dh.collider.name})" : "none";
                    string up = ps.Raycast(p, Vector3.up, out RaycastHit uh, 20f, ~0, QueryTriggerInteraction.Ignore) ? $"{uh.point.y - floorY:F2} m ({uh.collider.name})" : "open sky";
                    log.AppendLine($"   at {p.x:F1},{p.z:F1}: floor {down}  ceiling {up}");
                }

                // What fills the centre (3 x 2 x 3 m box, 15 cm above the floor)
                var hits = new Collider[16];
                Vector3 c = new Vector3(tb.center.x, floorY + 0.15f + 1f, tb.center.z);
                int n = ps.OverlapBox(c, new Vector3(1.5f, 1f, 1.5f), hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                log.AppendLine($"   centre box overlaps {n}: " + string.Join(", ", hits.Take(n).Select(h => $"{h.name} [{h.GetType().Name}, bounds {h.bounds.size:F1}]")));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/room_space.txt", log.ToString());
        Debug.Log("[Secrets] Probe done. Report: Library/PrisonDecor/room_space.txt");
    }
}
