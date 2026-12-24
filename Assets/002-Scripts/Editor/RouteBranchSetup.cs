using System.IO;
using System.Text;
using DunGen;
using DunGen.Graph;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One more side branch on the normal floors, so the route exit rooms (2-3 per floor) fit next to the treasure, shop,
/// shrine and challenge rooms, which take most branch ends. Tools > Dungeon > Add Side Branch For Route Exits.
///  - Each boss floor gets its own copy of its area's archetype ("... (Boss Floor)"), with the branches it had: boss
///    floors stay as they are (they have no route exits).
///  - The area archetypes (Prison / Castle / Courtyard) used by the other floors: side branches 4-5 -> 5-6.
/// Request file: Library/PrisonDecor/route_branches_request.txt. Report: Library/PrisonDecor/route_branches.txt
/// </summary>
public static class RouteBranchSetup
{
    private const string Request = "Library/PrisonDecor/route_branches_request.txt";
    private const string Report = "Library/PrisonDecor/route_branches.txt";
    private const string Folder = "Assets/012-MyDungenAsset";
    private static readonly string[] Areas = { "Prison", "Castle", "Courtyard" };
    private const int BranchesMin = 5, BranchesMax = 6;

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            File.Delete(Request);
            File.WriteAllText(Report, Run());
        };
    }

    [MenuItem("Tools/Dungeon/Add Side Branch For Route Exits")]
    private static void Menu() { Debug.Log("[Route Branches]\n" + Run()); }

    private static string Run()
    {
        var log = new StringBuilder();
        foreach (string area in Areas)
        {
            string path = $"{Folder}/Dungeon Archetype ({area}).asset";
            var archetype = AssetDatabase.LoadAssetAtPath<DungeonArchetype>(path);
            if (archetype == null) { log.AppendLine($"!! missing {path}"); continue; }

            // The boss floor keeps the branches it had, on its own copy
            DungeonFlow boss = FindBossFlow(area);
            if (boss != null)
            {
                string bossPath = $"{Folder}/Dungeon Archetype ({area}) (Boss Floor).asset";
                var bossArchetype = AssetDatabase.LoadAssetAtPath<DungeonArchetype>(bossPath);
                if (bossArchetype == null)
                {
                    AssetDatabase.CopyAsset(path, bossPath);
                    bossArchetype = AssetDatabase.LoadAssetAtPath<DungeonArchetype>(bossPath);
                    log.AppendLine($"{area}: boss floor archetype {bossPath} (branches {bossArchetype.BranchCount.Min}-{bossArchetype.BranchCount.Max})");
                }
                int swapped = 0;
                foreach (GraphLine line in boss.Lines)
                {
                    for (int i = 0; i < line.DungeonArchetypes.Count; i++)
                    {
                        if (line.DungeonArchetypes[i] == archetype) { line.DungeonArchetypes[i] = bossArchetype; swapped++; }
                    }
                }
                if (swapped > 0) { EditorUtility.SetDirty(boss); log.AppendLine($"{area}: {boss.name} now uses its own archetype ({swapped} line(s))"); }
            }
            else { log.AppendLine($"{area}: no boss floor flow found"); }

            // The other floors: one more side branch
            if (archetype.BranchCount.Min != BranchesMin || archetype.BranchCount.Max != BranchesMax)
            {
                log.AppendLine($"{area}: side branches {archetype.BranchCount.Min}-{archetype.BranchCount.Max} -> {BranchesMin}-{BranchesMax}");
                archetype.BranchCount.Min = BranchesMin;
                archetype.BranchCount.Max = BranchesMax;
                EditorUtility.SetDirty(archetype);
            }
            else { log.AppendLine($"{area}: side branches already {BranchesMin}-{BranchesMax}"); }
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    private static DungeonFlow FindBossFlow(string area)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:DungeonFlow", new[] { Folder }))
        {
            var flow = AssetDatabase.LoadAssetAtPath<DungeonFlow>(AssetDatabase.GUIDToAssetPath(guid));
            if (flow != null && flow.name.Contains(area) && flow.name.Contains("Boss")) { return flow; }
        }
        return null;
    }
}
