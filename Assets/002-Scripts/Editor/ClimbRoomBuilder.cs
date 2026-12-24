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
/// Climb Rooms (one per biome): 8 x 12 m, two rows of Small Wall (1) (about 5.8 m tall).
///   Ground floor: z -2..6, doors S and E.   Upper platform: the north cell (z 6..10), 3.2 m high, door N up there.
///   Way up 1 (left):  a Ladder on the platform's front face (climb over onto the top).
///   Way up 2 (right): a 1.7 m step with a Ledge (too high to jump), then the platform's edge (Ledge) above it.
/// Prison / Castle have a ceiling at 5.9 m; the Maze Yard is open to the sky. Ladder / ledges are instances of the
/// Climb prefabs. Each room goes into its biome's main tile set (low weight, not twice in a row).
/// Builds only rooms that don't exist yet. Tools > Climbing > Build Climb Rooms. Report: Library/PrisonDecor/climb_rooms.txt
/// </summary>
public static class ClimbRoomBuilder
{
    private const string AutoKey = "ClimbRoomBuilder_v1";
    private const string WallPath = "Assets/012-MyDungenAsset/Wall/Small Wall (1).prefab";
    private const string ReferenceRoom = "Assets/012-MyDungenAsset/Room/Prison/Small Room (1).prefab";
    private const string LadderPrefab = "Assets/003-Prefabs/Climb/Ladder.prefab";
    private const string LedgePrefab = "Assets/003-Prefabs/Climb/Ledge.prefab";
    private const string Mats = "Assets/006-Materials/";
    private const float TileWeight = 0.6f;

    private const float Cell = 4f;
    private const float Storey = 2.48f;
    private static readonly float[] Levels = { 0f, 3.2f };
    private const float Slab = 0.18f;
    private const float FloorTop = 0.09f;
    private const float Upper = 3.2f;                       // platform walking height (top = Upper + FloorTop)
    private const float CeilingY = 3.2f + Storey + 0.18f;
    private const int CellsX = 2, CellsZ = 3;
    private const float StepHeight = 1.6f;                  // + FloorTop = 1.69 m: above the 1.5 m jump

    private enum Dir { E, N, W, S }
    private static readonly Dictionary<Dir, Vector2Int> Step = new Dictionary<Dir, Vector2Int>
    {
        { Dir.E, new Vector2Int(1, 0) }, { Dir.N, new Vector2Int(0, 1) }, { Dir.W, new Vector2Int(-1, 0) }, { Dir.S, new Vector2Int(0, -1) },
    };
    private static readonly Dictionary<Dir, float> WallYaw = new Dictionary<Dir, float>
    {
        { Dir.E, 0f }, { Dir.S, 90f }, { Dir.W, 180f }, { Dir.N, 270f },
    };

    private class Biome { public string room, folder, tileSet, wallMat, floorMat; public bool ceiling; }

    private static readonly Biome[] Biomes =
    {
        new Biome { room = "Climb Room (Prison)", folder = "Assets/012-MyDungenAsset/Room/Prison",
                    tileSet = "Assets/012-MyDungenAsset/Tile Set/Prison/Tile Set (Prison).asset",
                    wallMat = "Material_Wall_Prison.mat", floorMat = "Material_Floor_Prison.mat", ceiling = true },
        new Biome { room = "Climb Room (Courtyard)", folder = "Assets/012-MyDungenAsset/Room/Courtyard",
                    tileSet = "Assets/012-MyDungenAsset/Tile Set/Tile Set (Courtyard).asset",
                    wallMat = "Material_Wall_Leaf.mat", floorMat = "Material_Floor_Courtyard.mat", ceiling = false },
        new Biome { room = "Climb Room (Castle)", folder = "Assets/012-MyDungenAsset/Room/Castle",
                    tileSet = "Assets/012-MyDungenAsset/Tile Set/Castle/Tile Set (Castle).asset",
                    wallMat = "Material_Wall_Ceramic.mat", floorMat = "Material_Floor_Ceramic.mat", ceiling = true },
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

    [MenuItem("Tools/Climbing/Build Climb Rooms (missing only)")]
    public static void Build()
    {
        var log = new StringBuilder();
        int errors = 0;
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject wallPrefab = Load<GameObject>(WallPath);
            GameObject ladderPrefab = Load<GameObject>(LadderPrefab);
            GameObject ledgePrefab = Load<GameObject>(LedgePrefab);
            Material prisonWall = Load<Material>(Mats + "Material_Wall_Prison.mat");
            Material ironBar = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");
            GameObject spawner = Load<GameObject>("Assets/003-Prefabs/Enemy/EnemySpawner.prefab");
            GameObject barrel = Load<GameObject>("Assets/003-Prefabs/Furniture/Barrel.prefab");

            GameObject reference = Load<GameObject>(ReferenceRoom);
            Transform refFloor = reference.GetComponentsInChildren<Transform>(true).First(t => t.name == "Floor & Poles");
            Transform refSlab = refFloor.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Floor Slab Collider") ?? refFloor;
            int floorLayer = refFloor.gameObject.layer;
            string floorTag = refSlab.gameObject.tag;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(refFloor.gameObject);

            foreach (Biome b in Biomes)
            {
                string path = $"{b.folder}/{b.room}.prefab";
                try
                {
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) { log.AppendLine($"kept {b.room} (already exists)"); continue; }

                    Material wallMat = Load<Material>(Mats + b.wallMat);
                    Material floorMat = Load<Material>(Mats + b.floorMat);

                    var root = new GameObject(b.room);
                    SceneManager.MoveGameObjectToScene(root, scene);
                    Transform env = Child(root.transform, "Environment");
                    Transform props = Child(root.transform, "Props");
                    Transform enemies = Child(env, "Enemies");
                    Transform climb = Child(root.transform, "Climbing");

                    GameObject Cube(string name, Vector3 pos, Vector3 size, Material mat, bool floor)
                    {
                        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
                        GameObject go = pb.gameObject;
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.name = name;
                        go.transform.SetParent(env, false);
                        go.transform.localPosition = pos;
                        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
                        pb.ToMesh();
                        pb.Refresh();
                        go.AddComponent<BoxCollider>();
                        go.layer = floorLayer;
                        if (floor) { try { go.tag = floorTag; } catch { } }
                        GameObjectUtility.SetStaticEditorFlags(go, flags);
                        return go;
                    }

                    // Floors / ceiling per cell (x -2..6, z -2..10)
                    var cells = new HashSet<Vector2Int>();
                    for (int x = 0; x < CellsX; x++) for (int z = 0; z < CellsZ; z++) { cells.Add(new Vector2Int(x, z)); }
                    foreach (Vector2Int c in cells)
                    {
                        Vector3 centre = new Vector3(c.x * Cell, 0f, c.y * Cell);
                        Cube($"Floor ({c.x},{c.y})", centre, new Vector3(Cell, Slab, Cell), floorMat, true);
                        if (b.ceiling) { Cube($"Ceiling ({c.x},{c.y})", centre + Vector3.up * CeilingY, new Vector3(Cell, Slab, Cell), floorMat, true); }
                    }

                    // Upper platform: the whole north cell row (z 6..10), solid up to 3.2 m
                    float platZ0 = (CellsZ - 1) * Cell - 2f, platZ1 = CellsZ * Cell - 2f;  // 6 .. 10
                    float topY = Upper + FloorTop;
                    Cube("Upper Platform", new Vector3((CellsX - 1) * Cell * 0.5f, FloorTop + Upper * 0.5f, (platZ0 + platZ1) * 0.5f),
                        new Vector3(CellsX * Cell, Upper, platZ1 - platZ0), floorMat, true);

                    // Right side: a 1.7 m step in front of the platform (ledge route)
                    float stepX0 = 3.9f, stepX1 = 5.3f, stepZ0 = platZ0 - 1.4f;               // x 3.9..5.3, z 4.6..6
                    float stepTop = FloorTop + StepHeight;
                    Cube("Climb Step", new Vector3((stepX0 + stepX1) * 0.5f, FloorTop + StepHeight * 0.5f, (stepZ0 + platZ0) * 0.5f),
                        new Vector3(stepX1 - stepX0, StepHeight, platZ0 - stepZ0), wallMat, true);

                    // Walls: two rows on every outer edge; exits S (0,0) row 0, E (1,0) row 0, N (0,2) row 1 (on the platform)
                    var exits = new[] { (new Vector2Int(0, 0), Dir.S, 0), (new Vector2Int(1, 0), Dir.E, 0), (new Vector2Int(0, CellsZ - 1), Dir.N, 1) };
                    int walls = 0, doors = 0;
                    foreach (Vector2Int c in cells)
                    {
                        foreach (Dir d in Step.Keys)
                        {
                            if (cells.Contains(c + Step[d])) { continue; }
                            for (int level = 0; level < Levels.Length; level++)
                            {
                                bool isExit = exits.Any(e => e.Item1 == c && e.Item2 == d && e.Item3 == level);
                                GameObject wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, env);
                                wall.name = $"Wall ({c.x},{c.y}) {d} Row {level}" + (isExit ? " Exit" : "");
                                wall.transform.localPosition = new Vector3(c.x * Cell, Levels[level], c.y * Cell);
                                wall.transform.localRotation = Quaternion.Euler(0f, WallYaw[d], 0f) * wallPrefab.transform.localRotation;
                                foreach (Renderer r in wall.GetComponentsInChildren<Renderer>(true))
                                {
                                    Material[] m = r.sharedMaterials;
                                    bool changed = false;
                                    for (int i = 0; i < m.Length; i++) { if (m[i] != null && m[i] != wallMat && (m[i] == prisonWall || m[i] == ironBar)) { m[i] = wallMat; changed = true; } }
                                    if (changed) { r.sharedMaterials = m; }
                                }
                                if (!isExit) { foreach (Doorway dw in wall.GetComponentsInChildren<Doorway>(true)) { Object.DestroyImmediate(dw); } }
                                else { doors++; }
                                walls++;

                                if (level == 0) { continue; }
                                float bandBottom = Levels[0] + Storey + FloorTop, bandTop = Levels[1] + FloorTop;
                                Vector3 outward = new Vector3(Step[d].x, 0f, Step[d].y);
                                Vector3 along = new Vector3(Mathf.Abs(Step[d].y), 0f, Mathf.Abs(Step[d].x));
                                Vector3 pos = new Vector3(c.x * Cell, (bandBottom + bandTop) * 0.5f, c.y * Cell) + outward * 1.87f;
                                Vector3 size = along * Cell + new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z)) * 0.25f + Vector3.up * (bandTop - bandBottom);
                                Cube("Wall Band", pos, size, wallMat, false);
                            }
                        }
                    }

                    // Way up 1: ladder on the platform's front face (left), facing into the room (-Z)
                    GameObject ladder = (GameObject)PrefabUtility.InstantiatePrefab(ladderPrefab, climb);
                    ladder.name = "Ladder";
                    ladder.transform.localPosition = new Vector3(0f, FloorTop, platZ0 - 0.06f);
                    ladder.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    float ladderScale = Upper / 3f; // prefab is 3 m
                    ladder.transform.localScale = new Vector3(1f, ladderScale, 1f);
                    Ladder lc = ladder.GetComponent<Ladder>();
                    lc.height = Upper;
                    if (lc.topExit != null) { lc.topExit.localPosition = new Vector3(0f, (Upper + 0.05f) / ladderScale, -0.8f); }

                    // Way up 2: ledge on the step, then the platform edge above it (right), facing -Z
                    GameObject Ledge(string name, Vector3 pos, float width)
                    {
                        GameObject l = (GameObject)PrefabUtility.InstantiatePrefab(ledgePrefab, climb);
                        l.name = name;
                        l.transform.localPosition = pos;
                        l.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        l.transform.localScale = new Vector3(width / 2f, 1f, 1f); // prefab lip is 2 m
                        l.GetComponent<Ledge>().width = width;
                        return l;
                    }
                    float midX = (stepX0 + stepX1) * 0.5f;
                    Ledge("Ledge (Step)", new Vector3(midX, stepTop, stepZ0), stepX1 - stepX0);
                    Ledge("Ledge (Platform)", new Vector3(midX, topY, platZ0), stepX1 - stepX0);

                    // Enemies below and on top, a barrel up there
                    foreach (Vector3 p in new[] { new Vector3(2f, FloorTop, 1f), new Vector3(-0.5f, FloorTop, 2.5f), new Vector3(3f, topY, 8f) })
                    {
                        GameObject s = (GameObject)PrefabUtility.InstantiatePrefab(spawner, enemies);
                        s.transform.localPosition = p;
                    }
                    PlaceProp(barrel, props, new Vector3(-1.3f, topY, 9.2f));

                    // Tile
                    Tile tile = root.AddComponent<Tile>();
                    tile.OverrideAutomaticTileBounds = true;
                    tile.RepeatMode = TileRepeatMode.DisallowImmediate;
                    float height = CeilingY + Slab * 0.5f + FloorTop;
                    tile.TileBoundsOverride = new Bounds(new Vector3((CellsX - 1) * Cell * 0.5f, height * 0.5f - FloorTop, (CellsZ - 1) * Cell * 0.5f),
                        new Vector3(CellsX * Cell, height, CellsZ * Cell));
                    root.AddComponent<TileRenderOptimization>();

                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                    Object.DestroyImmediate(root);
                    log.AppendLine($"built {path}: 8 x 12 m, {walls} wall section(s), {doors} door(s) (S, E ground; N on the 3.2 m platform), ladder + 2 ledges, ceiling {(b.ceiling ? CeilingY.ToString("0.00") + " m" : "open sky")}");

                    TileSet set = AssetDatabase.LoadAssetAtPath<TileSet>(b.tileSet);
                    if (set == null) { log.AppendLine("!! tile set missing: " + b.tileSet); errors++; }
                    else if (!set.Tiles.Entries.Any(e => e != null && e.Value == saved))
                    {
                        set.Tiles.Entries.Add(new WeightedEntry<GameObject>(saved) { MainPathWeight = TileWeight, BranchPathWeight = TileWeight });
                        EditorUtility.SetDirty(set);
                        log.AppendLine($"   added to {Path.GetFileNameWithoutExtension(b.tileSet)} (weight {TileWeight}), now {set.Tiles.Entries.Count} tiles");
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
        File.WriteAllText("Library/PrisonDecor/climb_rooms.txt", log.ToString());
        Debug.Log($"[ClimbRooms] Done with {errors} error(s). Report: Library/PrisonDecor/climb_rooms.txt");
    }

    private static void PlaceProp(GameObject source, Transform parent, Vector3 p)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        go.transform.localRotation = source.transform.localRotation;
        go.transform.localPosition = p;
        Renderer[] rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        float bottom = rs.Length > 0 ? rs.Min(r => r.bounds.min.y) : p.y;
        go.transform.localPosition = new Vector3(p.x, p.y + (p.y - bottom), p.z);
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
