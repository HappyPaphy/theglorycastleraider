using System.IO;
using System.Text;
using DunGen;
using UnityEditor;
using UnityEngine;

/// <summary>Read-only: lists every Doorway (path, position) in a few prefabs. Report: Library/PrisonDecor/doorway_probe.txt</summary>
public static class DoorwayProbe
{
    private const string AutoKey = "DoorwayProbe_v1";
    private static readonly string[] Paths =
    {
        "Assets/012-MyDungenAsset/Wall/Small Wall (1).prefab",
        "Assets/012-MyDungenAsset/Room/Prison/Wall Run Passage (Prison).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Shapes/Stair Tower (Castle).prefab",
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

    [MenuItem("Tools/Dungeon/Probe Doorways")]
    public static void Run()
    {
        var log = new StringBuilder();
        foreach (string p in Paths)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) { log.AppendLine("!! missing " + p); continue; }
            Doorway[] ds = go.GetComponentsInChildren<Doorway>(true);
            log.AppendLine($"== {Path.GetFileNameWithoutExtension(p)}: {ds.Length} doorway(s)");
            foreach (Doorway d in ds)
            {
                string path = d.name;
                for (Transform t = d.transform.parent; t != null; t = t.parent) { path = t.name + "/" + path; }
                log.AppendLine($"   {path}  at {d.transform.position:F1}");
            }
            Tile tile = go.GetComponent<Tile>();
            if (tile != null) { log.AppendLine($"   tile entrances {tile.Entrances.Count}, exits {tile.Exits.Count}"); }
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/doorway_probe.txt", log.ToString());
        Debug.Log("[DoorwayProbe] Done. Report: Library/PrisonDecor/doorway_probe.txt");
    }
}
