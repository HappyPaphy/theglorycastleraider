using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One slot on the loadout screen: an equipped slot on the left, or an item in the inventory grid on the right.
/// Lives on the slot templates in Resources/Loadout/LoadoutScreen (style them there: frame art, sizes, colours).
/// </summary>
public class LoadoutSlotView : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [Tooltip("The clickable part (its colour tint shows hover / press).")]
    public Button button;
    [Tooltip("Shows the item's framed icon, or the empty-slot art.")]
    public Image icon;
    [Tooltip("Stack size for consumables (hidden for everything else).")]
    public TMP_Text countText;
    [Tooltip("Shown on inventory items you have equipped (your Select Frame, yellow).")]
    public GameObject equippedMarker;
    [Tooltip("Shown while this slot is selected / hovered.")]
    public GameObject highlight;
    [Tooltip("Optional small label, e.g. the slot number on the loadout side.")]
    public TMP_Text slotLabel;

    [HideInInspector] public Item item;
    [HideInInspector] public EquipmentSlotType slotType;
    [HideInInspector] public int slotIndex;
    [HideInInspector] public bool isLoadoutSlot;
    /// <summary>Treasure tab: one of the carried pieces this slot shows (its stack: <see cref="treasureCount"/> alike).</summary>
    [HideInInspector] public TreasureBag.Piece treasure;
    [HideInInspector] public int treasureCount;

    private Image treasureIcon;

    public event Action<LoadoutSlotView> Selected;
    public event Action<LoadoutSlotView> Clicked;

    private void Awake()
    {
        if (button == null) { button = GetComponent<Button>(); }
        if (button != null) { button.onClick.AddListener(() => Clicked?.Invoke(this)); }
        if (highlight != null) { highlight.SetActive(false); }
    }

    /// <summary>Show an item (or the empty art when item is null).</summary>
    public void Show(Item shownItem, Sprite emptySprite, bool equipped, int count)
    {
        item = shownItem;
        treasure = null;
        treasureCount = 0;
        if (treasureIcon != null) { treasureIcon.enabled = false; TreasureIconOverlay.Apply(treasureIcon, null, null); }
        if (icon != null)
        {
            Sprite s = shownItem != null && shownItem.spr_Icon_Frame != null ? shownItem.spr_Icon_Frame : emptySprite;
            icon.sprite = s;
            icon.enabled = s != null;
        }
        if (countText != null)
        {
            countText.gameObject.SetActive(count > 0);
            countText.text = count.ToString();
        }
        if (equippedMarker != null) { equippedMarker.SetActive(equipped); }
    }

    /// <summary>
    /// Show a carried treasure: the frame art (the empty-slot sprite) with the treasure's own icon inside it and its set
    /// gems drawn in their sockets; the count when several alike are carried.
    /// </summary>
    public void ShowTreasure(TreasureBag.Piece piece, int count, Sprite frame)
    {
        item = null;
        treasure = piece;
        treasureCount = count;
        if (icon != null)
        {
            icon.sprite = frame;
            icon.enabled = frame != null;
        }

        Image t = TreasureIcon();
        TreasureSettings s = TreasureSettings.Load();
        Sprite sprite = piece == null ? null : piece.item != null && piece.item.icon != null ? piece.item.icon : s != null ? s.Get(piece.tier).icon : null;
        t.sprite = sprite;
        t.enabled = sprite != null;
        TreasureIconOverlay.Apply(t, piece != null ? piece.item : null, piece != null ? piece.Gems : null);

        if (countText != null)
        {
            countText.gameObject.SetActive(count > 1);
            countText.text = count.ToString();
        }
        if (equippedMarker != null) { equippedMarker.SetActive(false); }
    }

    // The treasure picture sits inside the frame (a child of the icon, so it draws under the highlight and count)
    private Image TreasureIcon()
    {
        if (treasureIcon != null) { return treasureIcon; }
        Transform parent = icon != null ? icon.transform : transform;
        RectTransform rt = new GameObject("Treasure", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(7f, 7f);
        rt.offsetMax = new Vector2(-7f, -7f);
        treasureIcon = rt.gameObject.AddComponent<Image>();
        treasureIcon.preserveAspect = true;
        treasureIcon.raycastTarget = false;
        return treasureIcon;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (highlight != null) { highlight.SetActive(true); }
        Selected?.Invoke(this);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (highlight != null) { highlight.SetActive(false); }
    }

    // Mouse mode: hovering selects (keyboard / gamepad mode keeps its own selection)
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!UIInputMode.IsPointer) { return; }
        if (button != null && button.interactable && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
