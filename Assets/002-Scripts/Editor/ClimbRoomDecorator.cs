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
/// Decorates the hand-made Ladder Room / Ledge Room (Prison) and makes Maze Yard + Castle versions of them.
///  - Prison: a "Room Decor" group under Props (torches, shelf, boxes, barrel, pots). Re-running replaces that group only.
///  - Courtyard / Castle: exact copies of the Prison room (nested walls / ladder / ledges stay linked), materials
///    swapped to the biome's, Prison decor replaced by the biome's own. Courtyard: no ceiling (open sky), Maze Yard
///    enemy spawners. Castle: carpet runner + curtains.
///  - Tile sets: the copies go into their biome's tile set with the Prison room's weights, and the old generated
///    Climb Room is taken out (as you did for the Prison).
/// Keeps clear: the doors (S + E below, N on top), the ladder / ledge climb spots and their landing spots.
/// Tools > Climbing > Decorate Ladder + Ledge Rooms. Report: Library/PrisonDecor/climb_room_decor.txt
/// </summary>
public static class ClimbRoomDecorator
{
    private const string AutoKey = "ClimbRoomDecorator_v1";
    private const string DecorName = "Room Decor";
    private const string Pf = "Assets/003-Prefabs/";
    private const string Mats = "Assets/006-Materials/";

    private const string Torch = Pf + "Torch (1).prefab";
    private const string Box = Pf + "WoodenBox.prefab";
    private const string Barrel = Pf + "Furniture/Barrel.prefab";
    private const string Shelf = Pf + "Furniture/Shelf.prefab";
    private const string Rack = Pf + "Furniture/WeaponRack.prefab";
    private const string Bench = Pf + "Furniture/Bench.prefab";
    private const string PotTall = Pf + "Furniture/ClayPot_Tall.prefab";
    private const string PotSmall = Pf + "Furniture/ClayPot_Small.prefab";
    private const string SpawnerYard = Pf + "Enemy/EnemySpawner (Courtyard) (1).prefab";

    private const float Ground = 0.09f, Step = 1.53f, Top = 3.29f;
    private const float WallFace = 1.75f, NorthFace = 9.75f;
    private const float TorchHeight = 1.85f;

    private enum Wall { None, W, E, N, S }

    private struct Item
    {
        public string prefab; public float x, y, z; public Wall wall;
        public Item(string p, float x, float y, float z, Wall w = Wall.None) { prefab = p; this.x = x; this.y = y; this.z = z; wall = w; }
    }

    private enum Biome { Prison, Courtyard, Castle }

    // ---------- Layouts (room local: x -2..2, z -2..10) ----------

    private static List<Item> LadderRoom(Biome b)
    {
        string bigWall = b == Biome.Courtyard ? Bench : Shelf;
        string corner = b == Biome.Courtyard ? PotTall : b == Biome.Castle ? Barrel : Box;
        var l = new List<Item>
        {
            // Ground (z -1.75 .. 6, platform face at z 6, ladder in the middle)
            new Item(Torch, -WallFace, Ground + TorchHeight, 1.0f, Wall.W),
            new Item(Torch, WallFace, Ground + TorchHeight, 4.0f, Wall.E),
            new Item(bigWall, -WallFace, Ground, 3.5f, Wall.W),
            new Item(corner, -1.35f, Ground, 5.45f),
            new Item(Barrel, 1.4f, Ground, 5.45f),
            new Item(PotTall, 1.45f, Ground, 2.2f),
            new Item(PotSmall, -1.5f, Ground, -1.45f),
            // Top (z 6 .. 9.75, door N in the middle; ladder top exit at x 0)
            new Item(corner, 1.35f, Top, 9.3f),
            new Item(PotSmall, 1.5f, Top, 7.6f),
        };
        if (b == Biome.Castle)
        {
            l.Add(new Item(Rack, WallFace, Top, 8.3f, Wall.E));
            l.Add(new Item(Torch, WallFace, Top + TorchHeight, 6.9f, Wall.E));
        }
        else { l.Add(new Item(Torch, -WallFace, Top + TorchHeight, 7.5f, Wall.W)); }
        return l;
    }

    private static List<Item> LedgeRoom(Biome b)
    {
        string bigWall = b == Biome.Courtyard ? Bench : Shelf;
        string corner = b == Biome.Courtyard ? PotTall : b == Biome.Castle ? Barrel : Box;
        var l = new List<Item>
        {
            // Ground (z -1.75 .. 3, low ledge at z 3)
            new Item(Torch, -WallFace, Ground + TorchHeight, 0.4f, Wall.W),
            new Item(Torch, WallFace, Ground + TorchHeight, 2.2f, Wall.E),
            new Item(bigWall, -WallFace, Ground, 0.9f, Wall.W),
            new Item(PotTall, 1.45f, Ground, 2.5f),
            // Step (y 1.53, z 3 .. 6, high ledge at z 6)
            new Item(Torch, -WallFace, Step + TorchHeight, 4.6f, Wall.W),
            new Item(PotSmall, 1.5f, Step, 5.6f),
            // Top (z 6 .. 9.75)
            new Item(corner, 1.35f, Top, 9.3f),
            new Item(PotSmall, 1.5f, Top, 7.6f),
        };
        if (b == Biome.Castle)
        {
            l.Add(new Item(Rack, WallFace, Top, 8.3f, Wall.E));
            l.Add(new Item(Torch, WallFace, Top + TorchHeight, 6.9f, Wall.E));
        }
        else { l.Add(new Item(Torch, -WallFace, Top + TorchHeight, 8.0f, Wall.W)); }
        return l;
    }

    private class Room { public string name; public System.Func<Biome, List<Item>> layout; public float carpetEnd; }

    private static readonly Room[] Rooms =
    {
        new Room { name = "Ladder Room", layout = LadderRoom, carpetEnd = 4.2f },
        new Room { name = "Ledge Room", layout = LedgeRoom, carpetEnd = 1.3f },
    };

    private class Target
    {
        public Biome biome; public string folder, tileSet, wallMat, floorMat, oldClimbRoom;
    }

    private static readonly Target[] Copies =
    {
        new Target { biome = Biome.Courtyard, folder = "Assets/012-MyDungenAsset/Room/Courtyard",
                     tileSet = "Assets/012-MyDungenAsset/Tile Set/Tile Set (Courtyard).asset",
                     wallMat = "Material_Wall_Leaf.mat", floorMat = "Material_Floor_Courtyard.mat",
                     oldClimbRoom = "Assets/012-MyDungenAsset/Room/Courtyard/Climb Room (Courtyard).prefab" },
        new Target { biome = Biome.Castle, folder = "Assets/012-MyDungenAsset/Room/Castle",
                     tileSet = "Assets/012-MyDungenAsset/Tile Set/Castle/Tile Set (Castle).asset",
                     wallMat = "Material_Wall_Ceramic.mat", floorMat = "Material_Floor_Ceramic.mat",
                     oldClimbRoom = "Assets/012-MyDungenAsset/Room/Castle/Climb Room (Castle).prefab" },
    };

    private const string PrisonFolder = "Assets/012-MyDungenAsset/Room/Prison";
    private const string PrisonTileSet = "Assets/012-MyDungenAsset/Tile Set/Prison/Tile Set (Prison).asset";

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

    [MenuItem("Tools/Climbing/Decorate Ladder + Ledge Rooms (+ Courtyard / Castle copies)")]
    public static void Run()
    {
        var log = new StringBuilder();
        int errors = 0;
        var made = new List<string>();

        // 1. Prison rooms: decor in place
        foreach (Room room in Rooms)
        {
            string path = $"{PrisonFolder}/{room.name} (Prison).prefab";
            try
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { log.AppendLine("!! missing " + path); errors++; continue; }
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = Decorate(root, room, Biome.Prison, log);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    log.AppendLine($"decorated {room.name} (Prison): {n} piece(s)");
                    made.Add(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            catch (System.Exception e) { errors++; log.AppendLine($"!! {path}: {e}"); }
        }
        AssetDatabase.SaveAssets();

        // 2. Courtyard / Castle copies
        Material prisonWall = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Wall_Prison.mat");
        Material prisonFloor = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Floor_Prison.mat");
        Material ironBar = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");
        TileSet prisonSet = AssetDatabase.LoadAssetAtPath<TileSet>(PrisonTileSet);
        GameObject yardSpawner = AssetDatabase.LoadAssetAtPath<GameObject>(SpawnerYard);

        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (Target t in Copies)
            {
                Material wall = AssetDatabase.LoadAssetAtPath<Material>(Mats + t.wallMat);
                Material floor = AssetDatabase.LoadAssetAtPath<Material>(Mats + t.floorMat);
                var swap = new Dictionary<Material, Material>();
                if (prisonWall != null && wall != null) { swap[prisonWall] = wall; }
                if (ironBar != null && wall != null) { swap[ironBar] = wall; }
                if (prisonFloor != null && floor != null) { swap[prisonFloor] = floor; }
                TileSet set = AssetDatabase.LoadAssetAtPath<TileSet>(t.tileSet);

                foreach (Room room in Rooms)
                {
                    string src = $"{PrisonFolder}/{room.name} (Prison).prefab";
                    string name = $"{room.name} ({t.biome})";
                    string dst = $"{t.folder}/{name}.prefab";
                    GameObject copy = null;
                    try
                    {
                        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(src);
                        if (source == null) { continue; }
                        copy = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                        PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                        copy.name = name;

                        int swapped = 0;
                        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
                        {
                            Material[] m = r.sharedMaterials;
                            bool changed = false;
                            for (int i = 0; i < m.Length; i++) { if (m[i] != null && swap.TryGetValue(m[i], out Material to)) { m[i] = to; changed = true; swapped++; } }
                            if (changed) { r.sharedMaterials = m; }
                        }

                        string extra = "";
                        if (t.biome == Biome.Courtyard)
                        {
                            // Open sky, Maze Yard spawners
                            var ceilings = copy.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Ceiling")).ToList();
                            foreach (Transform c in ceilings) { Object.DestroyImmediate(c.gameObject); }
                            int sp = yardSpawner != null ? SwapSpawners(copy, yardSpawner) : 0;
                            extra = $", {ceilings.Count} ceiling piece(s) removed, {sp} spawner(s) -> Maze Yard";
                        }

                        int n = Decorate(copy, room, t.biome, log);
                        bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null;
                        GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, dst);
                        made.Add(dst);
                        log.AppendLine($"{(existed ? "replaced" : "created")} {dst}: {swapped} material slot(s) swapped, {n} decor piece(s){extra}");

                        // Tile set: same weights as the Prison room
                        if (set != null && saved != null)
                        {
                            WeightedEntry<GameObject> pe = prisonSet != null ? prisonSet.Tiles.Entries.FirstOrDefault(e => e != null && e.Value == source) : null;
                            float main = pe != null ? pe.MainPathWeight : 1f, branch = pe != null ? pe.BranchPathWeight : 1f;
                            set.Tiles.Entries.RemoveAll(e => e != null && e.Value == saved);
                            set.Tiles.Entries.Add(new WeightedEntry<GameObject>(saved) { MainPathWeight = main, BranchPathWeight = branch });
                            EditorUtility.SetDirty(set);
                            log.AppendLine($"   in {Path.GetFileNameWithoutExtension(t.tileSet)} (main {main}, branch {branch})");
                        }
                    }
                    catch (System.Exception e) { errors++; log.AppendLine($"!! {name}: {e}"); }
                    finally { if (copy != null) { Object.DestroyImmediate(copy); } }
                }

                // The old generated Climb Room leaves the set (the Prison set no longer has it)
                GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(t.oldClimbRoom);
                if (set != null && old != null && set.Tiles.Entries.RemoveAll(e => e != null && e.Value == old) > 0)
                {
                    EditorUtility.SetDirty(set);
                    log.AppendLine($"   removed {Path.GetFileNameWithoutExtension(t.oldClimbRoom)} from {Path.GetFileNameWithoutExtension(t.tileSet)} (prefab kept)");
                }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/climb_room_decor.txt", log.ToString());
        RoomSnapshot.RunFor(made.ToArray());
        Debug.Log($"[ClimbRoomDecor] Done with {errors} error(s). Report: Library/PrisonDecor/climb_room_decor.txt");
    }

    // ---------- Decor ----------

    private static int Decorate(GameObject root, Room room, Biome biome, StringBuilder log)
    {
        Transform props = root.transform.Find("Props") ?? root.transform;
        Transform oldGroup = props.Find(DecorName);
        if (oldGroup != null) { Object.DestroyImmediate(oldGroup.gameObject); }
        var group = new GameObject(DecorName).transform;
        group.SetParent(props, false);

        int n = 0;
        foreach (Item it in room.layout(biome))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(it.prefab);
            if (prefab == null) { log.AppendLine("   !! missing " + it.prefab); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            go.transform.localRotation = Quaternion.Euler(0f, WallYaw(it.wall), 0f) * prefab.transform.localRotation;
            go.transform.localPosition = new Vector3(it.x, it.y, it.z);
            if (it.prefab != Torch) { SitOnFloor(go, it.y); }
            if (it.wall != Wall.None) { FitToWall(go, it.wall); }
            n++;
        }

        if (biome == Biome.Castle) { n += CastleCloth(group, room); }
        return n;
    }

    // Cabinet / shelf / torch rule: the back faces the wall it hangs on (+Z wall = 0, -Z = 180, +X = 90, -X = 270)
    private static float WallYaw(Wall w) => w == Wall.N ? 0f : w == Wall.S ? 180f : w == Wall.E ? 90f : w == Wall.W ? 270f : 0f;

    private static Bounds RenderBounds(GameObject go, out bool any)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
        any = rs.Length > 0;
        if (!any) { return new Bounds(go.transform.position, Vector3.zero); }
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) { b.Encapsulate(r.bounds); }
        return b;
    }

    private static void SitOnFloor(GameObject go, float floorY)
    {
        Bounds b = RenderBounds(go, out bool any);
        if (any) { go.transform.position += Vector3.up * (floorY - b.min.y); }
    }

    // Slide the piece so its back just touches the wall face
    private static void FitToWall(GameObject go, Wall w)
    {
        Bounds b = RenderBounds(go, out bool any);
        if (!any) { return; }
        const float gap = 0.02f;
        Vector3 p = go.transform.position;
        switch (w)
        {
            case Wall.W: p.x += (-WallFace + gap) - b.min.x; break;
            case Wall.E: p.x += (WallFace - gap) - b.max.x; break;
            case Wall.N: p.z += (NorthFace - gap) - b.max.z; break;
            case Wall.S: p.z += (-WallFace + gap) - b.min.z; break;
        }
        go.transform.position = p;
    }

    private static int SwapSpawners(GameObject root, GameObject yardSpawner)
    {
        int n = 0;
        foreach (EnemySpawner s in root.GetComponentsInChildren<EnemySpawner>(true).ToList())
        {
            GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(s.gameObject);
            if (src == yardSpawner || !PrefabUtility.IsAnyPrefabInstanceRoot(s.gameObject)) { continue; }
            Transform parent = s.transform.parent;
            var repl = (GameObject)PrefabUtility.InstantiatePrefab(yardSpawner, parent);
            repl.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            repl.transform.SetSiblingIndex(s.transform.GetSiblingIndex());
            Object.DestroyImmediate(s.gameObject);
            n++;
        }
        return n;
    }

    // Castle: a carpet runner from the south door toward the climb, and a curtain pair on the upper west wall
    private static int CastleCloth(Transform group, Room room)
    {
        Material carpet = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Environment/Castle Interior/Mat_Carpet_Castle.mat");
        Material curtain = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Environment/Castle Interior/Mat_Curtain_Castle.mat");
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Environment/Door/WoodenPlank-0.6x0.6.mat");
        int n = 0;

        float z0 = -1.7f, z1 = room.carpetEnd;
        if (carpet != null) { Slab(group, "Carpet Runner", new Vector3(0f, Ground + 0.01f, (z0 + z1) * 0.5f), new Vector3(1.3f, 0.02f, z1 - z0), carpet); n++; }

        if (curtain != null)
        {
            float cz = 8.0f, x = -WallFace + 0.04f, rodY = Top + 2.35f;
            foreach (float dz in new[] { -0.75f, 0.75f })
            {
                Slab(group, "Curtain", new Vector3(x, rodY - 1.15f, cz + dz), new Vector3(0.04f, 2.3f, 0.7f), curtain);
                n++;
            }
            if (wood != null) { Slab(group, "Curtain Rod", new Vector3(x + 0.02f, rodY + 0.03f, cz), new Vector3(0.05f, 0.05f, 2.4f), wood); n++; }
        }
        return n;
    }

    private static void Slab(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        GameObject go = pb.gameObject;
        SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        pb.ToMesh();
        pb.Refresh();
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }
}
