using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Saved display settings (window mode, resolution, VSync, frame-rate cap, quality), applied when the game starts
/// and whenever the Settings screen changes them. Volumes live in VolumeSettings, look sensitivity in
/// LookSensitivity and key bindings in KeyBindings.
/// </summary>
public static class GameSettings
{
    private const string ModeKey = "Display_Mode";
    private const string WidthKey = "Display_Width";
    private const string HeightKey = "Display_Height";
    private const string VSyncKey = "Display_VSync";
    private const string FpsKey = "Display_FpsCap";
    private const string QualityKey = "Display_Quality";

    /// <summary>Window modes offered in Settings.</summary>
    public static readonly FullScreenMode[] Modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
    public static readonly string[] ModeNames = { "Fullscreen", "Borderless", "Windowed" };

    /// <summary>Frame-rate caps offered in Settings (-1 = unlimited).</summary>
    public static readonly int[] FpsCaps = { 30, 60, 120, 144, 165, 240, -1 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySaved()
    {
        if (PlayerPrefs.HasKey(QualityKey)) { QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1), true); }
        if (PlayerPrefs.HasKey(VSyncKey)) { QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey) != 0 ? 1 : 0; }
        if (PlayerPrefs.HasKey(FpsKey)) { Application.targetFrameRate = PlayerPrefs.GetInt(FpsKey); }
#if !UNITY_EDITOR
        if (PlayerPrefs.HasKey(WidthKey) && PlayerPrefs.HasKey(HeightKey))
        {
            Screen.SetResolution(PlayerPrefs.GetInt(WidthKey), PlayerPrefs.GetInt(HeightKey), Mode);
        }
        else if (PlayerPrefs.HasKey(ModeKey)) { Screen.fullScreenMode = Mode; }
#endif
    }

    // ---------- Window mode ----------

    public static FullScreenMode Mode =>
        PlayerPrefs.HasKey(ModeKey) ? (FullScreenMode)PlayerPrefs.GetInt(ModeKey) : Screen.fullScreenMode;

    public static int ModeIndex
    {
        get { int i = System.Array.IndexOf(Modes, Mode); return i >= 0 ? i : (Mode == FullScreenMode.MaximizedWindow ? 2 : 1); }
    }

    public static void SetMode(int index)
    {
        FullScreenMode m = Modes[Mathf.Clamp(index, 0, Modes.Length - 1)];
        PlayerPrefs.SetInt(ModeKey, (int)m);
        PlayerPrefs.Save();
        Screen.fullScreenMode = m;
    }

    // ---------- Resolution ----------

    /// <summary>Distinct screen sizes the monitor supports, smallest first (always includes the current one).</summary>
    public static List<Vector2Int> Resolutions()
    {
        var list = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (!list.Contains(v)) { list.Add(v); }
        }
        Vector2Int current = CurrentResolution;
        if (!list.Contains(current)) { list.Add(current); }
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    public static Vector2Int CurrentResolution =>
        PlayerPrefs.HasKey(WidthKey) ? new Vector2Int(PlayerPrefs.GetInt(WidthKey), PlayerPrefs.GetInt(HeightKey)) : new Vector2Int(Screen.width, Screen.height);

    public static void SetResolution(Vector2Int size)
    {
        PlayerPrefs.SetInt(WidthKey, size.x);
        PlayerPrefs.SetInt(HeightKey, size.y);
        PlayerPrefs.Save();
        Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
    }

    // ---------- VSync / frame rate ----------

    public static bool VSync => QualitySettings.vSyncCount > 0;

    public static void SetVSync(bool on)
    {
        QualitySettings.vSyncCount = on ? 1 : 0;
        PlayerPrefs.SetInt(VSyncKey, on ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static int FpsCapIndex
    {
        get
        {
            int i = System.Array.IndexOf(FpsCaps, Application.targetFrameRate <= 0 ? -1 : Application.targetFrameRate);
            return i >= 0 ? i : FpsCaps.Length - 1;
        }
    }

    public static void SetFpsCap(int index)
    {
        int fps = FpsCaps[Mathf.Clamp(index, 0, FpsCaps.Length - 1)];
        Application.targetFrameRate = fps;
        PlayerPrefs.SetInt(FpsKey, fps);
        PlayerPrefs.Save();
    }

    // ---------- Quality ----------

    public static void SetQuality(int level)
    {
        bool vsync = VSync; // a quality level can carry its own VSync: keep the player's choice
        level = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(level, true);
        QualitySettings.vSyncCount = vsync ? 1 : 0;
        VideoSettings.ApplyRenderScale(); // each quality level has its own pipeline asset: keep the Pixel Look
        PlayerPrefs.SetInt(QualityKey, level);
        PlayerPrefs.Save();
    }
}
