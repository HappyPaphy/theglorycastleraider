using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot: the challenge room enlarger wrongly switched the ceiling off in the Maze Yard and Castle challenge
/// rooms (it read "active" on prefab assets, which is always false). Both had their ceiling on: switch it back on.
/// </summary>
public static class ChallengeCeilingFix
{
    private const string AutoKey = "ChallengeCeilingFix_v1";
    private static readonly string[] Paths =
    {
        "Assets/012-MyDungenAsset/Room/Courtyard/Challenge Room (Courtyard).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Challenge Room (Castle).prefab",
    };

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            foreach (string path in Paths)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Transform ceiling = root.transform.Find("Environment/Ceiling");
                    if (ceiling != null && !ceiling.gameObject.activeSelf)
                    {
                        ceiling.gameObject.SetActive(true);
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        Debug.Log("[ChallengeCeiling] Ceiling back on: " + path);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        };
    }
}
