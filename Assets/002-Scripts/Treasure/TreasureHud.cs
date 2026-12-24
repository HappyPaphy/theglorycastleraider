using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small HUD counter under the health / stamina / mana bars: one icon and count per treasure tier the player carries.
/// Hidden while carrying none. Built in code (UI Skin font via MetaUI) the first time treasure is picked up;
/// it lives in the scene, so it goes away with the run.
/// </summary>
public class TreasureHud : MonoBehaviour
{
    // Where it sits on a 1920x1080 screen (top-left, under the three stat bars)
    private static readonly Vector2 Offset = new Vector2(78f, -214f);
    private const float IconSize = 40f;
    private const float EntryWidth = 116f;
    private const float FontSize = 30f;

    private static TreasureHud instance;

    private CanvasGroup group;
    private readonly RectTransform[] entries = new RectTransform[3];
    private readonly Image[] icons = new Image[3];
    private readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[3];
    private Tween fade;

    /// <summary>Makes the HUD if it isn't there yet.</summary>
    public static void Ensure()
    {
        if (instance == null) { instance = new GameObject("TreasureHud").AddComponent<TreasureHud>(); }
    }

    private void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        RectTransform row = MetaUI.Box("Treasure", transform, new Vector2(0f, 1f), Offset, new Vector2(EntryWidth * 3f, IconSize + 8f));
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.spacing = 6f;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        TreasureSettings s = TreasureSettings.Load();
        foreach (TreasureTier tier in TreasureSettings.AllTiers)
        {
            int i = (int)tier;
            TreasureSettings.Tier info = s != null ? s.Get(tier) : null;

            RectTransform entry = MetaUI.Rect(tier.ToString(), row);
            entry.sizeDelta = new Vector2(EntryWidth, IconSize + 8f);
            entries[i] = entry;

            RectTransform iconRt = MetaUI.Box("Icon", entry, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(IconSize, IconSize));
            iconRt.pivot = new Vector2(0f, 0.5f);
            Image icon = MetaUI.Image(iconRt, Color.white);
            icon.sprite = info != null ? info.icon : null;
            icon.preserveAspect = true;
            icons[i] = icon;

            RectTransform textRt = MetaUI.Rect("Count", entry);
            MetaUI.Stretch(textRt);
            textRt.offsetMin = new Vector2(IconSize + 6f, 0f);
            TextMeshProUGUI text = MetaUI.Label(textRt, "x0", FontSize, info != null ? info.color : MetaUI.Text, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(0, 0, 0, 230);
            counts[i] = text;
        }

        TreasureBag.Changed += Redraw;
        TreasureBag.Collected += OnCollected;
        Redraw();
    }

    private void OnDestroy()
    {
        TreasureBag.Changed -= Redraw;
        TreasureBag.Collected -= OnCollected;
        fade?.Kill();
        if (instance == this) { instance = null; }
    }

    private void Redraw()
    {
        foreach (TreasureTier tier in TreasureSettings.AllTiers)
        {
            int i = (int)tier;
            int n = TreasureBag.Count(tier);
            entries[i].gameObject.SetActive(n > 0);
            counts[i].text = "x" + n;
        }

        float target = TreasureBag.TotalCount > 0 ? 1f : 0f;
        if (!Mathf.Approximately(group.alpha, target))
        {
            fade?.Kill();
            fade = group.DOFade(target, 0.25f).SetUpdate(true).SetLink(gameObject);
        }
    }

    private void OnCollected(TreasureTier tier, TreasureItem item, int amount)
    {
        RectTransform entry = entries[(int)tier];
        if (entry == null) { return; }
        entry.DOKill(true);
        entry.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6).SetUpdate(true).SetLink(entry.gameObject);
    }
}
