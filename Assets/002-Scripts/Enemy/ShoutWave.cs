using UnityEngine;

/// <summary>
/// The sound wave of EnemyMegaphone: rings that fly forward and grow. Hits the player once when they touch the rings,
/// stops at walls and closed doors, and fades when the shouter dies.
/// </summary>
public class ShoutWave : MonoBehaviour
{
    [SerializeField] private float speed = 9f;
    [Tooltip("Radius in metres when it leaves the mouth, and at the end of its range.")]
    [SerializeField] private float startRadius = 0.2f;
    [SerializeField] private float endRadius = 0.7f;
    [Tooltip("The rings, first one in front. Their sprites are scaled to the radius.")]
    [SerializeField] private SpriteRenderer[] rings;
    [Tooltip("Metres between the rings.")]
    [SerializeField] private float ringGap = 0.35f;
    [SerializeField] private float fadeTime = 0.2f;

    private EnemyEntity owner;
    private LayerMask playerLayer, wallLayer;
    private float range, travelled, spent = -1f; // spent: seconds since it hit something, -1 = still dangerous

    public void Launch(EnemyEntity shouter, LayerMask player, LayerMask walls, float maxRange)
    {
        owner = shouter;
        playerLayer = player;
        wallLayer = walls;
        range = maxRange;
        UpdateRings();
    }

    private void Update()
    {
        if (spent < 0f) { Fly(); }
        else
        {
            spent += Time.deltaTime;
            if (spent >= fadeTime) { Destroy(gameObject); return; }
        }
        UpdateRings();
    }

    private float Radius => Mathf.Lerp(startRadius, endRadius, range > 0f ? travelled / range : 0f);

    private void Fly()
    {
        if (owner == null || owner.IsDead) { spent = 0f; return; }

        float step = speed * Time.deltaTime;
        Vector3 from = transform.position;

        // The player first, then walls: someone with their back to a wall is still hit
        Collider hit = null;
        if (Physics.SphereCast(from - transform.forward * Radius, Radius, transform.forward, out RaycastHit cast, step + Radius, playerLayer, QueryTriggerInteraction.Ignore)) { hit = cast.collider; }
        if (hit == null) { hit = PhysicsQuery.First(from, Radius, playerLayer, QueryTriggerInteraction.Ignore); }
        PlayerController player = hit != null ? hit.GetComponentInParent<PlayerController>() : null;
        if (player != null && !Physics.Linecast(from, hit.bounds.center, wallLayer, QueryTriggerInteraction.Ignore)) // not around a corner
        {
            spent = 0f;
            owner.ShotHit(player, transform.forward);
            return;
        }

        if (Physics.Raycast(from, transform.forward, step, wallLayer, QueryTriggerInteraction.Ignore)) { spent = 0f; return; }

        transform.position = from + transform.forward * step;
        travelled += step;
        if (travelled >= range) { spent = 0f; }
    }

    private void UpdateRings()
    {
        float alpha = spent < 0f ? 1f : 1f - spent / fadeTime;
        for (int i = 0; i < rings.Length; i++)
        {
            SpriteRenderer ring = rings[i];
            if (ring == null || ring.sprite == null) { continue; }
            float behind = Mathf.Min(i * ringGap, travelled); // they come out of the mouth one after the other
            float size = Radius * (1f - 0.22f * i) * (1f + 0.08f * Mathf.Sin((Time.time * 9f + i * 0.4f) * Mathf.PI * 2f)); // rattles
            ring.transform.localPosition = new Vector3(0f, 0f, -behind);
            ring.transform.localScale = Vector3.one * (size / ring.sprite.bounds.extents.x);
            ring.color = new Color(1f, 1f, 1f, alpha * (1f - 0.25f * i));
        }
    }
}
