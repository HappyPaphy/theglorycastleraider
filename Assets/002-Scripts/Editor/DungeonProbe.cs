using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using DunGen.Generation;
using DunGen.Graph;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only test of loop corridors and route exits without playing: builds each floor's Dungeon Flow a few times
/// in a temporary scene (far from everything), runs LoopCorridors and the route-exit room search on it, bakes a
/// NavMesh like the game does, then throws it all away. Report: Library/PrisonDecor/dungeon_probe.txt.
/// Tools > Dungeon > Probe Loops And Route Exits, or write "runs=3 flow=Prison" (both optional) into
/// Library/PrisonDecor/dungeon_probe_request.txt.
/// </summary>
public static class DungeonProbe
{
    private const string Request = "Library/PrisonDecor/dungeon_probe_request.txt";
    private const string Report = "Library/PrisonDecor/dungeon_probe.txt";
    // Any file here = re-import changed scripts now (so a compile doesn't wait for the window to get focus)
    private const string RefreshRequest = "Library/PrisonDecor/refresh_request.txt";
    private const string ScenePath = "Assets/010-Scenes/RoguelikeScene.unity";
    private static readonly Vector3 Offset = new Vector3(3000f, 0f, 3000f);
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) { return; }
        if (File.Exists(RefreshRequest))
        {
            File.Delete(RefreshRequest);
            AssetDatabase.Refresh();
            return;
        }
        if (!File.Exists(Request)) { return; }
        string text = File.ReadAllText(Request);
        File.Delete(Request);
        int runs = 3, shots = 0;
        float stash = -1f;
        int walls = -1;
        string flow = null;
        foreach (string part in text.Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith("runs=") && int.TryParse(part.Substring(5), out int n)) { runs = Mathf.Clamp(n, 1, 20); }
            else if (part.StartsWith("flow=")) { flow = part.Substring(5); }
            else if (part.StartsWith("shots=") && int.TryParse(part.Substring(6), out int k)) { shots = Mathf.Clamp(k, 0, 8); }
            else if (part.StartsWith("stash=") && float.TryParse(part.Substring(6), System.Globalization.NumberStyles.Float,
                                                                 System.Globalization.CultureInfo.InvariantCulture, out float c)) { stash = c; }
            else if (part.StartsWith("walls=") && int.TryParse(part.Substring(6), out int w)) { walls = w; }
            else if (part == "asbuild=1") { LoopCorridorSettings.ActAsBuild = true; } // secret passages as in a build
        }
        // stash=1: every corridor tries for a stash (to photograph one); walls=0: no cracked walls.
        // The settings asset is put back afterwards.
        LoopCorridorSettings ls = LoopCorridorSettings.Current;
        float oldStash = ls != null ? ls.stashChance : 0f;
        bool oldWalls = ls != null && ls.hiddenEntrances;
        if (ls != null && stash >= 0f) { ls.stashChance = stash; }
        if (ls != null && walls >= 0) { ls.hiddenEntrances = walls != 0; }
        try { Run(runs, flow, shots); }
        finally
        {
            if (ls != null) { ls.stashChance = oldStash; ls.hiddenEntrances = oldWalls; }
            LoopCorridorSettings.ActAsBuild = false;
        }
    }

    [MenuItem("Tools/Dungeon/Probe Loops And Route Exits")]
    private static void RunFromMenu() { Run(3, null); }

    /// <param name="shots">How many loop corridors to photograph (Library/PrisonDecor/corridor_N.png).</param>
    public static void Run(int runs, string flowFilter, int shots = 0)
    {
        int shotCount = 0;
        var log = new StringBuilder();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, "running...");

        Scene game = SceneManager.GetSceneByPath(ScenePath);
        bool openedGame = false;
        if (!game.isLoaded)
        {
            game = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedGame = true;
        }
        RuntimeDungeon runtime = game.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RuntimeDungeon>(true)).FirstOrDefault();
        RoguelikeManager mgr = game.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoguelikeManager>(true)).FirstOrDefault();
        // The player's (Humanoid) surface, not the Brute's
        int humanoid = NavMesh.GetSettingsCount() > 0 ? NavMesh.GetSettingsByIndex(0).agentTypeID : 0;
        NavMeshSurface[] surfaces = game.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NavMeshSurface>(true)).ToArray();
        NavMeshSurface gameSurface = surfaces.FirstOrDefault(x => x.agentTypeID == humanoid) ?? surfaces.FirstOrDefault();
        if (runtime == null || mgr == null)
        {
            File.WriteAllText(Report, "!! RuntimeDungeon / RoguelikeManager not found in " + ScenePath);
            if (openedGame) { EditorSceneManager.CloseScene(game, true); }
            return;
        }

        var flows = new List<DungeonFlow>();
        for (int i = 0; mgr.FlowAt(i) != null; i++) { flows.Add(mgr.FlowAt(i)); }
        Vector3? start = null;
        Transform gameRoot = runtime.Root != null ? runtime.Root.transform : runtime.transform;
        if (mgr.PlayerStart != null) { start = mgr.PlayerStart.position - gameRoot.position; }
        DungeonGeneratorSettings source = runtime.Generator.Settings;
        log.AppendLine($"{flows.Count} floors, {runs} run(s) each; player start {(start.HasValue ? start.Value.ToString("F1") : "none")} from the dungeon root");
        log.AppendLine($"loops: {(LoopCorridorSettings.Current != null ? "settings found" : "!! no LoopCorridorSettings")}");
        log.AppendLine();

        Scene previous = SceneManager.GetActiveScene();
        Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        try
        {
            for (int f = 0; f < flows.Count; f++)
            {
                DungeonFlow flow = flows[f];
                if (!string.IsNullOrEmpty(flowFilter) && flow.name.IndexOf(flowFilter, System.StringComparison.OrdinalIgnoreCase) < 0) { continue; }
                log.AppendLine($"== floor {f + 1}: {flow.name} (Doorway Connection Chance {flow.DoorwayConnectionChance:0.##})");
                int totalLoops = 0;
                for (int r = 0; r < runs; r++)
                {
                    EditorUtility.DisplayProgressBar("Dungeon probe", $"{flow.name} run {r + 1}/{runs}", (f * runs + r) / (float)(flows.Count * runs));
                    var root = new GameObject("Probe Dungeon");
                    root.transform.position = Offset;
                    try
                    {
                        var gen = new DungeonGenerator(root);
                        Copy(source, gen.Settings);
                        gen.Settings.DungeonFlow = flow;
                        gen.Settings.GenerateAsynchronously = false;
                        gen.Settings.ShouldRandomizeSeed = true;
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        gen.Generate(FloorRoutes.MakeRequest(gen.Settings, f + 1 < flows.Count ? flows[f + 1] : null));
                        watch.Stop();
                        string build = $"built in {watch.ElapsedMilliseconds} ms, {(gen.GenerationStats != null ? gen.GenerationStats.TotalRetries : -1)} re-roll(s)";
                        if (gen.Status != GenerationStatus.Complete || gen.CurrentDungeon == null)
                        {
                            log.AppendLine($"  run {r + 1}: generation {gen.Status}");
                            continue;
                        }
                        Dungeon dungeon = gen.CurrentDungeon;
                        Physics.SyncTransforms();

                        LoopCorridors.Build(gen);
                        totalLoops += LoopCorridors.LastLoopCount;
                        log.AppendLine($"  run {r + 1}: {dungeon.AllTiles.Count()} rooms ({dungeon.BranchPathTiles.Count()} on side branches)");
                        log.AppendLine($"    loops: {LoopCorridors.LastLoopCount}. {LoopCorridors.LastReport.Replace("\n", "\n    ")}");
                        foreach (LoopCorridors.Built c in LoopCorridors.LastCorridors)
                        {
                            if (shots <= 0) { break; }
                            string file = $"Library/PrisonDecor/corridor_{++shotCount}.png";
                            Photograph(c, file);
                            log.AppendLine($"    photo {file}: {c.corridor.name}");
                            shots--;
                        }

                        NavMeshSurface surface = Bake(root, gameSurface);
                        TunnelChecks(log, root, surface, surfaces.FirstOrDefault(x => x.agentTypeID != humanoid));
                        log.AppendLine($"    route exit rooms ({build}): {FloorRoutes.Probe(dungeon)}");
                        if (r == 0 && start.HasValue) { Details(log, dungeon, start.Value + Offset); }
                        surface.RemoveData();
                    }
                    catch (System.Exception e)
                    {
                        log.AppendLine($"  run {r + 1}: !! {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
                    }
                    finally
                    {
                        Object.DestroyImmediate(root);
                    }
                }
                log.AppendLine($"  => {totalLoops} loop(s) in {runs} run(s)");
                log.AppendLine();
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (previous.IsValid() && previous.isLoaded) { SceneManager.SetActiveScene(previous); }
            EditorSceneManager.CloseScene(temp, true);
            if (openedGame) { EditorSceneManager.CloseScene(game, true); }
        }

        File.WriteAllText(Report, log.ToString());
        Debug.Log("[DungeonProbe] Done. Report: " + Report);
    }

    // ---- Photos of a loop corridor: 2x2 sheet (room A looking in, inside from A, room B looking in, floor plan) ----

    private const int ShotW = 960, ShotH = 540;

    private static void Photograph(LoopCorridors.Built c, string file)
    {
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        float oldScale = urp != null ? urp.renderScale : 1f;
        if (urp != null) { urp.renderScale = 1f; } // sharp, not the game's pixel look
        var camGo = new GameObject("Probe Camera");
        var lightGo = new GameObject("Probe Light");
        var rt = new RenderTexture(ShotW, ShotH, 24, RenderTextureFormat.ARGB32);
        var sheet = new Texture2D(ShotW * 2, ShotH * 2, TextureFormat.RGB24, false);
        try
        {
            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            Light light = lightGo.AddComponent<Light>();
            light.shadows = LightShadows.None;

            // A lamp at the eye (the probe scene has no player light)
            void Eye(Vector3 eye, Vector3 look, int x, int y)
            {
                cam.orthographic = false;
                cam.fieldOfView = 70f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 60f;
                camGo.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 3f;
                lightGo.transform.position = eye + Vector3.up * 0.2f;
                Shot(cam, rt, sheet, x, y);
            }
            Eye(c.a - c.outA * 1.8f + Vector3.up * 1.5f, c.a + c.outA * 2f + Vector3.up * 0.2f, 0, ShotH); // tilted down: the rubble at its foot
            Eye(c.a + c.outA * 0.6f + Vector3.up * 1.4f, c.a + c.outA * 4.6f + Vector3.up * 0.8f, ShotW, ShotH);
            Eye(c.b - c.outB * 1.8f + Vector3.up * 1.5f, c.b + c.outB * 2f + Vector3.up * 1.1f, 0, 0);

            // The stash in its niche, seen from along the corridor (own file)
            TunnelStash st = c.corridor.GetComponentInChildren<TunnelStash>();
            if (st != null)
            {
                var one = new Texture2D(ShotW, ShotH, TextureFormat.RGB24, false);
                Vector3 eye = st.transform.position + st.transform.forward * 0.95f + st.transform.right * 1.4f + Vector3.up * 1.3f;
                cam.orthographic = false;
                cam.fieldOfView = 70f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 60f;
                camGo.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(st.transform.position + Vector3.up * 0.3f - eye, Vector3.up));
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 3f;
                lightGo.transform.position = eye + Vector3.up * 0.2f;
                Shot(cam, rt, one, 0, 0);
                one.Apply();
                File.WriteAllBytes(file.Replace(".png", "_stash.png"), one.EncodeToPNG());
                Object.DestroyImmediate(one);
            }

            // Floor plan: looking straight down from under the ceilings (walls are cut away)
            Bounds b = c.corridor.GetComponent<MeshRenderer>().bounds;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(b.extents.z, b.extents.x * ShotH / (float)ShotW) + 3f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 4f;
            camGo.transform.SetPositionAndRotation(new Vector3(b.center.x, c.a.y + 1.6f, b.center.z), Quaternion.Euler(90f, 0f, 0f));
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(65f, 30f, 0f);
            Shot(cam, rt, sheet, ShotW, 0);

            sheet.Apply();
            File.WriteAllBytes(file, sheet.EncodeToPNG());
        }
        finally
        {
            if (urp != null) { urp.renderScale = oldScale; }
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(sheet);
        }
    }

    private static void Shot(Camera cam, RenderTexture rt, Texture2D sheet, int x, int y)
    {
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, ShotW, ShotH), x, y);
        RenderTexture.active = prev;
    }

    // ---- What blocks floor spots and doorway exits (first run of each floor) ----

    private static int Mask => LayerMask.GetMask("Default", "Obstacle", "Destructable");

    private static string Who(Collider c)
    {
        Tile tile = c.GetComponentInParent<Tile>();
        var parts = new List<string>();
        Transform t = c.transform;
        for (int i = 0; t != null && (tile == null || t != tile.transform) && i < 4; i++, t = t.parent) { parts.Insert(0, t.name); }
        string room = tile != null ? tile.name.Replace("(Clone)", "") : "no room";
        string door = c.GetComponentInParent<Doorway>() != null ? " [in doorway]" : "";
        return $"{room}/{string.Join("/", parts)} ({LayerMask.LayerToName(c.gameObject.layer)}, {c.GetType().Name} {c.bounds.size.x:0.#}x{c.bounds.size.y:0.#}x{c.bounds.size.z:0.#}){door}";
    }

    private static string Hits(Vector3 o, Vector3 dir, float max)
    {
        RaycastHit[] hs = Physics.RaycastAll(o, dir, max, Mask, QueryTriggerInteraction.Ignore);
        if (hs.Length == 0) { return "nothing"; }
        System.Array.Sort(hs, (a, b) => a.distance.CompareTo(b.distance));
        return string.Join("; ", hs.Take(3).Select(h => $"{h.distance:0.00} m {Who(h.collider)}"));
    }

    private static void Details(StringBuilder log, Dungeon dungeon, Vector3 start)
    {
        var filter = new NavMeshQueryFilter { areaMask = NavMesh.AllAreas, agentTypeID = NavMesh.GetSettingsCount() > 0 ? NavMesh.GetSettingsByIndex(0).agentTypeID : 0 };
        bool sOk = NavMesh.SamplePosition(start, out NavMeshHit sh, 3f, filter);
        log.AppendLine($"    DETAIL start {start - Offset:F2} -> navmesh {(sOk ? (sh.position - Offset).ToString("F2") : "none")}");
        var path = new NavMeshPath();

        // Floor spots: what the clear-box hits
        var counts = new Dictionary<string, int>();
        int shown = 0, boxes = 0, empty = 0;
        foreach (Tile t in dungeon.BranchPathTiles)
        {
            if (t == null || DungeonSpots.IsSpecialRoom(t)) { continue; }
            Bounds b = t.Bounds;
            Vector3 c = b.center;
            float probe = b.min.y + 0.6f;
            for (int k = 0; k < 9; k++)
            {
                var p = new Vector3(c.x + (k % 3 - 1) * 2f, probe, c.z + (k / 3 - 1) * 2f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.6f, filter)) { continue; }
                Vector3 q = hit.position;
                Collider[] cs = Physics.OverlapBox(q + Vector3.up * 1.05f, new Vector3(0.9f, 0.85f, 0.9f), Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);
                boxes++;
                if (cs.Length == 0) { empty++; }
                foreach (string w in cs.Select(Who).Distinct()) { counts[w] = counts.TryGetValue(w, out int n) ? n + 1 : 1; }
                if (k == 4 && shown < 5)
                {
                    shown++;
                    string ps = "no start";
                    if (sOk)
                    {
                        NavMesh.CalculatePath(sh.position, q, filter, path);
                        ps = path.status + (path.corners.Length > 0 ? $", ends {(path.corners[path.corners.Length - 1] - Offset):F1}" : "");
                    }
                    log.AppendLine($"      room {t.name.Replace("(Clone)", "")}: bounds y {b.min.y - Offset.y:0.00}..{b.max.y - Offset.y:0.00}, centre navmesh {(q - Offset):F2} (asked {(p - Offset):F2}); floor ray: {Hits(q + Vector3.up * 0.5f, Vector3.down, 1.5f)}");
                    log.AppendLine($"        box hits: {(cs.Length == 0 ? "none" : string.Join(" | ", cs.Take(4).Select(Who)))}; path from start: {ps}");
                }
            }
        }
        log.AppendLine($"      clear-boxes tested {boxes}, empty {empty}. Most common blockers:");
        foreach (var kv in counts.OrderByDescending(kv => kv.Value).Take(10)) { log.AppendLine($"        {kv.Value} x {kv.Key}"); }

        Tile[] tiles = dungeon.AllTiles.ToArray();

        // Room-to-room doorways: does the NavMesh go through them?
        int tested = 0, crossed = 0, shownD = 0;
        var seen = new HashSet<Doorway>();
        foreach (Tile t in tiles)
        {
            foreach (Doorway d in t.UsedDoorways)
            {
                if (d == null || d.ConnectedDoorway == null || seen.Contains(d)) { continue; }
                seen.Add(d); seen.Add(d.ConnectedDoorway);
                Vector3 f = d.transform.forward; f.y = 0f; f.Normalize();
                Vector3 p = d.transform.position;
                bool ia = NavMesh.SamplePosition(p - f * 0.8f + Vector3.up * 0.3f, out NavMeshHit ha, 0.6f, filter);
                bool ib = NavMesh.SamplePosition(p + f * 0.8f + Vector3.up * 0.3f, out NavMeshHit hb, 0.6f, filter);
                tested++;
                bool ok = ia && ib && NavMesh.CalculatePath(ha.position, hb.position, filter, path) && path.status == NavMeshPathStatus.PathComplete;
                if (ok) { crossed++; continue; }
                if (shownD >= 4) { continue; }
                shownD++;
                int all = Mask | LayerMask.GetMask("Player", "Enemy");
                Collider[] cs = Physics.OverlapBox(p + Vector3.up * 0.9f, new Vector3(0.6f, 0.8f, 0.6f), Quaternion.identity, all, QueryTriggerInteraction.Ignore);
                string door = d.UsedDoorPrefabInstance != null ? d.UsedDoorPrefabInstance.name : (d.ConnectedDoorway.UsedDoorPrefabInstance != null ? d.ConnectedDoorway.UsedDoorPrefabInstance.name : "none");
                string conn = string.Join(",", d.ConnectorSceneObjects.Concat(d.ConnectedDoorway.ConnectorSceneObjects).Where(x => x != null && x.activeInHierarchy).Select(x => x.name));
                log.AppendLine($"      NOT CROSSED {t.name.Replace("(Clone)", "")}/{d.name} <-> {d.ConnectedDoorway.Tile.name.Replace("(Clone)", "")} at {(p - Offset):F2}: navmesh in {ia} out {ib}, path {(ia && ib ? path.status.ToString() : "-")}; door prefab {door}; connectors on [{conn}]");
                log.AppendLine($"        in the opening: {(cs.Length == 0 ? "nothing" : string.Join(" | ", cs.Take(6).Select(Who)))}; floor: {Hits(p + Vector3.up * 0.5f, Vector3.down, 1.5f)}");
            }
        }
        log.AppendLine($"      room-to-room doorways the NavMesh crosses: {crossed}/{tested}");

        // Dead-end doorways: what the measuring rays and the exit box hit
        shown = 0;
        foreach (Tile t in tiles)
        {
            if (t == null || DungeonSpots.IsSpecialRoom(t)) { continue; }
            foreach (Doorway d in t.UnusedDoorways)
            {
                if (d == null || shown >= 6) { continue; }
                shown++;
                Vector3 f = d.transform.forward; f.y = 0f; f.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, f);
                Vector3 p = d.transform.position;
                string blockers = string.Join(",", d.BlockerSceneObjects.Where(x => x != null).Select(x => x.name + (x.activeInHierarchy ? "" : "(off)")));
                log.AppendLine($"      doorway {t.name.Replace("(Clone)", "")}/{d.name} at {(p - Offset):F2} facing {f:F1}, blockers [{blockers}], socket {(d.Socket != null ? d.Socket.name + " " + d.Socket.Size : "none")}");
                log.AppendLine($"        down: {Hits(p + Vector3.up * 0.5f - f * 0.3f, Vector3.down, 2f)}");
                Vector3 o = p + Vector3.up * 1f - f * 0.15f;
                log.AppendLine($"        right: {Hits(o, right, 5f)}");
                log.AppendLine($"        left: {Hits(o, -right, 5f)}");
                log.AppendLine($"        up: {Hits(p + Vector3.up * 0.3f - f * 0.15f, Vector3.up, 8f)}");
                Vector3 ec = p + f * 2.65f + Vector3.up * 2.2f;
                var ebox = new Bounds(ec, new Vector3(4.7f, 4.1f, 4.7f));
                Collider[] cs = Physics.OverlapBox(ec, ebox.extents, Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);
                string rooms = string.Join(", ", tiles.Where(x => x != t && x.Bounds.Intersects(ebox)).Select(x => x.name.Replace("(Clone)", "")));
                log.AppendLine($"        exit box rooms: [{rooms}]; hits: {(cs.Length == 0 ? "none" : string.Join(" | ", cs.Take(5).Select(Who)))}");
            }
        }
    }

    private static void Copy(DungeonGeneratorSettings from, DungeonGeneratorSettings to)
    {
        to.PipelineOverride = from.PipelineOverride;
        to.MaxAttemptCount = from.MaxAttemptCount;
        to.UseMaximumPairingAttempts = from.UseMaximumPairingAttempts;
        to.MaxPairingAttempts = from.MaxPairingAttempts;
        to.UpDirection = from.UpDirection;
        to.OverrideRepeatMode = from.OverrideRepeatMode;
        to.RepeatMode = from.RepeatMode;
        to.OverrideAllowTileRotation = from.OverrideAllowTileRotation;
        to.AllowTileRotation = from.AllowTileRotation;
        to.LengthMultiplier = from.LengthMultiplier;
        to.TriggerPlacement = from.TriggerPlacement;
        to.TileTriggerLayer = from.TileTriggerLayer;
        to.RestrictDungeonToBounds = from.RestrictDungeonToBounds;
        to.TilePlacementBounds = from.TilePlacementBounds;
        to.CollisionSettings = from.CollisionSettings;
    }

    // The player's NavMesh, baked like RoguelikeManager does (only from the probe's own objects)
    // Loop tunnels: walkable for the Humanoid agent from room to room (cracked walls aren't in the bake; in game they
    // carve it until broken), not walkable for the big agent; what each one holds
    private static void TunnelChecks(StringBuilder log, GameObject root, NavMeshSurface humanoid, NavMeshSurface largeLike)
    {
        if (LoopCorridors.LastCorridors.Count == 0) { return; }
        var hf = new NavMeshQueryFilter { agentTypeID = humanoid.agentTypeID, areaMask = NavMesh.AllAreas };
        var mids = new List<Vector3>();
        int walkable = 0;
        foreach (LoopCorridors.Built c in LoopCorridors.LastCorridors)
        {
            var sb = new StringBuilder("    tunnel " + c.corridor.name.Replace("Loop Corridor ", "") + ": ");
            bool okA = NavMesh.SamplePosition(c.a - c.outA * 0.8f + Vector3.up * 0.3f, out NavMeshHit ha, 0.8f, hf);
            bool okB = NavMesh.SamplePosition(c.b - c.outB * 0.8f + Vector3.up * 0.3f, out NavMeshHit hb, 0.8f, hf);
            if (okA && okB)
            {
                var path = new NavMeshPath();
                NavMesh.CalculatePath(ha.position, hb.position, hf, path);
                sb.Append($"sealed, room A -> room B: {path.status}");
            }
            else { sb.Append($"NavMesh by doorway A {okA}, B {okB}"); }

            LoopTunnel t = c.corridor.GetComponent<LoopTunnel>();
            Vector3 mid = t != null && t.volumes.Length > 0 ? t.volumes[t.volumes.Length / 2].center : c.a;
            mid.y = c.a.y;
            mids.Add(mid);

            // Where it breaks: room -> middle, middle -> room, and a strip of NavMesh across each doorway (# = NavMesh)
            if (NavMesh.SamplePosition(mid + Vector3.up * 0.3f, out NavMeshHit hm, 0.8f, hf))
            {
                var p1 = new NavMeshPath();
                var p2 = new NavMeshPath();
                if (okA) { NavMesh.CalculatePath(ha.position, hm.position, hf, p1); }
                if (okB) { NavMesh.CalculatePath(hm.position, hb.position, hf, p2); }
                sb.Append($" (A -> middle {(okA ? p1.status.ToString() : "-")}, middle -> B {(okB ? p2.status.ToString() : "-")})");
            }
            else { sb.Append(" (no NavMesh in the middle)"); }
            sb.Append(" A[" + Strip(c.a, c.outA, hf) + "] B[" + Strip(c.b, c.outB, hf) + "]");
            if (mids.Count == 1) { sb.Append("\n      under doorway A: " + Under(c.a, c.outA)); }
            int walls = 0;
            foreach (HiddenPassageWall w in c.corridor.transform.parent.GetComponentsInChildren<HiddenPassageWall>(true))
            {
                if (Vector3.Distance(w.transform.position, c.a) < 1f || Vector3.Distance(w.transform.position, c.b) < 1f) { walls++; }
            }
            sb.Append($"; cracked walls {walls}");
            TunnelStash st = c.corridor.GetComponentInChildren<TunnelStash>();
            if (st != null) { sb.Append($"; stash {st.emeralds} emeralds, {st.coins} gold{(st.key != null ? ", " + st.key.displayName : "")}"); }
            int items = c.corridor.GetComponentsInChildren<Fracture>(true).Length;
            if (items > 0) { sb.Append($"; item box x{items}"); }
            if (t != null && t.ambushPrefab != null) { sb.Append($"; ambush {t.ambushPrefab.name}"); }
            int lights = c.corridor.GetComponentsInChildren<Light>(true).Length;
            Bounds cb = c.corridor.GetComponent<MeshRenderer>() != null ? c.corridor.GetComponent<MeshRenderer>().bounds : new Bounds();
            sb.Append($"; lights {lights} over {Mathf.Max(cb.size.x, cb.size.z):0.#} m");
            string wa = Walk(c.a, c.outA), wb = Walk(c.b, c.outB);
            if (wa == "clear" && wb == "clear") { walkable++; }
            sb.Append($"; walk-through A {wa}, B {wb}");
            log.AppendLine(sb.ToString());
        }
        log.AppendLine($"    walk-through (physics, cracked walls and breakables ignored): {walkable} of {LoopCorridors.LastCorridors.Count} tunnel(s) open at both ends");
        // Broken open: the walls' carving switched off (rebaked the same way). Should join the rooms through the tunnel.
        var obstacles = new List<NavMeshObstacle>();
        foreach (HiddenPassageWall w in root.GetComponentsInChildren<HiddenPassageWall>(true))
        {
            NavMeshObstacle o = w.GetComponent<NavMeshObstacle>();
            if (o != null && o.enabled) { o.enabled = false; obstacles.Add(o); }
        }
        if (obstacles.Count > 0)
        {
            humanoid.RemoveData();
            NavMeshSurface open = Bake(root, humanoid);
            int joined = 0;
            var strips = new List<string>();
            var gaps = new List<string>();
            foreach (LoopCorridors.Built c in LoopCorridors.LastCorridors)
            {
                if (NavMesh.SamplePosition(c.a - c.outA * 0.8f + Vector3.up * 0.3f, out NavMeshHit ha, 0.8f, hf) &&
                    NavMesh.SamplePosition(c.b - c.outB * 0.8f + Vector3.up * 0.3f, out NavMeshHit hb, 0.8f, hf))
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(ha.position, hb.position, hf, path);
                    if (path.status == NavMeshPathStatus.PathComplete) { joined++; }
                }
                string sa = Strip(c.a, c.outA, hf), sbs = Strip(c.b, c.outB, hf);
                strips.Add("A[" + sa + "] B[" + sbs + "]");
                if (sa.Contains(".")) { gaps.Add("      gap at A " + c.corridor.name + ": " + Near(root, c.a, c.outA) + "\n        under: " + Under(c.a, c.outA)); }
                if (sbs.Contains(".")) { gaps.Add("      gap at B " + c.corridor.name + ": " + Near(root, c.b, c.outB) + "\n        under: " + Under(c.b, c.outB)); }
            }
            log.AppendLine($"    walls broken (carving off): room A -> room B through {joined} of {LoopCorridors.LastCorridors.Count} tunnel(s) " + string.Join(" ", strips));
            foreach (string g in gaps) { log.AppendLine(g); }
            open.RemoveData();
            Object.DestroyImmediate(open);
            foreach (NavMeshObstacle o in obstacles) { o.enabled = true; }
            humanoid.AddData();
        }

        if (largeLike == null) { return; }
        NavMeshSurface large = Bake(root, largeLike);
        var lf = new NavMeshQueryFilter { agentTypeID = large.agentTypeID, areaMask = NavMesh.AllAreas };
        int inside = 0;
        foreach (Vector3 m in mids)
        {
            if (NavMesh.SamplePosition(m + Vector3.up * 0.3f, out NavMeshHit h, 0.5f, lf) && Mathf.Abs(h.position.y - m.y) < 0.4f) { inside++; }
        }
        log.AppendLine($"    big agent ({NavMesh.GetSettingsNameFromID(large.agentTypeID)}): NavMesh inside {inside} of {mids.Count} tunnel(s)");
        large.RemoveData();
        Object.DestroyImmediate(large);
    }

    // Can a body walk from the tunnel into the room? Rays at knee, chest and head height (and 0.25 m to each side)
    // from 1 m inside the tunnel to 1 m inside the room; the cracked walls (broken by the player) and breakables don't count.
    private static string Walk(Vector3 door, Vector3 dirOut)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dirOut);
        var blocked = new SortedDictionary<string, int>();
        int rays = 0;
        foreach (float s in new[] { -0.25f, 0f, 0.25f })
        {
            foreach (float h in new[] { 0.4f, 1.0f, 1.5f })
            {
                rays++;
                Vector3 o = door + dirOut * 1.0f + side * s + Vector3.up * h;
                RaycastHit[] hits = Physics.RaycastAll(o, -dirOut, 2.0f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                foreach (RaycastHit hit in hits)
                {
                    Collider c = hit.collider;
                    if (c.GetComponentInParent<HiddenPassageWall>() != null || c.GetComponentInParent<Fracture>() != null
                        || c.GetComponentInParent<EnemyEntity>() != null || c.gameObject.layer == 6
                        || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) { continue; }
                    string path = c.name;
                    Transform p = c.transform.parent;
                    for (int i = 0; i < 2 && p != null; i++, p = p.parent) { path = p.name + "/" + path; }
                    string key = $"{path} [{LayerMask.LayerToName(c.gameObject.layer)}] at {1.0f - hit.distance:+0.00;-0.00}";
                    blocked[key] = blocked.TryGetValue(key, out int n) ? n + 1 : 1;
                    break;
                }
            }
        }
        if (blocked.Count == 0) { return "clear"; }
        int total = blocked.Values.Sum();
        return $"BLOCKED {total}/{rays} by " + string.Join(", ", blocked.Select(kv => kv.Key));
    }

    // NavMesh along the doorway's centre line, from 1 m inside the room to 1.2 m into the tunnel (| = the doorway plane)
    private static string Strip(Vector3 door, Vector3 dirOut, NavMeshQueryFilter f)
    {
        var sb = new StringBuilder();
        for (int i = -5; i <= 6; i++)
        {
            if (i == 0) { sb.Append('|'); }
            Vector3 p = door + dirOut * (i * 0.2f);
            bool on = NavMesh.SamplePosition(p + Vector3.up * 0.2f, out NavMeshHit h, 0.4f, f) &&
                      Vector2.Distance(new Vector2(h.position.x, h.position.z), new Vector2(p.x, p.z)) < 0.12f;
            sb.Append(on ? '#' : '.');
        }
        return sb.ToString();
    }

    // Baked meshes (layer in the bake, no NavMeshObstacle) whose bounds reach into the doorway, up to head height
    private static string Near(GameObject root, Vector3 door, Vector3 dirOut)
    {
        Vector3 side = new Vector3(Mathf.Abs(dirOut.z), 0f, Mathf.Abs(dirOut.x));
        Vector3 along = new Vector3(Mathf.Abs(dirOut.x), 0f, Mathf.Abs(dirOut.z));
        var box = new Bounds(door - dirOut * 0.25f + Vector3.up * 0.95f, along * 0.9f + side * 0.9f + Vector3.up * 1.7f);
        var sb = new StringBuilder();
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (((1472 >> r.gameObject.layer) & 1) == 0 || r.GetComponent<NavMeshObstacle>() != null) { continue; }
            if (r.GetComponentInParent<NavMeshObstacle>() != null && r.GetComponentInParent<NavMeshModifier>() != null) { continue; }
            Bounds b = r.bounds;
            if (!b.Intersects(box)) { continue; }
            Vector3 lo = b.min - door, hi = b.max - door;
            sb.Append($"{r.name} (in {r.transform.parent?.name}) [{LayerMask.LayerToName(r.gameObject.layer)}] " +
                      $"out {Vector3.Dot(lo, dirOut):0.00}..{Vector3.Dot(hi, dirOut):0.00} side {Vector3.Dot(lo, side):0.00}..{Vector3.Dot(hi, side):0.00} y {lo.y:0.00}..{hi.y:0.00}; ");
        }
        return sb.Length > 0 ? sb.ToString() : "no baked mesh in the doorway";
    }

    // What's under (floor) and around (knee height) the doorway's centre line: object, layer, baked or not
    private static string Under(Vector3 door, Vector3 dirOut)
    {
        var sb = new StringBuilder();
        foreach (float d in new[] { -0.5f, -0.3f, -0.15f, 0f, 0.15f })
        {
            Vector3 p = door + dirOut * d;
            sb.Append($"{d:+0.00;-0.00}: ");
            RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            if (hits.Length == 0) { sb.Append("nothing"); }
            for (int i = 0; i < hits.Length && i < 3; i++)
            {
                Collider c = hits[i].collider;
                bool baked = ((1472 >> c.gameObject.layer) & 1) != 0 && c.GetComponent<MeshRenderer>() != null && c.GetComponent<NavMeshObstacle>() == null;
                sb.Append($"{c.name}[{LayerMask.LayerToName(c.gameObject.layer)}{(baked ? ",baked" : "")}] y{hits[i].point.y - door.y:+0.00;-0.00} ");
            }
            sb.Append("; ");
        }
        return sb.ToString();
    }

    private static NavMeshSurface Bake(GameObject root, NavMeshSurface like)
    {
        NavMeshSurface s = root.AddComponent<NavMeshSurface>();
        s.collectObjects = CollectObjects.Children;
        if (like != null)
        {
            s.agentTypeID = like.agentTypeID;
            s.layerMask = like.layerMask;
            s.useGeometry = like.useGeometry;
            s.defaultArea = like.defaultArea;
            s.overrideVoxelSize = like.overrideVoxelSize;
            s.voxelSize = like.voxelSize;
            s.overrideTileSize = like.overrideTileSize;
            s.tileSize = like.tileSize;
            s.minRegionArea = like.minRegionArea;
        }
        else
        {
            s.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;
            s.layerMask = 1472;
            s.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        }
        s.BuildNavMesh();
        return s;
    }
}
