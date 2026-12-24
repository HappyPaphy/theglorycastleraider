using UnityEngine;

/// <summary>
/// What is left when a PoisonBottle breaks: flying shards, a pool on the floor and puffs that hang over it for a while.
/// Standing in it hurts every now and then. Running through costs one small hit at most: the first one only comes after
/// "grace" seconds inside, and several clouds never hurt faster than one.
/// The puffs, the pool and the shards are the children of the prefab.
/// </summary>
public class PoisonCloud : MonoBehaviour
{
    [SerializeField] private SpriteRenderer pool;
    [SerializeField] private SpriteRenderer[] puffs;
    [SerializeField] private SpriteRenderer[] shards;

    [Header("Danger")]
    [Tooltip("Radius in metres in which it hurts. The pool on the floor is this wide.")]
    [SerializeField] private float radius = 1.1f;
    [Tooltip("How high it reaches above the floor.")]
    [SerializeField] private float height = 1.4f;
    [SerializeField] private float duration = 4.5f;
    [Tooltip("Seconds until it starts to hurt.")]
    [SerializeField] private float armTime = 0.35f;
    [Tooltip("Seconds in the cloud before the first hit.")]
    [SerializeField] private float grace = 0.4f;
    [Tooltip("Seconds between two hits.")]
    [SerializeField] private float interval = 0.8f;
    [Tooltip("Walls stop it.")]
    [SerializeField] private LayerMask walls = 1280;

    [Header("Look")]
    [SerializeField] private float growTime = 0.3f;
    [SerializeField] private float fadeTime = 0.7f;
    [Tooltip("Size of a puff in metres.")]
    [SerializeField] private float puffSize = 1.05f;
    [SerializeField, Range(0f, 1f)] private float puffAlpha = 0.45f;
    [SerializeField] private float shardTime = 0.55f;

    private static float nextHitAllowed; // shared by all clouds

    private float damage, age, inside;
    private bool burstOnly = true;
    private Vector3[] puffAt, shardSpeed;
    private float[] seeds;
    private Camera cam;

    /// <summary>A cloud on the floor that hurts.</summary>
    public void Spread(float damagePerHit)
    {
        damage = damagePerHit;
        burstOnly = false;
        Prepare();
    }

    /// <summary>Only the shards and a short puff, no danger.</summary>
    public void BurstOnly()
    {
        burstOnly = true;
        Prepare();
    }

    private void Prepare()
    {
        puffAt = new Vector3[puffs.Length];
        seeds = new float[puffs.Length];
        float turn = Random.value * 360f;
        for (int i = 0; i < puffs.Length; i++)
        {
            // spread evenly over the disc, the outer ones lower
            float r = Mathf.Sqrt((i + 0.4f) / puffs.Length);
            Vector3 way = Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward;
            float reach = burstOnly ? 0.25f : radius * 0.8f;
            puffAt[i] = way * (r * reach) + Vector3.up * (burstOnly ? Random.Range(-0.15f, 0.2f) : Mathf.Lerp(height * 0.5f, 0.28f, r) + Random.Range(-0.06f, 0.06f));
            if (!burstOnly && Physics.Linecast(transform.position + Vector3.up * 0.3f, transform.position + puffAt[i], out RaycastHit wall, walls, QueryTriggerInteraction.Ignore))
            {
                puffAt[i] = wall.point + wall.normal * 0.15f - transform.position; // not through a wall
            }
            seeds[i] = Random.value * 10f;
            puffs[i].flipX = Random.value < 0.5f;
        }
        shardSpeed = new Vector3[shards.Length];
        for (int i = 0; i < shards.Length; i++)
        {
            shardSpeed[i] = Quaternion.Euler(0f, i * 360f / shards.Length + Random.Range(-20f, 20f), 0f) * new Vector3(0f, Random.Range(1.6f, 3f), Random.Range(1f, 2.2f));
            shards[i].transform.localPosition = Vector3.up * 0.1f;
        }
        pool.enabled = !burstOnly;
        pool.transform.rotation = Quaternion.Euler(90f, turn, 0f);
        Show();
    }

    private void Update()
    {
        if (puffAt == null) { return; }
        age += Time.deltaTime;
        if (age >= (burstOnly ? Mathf.Max(shardTime, fadeTime) : duration + fadeTime)) { Destroy(gameObject); return; }
        Show();
        if (!burstOnly) { Hurt(); }
    }

    private void Hurt()
    {
        PlayerController player = PlayerController.instance;
        bool isInside = age >= armTime && age < duration && player != null && Reaches(player);
        inside = isInside ? inside + Time.deltaTime : 0f;
        if (inside < grace || Time.time < nextHitAllowed || damage <= 0f) { return; }
        if (player.isExecuting || player.isHeld) { return; } // nothing else hurts then either
        nextHitAllowed = Time.time + interval;
        player.TakeGrabDamage(damage, true); // damage without a direction: can't be blocked, doesn't throw the camera around
    }

    private bool Reaches(PlayerController player)
    {
        CharacterController body = player.GetComponent<CharacterController>();
        if (body == null) { return false; }
        Bounds b = body.bounds;
        Vector3 away = b.center - transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > radius * radius || b.min.y > transform.position.y + height || b.max.y < transform.position.y) { return false; }
        Vector3 middle = transform.position + Vector3.up * 0.4f;
        return !Physics.Linecast(middle, new Vector3(b.center.x, Mathf.Clamp(middle.y, b.min.y, b.max.y), b.center.z), walls, QueryTriggerInteraction.Ignore);
    }

    private void Show()
    {
        if (cam == null) { cam = Camera.main; }
        float life = burstOnly ? 0f : duration;
        float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / growTime), 3f); // bursts out, then hangs
        float fade = 1f - Mathf.Clamp01((age - life) / fadeTime);

        for (int i = 0; i < puffs.Length; i++)
        {
            Transform p = puffs[i].transform;
            float t = age * 1.3f + seeds[i];
            p.position = transform.position + Vector3.Lerp(Vector3.up * 0.1f, puffAt[i], grow) + new Vector3(Mathf.Sin(t) * 0.05f, Mathf.Sin(t * 1.7f) * 0.05f + (1f - fade) * 0.35f, Mathf.Cos(t * 0.8f) * 0.05f);
            if (cam != null) { p.rotation = Quaternion.LookRotation(cam.transform.position - p.position); }
            float size = puffSize * (burstOnly ? 0.6f : 1f) * Mathf.Lerp(0.25f, 1f, grow) * (1f + 0.07f * Mathf.Sin(t * 2.3f)) * (1f + (1f - fade) * 0.25f);
            p.localScale = Vector3.one * (size / puffs[i].sprite.bounds.size.x);
            puffs[i].color = new Color(1f, 1f, 1f, puffAlpha * fade);
        }

        if (pool.enabled)
        {
            Vector3 drawn = pool.sprite.bounds.size; // an oval, stretched back to a round puddle
            pool.transform.localScale = new Vector3(2f * radius * grow / drawn.x, 2f * radius * grow / drawn.y, 1f);
            pool.transform.position = transform.position + Vector3.up * 0.025f;
            pool.color = new Color(1f, 1f, 1f, 0.5f * fade);
        }

        bool flying = age < shardTime;
        for (int i = 0; i < shards.Length; i++)
        {
            shards[i].enabled = flying;
            if (!flying) { continue; }
            Vector3 at = Vector3.up * 0.1f + shardSpeed[i] * age + Vector3.down * (6f * age * age);
            shards[i].transform.position = transform.position + at;
            if (cam != null) { shards[i].transform.rotation = Quaternion.LookRotation(cam.transform.position - shards[i].transform.position) * Quaternion.Euler(0f, 0f, age * 900f + i * 70f); }
        }
    }
}
