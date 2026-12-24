using DG.Tweening;
using UnityEngine;

/// <summary>
/// A small stash in an alcove of a loop tunnel (placed by LoopCorridors). Like the secret cache, it bursts open the
/// first time the player gets close: emeralds and gold fly out, and sometimes there's a key. Amounts are rolled
/// when the floor is built (LoopCorridorSettings).
/// </summary>
public class TunnelStash : MonoBehaviour
{
    [Tooltip("Player within this distance opens it.")]
    [SerializeField] private float openRadius = 1.4f;
    [Tooltip("Optional lid that flies off when it opens.")]
    [SerializeField] private Transform lid;
    [SerializeField] private AudioClip openSound;

    [HideInInspector] public int emeralds, coins;
    [HideInInspector] public ShopItemDefinition key;

    private bool opened;

    public void SetLid(Transform t) { lid = t; }

    private void Update()
    {
        if (opened) { return; }
        PlayerController player = PlayerController.instance;
        if (player == null || player.CharacterHealthComponent.CurrentHP <= 0f) { return; }
        if (Vector3.Distance(player.transform.position + Vector3.up * 0.5f, transform.position) > openRadius) { return; }
        Open();
    }

    public void Open()
    {
        if (opened) { return; }
        opened = true;
        CoopWorld.Opened(this);
        Vector3 at = transform.position + Vector3.up * 0.5f;
        if (emeralds > 0) { CoinPickup.DropEmeralds(at, emeralds, 3); }
        if (coins > 0) { CoinPickup.Drop(at, coins, 4); }
        if (key != null && PlayerUpgrades.Instance != null)
        {
            PlayerUpgrades.Instance.AddKey(key.keyType);
            ItemPickupPopup.Show(key.displayName, "Found in a hidden stash", key.icon, "key:" + key.keyType);
        }

        if (openSound != null) { AudioSource.PlayClipAtPoint(openSound, transform.position); }
        else if (SoundManager.instance != null) { SoundManager.instance.DoorSound_Open(transform.position); }
        if (RumbleManager.instance != null) { RumbleManager.instance.RumblePulse(0.3f, 0.6f, 0.12f); }

        transform.DOPunchScale(new Vector3(0.15f, -0.15f, 0.15f), 0.3f, 6).SetLink(gameObject);
        if (lid != null)
        {
            lid.DOLocalMove(lid.localPosition + new Vector3(0f, 0.4f, -0.2f), 0.35f).SetEase(Ease.OutQuad).SetLink(gameObject);
            lid.DOLocalRotate(new Vector3(-70f, 0f, 0f), 0.35f).SetLink(gameObject);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, openRadius);
    }
}
