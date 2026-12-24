using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using DunGen.Graph;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor test: describes every Dungeon Flow (start / goal tile sets, lines and their branch settings, tile injection
/// rules) and the tile sets they use (tiles with main / branch weights).
/// Create Library/PrisonDecor/flow_probe_request.txt. Report: Library/PrisonDecor/flow_probe.txt
/// </summary>
public static class FlowProbe
{
    private const string Request = "Library/PrisonDecor/flow_probe_request.txt";
    private const string Report = "Library/PrisonDecor/flow_probe.txt";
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
            File.WriteAllText(Report, Describe());
        };
    }

    private static string Describe()
    {
        var log = new StringBuilder();
        foreach (string guid in AssetDatabase.FindAssets("t:DungeonFlow", new[] { "Assets/012-MyDungenAsset" }))
        {
            var flow = AssetDatabase.LoadAssetAtPath<DungeonFlow>(AssetDatabase.GUIDToAssetPath(guid));
            if (flow == null) { continue; }
            log.AppendLine($"== {flow.name}  length {flow.Length.Min}-{flow.Length.Max}  branchMode {flow.BranchMode}  globalBranches {flow.BranchCount.Min}-{flow.BranchCount.Max}");
            foreach (GraphNode n in flow.Nodes)
            {
                log.AppendLine($"  node {n.NodeType} '{n.Label}' at {n.Position:0.##}: {Sets(n.TileSets)}");
            }
            foreach (GraphLine l in flow.Lines)
            {
                foreach (DungeonArchetype a in l.DungeonArchetypes)
                {
                    if (a == null) { continue; }
                    log.AppendLine($"  line {l.Position:0.##}+{l.Length:0.##} archetype {a.name}: branches {a.BranchCount.Min}-{a.BranchCount.Max}, branch depth {a.BranchingDepth.Min}-{a.BranchingDepth.Max}," +
                                   $" tiles {Sets(a.TileSets)}, branch caps {Sets(a.BranchCapTileSets)} ({a.BranchCapType})");
                }
            }
            foreach (TileInjectionRule r in flow.TileInjectionRules)
            {
                log.AppendLine($"  inject {(r.TileSet != null ? r.TileSet.name : "none")}: main {r.CanAppearOnMainPath} branch {r.CanAppearOnBranchPath} required {r.IsRequired}" +
                               $" path {r.NormalizedPathDepth.Min}-{r.NormalizedPathDepth.Max} branchDepth {r.NormalizedBranchDepth.Min}-{r.NormalizedBranchDepth.Max}");
            }
            log.AppendLine();
        }
        return log.ToString();
    }

    private static string Sets(System.Collections.Generic.IEnumerable<TileSet> sets)
    {
        if (sets == null) { return "-"; }
        return string.Join("; ", sets.Where(s => s != null).Select(s =>
            s.name + " [" + string.Join(", ", s.Tiles.Entries.Where(w => w != null && w.Value != null)
                .Select(w => $"{w.Value.name} m{w.MainPathWeight:0.##}/b{w.BranchPathWeight:0.##}")
                .Concat(s.TileWeights.Weights.Where(w => w != null && w.Value != null)
                .Select(w => $"{w.Value.name} m{w.MainPathWeight:0.##}/b{w.BranchPathWeight:0.##} (old)"))) + "]"));
    }
}
