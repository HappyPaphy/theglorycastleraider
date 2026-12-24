using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The loadout screen's TREASURE tab: a showcase of the treasure carried, where gems are set into it.
///
/// The look lives in the prefab Resources/Loadout/TreasureView. Tools > UI > Build Treasure View makes it once from
/// your UI art. Edit it freely: it is never overwritten. The loadout screen puts it over its columns while the
/// TREASURE tab is open; its tabs stay where they are.
///
/// Browse: the list (top left) holds every treasure and gem carried. The selected one is drawn large on the right,
/// with its name and description on the left and what it is worth at the bottom left.
///
/// Combine: Enter / A / click on a treasure with a free socket, or on a gem (which goes to the first treasure with a
/// free socket). The list then shows your loose gems.
///  - Choosing a gem places it in the next free socket. This is only a try: nothing is set yet. The price and the
///    bonus it makes update, and the gem under the cursor shows faintly in the next socket.
///  - Remove All (X / pad X) takes the placed gems back out.
///  - Confirm (F / pad Y) sets them for good.
///  - Back (Esc / B) leaves without setting anything.
///  - Q / E (LB / RB) or the arrows switch to another treasure with a free socket.
/// </summary>
public class TreasureViewUI : MonoBehaviour
{
    public const string ResourcePath = "Loadout/TreasureView";

    [Header("List (top left)")]
    public TMP_Text listTitle;
    public ScrollRect listScroll;
    [Tooltip("Slots are added here (a GridLayoutGroup with a fixed column count).")]
    public RectTransform listContent;
    public LoadoutSlotView slotTemplate;
    [Tooltip("The frame each slot draws its treasure in (the loadout's empty item art when left empty).")]
    public Sprite slotFrame;
    public TMP_Text emptyText;
    public string treasureTitle = "TREASURE";
    public string gemsTitle = "GEMSTONES";
    public string noTreasureText = "No treasure yet";
    public string noGemsText = "No loose gems left";

    [Header("The selected treasure (left)")]
    public TMP_Text nameText;
    public TMP_Text typeText;
    public TMP_Text descriptionText;

    [Header("What it is worth (bottom left)")]
    [Tooltip("Breakdown rows go here: the treasure's own price, each gem, the bonus.")]
    public RectTransform breakdownParent;
    [Tooltip("Copied for each row. Children: 'Icon' (Image), 'Label' and 'Value' (texts).")]
    public RectTransform breakdownRowTemplate;
    public TMP_Text totalLabel;
    public TMP_Text totalValue;
    public string totalName = "VALUE";

    [Header("Showcase (right)")]
    public Image showcaseImage;
    [Tooltip("Marks the socket the next gem goes in (a soft round blob works).")]
    public Sprite socketSprite;
    public Button prevButton;
    public Button nextButton;
    [Tooltip("Says what just happened ('ROYAL SET x3!'), then fades.")]
    public TMP_Text bannerText;
    public float bannerSeconds = 1.8f;
    public TMP_Text coinsText;
    public string coinsFormat = "{0} COINS";

    [Header("Gem bonuses")]
    public TMP_Text bonusTitle;
    public TMP_Text bonusList;
    public string noSocketsText = "No gem sockets.";
    public string oneSocketText = "Bonuses need two or more gems: this one holds only one.";

    [Header("Combining (buttons for the mouse; keys do the same)")]
    public Button removeAllButton;
    public Button confirmButton;
    public Button backButton;
    public TMP_Text noteText;
    [TextArea] public string permanentNote = "Confirmed gems can't be taken back out.";

    [Header("Control hints")]
    public string combinePrompt = "COMBINE";
    public string placePrompt = "PLACE GEM";
    public string removeAllPrompt = "REMOVE ALL";
    public string confirmPrompt = "CONFIRM";
    public string switchPrompt = "TREASURE";
    public string backPrompt = "BACK";

    [Header("Colours")]
    public Color bodyColor = new Color(0.93f, 0.91f, 0.85f, 1f);
    public Color labelColor = new Color(0.55f, 0.75f, 0.78f, 1f);
    public Color gainColor = new Color(0.6f, 0.95f, 0.55f, 1f);
    public Color badColor = new Color(0.95f, 0.45f, 0.4f, 1f);
    public Color bonusColor = new Color(0.978f, 1f, 0f, 1f);

    /// <summary>Choosing gems for a treasure (not just looking).</summary>
    public bool IsCombining => target != null;
    /// <summary>The treasure gems are being placed in (null while browsing).</summary>
    public TreasureBag.Piece Target => target;
    /// <summary>The gems placed so far (not set until <see cref="Confirm"/>).</summary>
    public IReadOnlyList<TreasureItem> Placed => placed;
    /// <summary>The treasure drawn in the showcase right now.</summary>
    public TreasureBag.Piece Shown => target ?? shownPiece;
    public IReadOnlyList<LoadoutSlotView> Slots => slots;
    public string BannerText => bannerText != null && bannerText.alpha > 0.01f ? bannerText.text : "";

    private readonly List<LoadoutSlotView> slots = new List<LoadoutSlotView>();
    private readonly List<RectTransform> rows = new List<RectTransform>();
    private readonly List<TreasureItem> placed = new List<TreasureItem>();
    private TreasureBag.Piece target;     // combining: the treasure the gems go in
    private TreasureBag.Piece shownPiece; // browsing: the selected piece
    private int shownCount;
    private TreasureItem hover;           // combining: the gem under the cursor
    private LoadoutSlotView selectedSlot;
    private RectTransform marks;
    private Image ghost, marker;
    private Tween bannerTween, countTween;
    private bool built;

    private static TreasureSettings S => TreasureSettings.Load();

    // =========================================================
    // OPEN / CLOSE (called by the loadout screen)
    // =========================================================

    public void Open(Sprite fallbackFrame)
    {
        if (slotFrame == null) { slotFrame = fallbackFrame; }
        gameObject.SetActive(true);
        Build();
        target = null;
        placed.Clear();
        hover = null;
        if (bannerText != null) { bannerText.alpha = 0f; }
        RebuildList(null);
        SelectFirst();
        ShowInfo();
    }

    /// <summary>Leaves without setting anything.</summary>
    public void Close()
    {
        target = null;
        placed.Clear();
        hover = null;
        gameObject.SetActive(false);
    }

    /// <summary>Esc / B: leaves combining (true), or nothing to go back from here (false: close the screen).</summary>
    public bool Back()
    {
        if (!IsCombining) { return false; }
        EndCombine();
        return true;
    }

    /// <summary>Q / E (LB / RB) while combining: another treasure with a free socket. False while browsing (tabs).</summary>
    public bool Step(int dir)
    {
        if (!IsCombining) { return false; }
        List<TreasureBag.Piece> targets = OpenTargets();
        if (targets.Count <= 1) { return true; }
        int i = targets.FindIndex(p => p == target || TreasureBag.SameKind(p, target));
        TreasureBag.Piece next = targets[((i < 0 ? 0 : i) + dir + targets.Count) % targets.Count];
        StartCombine(next, hover);
        return true;
    }

    /// <summary>Redraw from the bag (after something changed it).</summary>
    public void Refresh()
    {
        if (!built) { return; }
        if (target != null && !TreasureBag.Has(target)) { target = null; placed.Clear(); }
        RebuildList(selectedSlot != null ? selectedSlot.treasure : null);
        ShowInfo();
    }

    /// <summary>Keyboard / gamepad: keep a slot selected while the view is up.</summary>
    public void EnsureSelection()
    {
        EventSystem es = EventSystem.current;
        if (es == null) { return; }
        GameObject sel = es.currentSelectedGameObject;
        if (sel == null || !sel.activeInHierarchy || !sel.transform.IsChildOf(transform)) { SelectFirst(); }
    }

    // =========================================================
    // INPUT (the loadout screen handles Esc and Q / E)
    // =========================================================

    private void Update()
    {
        if (coinsText != null)
        {
            PlayerController pc = PlayerController.instance;
            int coins = pc != null && pc.coinWallet != null ? pc.coinWallet.Coins : 0;
            coinsText.text = string.Format(coinsFormat, coins.ToString("N0"));
        }
        if (!IsCombining) { return; }

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        if ((kb != null && (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)) || (pad != null && pad.buttonWest.wasPressedThisFrame))
        {
            RemoveAll();
        }
        else if ((kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
        {
            Confirm();
        }
    }

    private void OnSlotSelected(LoadoutSlotView v)
    {
        selectedSlot = v;
        if (IsCombining) { hover = v.treasure != null ? v.treasure.item : null; }
        else { shownPiece = v.treasure; shownCount = v.treasureCount; }
        ShowInfo();
        ScrollTo((RectTransform)v.transform);
    }

    private void OnSlotClicked(LoadoutSlotView v)
    {
        if (v.treasure == null) { return; }
        if (IsCombining) { Place(v.treasure.item, v); }
        else { TryCombine(v.treasure, v); }
    }

    // =========================================================
    // COMBINING
    // =========================================================

    // Treasures with a free socket (one of each kind), in the list's order
    private static List<TreasureBag.Piece> OpenTargets()
    {
        var list = new List<TreasureBag.Piece>();
        foreach (TreasureBag.Stack st in TreasureBag.Stacks())
        {
            if (st.piece != null && !st.piece.IsGem && st.piece.FreeSockets > 0) { list.Add(st.piece); }
        }
        return list;
    }

    /// <summary>Whether choosing this piece starts combining (for the hints).</summary>
    public static bool CanCombine(TreasureBag.Piece p) =>
        p != null && (p.IsGem ? OpenTargets().Count > 0 : p.FreeSockets > 0 && TreasureBag.LooseGems().Count > 0);

    private static string CantCombineReason(TreasureBag.Piece p)
    {
        if (p.IsGem) { return "NO FREE SOCKETS"; }
        if (p.Sockets == 0) { return "NO GEM SOCKETS"; }
        if (p.FreeSockets == 0) { return "ALL SOCKETS FULL"; }
        return "NO LOOSE GEMS";
    }

    private void TryCombine(TreasureBag.Piece p, LoadoutSlotView from)
    {
        if (!CanCombine(p)) { Banner(CantCombineReason(p), badColor); Shake(from); return; }
        if (p.IsGem) { StartCombine(OpenTargets()[0], p.item); } // a gem first: the first treasure it fits
        else { StartCombine(p, null); }
    }

    private void StartCombine(TreasureBag.Piece p, TreasureItem selectGem)
    {
        target = p;
        placed.Clear();
        hover = null;
        RebuildList(null);
        LoadoutSlotView start = slots.Find(s => s.treasure != null && s.treasure.item == selectGem);
        if (start != null) { Select(start); } else { SelectFirst(); }
        ShowInfo();
        Punch(showcaseImage != null ? showcaseImage.transform : null, 0.06f);
    }

    // Back to the whole list, on the treasure that was being combined (nothing placed is kept)
    private void EndCombine()
    {
        TreasureBag.Piece back = target;
        target = null;
        placed.Clear();
        hover = null;
        RebuildList(back);
        if (!SelectPiece(back)) { SelectFirst(); }
        ShowInfo();
    }

    private int FreeLeft => target == null ? 0 : target.FreeSockets - placed.Count;

    // Puts a gem in the next free socket (a try: it is set for good only on Confirm)
    private void Place(TreasureItem gem, LoadoutSlotView from)
    {
        if (gem == null || target == null) { return; }
        if (FreeLeft <= 0) { Banner("ALL SOCKETS FILLED", badColor); Shake(from); return; }
        if (Available(gem) <= 0) { Shake(from); return; }

        TreasureSettings s = S;
        TreasureSettings.GemCombo before = s != null ? s.BestCombo(GemsWithPlaced()) : null;
        placed.Add(gem);
        TreasureSettings.GemCombo after = s != null ? s.BestCombo(GemsWithPlaced()) : null;
        Banner(after != null && after != before ? $"{after.displayName.ToUpper()}  X{after.multiplier:0.#}" : $"{gem.DisplayName.ToUpper()} PLACED",
               after != null && after != before ? bonusColor : bodyColor);

        RebuildList(from != null ? from.treasure : null); // that gem's count goes down (the cursor stays while some are left)
        EnsureSelection();
        ShowInfo();
        Punch(showcaseImage != null ? showcaseImage.transform : null, 0.05f);
    }

    /// <summary>Takes the gems placed so far back out (nothing was set yet).</summary>
    public void RemoveAll()
    {
        if (target == null || placed.Count == 0) { return; }
        placed.Clear();
        Banner("GEMS REMOVED", labelColor);
        RebuildList(selectedSlot != null ? selectedSlot.treasure : null);
        EnsureSelection();
        ShowInfo();
    }

    /// <summary>Sets the placed gems for good, then goes back to the list on that treasure.</summary>
    public void Confirm()
    {
        if (target == null) { return; }
        if (placed.Count == 0) { Banner("PLACE A GEM FIRST", badColor); return; }

        TreasureSettings s = S;
        TreasureBag.Piece piece = target;
        int before = TreasureBag.ValueOf(piece);
        TreasureSettings.GemCombo comboBefore = s != null ? s.BestCombo(piece.Gems) : null;
        int set = 0;
        foreach (TreasureItem g in placed) { if (TreasureBag.SetGem(piece, g)) { set++; } }
        int after = TreasureBag.ValueOf(piece);
        TreasureSettings.GemCombo comboAfter = s != null ? s.BestCombo(piece.Gems) : null;

        EndCombine();
        if (comboAfter != null && comboAfter != comboBefore) { Banner($"{comboAfter.displayName.ToUpper()}  X{comboAfter.multiplier:0.#}!", bonusColor); }
        else { Banner(set == 1 ? "GEM SET" : set + " GEMS SET", gainColor); }
        CountUp(before, after);
        Punch(showcaseImage != null ? showcaseImage.transform : null, 0.15f);
        Changed?.Invoke();
    }

    /// <summary>Gems were set for good (the loadout screen redraws its treasure strip).</summary>
    public event System.Action Changed;

    // How many of a gem are left to place (carried loose, minus those placed already)
    private int Available(TreasureItem gem)
    {
        int n = TreasureBag.Count(gem);
        foreach (TreasureItem g in placed) { if (g == gem) { n--; } }
        return n;
    }

    private List<TreasureItem> GemsWithPlaced()
    {
        var gems = new List<TreasureItem>();
        if (target == null) { return gems; }
        gems.AddRange(target.Gems);
        gems.AddRange(placed);
        return gems;
    }

    // =========================================================
    // LIST
    // =========================================================

    private void Build()
    {
        if (built) { return; }
        built = true;
        if (slotTemplate != null) { slotTemplate.gameObject.SetActive(false); }
        if (breakdownRowTemplate != null) { breakdownRowTemplate.gameObject.SetActive(false); }
        if (prevButton != null) { prevButton.onClick.AddListener(() => Arrow(-1)); prevButton.navigation = new Navigation { mode = Navigation.Mode.None }; }
        if (nextButton != null) { nextButton.onClick.AddListener(() => Arrow(1)); nextButton.navigation = new Navigation { mode = Navigation.Mode.None }; }
        if (removeAllButton != null) { removeAllButton.onClick.AddListener(RemoveAll); removeAllButton.navigation = new Navigation { mode = Navigation.Mode.None }; }
        if (confirmButton != null) { confirmButton.onClick.AddListener(Confirm); confirmButton.navigation = new Navigation { mode = Navigation.Mode.None }; }
        if (backButton != null) { backButton.onClick.AddListener(() => Back()); backButton.navigation = new Navigation { mode = Navigation.Mode.None }; }
    }

    // The arrows: the next / previous thing in the list (browsing) or treasure with a free socket (combining)
    private void Arrow(int dir)
    {
        if (Step(dir)) { return; }
        if (slots.Count == 0) { return; }
        int i = selectedSlot != null ? slots.IndexOf(selectedSlot) : -1;
        Select(slots[((i < 0 ? 0 : i) + dir + slots.Count) % slots.Count]);
    }

    private void RebuildList(TreasureBag.Piece reselect)
    {
        if (listContent == null || slotTemplate == null) { return; }
        TreasureItem reselectItem = reselect != null ? reselect.item : null;

        foreach (LoadoutSlotView v in slots)
        {
            if (v == null) { continue; }
            v.gameObject.SetActive(false); // out of the layout now (Destroy waits for the end of the frame)
            Destroy(v.gameObject);
        }
        slots.Clear();
        selectedSlot = null;

        LoadoutSlotView again = null;
        if (IsCombining)
        {
            foreach (TreasureItem gem in TreasureBag.LooseGems())
            {
                int left = Available(gem);
                if (left <= 0) { continue; }
                TreasureBag.Piece one = null;
                foreach (TreasureBag.Piece p in TreasureBag.Pieces) { if (p.item == gem) { one = p; break; } }
                if (one == null) { continue; }
                LoadoutSlotView v = NewSlot(gem.DisplayName);
                v.ShowTreasure(one, left, slotFrame);
                if (again == null && gem == reselectItem) { again = v; }
            }
        }
        else
        {
            foreach (TreasureBag.Stack st in TreasureBag.Stacks())
            {
                LoadoutSlotView v = NewSlot(st.item != null ? st.item.DisplayName : st.tier.ToString());
                v.ShowTreasure(st.piece, st.count, slotFrame);
                if (again == null && reselect != null && (st.piece == reselect || TreasureBag.SameKind(st.piece, reselect))) { again = v; }
            }
        }

        if (listTitle != null) { listTitle.text = IsCombining ? gemsTitle : treasureTitle; }
        if (emptyText != null)
        {
            emptyText.gameObject.SetActive(slots.Count == 0);
            emptyText.text = IsCombining ? noGemsText : noTreasureText;
        }
        SetupNavigation();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        if (again != null) { Select(again); }
        else if (listScroll != null) { listScroll.verticalNormalizedPosition = 1f; }
    }

    private LoadoutSlotView NewSlot(string slotName)
    {
        LoadoutSlotView v = Instantiate(slotTemplate, listContent);
        v.gameObject.SetActive(true);
        v.name = slotName;
        v.isLoadoutSlot = false;
        v.Selected += OnSlotSelected;
        v.Clicked += OnSlotClicked;
        slots.Add(v);
        return v;
    }

    private void Select(LoadoutSlotView v)
    {
        if (v == null || EventSystem.current == null) { return; }
        if (EventSystem.current.currentSelectedGameObject == v.gameObject) { OnSlotSelected(v); return; }
        EventSystem.current.SetSelectedGameObject(v.gameObject);
    }

    private void SelectFirst()
    {
        if (slots.Count > 0) { Select(slots[0]); }
        else
        {
            selectedSlot = null;
            if (!IsCombining) { shownPiece = null; shownCount = 0; }
            hover = null;
            if (EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(null); }
        }
    }

    private bool SelectPiece(TreasureBag.Piece p)
    {
        if (p == null) { return false; }
        LoadoutSlotView v = slots.Find(s => s.treasure == p || TreasureBag.SameKind(s.treasure, p));
        if (v == null) { return false; }
        Select(v);
        return true;
    }

    // Rows and columns; nothing past the edges
    private void SetupNavigation()
    {
        GridLayoutGroup g = listContent != null ? listContent.GetComponent<GridLayoutGroup>() : null;
        int cols = g != null && g.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, g.constraintCount) : 7;
        int rowsN = (slots.Count + cols - 1) / cols;
        for (int k = 0; k < slots.Count; k++)
        {
            int col = k % cols, row = k / cols;
            Selectable left = col > 0 ? slots[k - 1].button : null;
            Selectable right = col < cols - 1 && k + 1 < slots.Count ? slots[k + 1].button : null;
            Selectable up = k - cols >= 0 ? slots[k - cols].button : null;
            Selectable down = k + cols < slots.Count ? slots[k + cols].button : row < rowsN - 1 ? slots[slots.Count - 1].button : null;
            if (slots[k].button != null)
            {
                slots[k].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right, selectOnUp = up, selectOnDown = down,
                };
            }
        }
    }

    private void ScrollTo(RectTransform item)
    {
        if (listScroll == null || listContent == null || item == null || listScroll.viewport == null) { return; }
        float contentH = listContent.rect.height, viewH = listScroll.viewport.rect.height;
        if (contentH <= viewH) { return; }
        float top = -item.anchoredPosition.y - item.rect.height * (1f - item.pivot.y);
        float bottom = top + item.rect.height;
        float scrollTop = (1f - listScroll.verticalNormalizedPosition) * (contentH - viewH);
        if (top < scrollTop) { scrollTop = top; }
        else if (bottom > scrollTop + viewH) { scrollTop = bottom - viewH; }
        listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(scrollTop / (contentH - viewH));
    }

    // =========================================================
    // SHOWCASE, INFO, VALUE, BONUSES
    // =========================================================

    private void ShowInfo()
    {
        TreasureSettings s = S;
        TreasureBag.Piece p = Shown;
        bool combining = IsCombining;
        if (s == null || p == null) { ShowNothing(); return; }

        // The gems drawn in it: set ones (+ placed ones while combining); the one under the cursor shows faintly next
        var gems = new List<TreasureItem>(p.Gems);
        if (combining) { gems.AddRange(placed); }
        TreasureItem trying = combining && FreeLeft > 0 && hover != null && Available(hover) > 0 ? hover : null;
        var withTry = new List<TreasureItem>(gems);
        if (trying != null) { withTry.Add(trying); }

        TreasureSettings.Tier tier = s.Get(p.tier);
        int now = TreasureBag.ValueOf(p);
        int then = s.SellValue(p.tier, p.item, withTry);

        // Showcase
        if (showcaseImage != null)
        {
            Sprite art = p.item != null && p.item.icon != null ? p.item.icon : tier.icon;
            showcaseImage.sprite = art;
            showcaseImage.enabled = art != null;
            showcaseImage.color = Color.white;
            TreasureIconOverlay.Apply(showcaseImage, p.item, gems);
            ShowNextSocket(p, combining && FreeLeft > 0 ? gems.Count : -1, trying);
        }

        // Name, kind, words
        if (nameText != null) { nameText.text = p.item != null ? p.item.DisplayName : tier.displayName; nameText.color = tier.color; }
        if (typeText != null)
        {
            var t = new StringBuilder(tier.displayName);
            if (p.IsGem) { t.Append("  -  Gem"); }
            if (combining) { t.Append("  -  ").Append(FreeLeft == 1 ? "1 free socket" : FreeLeft + " free sockets"); }
            else if (p.Sockets > 0) { t.Append("  -  ").Append(p.Gems.Count).Append(" / ").Append(p.Sockets).Append(" gems set"); }
            if (!combining && shownCount > 1) { t.Append("  -  You carry ").Append(shownCount); }
            typeText.text = t.ToString();
            typeText.color = labelColor;
        }
        if (descriptionText != null)
        {
            var d = new StringBuilder();
            if (p.item != null && !string.IsNullOrEmpty(p.item.description)) { d.Append(p.item.description); }
            else if (!string.IsNullOrEmpty(tier.description)) { d.Append(tier.description); }
            if (p.IsGem)
            {
                List<TreasureBag.Piece> fits = OpenTargets();
                d.Append("\n\n").Append(Colored("Fits in: ", labelColor));
                if (fits.Count == 0) { d.Append(Colored("no free socket", labelColor)); }
                for (int i = 0; i < fits.Count; i++) { d.Append(i > 0 ? ", " : "").Append(fits[i].item.DisplayName); }
            }
            descriptionText.text = d.ToString();
            descriptionText.color = bodyColor;
        }

        // Value: the treasure's own price, each gem, the bonus, the total
        ClearRows();
        Sprite own = p.item != null && p.item.icon != null ? p.item.icon : tier.icon;
        AddRow(own, p.item != null ? p.item.DisplayName : tier.displayName, s.SellValue(p.tier, p.item).ToString(), bodyColor, 1f);
        if (p.IsGem && !combining)
        {
            AddRow(null, "In a socket", "+" + GemValue(s, p.item), labelColor, 1f);
        }
        for (int i = 0; i < withTry.Count; i++)
        {
            TreasureItem g = withTry[i];
            if (g == null) { continue; }
            bool isSet = i < p.Gems.Count, isTry = trying != null && i == withTry.Count - 1;
            string label = g.DisplayName + (isTry ? "  (try)" : isSet ? "" : "  (placed)");
            AddRow(g.icon, label, "+" + GemValue(s, g), isTry ? labelColor : isSet ? bodyColor : gainColor, isTry ? 0.55f : 1f);
        }
        TreasureSettings.GemCombo combo = s.BestCombo(combining ? withTry : (IReadOnlyList<TreasureItem>)p.Gems);
        if (combo != null) { AddRow(null, combo.displayName + " bonus", "x" + combo.multiplier.ToString("0.#"), bonusColor, 1f); }

        if (totalLabel != null) { totalLabel.text = totalName; }
        if (totalValue != null && (countTween == null || !countTween.IsActive()))
        {
            totalValue.text = then != now ? Colored(now + "  >  ", labelColor) + Colored(then.ToString(), gainColor) : now.ToString();
        }

        // Bonuses: the ones this treasure has room for, the one it makes marked
        if (bonusList != null)
        {
            var b = new StringBuilder();
            if (p.Sockets == 0 && !p.IsGem) { b.Append(Colored(noSocketsText, labelColor)); }
            else
            {
                foreach (TreasureSettings.GemCombo c in s.combos)
                {
                    if (c == null || (!p.IsGem && c.GemsNeeded > p.Sockets)) { continue; }
                    string line = $"{c.displayName}  x{c.multiplier:0.#}  -  {c.description}";
                    b.Append(c == combo ? Colored("> " + line, bonusColor) : Colored(line, bodyColor)).Append('\n');
                }
            }
            if (b.Length == 0) { b.Append(Colored(oneSocketText, labelColor)); }
            bonusList.text = b.ToString().TrimEnd('\n');
        }

        // Combining controls
        bool many = combining ? OpenTargets().Count > 1 : slots.Count > 1;
        if (prevButton != null) { prevButton.gameObject.SetActive(many); }
        if (nextButton != null) { nextButton.gameObject.SetActive(many); }
        SetButton(removeAllButton, combining, placed.Count > 0);
        SetButton(confirmButton, combining, placed.Count > 0);
        if (backButton != null) { backButton.gameObject.SetActive(combining); }
        if (noteText != null) { noteText.gameObject.SetActive(combining); noteText.text = permanentNote; }
    }

    // Shown while combining; faded while it can't do anything yet
    private static void SetButton(Button b, bool shown, bool usable)
    {
        if (b == null) { return; }
        b.gameObject.SetActive(shown);
        b.interactable = usable;
        CanvasGroup g = b.GetComponent<CanvasGroup>();
        if (g == null) { g = b.gameObject.AddComponent<CanvasGroup>(); }
        g.alpha = usable ? 1f : 0.35f;
    }

    private void ShowNothing()
    {
        if (showcaseImage != null) { showcaseImage.enabled = false; TreasureIconOverlay.Apply(showcaseImage, null, null); }
        ShowNextSocket(null, -1, null);
        if (nameText != null) { nameText.text = ""; }
        if (typeText != null) { typeText.text = ""; }
        if (descriptionText != null) { descriptionText.text = ""; }
        ClearRows();
        if (totalValue != null) { totalValue.text = ""; }
        if (bonusList != null) { bonusList.text = ""; }
        foreach (Button b in new[] { prevButton, nextButton, removeAllButton, confirmButton, backButton })
        {
            if (b != null) { b.gameObject.SetActive(false); }
        }
        if (noteText != null) { noteText.gameObject.SetActive(false); }
    }

    private static int GemValue(TreasureSettings s, TreasureItem g) => Mathf.RoundToInt(Mathf.Max(0, g.sellValue) * s.setGemValueMultiplier);

    // The socket the next gem goes in: a soft pulsing mark, and the gem under the cursor drawn faintly in it
    private void ShowNextSocket(TreasureBag.Piece p, int socket, TreasureItem trying)
    {
        bool on = p != null && p.item != null && socket >= 0 && socket < p.item.sockets.Count && showcaseImage != null && showcaseImage.sprite != null;
        if (!on) { if (marks != null) { marks.gameObject.SetActive(false); } return; }

        if (marks == null)
        {
            marks = new GameObject("Next Socket", typeof(RectTransform)).GetComponent<RectTransform>();
            marks.SetParent(showcaseImage.transform, false);
            marks.anchorMin = Vector2.zero;
            marks.anchorMax = Vector2.one;
            marks.offsetMin = marks.offsetMax = Vector2.zero;
            marks.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            marker = NewMark("Mark", socketSprite, new Color(bonusColor.r, bonusColor.g, bonusColor.b, 0.35f));
            ghost = NewMark("Try", null, new Color(1f, 1f, 1f, 0.75f));
            marker.DOFade(0.06f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            ghost.DOFade(0.3f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }
        marks.gameObject.SetActive(true);
        marks.SetAsLastSibling(); // over the set gems
        Rect r = showcaseImage.sprite.rect;
        marks.GetComponent<AspectRatioFitter>().aspectRatio = r.height > 0f ? r.width / r.height : 1f;

        float size = S != null ? S.setGemIconSize : 0.28f;
        Vector2 spot = p.item.sockets[socket];
        Pin(marker.rectTransform, spot, size * 1.25f);
        Pin(ghost.rectTransform, spot, size);
        marker.gameObject.SetActive(socketSprite != null);
        ghost.gameObject.SetActive(trying != null && trying.icon != null);
        if (trying != null) { ghost.sprite = trying.icon; }
    }

    private Image NewMark(string markName, Sprite sprite, Color color)
    {
        RectTransform rt = new GameObject(markName, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(marks, false);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private static void Pin(RectTransform rt, Vector2 spot, float size)
    {
        rt.anchorMin = spot - Vector2.one * (size * 0.5f);
        rt.anchorMax = spot + Vector2.one * (size * 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private void ClearRows()
    {
        foreach (RectTransform r in rows) { if (r != null) { r.gameObject.SetActive(false); Destroy(r.gameObject); } }
        rows.Clear();
    }

    private void AddRow(Sprite icon, string label, string value, Color color, float alpha)
    {
        if (breakdownParent == null || breakdownRowTemplate == null) { return; }
        RectTransform row = Instantiate(breakdownRowTemplate, breakdownParent);
        row.gameObject.SetActive(true);
        row.name = label;
        Image img = row.Find("Icon") != null ? row.Find("Icon").GetComponent<Image>() : null;
        if (img != null) { img.sprite = icon; img.enabled = icon != null; img.color = new Color(1f, 1f, 1f, alpha); }
        TMP_Text l = row.Find("Label") != null ? row.Find("Label").GetComponent<TMP_Text>() : null;
        TMP_Text v = row.Find("Value") != null ? row.Find("Value").GetComponent<TMP_Text>() : null;
        if (l != null) { l.text = label; l.color = color; }
        if (v != null) { v.text = value; v.color = color; }
        rows.Add(row);
    }

    // The total counts up to the new price after gems are set
    private void CountUp(int from, int to)
    {
        if (totalValue == null || from == to) { return; }
        countTween?.Kill();
        int shown = from;
        totalValue.text = from.ToString();
        countTween = DOTween.To(() => shown, x => { shown = x; totalValue.text = x.ToString(); }, to, 0.8f)
            .SetEase(Ease.OutCubic).SetUpdate(true)
            .OnComplete(() => { totalValue.text = to.ToString(); Punch(totalValue.transform, 0.2f); });
    }

    private void Banner(string text, Color color)
    {
        if (bannerText == null) { return; }
        bannerTween?.Kill();
        bannerText.text = text;
        bannerText.color = color;
        bannerText.alpha = 1f;
        Punch(bannerText.transform, 0.1f);
        bannerTween = bannerText.DOFade(0f, 0.5f).SetDelay(bannerSeconds).SetUpdate(true);
    }

    private static void Punch(Transform t, float amount)
    {
        if (t == null) { return; }
        t.DOKill(true);
        t.DOPunchScale(Vector3.one * amount, 0.25f, 6).SetUpdate(true);
    }

    private static void Shake(LoadoutSlotView v)
    {
        if (v == null) { return; }
        RectTransform rt = (RectTransform)v.transform;
        rt.DOKill(true);
        rt.DOShakeAnchorPos(0.25f, new Vector2(6f, 0f), 20, 0f).SetUpdate(true);
    }

    private static string Colored(string text, Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";

    // =========================================================
    // HINTS (shown by the loadout screen's hint bar)
    // =========================================================

    /// <summary>Changes whenever the hints do.</summary>
    public string HintKey
    {
        get
        {
            TreasureBag.Piece sel = selectedSlot != null ? selectedSlot.treasure : null;
            return IsCombining ? $"c{(FreeLeft > 0 && slots.Count > 0 ? 1 : 0)}{(placed.Count > 0 ? 1 : 0)}{(OpenTargets().Count > 1 ? 1 : 0)}"
                               : $"b{(CanCombine(sel) ? 1 : 0)}";
        }
    }

    public List<LoadoutScreenUI.HintDef> Hints(LoadoutScreenUI.HintDef tabs, LoadoutScreenUI.HintDef close)
    {
        string[] submitKb = { "<Keyboard>/space" }, submitPad = { "<Gamepad>/buttonSouth" };
        var list = new List<LoadoutScreenUI.HintDef>();
        if (!IsCombining)
        {
            if (CanCombine(selectedSlot != null ? selectedSlot.treasure : null)) { list.Add(new LoadoutScreenUI.HintDef(combinePrompt, submitKb, submitPad)); }
            list.Add(tabs);
            list.Add(close);
            return list;
        }
        if (FreeLeft > 0 && slots.Count > 0) { list.Add(new LoadoutScreenUI.HintDef(placePrompt, submitKb, submitPad)); }
        if (placed.Count > 0)
        {
            list.Add(new LoadoutScreenUI.HintDef(removeAllPrompt, new[] { "<Keyboard>/x" }, new[] { "<Gamepad>/buttonWest" }));
            list.Add(new LoadoutScreenUI.HintDef(confirmPrompt, new[] { "<Keyboard>/f" }, new[] { "<Gamepad>/buttonNorth" }));
        }
        if (OpenTargets().Count > 1)
        {
            list.Add(new LoadoutScreenUI.HintDef(switchPrompt, new[] { "<Keyboard>/q", "<Keyboard>/e" }, new[] { "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder" }));
        }
        list.Add(new LoadoutScreenUI.HintDef(backPrompt, new[] { "<Keyboard>/escape" }, new[] { "<Gamepad>/buttonEast" }));
        return list;
    }
}
