using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Saved video options, applied to the game as soon as they change (Changed event):
///   Field of View, Camera Shake, Head Bob  -> CameraBob
///   Brightness, Bloom, Screen Effects      -> CameraPostProcessEffect (flashes, low-stamina gray, lens punch)
///   Pixel Look                             -> the URP render scale (the game's low-resolution pixel look)
///   Show FPS                               -> FpsCounter
/// Display options (resolution, VSync...) are in GameSettings.
/// </summary>
public static class VideoSettings
{
    public const float FovMin = 70f, FovMax = 110f, FovDefault = 90f; // 90 = the game's designed view
    public const float DesignFov = 90f;

    private const string FovKey = "Video_FOV";
    private const string ShakeKey = "Video_Shake";
    private const string BobKey = "Video_HeadBob";
    private const string BrightKey = "Video_Brightness";
    private const string EffectsKey = "Video_ScreenEffects";
    private const string BloomKey = "Video_Bloom";
    private const string PixelKey = "Video_PixelLook";
    private const string FpsKey = "Video_ShowFps";

    /// <summary>Raised after any video option changes (and once at startup).</summary>
    public static event Action Changed;

    public static float Fov { get => Mathf.Clamp(PlayerPrefs.GetFloat(FovKey, FovDefault), FovMin, FovMax); set => SetFloat(FovKey, Mathf.Round(Mathf.Clamp(value, FovMin, FovMax))); }
    /// <summary>0..1 multiplier on screen shake.</summary>
    public static float Shake { get => Mathf.Clamp01(PlayerPrefs.GetFloat(ShakeKey, 1f)); set => SetFloat(ShakeKey, Mathf.Clamp01(value)); }
    /// <summary>0..1 multiplier on the walking / sprinting camera bob.</summary>
    public static float HeadBob { get => Mathf.Clamp01(PlayerPrefs.GetFloat(BobKey, 1f)); set => SetFloat(BobKey, Mathf.Clamp01(value)); }
    /// <summary>-1..1 (exposure in stops: -1 darker, +1 brighter).</summary>
    public static float Brightness { get => Mathf.Clamp(PlayerPrefs.GetFloat(BrightKey, 0f), -1f, 1f); set => SetFloat(BrightKey, Mathf.Clamp(value, -1f, 1f)); }
    /// <summary>0..1 multiplier on full-screen effects: hit / heal / mana flashes, low-stamina gray, lens punch.</summary>
    public static float ScreenEffects { get => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f)); set => SetFloat(EffectsKey, Mathf.Clamp01(value)); }
    public static bool Bloom { get => PlayerPrefs.GetInt(BloomKey, 1) != 0; set => SetInt(BloomKey, value ? 1 : 0); }
    public static bool ShowFps { get => PlayerPrefs.GetInt(FpsKey, 0) != 0; set => SetInt(FpsKey, value ? 1 : 0); }

    // ---------- Pixel look (render scale) ----------

    public static readonly string[] PixelNames = { "Strong (default)", "Medium", "Light", "Off (sharp)" };
    private static readonly float[] PixelScales = { -1f, 1f / 3f, 0.5f, 1f }; // -1 = the project's own render scale

    public static int PixelLook { get => Mathf.Clamp(PlayerPrefs.GetInt(PixelKey, 0), 0, PixelNames.Length - 1); set => SetInt(PixelKey, Mathf.Clamp(value, 0, PixelNames.Length - 1)); }

    // Each pipeline asset's own render scale (so "Strong" = what the game ships with, and the editor gets it back)
    private static readonly Dictionary<UniversalRenderPipelineAsset, float> originalScale = new Dictionary<UniversalRenderPipelineAsset, float>();

    /// <summary>Applies the Pixel Look to the pipeline asset in use (call again after changing the quality level).</summary>
    public static void ApplyRenderScale()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) { return; }
        if (!originalScale.ContainsKey(urp)) { originalScale[urp] = urp.renderScale; }
        float s = PixelScales[PixelLook];
        urp.renderScale = s < 0f ? originalScale[urp] : Mathf.Max(originalScale[urp], s);
    }

    private static void RestoreRenderScale()
    {
        foreach (var kv in originalScale) { if (kv.Key != null) { kv.Key.renderScale = kv.Value; } }
        originalScale.Clear();
    }

    // ---------- Startup ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
    {
        ApplyRenderScale();
        FpsCounter.SetVisible(ShowFps);
#if UNITY_EDITOR
        // The pipeline asset is a project file: give it its own value back when Play mode ends
        UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        Changed?.Invoke();
    }

#if UNITY_EDITOR
    private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange s)
    {
        if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) { RestoreRenderScale(); }
    }
#endif

    // ---------- Saving ----------

    private static void SetFloat(string key, float v) { PlayerPrefs.SetFloat(key, v); Saved(); }
    private static void SetInt(string key, int v) { PlayerPrefs.SetInt(key, v); Saved(); }

    private static void Saved()
    {
        PlayerPrefs.Save();
        ApplyRenderScale();
        FpsCounter.SetVisible(ShowFps);
        Changed?.Invoke();
    }
}
