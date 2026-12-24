using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor test: prints prefab hierarchies (name, active, local position, components, nested prefab sources).
/// Create Library/PrisonDecor/prefab_tree_request.txt with one line per prefab: "Assets/...prefab" or
/// "Assets/...prefab|depth". Report: Library/PrisonDecor/prefab_tree.txt
/// </summary>
public static class PrefabTreeProbe
{
    private const string Request = "Library/PrisonDecor/prefab_tree_request.txt";
    private const string Report = "Library/PrisonDecor/prefab_tree.txt";
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            string[] lines = File.ReadAllLines(Request);
            File.Delete(Request);
            var log = new StringBuilder();
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) { continue; }
                string[] parts = line.Split('|');
                int depth = parts.Length > 1 && int.TryParse(parts[1], out int d) ? d : 99;
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(parts[0]);
                if (root == null) { log.AppendLine("missing " + parts[0]); continue; }
                log.AppendLine("== " + parts[0]);
                Dump(root.transform, 0, depth, log);
                log.AppendLine();
            }
            File.WriteAllText(Report, log.ToString());
        };
    }

    private static void Dump(Transform t, int d, int max, StringBuilder log)
    {
        if (d > max) { return; }
        GameObject go = t.gameObject;
        string comps = string.Join(" ", go.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(Short));
        string nested = "";
        if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
        {
            GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(go);
            nested = src != null ? $" <{AssetDatabase.GetAssetPath(src)}>" : " <prefab>";
        }
        Vector3 p = t.localPosition, e = t.localEulerAngles, s = t.localScale;
        string extra = "";
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) { Bounds b = r.bounds; extra = $" bounds c({b.center.x:0.##},{b.center.y:0.##},{b.center.z:0.##}) s({b.size.x:0.##},{b.size.y:0.##},{b.size.z:0.##})"; }
        log.AppendLine($"{new string(' ', d * 2)}{go.name} [{(go.activeSelf ? "on" : "OFF")}] pos({p.x:0.##},{p.y:0.##},{p.z:0.##}) rot({e.x:0},{e.y:0},{e.z:0}) scale({s.x:0.##},{s.y:0.##},{s.z:0.##}) {comps}{nested}{extra}");
        foreach (Transform c in t) { Dump(c, d + 1, max, log); }
    }

    private static string Short(Component c)
    {
        if (c is MeshFilter mf) { return "Mesh:" + (mf.sharedMesh != null ? mf.sharedMesh.name : "none"); }
        if (c is MeshRenderer mr) { return "MR:" + string.Join("+", mr.sharedMaterials.Select(m => m != null ? m.name : "none")); }
        if (c is BoxCollider bc) { return $"Box{(bc.isTrigger ? "(trigger)" : "")}({bc.size.x:0.##},{bc.size.y:0.##},{bc.size.z:0.##})"; }
        if (c is Collider col) { return c.GetType().Name + (col.isTrigger ? "(trigger)" : ""); }
        return c.GetType().Name;
    }
}
