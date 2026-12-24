using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// One-shot setup for enemies coming down from high places:
///  1. Every enemy animator controller (Assets/004-Animations/Enemies) gets bools IsJumpDown / IsLadderSlide and
///     IsJumpUp / IsLadderClimb and states JumpDown / LadderSlide / JumpUp / LadderClimb (Any State -> state while the bool is on, back to Idle when it goes off).
///     Each gets its own empty clip next to the controller ("... JumpDown.anim" plays once, "... LadderSlide.anim"
///     loops) - draw the sprites into them. Override controllers (Brute blood versions) use the base clips.
///  2. The Climb Rooms get two EnemyDropLinks: a ladder slide down the ladder and a jump off the platform edge.
/// Never overwrites existing clips / states / links. Tools > Enemies > Set Up Drop Animations + Links.
/// Report: Library/PrisonDecor/enemy_drops.txt
/// </summary>
public static class EnemyDropAnimSetup
{
    private const string AutoKey = "EnemyDropAnimSetup_v2"; // v2: + JumpUp / LadderClimb
    private const string EnemyAnimFolder = "Assets/004-Animations/Enemies";
    private const string JumpState = "JumpDown";
    private const string SlideState = "LadderSlide";
    private const string JumpUpState = "JumpUp";
    private const string ClimbState = "LadderClimb";

    private static readonly string[] ClimbRooms =
    {
        "Assets/012-MyDungenAsset/Room/Prison/Climb Room (Prison).prefab",
        "Assets/012-MyDungenAsset/Room/Courtyard/Climb Room (Courtyard).prefab",
        "Assets/012-MyDungenAsset/Room/Castle/Climb Room (Castle).prefab",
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

    [MenuItem("Tools/Enemies/Set Up Drop Animations + Links")]
    public static void Run()
    {
        var log = new StringBuilder();
        int errors = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:AnimatorController", new[] { EnemyAnimFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            try
            {
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller == null) { continue; }
                log.AppendLine(SetUpController(controller, path));
            }
            catch (System.Exception e) { errors++; log.AppendLine($"!! {path}: {e.Message}"); }
        }

        foreach (string room in ClimbRooms)
        {
            try { log.AppendLine(AddLinks(room)); }
            catch (System.Exception e) { errors++; log.AppendLine($"!! {room}: {e.Message}"); }
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/enemy_drops.txt", log.ToString());
        Debug.Log($"[EnemyDrops] Done with {errors} error(s). Report: Library/PrisonDecor/enemy_drops.txt");
    }

    // ---------- Animator ----------

    private static string SetUpController(AnimatorController controller, string path)
    {
        string folder = Path.GetDirectoryName(path).Replace('\\', '/');
        string baseName = Path.GetFileNameWithoutExtension(path).TrimStart('0', '-');
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idle = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle") ?? sm.defaultState;

        string a = Add(controller, sm, idle, folder, baseName, JumpState, EnemyEntity.AnimParamJumpDown, false, new Vector3(650f, 600f, 0f));
        string b = Add(controller, sm, idle, folder, baseName, SlideState, EnemyEntity.AnimParamLadderSlide, true, new Vector3(650f, 660f, 0f));
        string c = Add(controller, sm, idle, folder, baseName, JumpUpState, EnemyEntity.AnimParamJumpUp, false, new Vector3(650f, 720f, 0f));
        string d = Add(controller, sm, idle, folder, baseName, ClimbState, EnemyEntity.AnimParamLadderClimb, true, new Vector3(650f, 780f, 0f));
        EditorUtility.SetDirty(controller);
        return $"{Path.GetFileNameWithoutExtension(path)}: {a}, {b}, {c}, {d}";
    }

    private static string Add(AnimatorController controller, AnimatorStateMachine sm, AnimatorState idle, string folder,
                              string baseName, string stateName, string param, bool loop, Vector3 pos)
    {
        if (!controller.parameters.Any(p => p.name == param)) { controller.AddParameter(param, AnimatorControllerParameterType.Bool); }

        AnimatorState state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
        if (state != null) { return stateName + " kept"; }

        string clipPath = $"{folder}/{baseName} {stateName}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip == null)
        {
            clip = new AnimationClip { name = $"{baseName} {stateName}", frameRate = 12f };
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, clipPath);
        }

        state = sm.AddState(stateName, pos);
        state.motion = clip;
        state.writeDefaultValues = idle != null ? idle.writeDefaultValues : false;

        AnimatorStateTransition enter = sm.AddAnyStateTransition(state);
        enter.hasExitTime = false;
        enter.duration = 0f;
        enter.canTransitionToSelf = false;
        enter.AddCondition(AnimatorConditionMode.If, 0f, param);

        if (idle != null)
        {
            AnimatorStateTransition leave = state.AddTransition(idle);
            leave.hasExitTime = false;
            leave.duration = 0f;
            leave.AddCondition(AnimatorConditionMode.IfNot, 0f, param);
        }
        return stateName + " added";
    }

    // ---------- Climb Room links ----------

    private static string AddLinks(string roomPath)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(roomPath) == null) { return "skip (missing) " + roomPath; }
        GameObject root = PrefabUtility.LoadPrefabContents(roomPath);
        try
        {
            if (root.GetComponentInChildren<EnemyDropLink>(true) != null) { return "kept links in " + Path.GetFileNameWithoutExtension(roomPath); }

            Transform climb = root.transform.Find("Climbing") ?? root.transform;
            Ladder ladder = root.GetComponentInChildren<Ladder>(true);
            Transform platform = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Upper Platform");
            if (ladder == null || platform == null) { return "!! no ladder / Upper Platform in " + roomPath; }

            // Platform top and front edge (room local) - as ClimbRoomBuilder makes it: top 3.29 m, front face at z 6
            float topY = 3.2f + 0.09f, edgeZ = 6f, groundY = 0.09f;
            Vector3 lp = ladder.transform.position;

            var drops = new GameObject("Enemy Drops").transform;
            drops.SetParent(climb, false);

            // Ladder: from on top behind the ladder, down to the floor in front of it
            Make(drops, "Enemy Drop (Ladder)", EnemyDropLink.DropKind.Ladder, ladder,
                 new Vector3(lp.x, topY, edgeZ + 0.9f), new Vector3(lp.x, groundY, edgeZ - 1.0f), 0.8f);

            // Jump: off the middle of the platform edge (clear of the ladder on the left and the step on the right)
            float midX = (lp.x + 3.9f) * 0.5f;
            Make(drops, "Enemy Drop (Jump)", EnemyDropLink.DropKind.Jump, null,
                 new Vector3(midX, topY, edgeZ + 0.9f), new Vector3(midX, groundY, edgeZ - 1.4f), 1.6f);

            PrefabUtility.SaveAsPrefabAsset(root, roomPath);
            return $"added ladder slide + jump drop links to {Path.GetFileNameWithoutExtension(roomPath)} (top {topY:0.00} m, edge z {edgeZ:0.00})";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Make(Transform parent, string name, EnemyDropLink.DropKind kind, Ladder ladder, Vector3 start, Vector3 end, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = (start + end) * 0.5f;
        var s = new GameObject("Start").transform; s.SetParent(go.transform, false); s.position = start;
        var e = new GameObject("End").transform; e.SetParent(go.transform, false); e.position = end;
        EnemyDropLink link = go.AddComponent<EnemyDropLink>();
        link.kind = kind;
        link.start = s;
        link.end = e;
        link.width = width;
        link.ladder = ladder;
    }
}
