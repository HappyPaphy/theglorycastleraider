using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shop window. Loaded from Resources/UI/ShopUI the first time a shop opens, so no scene setup is needed.
/// Pauses the game like the perk selection. Two tabs over the list: BUY (the shop's stock) and SELL (the treasure
/// carried). Submit / click buys or sells, Q / E or LB / RB (or left / right) switch tabs, Cancel leaves.
/// Gems are set into treasure in the loadout screen's Treasure tab, not here.
/// </summary>
public class ShopUI : MonoBehaviour
{
    private const string ResourcePath = "UI/ShopUI";

    [Header("Panel")]
    [SerializeField] private CanvasGroup panelRoot;
    [SerializeField] private RectTransform window;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private TMP_Text messageText;
    [Tooltip("The controls line at the bottom (found by the name 'Hint' when empty).")]
    [SerializeField] private TMP_Text hintText;

    [Header("List")]
    [SerializeField] private Transform listContent;
    [SerializeField] private ShopRowUI rowTemplate;

    [Header("Details")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private TMP_Text detailName;
    [SerializeField] private TMP_Text detailDescription;
    [SerializeField] private TMP_Text detailPrice;
    [SerializeField] private TMP_Text detailOwned;

    [Header("Colors")]
    [SerializeField] private Color affordableColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField] private Color tooExpensiveColor = new Color(0.85f, 0.3f, 0.25f);
    [SerializeField] private Color soldOutColor = new Color(0.5f, 0.5f, 0.5f);
    [SerializeField] private Color successColor = new Color(0.55f, 0.9f, 0.45f);

    [Header("Timing")]
    [SerializeField] private float fadeDuration = 0.2f;
    [Tooltip("Ignore Submit for a moment after opening, so the Interact press that opened the shop can't buy something.")]
    [SerializeField] private float inputGuard = 0.2f;

    [Header("Tabs (Buy / Sell, above the list)")]
    [SerializeField] private string buyTabName = "BUY";
    [SerializeField] private string sellTabName = "SELL";
    [Tooltip("Optional: a Button in this prefab to copy for each tab (its text child gets the name); style it there. " +
             "Empty = tabs made from the UI Skin's button art.")]
    [SerializeField] private Button tabTemplate;
    [SerializeField] private float tabWidth = 190f;
    [SerializeField] private float tabHeight = 52f;
    [Tooltip("Space between the tabs and the list (the list is made this much + the tab height shorter at the top).")]
    [SerializeField] private float tabGap = 10f;
    [SerializeField] private float tabFontSize = 30f;
    [SerializeField] private Color tabActiveColor = Color.white;
    [SerializeField] private Color tabIdleColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [Tooltip("Controls line while on the Buy tab (empty = keep the prefab's text).")]
    [SerializeField] private string hintBuy = "Submit / Click: Buy        Q / E  LB / RB: Tabs        Cancel: Leave";
    [Tooltip("Controls line while on the Sell tab (empty = keep the prefab's text).")]
    [SerializeField] private string hintSell = "Submit / Click: Sell        Q / E  LB / RB: Tabs        Cancel: Leave";

    [Header("Selling treasure")]
    [Tooltip("Name of the row that sells every treasure carried at once (shown when carrying 2+ kinds).")]
    [SerializeField] private string sellAllName = "Sell all treasure";
    [Tooltip("Put before a treasure's name on its sell row.")]
    [SerializeField] private string sellPrefix = "Sell ";
    [TextArea]
    [SerializeField] private string sellNote = "Treasure you haven't sold is lost if you die.";
    [Tooltip("Most item lines listed in the details of a sell row (the rest are added up on one line), so the note still fits.")]
    [Min(1)] [SerializeField] private int maxSellLines = 4;
    [Tooltip("The Sell tab's only row while carrying no treasure.")]
    [SerializeField] private string noTreasureName = "No treasure to sell";
    [TextArea]
    [SerializeField] private string noTreasureText = "Treasure drops from boxes and enemies. Bring it here and sell it for coins.";
    [Tooltip("The Buy tab's only row when the shop has no stock.")]
    [SerializeField] private string noStockName = "Nothing for sale";
    [Tooltip("Shown when the Sell tab opens while a carried gem fits a carried treasure.")]
    [SerializeField] private string gemTip = "Your gems fit your treasure: set them in the loadout's Treasure tab before you sell!";

    private enum ShopTab { Buy, Sell }

    // One line of the list: sell treasure (all / one tier), buy a stock slot, or the tab's "nothing here" line
    private enum RowKind { SellAll, SellTier, Stock, Empty }
    private struct RowEntry
    {
        public RowKind kind;
        public TreasureTier tier;
        public int stockIndex;
    }

    private static ShopUI instance;
    private readonly List<ShopRowUI> rows = new List<ShopRowUI>();
    private readonly List<RowEntry> entries = new List<RowEntry>();
    private readonly List<Button> tabButtons = new List<Button>();
    private ShopTab tab = ShopTab.Buy;
    private Color detailNameColor = Color.white;
    private ShopKeeper keeper;
    private int selectedIndex;
    private bool isOpen;
    private bool isClosing;
    private Tween messageTween;

    /// <summary>True while the shop window is up (checked by other panels / input).</summary>
    public static bool IsOpen => instance != null && (instance.isOpen || instance.isClosing);

    public static void Open(ShopKeeper shopKeeper)
    {
        if (instance == null)
        {
            ShopUI prefab = Resources.Load<ShopUI>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogError("[ShopUI] Missing prefab at Resources/" + ResourcePath);
                return;
            }
            instance = Instantiate(prefab);
            instance.name = "ShopUI";
        }

        instance.Show(shopKeeper);
    }

    private ScrollRect listScroll;

    private void Awake()
    {
        MakeListScroll();
        BuildTabs();
        if (rowTemplate != null) { rowTemplate.gameObject.SetActive(false); }
        if (detailName != null) { detailNameColor = detailName.color; }
        if (hintText == null && window != null)
        {
            Transform h = window.Find("Hint");
            if (h != null) { hintText = h.GetComponent<TMP_Text>(); }
        }
        SetVisible(false, instant: true);
    }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; }
        if (isOpen) { Coop.SetTimeScale(1f); }
    }

    private void Update()
    {
        if (!isOpen || isClosing) { return; }

        InputSchemeManager input = InputSchemeManager.instance;
        if (input == null) { return; }

        if (input.IsCancelPressed)
        {
            input.IsCancelPressed = false;
            Close();
            return;
        }

        // Switch tabs: Q / E, LB / RB, or left / right (the list itself only goes up / down)
        if (panelRoot.interactable && TabInput() != 0) { ShowTab(tab == ShopTab.Buy ? ShopTab.Sell : ShopTab.Buy); }

        // Keep something selected for keyboard / gamepad (clicking empty space clears the selection)
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && rows.Count > 0)
        {
            Select(Mathf.Clamp(selectedIndex, 0, rows.Count - 1));
        }
    }

    private static int TabInput()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        if (kb != null && (kb.qKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)) { return -1; }
        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)) { return 1; }
        if (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame)) { return -1; }
        if (pad != null && (pad.rightShoulder.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame)) { return 1; }
        return 0;
    }

    // =========================================================
    // OPEN / CLOSE
    // =========================================================

    private void Show(ShopKeeper shopKeeper)
    {
        if (isOpen) { return; }

        keeper = shopKeeper;
        isOpen = true;
        isClosing = false;
        selectedIndex = 0;
        // Carrying treasure: start on Sell (sell first, then buy with the coins)
        tab = TreasureSettings.Load() != null && TreasureBag.TotalCount > 0 ? ShopTab.Sell : ShopTab.Buy;

        if (titleText != null) { titleText.text = keeper.ShopName; }
        if (messageText != null) { messageText.text = string.Empty; }

        BuildRows();
        RefreshAll();
        RefreshTabs();
        if (tab == ShopTab.Sell) { TipGems(); }

        Coop.SetTimeScale(0f);
        SetVisible(true, instant: false);

        // Switch the input maps to UI (Cancel / Submit only fire while the UI map is active)
        NotifyInputChange();

        if (window != null)
        {
            window.localScale = Vector3.one * 0.94f;
            window.DOScale(1f, fadeDuration).SetEase(Ease.OutBack).SetUpdate(true);
        }

        StartCoroutine(EnableInputAfterGuard());
    }

    private IEnumerator EnableInputAfterGuard()
    {
        panelRoot.interactable = false;
        yield return new WaitForSecondsRealtime(inputGuard);

        if (!isOpen) { yield break; }
        if (InputSchemeManager.instance != null) { InputSchemeManager.instance.IsSubmitPressed = false; }
        panelRoot.interactable = true;
        if (rows.Count > 0) { Select(0); }
    }

    public void Close()
    {
        if (!isOpen || isClosing) { return; }
        StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        isClosing = true;
        SetVisible(false, instant: false);
        if (EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(null); }

        yield return new WaitForSecondsRealtime(fadeDuration);

        Coop.SetTimeScale(1f);
        isOpen = false;

        // Wait a frame so the same Interact / Cancel press can't reopen the shop or the pause menu
        yield return null;
        if (InputSchemeManager.instance != null)
        {
            InputSchemeManager.instance.IsInteractPressed = false;
            InputSchemeManager.instance.IsCancelPressed = false;
        }
        isClosing = false;

        // Back to the gameplay input map
        NotifyInputChange();
    }

    private static void NotifyInputChange()
    {
        if (InputSchemeManager.instance != null) { InputSchemeManager.instance.OnInputActiveChange?.Invoke(); }
    }

    private void SetVisible(bool visible, bool instant)
    {
        if (panelRoot == null) { return; }

        panelRoot.DOKill();
        panelRoot.blocksRaycasts = visible;
        if (!visible) { panelRoot.interactable = false; }

        if (instant) { panelRoot.alpha = visible ? 1f : 0f; }
        else { panelRoot.DOFade(visible ? 1f : 0f, fadeDuration).SetUpdate(true); }
    }

    // =========================================================
    // TABS
    // =========================================================

    // The tab bar goes where the top of the list was; the list starts below it. Added once, in code, so the prefab
    // stays as it is (give 'Tab Template' a button of your own to restyle the tabs).
    private void BuildTabs()
    {
        RectTransform list = listScroll != null ? listScroll.viewport : listContent as RectTransform;
        if (list == null || list.parent == null) { return; }

        Vector2 min = list.offsetMin, max = list.offsetMax;
        RectTransform bar = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
        bar.SetParent(list.parent, false);
        bar.SetSiblingIndex(list.GetSiblingIndex());
        bar.anchorMin = list.anchorMin;
        bar.anchorMax = list.anchorMax;
        bar.pivot = new Vector2(0f, 1f);
        bar.offsetMin = new Vector2(min.x, max.y - tabHeight);
        bar.offsetMax = max;
        list.offsetMax = new Vector2(max.x, max.y - tabHeight - tabGap);

        HorizontalLayoutGroup layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        if (tabTemplate != null) { tabTemplate.gameObject.SetActive(false); }
        foreach (ShopTab t in new[] { ShopTab.Buy, ShopTab.Sell })
        {
            Button b;
            if (tabTemplate != null)
            {
                b = Instantiate(tabTemplate, bar);
                b.gameObject.SetActive(true);
            }
            else
            {
                RectTransform rt = MetaUI.Rect("Tab", bar);
                b = MetaUI.Button(rt, "", tabFontSize, out _);
            }
            b.name = "Tab " + t;
            LayoutElement le = b.GetComponent<LayoutElement>();
            if (le == null) { le = b.gameObject.AddComponent<LayoutElement>(); }
            le.preferredWidth = tabWidth;
            le.preferredHeight = tabHeight;
            b.navigation = new Navigation { mode = Navigation.Mode.None }; // Q / E, LB / RB switch tabs
            ShopTab captured = t;
            b.onClick.AddListener(() =>
            {
                if (!isOpen || isClosing || !panelRoot.interactable) { return; }
                ShowTab(captured);
            });
            tabButtons.Add(b);
        }
    }

    private void ShowTab(ShopTab t)
    {
        if (t == tab) { if (rows.Count > 0) { Select(Mathf.Clamp(selectedIndex, 0, rows.Count - 1)); } return; }
        tab = t;
        BuildRows();
        selectedIndex = 0;
        if (listScroll != null) { listScroll.verticalNormalizedPosition = 1f; }
        RefreshAll();
        RefreshTabs();
        if (rows.Count > 0) { Select(0); }
        if (t == ShopTab.Sell) { TipGems(); }
    }

    // Tab colours and names (the Sell tab shows how many treasures are carried), and the controls line
    private void RefreshTabs()
    {
        for (int i = 0; i < tabButtons.Count; i++)
        {
            Button b = tabButtons[i];
            bool active = (int)tab == i;
            if (b.targetGraphic != null) { b.targetGraphic.color = active ? tabActiveColor : tabIdleColor; }
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label == null) { continue; }
            int carried = TreasureBag.TotalCount;
            label.text = i == (int)ShopTab.Buy ? buyTabName : sellTabName + (carried > 0 ? "  x" + carried : string.Empty);
            if (tabTemplate == null) { label.color = active ? MetaUI.Gold : MetaUI.Dim; }
        }

        string hint = tab == ShopTab.Buy ? hintBuy : hintSell;
        if (hintText != null && !string.IsNullOrEmpty(hint)) { hintText.text = hint; }
    }

    // A carried gem fits a carried treasure: remind the player to set it before selling
    private void TipGems()
    {
        if (string.IsNullOrEmpty(gemTip) || TreasureBag.LooseGems().Count == 0 || TreasureBag.OpenSockets().Count == 0) { return; }
        ShowMessage(gemTip, affordableColor, 3.5f);
    }

    // =========================================================
    // LIST
    // =========================================================

    private void BuildRows()
    {
        foreach (ShopRowUI row in rows)
        {
            row.gameObject.SetActive(false); // out of the layout right away (Destroy waits for the end of the frame)
            Destroy(row.gameObject);
        }
        rows.Clear();
        entries.Clear();

        if (rowTemplate == null || keeper == null) { return; }

        if (tab == ShopTab.Sell)
        {
            // Sell all (only with 2+ kinds carried), then each tier carried
            if (TreasureSettings.Load() != null)
            {
                int kinds = 0;
                foreach (TreasureTier t in TreasureSettings.AllTiers) { if (TreasureBag.Count(t) > 0) { kinds++; } }
                if (kinds >= 2) { entries.Add(new RowEntry { kind = RowKind.SellAll }); }
                foreach (TreasureTier t in TreasureSettings.AllTiers)
                {
                    if (TreasureBag.Count(t) > 0) { entries.Add(new RowEntry { kind = RowKind.SellTier, tier = t }); }
                }
            }
        }
        else
        {
            for (int i = 0; i < keeper.Stock.Count; i++) { entries.Add(new RowEntry { kind = RowKind.Stock, stockIndex = i }); }
        }
        if (entries.Count == 0) { entries.Add(new RowEntry { kind = RowKind.Empty }); }

        for (int i = 0; i < entries.Count; i++)
        {
            ShopRowUI row = Instantiate(rowTemplate, listContent);
            row.gameObject.SetActive(true);
            row.name = "Row " + i;
            row.index = i;
            row.Selected += OnRowSelected;
            row.Clicked += OnRowClicked;
            rows.Add(row);
        }

        // Explicit up/down navigation with wrap-around
        for (int i = 0; i < rows.Count; i++)
        {
            Navigation nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = rows[(i - 1 + rows.Count) % rows.Count].button,
                selectOnDown = rows[(i + 1) % rows.Count].button
            };
            rows[i].button.navigation = nav;
        }
    }

    private void RefreshAll()
    {
        int coins = Coins;
        if (coinsText != null) { coinsText.text = coins.ToString(); }

        for (int i = 0; i < rows.Count; i++)
        {
            ShopRowUI row = rows[i];
            switch (entries[i].kind)
            {
                case RowKind.SellAll:
                case RowKind.SellTier: RefreshSellRow(row, entries[i]); break;
                case RowKind.Empty: RefreshEmptyRow(row); break;
                default: RefreshStockRow(row, entries[i].stockIndex, coins); break;
            }
            row.SetHighlighted(i == selectedIndex);
        }

        ShowDetails(selectedIndex);
    }

    private void RefreshStockRow(ShopRowUI row, int stockIndex, int coins)
    {
        ShopKeeper.StockSlot slot = keeper.Stock[stockIndex];
        bool available = keeper.IsSlotAvailable(stockIndex);

        if (row.icon != null)
        {
            row.icon.sprite = slot.item.Icon;
            row.icon.enabled = row.icon.sprite != null;
            row.icon.color = available ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        }
        if (row.nameText != null)
        {
            row.nameText.text = slot.item.displayName;
            row.nameText.color = available ? Color.white : soldOutColor;
        }
        if (row.priceText != null)
        {
            row.priceText.text = available ? slot.item.Price.ToString() : "-";
            row.priceText.color = !available ? soldOutColor : (coins >= slot.item.Price ? affordableColor : tooExpensiveColor);
        }
        if (row.stockText != null)
        {
            row.stockText.text = available && slot.remaining > 1 ? "x" + slot.remaining : string.Empty;
        }
        if (row.soldOutOverlay != null) { row.soldOutOverlay.SetActive(!available); }
    }

    // A "Sell ..." row: the treasure's icon / name / colour, how many are carried and what they sell for
    private void RefreshSellRow(ShopRowUI row, RowEntry entry)
    {
        TreasureSettings s = TreasureSettings.Load();
        bool all = entry.kind == RowKind.SellAll;
        TreasureSettings.Tier info = s != null ? s.Get(all ? BestTierCarried() : entry.tier) : null;
        int count = all ? TreasureBag.TotalCount : TreasureBag.Count(entry.tier);
        int value = all ? TreasureBag.TotalValue : TreasureBag.Value(entry.tier);

        if (row.icon != null)
        {
            row.icon.sprite = info != null ? info.icon : null;
            row.icon.enabled = row.icon.sprite != null;
            row.icon.color = Color.white;
        }
        if (row.nameText != null)
        {
            row.nameText.text = all ? sellAllName : sellPrefix + (info != null ? info.displayName : entry.tier.ToString());
            row.nameText.color = info != null && !all ? info.color : successColor;
        }
        if (row.priceText != null)
        {
            row.priceText.text = count > 0 ? "+" + value : "-";
            row.priceText.color = count > 0 ? successColor : soldOutColor;
        }
        if (row.stockText != null) { row.stockText.text = count > 0 ? "x" + count : string.Empty; }
        if (row.soldOutOverlay != null) { row.soldOutOverlay.SetActive(false); }
    }

    // The tab's only row when it has nothing: no price, no coin
    private void RefreshEmptyRow(ShopRowUI row)
    {
        if (row.icon != null) { row.icon.enabled = false; }
        if (row.nameText != null)
        {
            row.nameText.text = tab == ShopTab.Sell ? noTreasureName : noStockName;
            row.nameText.color = soldOutColor;
        }
        if (row.priceText != null) { row.priceText.text = string.Empty; }
        if (row.stockText != null) { row.stockText.text = string.Empty; }
        if (row.soldOutOverlay != null) { row.soldOutOverlay.SetActive(false); }
        Transform coin = row.transform.Find("Coin");
        if (coin != null) { coin.gameObject.SetActive(false); }
    }

    private static TreasureTier BestTierCarried()
    {
        for (int i = TreasureSettings.AllTiers.Length - 1; i >= 0; i--)
        {
            if (TreasureBag.Count(TreasureSettings.AllTiers[i]) > 0) { return TreasureSettings.AllTiers[i]; }
        }
        return TreasureTier.Regular;
    }

    private void ShowSellDetails(RowEntry entry)
    {
        TreasureSettings s = TreasureSettings.Load();
        bool all = entry.kind == RowKind.SellAll;
        TreasureSettings.Tier info = s != null ? s.Get(all ? BestTierCarried() : entry.tier) : null;

        SetIcon(detailIcon, info != null ? info.icon : null);
        if (detailName != null)
        {
            detailName.text = all ? sellAllName : (info != null ? info.displayName : entry.tier.ToString());
            detailName.color = info != null && !all ? info.color : detailNameColor;
        }

        int count = all ? TreasureBag.TotalCount : TreasureBag.Count(entry.tier);
        int value = all ? TreasureBag.TotalValue : TreasureBag.Value(entry.tier);
        if (detailPrice != null)
        {
            detailPrice.text = count > 0 ? "Sells for " + value + " coins" : "None to sell";
            detailPrice.color = count > 0 ? successColor : soldOutColor;
        }
        if (detailOwned != null) { detailOwned.text = "You carry " + count; }

        // The items that would be sold, priciest first, with count and price (in their tier's colour).
        // Only as many lines as fit above the note; the rest are summed up on one line.
        if (detailDescription != null && s != null)
        {
            var sb = new System.Text.StringBuilder();
            List<TreasureBag.Stack> stacks = TreasureBag.Stacks(all ? (TreasureTier?)null : entry.tier);
            int shown = stacks.Count <= maxSellLines ? stacks.Count : Mathf.Max(0, maxSellLines - 1);
            for (int i = 0; i < shown; i++)
            {
                TreasureBag.Stack st = stacks[i];
                TreasureSettings.Tier ti = s.Get(st.tier);
                string itemName = st.item != null ? st.item.DisplayName : ti.displayName;
                if (st.gems != null && st.gems.Count > 0)
                {
                    itemName += st.combo != null ? $" ({st.combo.displayName})" : $" ({st.gems.Count} gem{(st.gems.Count > 1 ? "s" : "")})";
                }
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(ti.color)).Append('>').Append(itemName).Append("</color>")
                  .Append("  x").Append(st.count).Append("  =  ").Append(st.Value).Append('\n');
            }
            if (shown < stacks.Count)
            {
                int restCount = 0, restValue = 0;
                for (int i = shown; i < stacks.Count; i++) { restCount += stacks[i].count; restValue += stacks[i].Value; }
                sb.Append("+ ").Append(restCount).Append(" more  =  ").Append(restValue).Append('\n');
            }
            if (!string.IsNullOrEmpty(sellNote)) { sb.Append('\n').Append(sellNote); }
            detailDescription.text = sb.ToString();
        }
    }

    private void ShowEmptyDetails()
    {
        SetIcon(detailIcon, null);
        if (detailName != null) { detailName.text = tab == ShopTab.Sell ? noTreasureName : noStockName; detailName.color = detailNameColor; }
        if (detailPrice != null) { detailPrice.text = string.Empty; }
        if (detailOwned != null) { detailOwned.text = string.Empty; }
        if (detailDescription != null)
        {
            detailDescription.text = tab == ShopTab.Sell
                ? noTreasureText + (string.IsNullOrEmpty(sellNote) ? string.Empty : "\n\n" + sellNote)
                : string.Empty;
        }
    }

    private static void SetIcon(Image image, Sprite sprite)
    {
        if (image == null) { return; }
        image.sprite = sprite;
        image.enabled = sprite != null;
        image.color = Color.white;
    }

    private void ShowDetails(int index)
    {
        if (index >= 0 && index < entries.Count && entries[index].kind != RowKind.Stock)
        {
            if (entries[index].kind == RowKind.Empty) { ShowEmptyDetails(); }
            else { ShowSellDetails(entries[index]); }
            return;
        }
        if (detailName != null) { detailName.color = detailNameColor; }

        bool valid = keeper != null && index >= 0 && index < entries.Count;
        index = valid ? entries[index].stockIndex : -1;
        ShopItemDefinition item = valid ? keeper.Stock[index].item : null;

        SetIcon(detailIcon, item != null ? item.Icon : null);
        if (detailName != null) { detailName.text = item != null ? item.displayName : string.Empty; }
        if (detailDescription != null) { detailDescription.text = item != null ? item.description : string.Empty; }
        if (detailOwned != null) { detailOwned.text = item != null ? PlayerUpgrades.Instance.GetOwnedText(item) : string.Empty; }

        if (detailPrice != null)
        {
            if (item == null) { detailPrice.text = string.Empty; }
            else if (!keeper.IsSlotAvailable(index)) { detailPrice.text = "Sold out"; detailPrice.color = soldOutColor; }
            else
            {
                detailPrice.text = item.Price + " coins";
                detailPrice.color = Coins >= item.Price ? affordableColor : tooExpensiveColor;
            }
        }
    }

    private void Select(int index)
    {
        if (index < 0 || index >= rows.Count || EventSystem.current == null) { return; }
        EventSystem.current.SetSelectedGameObject(rows[index].button.gameObject);
        OnRowSelected(index);
    }

    // The list holds more rows than fit (all weapons and spells are always in stock): turn it into a scroll view.
    // The List object stays as the clipped window (with its background); the rows go into a new child that scrolls.
    private void MakeListScroll()
    {
        RectTransform list = listContent as RectTransform;
        if (list == null || list.GetComponentInParent<ScrollRect>() != null) { return; }

        VerticalLayoutGroup oldLayout = list.GetComponent<VerticalLayoutGroup>();
        RectTransform rowsRt = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
        rowsRt.SetParent(list, false);
        rowsRt.anchorMin = new Vector2(0f, 1f);
        rowsRt.anchorMax = new Vector2(1f, 1f);
        rowsRt.pivot = new Vector2(0.5f, 1f);
        rowsRt.sizeDelta = Vector2.zero;
        rowsRt.anchoredPosition = Vector2.zero;

        VerticalLayoutGroup layout = rowsRt.gameObject.AddComponent<VerticalLayoutGroup>();
        if (oldLayout != null)
        {
            layout.spacing = oldLayout.spacing;
            layout.padding = oldLayout.padding;
            layout.childAlignment = oldLayout.childAlignment;
            layout.childControlWidth = oldLayout.childControlWidth;
            layout.childControlHeight = oldLayout.childControlHeight;
            layout.childForceExpandWidth = oldLayout.childForceExpandWidth;
            layout.childForceExpandHeight = false;
            DestroyImmediate(oldLayout);
        }
        ContentSizeFitter fit = rowsRt.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Anything already in the list (the row template) moves into the scrolling part
        for (int i = list.childCount - 1; i >= 0; i--)
        {
            Transform c = list.GetChild(i);
            if (c != rowsRt) { c.SetParent(rowsRt, false); c.SetAsFirstSibling(); }
        }

        if (list.GetComponent<RectMask2D>() == null) { list.gameObject.AddComponent<RectMask2D>(); }
        listScroll = list.gameObject.AddComponent<ScrollRect>();
        listScroll.horizontal = false;
        listScroll.movementType = ScrollRect.MovementType.Clamped;
        listScroll.scrollSensitivity = 30f;
        listScroll.viewport = list;
        listScroll.content = rowsRt;
        listContent = rowsRt;
    }

    // Keep the selected row inside the visible part of the list
    private void ScrollToRow(int index)
    {
        if (listScroll == null || index < 0 || index >= rows.Count) { return; }
        RectTransform content = listScroll.content, view = listScroll.viewport;
        Canvas.ForceUpdateCanvases();
        float contentH = content.rect.height, viewH = view.rect.height;
        if (contentH <= viewH) { return; }
        RectTransform row = rows[index].transform as RectTransform;
        float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
        float bottom = top + row.rect.height;
        float scrollTop = (1f - listScroll.verticalNormalizedPosition) * (contentH - viewH);
        if (top < scrollTop) { scrollTop = top; }
        else if (bottom > scrollTop + viewH) { scrollTop = bottom - viewH; }
        listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(scrollTop / (contentH - viewH));
    }

    private void OnRowSelected(int index)
    {
        selectedIndex = index;
        ScrollToRow(index);
        for (int i = 0; i < rows.Count; i++) { rows[i].SetHighlighted(i == index); }
        ShowDetails(index);
    }

    private void OnRowClicked(int index)
    {
        if (!isOpen || isClosing || !panelRoot.interactable || keeper == null) { return; }
        if (index < 0 || index >= entries.Count) { return; }

        switch (entries[index].kind)
        {
            case RowKind.SellAll:
            case RowKind.SellTier: SellRow(index); return;
            case RowKind.Empty: Shake(index); return;
        }

        int stockIndex = entries[index].stockIndex;
        PurchaseResult result = keeper.TryBuy(stockIndex);
        ShopKeeper.StockSlot slot = keeper.Stock[stockIndex];

        switch (result)
        {
            case PurchaseResult.Success:
                ShowMessage("Bought " + slot.item.displayName, successColor);
                if (index < rows.Count) { rows[index].transform.DOPunchScale(Vector3.one * 0.06f, 0.2f, 6).SetUpdate(true); }
                if (coinsText != null) { coinsText.transform.DOPunchScale(Vector3.one * 0.2f, 0.2f, 6).SetUpdate(true); }
                break;
            case PurchaseResult.NotEnoughCoins:
                ShowMessage("Not enough coins", tooExpensiveColor);
                Shake(index);
                break;
            case PurchaseResult.SoldOut:
                ShowMessage("Sold out", soldOutColor);
                Shake(index);
                break;
            case PurchaseResult.CannotCarry:
                ShowMessage("You can't carry any more of that", tooExpensiveColor);
                Shake(index);
                break;
            default:
                ShowMessage("Can't buy that right now", tooExpensiveColor);
                break;
        }

        RefreshAll();
    }

    // Sell the row's treasure, then rebuild the list (that row goes away) and keep the selection near where it was.
    // Nothing left to sell: on to the Buy tab, to spend the coins.
    private void SellRow(int index)
    {
        RowEntry entry = entries[index];
        TreasureSettings s = TreasureSettings.Load();
        int count = entry.kind == RowKind.SellAll ? TreasureBag.TotalCount : TreasureBag.Count(entry.tier);
        string what = entry.kind == RowKind.SellAll || s == null ? "treasure" : s.Get(entry.tier).displayName;

        if (count <= 0)
        {
            ShowMessage("Nothing to sell", soldOutColor);
            Shake(index);
            return;
        }

        int coins = entry.kind == RowKind.SellAll ? keeper.SellAllTreasure() : keeper.SellTreasure(entry.tier);
        ShowMessage($"Sold {count} {what} for {coins} coins", successColor);
        if (coinsText != null) { coinsText.transform.DOKill(true); coinsText.transform.DOPunchScale(Vector3.one * 0.2f, 0.2f, 6).SetUpdate(true); }

        if (TreasureBag.TotalCount == 0)
        {
            ShowTab(ShopTab.Buy);
            return;
        }
        BuildRows();
        selectedIndex = Mathf.Clamp(index, 0, Mathf.Max(0, rows.Count - 1));
        RefreshAll();
        RefreshTabs();
        if (rows.Count > 0) { Select(selectedIndex); }
    }

    private void Shake(int index)
    {
        if (index < 0 || index >= rows.Count) { return; }
        RectTransform rt = (RectTransform)rows[index].transform;
        rt.DOKill(true);
        rt.DOShakeAnchorPos(0.25f, new Vector2(8f, 0f), 20, 0f).SetUpdate(true);
    }

    private void ShowMessage(string text, Color color, float hold = 1.4f)
    {
        if (messageText == null) { return; }

        messageTween?.Kill();
        messageText.text = text;
        messageText.color = color;
        messageText.alpha = 1f;
        messageTween = messageText.DOFade(0f, 0.6f).SetDelay(hold).SetUpdate(true);
    }

    private static int Coins => PlayerController.instance != null && PlayerController.instance.coinWallet != null
        ? PlayerController.instance.coinWallet.Coins
        : 0;
}
