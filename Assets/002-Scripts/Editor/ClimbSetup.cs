using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-shot setup for ladders / ledges:
///  1. Empty animation clips for every climb state (Assets/004-Animations/Hands/Climb) - draw the sprites into them
///     (select Player > ... > Climb Hands, open the Animation window, pick the clip, key Image.sprite).
///  2. "Climb Hands" animator controller with those states ("None" = default; the code plays them by name).
///  3. A "Climb Hands" UI image in the Player prefab (a copy of the kick Foot), wired to PlayerController.
///  4. Prefabs in Assets/003-Prefabs/Climb: Ladder, Ledge, Ladder Platform (3 m), Ledge Platform (2.6 m).
/// Never overwrites clips / prefabs that already exist. Tools > Climbing > Set Up Climbing.
/// </summary>
public static class ClimbSetup
{
    private const string AutoKey = "ClimbSetup_v1";
    private const string AnimFolder = "Assets/004-Animations/Hands/Climb";
    private const string ControllerPath = AnimFolder + "/Climb Hands.controller";
    private const string PlayerPath = "Assets/003-Prefabs/Player.prefab";
    private const string PrefabFolder = "Assets/003-Prefabs/Climb";
    private const string WoodMat = "Assets/006-Materials/Environment/Door/WoodenPlank-0.6x0.6.mat";
    private const string StoneMat = "Assets/006-Materials/Material_Wall_Prison.mat";

    // (state, loops)
    private static readonly (string name, bool loop)[] States =
    {
        (PlayerController.AnimLadderIdle, true),
        (PlayerController.AnimLadderUp, true),
        (PlayerController.AnimLadderDown, true),
        (PlayerController.AnimLadderClimbOff, false),
        (PlayerController.AnimLedgeGrab, false),
        (PlayerController.AnimLedgeHang, true),
        (PlayerController.AnimLedgeShimmyLeft, true),
        (PlayerController.AnimLedgeShimmyRight, true),
        (PlayerController.AnimLedgeClimbUp, false),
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

    [MenuItem("Tools/Climbing/Set Up Climbing")]
    public static void Run()
    {
        var log = new StringBuilder();
        Folder(AnimFolder);
        Folder(PrefabFolder);

        AnimatorController controller = BuildController(log);
        WirePlayer(controller, log);
        BuildPrefabs(log);

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/climb_setup.txt", log.ToString());
        Debug.Log("[ClimbSetup] Done. Report: Library/PrisonDecor/climb_setup.txt");
    }

    // ---------- 1 + 2: clips and controller ----------

    private static AnimatorController BuildController(StringBuilder log)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            log.AppendLine("created " + ControllerPath);
        }
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState none = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == PlayerController.AnimClimbNone)
                             ?? sm.AddState(PlayerController.AnimClimbNone, new Vector3(250f, 0f, 0f));
        sm.defaultState = none;

        int i = 0;
        foreach (var (name, loop) in States)
        {
            string clipPath = $"{AnimFolder}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = name, frameRate = 12f };
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, clipPath);
                log.AppendLine($"created clip {name} ({(loop ? "loops" : "plays once")})");
            }

            AnimatorState state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name)
                                  ?? sm.AddState(name, new Vector3(500f, i * 60f - 240f, 0f));
            state.motion = clip;
            i++;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    // ---------- 3: Climb Hands in the Player prefab ----------

    private static void WirePlayer(AnimatorController controller, StringBuilder log)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            PlayerController pc = root.GetComponentInChildren<PlayerController>(true);
            var so = new SerializedObject(pc);
            if (so.FindProperty("climbHandsAnimator").objectReferenceValue != null)
            {
                log.AppendLine("Player already has Climb Hands - left as is");
                return;
            }

            Image foot = so.FindProperty("image_Foot").objectReferenceValue as Image;
            if (foot == null) { log.AppendLine("!! Player has no image_Foot to copy"); return; }

            GameObject hands = Object.Instantiate(foot.gameObject, foot.transform.parent, false);
            hands.name = "Climb Hands";
            hands.transform.SetSiblingIndex(foot.transform.GetSiblingIndex() + 1);
            // Only the image + animator: drop any other scripts the foot carries
            foreach (Component c in hands.GetComponents<Component>())
            {
                if (c is Transform || c is CanvasRenderer || c is Image || c is Animator) { continue; }
                Object.DestroyImmediate(c);
            }
            foreach (Transform child in hands.transform.Cast<Transform>().ToList()) { Object.DestroyImmediate(child.gameObject); }

            Image img = hands.GetComponent<Image>();
            img.sprite = null;
            img.enabled = false;            // shown by code while climbing, once a sprite is drawn
            img.preserveAspect = true;
            Animator anim = hands.GetComponent<Animator>() ?? hands.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            hands.SetActive(true);

            so.FindProperty("climbHandsAnimator").objectReferenceValue = anim;
            so.FindProperty("climbHandsImage").objectReferenceValue = img;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
            log.AppendLine($"Player: added 'Climb Hands' next to '{foot.name}' (same size / place), wired to PlayerController");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- 4: prefabs ----------

    private static void BuildPrefabs(StringBuilder log)
    {
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMat);
        Material stone = AssetDatabase.LoadAssetAtPath<Material>(StoneMat);

        Save("Ladder", () => MakeLadder(3f, wood), log);
        Save("Ledge", () => MakeLedge(2f, stone), log);

        Save("Ladder Platform (3 m)", () =>
        {
            // A 3 m block; the ladder on its front (+Z) face, Top Exit on top
            var root = new GameObject("Ladder Platform (3 m)");
            Cube("Block", root.transform, new Vector3(0f, 1.5f, -1.5f), new Vector3(3f, 3f, 3f), stone, true);
            GameObject ladder = MakeLadder(3f, wood);
            ladder.transform.SetParent(root.transform, false);
            ladder.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            return root;
        }, log);

        Save("Ledge Platform (2.6 m)", () =>
        {
            // A 2.6 m block (too high to jump onto); a ledge on its front (+Z) top edge
            var root = new GameObject("Ledge Platform (2.6 m)");
            Cube("Block", root.transform, new Vector3(0f, 1.3f, -1.5f), new Vector3(3f, 2.6f, 3f), stone, true);
            GameObject ledge = MakeLedge(3f, stone);
            ledge.transform.SetParent(root.transform, false);
            ledge.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            return root;
        }, log);
    }

    private static GameObject MakeLadder(float height, Material wood)
    {
        var root = new GameObject("Ladder");
        Ladder l = root.AddComponent<Ladder>();
        l.height = height;

        // Rails and rungs (climbing side = +Z)
        foreach (float x in new[] { -0.3f, 0.3f }) { Cube("Rail", root.transform, new Vector3(x, height * 0.5f, 0f), new Vector3(0.08f, height, 0.08f), wood, false); }
        for (float y = 0.3f; y < height - 0.1f; y += 0.3f) { Cube("Rung", root.transform, new Vector3(0f, y, 0f), new Vector3(0.6f, 0.05f, 0.05f), wood, false); }
        BoxCollider body = root.AddComponent<BoxCollider>(); // something solid to stand against
        body.center = new Vector3(0f, height * 0.5f, 0f);
        body.size = new Vector3(0.7f, height, 0.1f);

        var exit = new GameObject("Top Exit");
        exit.transform.SetParent(root.transform, false);
        exit.transform.localPosition = new Vector3(0f, height + 0.05f, -0.8f); // on top, behind the ladder
        l.topExit = exit.transform;
        return root;
    }

    private static GameObject MakeLedge(float width, Material stone)
    {
        var root = new GameObject("Ledge");
        Ledge l = root.AddComponent<Ledge>();
        l.width = width;
        // A small stone lip along the edge (visual hint, sits just under the edge, sticks out a little)
        Cube("Lip", root.transform, new Vector3(0f, -0.06f, 0.06f), new Vector3(width, 0.12f, 0.12f), stone, true);
        return root;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (mat != null) { go.GetComponent<Renderer>().sharedMaterial = mat; }
        if (!collider) { Object.DestroyImmediate(go.GetComponent<Collider>()); }
        go.isStatic = true;
        return go;
    }

    private static void Save(string name, System.Func<GameObject> make, StringBuilder log)
    {
        string path = $"{PrefabFolder}/{name}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) { log.AppendLine("kept " + path); return; }
        GameObject go = make();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        log.AppendLine("created " + path);
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
