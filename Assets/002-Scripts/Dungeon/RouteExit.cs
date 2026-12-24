using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// An exit door. Walk up to it, face it and press the "proceed" button (Q / the minimap button) to go down.
/// - Normal exit: in the last room of the main path. Leads to the next floor as it is.
/// - Route exit ('Is Route Door' on): in a Route Exit Room at the end of a side branch. Gets a route when the floor
///   starts (FloorRoutes): its name over the door, its icon on the door, the frame and glow in its colour.
/// The door prefab is Resources/Dungeon/ExitDoor (Tools > Dungeon > Build Exit Doors; edit it freely, it is never
/// rebuilt). Its forward (blue axis) points into the room.
/// </summary>
public class RouteExit : MonoBehaviour
{
    [Tooltip("On = a route exit (gets a route when the floor starts). Off = the normal exit.")]
    public bool isRouteDoor;

    [Header("Looks")]
    [Tooltip("Route name over the door (route doors only).")]
    public TMP_Text banner;
    [Tooltip("Route icon on the door (route doors only, optional).")]
    public SpriteRenderer icon;
    [Tooltip("Height of the route icon (metres).")]
    public float iconSize = 0.32f;
    [Tooltip("Glow in front of the door: the route's colour, or the colour below for the normal exit.")]
    public Light glow;
    public Color normalGlowColor = new Color(1f, 0.78f, 0.45f);
    [Tooltip("Parts tinted with the route colour (the frame...).")]
    public Renderer[] tinted;
    public float pulseSpeed = 2.5f;

    [Header("Use")]
    [Tooltip("Turns when the door is used: its pivot is on the hinge, the door leaf is its child.")]
    public Transform hinge;
    [Tooltip("Degrees the door swings open (into the room).")]
    public float openAngle = 80f;
    public float openDuration = 0.35f;
    [Tooltip("Optional [Q] prompt on the door, shown while it can be used (off by default: the HUD already shows 'Press Q to proceed').")]
    public GameObject uiButtonPrompt;
    [Tooltip("How close (metres, from the door) you must be to use it.")]
    public float useDistance = 1.8f;

    /// <summary>The route this door leads to (null = the normal exit).</summary>
    public FloorRouteSettings.Route Route { get; private set; }
    /// <summary>The door has been used (it's swinging / swung open).</summary>
    public bool IsOpen { get; private set; }
    /// <summary>The middle of the door, at handle height.</summary>
    public Vector3 UsePoint => transform.position + Vector3.up * 0.9f;

    private float baseIntensity = 1f;
    private bool playerOn, setUp;

    private void Awake()
    {
        if (glow != null) { baseIntensity = glow.intensity; }
        if (uiButtonPrompt != null) { uiButtonPrompt.SetActive(false); }
        if (isRouteDoor) { ShowRoute(false); } // until FloorRoutes gives it a route
    }

    private void Start()
    {
        if (!setUp) { SetupNormal(); }
    }

    /// <summary>Makes this a route exit door.</summary>
    public void Setup(FloorRouteSettings.Route route)
    {
        setUp = true;
        Route = route;
        ShowRoute(true);
        if (banner != null)
        {
            banner.text = route.title;
            banner.color = route.color;
        }
        if (icon != null)
        {
            icon.sprite = route.icon;
            icon.enabled = route.icon != null;
            if (route.icon != null) { icon.transform.localScale = Vector3.one * (iconSize / Mathf.Max(0.01f, route.icon.bounds.size.y)); }
        }
        if (glow != null) { glow.color = route.color; }
        Tint(route.color);
    }

    /// <summary>Makes this a normal exit door (the next floor as it is).</summary>
    public void SetupNormal()
    {
        setUp = true;
        Route = null;
        ShowRoute(false);
        if (glow != null) { glow.color = normalGlowColor; }
        Tint(null);
    }

    private void ShowRoute(bool show)
    {
        if (banner != null) { banner.gameObject.SetActive(show); }
        if (icon != null) { icon.enabled = show && icon.sprite != null; }
    }

    private void Tint(Color? color)
    {
        if (tinted == null) { return; }
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in tinted)
        {
            if (r == null) { continue; }
            if (color == null) { r.SetPropertyBlock(null); continue; }
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color.Value);
            block.SetColor("_Color", color.Value);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Swings the door open (the floor fades out behind it).</summary>
    public void PlayOpen()
    {
        if (IsOpen) { return; }
        IsOpen = true;
        if (uiButtonPrompt != null) { uiButtonPrompt.SetActive(false); }
        if (hinge != null)
        {
            hinge.DOKill();
            foreach (Collider c in hinge.GetComponentsInChildren<Collider>()) { c.enabled = false; } // don't shove the player
            // Negative = the free edge comes toward the room (the side the player is on)
            hinge.DOLocalRotate(hinge.localEulerAngles + new Vector3(0f, -openAngle, 0f), openDuration).SetEase(Ease.OutQuad).SetLink(gameObject);
        }
        if (SoundManager.instance != null) { SoundManager.instance.DoorSound_Open(UsePoint); }
    }

    private void Update()
    {
        if (glow != null) { glow.intensity = baseIntensity * (0.85f + 0.15f * Mathf.Sin(Time.time * pulseSpeed)); }

        // In front of it, close enough and facing it
        bool on = false;
        PlayerController player = PlayerController.instance;
        if (!IsOpen && player != null && player.CharacterHealthComponent != null && player.CharacterHealthComponent.CurrentHP > 0f && GameplayActive())
        {
            Vector3 to = player.transform.position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            on = Vector3.Dot(flat, transform.forward) > 0.05f && flat.magnitude <= useDistance && Mathf.Abs(to.y) <= 1.6f &&
                 InteractFacing.IsPlayerFacing(UsePoint);
        }
        if (uiButtonPrompt != null && uiButtonPrompt.activeSelf != on) { uiButtonPrompt.SetActive(on); }
        if (on != playerOn)
        {
            playerOn = on;
            FloorRoutes.SetPlayerOn(this, on);
        }
    }

    private static bool GameplayActive()
    {
        if (!RoguelikeManager.IsDungeonReady) { return false; }
        if (PauseGame.instance != null && PauseGame.instance.IsPaused) { return false; }
        if (PerkSelectionManager.instance != null && PerkSelectionManager.instance.isPanelActive) { return false; }
        if (TutorialManager.instance != null && TutorialManager.instance.isPanelActive) { return false; }
        if (EquipmentLoadOut.instance != null && EquipmentLoadOut.instance.isPanelActive) { return false; }
        if (ShopUI.IsOpen) { return false; }
        return true;
    }

    private void OnDisable()
    {
        if (playerOn) { playerOn = false; FloorRoutes.SetPlayerOn(this, false); }
        if (uiButtonPrompt != null) { uiButtonPrompt.SetActive(false); }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = isRouteDoor ? Color.cyan : Color.yellow;
        Gizmos.DrawWireSphere(UsePoint, useDistance);
        Gizmos.DrawLine(UsePoint, UsePoint + transform.forward * 0.8f);
    }
}
