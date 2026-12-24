using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Read-only: every renderer / collider of Long Wall (1) at the origin (yaw 0). Report: Library/PrisonDecor/long_wall.txt</summary>
public static class LongWallProbe
{
    private const string AutoKey = "LongWallProbe_v1";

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
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (string p in new[] { "Assets/012-MyDungenAsset/Wall/Long Wall (1).prefab", "Assets/012-MyDungenAsset/Room/Prison/Challenge Room (Prison).prefab" })
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p), scene);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Physics.SyncTransforms();
                log.AppendLine("== " + p);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (p.Contains("Challenge") && !(r.name.Contains("Wall") || r.name.Contains("Ceiling") || r.name.Contains("Floor"))) { continue; }
                    log.AppendLine($"   R {Path(r.transform)} enabled {r.enabled} min {r.bounds.min:F2} max {r.bounds.max:F2}");
                }
                if (!p.Contains("Challenge"))
                {
                    foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                    {
                        log.AppendLine($"   C {Path(c.transform)} ({c.GetType().Name}, trigger {c.isTrigger}, enabled {c.enabled}) min {c.bounds.min:F2} max {c.bounds.max:F2}");
                    }
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/long_wall.txt", log.ToString());
        Debug.Log("[LongWallProbe] Done. Report: Library/PrisonDecor/long_wall.txt");
    }

    private static string Path(Transform t)
    {
        string s = t.name;
        if (t.parent != null) { s = t.parent.name + "/" + s; }
        return s;
    }
}
