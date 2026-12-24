using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Read-only check of the enemy drop links in the Ladder / Ledge rooms: bakes a test NavMesh for each room
/// (same settings as the dungeon: render meshes, layers of the RoguelikeScene surface) and tests whether every
/// link's ends sit on the NavMesh and whether a path from the floor to the top (and back) goes through it.
/// Report: Library/PrisonDecor/enemy_drop_probe.txt
/// </summary>
public static class EnemyDropLinkProbe
{
    private const string AutoKey = "EnemyDropLinkProbe_v3";
    private const int LayerMask = 1472; // RoguelikeScene NavMeshSurface
    private static readonly int[] AgentTypes = { 0, -1372625422 };
    private static readonly string[] Rooms =
    {
        "Assets/012-MyDungenAsset/Room/Prison/Ladder Room (Prison).prefab",
        "Assets/012-MyDungenAsset/Room/Prison/Ledge Room (Prison).prefab",
        "Assets/012-MyDungenAsset/Room/Courtyard/Ladder Room (Courtyard).prefab",
        "Assets/012-MyDungenAsset/Room/Courtyard/Ledge Room (Courtyard).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Ladder Room (Castle).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Ledge Room (Castle).prefab",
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

    [MenuItem("Tools/Climbing/Probe Enemy Drop Links")]
    public static void Run()
    {
        var log = new StringBuilder();
        foreach (string path in Rooms)
        {
            if (!File.Exists(path)) { log.AppendLine("missing " + path); continue; }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try { Probe(root, Path.GetFileNameWithoutExtension(path), log); }
            catch (System.Exception e) { log.AppendLine("  ERROR " + e); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/enemy_drop_probe.txt", log.ToString());
        Debug.Log("[DropProbe] Done. Report: Library/PrisonDecor/enemy_drop_probe.txt");
    }

    private static void Probe(GameObject root, string name, StringBuilder log)
    {
        log.AppendLine("== " + name);
        Vector3 offset = new Vector3(20000f, 0f, 20000f);
        Matrix4x4 shift = Matrix4x4.Translate(offset);

        // Sources by hand (CollectSources doesn't see prefab preview scenes); same rules as the dungeon surface
        var ignored = new List<Transform>();
        foreach (NavMeshModifier m in root.GetComponentsInChildren<NavMeshModifier>(true)) { if (m.ignoreFromBuild) { ignored.Add(m.transform); } }
        var sources = new List<NavMeshBuildSource>();
        var walkMeshes = new List<string>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null || (LayerMask & (1 << mf.gameObject.layer)) == 0) { continue; }
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) { continue; }
            if (ignored.Exists(t => mf.transform.IsChildOf(t))) { continue; }
            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mf.sharedMesh, transform = shift * mf.transform.localToWorldMatrix, area = 0 });
        }
        log.AppendLine($"  sources: {sources.Count}");

        Bounds b = new Bounds(offset, Vector3.one);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) { Bounds rb = r.bounds; rb.center += offset; b.Encapsulate(rb); }
        b.Expand(2f);
        EnemyDropLink[] links = root.GetComponentsInChildren<EnemyDropLink>(true);
        log.AppendLine($"  drop links: {links.Length}");

        foreach (int agentType in AgentTypes)
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(agentType);
            log.AppendLine($"  -- agent {NavMesh.GetSettingsNameFromID(agentType)} (radius {settings.agentRadius}, climb {settings.agentClimb}, height {settings.agentHeight})");
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, b, Vector3.zero, Quaternion.identity);
            NavMeshDataInstance inst = NavMesh.AddNavMeshData(data);
            var linkInsts = new List<NavMeshLinkInstance>();
            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            try
            {
                foreach (EnemyDropLink d in links)
                {
                    if (d.start == null || d.end == null) { log.AppendLine($"    {d.name}: start/end missing"); continue; }
                    Vector3 s = d.start.position + offset, e = d.end.position + offset;
                    log.AppendLine($"    {d.name} ({d.kind}, width {d.width}, ladder {(d.ladder != null ? d.ladder.name : "none")}, active {d.gameObject.activeInHierarchy}/{d.enabled})");
                    log.AppendLine($"      start local {(s - offset):F2}  {Sample(s, filter)}  {Below(s, filter, offset)}");
                    log.AppendLine($"      end   local {(e - offset):F2}  {Sample(e, filter)}  {Below(e, filter, offset)}");

                    // Without links: are floor and top already joined?
                    log.AppendLine($"      no link  floor->top: {PathInfo(e, s, filter, offset)}");

                    Vector3 ss = EnemyDropLink.SnapEnd(s, e, agentType), es = EnemyDropLink.SnapEnd(e, s, agentType);
                    log.AppendLine($"      snapped start {(ss - offset):F2}, end {(es - offset):F2}");
                    s = ss; e = es;
                    var down = new NavMeshLinkData { startPosition = s, endPosition = e, width = d.width, agentTypeID = agentType, bidirectional = false, costModifier = -1, area = 0 };
                    var up = new NavMeshLinkData { startPosition = e, endPosition = s, width = d.width, agentTypeID = agentType, bidirectional = false, costModifier = -1, area = 0 };
                    NavMeshLinkInstance li1 = NavMesh.AddLink(down), li2 = NavMesh.AddLink(up);
                    linkInsts.Add(li1); linkInsts.Add(li2);
                    log.AppendLine($"      links added: {li1.valid}/{li2.valid}");
                    log.AppendLine($"      with links floor->top: {PathInfo(e, s, filter, offset)}");
                    log.AppendLine($"      with links top->floor: {PathInfo(s, e, filter, offset)}");
                    NavMesh.RemoveLink(li1); NavMesh.RemoveLink(li2);
                }
            }
            finally
            {
                foreach (NavMeshLinkInstance l in linkInsts) { NavMesh.RemoveLink(l); }
                NavMesh.RemoveNavMeshData(inst);
                Object.DestroyImmediate(data);
            }
        }
        // Layers of the walkable bits
        var layers = new Dictionary<string, int>();
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            string k = LayerMaskName(r.gameObject.layer);
            layers[k] = layers.TryGetValue(k, out int n) ? n + 1 : 1;
        }
        log.Append("  renderer layers:");
        foreach (var kv in layers) { log.Append($" {kv.Key}={kv.Value}"); }
        log.AppendLine();
    }

    private static string LayerMaskName(int layer)
    {
        string n = UnityEngine.LayerMask.LayerToName(layer);
        bool inMask = (LayerMask & (1 << layer)) != 0;
        return $"{(string.IsNullOrEmpty(n) ? layer.ToString() : n)}{(inMask ? "" : "(not baked)")}";
    }

    // Nearest NavMesh straight below / around within 0.5 m sideways, to see what a link end could connect to
    private static string Below(Vector3 p, NavMeshQueryFilter f, Vector3 offset)
    {
        if (NavMesh.SamplePosition(p, out NavMeshHit h, 5f, f)) { return $"nearest navmesh at {(h.position - offset):F2}"; }
        return "none within 5 m";
    }

    private static string Sample(Vector3 p, NavMeshQueryFilter f)
    {
        if (NavMesh.SamplePosition(p, out NavMeshHit h, 2f, f)) { return $"navmesh {h.distance:F2} away (at y {h.position.y:F2})"; }
        return "NO NAVMESH within 2 m";
    }

    private static string PathInfo(Vector3 a, Vector3 bPos, NavMeshQueryFilter f, Vector3 offset)
    {
        if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 2f, f)) { return "from point off navmesh"; }
        if (!NavMesh.SamplePosition(bPos, out NavMeshHit hb, 2f, f)) { return "to point off navmesh"; }
        var path = new NavMeshPath();
        NavMesh.CalculatePath(ha.position, hb.position, f, path);
        var sb = new StringBuilder($"{path.status}, {path.corners.Length} corners");
        foreach (Vector3 c in path.corners) { sb.Append($" {(c - offset):F1}"); }
        return sb.ToString();
    }
}
