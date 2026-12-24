using UnityEngine;

/// <summary>
/// The bottle EnemyPlagueDoctor throws. It flies in an arc to where the player stood, bursts on whatever it touches first
/// and leaves a PoisonCloud on the floor there. It can be blocked, and when the player parries it, it flies back into his mask.
/// </summary>
public class PoisonBottle : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private PoisonCloud cloudPrefab;
    [SerializeField] private float radius = 0.13f;
    [SerializeField] private float gravity = 12f;
    [Tooltip("Seconds in the air: this, plus a bit for every metre. Longer = easier to walk away from.")]
    [SerializeField] private float airTime = 0.55f;
    [SerializeField] private float airTimePerMetre = 0.05f;
    [Tooltip("Degrees per second it tumbles.")]
    [SerializeField] private float spin = 620f;
    [Tooltip("Seconds it needs to fly back after a parry.")]
    [SerializeField] private float returnTime = 0.35f;
    [Tooltip("What it breaks on, and where the cloud can lie: floors, walls, furniture.")]
    [SerializeField] private LayerMask solid = 1281;
    [Tooltip("Template for the breaking glass.")]
    [SerializeField] private AudioSource breakSound;

    private EnemyEntity owner;
    private float cloudDamage;
    private LayerMask playerLayer;
    private Vector3 velocity, returnFrom;
    private float age, angle, returning = -1f; // returning: seconds since the parry, -1 = not parried
    private Camera cam;

    public void Launch(EnemyEntity thrower, Vector3 target, LayerMask player, float damageOfCloud)
    {
        cloudDamage = damageOfCloud;
        owner = thrower;
        playerLayer = player;
        Vector3 way = target - transform.position;
        float time = airTime + airTimePerMetre * way.magnitude;
        velocity = way / time + Vector3.up * (0.5f * gravity * time);
        FaceCamera();
    }

    private void Update()
    {
        age += Time.deltaTime;
        angle -= spin * Time.deltaTime;
        if (returning >= 0f) { FlyBack(); } else { Fly(); }
        FaceCamera();
    }

    private void Fly()
    {
        if (age > 6f) { Destroy(gameObject); return; } // fell out of the world

        velocity += Vector3.down * (gravity * Time.deltaTime);
        Vector3 from = transform.position, step = velocity * Time.deltaTime;
        float length = step.magnitude;
        Vector3 direction = length > 0.0001f ? step / length : Vector3.down;

        // A sphere cast doesn't notice what it starts in: the player may have run right into the throw
        Collider touched = PhysicsQuery.First(from, radius, playerLayer, QueryTriggerInteraction.Ignore);
        if (touched != null) { HitPlayer(touched, from); return; }

        bool hitsSolid = Physics.SphereCast(from, radius, direction, out RaycastHit wall, length, solid, QueryTriggerInteraction.Ignore);
        if (Physics.SphereCast(from, radius, direction, out RaycastHit body, length, playerLayer, QueryTriggerInteraction.Ignore) && (!hitsSolid || body.distance <= wall.distance))
        {
            HitPlayer(body.collider, from + direction * body.distance);
            return;
        }
        if (hitsSolid) { Break(from + direction * wall.distance + wall.normal * 0.05f); return; }
        transform.position = from + step;
    }

    private void HitPlayer(Collider body, Vector3 at)
    {
        PlayerController player = body.GetComponentInParent<PlayerController>();
        if (player != null && owner != null && !owner.IsDead && owner.ShotHit(player, velocity)) // parried
        {
            returning = 0f;
            returnFrom = transform.position;
            return;
        }
        Break(at);
    }

    private void FlyBack()
    {
        if (owner == null) { Destroy(gameObject); return; }
        returning += Time.deltaTime;
        float t = Mathf.Clamp01(returning / returnTime);
        transform.position = Vector3.Lerp(returnFrom, owner.eyesTransform.position, t) + Vector3.up * (0.5f * 4f * t * (1f - t));
        if (t < 1f) { return; }

        PlayBreakSound();
        if (cloudPrefab != null) { Instantiate(cloudPrefab, transform.position, Quaternion.identity).BurstOnly(); }
        owner.ShotCameBack();
        Destroy(gameObject);
    }

    private void Break(Vector3 point)
    {
        PlayBreakSound();
        if (cloudPrefab != null)
        {
            bool floor = Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, out RaycastHit ground, 4f, solid, QueryTriggerInteraction.Ignore);
            PoisonCloud cloud = Instantiate(cloudPrefab, floor ? ground.point : point, Quaternion.identity);
            if (floor) { cloud.Spread(owner != null ? cloudDamage : 0f); } else { cloud.BurstOnly(); }
        }
        Destroy(gameObject);
    }

    private void PlayBreakSound()
    {
        if (breakSound != null && SoundManager.instance != null) { using (CoopFx.OnEveryPC) { SoundManager.instance.PlayNewSound(breakSound, transform.position, 100f); } }
    }

    // Always seen from the side, tumbling
    private void FaceCamera()
    {
        if (cam == null) { cam = Camera.main; }
        if (cam == null || sprite == null) { return; }
        sprite.transform.rotation = Quaternion.LookRotation(cam.transform.position - sprite.transform.position) * Quaternion.Euler(0f, 0f, angle);
    }
}
