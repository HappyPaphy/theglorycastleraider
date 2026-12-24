using System.IO;
using System.Linq;
using System.Text;
using DunGen;
using DunGen.Weighting;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot: every boss room (any room with a BossRoomTrigger) gets the Challenge Room's iron bar gate in its
/// doorways instead of a door: the doorways' connector becomes ChallengeGate, with a high door priority so the
/// bars win over the neighbouring room's door. The connector settings (offsets) are copied from the Challenge
/// Room (Prison). The old breakable doors listed on BossRoomTrigger are switched off.
/// Tools > Dungeon > Boss Rooms Use Bar Gates. Report: Library/PrisonDecor/boss_gates.txt
/// </summary>
public static class BossGateSetup
{
    private const string AutoKey = "BossGateSetup_v1";
    private const string GatePath = "Assets/003-Prefabs/Challenges/ChallengeGate.prefab";
    private const string ChallengeRef = "Assets/012-MyDungenAsset/Room/Prison/Challenge Room (Prison).prefab";
    private const string RoomsFolder = "Assets/012-MyDungenAsset/Room";
    private const int BossDoorPriority = 1000;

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

    [MenuItem("Tools/Dungeon/Boss Rooms Use Bar Gates")]
    public static void Run()
    {
        var log = new StringBuilder();
        GameObject gate = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
        if (gate == null) { Debug.LogWarning("[BossGates] Missing " + GatePath); return; }

        // How the Challenge Room places its gate (offsets / rotation flag / priority)
        Doorway reference = null;
        GameObject challenge = AssetDatabase.LoadAssetAtPath<GameObject>(ChallengeRef);
        if (challenge != null)
        {
            reference = challenge.GetComponentsInChildren<Doorway>(true)
                .FirstOrDefault(d => d.ConnectorPrefabs != null && d.ConnectorPrefabs.Entries.Any(e => e.Value == gate));
        }
        if (reference != null)
        {
            log.AppendLine($"challenge reference: priority {reference.DoorPrefabPriority}, offset {reference.DoorPrefabPositionOffset}, rot offset {reference.DoorPrefabRotationOffset}, avoid rotating {reference.AvoidRotatingDoorPrefab}");
        }
        else
        {
            log.AppendLine("!! no Challenge Room doorway using the gate found - using zero offsets");
        }

        // Base prefabs first, so variants see (and inherit) the change
        var rooms = AssetDatabase.FindAssets("t:Prefab", new[] { RoomsFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => { GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p); return go != null && go.GetComponentInChildren<BossRoomTrigger>(true) != null; })
            .OrderBy(p => PrefabUtility.GetPrefabAssetType(AssetDatabase.LoadAssetAtPath<GameObject>(p)) == PrefabAssetType.Variant ? 1 : 0)
            .ToList();

        foreach (string path in rooms)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int doorways = 0, doorsOff = 0;
                foreach (Doorway d in root.GetComponentsInChildren<Doorway>(true))
                {
                    var table = new WeightedTable<GameObject>();
                    table.Entries.Add(new WeightedEntry<GameObject>(gate));
                    d.ConnectorPrefabs = table;
                    if (d.ConnectorPrefabWeights != null) { d.ConnectorPrefabWeights.Clear(); } // old format, so an upgrade can't bring the door back
                    d.DoorPrefabPriority = BossDoorPriority;
                    if (reference != null)
                    {
                        d.DoorPrefabPositionOffset = reference.DoorPrefabPositionOffset;
                        d.DoorPrefabRotationOffset = reference.DoorPrefabRotationOffset;
                        d.AvoidRotatingDoorPrefab = reference.AvoidRotatingDoorPrefab;
                    }
                    EditorUtility.SetDirty(d);
                    doorways++;
                }

                // Old breakable doors: switched off for good
                foreach (BossRoomTrigger trigger in root.GetComponentsInChildren<BossRoomTrigger>(true))
                {
                    var so = new SerializedObject(trigger);
                    SerializedProperty list = so.FindProperty("doors");
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        if (list.GetArrayElementAtIndex(i).objectReferenceValue is Fracture f && f != null && f.gameObject.activeSelf)
                        {
                            f.gameObject.SetActive(false);
                            doorsOff++;
                        }
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {doorways} doorway(s) -> bar gate, {doorsOff} old door(s) switched off");
            }
            catch (System.Exception e)
            {
                log.AppendLine($"!! {path}: {e.Message}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/boss_gates.txt", log.ToString());
        Debug.Log("[BossGates] Done. Report: Library/PrisonDecor/boss_gates.txt");
    }
}
