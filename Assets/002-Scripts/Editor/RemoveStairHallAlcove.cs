using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot: removes the Wall Run Alcove from the Castle Stair Hall. Its 2.3 m pedestal can't be reached now that
/// wall jumps go sideways only. Nothing else in the room is touched.
/// </summary>
public static class RemoveStairHallAlcove
{
    private const string AutoKey = "RemoveStairHallAlcove_v1";
    private const string RoomPath = "Assets/012-MyDungenAsset/Room/Castle/Shapes/Stair Hall (Castle).prefab";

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
        GameObject root = PrefabUtility.LoadPrefabContents(RoomPath);
        int removed = 0;
        try
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.name != "Wall Run Alcove") { continue; }
                // Only the alcove instance itself (a child of this room, not something nested inside another prefab)
                if (PrefabUtility.IsPartOfPrefabInstance(t.parent) && PrefabUtility.GetOutermostPrefabInstanceRoot(t.parent) != null) { continue; }
                Object.DestroyImmediate(t.gameObject);
                removed++;
                break;
            }
            if (removed > 0) { PrefabUtility.SaveAsPrefabAsset(root, RoomPath); }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log($"[StairHallAlcove] Removed {removed} alcove(s) from {RoomPath}");
    }
}
