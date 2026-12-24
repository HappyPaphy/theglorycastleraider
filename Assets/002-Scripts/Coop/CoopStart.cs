using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Two players on one PC: the game opens a second window of itself for player 2 (with a controller) and both windows
/// share the screen. Also joins the game a Steam friend invited you to when the game was not running yet.
/// </summary>
public class CoopStart : MonoBehaviour
{
    private const string SecondArg = "-coop2", ParentArg = "-coopparent", ScreenArg = "-coopscreen";

    /// <summary>This window belongs to player 2 on the same PC.</summary>
    public static bool IsSecond
    {
        get { if (second == null) { second = Argument(SecondArg) != null; } return second.Value; }
    }
    private static bool? second;

    /// <summary>Two windows on this PC play together.</summary>
    public static bool SplitScreen => IsSecond || instance != null && instance.other != null;

    /// <summary>Player 2 on the same PC has a save of their own (it starts as a copy).</summary>
    public static string SaveFile
    {
        get
        {
            string own = Path.Combine(Application.persistentDataPath, "meta.json");
            if (!IsSecond) { return own; }
            string theirs = Path.Combine(Application.persistentDataPath, "meta_p2.json");
            if (!copied)
            {
                copied = true;
                try { if (!File.Exists(theirs) && File.Exists(own)) { File.Copy(own, theirs); } } catch (IOException) { }
            }
            return theirs;
        }
    }
    private static bool copied;

    private static CoopStart instance;
    private static ulong invitedTo;

    private System.Diagnostics.Process other;   // the other window: player 2's seen from player 1's, and the other way round
    private Vector2Int fullSize;
    private FullScreenMode fullMode;
    private bool joined, quitting, sharing;
    private InputSettings.BackgroundBehavior usualBehavior;
    private int usualStyle;
    private float nextTry, giveUpAt, leftAt, nextSweep;

    // ---------- Start of the program ----------

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private void Awake()
    {
        instance = this;
        fullSize = new Vector2Int(Screen.width, Screen.height);
        fullMode = Screen.fullScreenMode;
        SceneManager.sceneLoaded += OnScene;
        InputSystem.onDeviceChange += OnDevice;
        // Steam starts the game like this when you accept an invite while it is closed
        if (ulong.TryParse(Argument("+connect_lobby"), out ulong lobby)) { invitedTo = lobby; }
        if (!IsSecond) { return; }

        string[] full = (Argument(ScreenArg) ?? "").Split('x');
        if (full.Length == 3 && int.TryParse(full[0], out int w) && int.TryParse(full[1], out int h) && int.TryParse(full[2], out int mode))
        {
            fullSize = new Vector2Int(w, h);
            fullMode = (FullScreenMode)mode;
        }
        giveUpAt = Time.unscaledTime + 60f;
        try { if (int.TryParse(Argument(ParentArg), out int parent)) { other = System.Diagnostics.Process.GetProcessById(parent); } }
        catch (Exception) { /* already closed again */ }
        ShareInput();
        StartCoroutine(TakeHalf(false));
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnScene;
        InputSystem.onDeviceChange -= OnDevice;
    }

    private void OnScene(Scene scene, LoadSceneMode mode)
    {
        nextSweep = 0f;
        if (IsSecond && scene.name == "Intro") { SceneManager.LoadScene("MainMenu"); return; }
        if (scene.name != "MainMenu") { return; }
        if (!IsSecond && invitedTo != 0) { ulong lobby = invitedTo; invitedTo = 0; CoopSession.JoinSteam(lobby); }
    }

    // ---------- Player 1 opens the second window ----------

    /// <summary>Opens player 2's window. Returns what is in the way ("" = it is starting).</summary>
    public static string StartSecond()
    {
        if (instance == null) { return "Not possible right now."; }
        if (SplitScreen) { return ""; }
#if UNITY_EDITOR || !UNITY_STANDALONE_WIN
        return "Split screen works in the built game (Windows), not in the Unity editor.";
#else
        if (Gamepad.all.Count == 0) { return "Connect a controller for player 2 first."; }
        if (!(CoopSession.State == CoopSession.Phase.Lobby && CoopSession.IsHost && !CoopSession.OnSteam) && !CoopSession.HostLocal()) { return CoopSession.Notice; }
        return instance.OpenSecond();
#endif
    }

    private string OpenSecond()
    {
        fullSize = new Vector2Int(Screen.width, Screen.height);
        fullMode = Screen.fullScreenMode;
        RectInt half = Half(false);
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,
            UseShellExecute = false,
            Arguments = string.Format(CultureInfo.InvariantCulture, "{0} 127.0.0.1:{1} {2} {3} {4} {5}x{6}x{7} -screen-fullscreen 0 -popupwindow -screen-width {8} -screen-height {9}",
                SecondArg, CoopSession.LocalPort, ParentArg, System.Diagnostics.Process.GetCurrentProcess().Id,
                ScreenArg, fullSize.x, fullSize.y, (int)fullMode, half.width, half.height),
        };
        try { other = System.Diagnostics.Process.Start(start); }
        catch (Exception e) { Debug.LogWarning("[Co-op] " + e.Message); other = null; }
        if (other == null) { return "Couldn't open the second window."; }
        ShareInput();
        StartCoroutine(TakeHalf(true));
        return "";
    }

    /// <summary>Player 2's window is gone: the whole screen and all controllers for this one again.</summary>
    private void OneWindowAgain()
    {
        other = null;
        foreach (InputDevice d in InputSystem.devices) { if (!d.enabled) { InputSystem.EnableDevice(d); } }
        InputSystem.settings.backgroundBehavior = usualBehavior;
        sharing = false;
        StartCoroutine(TakeAll());
        foreach (CanvasScaler c in FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { FitWhole(c, false); }
    }

    // ---------- Who uses which controls ----------

    // Player 2 has the last controller; player 1 has the keyboard, the mouse and any other controller
    private void ShareInput()
    {
        if (!sharing) { FullSpeed(); sharing = true; usualBehavior = InputSystem.settings.backgroundBehavior; }
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // only one of the two windows can be the active one
        // Both windows have to mean the same controller, whichever was plugged in first: Windows' own numbers are in the capabilities
        Gamepad theirs = Gamepad.all.OrderBy(g => g.description.interfaceName + g.description.capabilities, StringComparer.Ordinal).LastOrDefault();
        foreach (InputDevice d in InputSystem.devices)
        {
            bool mine = IsSecond ? d == theirs : d != theirs;
            if (mine == d.enabled) { continue; }
            if (mine) { InputSystem.EnableDevice(d); } else { InputSystem.DisableDevice(d); }
        }
    }

    private void OnDevice(InputDevice device, InputDeviceChange change)
    {
        if (SplitScreen && (change == InputDeviceChange.Added || change == InputDeviceChange.Removed || change == InputDeviceChange.Reconnected)) { ShareInput(); }
    }

    // ---------- Every frame ----------

    private void Update()
    {
        if (!SplitScreen) { return; }

        if (Time.unscaledTime >= nextSweep)
        {
            nextSweep = Time.unscaledTime + 0.5f;
            foreach (CanvasScaler c in FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { FitWhole(c, true); }
            if (IsSecond) { MuteMusic(); if (Application.isFocused) { GiveFocusBack(); } }
        }

        if (!IsSecond)
        {
            if (other.HasExited) { OneWindowAgain(); }
            return;
        }

        if (quitting) { return; }
        if (other == null || other.HasExited) { quitting = true; Application.Quit(); return; } // player 1 closed the game
        if (CoopSession.State == CoopSession.Phase.Lobby || CoopSession.State == CoopSession.Phase.Run)
        {
            if (!joined) { joined = true; CoopMenuUI.OpenAfterRun(); }
            return;
        }
        if (joined && leftAt == 0f) { leftAt = Time.unscaledTime; }
        if (joined ? Time.unscaledTime > leftAt + 1.5f : Time.unscaledTime > giveUpAt) { quitting = true; Application.Quit(); return; } // player 1 went back to the menu
        if (SceneManager.GetActiveScene().name != "MainMenu") { return; }
        if (CoopSession.State == CoopSession.Phase.Off && Time.unscaledTime >= nextTry)
        {
            nextTry = Time.unscaledTime + 1.5f;
            CoopSession.JoinLocal(Argument(SecondArg));
        }
    }

    private static void MuteMusic()
    {
        AudioSource music = SoundManager.instance != null ? SoundManager.instance.MusicSource : null;
        if (music == null) { return; }
        music.mute = true;
        if (music.outputAudioMixerGroup == null) { return; }
        foreach (AudioSource a in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (a.outputAudioMixerGroup == music.outputAudioMixerGroup) { a.mute = true; }
        }
    }

    // The screens are made for a whole monitor: in half a window everything gets smaller instead of cut off
    private static void FitWhole(CanvasScaler c, bool on)
    {
        if (c.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize || c.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink) { return; }
        CanvasScaler.ScreenMatchMode want = on ? CanvasScaler.ScreenMatchMode.Expand : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        if (c.screenMatchMode != want) { c.screenMatchMode = want; }
    }

    private void OnApplicationQuit()
    {
        if (!SplitScreen) { return; }
        // The next start of the game is one whole window again
        PlayerPrefs.SetInt("Screenmanager Resolution Width", fullSize.x);
        PlayerPrefs.SetInt("Screenmanager Resolution Height", fullSize.y);
        PlayerPrefs.SetInt("Screenmanager Fullscreen mode", (int)fullMode);
        PlayerPrefs.Save();
    }

    // ---------- Windows ----------

    private static RectInt Half(bool first)
    {
        int w = Display.main.systemWidth, h = Display.main.systemHeight;
        return CoopSettings.Load().splitTopAndBottom
            ? new RectInt(0, first ? 0 : h / 2, w, h / 2)
            : new RectInt(first ? 0 : w / 2, 0, w / 2, h);
    }

    private IEnumerator TakeHalf(bool first)
    {
        RectInt r = Half(first);
        Screen.SetResolution(r.width, r.height, FullScreenMode.Windowed);
        yield return null;
        yield return null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        for (int i = 0; i < 3; i++) // it can take a moment until Unity has made the window
        {
            IntPtr window = WindowOf(System.Diagnostics.Process.GetCurrentProcess().Id);
            if (window != IntPtr.Zero)
            {
                if (usualStyle == 0) { usualStyle = GetWindowLong(window, -16); }
                SetWindowLong(window, -16, unchecked((int)0x90000000)); // only the picture, no title bar
                SetWindowPos(window, IntPtr.Zero, r.x, r.y, r.width, r.height, 0x0034);
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
#endif
    }

    // Windows saves power on windows that aren't the active one, and here that is always one of the two
    private static void FullSpeed()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        var full = new Throttling { version = 1, control = 1, state = 0 };
        try { SetProcessInformation(GetCurrentProcess(), 4, ref full, Marshal.SizeOf(full)); } catch (EntryPointNotFoundException) { } // an older Windows
#endif
    }

    private IEnumerator TakeAll()
    {
        Screen.SetResolution(fullSize.x, fullSize.y, fullMode);
        yield return null;
        yield return null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        IntPtr window = WindowOf(System.Diagnostics.Process.GetCurrentProcess().Id);
        if (fullMode == FullScreenMode.Windowed && usualStyle != 0 && window != IntPtr.Zero) // its title bar back, in the middle
        {
            SetWindowLong(window, -16, usualStyle);
            int w = fullSize.x + 16, h = fullSize.y + 39;
            SetWindowPos(window, IntPtr.Zero, Mathf.Max(0, (Display.main.systemWidth - w) / 2), Mathf.Max(0, (Display.main.systemHeight - h) / 2), w, h, 0x0034);
        }
        usualStyle = 0;
#endif
    }

    // A controller works in any window, keyboard and mouse only in the active one: that is always player 1's
    private void GiveFocusBack()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        IntPtr window = other != null && !other.HasExited ? WindowOf(other.Id) : IntPtr.Zero;
        if (window != IntPtr.Zero) { SetForegroundWindow(window); }
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private delegate bool EachWindow(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EachWindow each, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);

    [StructLayout(LayoutKind.Sequential)] private struct Throttling { public uint version, control, state; }
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessInformation(IntPtr process, int what, ref Throttling value, int size);

    private static IntPtr found;
    private static uint wanted;

    private static IntPtr WindowOf(int process)
    {
        found = IntPtr.Zero;
        wanted = (uint)process;
        EnumWindows(Check, IntPtr.Zero);
        return found;
    }

    [AOT.MonoPInvokeCallback(typeof(EachWindow))]
    private static bool Check(IntPtr window, IntPtr data)
    {
        GetWindowThreadProcessId(window, out uint process);
        if (process != wanted) { return true; }
        var name = new StringBuilder(64);
        GetClassName(window, name, 64);
        if (name.ToString() != "UnityWndClass") { return true; }
        found = window;
        return false;
    }
#endif
}
