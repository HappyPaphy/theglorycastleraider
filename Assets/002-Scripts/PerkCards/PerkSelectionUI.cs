using DG.Tweening;
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PerkSelectionUI : MonoBehaviour
{
    [System.Serializable]
    public class OfferSlotUI
    {
        public Image borderImage;
        public Image fillImage;
        public Image shufflefillImage;
        public Button button;
        public Image icon;
        public TMP_Text levelText;
    }

    [System.Serializable]
    public class InventorySlotUI
    {
        public Image borderImage;
        public Image fillImage;
        public Button button;
        public Image icon;
        public TMP_Text levelText;
    }

    [Header("========== ROOT ==========")]
    [SerializeField] private CanvasGroup panelRoot;

    [Header("========== HEADER ==========")]
    [SerializeField] private TMP_Text titleText;

    [Header("========== CARD OFFERS ==========")]
    [SerializeField] private OfferSlotUI[] offerSlotsUI = new OfferSlotUI[3];
    [SerializeField] private Sprite spr_LockedIcon;
    private PerkOffer[] currentOffers;
    private PerkOffer currentSelectedOffer;
    private OfferSlotUI currentSelectedOfferSlotUI;
    private int currentSelectedOfferIndex = -1;

    [Header("========== INVENTORY ==========")]
    [SerializeField]
    private InventorySlotUI[] inventorySlotsUI =
        new InventorySlotUI[9];

    private InventorySlotUI currentSelectedInventorySlotUI;
    private int currentSelectedInventorySlotIndex = -1;

    [Header("========== DESCRIPTION ==========")]
    [SerializeField] private TMP_Text perkNameText;
    [SerializeField] private TMP_Text perkLevelText;
    [SerializeField] private TMP_Text perkDescriptionText;

    [Header("========== COIN ==========")]
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text shuffleCostText;

    [Header("========== MODE ==========")]
    [SerializeField] private TMP_Text replacingCardText;

    [Header("========== TIER COLORS ==========")]
    [SerializeField]
    private Color commonColor = new Color(
        0.20f, 0.60f, 0.20f);

    [SerializeField]
    private Color rareColor = new Color(
        0.20f, 0.80f, 0.90f);

    [SerializeField]
    private Color uniqueColor = new Color(
        0.85f, 0.75f, 0.15f);

    [SerializeField] private float holdDuration = 1.0f;
    [SerializeField] private float shuffleCooldownDuration = 0.5f;
    private float currentHoldTime;
    private float currentShuffleCooldownTime;
    private float currentShuffleHoldTime;
    [HideInInspector] public int CurrentAddingPerkSlotIndex;

    [Header("========== MANAGER ==========")]
    [SerializeField] private PerkSelectionManager selectionManager;

    [Header("========== SHUFFLE SPIN (slot machine) ==========")]
    [Tooltip("Shuffling spins the cards like slot-machine reels before showing the new set.")]
    [SerializeField] private bool spinOnShuffle = true;
    [Tooltip("Seconds until each reel stops (left to right).")]
    [SerializeField] private float[] reelStopTimes = { 0.8f, 1.15f, 1.5f };
    [Tooltip("Seconds per icon at full speed / just before stopping.")]
    [SerializeField] private float spinIntervalFast = 0.045f;
    [SerializeField] private float spinIntervalSlow = 0.18f;
    [Tooltip("How far each icon drops in from above while spinning (pixels).")]
    [SerializeField] private float reelDrop = 45f;
    [Tooltip("Rolling icons are cut off at the edge of their card square. Pixels to shrink that edge inward (e.g. to stay inside the border).")]
    [SerializeField] private float reelMaskPadding = 8f;
    [Tooltip("Bounce of the card when its reel stops.")]
    [SerializeField] private float landPunch = 0.18f;
    [SerializeField] private Color landFlashColor = Color.white;
    [Tooltip("Text on the cards and the description while spinning.")]
    [SerializeField] private string spinningText = "???";
    [Header("Spin sounds (optional, your own clips)")]
    [SerializeField] private AudioClip spinTickSound;
    [SerializeField] private AudioClip reelStopSound;
    [Tooltip("Played instead of Reel Stop when a reel lands on a Rare / Unique card.")]
    [SerializeField] private AudioClip rareStopSound;
    [SerializeField, Range(0f, 1f)] private float spinSoundVolume = 0.6f;

    private bool isSpinning;
    private Coroutine spinRoutine;
    private Vector2[] iconBasePositions;
    private AudioSource spinAudio;

    /// <summary>True while the shuffle reels are spinning (no picking or shuffling until they stop).</summary>
    public bool IsSpinning => isSpinning;


    private void Awake()
    {
        iconBasePositions = new Vector2[offerSlotsUI != null ? offerSlotsUI.Length : 0];
        for (int i = 0; i < iconBasePositions.Length; i++)
        {
            if (offerSlotsUI[i]?.icon != null)
            {
                iconBasePositions[i] = offerSlotsUI[i].icon.rectTransform.anchoredPosition;
                AddReelMask(offerSlotsUI[i].icon.rectTransform);
            }
        }

        SetupOfferButtons();
        SetupInventoryButtons();

        //selectionManager.Close();

        selectionManager.OnChanged += RefreshInventory;
    }

    private void Update()
    {
        HandlePerkSelectionInput();
    }

    // Mouse: clicking a card selects it (shows its details); holding the left button on it fills the bar and
    // picks it, the same as holding Submit. The hold only counts on the card the press started on.
    private RectTransform mouseHoldTarget;

    private void TrackMouseHold()
    {
        Mouse m = Mouse.current;
        if (m == null) { mouseHoldTarget = null; return; }
        if (!m.leftButton.isPressed) { mouseHoldTarget = null; return; }
        if (!m.leftButton.wasPressedThisFrame) { return; }

        Vector2 pos = m.position.ReadValue();
        mouseHoldTarget = null;
        if (offerSlotsUI != null)
        {
            foreach (OfferSlotUI s in offerSlotsUI) { if (s?.button != null && IsUnder(s.button, pos)) { mouseHoldTarget = (RectTransform)s.button.transform; return; } }
        }
        if (inventorySlotsUI != null)
        {
            foreach (InventorySlotUI s in inventorySlotsUI) { if (s?.button != null && IsUnder(s.button, pos)) { mouseHoldTarget = (RectTransform)s.button.transform; return; } }
        }
    }

    private static bool IsUnder(Selectable s, Vector2 screenPos)
    {
        if (s == null || !s.isActiveAndEnabled || !s.interactable) { return false; }
        Canvas c = s.GetComponentInParent<Canvas>();
        Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)s.transform, screenPos, cam);
    }

    // Held with the mouse: the press started on this slot and the pointer is still on it
    private bool MouseHolding(Selectable slot)
    {
        Mouse m = Mouse.current;
        if (m == null || slot == null || mouseHoldTarget == null || !m.leftButton.isPressed) { return false; }
        return mouseHoldTarget == (RectTransform)slot.transform && IsUnder(slot, m.position.ReadValue());
    }

    private void HandlePerkSelectionInput()
    {
        TrackMouseHold();
        if (isSpinning) { currentHoldTime = 0f; currentShuffleHoldTime = 0f; ResetHoldProgress(); return; } // wait for the reels

        HandleCurrentSelectedOffer();
        HandleCurrentSelectedInventorySlot();
        HandleUpdateAllOfferFillImage();
    }

    private void HandleCurrentSelectedOffer()
    {
        if(currentSelectedOffer == null || currentSelectedOfferSlotUI == null) { return; }

        if (selectionManager.CurrentState != SelectionState.Choosing)
        {
            currentHoldTime = 0f;
            currentSelectedOfferSlotUI.fillImage.fillAmount = 0f;
            return; 
        }

        UpdateFillImage(currentSelectedOfferSlotUI.fillImage, currentSelectedOfferIndex, currentSelectedOfferSlotUI.button);
    }

    private void HandleCurrentSelectedInventorySlot()
    {
        if(currentSelectedInventorySlotUI == null) { return; }

        if (selectionManager.CurrentState != SelectionState.Replacing)
        {
            currentHoldTime = 0f;
            currentSelectedInventorySlotUI.fillImage.fillAmount = 0f;
            return; 
        }

        UpdateFillImage(currentSelectedInventorySlotUI.fillImage, currentSelectedInventorySlotIndex, currentSelectedInventorySlotUI.button);
    }

    private void UpdateFillImage(Image fillImage, int currentIndex, Selectable slot = null)
    {
        if (fillImage == null) return;

        // Mouse mode: only holding the mouse on the card counts. Keyboard / gamepad mode: only holding Submit.
        bool held = UIInputMode.IsPointer ? MouseHolding(slot) : InputSchemeManager.instance.IsSubmitHeld;
        if (held)
        {
            currentHoldTime += Time.unscaledDeltaTime;

            fillImage.fillAmount = Mathf.Clamp01(
                currentHoldTime / holdDuration
            );

            if (currentHoldTime >= holdDuration)
            {
                currentHoldTime = 0f;
                fillImage.fillAmount = 0f;
                mouseHoldTarget = null; // one pick per press
                selectionManager.Confirm(currentIndex);
            }
        }
        else
        {
            currentHoldTime = 0f;
            fillImage.fillAmount = 0f;
        }
    }

    private void HandleUpdateAllOfferFillImage()
    {
        if(currentShuffleCooldownTime > 0f)
        {
            currentShuffleCooldownTime -= Time.unscaledDeltaTime;
            return;
        }

        if (InputSchemeManager.instance.IsUIReloadHeld)
        {
            currentShuffleHoldTime += Time.unscaledDeltaTime;

            if (currentShuffleHoldTime >= holdDuration)
            {
                currentShuffleHoldTime = 0f;
                currentShuffleCooldownTime = shuffleCooldownDuration;
                selectionManager.Shuffle();
            }

            foreach (OfferSlotUI offer in offerSlotsUI)
            {
                offer.shufflefillImage.fillAmount = Mathf.Clamp01(
                currentShuffleHoldTime / holdDuration);

                if (currentShuffleHoldTime >= holdDuration)
                {
                    offer.shufflefillImage.fillAmount = 0f;
                }
            }
        }
        else
        {
            currentShuffleHoldTime = 0f;

            foreach (OfferSlotUI offer in offerSlotsUI)
            {
                offer.shufflefillImage.fillAmount = 0f;
            }
        }
    }

    private void ResetHoldProgress()
    {
        currentHoldTime = 0f;

        if (offerSlotsUI != null)
        {
            foreach (OfferSlotUI slot in offerSlotsUI)
            {
                if (slot?.fillImage != null)
                    slot.fillImage.fillAmount = 0f;
            }
        }

        if (inventorySlotsUI != null)
        {
            foreach (InventorySlotUI slot in inventorySlotsUI)
            {
                if (slot?.fillImage != null)
                    slot.fillImage.fillAmount = 0f;
            }
        }
    }

    // =========================================================
    // SETUP
    // =========================================================

    private void SetupOfferButtons()
    {
        if (offerSlotsUI == null)
            return;

        for (int i = 0; i < offerSlotsUI.Length; i++)
        {
            int index = i;

            if (offerSlotsUI[i] == null ||
                offerSlotsUI[i].button == null)
                continue;

            Button button = offerSlotsUI[i].button;

            button.onClick.RemoveAllListeners();

            UIFeedback uiFeedback =
                button.GetComponent<UIFeedback>();

            uiFeedback.onSelected.RemoveAllListeners();
            uiFeedback.onSelected.AddListener(
                () => OnOfferSelected(index));

            // Refresh the perk UI when this button is selected.
            EventTrigger trigger =
                button.GetComponent<EventTrigger>();

            if (trigger == null)
            {
                trigger = button.gameObject
                    .AddComponent<EventTrigger>();
            }

            // Use the component's existing ISelectHandler instead.
            // See the next section for the cleaner implementation.
        }
    }

    private void OnOfferSelected(int index)
    {
        ResetHoldProgress();
        if (isSpinning) { ShowSpinningDescription(); }
        else { UpdateDescription(currentOffers, index); }

        currentSelectedOfferIndex = index;
        currentSelectedOffer = currentOffers[index];
        currentSelectedOfferSlotUI = offerSlotsUI[index];
        currentSelectedInventorySlotUI = null;
    }

    private void SetupInventoryButtons()
    {
        if (inventorySlotsUI == null)
            return;

        for (int i = 0; i < inventorySlotsUI.Length; i++)
        {
            int index = i;

            if (inventorySlotsUI[i] == null ||
                inventorySlotsUI[i].button == null)
                continue;

            Button button = inventorySlotsUI[i].button;

            button.onClick.RemoveAllListeners();

            UIFeedback uiFeedback =
                button.GetComponent<UIFeedback>();

            if (uiFeedback == null)
            {
                uiFeedback = button.gameObject
                    .AddComponent<UIFeedback>();
            }

            uiFeedback.onSelected.RemoveAllListeners();

            uiFeedback.onSelected.AddListener(
                () => OnInventorySlotsUISelected(index));
        }
    }

    private void OnInventorySlotsUISelected(int index)
    {
        ResetHoldProgress();

        if (selectionManager == null)
            return;

        currentSelectedInventorySlotIndex = index;
        currentSelectedOffer = null;
        currentSelectedOfferSlotUI = null;
        currentSelectedInventorySlotUI = inventorySlotsUI[index];

        Debug.Log($"[InventorySlot] OnInventorySlotsUISelected : Index = {index}");

        PerkCardInventory inventory =
            selectionManager.Inventory;

        if (inventory == null ||
            !inventory.IsSlotUnlocked(index) ||
            !inventory.IsSlotOccupied(index))
        {
            if (perkNameText != null)
                perkNameText.color = Color.white;

            ClearDescription();
            return;
        }

        RuntimePerkCard runtimeCard = inventory.GetSlot(index);

        if (runtimeCard == null ||
            runtimeCard.definition == null)
        {
            if (perkNameText != null)
                perkNameText.color = Color.white;

            ClearDescription();
            return;
        }

        PerkCardDefinition definition = runtimeCard.definition;

        if (perkNameText != null)
        {
            perkNameText.color = GetTierColor(definition.Tier);
            perkNameText.text = $"{definition.DisplayName} [LV.{definition.Level}]";
        }

        if (perkLevelText != null)
        {
            perkLevelText.color = GetTierColor(definition.Tier);
            perkLevelText.text = $"[LV. {runtimeCard.level}]";
        }

        if (perkDescriptionText != null)
        {
            perkDescriptionText.color = GetTierColor(definition.Tier);
            perkDescriptionText.text = definition.Description;
        }        
    }

    // =========================================================
    // OPEN / CLOSE
    // =========================================================

    public void ShowChoosing(
        EnergyOrbDefinition orb,
        PerkOffer[] offers,
        int selectedOfferIndex,
        PerkCardInventory inventory,
        int coins)
    {
        Coop.SetTimeScale(0f);

        if (panelRoot != null)
        {
            panelRoot.DOFade(1f, 0.25f).SetUpdate(true);
            panelRoot.interactable = true;
            panelRoot.blocksRaycasts = true;
        }

        Refresh(
            orb,
            offers,
            selectedOfferIndex,
            -1,
            inventory,
            coins,
            false);
    }

    public IEnumerator Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.DOFade(0f, 0.25f).SetUpdate(true);
            panelRoot.interactable = false;
            panelRoot.blocksRaycasts = false;
        }

        yield return new WaitForSecondsRealtime(0.25f);
        Coop.SetTimeScale(1f);
    }

    // =========================================================
    // REFRESH EVERYTHING
    // =========================================================

    public void Refresh(
        EnergyOrbDefinition orb,
        PerkOffer[] offers,
        int selectedOfferIndex,
        int selectedReplacementSlot,
        PerkCardInventory inventory,
        int coins,
        bool isReplacingCard)
    {
        currentOffers = offers;
        StopSpin(); // a refresh shows the real cards (PlayShuffleSpin starts a new spin after a shuffle)

        UpdateHeader(orb);
        UpdateOffers(
            orb,
            offers,
            selectedOfferIndex);

        UpdateInventory(
            inventory,
            selectedReplacementSlot,
            isReplacingCard);

        UpdateDescription(
            offers,
            selectedOfferIndex);

        UpdateCoins(
            orb,
            coins);

        UpdateMode(
            isReplacingCard);
    }

    private void RefreshInventory()
    {
        Debug.Log("[Perk] RefreshInventory");

        UpdateInventory(
            selectionManager.Inventory,
            CurrentAddingPerkSlotIndex,
            false); // Can be true nor false via just want to update inventory
    }

    // =========================================================
    // HEADER
    // =========================================================

    private void UpdateHeader(
        EnergyOrbDefinition orb)
    {
        if (orb == null)
            return;

        string tierName =
            orb.Tier.ToString().ToUpper();

        if (titleText != null)
        {
            titleText.text =
                $"CHOOSE PERK CARD [{tierName}]";

            titleText.color =
                GetTierColor(orb.Tier);
        }

        // If you have another Image representing
        // the outer panel border, you can apply the
        // tier color here as well.
    }

    // =========================================================
    // OFFER CARDS
    // =========================================================

    private void UpdateOffers(
        EnergyOrbDefinition orb,
        PerkOffer[] offers,
        int selectedOfferIndex)
    {
        if (offerSlotsUI == null)
            return;

        for (int i = 0; i < offerSlotsUI.Length; i++)
        {
            OfferSlotUI slot = offerSlotsUI[i];

            if (slot == null)
                continue;

            slot.borderImage.color = GetTierColor(orb.Tier);

            bool hasOffer =
                offers != null &&
                i < offers.Length &&
                offers[i] != null &&
                offers[i].definition != null;

            if (!hasOffer)
            {
                ClearOffer(slot);
                continue;
            }

            PerkOffer offer =
                offers[i];

            PerkCardDefinition card =
                offer.definition;

            // Icon
            if (slot.icon != null)
            {
                slot.icon.sprite = card.Icon;
                slot.icon.enabled = card.Icon != null;
                slot.icon.SetNativeSize();
            }

            // Level
            if (slot.levelText != null)
            {
                slot.levelText.text = offer.IsUpgrade
                    ? $"UP LV. {offer.upgradeFromLevel} > {offer.level}"
                    : $"LV. {offer.level}";
            }

            // Button
            if (slot.button != null)
                slot.button.interactable = true;

            EventSystem.current.SetSelectedGameObject(offerSlotsUI[0].button.gameObject);
        }
    }

    private void ClearOffer(
        OfferSlotUI slot)
    {
        if (slot.icon != null)
        {
            slot.icon.sprite = null;
            slot.icon.enabled = false;
            slot.icon.SetNativeSize();
        }

        if (slot.levelText != null)
            slot.levelText.text = "";

        if (slot.button != null)
            slot.button.interactable = false;
    }

    // =========================================================
    // INVENTORY
    // =========================================================

    private void UpdateInventory(
        PerkCardInventory inventory,
        int selectedReplacementSlot,
        bool replacementMode)
    {
        if (inventory == null ||
            inventorySlotsUI == null)
            return;

        int count =
            Mathf.Min(
                inventorySlotsUI.Length,
                inventory.SlotCount);

        for (int i = 0; i < count; i++)
        {
            InventorySlotUI slot =
                inventorySlotsUI[i];

            if (slot == null)
                continue;

            bool unlocked =
                inventory.IsSlotUnlocked(i);

            bool occupied =
                inventory.IsSlotOccupied(i);

            RuntimePerkCard runtimeCard =
                inventory.GetSlot(i);

            // -----------------------------------------
            // LOCKED SLOT
            // -----------------------------------------

            if (!unlocked)
            {
                if (slot.icon != null)
                {
                    slot.icon.sprite = spr_LockedIcon;
                    slot.icon.enabled = true;
                    slot.icon.SetNativeSize();
                }

                if (slot.levelText != null)
                    slot.levelText.text = "";

                if (slot.button != null)
                    slot.button.interactable = false;

                continue;
            }

            // -----------------------------------------
            // UNLOCKED
            // -----------------------------------------

            if (slot.icon == spr_LockedIcon)
                slot.icon = null;

            // -----------------------------------------
            // EMPTY
            // -----------------------------------------

            if (!occupied || runtimeCard.definition == null)
            {
                if(slot.borderImage != null)
                {
                    slot.borderImage.color = Color.white;
                }

                if (slot.icon != null)
                {
                    slot.icon.sprite = null;
                    slot.icon.enabled = false;
                    slot.icon.SetNativeSize();
                }

                if (slot.levelText != null)
                    slot.levelText.text = "";

                if (slot.button != null)
                {
                    // Empty slots cannot be selected
                    // during replacement.
                    slot.button.interactable =
                        !replacementMode;
                }

                continue;
            }

            // -----------------------------------------
            // OCCUPIED
            // -----------------------------------------

            if (slot.icon != null && runtimeCard.definition != null)
            {
                if (slot.borderImage != null)
                    slot.borderImage.color = GetTierColor(runtimeCard.definition.Tier);

                slot.icon.sprite =
                    runtimeCard.definition.Icon;

                slot.icon.enabled =
                    runtimeCard.definition.Icon != null;

                slot.icon.SetNativeSize();
            }

            if (slot.levelText != null)
            {
                slot.levelText.text =
                    $"LV. {runtimeCard.level}";
            }

            if (slot.button != null)
                slot.button.interactable = true;
        }

        // Clear extra UI slots if your array is smaller/larger.
        for (int i = count; i < inventorySlotsUI.Length; i++)
        {
            InventorySlotUI slot = inventorySlotsUI[i];

            if (slot == null)
                continue;

            if (slot.icon != null)
            {
                slot.icon.sprite = spr_LockedIcon;
                slot.icon.enabled = false;
                slot.icon.SetNativeSize();
            }

            if (slot.button != null)
                slot.button.interactable = false;
        }
    }

    // =========================================================
    // DESCRIPTION
    // =========================================================

    private void UpdateDescription(
        PerkOffer[] offers,
        int selectedOfferIndex)
    {
        if (selectedOfferIndex < 0 ||
            offers == null ||
            selectedOfferIndex >= offers.Length ||
            offers[selectedOfferIndex] == null ||
            offers[selectedOfferIndex].definition == null)
        {
            ClearDescription();
            return;
        }

        PerkOffer offer =
            offers[selectedOfferIndex];

        PerkCardDefinition definition =
            offer.definition;

        string cardDescription =
            definition.Description;

        if (perkNameText != null)
        {
            perkNameText.color = GetTierColor(definition.Tier);
            perkNameText.text = $"{definition.DisplayName} [LV.{definition.Level}]";
        }

        if (perkLevelText != null)
        {
            perkLevelText.color = GetTierColor(definition.Tier);
            perkLevelText.text = $"[LV. {offer.level}]";
        }

        if (perkDescriptionText != null)
        {
            perkDescriptionText.color = GetTierColor(definition.Tier);
            perkDescriptionText.text = cardDescription;
        }
    }

    private void ClearDescription()
    {
        if (perkNameText != null)
            perkNameText.text = "SELECT A PERK CARD";

        if (perkLevelText != null)
            perkLevelText.text = "";

        if (perkDescriptionText != null)
            perkDescriptionText.text = "";
    }

    // =========================================================
    // COINS
    // =========================================================

    private void UpdateCoins(
        EnergyOrbDefinition orb,
        int coins)
    {
        if (coinText != null)
            coinText.text = coins.ToString();

        if (shuffleCostText != null)
        {
            int cost =
                orb != null
                    ? orb.ShuffleCost
                    : 0;

            shuffleCostText.text =
                $"SHUFFLE ({cost} COIN) (Hold)";
        }
    }

    // =========================================================
    // MODE
    // =========================================================

    private void UpdateMode(bool isReplacingCard)
    {
        replacingCardText.gameObject.SetActive(isReplacingCard);
        titleText.gameObject.SetActive(!isReplacingCard);

        foreach (OfferSlotUI ui in offerSlotsUI)
        {
            ui.button.interactable = !isReplacingCard;
        }

        if(isReplacingCard)
        {
            EventSystem.current.SetSelectedGameObject(inventorySlotsUI[0].button.gameObject);
        }
        else
        {
            EventSystem.current.SetSelectedGameObject(offerSlotsUI[0].button.gameObject);
        }
    }

    // =========================================================
    // SHUFFLE SPIN (slot machine)
    // =========================================================

    /// <summary>
    /// After a shuffle: the cards spin like slot-machine reels through random perk icons, slow down and stop one by
    /// one (left to right) on the new cards, each with a bounce and a flash. Picking waits until they have stopped.
    /// </summary>
    public void PlayShuffleSpin()
    {
        if (!spinOnShuffle || offerSlotsUI == null || offerSlotsUI.Length == 0) { return; }
        StopSpin();
        spinRoutine = StartCoroutine(ShuffleSpin());
    }

    private IEnumerator ShuffleSpin()
    {
        isSpinning = true;

        // Icons the reels spin through: every perk card (or at least the ones on offer)
        var pool = new System.Collections.Generic.List<Sprite>();
        if (selectionManager != null && selectionManager.AllCards != null)
        {
            foreach (PerkCardDefinition c in selectionManager.AllCards) { if (c != null && c.Icon != null && !pool.Contains(c.Icon)) { pool.Add(c.Icon); } }
        }
        if (currentOffers != null)
        {
            foreach (PerkOffer o in currentOffers) { if (o?.definition?.Icon != null && !pool.Contains(o.definition.Icon)) { pool.Add(o.definition.Icon); } }
        }

        int n = offerSlotsUI.Length;
        var landed = new bool[n];
        var nextTick = new float[n];
        var last = new Sprite[n];
        var finalSprite = new Sprite[n];
        var finalText = new string[n];
        var finalBorder = new Color[n];
        for (int i = 0; i < n; i++)
        {
            OfferSlotUI s = offerSlotsUI[i];
            if (s == null) { landed[i] = true; continue; }
            finalSprite[i] = s.icon != null ? s.icon.sprite : null;
            finalText[i] = s.levelText != null ? s.levelText.text : "";
            finalBorder[i] = s.borderImage != null ? s.borderImage.color : Color.white;
            if (s.levelText != null) { s.levelText.text = spinningText; }
            if (finalSprite[i] == null) { landed[i] = true; } // empty slot: nothing to spin
        }
        ShowSpinningDescription();

        float t = 0f;
        while (System.Array.IndexOf(landed, false) >= 0)
        {
            t += Time.unscaledDeltaTime;
            bool ticked = false;
            for (int i = 0; i < n; i++)
            {
                if (landed[i]) { continue; }
                OfferSlotUI s = offerSlotsUI[i];
                float stopAt = reelStopTimes != null && reelStopTimes.Length > 0 ? reelStopTimes[Mathf.Min(i, reelStopTimes.Length - 1)] : 1f;

                if (t >= stopAt) { Land(i, finalSprite[i], finalText[i], finalBorder[i]); landed[i] = true; continue; }
                if (t < nextTick[i] || pool.Count == 0 || s.icon == null) { continue; }

                // Next icon drops in from above; the reel slows down toward its stop
                float k = Mathf.Clamp01(t / stopAt);
                float interval = Mathf.Lerp(spinIntervalFast, spinIntervalSlow, k * k);
                nextTick[i] = t + interval;

                Sprite pick = pool[UnityEngine.Random.Range(0, pool.Count)];
                if (pool.Count > 1 && pick == last[i]) { pick = pool[(pool.IndexOf(pick) + 1) % pool.Count]; }
                last[i] = pick;
                s.icon.enabled = true;
                s.icon.sprite = pick;
                s.icon.SetNativeSize();
                RectTransform rt = s.icon.rectTransform;
                Vector2 basePos = BasePos(i);
                rt.DOKill();
                rt.anchoredPosition = basePos + Vector2.up * reelDrop;
                rt.DOAnchorPos(basePos, interval * 0.9f).SetEase(Ease.Linear).SetUpdate(true);
                ticked = true;
            }
            if (ticked) { PlaySpinSound(spinTickSound, 0.5f); }
            yield return null;
        }

        isSpinning = false;
        spinRoutine = null;

        // Show the description of whichever card is selected now
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        int selected = -1;
        for (int i = 0; i < n; i++) { if (offerSlotsUI[i]?.button != null && offerSlotsUI[i].button.gameObject == sel) { selected = i; } }
        if (selected >= 0) { OnOfferSelected(selected); } else { UpdateDescription(currentOffers, -1); }
    }

    // A reel stops on its real card: drops into place with a bounce, flashes the border, plays the stop sound
    private void Land(int i, Sprite sprite, string text, Color border)
    {
        OfferSlotUI s = offerSlotsUI[i];
        if (s.icon != null)
        {
            s.icon.sprite = sprite;
            s.icon.enabled = sprite != null;
            s.icon.SetNativeSize();
            RectTransform rt = s.icon.rectTransform;
            rt.DOKill();
            rt.anchoredPosition = BasePos(i) + Vector2.up * reelDrop * 0.6f;
            rt.DOAnchorPos(BasePos(i), 0.22f).SetEase(Ease.OutBack).SetUpdate(true);
        }
        if (s.levelText != null) { s.levelText.text = text; }
        if (s.button != null)
        {
            Transform card = s.button.transform;
            card.DOKill(true);
            card.DOPunchScale(Vector3.one * landPunch, 0.3f, 6, 0.6f).SetUpdate(true);
        }
        if (s.borderImage != null)
        {
            s.borderImage.DOKill();
            s.borderImage.color = landFlashColor;
            s.borderImage.DOColor(border, 0.35f).SetUpdate(true);
        }

        bool rare = currentOffers != null && i < currentOffers.Length && currentOffers[i]?.definition != null &&
                    currentOffers[i].definition.Tier != OrbTier.Common;
        PlaySpinSound(rare && rareStopSound != null ? rareStopSound : reelStopSound, 1f);
    }

    // Ends a spin at once and puts the real cards back (a refresh, opening or closing the panel)
    private void StopSpin()
    {
        if (spinRoutine != null) { StopCoroutine(spinRoutine); spinRoutine = null; }
        if (!isSpinning) { return; }
        isSpinning = false;
        for (int i = 0; i < offerSlotsUI.Length; i++)
        {
            OfferSlotUI s = offerSlotsUI[i];
            if (s?.icon == null) { continue; }
            s.icon.rectTransform.DOKill();
            s.icon.rectTransform.anchoredPosition = BasePos(i);
        }
    }

    // Puts the icon inside a clipping box the size of its card square, so rolling icons
    // never show outside the card. Only the icon is clipped; the card's other parts are untouched.
    // The box fills the card exactly, so the icon keeps the same position and size.
    private void AddReelMask(RectTransform icon)
    {
        RectTransform card = icon.parent as RectTransform;
        if (card == null || card.name == "Reel Mask") { return; }

        var go = new GameObject("Reel Mask", typeof(RectTransform), typeof(RectMask2D));
        go.layer = icon.gameObject.layer;
        RectTransform mask = (RectTransform)go.transform;
        mask.SetParent(card, false);
        mask.SetSiblingIndex(icon.GetSiblingIndex());
        mask.anchorMin = Vector2.zero;
        mask.anchorMax = Vector2.one;
        mask.offsetMin = Vector2.zero;
        mask.offsetMax = Vector2.zero;
        mask.pivot = card.pivot;
        go.GetComponent<RectMask2D>().padding = Vector4.one * reelMaskPadding;

        icon.SetParent(mask, false);
    }

    private Vector2 BasePos(int i) => iconBasePositions != null && i < iconBasePositions.Length ? iconBasePositions[i] : Vector2.zero;

    private void ShowSpinningDescription()
    {
        if (perkNameText != null) { perkNameText.color = Color.white; perkNameText.text = spinningText; }
        if (perkLevelText != null) { perkLevelText.text = ""; }
        if (perkDescriptionText != null) { perkDescriptionText.text = ""; }
    }

    private void PlaySpinSound(AudioClip clip, float volume)
    {
        if (clip == null) { return; }
        if (spinAudio == null)
        {
            spinAudio = gameObject.AddComponent<AudioSource>();
            spinAudio.playOnAwake = false;
            spinAudio.spatialBlend = 0f;
            spinAudio.ignoreListenerPause = true;
        }
        spinAudio.PlayOneShot(clip, spinSoundVolume * volume);
    }

    // =========================================================
    // NOTIFICATIONS
    // =========================================================

    public void ShowNotEnoughCoins()
    {
        // Replace this with your own popup/toast system.
        // For now this simply logs the message.

        Debug.Log("Not enough coins to shuffle.");
    }

    // =========================================================
    // TIER COLOR
    // =========================================================

    private Color GetTierColor(
        OrbTier tier)
    {
        switch (tier)
        {
            case OrbTier.Common:
                return commonColor;

            case OrbTier.Rare:
                return rareColor;

            case OrbTier.Unique:
                return uniqueColor;

            default:
                return Color.white;
        }
    }

    private void OnDestroy()
    {
        selectionManager.OnChanged -= RefreshInventory;
    }
}