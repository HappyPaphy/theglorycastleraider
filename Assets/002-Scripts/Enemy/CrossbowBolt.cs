using UnityEngine;

/// <summary>
/// The bolt of EnemyCrossbowman: fast and straight. It sticks in walls and furniture for a moment,
/// and when the player parries it, it flies back into the man who shot it.
/// </summary>
public class CrossbowBolt : MonoBehaviour
{
    [SerializeField] private float speed = 24f;
    [SerializeField] private float radius = 0.06f;
    [Tooltip("What it sticks in: floors, walls, furniture.")]
    [SerializeField] private LayerMask solid = 1281;
    [SerializeField] private float stickTime = 4f;
    [SerializeField] private float returnTime = 0.22f;

    private EnemyEntity owner;
    private LayerMask playerLayer;
    private Vector3 returnFrom;
    private float age, returning = -1f; // returning: seconds since the parry, -1 = not parried
    private bool stuck;

    public void Launch(EnemyEntity shooter, LayerMask player)
    {
        owner = shooter;
        playerLayer = player;
    }

    private void Update()
    {
        if (stuck) { return; }
        if (returning >= 0f) { FlyBack(); return; }
        age += Time.deltaTime;
        if (age > 4f) { Destroy(gameObject); return; }

        Vector3 from = transform.position, direction = transform.forward;
        float length = speed * Time.deltaTime;

        // A sphere cast doesn't notice what it starts in: the player may stand right in front of the crossbow
        Collider touched = PhysicsQuery.First(from, radius, playerLayer, QueryTriggerInteraction.Ignore);
        if (touched != null) { HitPlayer(touched); return; }

        bool hitsSolid = Physics.Raycast(from, direction, out RaycastHit wall, length, solid, QueryTriggerInteraction.Ignore);
        if (Physics.SphereCast(from, radius, direction, out RaycastHit body, length, playerLayer, QueryTriggerInteraction.Ignore) && (!hitsSolid || body.distance <= wall.distance))
        {
            transform.position = from + direction * body.distance;
            HitPlayer(body.collider);
            return;
        }
        if (hitsSolid)
        {
            stuck = true;
            transform.position = wall.point - direction * 0.25f;
            if (SoundManager.instance != null) { SoundManager.instance.WoodenSound_Hit(transform.position); }
            Destroy(gameObject, stickTime);
            return;
        }
        transform.position = from + direction * length;
    }

    private void HitPlayer(Collider body)
    {
        PlayerController player = body.GetComponentInParent<PlayerController>();
        if (player != null && owner != null && !owner.IsDead && owner.ShotHit(player, transform.forward)) // parried
        {
            returning = 0f;
            returnFrom = transform.position;
            return;
        }
        Destroy(gameObject);
    }

    private void FlyBack()
    {
        if (owner == null) { Destroy(gameObject); return; }
        returning += Time.deltaTime;
        Vector3 to = owner.eyesTransform.position + Vector3.down * 0.35f;
        float t = Mathf.Clamp01(returning / returnTime);
        transform.position = Vector3.Lerp(returnFrom, to, t);
        if (to != returnFrom) { transform.rotation = Quaternion.LookRotation(to - returnFrom); }
        if (t < 1f) { return; }
        if (SoundManager.instance != null) { SoundManager.instance.SwordSound_Flesh(to); }
        owner.ShotCameBack();
        Destroy(gameObject);
    }
}
