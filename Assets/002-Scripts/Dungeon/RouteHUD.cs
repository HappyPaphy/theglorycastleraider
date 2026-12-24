using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Route panel shown while standing on an exit (where it leads: name, icon, what the next floor gives) and a
/// banner when you arrive on a route's floor. The prefab is Resources/Dungeon/RouteHUD (made from your UI Skin).
/// </summary>
public class RouteHUD : MonoBehaviour
{
    [Header("Exit panel")]
    public CanvasGroup panel;
    public Image panelIcon;
    public TMP_Text panelTitle;
    public TMP_Text panelDescription;

    [Header("Arrival banner")]
    public CanvasGroup arrival;
    public TMP_Text arrivalTitle;
    public TMP_Text arrivalDescription;
    public float arrivalSeconds = 3.5f;
    [Tooltip("Pause (seconds) between the \"Floor X-Y\" title fading out and the banner fading in.")]
    [Min(0f)] public float afterFloorTitle = 0.25f;

    private Coroutine panelFade, arrivalRoutine;

    private void Awake()
    {
        if (panel != null) { panel.alpha = 0f; }
        if (arrival != null) { arrival.alpha = 0f; }
    }

    public void ShowPanel(string title, string description, Sprite icon, Color color)
    {
        if (panel == null) { return; }
        if (panelTitle != null) { panelTitle.text = title; panelTitle.color = color; }
        if (panelDescription != null) { panelDescription.text = description; }
        if (panelIcon != null) { panelIcon.sprite = icon; panelIcon.enabled = icon != null; }
        Fade(1f);
    }

    public void HidePanel() => Fade(0f);

    public void ShowArrival(string title, string description, Color color)
    {
        if (arrival == null) { return; }
        if (arrivalTitle != null) { arrivalTitle.text = title; arrivalTitle.color = color; }
        if (arrivalDescription != null) { arrivalDescription.text = description; }
        if (arrivalRoutine != null) { StopCoroutine(arrivalRoutine); }
        arrivalRoutine = StartCoroutine(Arrival());
    }

    public void HideAll()
    {
        StopAllCoroutines();
        panelFade = arrivalRoutine = null;
        if (panel != null) { panel.alpha = 0f; }
        if (arrival != null) { arrival.alpha = 0f; }
    }

    private void Fade(float to)
    {
        if (panelFade != null) { StopCoroutine(panelFade); }
        panelFade = StartCoroutine(FadeTo(panel, to, 0.2f));
    }

    private static IEnumerator FadeTo(CanvasGroup g, float to, float seconds)
    {
        float from = g.alpha;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
        g.alpha = to;
    }

    private IEnumerator Arrival()
    {
        yield return new WaitForSecondsRealtime(0.8f); // after the black fade

        // Not over the "Floor X-Y" title: wait until it has faded out (in game time, like the title; capped so it can't hang)
        float waited = 0f;
        while (RoguelikeManager.IsFloorTitleShowing && waited < 8f)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (waited > 0f) { yield return new WaitForSecondsRealtime(afterFloorTitle); }

        yield return FadeTo(arrival, 1f, 0.3f);
        yield return new WaitForSecondsRealtime(arrivalSeconds);
        yield return FadeTo(arrival, 0f, 0.6f);
        arrivalRoutine = null;
    }
}
