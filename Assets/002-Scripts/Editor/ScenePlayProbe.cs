using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor test: opens a scene, plays it for a few seconds and reports how it looks at runtime (render settings:
/// skybox, ambient, fog; cameras; lights; post-processing volumes) with a screenshot, then puts the scenes that
/// were open back. Refuses if an open scene has unsaved changes.
/// Create Library/PrisonDecor/scene_play_request.txt with: scene=Assets/...unity wait=8
/// Report: Library/PrisonDecor/scene_play.txt (+ scene_play.png)
/// </summary>
public static class ScenePlayProbe
{
    private const string Request = "Library/PrisonDecor/scene_play_request.txt";
    private const string Report = "Library/PrisonDecor/scene_play.txt";
    private const string Shot = "Library/PrisonDecor/scene_play.png";
    private const string Key = "ScenePlayProbe_";
    private static double nextPoll;

    private static int Step { get => SessionState.GetInt(Key + "step", 0); set => SessionState.SetInt(Key + "step", value); }
    private static double At { get => double.Parse(SessionState.GetString(Key + "at", "0")); set => SessionState.SetString(Key + "at", value.ToString("R")); }
    private static string Log { get => SessionState.GetString(Key + "log", ""); set => SessionState.SetString(Key + "log", value); }
    private static string Restore { get => SessionState.GetString(Key + "restore", ""); set => SessionState.SetString(Key + "restore", value); }
    private static float Wait { get => SessionState.GetFloat(Key + "wait", 8f); set => SessionState.SetFloat(Key + "wait", value); }

    [System.Serializable] private class Setup { public SceneSetup[] scenes; }

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextPoll) { return; }
        nextPoll = now + 0.25;

        switch (Step)
        {
            case 0:
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
                string text = File.ReadAllText(Request);
                File.Delete(Request);
                string scene = Arg(text, "scene");
                Wait = float.TryParse(Arg(text, "wait"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float w) ? w : 8f;
                // Already the open scene: play it as it is (unsaved changes and all; Play mode doesn't touch them)
                bool alreadyOpen = SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == scene;
                if (!alreadyOpen)
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        if (SceneManager.GetSceneAt(i).isDirty) { File.WriteAllText(Report, "refused: " + SceneManager.GetSceneAt(i).path + " has unsaved changes"); return; }
                    }
                    Restore = JsonUtility.ToJson(new Setup { scenes = EditorSceneManager.GetSceneManagerSetup() });
                    EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                }
                else { Restore = ""; }
                Log = "== edit mode (" + scene + ")\n" + Describe(false);
                Step = 1;
                At = now;
                EditorApplication.isPlaying = true;
                return;
            }
            case 1: // playing: let it settle
                if (!EditorApplication.isPlaying) { if (now - At > 60) { Note("never entered Play mode"); Step = 3; } return; }
                if (now - At < Wait) { return; }
                Note($"== play mode after {Wait:0} s\n" + Describe(true));
                ScreenCapture.CaptureScreenshot(Shot);
                Step = 2;
                At = now;
                return;
            case 2:
                if (now - At < 1.0) { return; }
                Step = 3;
                EditorApplication.isPlaying = false;
                return;
            case 3:
                if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
                Step = 0;
                var setup = string.IsNullOrEmpty(Restore) ? null : JsonUtility.FromJson<Setup>(Restore);
                if (setup != null && setup.scenes != null && setup.scenes.Length > 0) { EditorSceneManager.RestoreSceneManagerSetup(setup.scenes); }
                File.WriteAllText(Report, Log);
                return;
        }
    }

    private static string Arg(string text, string name)
    {
        foreach (string part in text.Split(new[] { ' ', '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith(name + "=")) { return part.Substring(name.Length + 1); }
        }
        // scene paths have spaces: take everything after "scene=" up to " wait="
        int i = text.IndexOf(name + "=");
        return i < 0 ? "" : text.Substring(i + name.Length + 1).Split(new[] { " wait=" }, System.StringSplitOptions.None)[0].Trim();
    }

    private static void Note(string line) { Log = Log + line + "\n"; }

    private static string Describe(bool playing)
    {
        var s = new StringBuilder();
        s.AppendLine($"active scene {SceneManager.GetActiveScene().name}; loaded: {string.Join(", ", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name))}");
        s.AppendLine($"skybox {(RenderSettings.skybox != null ? RenderSettings.skybox.name + " (shader " + RenderSettings.skybox.shader.name + ")" : "NONE")}; sun {(RenderSettings.sun != null ? RenderSettings.sun.name : "none")}");
        s.AppendLine($"ambient {RenderSettings.ambientMode}: sky {RenderSettings.ambientSkyColor} equator {RenderSettings.ambientEquatorColor} ground {RenderSettings.ambientGroundColor} flat {RenderSettings.ambientLight} intensity {RenderSettings.ambientIntensity:0.##}");
        s.AppendLine($"fog {RenderSettings.fog} {RenderSettings.fogMode} colour {RenderSettings.fogColor} density {RenderSettings.fogDensity:0.###}; reflections {RenderSettings.defaultReflectionMode} x{RenderSettings.reflectionIntensity:0.##}");
        s.AppendLine($"pipeline {(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "built-in")}");

        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var data = c.GetComponent<UniversalAdditionalCameraData>();
            s.AppendLine($"camera {Path(c.transform)}{(c == Camera.main ? " (MAIN)" : "")}: enabled {c.enabled}, clear {c.clearFlags}, bg {c.backgroundColor}, depth {c.depth}, far {c.farClipPlane:0}, " +
                         $"postFX {(data != null ? data.renderPostProcessing.ToString() : "?")}, type {(data != null ? data.renderType.ToString() : "?")}, volume mask {(data != null ? data.volumeLayerMask.value : 0)}");
        }

        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        s.AppendLine($"lights: {lights.Length} active ({lights.Count(l => l.enabled)} enabled); " +
                     string.Join(", ", lights.Where(l => l.enabled).GroupBy(l => l.type).Select(g => $"{g.Count()} {g.Key} (total intensity {g.Sum(l => l.intensity):0.#})")));
        foreach (Light l in lights.Where(l => l.enabled && l.type == LightType.Directional))
        {
            s.AppendLine($"  directional {Path(l.transform)}: intensity {l.intensity:0.##} colour {l.color} mode {l.lightmapBakeType} shadows {l.shadows} rot {l.transform.eulerAngles}");
        }
        foreach (Light l in lights.Where(l => l.enabled && l.type != LightType.Directional).OrderByDescending(l => l.intensity * l.range).Take(6))
        {
            s.AppendLine($"  {l.type} {Path(l.transform)}: intensity {l.intensity:0.##} range {l.range:0.#} colour {l.color} mode {l.lightmapBakeType}");
        }

        foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            VolumeProfile p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
            s.AppendLine($"volume {Path(v.transform)}: enabled {v.enabled}, global {v.isGlobal}, weight {v.weight:0.##}, priority {v.priority}, profile {(p != null ? p.name : "none")}");
            if (p == null) { continue; }
            foreach (VolumeComponent comp in p.components.Where(x => x.active))
            {
                var parts = comp.parameters.Select((param, i) => (param, i)).Where(x => x.param.overrideState)
                    .Select(x => $"{comp.GetType().GetFields().Where(f => typeof(VolumeParameter).IsAssignableFrom(f.FieldType)).ElementAtOrDefault(x.i)?.Name}={Val(x.param)}");
                s.AppendLine($"    {comp.GetType().Name}: {string.Join(", ", parts)}");
            }
        }

        if (playing)
        {
            System.Type video = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("VideoSettings")).FirstOrDefault(t => t != null);
            var bright = video?.GetProperty("Brightness", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            s.AppendLine($"Settings > Brightness: {(bright != null ? bright.GetValue(null) : "n/a")}");
            s.AppendLine($"BiomeSkybox present: {GameObject.Find("BiomeSkybox") != null}; RoguelikeManager: {RoguelikeManager.instance != null}");
        }
        return s.ToString();
    }

    private static string Val(VolumeParameter p)
    {
        try { object v = p.GetType().GetProperty("value")?.GetValue(p); return v is float f ? f.ToString("0.###") : v?.ToString() ?? "null"; }
        catch { return "?"; }
    }

    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
