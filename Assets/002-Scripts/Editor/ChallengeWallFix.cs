using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;

/// <summary>
/// One-shot fix for the 12 x 12 challenge rooms:
///  - the 2 m end blocks were measured 2 m thick (a disabled collider at the wall's pivot was counted): rebuilt
///    0.25 m thick, flush with the Long Wall's face (z 1.75..2.0 from its pivot), same height (to 2.57 m)
///  - a wall band closes the gap between the wall tops (2.57 m) and the ceiling (3.51 m) on all four sides
/// Then the Maze Yard / Castle variants get their materials on the new pieces. Report: Library/PrisonDecor/challenge_walls.txt
/// </summary>
public static class ChallengeWallFix
{
    private const string AutoKey = "ChallengeWallFix_v1";
    private const string BasePath = "Assets/012-MyDungenAsset/Room/Prison/Challenge Room (Prison).prefab";
    private const string Mats = "Assets/006-Materials/";

    private static readonly (string path, string wall, string floor)[] Variants =
    {
        ("Assets/012-MyDungenAsset/Room/Courtyard/Challenge Room (Courtyard).prefab", "Material_Wall_Leaf.mat", "Material_Floor_Courtyard.mat"),
        ("Assets/012-MyDungenAsset/Room/Castle/Challenge Room (Castle).prefab", "Material_Wall_Ceramic.mat", "Material_Floor_Ceramic.mat"),
    };

    // Long Wall (1) body relative to its pivot (measured): z 1.75..2.0, y 0.09..2.57
    private const float FaceZ0 = 1.75f, FaceZ1 = 2.0f, WallBottom = 0.09f, WallTop = 2.57f;
    private const float Half = 6f, Inset = Half - 2f;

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
        GameObject root = PrefabUtility.LoadPrefabContents(BasePath);
        bool ok = false;
        try
        {
            DunGen.Tile tile = root.GetComponent<DunGen.Tile>();
            Vector3 c = new Vector3(tile.TileBoundsOverride.center.x, 0f, tile.TileBoundsOverride.center.z);
            Transform env = root.transform.Find("Environment");
            Transform ceiling = env.Find("Ceiling");
            float ceilBottom = ceiling.GetComponent<Renderer>().bounds.min.y;

            var oldBlocks = env.Cast<Transform>().Where(t => t.name.StartsWith("Wall Block")).ToList();
            if (oldBlocks.Count == 0) { log.AppendLine("!! no wall blocks found - nothing changed"); return; }
            Material wallMat = oldBlocks[0].GetComponent<Renderer>().sharedMaterial;
            int layer = oldBlocks[0].gameObject.layer;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(oldBlocks[0].gameObject);
            foreach (Transform t in oldBlocks) { Object.DestroyImmediate(t.gameObject); }

            GameObject Box(string name, Vector3 pos, Quaternion rot, Vector3 size)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
                GameObject go = pb.gameObject;
                go.name = name;
                go.transform.SetParent(env, false);
                go.transform.SetPositionAndRotation(pos, rot);
                pb.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
                pb.ToMesh();
                pb.Refresh();
                go.AddComponent<BoxCollider>();
                go.layer = layer;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                return go;
            }

            float thick = FaceZ1 - FaceZ0, faceMid = (FaceZ0 + FaceZ1) * 0.5f;
            int blocks = 0, bands = 0;
            foreach (float yaw in new[] { 0f, 90f, -180f, -90f })
            {
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 pivot = c + rot * new Vector3(0f, 0f, Inset);
                foreach (float end in new[] { -1f, 1f })
                {
                    Vector3 local = new Vector3(end * 5f, (WallBottom + WallTop) * 0.5f, faceMid); // 4..6 m from the centre
                    Box($"Wall Block ({yaw:0}, {(end < 0 ? "L" : "R")})", pivot + rot * local, rot, new Vector3(2f, WallTop - WallBottom, thick));
                    blocks++;
                }
                if (ceilBottom > WallTop + 0.02f)
                {
                    Vector3 band = new Vector3(0f, (WallTop + ceilBottom) * 0.5f, faceMid);
                    Box($"Wall Band ({yaw:0})", pivot + rot * band, rot, new Vector3(Half * 2f, ceilBottom - WallTop, thick));
                    bands++;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, BasePath);
            log.AppendLine($"rebuilt {blocks} end block(s) 0.25 m thick, added {bands} wall band(s) {WallTop:0.00} -> {ceilBottom:0.00} m");
            ok = true;
        }
        catch (System.Exception e)
        {
            log.AppendLine("!! " + e);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (ok) { foreach (var v in Variants) { Swap(v.path, v.wall, v.floor, log); } }
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/challenge_walls.txt", log.ToString());
        Debug.Log("[ChallengeWalls] Done. Report: Library/PrisonDecor/challenge_walls.txt");
    }

    private static void Swap(string path, string wallName, string floorName, StringBuilder log)
    {
        var swap = new Dictionary<Material, Material>();
        Material pw = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Wall_Prison.mat");
        Material pf = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Floor_Prison.mat");
        Material ib = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");
        Material w = AssetDatabase.LoadAssetAtPath<Material>(Mats + wallName);
        Material f = AssetDatabase.LoadAssetAtPath<Material>(Mats + floorName);
        if (pw && w) { swap[pw] = w; }
        if (ib && w) { swap[ib] = w; }
        if (pf && f) { swap[pf] = f; }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            int n = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < m.Length; i++) { if (m[i] != null && swap.TryGetValue(m[i], out Material to)) { m[i] = to; changed = true; n++; } }
                if (changed) { r.sharedMaterials = m; }
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {n} material slot(s) -> {wallName} / {floorName}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
