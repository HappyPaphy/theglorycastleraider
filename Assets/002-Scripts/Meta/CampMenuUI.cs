using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Camp (main menu): spend Emeralds on permanent unlocks. Opened from the main menu's Camp button.
/// The screen is the prefab Resources/Meta/CampMenu - open it and restyle anything (images, fonts, colours,
/// layout). The rows are copies of its Row Template (one per unlock in the Camp Catalog), the headings copies of
/// its Section Template. What is for sale is the Camp Catalog (Resources/Meta/CampCatalog).
/// Mouse and gamepad: rows are linked up/down (the list scrolls to the selected row), Cancel closes.
/// </summary>
public class CampMenuUI : MonoBehaviour
{
    public const string PrefabPath = "Meta/CampMenu";

    [Header("Parts (set in the prefab)")]
    public TMP_Text currencyText;
    [Tooltip("Runs / wins / best floor line (optional).")]
    public TMP_Text statsText;
    public TMP_Text messageText;
    public Button backButton;
    public ScrollRect scroll;
    [Tooltip("Where the rows go (has a Vertical Layout Group).")]
    public RectTransform listContent;
    [Tooltip("Copied once per unlock. Kept switched off in the prefab.")]
    public CampRowView rowTemplate;
    [Tooltip("Copied for each section heading. Kept switched off in the prefab.")]
    public TMP_Text sectionTemplate;

    [Header("Texts")]
    [Tooltip("{0} = the player's Emeralds.")]
    public string currencyFormat = "Emeralds  {0}";
    public string sectionNewPerks = "NEW PERKS";
    public string sectionAbilities = "ABILITIES";
    public string sectionBoosts = "BOOSTS";
    [Tooltip("{0} = price.")]
    public string buyFormat = "Buy  {0}";
    public string maxText = "Max";
    public string unlockedText = "Unlocked";
    public string ownedText = "Owned";
    [Tooltip("{0} = level, {1} = max level.")]
    public string levelFormat = "Lv {0} / {1}";
    public string notEnoughText = "Not enough Emeralds";

    [Header("Text colours")]
    public Color textColor = new Color(1f, 0.95f, 0.85f, 1f);
    public Color dimColor = new Color(0.78f, 0.72f, 0.6f, 1f);
    public Color goodColor = new Color(0.6f, 0.95f, 0.55f, 1f);
    public Color badColor = new Color(0.95f, 0.45f, 0.4f, 1f);

    private static CampMenuUI instance;
    public static bool IsOpen => instance != null;

    private class Row
    {
        public CampUnlock unlock;
        public CampRowView view;
    }

    private readonly List<Row> rows = new List<Row>();
    private float messageUntil;
    private Selectable returnTo;
    private GameObject lastSelected;

    public static void Open(Selectable returnTo)
    {
        if (instance != null) { return; }
        CampMenuUI prefab = Resources.Load<CampMenuUI>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[Camp] Missing prefab Resources/" + PrefabPath + " (Tools > Meta > Build Camp Catalog creates it).");
            return;
        }
        instance = Instantiate(prefab);
        instance.name = "Camp";
        instance.returnTo = returnTo;
        instance.Build();
    }

    public static void Close()
    {
        if (instance == null) { return; }
        Selectable back = instance.returnTo;
        Destroy(instance.gameObject);
        instance = null;
        if (back != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(back.gameObject); }
    }

    private void OnEnable() { MetaProgress.OnChanged += Refresh; }
    private void OnDisable() { MetaProgress.OnChanged -= Refresh; }
    private void OnDestroy() { if (instance == this) { instance = null; } }

    private void Update()
    {
        InputSchemeManager input = InputSchemeManager.instance;
        if (input != null && input.IsCancelPressed)
        {
            input.IsCancelPressed = false;
            Close();
            return;
        }

        EventSystem es = EventSystem.current;
        if (es != null)
        {
            // Keep something selected for gamepad (clicking empty space would clear it)
            if (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.transform.IsChildOf(transform))
            {
                GameObject first = FirstSelectable();
                if (first != null) { es.SetSelectedGameObject(first); }
            }
            // Gamepad / keyboard moved to another row: scroll it into view
            if (es.currentSelectedGameObject != lastSelected)
            {
                lastSelected = es.currentSelectedGameObject;
                Row row = rows.Find(r => r.view.buyButton != null && r.view.buyButton.gameObject == lastSelected);
                if (row != null) { ScrollTo((RectTransform)row.view.transform); }
            }
        }

        if (messageText != null && messageText.text.Length > 0 && Time.unscaledTime > messageUntil) { messageText.text = ""; }
    }

    private GameObject FirstSelectable()
    {
        if (rows.Count > 0 && rows[0].view.buyButton != null) { return rows[0].view.buyButton.gameObject; }
        return backButton != null ? backButton.gameObject : null;
    }

    // ---------- Building ----------

    private void Build()
    {
        if (rowTemplate != null) { rowTemplate.gameObject.SetActive(false); }
        if (sectionTemplate != null) { sectionTemplate.gameObject.SetActive(false); }
        if (messageText != null) { messageText.text = ""; }
        if (backButton != null) { backButton.onClick.AddListener(Close); }

        if (statsText != null)
        {
            string best = MetaProgress.BestFloor >= 0 ? $"Floor {MetaProgress.BestFloor / 3 + 1}-{MetaProgress.BestFloor % 3 + 1}" : "-";
            statsText.text = $"Runs {MetaProgress.Runs}   Wins {MetaProgress.Wins}   Best {best}";
        }

        Transform parent = listContent != null ? listContent : (rowTemplate != null ? rowTemplate.transform.parent : transform);
        CampUnlock.Section? lastSection = null;
        foreach (CampUnlock u in MetaUnlocks.All)
        {
            if (lastSection != u.section && sectionTemplate != null)
            {
                TMP_Text head = Instantiate(sectionTemplate, parent);
                head.name = "Section " + u.section;
                head.text = SectionTitle(u.section);
                head.gameObject.SetActive(true);
                lastSection = u.section;
            }
            if (rowTemplate == null) { continue; }

            CampRowView view = Instantiate(rowTemplate, parent);
            view.name = u.DisplayName;
            view.gameObject.SetActive(true);
            if (view.icon != null)
            {
                view.icon.sprite = u.icon;
                view.icon.gameObject.SetActive(u.icon != null);
            }
            if (view.title != null) { view.title.text = u.DisplayName; }
            if (view.description != null) { view.description.text = u.description; }

            var row = new Row { unlock = u, view = view };
            if (view.buyButton != null) { view.buyButton.onClick.AddListener(() => Buy(row)); }
            rows.Add(row);
        }

        LinkNavigation();
        Refresh();
        LayoutRebuilder.ForceRebuildLayoutImmediate(parent as RectTransform);
        if (scroll != null) { scroll.verticalNormalizedPosition = 1f; }

        GameObject firstSel = FirstSelectable();
        if (firstSel != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(firstSel); }
    }

    private string SectionTitle(CampUnlock.Section s) =>
        s == CampUnlock.Section.NewPerks ? sectionNewPerks : s == CampUnlock.Section.Abilities ? sectionAbilities : sectionBoosts;

    // Gamepad / keyboard: straight up/down through the Buy buttons, Back at the end
    private void LinkNavigation()
    {
        var buttons = new List<Selectable>();
        foreach (Row r in rows) { if (r.view.buyButton != null) { buttons.Add(r.view.buyButton); } }
        for (int i = 0; i < buttons.Count; i++)
        {
            buttons[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? buttons[i - 1] : backButton,
                selectOnDown = i < buttons.Count - 1 ? buttons[i + 1] : backButton,
            };
        }
        if (backButton != null)
        {
            backButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons.Count > 0 ? buttons[buttons.Count - 1] : null,
                selectOnDown = buttons.Count > 0 ? buttons[0] : null,
            };
        }
    }

    private void ScrollTo(RectTransform row)
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null) { return; }
        RectTransform content = scroll.content;
        float viewH = scroll.viewport.rect.height, contentH = content.rect.height;
        if (contentH <= viewH) { return; }

        // Row's top / bottom measured down from the top of the content
        Vector3[] c = new Vector3[4];
        row.GetWorldCorners(c);
        float top = content.InverseTransformPoint(c[1]).y, bottom = content.InverseTransformPoint(c[0]).y;
        float contentTop = content.rect.yMax;
        float rowTop = contentTop - top, rowBottom = contentTop - bottom;

        float pos = content.anchoredPosition.y; // how far the content is scrolled down
        if (rowTop < pos) { pos = rowTop - 32f; }                            // above the view (keep its heading)
        else if (rowBottom > pos + viewH) { pos = rowBottom - viewH + 8f; }  // below the view
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(pos, 0f, contentH - viewH));
    }

    // ---------- Buying ----------

    private void Buy(Row row)
    {
        if (MetaProgress.IsMaxed(row.unlock)) { return; }
        if (!MetaProgress.TryBuy(row.unlock))
        {
            if (messageText != null)
            {
                messageText.text = notEnoughText;
                messageText.color = badColor;
                messageUntil = Time.unscaledTime + 2f;
            }
            return;
        }
        if (messageText != null) { messageText.text = ""; }
        if (SoundManager.instance != null) { SoundManager.instance.DoorSound_Open(Vector3.zero); }
    }

    private void Refresh()
    {
        if (currencyText != null) { currencyText.text = SafeFormat(currencyFormat, MetaProgress.Emeralds); }
        foreach (Row row in rows)
        {
            CampRowView v = row.view;
            int level = MetaProgress.GetLevel(row.unlock.id);
            int max = row.unlock.MaxLevel;
            int cost = MetaProgress.NextCost(row.unlock);
            if (v.level != null)
            {
                v.level.text = max > 1 ? SafeFormat(levelFormat, level, max) : (level > 0 ? ownedText : "");
                v.level.color = level > 0 ? goodColor : dimColor;
            }
            if (v.buyLabel == null) { continue; }
            if (cost < 0)
            {
                v.buyLabel.text = max > 1 ? maxText : unlockedText;
                v.buyLabel.color = goodColor;
            }
            else
            {
                v.buyLabel.text = SafeFormat(buyFormat, cost);
                v.buyLabel.color = MetaProgress.Emeralds >= cost ? textColor : badColor;
            }
        }
    }

    private static string SafeFormat(string format, params object[] args)
    {
        try { return string.Format(format ?? "", args); }
        catch (System.FormatException) { return format; }
    }
}
