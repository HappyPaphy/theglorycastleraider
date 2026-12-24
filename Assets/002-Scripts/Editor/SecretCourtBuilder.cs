using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using DunGen.Weighting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

/// <summary>
/// Wall Run Passages: a narrow, long dead-end room you can only get through with Wall Run.
///   x -2..2 (one 4 m cell, about 3.7 m inside), z -2..18 (five cells, 20 m). Entrance door at the south end.
///   z -2..3   entrance floor
///   z  3..13  a 10 m pit, 2.5 m deep (too far to jump: a sprint jump carries about 7.8 m) - both side walls are
///             marked WallRunSurface with a glowing hint stripe; a ramp on the east side of the pit leads back up
///             to the entrance, so falling in only costs time
///   z 13..18  the hidden area on the far side, with a Secret Cache
/// Two rows of Small Wall (1) (about 5.8 m tall); Prison has a ceiling at 5.9 m, the Maze Yard is open to the sky.
/// Doors: the south door is the only entrance (you always arrive on the pit side) and a north door behind the
/// hidden area is the only exit, so the passage starts a side branch: the rooms after it are only reachable
/// with Wall Run. It is used only as the FIRST room of side branches (the biome archetype's Branch Start Tile Sets,
/// "As Well As" the normal rooms) and never on the main path, so the exit and the boss are never behind the pit.
/// v2 replaced the earlier "Secret Court" rooms.
/// Tools > Secrets > Build Wall Run Passages. Report: Library/PrisonDecor/secret_passages.txt
/// </summary>
public static class SecretCourtBuilder
{
    private const string AutoKey = "SecretCourtBuilder_v6"; // v6: 2.4 m wide, one wall row high (ceiling ~2.7 m)
    private const string WallPath = "Assets/012-MyDungenAsset/Wall/Small Wall (1).prefab";
    private const string ReferenceRoom = "Assets/012-MyDungenAsset/Room/Prison/Small Room (1).prefab";
    private const string Mats = "Assets/006-Materials/";
    private const string HintMatPath = "Assets/003-Prefabs/Secrets/WallRunHint.mat";
    private const string CacheMatPath = "Assets/003-Prefabs/Secrets/SecretCache.mat";
    private const float BranchStartWeight = 2f; // vs about 15 normal rooms at weight 1: roughly 1 branch in 8

    private const float Cell = 4f;
    private const float Storey = 2.48f;
    private const float Slab = 0.18f;
    private const float FloorTop = 0.09f;
    private const float WallTop = Storey + FloorTop;            // one Small Wall row high (about 2.57 m)
    private const float CeilingY = WallTop + Slab * 0.5f;       // ceiling slab right on top of the walls
    private const int Length = 5;              // cells along z
    private const float PitStart = 3f, PitEnd = 13f, PitDepth = 2.5f;
    private const float Inner = 1.2f;          // inside half-width: 2.4 m wide passage (side wall faces at x = +-1.2)
    private const float SideWallThick = 0.3f;

    private enum Dir { E, N, W, S }
    private static readonly Dictionary<Dir, Vector2Int> Step = new Dictionary<Dir, Vector2Int>
    {
        { Dir.E, new Vector2Int(1, 0) }, { Dir.N, new Vector2Int(0, 1) }, { Dir.W, new Vector2Int(-1, 0) }, { Dir.S, new Vector2Int(0, -1) },
    };
    private static readonly Dictionary<Dir, float> WallYaw = new Dictionary<Dir, float>
    {
        { Dir.E, 0f }, { Dir.S, 90f }, { Dir.W, 180f }, { Dir.N, 270f },
    };

    private class Biome
    {
        public string room, oldRoom, folder, tileSet, branchSet, archetype, wallMat, floorMat;
        public bool ceiling;
    }

    private static readonly Biome[] Biomes =
    {
        new Biome { room = "Wall Run Passage (Prison)", oldRoom = "Secret Court (Prison)", folder = "Assets/012-MyDungenAsset/Room/Prison",
                    tileSet = "Assets/012-MyDungenAsset/Tile Set/Prison/Tile Set (Prison).asset",
                    branchSet = "Assets/012-MyDungenAsset/Tile Set/Prison/Branch Start Set (Prison).asset",
                    archetype = "Assets/012-MyDungenAsset/Dungeon Archetype (Prison).asset",
                    wallMat = "Material_Wall_Prison.mat", floorMat = "Material_Floor_Prison.mat", ceiling = true },
        new Biome { room = "Wall Run Passage (Courtyard)", oldRoom = "Secret Court (Courtyard)", folder = "Assets/012-MyDungenAsset/Room/Courtyard",
                    tileSet = "Assets/012-MyDungenAsset/Tile Set/Tile Set (Courtyard).asset",
                    branchSet = "Assets/012-MyDungenAsset/Tile Set/Branch Start Set (Courtyard).asset",
                    archetype = "Assets/012-MyDungenAsset/Dungeon Archetype (Courtyard).asset",
                    wallMat = "Material_Wall_Leaf.mat", floorMat = "Material_Floor_Courtyard.mat", ceiling = false },
    };

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Build();
        };
    }

    /// <summary>Builds only passages that don't exist yet - hand-edited passages are never touched.</summary>
    [MenuItem("Tools/Secrets/Build Wall Run Passages (missing only)")]
    public static void Build() => Build(false);

    [MenuItem("Tools/Secrets/Rebuild Wall Run Passages (OVERWRITES hand edits)")]
    private static void RebuildAll()
    {
        if (EditorUtility.DisplayDialog("Rebuild Wall Run Passages",
            "This replaces the Prison and Courtyard passages with freshly built ones and loses any edits made by hand. Continue?",
            "Rebuild", "Cancel"))
        {
            Build(true);
        }
    }

    public static void Build(bool overwrite)
    {
        var log = new StringBuilder();
        int errors = 0;
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject wallPrefab = Load<GameObject>(WallPath);
            Material prisonWall = Load<Material>(Mats + "Material_Wall_Prison.mat");
            Material ironBar = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");
            Material hintMat = Load<Material>(HintMatPath);
            Material cacheMat = Load<Material>(CacheMatPath);

            GameObject reference = Load<GameObject>(ReferenceRoom);
            Transform refFloor = reference.GetComponentsInChildren<Transform>(true).First(t => t.name == "Floor & Poles");
            Transform refSlab = refFloor.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Floor Slab Collider") ?? refFloor;
            int floorLayer = refFloor.gameObject.layer;
            string floorTag = refSlab.gameObject.tag;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(refFloor.gameObject);

            GameObject barrel = Load<GameObject>("Assets/003-Prefabs/Furniture/Barrel.prefab");

            foreach (Biome b in Biomes)
            {
                try
                {
                    if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>($"{b.folder}/{b.room}.prefab") != null)
                    {
                        log.AppendLine($"kept {b.room} (already exists - possibly edited by hand)");
                        continue;
                    }
                    RemoveOldCourt(b, log);

                    Material wallMat = Load<Material>(Mats + b.wallMat);
                    Material floorMat = Load<Material>(Mats + b.floorMat);

                    var root = new GameObject(b.room);
                    SceneManager.MoveGameObjectToScene(root, scene);
                    Transform env = Child(root.transform, "Environment");
                    Transform props = Child(root.transform, "Props");

                    GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool floor, bool collider = true)
                    {
                        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
                        GameObject go = pb.gameObject;
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.name = name;
                        go.transform.SetParent(parent, false);
                        go.transform.localPosition = pos;
                        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
                        pb.ToMesh();
                        pb.Refresh();
                        if (collider) { go.AddComponent<BoxCollider>(); }
                        go.layer = floorLayer;
                        if (floor) { try { go.tag = floorTag; } catch { } }
                        GameObjectUtility.SetStaticEditorFlags(go, flags);
                        return go;
                    }

                    // ---------- Floors: entrance, pit bottom, far side ----------
                    float zMin = -2f, zMax = Length * Cell - 2f;
                    float width = Inner * 2f + SideWallThick;  // slabs reach under the side walls
                    Cube("Floor (Entrance)", env, new Vector3(0f, 0f, (zMin + PitStart) * 0.5f), new Vector3(width, Slab, PitStart - zMin), floorMat, true);
                    Cube("Floor (Far Side)", env, new Vector3(0f, 0f, (PitEnd + zMax) * 0.5f), new Vector3(width, Slab, zMax - PitEnd), floorMat, true);
                    Cube("Pit Bottom", env, new Vector3(0f, -PitDepth, (PitStart + PitEnd) * 0.5f), new Vector3(width, Slab, PitEnd - PitStart), floorMat, true);
                    // Pit walls below floor level (sides and both ends)
                    float pitMidY = (-PitDepth + FloorTop) * 0.5f, pitH = PitDepth + FloorTop;
                    Cube("Pit Wall W", env, new Vector3(-Inner - 0.1f, pitMidY, (PitStart + PitEnd) * 0.5f), new Vector3(0.2f, pitH, PitEnd - PitStart), wallMat, false);
                    Cube("Pit Wall E", env, new Vector3(Inner + 0.1f, pitMidY, (PitStart + PitEnd) * 0.5f), new Vector3(0.2f, pitH, PitEnd - PitStart), wallMat, false);
                    Cube("Pit Edge (Entrance)", env, new Vector3(0f, pitMidY - Slab * 0.5f, PitStart - 0.1f), new Vector3(width, pitH - Slab, 0.2f), wallMat, false);
                    Cube("Pit Edge (Far Side)", env, new Vector3(0f, pitMidY - Slab * 0.5f, PitEnd + 0.1f), new Vector3(width, pitH - Slab, 0.2f), wallMat, false);

                    // Way back up: a ramp along the east side of the pit to the entrance floor (about 32 degrees)
                    const float rampLen = 4f, rampX0 = 0.3f;
                    float rise = PitDepth + FloorTop, run = rampLen;
                    float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                    GameObject ramp = Cube("Ramp (back up)", env, Vector3.zero, new Vector3(Inner - rampX0, 0.3f, Mathf.Sqrt(rise * rise + run * run)), floorMat, true);
                    ramp.transform.localPosition = new Vector3((rampX0 + Inner) * 0.5f, (-PitDepth + FloorTop) * 0.5f - 0.15f, PitStart + run * 0.5f);
                    ramp.transform.localRotation = Quaternion.Euler(angle, 0f, 0f); // high end at the entrance (z = PitStart)

                    if (b.ceiling)
                    {
                        // Low ceiling, one wall row up
                        Cube("Ceiling", env, new Vector3(0f, CeilingY, (zMin + zMax) * 0.5f), new Vector3(width + SideWallThick, Slab, zMax - zMin), floorMat, true);
                    }

                    // ---------- Walls ----------
                    // End walls: Small Wall (1) with the doors (south = entrance, north = exit). They are 4 m wide, so
                    // they stick out past the narrow side walls, but only on the outside.
                    var runWalls = new List<GameObject>();
                    Doorway entrance = null, exitDoor = null;
                    int walls = 0;
                    foreach (var (z, d) in new[] { (0, Dir.S), (Length - 1, Dir.N) })
                    {
                        GameObject wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, env);
                        wall.name = $"Wall ({z}) {d} Exit";
                        wall.transform.localPosition = new Vector3(0f, 0f, z * Cell);
                        wall.transform.localRotation = Quaternion.Euler(0f, WallYaw[d], 0f) * wallPrefab.transform.localRotation;
                        foreach (Renderer r in wall.GetComponentsInChildren<Renderer>(true))
                        {
                            Material[] m = r.sharedMaterials;
                            bool changed = false;
                            for (int i = 0; i < m.Length; i++)
                            {
                                if (m[i] != null && m[i] != wallMat && (m[i] == prisonWall || m[i] == ironBar)) { m[i] = wallMat; changed = true; }
                            }
                            if (changed) { r.sharedMaterials = m; }
                        }
                        if (d == Dir.S) { entrance = wall.GetComponentInChildren<Doorway>(true); }
                        else { exitDoor = wall.GetComponentInChildren<Doorway>(true); }
                        walls++;
                    }

                    // Side walls: one solid wall each side for the whole length, one row high - the run walls
                    foreach (float side in new[] { -1f, 1f })
                    {
                        GameObject sideWall = Cube($"Run Wall {(side < 0 ? "W" : "E")}", env,
                            new Vector3(side * (Inner + SideWallThick * 0.5f), (FloorTop + WallTop) * 0.5f, (zMin + zMax) * 0.5f),
                            new Vector3(SideWallThick, WallTop - FloorTop, zMax - zMin), wallMat, false);
                        runWalls.Add(sideWall);
                        walls++;
                    }

                    // Hint stripes along both run walls (glow once Wall Run is owned)
                    var stripes = new List<Renderer>();
                    foreach (float side in new[] { -1f, 1f })
                    {
                        GameObject stripe = Cube($"Hint Stripe {(side < 0 ? "W" : "E")}", env,
                            new Vector3(side * (Inner - 0.01f), 1.3f, (PitStart + PitEnd) * 0.5f), new Vector3(0.03f, 0.16f, PitEnd - PitStart + 3f), hintMat, false, collider: false);
                        stripe.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        stripes.Add(stripe.GetComponent<Renderer>());
                    }
                    foreach (GameObject w in runWalls)
                    {
                        WallRunSurface s = w.AddComponent<WallRunSurface>();
                        var so = new SerializedObject(s);
                        so.FindProperty("hint").objectReferenceValue = stripes[w.transform.localPosition.x < 0f ? 0 : 1];
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }

                    // ---------- The hidden area: Secret Cache on the far side ----------
                    var cache = new GameObject("Secret Cache");
                    cache.transform.SetParent(props, false);
                    cache.transform.localPosition = new Vector3(0.65f, FloorTop, PitEnd + 2.2f); // to the side: the walk to the north door stays clear
                    Cube("Box", cache.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.8f, 0.44f, 0.55f), cacheMat, false);
                    GameObject lid = Cube("Lid", cache.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.84f, 0.12f, 0.6f), cacheMat, false);
                    SecretCache sc = cache.AddComponent<SecretCache>();
                    var cso = new SerializedObject(sc);
                    cso.FindProperty("lid").objectReferenceValue = lid.transform;
                    cso.ApplyModifiedPropertiesWithoutUndo();
                    PlaceProp(barrel, props, new Vector3(-0.8f, 0f, zMax - 0.9f));

                    // ---------- Tile: bounds include the pit ----------
                    Tile tile = root.AddComponent<Tile>();
                    tile.OverrideAutomaticTileBounds = true;
                    // At most one passage per floor: DunGen won't place it if one is already in the dungeon
                    tile.RepeatMode = TileRepeatMode.Disallow;
                    // Always enter on the pit side, always continue from behind the hidden area
                    if (entrance != null) { tile.Entrances = new List<Doorway> { entrance }; }
                    if (exitDoor != null) { tile.Exits = new List<Doorway> { exitDoor }; }
                    float bottom = -PitDepth - Slab, top = CeilingY + Slab * 0.5f;
                    tile.TileBoundsOverride = new Bounds(new Vector3(0f, (bottom + top) * 0.5f, (zMin + zMax) * 0.5f), new Vector3(Cell, top - bottom, zMax - zMin));
                    root.AddComponent<TileRenderOptimization>();

                    // Check the doors before the build objects are destroyed (afterwards they read as null)
                    bool hasEntrance = entrance != null, hasExit = exitDoor != null;

                    string path = $"{b.folder}/{b.room}.prefab";
                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                    Object.DestroyImmediate(root);
                    log.AppendLine($"built {path}: {Inner * 2f:0.0} x 20 m inside, {walls} wall(s), {runWalls.Count} run wall(s), 10 m pit, walls {WallTop:0.00} m high, ceiling {(b.ceiling ? CeilingY.ToString("0.00") + " m" : "open sky")}");

                    log.AppendLine($"   entrance {(hasEntrance ? "south" : "MISSING")}, exit {(hasExit ? "north" : "MISSING")}");
                    if (!hasEntrance || !hasExit) { errors++; }

                    // Never on the main path: out of the normal tile set (Tiles is what DunGen 2.19 uses)
                    TileSet main = AssetDatabase.LoadAssetAtPath<TileSet>(b.tileSet);
                    if (main != null)
                    {
                        int removed = main.Tiles.Entries.RemoveAll(e => e == null || e.Value == null || e.Value == saved);
                        main.TileWeights.Weights.RemoveAll(w => w.Value == null || w.Value == saved); // old list, so an upgrade can't bring it back
                        EditorUtility.SetDirty(main);
                        log.AppendLine($"   {Path.GetFileNameWithoutExtension(b.tileSet)} (main path): {removed} entr(ies) removed, now {main.Tiles.Entries.Count} tiles");
                    }

                    // First room of side branches: a branch-start tile set used by the biome archetype
                    TileSet branch = AssetDatabase.LoadAssetAtPath<TileSet>(b.branchSet);
                    if (branch == null)
                    {
                        branch = ScriptableObject.CreateInstance<TileSet>();
                        AssetDatabase.CreateAsset(branch, b.branchSet);
                        log.AppendLine("   created " + b.branchSet);
                    }
                    branch.TileWeights.Weights.RemoveAll(w => w.Value == null || w.Value == saved); // old list: empty
                    branch.Tiles.Entries.RemoveAll(e => e == null || e.Value == null || e.Value == saved);
                    branch.Tiles.Entries.Add(new WeightedEntry<GameObject>(saved) { MainPathWeight = 0f, BranchPathWeight = BranchStartWeight });
                    EditorUtility.SetDirty(branch);
                    log.AppendLine($"   {Path.GetFileNameWithoutExtension(b.branchSet)}: {branch.Tiles.Entries.Count} tile(s) (main path 0, branch {BranchStartWeight})");

                    DungeonArchetype arch = AssetDatabase.LoadAssetAtPath<DungeonArchetype>(b.archetype);
                    if (arch == null) { log.AppendLine("!! archetype missing: " + b.archetype); errors++; }
                    else
                    {
                        if (!arch.BranchStartTileSets.Contains(branch)) { arch.BranchStartTileSets.Add(branch); }
                        arch.BranchStartType = BranchCapType.AsWellAs; // passages mixed in with the normal first rooms
                        EditorUtility.SetDirty(arch);
                        log.AppendLine($"   {Path.GetFileNameWithoutExtension(b.archetype)}: branch start set added (As Well As, weight {BranchStartWeight}); branches {arch.BranchCount.Min}-{arch.BranchCount.Max}, depth {arch.BranchingDepth.Min}-{arch.BranchingDepth.Max}");
                    }
                }
                catch (System.Exception e)
                {
                    errors++;
                    log.AppendLine($"!! {b.room}: {e}");
                }
            }
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e)
        {
            errors++;
            log.AppendLine("!! " + e);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/secret_passages.txt", log.ToString());
        Debug.Log($"[SecretPassages] Done with {errors} error(s). Report: Library/PrisonDecor/secret_passages.txt");
    }

    // The earlier Secret Court rooms: out of the tile set, then deleted
    private static void RemoveOldCourt(Biome b, StringBuilder log)
    {
        string oldPath = $"{b.folder}/{b.oldRoom}.prefab";
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(oldPath);
        if (old == null) { return; }
        TileSet set = AssetDatabase.LoadAssetAtPath<TileSet>(b.tileSet);
        if (set != null)
        {
            int removed = set.Tiles.Entries.RemoveAll(e => e != null && e.Value == old) + set.TileWeights.Weights.RemoveAll(w => w.Value == old);
            if (removed > 0) { EditorUtility.SetDirty(set); log.AppendLine($"removed {b.oldRoom} from {Path.GetFileNameWithoutExtension(b.tileSet)}"); }
        }
        AssetDatabase.DeleteAsset(oldPath);
        log.AppendLine("deleted " + oldPath);
    }

    private static void PlaceProp(GameObject source, Transform parent, Vector3 p)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        go.transform.localRotation = source.transform.localRotation;
        go.transform.localPosition = p;
        Renderer[] rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        float bottom = rs.Length > 0 ? rs.Min(r => r.bounds.min.y) : 0f;
        go.transform.localPosition = new Vector3(p.x, FloorTop - bottom, p.z);
    }

    private static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static T Load<T>(string path) where T : Object
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { throw new System.Exception("missing " + path); }
        return a;
    }
}
