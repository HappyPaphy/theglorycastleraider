using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using DunGen.Weighting;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies the hand-edited Wall Run Passage (Prison) to the Maze Yard and the Castle, exactly as it is - only the
/// materials are swapped to the biome's own (stone -> hedge / ceramic). Nested prefabs (the door walls) stay linked.
///   Wall Run Passage (Courtyard): overwritten in place (same asset, so its Branch Start Set keeps pointing at it)
///   Wall Run Passage (Castle):    new, plus Branch Start Set (Castle) added to the Castle archetype (As Well As)
/// Tools > Secrets > Copy Prison Passage To Other Biomes. Report: Library/PrisonDecor/passage_copies.txt
/// </summary>
public static class PassageCopies
{
    private const string AutoKey = "PassageCopies_v1";
    private const string Source = "Assets/012-MyDungenAsset/Room/Prison/Wall Run Passage (Prison).prefab";
    private const string Mats = "Assets/006-Materials/";
    private const float BranchStartWeight = 2f;

    private class Target
    {
        public string path, name, wallMat, floorMat, branchSet, archetype;
    }

    private static readonly Target[] Targets =
    {
        new Target { path = "Assets/012-MyDungenAsset/Room/Courtyard/Wall Run Passage (Courtyard).prefab", name = "Wall Run Passage (Courtyard)",
                     wallMat = "Material_Wall_Leaf.mat", floorMat = "Material_Floor_Courtyard.mat",
                     branchSet = "Assets/012-MyDungenAsset/Tile Set/Branch Start Set (Courtyard).asset",
                     archetype = "Assets/012-MyDungenAsset/Dungeon Archetype (Courtyard).asset" },
        new Target { path = "Assets/012-MyDungenAsset/Room/Castle/Wall Run Passage (Castle).prefab", name = "Wall Run Passage (Castle)",
                     wallMat = "Material_Wall_Ceramic.mat", floorMat = "Material_Floor_Ceramic.mat",
                     branchSet = "Assets/012-MyDungenAsset/Tile Set/Castle/Branch Start Set (Castle).asset",
                     archetype = "Assets/012-MyDungenAsset/Dungeon Archetype (Castle).asset" },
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

    [MenuItem("Tools/Secrets/Copy Prison Passage To Other Biomes")]
    public static void Run()
    {
        var log = new StringBuilder();
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (source == null) { Debug.LogWarning("[PassageCopies] Missing " + Source); return; }

        Material prisonWall = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Wall_Prison.mat");
        Material prisonFloor = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_Floor_Prison.mat");
        Material ironBar = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Material_IronBar.mat");

        var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        foreach (Target t in Targets)
        {
            GameObject copy = null;
            try
            {
                Material wall = AssetDatabase.LoadAssetAtPath<Material>(Mats + t.wallMat);
                Material floor = AssetDatabase.LoadAssetAtPath<Material>(Mats + t.floorMat);
                var swap = new Dictionary<Material, Material>();
                if (prisonWall != null && wall != null) { swap[prisonWall] = wall; }
                if (ironBar != null && wall != null) { swap[ironBar] = wall; }
                if (prisonFloor != null && floor != null) { swap[prisonFloor] = floor; }

                // An exact copy: instance of the Prison passage, outer layer unpacked (nested door walls stay prefabs)
                copy = (GameObject)PrefabUtility.InstantiatePrefab(source, preview); // hidden scene: the open scene stays untouched
                PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                copy.name = t.name;

                int swapped = 0;
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] m = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < m.Length; i++)
                    {
                        if (m[i] != null && swap.TryGetValue(m[i], out Material to)) { m[i] = to; changed = true; swapped++; }
                    }
                    if (changed) { r.sharedMaterials = m; }
                }

                bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(t.path) != null;
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, t.path);
                log.AppendLine($"{(existed ? "replaced" : "created")} {t.path} from the Prison passage ({swapped} material slot(s) swapped to {t.wallMat} / {t.floorMat})");

                // Branch start set (first room of side branches only, never the main path)
                TileSet set = AssetDatabase.LoadAssetAtPath<TileSet>(t.branchSet);
                if (set == null)
                {
                    set = ScriptableObject.CreateInstance<TileSet>();
                    AssetDatabase.CreateAsset(set, t.branchSet);
                    log.AppendLine("   created " + t.branchSet);
                }
                set.Tiles.Entries.RemoveAll(e => e == null || e.Value == null || e.Value == saved);
                set.Tiles.Entries.Add(new WeightedEntry<GameObject>(saved) { MainPathWeight = 0f, BranchPathWeight = BranchStartWeight });
                EditorUtility.SetDirty(set);
                log.AppendLine($"   {Path.GetFileNameWithoutExtension(t.branchSet)}: {set.Tiles.Entries.Count} tile(s) (main path 0, branch {BranchStartWeight})");

                DungeonArchetype arch = AssetDatabase.LoadAssetAtPath<DungeonArchetype>(t.archetype);
                if (arch != null)
                {
                    if (!arch.BranchStartTileSets.Contains(set)) { arch.BranchStartTileSets.Add(set); }
                    arch.BranchStartType = BranchCapType.AsWellAs;
                    EditorUtility.SetDirty(arch);
                    log.AppendLine($"   {Path.GetFileNameWithoutExtension(t.archetype)}: branch start set in use (As Well As)");
                }
                else { log.AppendLine("!! archetype missing: " + t.archetype); }
            }
            catch (System.Exception e)
            {
                log.AppendLine($"!! {t.name}: {e.Message}");
            }
            finally
            {
                if (copy != null) { Object.DestroyImmediate(copy); }
            }
        }

        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/passage_copies.txt", log.ToString());
        Debug.Log("[PassageCopies] Done. Report: Library/PrisonDecor/passage_copies.txt");
    }
}
