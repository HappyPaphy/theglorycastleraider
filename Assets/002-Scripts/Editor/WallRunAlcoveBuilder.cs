using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds Assets/003-Prefabs/Secrets/Wall Run Alcove.prefab (only if it doesn't exist yet):
///   - Run Wall (3.5 m long, 3 m tall) marked with WallRunSurface, with a hint stripe on its running side (+Z)
///   - Pedestal (2.3 m tall) at the end of the wall - above the 1.5 m jump, even from a 0.5 m crate
///   - Secret Cache on top (emeralds + gold)
/// Reach it: jump onto the wall's +Z side running toward +X, wall run, then Jump near the pedestal (wall jump).
/// Origin = floor level at the start of the wall. Needs about 7 x 2 m of floor and a 4.25 m+ ceiling (or sky).
/// (v2: sized to the game's 8 x 8 m rooms; rebuilds the v1 prefab once.)
/// Tools > Secrets > Build Wall Run Alcove.
/// </summary>
public static class WallRunAlcoveBuilder
{
    private const string AutoKey = "WallRunAlcoveBuilder_v2";
    private const string Folder = "Assets/003-Prefabs/Secrets";
    private const string PrefabPath = Folder + "/Wall Run Alcove.prefab";
    private const string HintMatPath = Folder + "/WallRunHint.mat";
    private const string CacheMatPath = Folder + "/SecretCache.mat";
    private const string StoneSource = "Assets/012-MyDungenAsset/Wall/Small Wall (1).prefab";

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            // v1 was too big for the rooms and was never placed: replace it once
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) { AssetDatabase.DeleteAsset(PrefabPath); }
            Build();
        };
    }

    [MenuItem("Tools/Secrets/Build Wall Run Alcove")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.Log("[Secrets] Prefab already exists, left as is: " + PrefabPath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) { AssetDatabase.CreateFolder("Assets/003-Prefabs", "Secrets"); }

        Material stone = FindStone();
        Material hint = MakeMaterial(HintMatPath, new Color(1f, 0.75f, 0.3f), true);
        Material gold = MakeMaterial(CacheMatPath, new Color(0.85f, 0.65f, 0.25f), false);

        var root = new GameObject("Wall Run Alcove");

        // Run wall: running side faces +Z
        GameObject wall = Cube("Run Wall", root.transform, new Vector3(1.75f, 1.5f, 0f), new Vector3(3.5f, 3f, 0.3f), stone);
        GameObject stripe = Cube("Hint Stripe", root.transform, new Vector3(1.75f, 1.55f, 0.17f), new Vector3(3.2f, 0.16f, 0.03f), hint, collider: false);
        stripe.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        WallRunSurface surface = wall.AddComponent<WallRunSurface>();
        var so = new SerializedObject(surface);
        so.FindProperty("hint").objectReferenceValue = stripe.GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();

        // Pedestal at the end of the run: 2.3 m tall, its top is the alcove
        Cube("Pedestal", root.transform, new Vector3(4.5f, 1.15f, 0.7f), new Vector3(1.8f, 2.3f, 1.8f), stone);

        // Secret cache on top
        var cache = new GameObject("Secret Cache");
        cache.transform.SetParent(root.transform, false);
        cache.transform.localPosition = new Vector3(4.6f, 2.3f, 0.8f);
        Cube("Box", cache.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.8f, 0.44f, 0.55f), gold);
        GameObject lid = Cube("Lid", cache.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.84f, 0.12f, 0.6f), gold);
        SecretCache sc = cache.AddComponent<SecretCache>();
        var cso = new SerializedObject(sc);
        cso.FindProperty("lid").objectReferenceValue = lid.transform;
        cso.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
        Debug.Log($"[Secrets] Prefab built: {PrefabPath} (stone material: {(stone != null ? stone.name : "default")})");
    }

    private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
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

    // The same stone as the dungeon walls
    private static Material FindStone()
    {
        GameObject wall = AssetDatabase.LoadAssetAtPath<GameObject>(StoneSource);
        if (wall == null) { return null; }
        foreach (Renderer r in wall.GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial != null) { return r.sharedMaterial; }
        }
        return null;
    }

    private static Material MakeMaterial(string path, Color color, bool emissive)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) { return existing; }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", color * 1.5f);
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
