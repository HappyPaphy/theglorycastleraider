using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time: puts PixelArt_Hand_LedgeClimb into PlayerController's Ledge Hands Sprite on every player prefab
/// (only where it's still empty). Tools > Climbing > Assign Ledge Hands Art runs it again.
/// Report: Library/PrisonDecor/ledge_hands.txt
/// </summary>
public static class LedgeHandsSetup
{
    private const string AutoKey = "LedgeHandsSetup_v2"; // v2: also the gloves border (longer arms)
    private const string SpritePath = "Assets/001-Sprite/001A-MyAsset/Hand/PixelArt_Hand_LedgeClimb.png";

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

    // The top part of the picture (gloves + cuffs, ~225 of 543 px) is a 9-slice border, so Ledge Arm Length
    // stretches only the arms below it. Needs a Full Rect mesh for sliced drawing.
    private const int GlovesBorderPx = 225;

    private static string SetGlovesBorder()
    {
        TextureImporter ti = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
        if (ti == null) { return "no importer for " + SpritePath; }
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        bool changed = false;
        if (ti.spriteBorder.w <= 0f) { ti.spriteBorder = new Vector4(0f, 0f, 0f, GlovesBorderPx); changed = true; }
        if (settings.spriteMeshType != SpriteMeshType.FullRect)
        {
            settings.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(settings);
            changed = true;
        }
        if (changed) { ti.SaveAndReimport(); }
        return changed ? "gloves border set (top " + GlovesBorderPx + " px, full rect)" : "gloves border already set";
    }

    [MenuItem("Tools/Climbing/Assign Ledge Hands Art")]
    public static void Run()
    {
        string border = SetGlovesBorder();
        Sprite sprite = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(SpritePath)) { if (o is Sprite s) { sprite = s; break; } }
        string report = "";
        if (sprite == null) { report = "sprite not found: " + SpritePath; }
        else
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/003-Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { continue; }
                foreach (PlayerController pc in prefab.GetComponentsInChildren<PlayerController>(true))
                {
                    var so = new SerializedObject(pc);
                    SerializedProperty prop = so.FindProperty("ledgeHandsSprite");
                    if (prop == null || prop.objectReferenceValue != null) { continue; }
                    prop.objectReferenceValue = sprite;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(prefab);
                    report += "set " + path + "\n";
                }
            }
            AssetDatabase.SaveAssets();
            if (report.Length == 0) { report = "nothing to set (already assigned)"; }
        }
        report = border + System.Environment.NewLine + report;
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/ledge_hands.txt", report);
        Debug.Log("[Climb] " + report);
    }
}
