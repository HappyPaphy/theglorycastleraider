using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The loadout + inventory screen (Tab). One screen: equipped slots on the left, the inventory grid on the right
/// (tabs: Weapons / Items / Spells / Rings / Treasure), details of the selected thing underneath.
///
/// The look lives in the prefab Resources/Loadout/LoadoutScreen (made once by Tools > UI > Build Loadout Screen
/// from your UI art; edit it freely, it is never overwritten). Rows, slots and tabs are copied at runtime from the
/// templates in it, so styling a template styles all of them.
///
/// Controls: pick a loadout slot (Enter / A / click) then pick an item to put in it. Picking an item while just
/// browsing puts it in the last loadout slot you looked at (or the first free one). X / Delete (gamepad X) empties
/// the selected loadout slot. Q / E or LB / RB switch tabs. Esc / B goes back, Tab closes.
///
/// Treasure tab: opens the treasure view (TreasureViewUI, prefab Resources/Loadout/TreasureView) over the columns:
/// the treasure carried, drawn large, and where gems are set into it. The tabs stay where they are.
/// Opened and closed by EquipmentLoadOut.
/// </summary>
public class LoadoutScreenUI : MonoBehaviour
{
    public const string ResourcePath = "Loadout/LoadoutScreen";

    public enum Tab { Weapons, Items, Spells, Rings, Treasure }

    [Header("Loadout (left)")]
    [Tooltip("Rows are added here (one per slot type).")]
    public RectTransform rowsParent;
    [Tooltip("Copied for every row. Needs a child 'Label' (text) and a child 'Slots' (where its slots go).")]
    public RectTransform rowTemplate;
    public LoadoutSlotView loadoutSlotTemplate;
    public string rightHandName = "RIGHT HAND";
    public string leftHandName = "LEFT HAND";
    public string itemsName = "ITEMS";
    public string spellsName = "SPELLS";
    public string ringsName = "RINGS";

    [Header("Inventory (right)")]
    public RectTransform tabsParent;
    [Tooltip("Copied for every tab (a Button with a text child).")]
    public Button tabTemplate;
    public Color tabColor = new Color(0.65f, 0.65f, 0.65f, 1f);
    public Color tabSelectedColor = new Color(1f, 1f, 0.7f, 1f);
    [Tooltip("Tab name colour (the open tab's name uses the next one).")]
    public Color tabLabelColor = new Color(0.93f, 0.91f, 0.85f, 1f);
    public Color tabLabelSelectedColor = new Color(0.978f, 1f, 0f, 1f);
    public ScrollRect gridScroll;
    public RectTransform gridContent;
    public LoadoutSlotView gridSlotTemplate;
    [Tooltip("Above the grid: the tab name, or what you're choosing for.")]
    public TMP_Text inventoryTitle;
    [Tooltip("Heading above the grid while browsing (while choosing for a slot it says which slot).")]
    public string inventoryName = "INVENTORY";
    [Tooltip("Shown when the tab has nothing in it.")]
    public TMP_Text emptyText;

    [Header("Details (selected thing)")]
    public Image detailIcon;
    public TMP_Text detailName;
    public TMP_Text detailCategory;
    public TMP_Text detailDescription;
    [Tooltip("The numbers (damage, speed, costs, price...), right under the name. Empty for most items.")]
    public TMP_Text detailStats;
    [Tooltip("The description goes right under the numbers (moved down by however many lines they take).")]
    public bool stackDetails = true;
    [Tooltip("Space between the numbers and the description.")]
    public float detailsGap = 16f;
    [Tooltip("Colour of the names in the numbers list ('Damage', 'Sells for'); the values keep the text's own colour.")]
    public Color statLabelColor = new Color(0.55f, 0.75f, 0.78f, 1f);
    [Tooltip("Where the values start, across the numbers list (0-100%).")]
    [Range(20f, 80f)] public float statValueColumn = 50f;

    [Header("Message line (under the grid)")]
    [Tooltip("Says what just happened ('ROYAL SET x3!', 'NO LOOSE GEMS'), then fades. Empty = the grid's title flashes it.")]
    public TMP_Text messageText;

    [Header("Hints")]
    public TMP_Text hintText;
    [TextArea] public string hintBrowsing = "ENTER  Choose     X  Unequip     Q / E  Tabs     ESC  Close";
    [TextArea] public string hintPicking = "ENTER  Equip     ESC  Back";
    [Tooltip("Shown instead while a gamepad is being used.")]
    [TextArea] public string hintBrowsingPad = "A  Choose      X  Unequip      LB / RB  Tabs      B  Close";
    [TextArea] public string hintPickingPad = "A  Equip      B  Back";
    private bool usingPad;

    [Header("Hint icons (your key / button icons from the Input Icon Database)")]
    [Tooltip("Show the controls as your key / button icons instead of text (falls back to the text above without them).")]
    public bool hintIcons = true;
    public float hintIconHeight = 44f;
    [Tooltip("Gap between one control and the next.")]
    public float hintSpacing = 56f;
    public string choosePrompt = "CHOOSE";
    public string unequipPrompt = "UNEQUIP";
    public string tabsPrompt = "TABS";
    public string closePrompt = "CLOSE";
    public string equipPrompt = "EQUIP";
    public string backPrompt = "BACK";
    private RectTransform hintBar;
    private string hintBarKey;
    private InputIconDatabase iconDbOverride; // editor snapshot only

    public struct HintDef
    {
        public string label;
        public string[] kb, pad;
        public HintDef(string label, string[] kb, string[] pad) { this.label = label; this.kb = kb; this.pad = pad; }
    }

    [Header("Empty slot art (filled from the Loadout's own empty sprites when those are set)")]
    public Sprite emptyWeaponSprite;
    public Sprite emptyItemSprite;
    public Sprite emptySpellSprite;
    public Sprite emptyRingSprite;

    [Header("Treasure (top-right, added in code)")]
    [Tooltip("Show the treasure carried (and what it sells for) in the top-right corner.")]
    public bool showTreasure = true;
    public string treasureTitle = "TREASURE";
    [Tooltip("Offset of the treasure strip from the top-right corner of 'Panel'.")]
    public Vector2 treasureOffset = new Vector2(-90f, -46f);

    [Header("Treasure tab (opens the treasure view)")]
    public string treasureTabName = "TREASURE";
    [Tooltip("Shown for the TREASURE tab, over the columns (empty = Resources/Loadout/TreasureView).")]
    public TreasureViewUI treasureViewPrefab;
    [Tooltip("How long the message line shows what just happened.")]
    public float flashSeconds = 2.5f;

    public bool IsOpen => gameObject.activeSelf;
    /// <summary>The treasure view (made the first time the TREASURE tab opens).</summary>
    public TreasureViewUI TreasureView => treasureView;
    private TreasureViewUI treasureView;
    private bool ViewOpen => treasureView != null && treasureView.gameObject.activeSelf;

    private LoadoutTreasureStrip treasureStrip;
    private float flashUntil;     // the grid's title shows a message until then (unscaled time)
    private Color titleColor = Color.white, detailNameColor = Color.white;
    private bool colorsSaved;

    private readonly List<LoadoutSlotView> loadoutSlots = new List<LoadoutSlotView>();
    private readonly List<LoadoutSlotView> gridSlots = new List<LoadoutSlotView>();
    private readonly Dictionary<Tab, Button> tabButtons = new Dictionary<Tab, Button>();
    private bool built;
    private Tab tab = Tab.Weapons;
    private bool picking;
    private LoadoutSlotView pickSlot;   // the loadout slot being filled while picking
    private LoadoutSlotView lastLoadout; // the loadout slot looked at last
    private LoadoutSlotView selected;

    private static PlayerWeaponManager PWM => PlayerWeaponManager.instance;
    private static InventoryManager Inv => InventoryManager.instance;

    // =========================================================
    // OPEN / CLOSE (called by EquipmentLoadOut)
    // =========================================================

    public void Show()
    {
        gameObject.SetActive(true);
        Build();
        picking = false;
        pickSlot = null;
        Refresh();
        SetTreasureView(tab == Tab.Treasure);
        LoadoutSlotView first = loadoutSlots.Count > 0 ? loadoutSlots[0] : null;
        if (!ViewOpen && first != null) { SelectView(first); }
    }

    public void Hide()
    {
        picking = false;
        pickSlot = null;
        if (treasureView != null) { treasureView.Close(); } // nothing placed in it is kept
        EndFlash();
        ClearMessage();
        if (EventSystem.current != null && selected != null && EventSystem.current.currentSelectedGameObject == selected.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
        gameObject.SetActive(false);
    }

    /// <summary>Redraw everything from the current equipment / inventory.</summary>
    public void Refresh()
    {
        if (!built || PWM == null) { return; }

        foreach (LoadoutSlotView v in loadoutSlots)
        {
            Item it = GetEquipped(v.slotType, v.slotIndex);
            v.Show(it, EmptySprite(v.slotType), false, CountOf(it));
        }
        RebuildGrid();
        UpdateTitleAndHint();
        if (selected != null) { ShowSelected(selected); }
        if (treasureStrip != null) { treasureStrip.Redraw(); }
        if (ViewOpen) { treasureView.Refresh(); }
    }

    // =========================================================
    // INPUT
    // =========================================================

    private void Update()
    {
        InputSchemeManager input = InputSchemeManager.instance;
        DetectDevice();
        RefreshHintIcons();
        if (flashUntil > 0f && Time.unscaledTime >= flashUntil) { EndFlash(); }

        if (input != null && input.IsCancelPressed)
        {
            input.IsCancelPressed = false;
            if (ViewOpen && treasureView.Back()) { } // combining: back to the treasure list
            else if (picking) { CancelPick(); }
            else if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.CloseScreen(); return; }
        }

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        // Tabs
        int dir = 0;
        if (pad != null) { if (pad.leftShoulder.wasPressedThisFrame) { dir = -1; } else if (pad.rightShoulder.wasPressedThisFrame) { dir = 1; } }
        if (kb != null) { if (kb.qKey.wasPressedThisFrame) { dir = -1; } else if (kb.eKey.wasPressedThisFrame) { dir = 1; } }
        if (dir != 0 && !picking && !(ViewOpen && treasureView.Step(dir))) // combining: Q / E switch the treasure instead
        {
            int n = System.Enum.GetValues(typeof(Tab)).Length;
            ShowTab((Tab)(((int)tab + dir + n) % n));
            SelectFirstGrid();
        }

        // Unequip the selected loadout slot
        bool unequip = (kb != null && (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)) ||
                       (pad != null && pad.buttonWest.wasPressedThisFrame);
        if (unequip && !picking && !ViewOpen && selected != null && selected.isLoadoutSlot) { Unequip(selected); }

        // Keep something selected for keyboard / gamepad
        EventSystem es = EventSystem.current;
        if (ViewOpen) { treasureView.EnsureSelection(); }
        else if (es != null)
        {
            GameObject sel = es.currentSelectedGameObject;
            if (sel == null || !sel.transform.IsChildOf(transform) || !sel.activeInHierarchy)
            {
                if (picking && gridSlots.Count > 0) { SelectView(gridSlots[0]); }
                else if (lastLoadout != null) { SelectView(lastLoadout); }
                else if (loadoutSlots.Count > 0) { SelectView(loadoutSlots[0]); }
            }
        }
    }

    // =========================================================
    // SLOT EVENTS
    // =========================================================

    private void OnSlotSelected(LoadoutSlotView v)
    {
        selected = v;
        ShowSelected(v);

        if (v.isLoadoutSlot)
        {
            if (picking || tab == Tab.Treasure) { return; } // the treasure view covers the loadout: its tab stays up
            if (lastLoadout != v) { lastLoadout = v; SetupNavigation(); } // grid's left edge leads back here
            Tab t = TabFor(v.slotType);
            if (t != tab) { ShowTab(t); }
        }
        else
        {
            ScrollTo(v.transform as RectTransform);
        }
    }

    private void OnSlotClicked(LoadoutSlotView v)
    {
        if (v.isLoadoutSlot)
        {
            if (picking && v == pickSlot) { CancelPick(); return; }
            StartPick(v);
        }
        else if (v.item != null)
        {
            Equip(v.item);
        }
    }

    private void StartPick(LoadoutSlotView slot)
    {
        picking = true;
        pickSlot = slot;
        lastLoadout = slot;
        ShowTab(TabFor(slot.slotType));
        UpdateTitleAndHint();

        if (gridSlots.Count == 0) { return; } // nothing to choose from: stays on the slot, the grid says so

        // Start on what's in the slot now, if it's in the list
        LoadoutSlotView start = gridSlots[0];
        foreach (LoadoutSlotView g in gridSlots) { if (slot.item != null && g.item == slot.item) { start = g; break; } }
        SelectView(start);
    }

    private void CancelPick()
    {
        LoadoutSlotView back = pickSlot;
        picking = false;
        pickSlot = null;
        UpdateTitleAndHint();
        if (back != null) { SelectView(back); }
    }

    private void Equip(Item item)
    {
        if (PWM == null || EquipmentLoadOut.instance == null) { return; }

        LoadoutSlotView target = picking && pickSlot != null && Fits(item, pickSlot.slotType) ? pickSlot : AutoTarget(item);
        if (target == null) { return; }

        EquipmentLoadOut.instance.pendingSlotType = target.slotType;
        EquipmentLoadOut.instance.pendingSlotIndex = target.slotIndex;
        EquipmentLoadOut.instance.EquipSelectedItem(item, false); // equips and refreshes the screen

        picking = false;
        pickSlot = null;
        UpdateTitleAndHint();
        SelectView(target);
    }

    private void Unequip(LoadoutSlotView slot)
    {
        if (PWM == null || slot.item == null) { return; }
        PWM.UnequipSlot(slot.slotType, slot.slotIndex);
        if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.RefreshUI(); } else { Refresh(); }
        ShowDetails(null);
    }

    // Browsing (no slot picked): the last loadout slot looked at if the item fits it, else the first empty slot
    // that fits, else the first slot that fits.
    private LoadoutSlotView AutoTarget(Item item)
    {
        if (lastLoadout != null && Fits(item, lastLoadout.slotType)) { return lastLoadout; }
        LoadoutSlotView firstFit = null;
        foreach (LoadoutSlotView v in loadoutSlots)
        {
            if (!Fits(item, v.slotType)) { continue; }
            if (v.item == null) { return v; }
            if (firstFit == null) { firstFit = v; }
        }
        return firstFit;
    }

    // One line of the numbers list: the name (dim) and its value, the values lined up in a column
    private string StatLine(string label, string value) =>
        Colored(label, statLabelColor) + "<indent=" + statValueColumn.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%>" + value + "</indent>\n";

    // The description starts right under the numbers, however many lines they take (its bottom edge stays put)
    private float descBottom = float.NaN;
    private void LayoutDetails()
    {
        if (!stackDetails || detailStats == null || detailDescription == null) { return; }
        RectTransform st = detailStats.rectTransform, de = detailDescription.rectTransform;
        // Both must hang from a top point (not stretched up and down)
        if (st.anchorMin.y != st.anchorMax.y || de.anchorMin.y != de.anchorMax.y || st.anchorMin.y != de.anchorMin.y) { return; }

        float statsTop = st.anchoredPosition.y + st.rect.height * (1f - st.pivot.y);
        if (float.IsNaN(descBottom)) { descBottom = de.anchoredPosition.y - de.rect.height * de.pivot.y; }

        float h = string.IsNullOrEmpty(detailStats.text) ? 0f : detailStats.GetPreferredValues(detailStats.text, st.rect.width, 0f).y;
        st.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(1f, h));
        st.anchoredPosition = new Vector2(st.anchoredPosition.x, statsTop - st.rect.height * (1f - st.pivot.y));

        float top = h > 0f ? statsTop - h - detailsGap : statsTop;
        float height = Mathf.Max(1f, top - descBottom);
        de.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        de.anchoredPosition = new Vector2(de.anchoredPosition.x, top - height * (1f - de.pivot.y));
    }

    private static string Colored(string text, Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";

    // What just happened: on the message line under the grid, which then fades (no message line: the grid's title
    // shows it for a moment instead)
    private Tween messageTween;
    /// <summary>Says what just happened on the message line under the grid (it fades after flashSeconds).</summary>
    public void ShowMessage(string text, Color color)
    {
        if (messageText != null)
        {
            messageTween?.Kill();
            messageText.text = text;
            messageText.color = color;
            messageText.alpha = 1f;
            messageText.transform.DOKill(true);
            messageText.transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6).SetUpdate(true);
            messageTween = messageText.DOFade(0f, 0.5f).SetDelay(flashSeconds).SetUpdate(true);
            return;
        }
        if (inventoryTitle == null) { return; }
        SaveColors();
        flashUntil = Time.unscaledTime + flashSeconds;
        inventoryTitle.text = text.ToUpper();
        inventoryTitle.color = color;
        inventoryTitle.transform.DOKill(true);
        inventoryTitle.transform.DOPunchScale(Vector3.one * 0.12f, 0.25f, 6).SetUpdate(true);
    }

    private void ClearMessage()
    {
        messageTween?.Kill();
        if (messageText != null) { messageText.text = string.Empty; }
    }

    private void EndFlash()
    {
        if (flashUntil <= 0f) { return; }
        flashUntil = 0f;
        if (inventoryTitle != null) { inventoryTitle.color = titleColor; }
        UpdateTitleAndHint();
    }

    // =========================================================
    // BUILDING (once, from the templates)
    // =========================================================

    private void Build()
    {
        if (built) { return; }
        built = true;
        SaveColors();

        EquipmentLoadOut lo = EquipmentLoadOut.instance;
        if (lo != null)
        {
            if (lo.emptyWeaponSprite != null) { emptyWeaponSprite = lo.emptyWeaponSprite; }
            if (lo.emptyItemSprite != null) { emptyItemSprite = lo.emptyItemSprite; }
            if (lo.emptySpellSprite != null) { emptySpellSprite = lo.emptySpellSprite; }
            if (lo.emptyRingSprite != null) { emptyRingSprite = lo.emptyRingSprite; }
        }

        foreach (Component c in new Component[] { rowTemplate, loadoutSlotTemplate, tabTemplate, gridSlotTemplate })
        {
            if (c != null) { c.gameObject.SetActive(false); }
        }

        if (PWM != null && rowTemplate != null && loadoutSlotTemplate != null && rowsParent != null)
        {
            AddRow(rightHandName, EquipmentSlotType.RightHand, PWM.rightHandWeapons.Length);
            AddRow(leftHandName, EquipmentSlotType.LeftHand, PWM.leftHandWeapons.Length);
            AddRow(itemsName, EquipmentSlotType.Item, PWM.equippedItems.Length);
            AddRow(spellsName, EquipmentSlotType.Spell, PWM.equippedSpells.Length);
            AddRow(ringsName, EquipmentSlotType.Ring, PWM.equippedRings.Length);
        }

        BuildTabs();

        if (showTreasure && TreasureSettings.Load() != null)
        {
            RectTransform panel = transform.Find("Panel") as RectTransform;
            treasureStrip = LoadoutTreasureStrip.Create(panel != null ? panel : (RectTransform)transform, treasureOffset, treasureTitle);
        }
    }

#if UNITY_EDITOR
    /// <summary>Editor only: fills the screen with sample slots so a snapshot shows the real layout.</summary>
    public void BuildPreview(Sprite[] weaponIcons, Sprite[] itemIcons)
    {
        built = true;
        foreach (Component c in new Component[] { rowTemplate, loadoutSlotTemplate, tabTemplate, gridSlotTemplate })
        {
            if (c != null) { c.gameObject.SetActive(false); }
        }
        Sprite W(int i) => weaponIcons != null && weaponIcons.Length > 0 ? weaponIcons[i % weaponIcons.Length] : null;
        Sprite I(int i) => itemIcons != null && itemIcons.Length > 0 ? itemIcons[i % itemIcons.Length] : null;

        AddRow(rightHandName, EquipmentSlotType.RightHand, 3);
        AddRow(leftHandName, EquipmentSlotType.LeftHand, 3);
        AddRow(itemsName, EquipmentSlotType.Item, 5);
        AddRow(spellsName, EquipmentSlotType.Spell, 4);
        AddRow(ringsName, EquipmentSlotType.Ring, 4);
        int k = 0;
        foreach (LoadoutSlotView v in loadoutSlots)
        {
            bool filled = v.slotIndex == 0 || (v.slotType == EquipmentSlotType.Item && v.slotIndex < 2);
            Sprite s = !filled ? EmptySprite(v.slotType)
                : v.slotType == EquipmentSlotType.Item ? I(k) : W(v.slotType == EquipmentSlotType.LeftHand ? 1 : v.slotType == EquipmentSlotType.Spell ? 4 : k);
            if (v.icon != null) { v.icon.sprite = s; v.icon.enabled = s != null; }
            if (v.countText != null) { v.countText.gameObject.SetActive(filled && v.slotType == EquipmentSlotType.Item); v.countText.text = "7"; }
            k++;
        }
        if (loadoutSlots.Count > 0 && loadoutSlots[0].highlight != null) { loadoutSlots[0].highlight.SetActive(true); }

        BuildTabs();
        for (int i = 0; i < 9; i++)
        {
            LoadoutSlotView v = Instantiate(gridSlotTemplate, gridContent);
            v.gameObject.SetActive(true);
            if (v.icon != null) { v.icon.sprite = W(i); v.icon.enabled = true; }
            if (v.equippedMarker != null) { v.equippedMarker.SetActive(i == 0 || i == 2); }
        }
        if (emptyText != null) { emptyText.gameObject.SetActive(false); }
        if (detailIcon != null) { detailIcon.sprite = W(0); detailIcon.enabled = true; }
        if (detailName != null) { detailName.text = "Short Sword"; }
        if (detailCategory != null) { detailCategory.text = "Weapon  -  ShortSword"; }
        if (detailDescription != null) { detailDescription.text = "A plain, reliable blade. Quick swings, low stamina cost; a good partner for a shield."; }
        if (detailStats != null)
        {
            detailStats.text = (StatLine("Damage", "12") + StatLine("Speed", "1.7 / s") + StatLine("Stamina cost", "10")
                + StatLine("Combo", "2 hits") + StatLine("Two-handed", "Yes")).TrimEnd('\n');
        }
        LayoutDetails();
        if (inventoryTitle != null) { inventoryTitle.text = inventoryName; }
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab GameManager"))
        {
            GameObject gm = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            InputIconDatabase db = gm != null ? gm.GetComponentInChildren<InputIconDatabase>(true) : null;
            if (db != null) { iconDbOverride = db; break; }
        }
        RefreshHintIcons();
    }
#endif

    private void BuildTabs()
    {
        if (tabTemplate == null || tabsParent == null) { return; }
        foreach (Tab t in System.Enum.GetValues(typeof(Tab)))
        {
            Button b = Instantiate(tabTemplate, tabsParent);
            b.gameObject.SetActive(true);
            b.name = "Tab " + t;
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { label.text = TabName(t); }
            Tab captured = t;
            b.onClick.AddListener(() => { if (!picking && !(ViewOpen && treasureView.IsCombining)) { ShowTab(captured); SelectFirstGrid(); } });
            b.navigation = new Navigation { mode = Navigation.Mode.None }; // LB / RB (Q / E) switch tabs
            tabButtons[t] = b;
        }
        FitTabs();
        ColorTabs();
    }

    // More tabs than fit the bar at the template's width: narrow them all alike, and give every label the same font
    // size (the largest at which each name still fits)
    private void FitTabs()
    {
        if (tabsParent == null || tabButtons.Count == 0) { return; }
        HorizontalLayoutGroup row = tabsParent.GetComponent<HorizontalLayoutGroup>();
        float spacing = row != null ? row.spacing : 0f;
        float padding = row != null ? row.padding.horizontal : 0f;
        int n = tabButtons.Count;
        float room = tabsParent.rect.width - padding - spacing * (n - 1);
        float width = ((RectTransform)tabTemplate.transform).rect.width;
        if (width * n <= room + 0.5f) { return; }

        width = Mathf.Floor(room / n);
        float scale = 1f;
        var labels = new List<TMP_Text>();
        foreach (Button b in tabButtons.Values)
        {
            ((RectTransform)b.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label == null) { continue; }
            labels.Add(label);
            float need = label.GetPreferredValues(label.text).x;
            float has = label.rectTransform.rect.width;
            if (need > has && need > 0f) { scale = Mathf.Min(scale, has / need); }
        }
        if (scale >= 1f) { return; }
        foreach (TMP_Text label in labels) { label.fontSize = Mathf.Floor(label.fontSize * scale); }
    }

    private void SaveColors()
    {
        if (colorsSaved) { return; }
        colorsSaved = true;
        if (inventoryTitle != null) { titleColor = inventoryTitle.color; }
        if (detailName != null) { detailNameColor = detailName.color; }
    }

    private void AddRow(string title, EquipmentSlotType type, int count)
    {
        RectTransform row = Instantiate(rowTemplate, rowsParent);
        row.gameObject.SetActive(true);
        row.name = "Row " + type;
        Transform label = row.Find("Label");
        TMP_Text text = label != null ? label.GetComponent<TMP_Text>() : null;
        if (text != null) { text.text = title; }
        Transform slots = row.Find("Slots");
        if (slots == null) { slots = row; }

        for (int i = 0; i < count; i++)
        {
            LoadoutSlotView v = Instantiate(loadoutSlotTemplate, slots);
            v.gameObject.SetActive(true);
            v.name = type + " " + (i + 1);
            v.isLoadoutSlot = true;
            v.slotType = type;
            v.slotIndex = i;
            if (v.slotLabel != null) { v.slotLabel.text = (i + 1).ToString(); }
            v.Selected += OnSlotSelected;
            v.Clicked += OnSlotClicked;
            loadoutSlots.Add(v);
        }
    }

    private void ShowTab(Tab t)
    {
        EndFlash();
        ClearMessage();
        tab = t;
        ColorTabs();
        RebuildGrid();
        SetTreasureView(t == Tab.Treasure);
        UpdateTitleAndHint();
    }

    // The TREASURE tab: the treasure view over the columns (the tabs stay where they are)
    private void SetTreasureView(bool on)
    {
        if (on && treasureView == null)
        {
            TreasureViewUI prefab = treasureViewPrefab != null ? treasureViewPrefab : Resources.Load<TreasureViewUI>(TreasureViewUI.ResourcePath);
            Transform panel = transform.Find("Panel");
            if (prefab != null)
            {
                treasureView = Instantiate(prefab, panel != null ? panel : transform, false);
                treasureView.name = prefab.name;
                treasureView.gameObject.SetActive(false);
                treasureView.Changed += () => { if (treasureStrip != null) { treasureStrip.Redraw(); } };
            }
        }
        bool show = on && treasureView != null;
        foreach (GameObject go in ColumnsUnderView()) { go.SetActive(!show); }
        if (treasureView == null) { return; }
        if (show) { if (!treasureView.gameObject.activeSelf) { treasureView.Open(emptyItemSprite); } }
        else if (treasureView.gameObject.activeSelf) { treasureView.Close(); }
    }

    // What the treasure view covers: the loadout column, the grid and its heading, the details column (not the tabs)
    private IEnumerable<GameObject> ColumnsUnderView()
    {
        if (rowsParent != null && rowsParent.parent != null && rowsParent.parent.parent == transform.Find("Panel")) { yield return rowsParent.parent.gameObject; }
        if (inventoryTitle != null) { yield return inventoryTitle.gameObject; }
        if (gridScroll != null) { yield return gridScroll.gameObject; }
        if (messageText != null) { yield return messageText.gameObject; }
        if (detailName != null && detailName.transform.parent != null && detailName.transform.parent.parent == transform.Find("Panel"))
        {
            yield return detailName.transform.parent.gameObject;
        }
    }

    private void ColorTabs()
    {
        foreach (KeyValuePair<Tab, Button> kv in tabButtons)
        {
            if (kv.Value == null) { continue; }
            if (kv.Value.targetGraphic != null) { kv.Value.targetGraphic.color = kv.Key == tab ? tabSelectedColor : tabColor; }
            TMP_Text label = kv.Value.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { label.color = kv.Key == tab ? tabLabelSelectedColor : tabLabelColor; }
        }
    }

    // =========================================================
    // GAMEPAD / KEYBOARD NAVIGATION (explicit, so it never jumps somewhere odd)
    // =========================================================

    // Loadout: left / right along a row, up / down between rows (same column, clamped), right off a row's end
    // into the grid. Grid: by rows and columns; left off the first column back to the loadout slot you came
    // from (stays in the grid while choosing for a slot). Down onto a shorter last row lands on its last item.
    private void SetupNavigation()
    {
        if (!built) { return; }

        var rows = new List<List<LoadoutSlotView>>();
        EquipmentSlotType? current = null;
        foreach (LoadoutSlotView v in loadoutSlots)
        {
            if (current != v.slotType) { rows.Add(new List<LoadoutSlotView>()); current = v.slotType; }
            rows[rows.Count - 1].Add(v);
        }

        int cols = GridColumns();
        int gridRows = gridSlots.Count == 0 ? 0 : (gridSlots.Count + cols - 1) / cols;

        for (int r = 0; r < rows.Count; r++)
        {
            List<LoadoutSlotView> row = rows[r];
            for (int i = 0; i < row.Count; i++)
            {
                Selectable left = i > 0 ? row[i - 1].button : null;
                Selectable right = i < row.Count - 1 ? row[i + 1].button : GridEntry(r, rows.Count, gridRows, cols);
                Selectable up = r > 0 ? rows[r - 1][Mathf.Min(i, rows[r - 1].Count - 1)].button : null;
                Selectable down = r < rows.Count - 1 ? rows[r + 1][Mathf.Min(i, rows[r + 1].Count - 1)].button : null;
                SetNav(row[i].button, left, right, up, down);
            }
        }

        LoadoutSlotView back = lastLoadout != null ? lastLoadout : (loadoutSlots.Count > 0 ? loadoutSlots[0] : null);
        for (int k = 0; k < gridSlots.Count; k++)
        {
            int col = k % cols, row = k / cols;
            Selectable left = col > 0 ? gridSlots[k - 1].button : (picking || back == null ? null : back.button);
            Selectable right = col < cols - 1 && k + 1 < gridSlots.Count ? gridSlots[k + 1].button : null;
            Selectable up = k - cols >= 0 ? gridSlots[k - cols].button : null;
            Selectable down = k + cols < gridSlots.Count ? gridSlots[k + cols].button
                            : row < gridRows - 1 ? gridSlots[gridSlots.Count - 1].button : null;
            SetNav(gridSlots[k].button, left, right, up, down);
        }
    }

    // Where "right" off the end of loadout row r enters the grid: the grid row at about the same height
    private Selectable GridEntry(int r, int loadoutRows, int gridRows, int cols)
    {
        if (picking || gridSlots.Count == 0) { return null; }
        int gr = loadoutRows <= 1 ? 0 : Mathf.Clamp(Mathf.RoundToInt(r * (gridRows - 1) / (float)(loadoutRows - 1)), 0, gridRows - 1);
        return gridSlots[Mathf.Min(gr * cols, gridSlots.Count - 1)].button;
    }

    private int GridColumns()
    {
        GridLayoutGroup g = gridContent != null ? gridContent.GetComponent<GridLayoutGroup>() : null;
        if (g == null) { return 1; }
        if (g.constraint == GridLayoutGroup.Constraint.FixedColumnCount) { return Mathf.Max(1, g.constraintCount); }
        float w = gridContent.rect.width - g.padding.horizontal + g.spacing.x;
        return Mathf.Max(1, Mathf.FloorToInt(w / Mathf.Max(1f, g.cellSize.x + g.spacing.x)));
    }

    private static void SetNav(Selectable s, Selectable left, Selectable right, Selectable up, Selectable down)
    {
        if (s == null) { return; }
        s.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = left, selectOnRight = right, selectOnUp = up, selectOnDown = down,
        };
    }

    // =========================================================
    // HINT ICONS
    // =========================================================

    private InputIconDatabase IconDb => iconDbOverride != null ? iconDbOverride : InputIconDatabase.instance;

    private InputMode CurrentMode
    {
        get
        {
            if (InputSchemeManager.instance != null) { return InputSchemeManager.instance.CurrentInputMode; }
            return usingPad ? InputMode.Xbox : InputMode.PC;
        }
    }

    private HintDef[] CurrentHints()
    {
        string[] submitKb = { "<Keyboard>/space" }, submitPad = { "<Gamepad>/buttonSouth" };
        string[] backKb = { "<Keyboard>/escape" }, backPad = { "<Gamepad>/buttonEast" };
        HintDef tabs = new HintDef(tabsPrompt, new[] { "<Keyboard>/q", "<Keyboard>/e" }, new[] { "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder" });
        if (picking)
        {
            return new[] { new HintDef(equipPrompt, submitKb, submitPad), new HintDef(backPrompt, backKb, backPad) };
        }
        if (ViewOpen) { return treasureView.Hints(tabs, new HintDef(closePrompt, backKb, backPad)).ToArray(); }
        return new[]
        {
            new HintDef(choosePrompt, submitKb, submitPad),
            new HintDef(unequipPrompt, new[] { "<Keyboard>/x" }, new[] { "<Gamepad>/buttonWest" }),
            new HintDef(tabsPrompt, new[] { "<Keyboard>/q", "<Keyboard>/e" }, new[] { "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder" }),
            new HintDef(closePrompt, backKb, backPad),
        };
    }

    // The current hints as plain text ("SPACE  COMBINE      Q / E  TABS"), for when there are no key icons
    private string HintsAsText()
    {
        var sb = new StringBuilder();
        foreach (HintDef h in CurrentHints())
        {
            string[] keys = usingPad ? h.pad : h.kb;
            for (int i = 0; i < keys.Length; i++) { sb.Append(i > 0 ? " / " : "").Append(keys[i].Substring(keys[i].LastIndexOf('/') + 1).ToUpper()); }
            sb.Append("  ").Append(h.label).Append("      ");
        }
        return sb.ToString().TrimEnd();
    }

    // Rebuilds the icon hint bar when the input mode or browsing / choosing changes (cheap check every frame)
    private void RefreshHintIcons()
    {
        if (hintText == null) { return; }
        InputIconDatabase db = IconDb;
        bool icons = hintIcons && db != null;
        hintText.enabled = !icons;
        if (!icons) { if (hintBar != null) { hintBar.gameObject.SetActive(false); } return; }

        InputMode mode = CurrentMode;
        string key = mode + (picking ? "/pick" : ViewOpen ? "/treasure" + treasureView.HintKey : "/browse");
        if (hintBar != null && hintBarKey == key) { return; }
        hintBarKey = key;

        if (hintBar == null)
        {
            // Sits exactly where the hint text is
            RectTransform src = hintText.rectTransform;
            hintBar = new GameObject("Hint Icons", typeof(RectTransform)).GetComponent<RectTransform>();
            hintBar.SetParent(src.parent, false);
            hintBar.anchorMin = src.anchorMin; hintBar.anchorMax = src.anchorMax; hintBar.pivot = src.pivot;
            hintBar.anchoredPosition = src.anchoredPosition; hintBar.sizeDelta = src.sizeDelta;
            HorizontalLayoutGroup bar = hintBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            bar.childAlignment = TextAnchor.MiddleCenter;
            bar.spacing = hintSpacing;
            bar.childControlWidth = true; bar.childControlHeight = true;
            bar.childForceExpandWidth = false; bar.childForceExpandHeight = false;
        }
        hintBar.gameObject.SetActive(true);
        for (int i = hintBar.childCount - 1; i >= 0; i--)
        {
            GameObject c = hintBar.GetChild(i).gameObject;
            if (Application.isPlaying) { Destroy(c); } else { DestroyImmediate(c); }
        }

        bool pad = mode == InputMode.Xbox || mode == InputMode.PlayStation;
        foreach (HintDef h in CurrentHints())
        {
            RectTransform entry = new GameObject(h.label, typeof(RectTransform)).GetComponent<RectTransform>();
            entry.SetParent(hintBar, false);
            HorizontalLayoutGroup row = entry.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 10f;
            row.childControlWidth = true; row.childControlHeight = true;
            row.childForceExpandWidth = false; row.childForceExpandHeight = false;

            foreach (string path in pad ? h.pad : h.kb)
            {
                Sprite s = db.GetSpriteForPath(path, mode);
                if (s != null)
                {
                    RectTransform ir = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
                    ir.SetParent(entry, false);
                    Image img = ir.gameObject.AddComponent<Image>();
                    img.sprite = s;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    LayoutElement le = ir.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = hintIconHeight;
                    le.preferredWidth = hintIconHeight * s.rect.width / Mathf.Max(1f, s.rect.height);
                }
                else
                {
                    // No icon for this key: its name in brackets
                    string keyName = path.Substring(path.LastIndexOf('/') + 1).ToUpper();
                    HintLabel(entry, "[" + keyName + "]");
                }
            }
            HintLabel(entry, h.label);
        }
    }

    private TMP_Text HintLabel(Transform parent, string text)
    {
        RectTransform lr = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
        lr.SetParent(parent, false);
        TextMeshProUGUI l = lr.gameObject.AddComponent<TextMeshProUGUI>();
        l.font = hintText.font;
        l.fontSharedMaterial = hintText.fontSharedMaterial;
        l.fontSize = hintText.fontSize;
        l.fontStyle = hintText.fontStyle;
        l.color = hintText.color;
        l.text = text;
        l.textWrappingMode = TextWrappingModes.NoWrap;
        l.alignment = TextAlignmentOptions.MidlineLeft;
        l.raycastTarget = false;
        return l;
    }

    // Hints follow the device used last (gamepad vs keyboard / mouse)
    private void DetectDevice()
    {
        bool pad = usingPad;
        Gamepad g = Gamepad.current;
        if (g != null && (g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.dpad.ReadValue().sqrMagnitude > 0.25f ||
                          g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                          g.buttonNorth.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame))
        {
            pad = true;
        }
        Keyboard kb = Keyboard.current;
        Mouse m = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) || (m != null && m.delta.ReadValue().sqrMagnitude > 4f)) { pad = false; }
        if (pad != usingPad) { usingPad = pad; UpdateTitleAndHint(); }
    }

    private void RebuildGrid()
    {
        if (gridContent == null || gridSlotTemplate == null) { return; }

        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        Item selItem = null;
        foreach (LoadoutSlotView g in gridSlots) { if (g != null && g.gameObject == sel) { selItem = g.item; } }

        foreach (LoadoutSlotView g in gridSlots)
        {
            if (g == null) { continue; }
            g.gameObject.SetActive(false); // out of the grid's layout right away (Destroy waits for the end of the frame)
            Destroy(g.gameObject);
        }
        gridSlots.Clear();

        LoadoutSlotView reselect = null;
        if (tab != Tab.Treasure) // the TREASURE tab shows the treasure view instead
        {
            foreach (Item it in ItemsFor(tab))
            {
                if (it == null) { continue; }
                LoadoutSlotView v = NewGridSlot(it.equipmentName);
                v.slotType = SlotTypeFor(it);
                v.Show(it, null, IsEquipped(it), CountOf(it));
                if (selItem != null && it == selItem) { reselect = v; }
            }
        }

        if (emptyText != null) { emptyText.gameObject.SetActive(gridSlots.Count == 0); }
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(gridContent);
        if (gridScroll != null && reselect == null) { gridScroll.verticalNormalizedPosition = 1f; }

        // The selected grid item was rebuilt: select its new copy so the cursor doesn't jump away
        if (reselect != null) { SelectView(reselect); }
        else if (sel != null && sel.transform.IsChildOf(gridContent) && EventSystem.current != null && tab != Tab.Treasure)
        {
            if (gridSlots.Count > 0) { SelectView(gridSlots[0]); }
            else if (lastLoadout != null) { SelectView(lastLoadout); }
        }
    }

    private LoadoutSlotView NewGridSlot(string slotName)
    {
        LoadoutSlotView v = Instantiate(gridSlotTemplate, gridContent);
        v.gameObject.SetActive(true);
        v.name = slotName;
        v.isLoadoutSlot = false;
        v.Selected += OnSlotSelected;
        v.Clicked += OnSlotClicked;
        gridSlots.Add(v);
        return v;
    }

    private void SelectFirstGrid()
    {
        if (gridSlots.Count > 0) { SelectView(gridSlots[0]); }
    }

    private void SelectView(LoadoutSlotView v)
    {
        if (v == null || EventSystem.current == null) { return; }
        if (EventSystem.current.currentSelectedGameObject == v.gameObject) { OnSlotSelected(v); return; }
        EventSystem.current.SetSelectedGameObject(v.gameObject);
    }

    private void UpdateTitleAndHint()
    {
        if (inventoryTitle != null && flashUntil <= 0f)
        {
            inventoryTitle.text = picking && pickSlot != null
                ? "CHOOSE FOR " + SlotName(pickSlot.slotType) + " " + (pickSlot.slotIndex + 1)
                : inventoryName;
        }
        if (hintText != null)
        {
            hintText.text = ViewOpen ? HintsAsText()
                : usingPad ? (picking ? hintPickingPad : hintBrowsingPad) : (picking ? hintPicking : hintBrowsing);
        }
        RefreshHintIcons();
        SetupNavigation(); // picking changes where the grid's left edge leads
        if (emptyText != null && emptyText.gameObject.activeSelf) { emptyText.text = "No " + TabName(tab).ToLower() + " yet"; }
    }

    // Keep the selected grid item inside the visible part of the list
    private void ScrollTo(RectTransform item)
    {
        if (gridScroll == null || gridContent == null || item == null || gridScroll.viewport == null) { return; }
        float contentH = gridContent.rect.height, viewH = gridScroll.viewport.rect.height;
        if (contentH <= viewH) { return; }
        float top = -item.anchoredPosition.y - item.rect.height * (1f - item.pivot.y);
        float bottom = top + item.rect.height;
        float scrollTop = (1f - gridScroll.verticalNormalizedPosition) * (contentH - viewH);
        if (top < scrollTop) { scrollTop = top; }
        else if (bottom > scrollTop + viewH) { scrollTop = bottom - viewH; }
        gridScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(scrollTop / (contentH - viewH));
    }

    // =========================================================
    // DETAILS
    // =========================================================

    private void ShowSelected(LoadoutSlotView v)
    {
        ShowDetails(v != null ? v.item : null);
    }

    private void ShowDetails(Item it)
    {
        if (detailIcon != null)
        {
            detailIcon.enabled = it != null && it.spr_Icon_Frame != null;
            if (it != null) { detailIcon.sprite = it.spr_Icon_Frame; }
            TreasureIconOverlay.Apply(detailIcon, null, null); // no set gems drawn over equipment
        }
        if (detailName != null) { detailName.text = it != null ? it.equipmentName : ""; detailName.color = detailNameColor; }
        if (detailCategory != null) { detailCategory.text = it != null ? CategoryName(it) : ""; }
        if (detailDescription != null) { detailDescription.text = it != null ? it.GetDescription() : ""; }
        if (detailStats != null) { detailStats.text = it is Weapon w ? WeaponStats(w) : ""; }
        LayoutDetails();
    }

    private string WeaponStats(Weapon w)
    {
        var sb = new StringBuilder();
        bool shield = w.weaponCategory == WeaponCategory.Shield;
        bool caster = w.weaponCategory == WeaponCategory.PyromancyFlame || w.weaponCategory == WeaponCategory.SorceryCatalyst;

        if (w.damage > 0f) { sb.Append(StatLine("Damage", w.damage.ToString("0.#"))); }
        if (w.attackCooldown > 0f && !shield) { sb.Append(StatLine("Speed", (1f / w.attackCooldown).ToString("0.0") + " / s")); }
        if (w.staminaCost > 0f && !caster) { sb.Append(StatLine("Stamina cost", w.staminaCost.ToString("0.#"))); }
        if (caster && w.manaCost > 0f) { sb.Append(StatLine("Mana cost", w.manaCost.ToString("0.#"))); }
        if (shield || w.blockStaminaDamageModifier != 1f)
        {
            sb.Append(StatLine("Block stamina", "x" + w.blockStaminaDamageModifier.ToString("0.##")));
        }
        if (w.comboLength > 1 && !shield && !caster) { sb.Append(StatLine("Combo", w.comboLength + " hits")); }
        sb.Append(StatLine("Two-handed", w.canTwoHand
            ? (w.twoHandedDamageMultiplier != 1f ? "Yes (x" + w.twoHandedDamageMultiplier.ToString("0.##") + " dmg)" : "Yes")
            : "No"));
        return sb.ToString().TrimEnd('\n');
    }

    // =========================================================
    // DATA HELPERS
    // =========================================================

    private static Item GetEquipped(EquipmentSlotType t, int i)
    {
        if (PWM == null) { return null; }
        switch (t)
        {
            case EquipmentSlotType.RightHand: return i < PWM.rightHandWeapons.Length ? PWM.rightHandWeapons[i] : null;
            case EquipmentSlotType.LeftHand: return i < PWM.leftHandWeapons.Length ? PWM.leftHandWeapons[i] : null;
            case EquipmentSlotType.Item: return i < PWM.equippedItems.Length ? PWM.equippedItems[i] : null;
            case EquipmentSlotType.Spell: return i < PWM.equippedSpells.Length ? PWM.equippedSpells[i] : null;
            case EquipmentSlotType.Ring: return i < PWM.equippedRings.Length ? PWM.equippedRings[i] : null;
        }
        return null;
    }

    private static bool IsEquipped(Item it)
    {
        if (PWM == null || it == null) { return false; }
        foreach (Weapon w in PWM.rightHandWeapons) { if (w == it) { return true; } }
        foreach (Weapon w in PWM.leftHandWeapons) { if (w == it) { return true; } }
        foreach (Item x in PWM.equippedItems) { if (x == it) { return true; } }
        foreach (Item x in PWM.equippedSpells) { if (x == it) { return true; } }
        foreach (Item x in PWM.equippedRings) { if (x == it) { return true; } }
        return false;
    }

    private static int CountOf(Item it)
    {
        if (it == null || Inv == null || it.itemCategory != ItemCategory.Consumable) { return 0; }
        return Inv.consumables.TryGetValue(it.itemType, out int n) ? n : 0;
    }

    private static IEnumerable<Item> ItemsFor(Tab t)
    {
        if (Inv == null) { yield break; }
        switch (t)
        {
            case Tab.Weapons: foreach (Weapon w in Inv.weapons) { yield return w; } break;
            case Tab.Items: foreach (Item i in Inv.consumablesList) { yield return i; } break;
            case Tab.Spells:
                foreach (Item i in Inv.magics) { yield return i; }
                foreach (Item i in Inv.pyromancies) { yield return i; }
                break;
            case Tab.Rings: foreach (Item i in Inv.rings) { yield return i; } break;
        }
    }

    private static bool Fits(Item it, EquipmentSlotType t)
    {
        switch (t)
        {
            case EquipmentSlotType.RightHand:
            case EquipmentSlotType.LeftHand: return it is Weapon;
            case EquipmentSlotType.Item: return it.itemCategory == ItemCategory.Consumable;
            case EquipmentSlotType.Spell: return it.itemCategory == ItemCategory.Magic || it.itemCategory == ItemCategory.Pyromancy;
            case EquipmentSlotType.Ring: return it.itemCategory == ItemCategory.Ring;
        }
        return false;
    }

    private static EquipmentSlotType SlotTypeFor(Item it)
    {
        if (it is Weapon) { return EquipmentSlotType.RightHand; }
        switch (it.itemCategory)
        {
            case ItemCategory.Consumable: return EquipmentSlotType.Item;
            case ItemCategory.Ring: return EquipmentSlotType.Ring;
            default: return EquipmentSlotType.Spell;
        }
    }

    private static Tab TabFor(EquipmentSlotType t)
    {
        switch (t)
        {
            case EquipmentSlotType.Item: return Tab.Items;
            case EquipmentSlotType.Spell: return Tab.Spells;
            case EquipmentSlotType.Ring: return Tab.Rings;
            default: return Tab.Weapons;
        }
    }

    private Sprite EmptySprite(EquipmentSlotType t)
    {
        switch (t)
        {
            case EquipmentSlotType.Item: return emptyItemSprite;
            case EquipmentSlotType.Spell: return emptySpellSprite;
            case EquipmentSlotType.Ring: return emptyRingSprite;
            default: return emptyWeaponSprite;
        }
    }

    private string TabName(Tab t)
    {
        switch (t)
        {
            case Tab.Items: return "ITEMS";
            case Tab.Spells: return "SPELLS";
            case Tab.Rings: return "RINGS";
            case Tab.Treasure: return treasureTabName;
            default: return "WEAPONS";
        }
    }

    private string SlotName(EquipmentSlotType t)
    {
        switch (t)
        {
            case EquipmentSlotType.RightHand: return rightHandName;
            case EquipmentSlotType.LeftHand: return leftHandName;
            case EquipmentSlotType.Item: return itemsName;
            case EquipmentSlotType.Spell: return spellsName;
            default: return ringsName;
        }
    }

    private static string CategoryName(Item it)
    {
        if (it is Weapon w)
        {
            switch (w.weaponCategory)
            {
                case WeaponCategory.Melee: return "Weapon  -  " + w.meleeType;
                case WeaponCategory.Shield: return "Shield  -  " + w.shieldType;
                case WeaponCategory.Bow: return "Bow  -  " + w.bowType;
                case WeaponCategory.PyromancyFlame: return "Pyromancy Flame";
                case WeaponCategory.SorceryCatalyst: return "Sorcery Catalyst";
            }
            return "Weapon";
        }
        switch (it.itemCategory)
        {
            case ItemCategory.Consumable: return "Item";
            case ItemCategory.Ring: return "Ring";
            case ItemCategory.Pyromancy: return "Pyromancy";
            case ItemCategory.Magic: return "Sorcery";
        }
        return it.itemCategory.ToString();
    }
}
