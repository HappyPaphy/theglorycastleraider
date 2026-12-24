using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Read-only probe: dumps the layout of the hand-made Ladder / Ledge rooms (Prison) and the decor prefabs each
/// biome's rooms use, plus snapshots. Report: Library/PrisonDecor/climb_room_probe.txt
/// </summary>
public static class ClimbRoomProbe
{
    private const string AutoKey = "ClimbRoomProbe_v1";
    private static readonly string[] Rooms =
    {
        "Assets/012-MyDungenAsset/Room/Prison/Ladder Room (Prison).prefab",
        "Assets/012-MyDungenAsset/Room/Prison/Ledge Room (Prison).prefab",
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

    [MenuItem("Tools/Climbing/Probe Ladder + Ledge Rooms")]
    public static void Run()
    {
        var log = new StringBuilder();
        foreach (string path in Rooms)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                log.AppendLine("==== " + path);
                Dump(root.transform, "", log);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Decor vocabulary per biome: prefab sources used inside rooms (top 45)
        foreach (string biome in new[] { "Prison", "Courtyard", "Castle" })
        {
            var counts = new Dictionary<string, int>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/012-MyDungenAsset/Room/" + biome }))
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                {
                    if (t == p.transform || !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) { continue; }
                    GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    string sp = src != null ? AssetDatabase.GetAssetPath(src) : "?";
                    if (sp.Contains("/Wall/") || sp.Contains("Room/")) { continue; }
                    counts[sp] = counts.TryGetValue(sp, out int c) ? c + 1 : 1;
                }
            }
            log.AppendLine($"==== decor prefabs used in {biome} rooms");
            foreach (var kv in counts.OrderByDescending(k => k.Value).Take(45)) { log.AppendLine($"  {kv.Value,4}  {kv.Key}"); }
        }

        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/climb_room_probe.txt", log.ToString());
        RoomSnapshot.RunFor(Rooms);
        Debug.Log("[ClimbRoomProbe] Done. Report: Library/PrisonDecor/climb_room_probe.txt");
    }

    private static void Dump(Transform t, string indent, StringBuilder log)
    {
        string src = "";
        if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
        {
            GameObject s = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            src = s != null ? " <" + Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(s)) + ">" : "";
        }
        string bounds = "";
        Renderer r = t.GetComponent<Renderer>();
        Collider c = t.GetComponent<Collider>();
        if (r != null) { bounds = $" R[{V(r.bounds.min)}..{V(r.bounds.max)}] {string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name))}"; }
        else if (c != null) { bounds = $" C[{V(c.bounds.min)}..{V(c.bounds.max)}]"; }
        string comps = string.Join(",", t.GetComponents<Component>().Where(x => x != null && !(x is Transform) && !(x is MeshFilter) && !(x is MeshRenderer))
            .Select(x => x.GetType().Name).Where(n => !n.StartsWith("ProBuilder")));
        log.AppendLine($"{indent}{t.name}{src} pos{V(t.position)} rotY{t.eulerAngles.y:0} scl{V(t.lossyScale)}{bounds} {(t.gameObject.activeSelf ? "" : "[off] ")}{comps}");
        if (src != "" && indent.Length > 0) { return; } // don't expand nested prefabs (walls etc.)
        foreach (Transform ch in t) { Dump(ch, indent + "  ", log); }
    }

    private static string V(Vector3 v) => $"({v.x:0.##},{v.y:0.##},{v.z:0.##})";
}
