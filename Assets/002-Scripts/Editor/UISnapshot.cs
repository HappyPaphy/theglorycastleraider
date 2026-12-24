using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Renders a UI screen prefab to Library/PrisonDecor/ui_snapshot.png (1920x1080), so its layout can be checked
/// without entering Play mode. The loadout screen gets sample icons in its slots.
/// Tools > UI > Snapshot Loadout Screen, or write a prefab path into Library/PrisonDecor/snap_request.txt.
/// </summary>
public static class UISnapshot
{
    private const string Request = "Library/PrisonDecor/snap_request.txt";
    private const string Output = "Library/PrisonDecor/ui_snapshot.png";
    private const string Art = "Assets/001-Sprite/001A-MyAsset/UI/";
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) { return; }
        string path = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        if (path == "rebuild-loadout")
        {
            AssetDatabase.DeleteAsset("Assets/Resources/Loadout/LoadoutScreen.prefab");
            LoadoutScreenBuilder.Build();
            path = "Assets/Resources/Loadout/LoadoutScreen.prefab";
        }
        Snap(string.IsNullOrEmpty(path) ? "Assets/Resources/Loadout/LoadoutScreen.prefab" : path);
    }

    [MenuItem("Tools/UI/Snapshot Loadout Screen")]
    private static void SnapLoadout() { Snap("Assets/Resources/Loadout/LoadoutScreen.prefab"); }

    private static Sprite[] Sprites(string file)
    {
        var list = new List<Sprite>();
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Art + file)) { if (o is Sprite s) { list.Add(s); } }
        list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return list.ToArray();
    }

    public static void Snap(string prefabPath)
    {
        Directory.CreateDirectory("Library/PrisonDecor");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { File.WriteAllText("Library/PrisonDecor/ui_snapshot.txt", "missing " + prefabPath); return; }

        Scene scene = EditorSceneManager.NewPreviewScene();
        RenderTexture rt = null;
        // The game's pixel look (low render scale) would blur the snapshot; in game the UI is drawn sharp
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        float oldScale = urp != null ? urp.renderScale : 1f;
        if (urp != null) { urp.renderScale = 1f; }
        try
        {
            GameObject go = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(go, scene);

            var camGo = new GameObject("Snapshot Camera");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            Camera cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.16f, 0.2f, 1f); // stands in for the game behind the shade
            cam.orthographic = true;
            rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;

            LoadoutScreenUI ui = go.GetComponent<LoadoutScreenUI>();
            if (ui != null) { ui.BuildPreview(Sprites("EquipmentFrame.png"), Sprites("HealthPotionIcon.png")); }

            Canvas.ForceUpdateCanvases();
            foreach (LayoutGroup lg in go.GetComponentsInChildren<LayoutGroup>(true))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)go.transform);
            Canvas.ForceUpdateCanvases();

            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Output, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            File.WriteAllText("Library/PrisonDecor/ui_snapshot.txt", "ok " + prefabPath + " " + System.DateTime.Now.ToString("HH:mm:ss"));
        }
        catch (System.Exception e)
        {
            File.WriteAllText("Library/PrisonDecor/ui_snapshot.txt", "error " + e);
        }
        finally
        {
            if (urp != null) { urp.renderScale = oldScale; }
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
