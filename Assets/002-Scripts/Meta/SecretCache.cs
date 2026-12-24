using DG.Tweening;
using UnityEngine;

/// <summary>
/// A hidden treasure box in a secret alcove (e.g. on a ledge only reachable with Wall Run).
/// Bursts open the first time the player gets close: emeralds and gold fly out (amounts in MetaProgressionSettings).
/// </summary>
public class SecretCache : MonoBehaviour
{
    [Tooltip("Player within this distance opens it.")]
    [SerializeField] private float openRadius = 1.4f;
    [Tooltip("Optional lid that flies off when it opens.")]
    [SerializeField] private Transform lid;
    [SerializeField] private AudioClip openSound;

    private bool opened;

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
        MetaProgressionSettings s = MetaProgressionSettings.Load();
        Vector3 at = transform.position + Vector3.up * 0.6f;

        CoinPickup.DropEmeralds(at, MetaRun.RollSecretEmeralds(), 5);
        CoinPickup.Drop(at, Random.Range(s.secretCacheCoinsMin, s.secretCacheCoinsMax + 1), 6);

        if (openSound != null) { AudioSource.PlayClipAtPoint(openSound, transform.position); }
        else if (SoundManager.instance != null) { SoundManager.instance.DoorSound_Open(transform.position); }
        if (RumbleManager.instance != null) { RumbleManager.instance.RumblePulse(0.4f, 0.8f, 0.15f); }

        transform.DOPunchScale(new Vector3(0.15f, -0.15f, 0.15f), 0.3f, 6).SetLink(gameObject);
        if (lid != null)
        {
            lid.DOLocalMove(lid.localPosition + new Vector3(0f, 0.6f, -0.3f), 0.35f).SetEase(Ease.OutQuad).SetLink(gameObject);
            lid.DOLocalRotate(new Vector3(-70f, 0f, 0f), 0.35f).SetLink(gameObject);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, openRadius);
    }
}
