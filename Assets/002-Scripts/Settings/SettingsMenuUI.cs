using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Settings screen (main menu and pause menu). The screen is the prefab Resources/Settings/SettingsMenu -
/// open it and restyle anything. Its tab buttons are copies of the Tab Template and its rows copies of the
/// Section / Slider / Choice / Key / Button Row templates (see SettingsRowView).
/// Tabs: Display, Audio, Controls, Key Bindings. Every change is applied and saved at once.
/// Mouse, keyboard and gamepad: up / down through the rows, left / right changes a value, LB / RB (or Q / E)
/// switch tabs, Cancel closes.
/// </summary>
public class SettingsMenuUI : MonoBehaviour
{
    public const string PrefabPath = "Settings/SettingsMenu";

    [Header("Parts (set in the prefab)")]
    public RectTransform tabBar;
    public Button tabTemplate;
    public ScrollRect scroll;
    public RectTransform listContent;
    public TMP_Text sectionTemplate;
    public SettingsRowView sliderRowTemplate;
    public SettingsRowView choiceRowTemplate;
    public SettingsRowView keyRowTemplate;
    public SettingsRowView buttonRowTemplate;
    [Tooltip("Hint line at the bottom (e.g. while waiting for a key).")]
    public TMP_Text hintText;
    public Button backButton;

    [Header("Audio")]
    [Tooltip("The game's main Audio Mixer (Master / SFX / Music).")]
    public AudioMixer mixer;

    [Header("Tab colours")]
    public Color tabSelectedColor = new Color(0.55f, 0.42f, 0.22f, 1f);
    public Color tabColor = new Color(0.25f, 0.19f, 0.12f, 1f);

    [Header("Texts")]
    public string tabDisplay = "Display";
    public string tabAudio = "Audio";
    public string tabControls = "Controls";
    public string tabKeys = "Key Bindings";
    public string onText = "On";
    public string offText = "Off";
    public string unlimitedText = "Unlimited";
    public string waitingText = "Press a key...";
    public string rebindHint = "Press the new key or button.  Esc / Start to cancel.";
    public string keysHint = "Select a key to change it.";
    public string resetKeysText = "Reset all keys to default";
    public string unboundText = "-";

    private static SettingsMenuUI instance;
    public static bool IsOpen => instance != null;

    private enum Tab { Display, Audio, Controls, Keys }
    private static readonly Tab[] Tabs = { Tab.Display, Tab.Audio, Tab.Controls, Tab.Keys };

    private Tab tab = Tab.Display;
    private readonly List<Button> tabButtons = new List<Button>();
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<Selectable[]> navRows = new List<Selectable[]>(); // one entry per row, its selectables left to right
    private readonly List<Action> refreshers = new List<Action>();

    private Selectable returnTo;
    private Action onClosed;
    private InputActionRebindingExtensions.RebindingOperation rebind;
    private int swallowInputFrames;

    /// <summary>Opens the Settings screen; returnTo gets the selection back when it closes.</summary>
    public static void Open(Selectable returnTo, Action onClosed = null)
    {
        if (instance != null) { return; }
        SettingsMenuUI prefab = Resources.Load<SettingsMenuUI>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[Settings] Missing prefab Resources/" + PrefabPath + " (Tools > Settings > Build Settings Menu creates it).");
            return;
        }
        instance = Instantiate(prefab);
        instance.name = "Settings";
        instance.BringToFront();
        instance.returnTo = returnTo;
        instance.onClosed = onClosed;
        instance.Build();
    }

    [Tooltip("Never drawn above this sorting order (the loading screen is 1500).")]
    public int maxSortingOrder = 1400;

    // In front of whatever menu opened it (the pause menu canvases go up to 1000), below the loading screen
    private void BringToFront()
    {
        Canvas own = GetComponent<Canvas>();
        if (own == null) { return; }
        int top = own.sortingOrder;
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == own || !c.isRootCanvas || !c.isActiveAndEnabled || c.sortingOrder >= maxSortingOrder) { continue; }
            top = Mathf.Max(top, c.sortingOrder + 10);
        }
        own.sortingOrder = Mathf.Min(top, maxSortingOrder);
    }

    public static void Close()
    {
        if (instance == null) { return; }
        SettingsMenuUI s = instance;
        s.CancelRebind();
        VolumeSettings.SaveIfDirty(true);
        PlayerPrefs.Save();
        instance = null;
        Destroy(s.gameObject);
        if (s.returnTo != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(s.returnTo.gameObject); }
        s.onClosed?.Invoke();
    }

    private void OnDestroy()
    {
        CancelRebind();
        if (instance == this) { instance = null; }
    }

    private void Update()
    {
        InputSchemeManager input = InputSchemeManager.instance;

        // While waiting for a new key (and a moment after), Esc / Start / Cancel belong to the rebind
        if (rebind != null || swallowInputFrames > 0)
        {
            if (swallowInputFrames > 0) { swallowInputFrames--; }
            if (input != null) { input.IsCancelPressed = false; input.IsPausePressed = false; }
            return;
        }

        if (input != null && (input.IsCancelPressed || input.IsPausePressed))
        {
            input.IsCancelPressed = false;
            input.IsPausePressed = false;
            Close();
            return;
        }

        // Tabs: LB / RB on a gamepad, Q / E on the keyboard
        int dir = 0;
        Gamepad pad = Gamepad.current;
        if (pad != null) { if (pad.leftShoulder.wasPressedThisFrame) { dir = -1; } else if (pad.rightShoulder.wasPressedThisFrame) { dir = 1; } }
        Keyboard kb = Keyboard.current;
        if (kb != null) { if (kb.qKey.wasPressedThisFrame) { dir = -1; } else if (kb.eKey.wasPressedThisFrame) { dir = 1; } }
        if (dir != 0) { ShowTab(Tabs[(Array.IndexOf(Tabs, tab) + dir + Tabs.Length) % Tabs.Length], true); }

        // Keep something selected for gamepad (clicking empty space would clear it), scroll it into view
        EventSystem es = EventSystem.current;
        if (es != null)
        {
            GameObject sel = es.currentSelectedGameObject;
            if (sel == null || !sel.transform.IsChildOf(transform)) { SelectFirst(); }
            else if (listContent != null && sel.transform.IsChildOf(listContent)) { ScrollTo(sel.transform as RectTransform); }
        }
    }

    // =========================================================
    // BUILDING
    // =========================================================

    private void Build()
    {
        foreach (Component t in new Component[] { tabTemplate, sectionTemplate, sliderRowTemplate, choiceRowTemplate, keyRowTemplate, buttonRowTemplate })
        {
            if (t != null) { t.gameObject.SetActive(false); }
        }
        if (backButton != null) { backButton.onClick.AddListener(Close); }

        string[] names = { tabDisplay, tabAudio, tabControls, tabKeys };
        if (tabTemplate != null)
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                Tab t = Tabs[i];
                Button b = Instantiate(tabTemplate, tabBar != null ? tabBar : tabTemplate.transform.parent);
                b.name = "Tab " + t;
                b.gameObject.SetActive(true);
                TMP_Text l = b.GetComponentInChildren<TMP_Text>(true);
                if (l != null) { l.text = names[i]; }
                b.onClick.AddListener(() => ShowTab(t, false));
                tabButtons.Add(b);
            }
        }
        ShowTab(Tab.Display, true);
    }

    private void ShowTab(Tab t, bool selectFirstRow)
    {
        CancelRebind();
        tab = t;
        foreach (GameObject g in spawned) { if (g != null) { Destroy(g); } }
        spawned.Clear();
        navRows.Clear();
        refreshers.Clear();
        SetHint("");

        switch (t)
        {
            case Tab.Display: BuildDisplay(); break;
            case Tab.Audio: BuildAudio(); break;
            case Tab.Controls: BuildControls(); break;
            case Tab.Keys: BuildKeys(); break;
        }

        for (int i = 0; i < tabButtons.Count; i++)
        {
            if (tabButtons[i].targetGraphic != null) { tabButtons[i].targetGraphic.color = Tabs[i] == tab ? tabSelectedColor : tabColor; }
        }

        RefreshAll();
        LinkNavigation();
        if (listContent != null) { LayoutRebuilder.ForceRebuildLayoutImmediate(listContent); }
        if (scroll != null) { scroll.verticalNormalizedPosition = 1f; }

        if (EventSystem.current != null)
        {
            if (selectFirstRow) { SelectFirst(); }
            else { EventSystem.current.SetSelectedGameObject(tabButtons[Array.IndexOf(Tabs, t)].gameObject); }
        }
    }

    private void SelectFirst()
    {
        if (EventSystem.current == null) { return; }
        GameObject first = navRows.Count > 0 ? navRows[0][0].gameObject : (backButton != null ? backButton.gameObject : null);
        if (first != null) { EventSystem.current.SetSelectedGameObject(first); }
    }

    private void RefreshAll() { foreach (Action a in refreshers) { a(); } }

    // ---------- Display ----------

    private void BuildDisplay()
    {
        AddSection("Screen");
        AddChoice("Window Mode", () => GameSettings.ModeNames[GameSettings.ModeIndex],
            d => GameSettings.SetMode((GameSettings.ModeIndex + d + GameSettings.Modes.Length) % GameSettings.Modes.Length));

        List<Vector2Int> res = GameSettings.Resolutions();
        AddChoice("Resolution", () => { Vector2Int r = GameSettings.CurrentResolution; return $"{r.x} x {r.y}"; },
            d =>
            {
                int i = res.IndexOf(GameSettings.CurrentResolution);
                if (i < 0) { i = res.Count - 1; }
                GameSettings.SetResolution(res[Mathf.Clamp(i + d, 0, res.Count - 1)]);
            });

        AddSection("Performance");
        AddChoice("VSync", () => GameSettings.VSync ? onText : offText, d => GameSettings.SetVSync(!GameSettings.VSync));
        AddChoice("Frame Rate Limit", () => { int f = GameSettings.FpsCaps[GameSettings.FpsCapIndex]; return f < 0 ? unlimitedText : f + " FPS"; },
            d => GameSettings.SetFpsCap(Mathf.Clamp(GameSettings.FpsCapIndex + d, 0, GameSettings.FpsCaps.Length - 1)));
        string[] q = QualitySettings.names;
        if (q.Length > 0)
        {
            AddChoice("Quality", () => q[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, q.Length - 1)],
                d => GameSettings.SetQuality(Mathf.Clamp(QualitySettings.GetQualityLevel() + d, 0, q.Length - 1)));
        }

        // Video options, applied to the game at once (VideoSettings)
        AddSection("Camera");
        AddSlider("Field of View", VideoSettings.FovMin, VideoSettings.FovMax, VideoSettings.Fov, v => VideoSettings.Fov = v, v => Mathf.Round(v).ToString("0"));
        AddSlider("Camera Shake", 0f, 1f, VideoSettings.Shake, v => VideoSettings.Shake = v, Percent);
        AddSlider("Head Bob", 0f, 1f, VideoSettings.HeadBob, v => VideoSettings.HeadBob = v, Percent);

        AddSection("Image");
        AddSlider("Brightness", -1f, 1f, VideoSettings.Brightness, v => VideoSettings.Brightness = v, v => (v >= 0f ? "+" : "") + Mathf.RoundToInt(v * 100f));
        AddChoice("Pixel Look", () => VideoSettings.PixelNames[VideoSettings.PixelLook],
            d => VideoSettings.PixelLook = Mathf.Clamp(VideoSettings.PixelLook + d, 0, VideoSettings.PixelNames.Length - 1));
        AddChoice("Bloom", () => VideoSettings.Bloom ? onText : offText, d => VideoSettings.Bloom = !VideoSettings.Bloom);
        AddSlider("Screen Effects", 0f, 1f, VideoSettings.ScreenEffects, v => VideoSettings.ScreenEffects = v, Percent);
        AddChoice("Show FPS", () => VideoSettings.ShowFps ? onText : offText, d => VideoSettings.ShowFps = !VideoSettings.ShowFps);
    }

    private static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

    // ---------- Audio ----------

    private void BuildAudio()
    {
        AddSection("Volume");
        VolumeSlider("Master", VolumeSettings.Channel.Master);
        VolumeSlider("Sound Effects", VolumeSettings.Channel.SFX);
        VolumeSlider("Music", VolumeSettings.Channel.Music);
    }

    private void VolumeSlider(string title, VolumeSettings.Channel c)
    {
        AddSlider(title, 0f, 1f, VolumeSettings.Get(c), v => VolumeSettings.Set(c, v, mixer), v => Mathf.RoundToInt(v * 100f) + "%");
    }

    // ---------- Controls ----------

    private void BuildControls()
    {
        AddSection("Look sensitivity");
        AddSlider("Mouse", LookSensitivity.Min, LookSensitivity.Max, LookSensitivity.Mouse, v => LookSensitivity.Mouse = v, v => v.ToString("0.00") + "x");
        AddSlider("Controller", LookSensitivity.Min, LookSensitivity.Max, LookSensitivity.Controller, v => LookSensitivity.Controller = v, v => v.ToString("0.00") + "x");
    }

    // ---------- Key bindings ----------

    private static readonly (string action, string part, string title)[] KeyList =
    {
        ("Move", "up", "Move Forward"), ("Move", "down", "Move Back"), ("Move", "left", "Move Left"), ("Move", "right", "Move Right"),
        ("Jump", null, "Jump"), ("Sprint", null, "Sprint"), ("Dash", null, "Dash / Slide"), ("Sneak", null, "Sneak"),
        ("LeftHand", null, "Left Hand Attack"), ("RightHand", null, "Right Hand Attack"), ("Kick", null, "Kick"),
        ("ToggleTwoHanded_Left", null, "Two-Handed (Left)"), ("ToggleTwoHanded_Right", null, "Two-Handed (Right)"),
        ("Interact", null, "Interact"), ("InteractDoor", null, "Open / Close Door"), ("Reload", null, "Reload / Use"),
        ("SwitchWeaponLeft", null, "Weapon Slot 1"), ("SwitchWeaponRight", null, "Weapon Slot 2"),
        ("SwitchWeaponUp", null, "Weapon Slot 3"), ("SwitchWeaponDown", null, "Weapon Slot 4"),
        ("Minimap", null, "Minimap"), ("Loadout", null, "Loadout"), ("Pause", null, "Pause"),
    };

    private void BuildKeys()
    {
        InputActionAsset asset = Actions;
        if (asset == null) { AddSection("Key bindings aren't available here."); return; }

        AddSection("Keyboard & Mouse   /   Gamepad");
        foreach (var (actionName, part, title) in KeyList)
        {
            InputAction action = asset.FindAction("Player/" + actionName);
            if (action == null) { continue; }
            int kb = FindBinding(action, part, true);
            int pad = part == null ? FindBinding(action, null, false) : -1; // the stick moves on a gamepad
            if (kb < 0 && pad < 0) { continue; }
            AddKeyRow(title, action, kb, pad);
        }

        AddButtonRow(resetKeysText, () =>
        {
            KeyBindings.ResetAll(Actions);
            RefreshAll();
        });
        SetHint(keysHint);
    }

    private static InputActionAsset Actions =>
        InputSchemeManager.instance != null && InputSchemeManager.instance.playerControls != null ? InputSchemeManager.instance.playerControls.asset : null;

    // The binding of an action for keyboard / mouse or for gamepad (a composite part when part is set)
    private static int FindBinding(InputAction action, string part, bool keyboard)
    {
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding b = bindings[i];
            if (b.isComposite) { continue; }
            if (part != null && (!b.isPartOfComposite || !string.Equals(b.name, part, StringComparison.OrdinalIgnoreCase))) { continue; }
            if (part == null && b.isPartOfComposite) { continue; }
            string path = b.path ?? "";
            bool isKb = path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>") || (b.groups != null && b.groups.Contains("Keyboard&Mouse") && !path.StartsWith("<Gamepad>"));
            bool isPad = path.StartsWith("<Gamepad>") || (b.groups != null && b.groups.Contains("Gamepad") && !isKb);
            if (keyboard ? isKb : isPad) { return i; }
        }
        return -1;
    }

    private void StartRebind(InputAction action, int bindingIndex, bool keyboard, TMP_Text label)
    {
        CancelRebind();
        if (action == null || bindingIndex < 0) { return; }

        bool wasEnabled = action.enabled;
        action.Disable();
        if (label != null) { label.text = waitingText; }
        SetHint(rebindHint);

        var op = action.PerformInteractiveRebinding(bindingIndex)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Pointer>/position")
            .WithControlsExcluding("<Pointer>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .OnMatchWaitForAnother(0.1f);
        if (keyboard)
        {
            op.WithControlsExcluding("<Gamepad>").WithCancelingThrough("<Keyboard>/escape");
        }
        else
        {
            op.WithControlsHavingToMatchPath("<Gamepad>").WithCancelingThrough("<Gamepad>/start");
        }

        void Finish(InputActionRebindingExtensions.RebindingOperation o)
        {
            o.Dispose();
            if (rebind == o) { rebind = null; }
            if (wasEnabled) { action.Enable(); }
            swallowInputFrames = 3; // the key that ended it shouldn't also close / pause
            KeyBindings.Save(Actions);
            SetHint(keysHint);
            RefreshAll();
        }

        rebind = op.OnComplete(Finish).OnCancel(Finish);
        rebind.Start();
    }

    private void CancelRebind()
    {
        if (rebind == null) { return; }
        var op = rebind;
        rebind = null;
        op.Cancel(); // OnCancel -> Finish disposes it
    }

    // =========================================================
    // ROWS (copies of the prefab's templates)
    // =========================================================

    private Transform ListParent => listContent != null ? listContent : transform;

    private T Spawn<T>(T template, string name) where T : Component
    {
        T c = Instantiate(template, ListParent);
        c.name = name;
        c.gameObject.SetActive(true);
        spawned.Add(c.gameObject);
        return c;
    }

    private void AddSection(string title)
    {
        if (sectionTemplate == null) { return; }
        TMP_Text t = Spawn(sectionTemplate, "Section " + title);
        t.text = title;
    }

    private void AddSlider(string title, float min, float max, float value, Action<float> onChange, Func<float, string> format)
    {
        if (sliderRowTemplate == null || sliderRowTemplate.slider == null) { return; }
        SettingsRowView row = Spawn(sliderRowTemplate, title);
        if (row.label != null) { row.label.text = title; }
        Slider s = row.slider;
        s.minValue = min;
        s.maxValue = max;
        s.wholeNumbers = false;
        s.SetValueWithoutNotify(value);
        void Show(float v) { if (row.valueText != null) { row.valueText.text = format(v); } }
        Show(value);
        s.onValueChanged.AddListener(v => { onChange(v); Show(v); });
        navRows.Add(new Selectable[] { s });
    }

    private void AddChoice(string title, Func<string> current, Action<int> step)
    {
        if (choiceRowTemplate == null) { return; }
        SettingsRowView row = Spawn(choiceRowTemplate, title);
        if (row.label != null) { row.label.text = title; }
        void Refresh() { if (row.valueText != null) { row.valueText.text = current(); } }
        void Step(int d) { step(d); RefreshAll(); }
        row.onStep = Step;
        if (row.leftButton != null) { row.leftButton.onClick.AddListener(() => Step(-1)); }
        if (row.rightButton != null) { row.rightButton.onClick.AddListener(() => Step(1)); }
        if (row.rowSelectable is Button rb) { rb.onClick.AddListener(() => Step(1)); } // click / Submit = next value
        refreshers.Add(Refresh);
        Selectable focus = row.rowSelectable != null ? row.rowSelectable : (Selectable)row.rightButton;
        if (focus != null) { navRows.Add(new[] { focus }); }
    }

    private void AddKeyRow(string title, InputAction action, int kbIndex, int padIndex)
    {
        if (keyRowTemplate == null) { return; }
        SettingsRowView row = Spawn(keyRowTemplate, title);
        if (row.label != null) { row.label.text = title; }

        void Refresh()
        {
            if (row.keyboardLabel != null) { row.keyboardLabel.text = kbIndex >= 0 ? Display(action, kbIndex) : unboundText; }
            if (row.gamepadLabel != null) { row.gamepadLabel.text = padIndex >= 0 ? Display(action, padIndex) : unboundText; }
        }
        refreshers.Add(Refresh);

        var cells = new List<Selectable>();
        if (row.keyboardButton != null)
        {
            row.keyboardButton.interactable = kbIndex >= 0;
            row.keyboardButton.onClick.AddListener(() => StartRebind(action, kbIndex, true, row.keyboardLabel));
            if (kbIndex >= 0) { cells.Add(row.keyboardButton); }
        }
        if (row.gamepadButton != null)
        {
            row.gamepadButton.interactable = padIndex >= 0;
            row.gamepadButton.onClick.AddListener(() => StartRebind(action, padIndex, false, row.gamepadLabel));
            if (padIndex >= 0) { cells.Add(row.gamepadButton); }
        }
        if (cells.Count > 0) { navRows.Add(cells.ToArray()); }
    }

    private string Display(InputAction action, int index)
    {
        string s = action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        return string.IsNullOrEmpty(s) ? unboundText : s;
    }

    private void AddButtonRow(string title, Action onClick)
    {
        if (buttonRowTemplate == null || buttonRowTemplate.button == null) { return; }
        SettingsRowView row = Spawn(buttonRowTemplate, title);
        if (row.buttonLabel != null) { row.buttonLabel.text = title; }
        row.button.onClick.AddListener(() => onClick());
        navRows.Add(new Selectable[] { row.button });
    }

    private void SetHint(string text) { if (hintText != null) { hintText.text = text; } }

    // =========================================================
    // NAVIGATION / SCROLLING
    // =========================================================

    // Tabs on top, then the rows (up / down keep the column where they can), Back at the bottom
    private void LinkNavigation()
    {
        Selectable currentTab = tabButtons.Count > 0 ? tabButtons[Array.IndexOf(Tabs, tab)] : null;
        Selectable firstRow = navRows.Count > 0 ? navRows[0][0] : backButton;
        Selectable lastRow = navRows.Count > 0 ? navRows[navRows.Count - 1][0] : currentTab;

        for (int i = 0; i < tabButtons.Count; i++)
        {
            tabButtons[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = tabButtons[(i - 1 + tabButtons.Count) % tabButtons.Count],
                selectOnRight = tabButtons[(i + 1) % tabButtons.Count],
                selectOnDown = firstRow,
                selectOnUp = backButton,
            };
        }

        for (int r = 0; r < navRows.Count; r++)
        {
            Selectable[] cells = navRows[r];
            for (int c = 0; c < cells.Length; c++)
            {
                Selectable up = r > 0 ? Cell(navRows[r - 1], c) : currentTab;
                Selectable down = r < navRows.Count - 1 ? Cell(navRows[r + 1], c) : backButton;
                bool ownsLeftRight = cells[c] is Slider || (cells.Length == 1 && cells[c].GetComponent<SettingsRowView>() != null);
                cells[c].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = up,
                    selectOnDown = down,
                    selectOnLeft = ownsLeftRight || c == 0 ? null : cells[c - 1],
                    selectOnRight = ownsLeftRight || c == cells.Length - 1 ? null : cells[c + 1],
                };
            }
        }

        if (backButton != null)
        {
            backButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = lastRow, selectOnDown = currentTab };
        }
    }

    private static Selectable Cell(Selectable[] row, int column) => row[Mathf.Clamp(column, 0, row.Length - 1)];

    private void ScrollTo(RectTransform target)
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null || target == null) { return; }
        // Scroll by the row, not the button inside it
        Transform t = target;
        while (t.parent != null && t.parent != scroll.content) { t = t.parent; }
        RectTransform row = t as RectTransform;
        if (row == null) { return; }

        RectTransform content = scroll.content;
        float viewH = scroll.viewport.rect.height, contentH = content.rect.height;
        if (contentH <= viewH) { return; }
        Vector3[] c = new Vector3[4];
        row.GetWorldCorners(c);
        float contentTop = content.rect.yMax;
        float rowTop = contentTop - content.InverseTransformPoint(c[1]).y;
        float rowBottom = contentTop - content.InverseTransformPoint(c[0]).y;
        float pos = content.anchoredPosition.y;
        if (rowTop < pos) { pos = rowTop - 8f; }
        else if (rowBottom > pos + viewH) { pos = rowBottom - viewH + 8f; }
        else { return; }
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(pos, 0f, contentH - viewH));
    }
}
