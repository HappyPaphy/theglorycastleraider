using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-time: adds the PS1 Look renderer feature to PC_Renderer and Mobile_Renderer (if they don't have it), and sets
/// the URP assets' Upscaling Filter to Bilinear so the low render resolution looks soft like a PS1 on a TV.
/// Tools > Rendering > Add PS1 Look runs it again. Report: Library/PrisonDecor/ps1_look.txt
/// </summary>
public static class PS1LookSetup
{
    private const string AutoKey = "PS1LookSetup_v1";
    private static readonly string[] Renderers = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };
    private static readonly string[] PipelineAssets = { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" };
    private const string ShaderPath = "Assets/002-Scripts/Rendering/PS1Look.shader";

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

    [MenuItem("Tools/Rendering/Add PS1 Look")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder();
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) { log.AppendLine("shader missing: " + ShaderPath); }

        foreach (string path in Renderers)
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null) { log.AppendLine("no renderer at " + path); continue; }

            PS1LookFeature existing = null;
            foreach (ScriptableRendererFeature f in data.rendererFeatures) { if (f is PS1LookFeature p) { existing = p; } }
            if (existing != null)
            {
                if (existing.shader == null && shader != null) { existing.shader = shader; EditorUtility.SetDirty(existing); }
                log.AppendLine("already on " + path);
                continue;
            }

            PS1LookFeature feature = ScriptableObject.CreateInstance<PS1LookFeature>();
            feature.name = "PS1 Look";
            feature.shader = shader;
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

            var so = new SerializedObject(data);
            SerializedProperty list = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            log.AppendLine("added PS1 Look to " + path);
        }

        // Soft upscale of the low render resolution (Automatic picks crisp nearest-neighbour at 0.2 scale)
        foreach (string path in PipelineAssets)
        {
            UniversalRenderPipelineAsset urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (urp == null) { continue; }
            if (urp.upscalingFilter != UpscalingFilterSelection.Linear)
            {
                log.AppendLine($"{path}: upscaling filter {urp.upscalingFilter} -> Linear (Bilinear)");
                urp.upscalingFilter = UpscalingFilterSelection.Linear;
                EditorUtility.SetDirty(urp);
            }
        }

        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/ps1_look.txt", log.ToString());
        Debug.Log("[PS1 Look] " + log);
    }
}
