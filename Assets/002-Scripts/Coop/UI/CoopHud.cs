using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// What co-op shows during a run: the others and their health, who is down, helping up, the wait at the exit and short
/// messages. Edit the prefab Resources/Coop/CoopHud as you like.
/// </summary>
public class CoopHud : MonoBehaviour
{
    public const string PrefabPath = "Coop/CoopHud";

    [Header("The others")]
    public RectTransform list;
    [Tooltip("Copied once per teammate. Kept switched off in the prefab.")]
    public CoopPlayerRow rowTemplate;

    [Header("Short messages")]
    public CanvasGroup toastGroup;
    public TMP_Text toastText;
    public float toastSeconds = 3.5f;

    [Header("Waiting at the exit")]
    public GameObject exitPanel;
    public TMP_Text exitText;

    [Header("This player is down")]
    public GameObject downPanel;
    public TMP_Text downText;

    [Header("Helping somebody up")]
    public GameObject helpPanel;
    public TMP_Text helpText;
    [Tooltip("Its right anchor moves with the progress.")]
    public RectTransform helpFill;

    private static CoopHud instance;
    private static string waitingToast;
    private static bool missing;

    private readonly List<CoopPlayerRow> rows = new List<CoopPlayerRow>();
    private float toastUntil, exitUntil;
    private int exitBy = -1;

    private static CoopHud Get()
    {
        if (instance != null || missing) { return instance; }
        CoopHud prefab = Resources.Load<CoopHud>(PrefabPath);
        if (prefab == null)
        {
            missing = true;
            Debug.LogWarning("[Co-op] Missing prefab Resources/" + PrefabPath + " (Tools > Co-op > Build Missing Parts creates it).");
            return null;
        }
        instance = Instantiate(prefab);
        instance.name = "Co-op HUD";
        DontDestroyOnLoad(instance.gameObject);
        return instance;
    }

    private void Awake()
    {
        if (rowTemplate != null) { rowTemplate.gameObject.SetActive(false); }
        if (toastGroup != null) { toastGroup.alpha = 0f; }
        Set(exitPanel, false);
        Set(downPanel, false);
        Set(helpPanel, false);
    }

    private static void Set(GameObject go, bool on) { if (go != null && go.activeSelf != on) { go.SetActive(on); } }

    // ---------- What the rest of co-op calls ----------

    public static void Toast(string text)
    {
        CoopHud h = Get();
        if (h == null || h.toastText == null) { return; }
        h.gameObject.SetActive(true);
        h.toastText.text = text;
        h.toastUntil = Time.unscaledTime + h.toastSeconds;
    }

    public static void ShowExit(int by, float seconds)
    {
        CoopHud h = Get();
        if (h == null) { return; }
        h.exitBy = by;
        h.exitUntil = Time.time + seconds;
        Set(h.exitPanel, true);
    }

    public static void HideExit()
    {
        if (instance == null) { return; }
        instance.exitBy = -1;
        Set(instance.exitPanel, false);
    }

    public static void HideAll()
    {
        HideExit();
        if (instance == null) { return; }
        Set(instance.downPanel, false);
        Set(instance.helpPanel, false);
        instance.ShowRows(false);
    }

    /// <summary>Every frame of a run (CoopRun calls it, so the prefab appears by itself).</summary>
    public static void Tick() => Get();

    // ---------- Every frame ----------

    private void Update()
    {
        if (toastGroup != null)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, Time.unscaledTime < toastUntil ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        }

        bool on = Coop.Online && CoopRun.Ready && !CoopRun.IsOver;
        ShowRows(on);
        if (!on) { Set(exitPanel, false); Set(downPanel, false); Set(helpPanel, false); return; }

        if (exitBy >= 0 && exitText != null)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(exitUntil - Time.time));
            exitText.text = exitBy == CoopSession.MyId ? $"Waiting for the others at the exit...  {left}" : $"{CoopSession.NameOf(exitBy)} is at the exit. Going down in  {left}";
        }

        PlayerController p = PlayerController.instance;
        bool down = p != null && p.IsDown;
        Set(downPanel, down);
        if (down && downText != null) { downText.text = CoopPlayers.BeingHelped(out string by) ? by + " is helping you up..." : "A teammate can help you up"; }

        CoopAvatar fallen = CoopPlayers.CanHelp;
        Set(helpPanel, fallen != null && !down);
        if (fallen != null)
        {
            if (helpText != null) { helpText.text = "Hold to help " + CoopSession.NameOf(fallen.Id) + " up"; }
            if (helpFill != null) { helpFill.anchorMax = new Vector2(CoopPlayers.HelpProgress, helpFill.anchorMax.y); }
        }
    }

    private void ShowRows(bool on)
    {
        if (rowTemplate == null) { return; }
        int n = 0;
        if (on)
        {
            foreach (CoopAvatar a in CoopPlayers.Avatars)
            {
                if (a == null) { continue; }
                if (n == rows.Count) { rows.Add(Instantiate(rowTemplate, list != null ? list : rowTemplate.transform.parent)); }
                rows[n].gameObject.SetActive(true);
                rows[n].Show(CoopSession.NameOf(a.Id), a.IsDown ? "DOWN" : "", CoopSettings.Load().ColorOf(a.Id), a.Health);
                n++;
            }
        }
        for (int i = n; i < rows.Count; i++) { rows[i].gameObject.SetActive(false); }
    }
}
