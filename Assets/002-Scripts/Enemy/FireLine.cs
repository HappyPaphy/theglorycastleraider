using UnityEngine;

/// <summary>
/// The line of oil EnemyTorchPeasant pours on the floor, and the fire when he lights it. Standing in it hurts every now and then;
/// running through it costs one small hit at most. It always leaves a gap between its end and the wall, so there is a way around it.
/// The puddles, flames and the light are the children of the prefab.
/// </summary>
public class FireLine : MonoBehaviour
{
    [SerializeField] private SpriteRenderer[] puddles;
    [SerializeField] private SpriteRenderer[] flames;
    [Tooltip("Drawings of the flame, shown one after the other.")]
    [SerializeField] private Sprite[] flameSprites;
    [SerializeField] private Light glow;

    [Header("Danger")]
    [SerializeField] private float length = 2.6f;
    [Tooltip("Metres from the middle of the line in which it hurts.")]
    [SerializeField] private float halfWidth = 0.35f;
    [SerializeField] private float height = 1f;
    [SerializeField] private float duration = 5f;
    [Tooltip("Seconds until it starts to hurt.")]
    [SerializeField] private float armTime = 0.3f;
    [Tooltip("Seconds in the fire before the first hit.")]
    [SerializeField] private float grace = 0.1f;
    [Tooltip("Seconds between two hits.")]
    [SerializeField] private float interval = 0.8f;
    [Tooltip("Room that always stays free beside it, for the player to walk around.")]
    [SerializeField] private float gap = 1.3f;
    [SerializeField] private LayerMask solid = 1281;

    [Header("Look")]
    [SerializeField] private float flameSize = 0.62f;
    [SerializeField] private float puddleSize = 0.75f;
    [SerializeField] private float spreadTime = 0.3f;
    [SerializeField] private float fadeTime = 0.8f;
    [SerializeField] private float glowIntensity = 1.6f;

    private static float nextHitAllowed; // shared by all fires

    private float poured, damage, age, inside, dried = -1f; // age: seconds since it was lit; dried: seconds since he gave up, -1 = not
    private bool burning;
    private float[] seeds;
    private Camera cam;

    public bool IsBurning => burning;
    public float Length => length;

    /// <summary>Finds the floor in front of the peasant and how much room there is, and lies down across his view.</summary>
    public void Place(Vector3 feet, Vector3 forward, float distance)
    {
        forward.y = 0f;
        forward.Normalize();
        Vector3 chest = feet + Vector3.up * 0.4f;
        if (Physics.Raycast(chest, forward, out RaycastHit front, distance + 0.3f, solid, QueryTriggerInteraction.Ignore)) { distance = Mathf.Max(0.4f, front.distance - 0.3f); }
        Vector3 middle = chest + forward * distance, side = Vector3.Cross(Vector3.up, forward);

        // Room to the left and right: a line that would close the way gets shorter and moves to one wall
        float reach = length + gap;
        float right = Physics.Raycast(middle, side, out RaycastHit r, reach, solid, QueryTriggerInteraction.Ignore) ? r.distance : reach;
        float left = Physics.Raycast(middle, -side, out RaycastHit l, reach, solid, QueryTriggerInteraction.Ignore) ? l.distance : reach;
        length = Mathf.Clamp(left + right - gap, 0.7f, length);
        float half = length * 0.5f;
        if (left < half + gap && right < half + gap) { middle += side * (left < right ? half - left : right - half); } // against the nearer wall, the gap on the other side
        else { middle += side * (Mathf.Max(0f, half - left) - Mathf.Max(0f, half - right)); }

        if (Physics.Raycast(middle, Vector3.down, out RaycastHit floor, 3f, solid, QueryTriggerInteraction.Ignore)) { middle = floor.point; } else { middle.y = feet.y; }
        transform.SetPositionAndRotation(middle, Quaternion.LookRotation(forward));

        seeds = new float[flames.Length];
        for (int i = 0; i < seeds.Length; i++) { seeds[i] = Random.value * 10f; }
        for (int i = 0; i < puddles.Length; i++) { puddles[i].transform.localRotation = Quaternion.Euler(90f, Random.value * 360f, 0f); }
        Show();
    }

    /// <summary>0 = nothing on the floor yet, 1 = the whole line.</summary>
    public void Pour(float amount)
    {
        poured = Mathf.Clamp01(amount);
        Show();
    }

    public void Ignite(float damagePerHit)
    {
        damage = damagePerHit;
        burning = true;
        poured = 1f;
    }

    /// <summary>Never lit: the oil dries up.</summary>
    public void Dry()
    {
        if (!burning) { dried = 0f; }
    }

    private void Update()
    {
        if (seeds == null) { return; }
        if (dried >= 0f) { dried += Time.deltaTime; if (dried > fadeTime) { Destroy(gameObject); return; } }
        if (burning)
        {
            age += Time.deltaTime;
            if (age > duration + fadeTime) { Destroy(gameObject); return; }
            Hurt();
        }
        Show();
    }

    private void Hurt()
    {
        PlayerController player = PlayerController.instance;
        bool isInside = age >= armTime && age < duration && player != null && Touches(player);
        inside = isInside ? inside + Time.deltaTime : 0f;
        if (inside < grace || Time.time < nextHitAllowed || damage <= 0f) { return; }
        if (player.isExecuting || player.isHeld) { return; } // nothing else hurts then either
        nextHitAllowed = Time.time + interval;
        player.TakeGrabDamage(damage, true); // damage without a direction: can't be blocked, doesn't throw the camera around
    }

    private bool Touches(PlayerController player)
    {
        CharacterController body = player.GetComponent<CharacterController>();
        if (body == null) { return false; }
        Bounds b = body.bounds;
        Vector3 p = transform.InverseTransformPoint(new Vector3(b.center.x, transform.position.y, b.center.z));
        return Mathf.Abs(p.x) < length * 0.5f + 0.1f && Mathf.Abs(p.z) < halfWidth && b.min.y < transform.position.y + height && b.max.y > transform.position.y;
    }

    private void Show()
    {
        if (cam == null) { cam = Camera.main; }
        float fade = dried >= 0f ? 1f - dried / fadeTime : 1f - Mathf.Clamp01((age - duration) / fadeTime);

        for (int i = 0; i < puddles.Length; i++)
        {
            float t = (i + 0.5f) / puddles.Length;
            float grow = Mathf.Clamp01(poured * (puddles.Length + 1f) - i);
            puddles[i].enabled = grow > 0f;
            puddles[i].transform.localPosition = new Vector3((t - 0.5f) * (length - puddleSize * 0.4f), 0.02f + i * 0.002f, 0f);
            Vector3 drawn = puddles[i].sprite.bounds.size; // an oval, stretched back to a round puddle
            puddles[i].transform.localScale = new Vector3(puddleSize * grow / drawn.x, puddleSize * grow / drawn.y, 1f);
            Color c = Color.Lerp(Color.white, new Color(0.25f, 0.2f, 0.18f), age / duration); // burns black
            c.a = 0.85f * Mathf.Max(0f, fade);
            puddles[i].color = c;
        }

        for (int i = 0; i < flames.Length; i++)
        {
            float t = (i + 0.5f) / flames.Length;
            float grow = burning ? Mathf.Clamp01((age - t * spreadTime) / 0.18f) * fade : 0f;
            flames[i].enabled = grow > 0.02f;
            if (!flames[i].enabled) { continue; }
            float time = age * 10f + seeds[i];
            Transform f = flames[i].transform;
            f.localPosition = new Vector3((t - 0.5f) * length, 0f, (i % 2 - 0.5f) * 0.22f);
            if (cam != null) { Vector3 look = cam.transform.position - f.position; look.y = 0f; if (look.sqrMagnitude > 0.001f) { f.rotation = Quaternion.LookRotation(look); } }
            flames[i].sprite = flameSprites[(int)time % flameSprites.Length];
            float size = flameSize * (0.8f + 0.35f * Mathf.PerlinNoise(seeds[i], age * 1.5f)) / flameSprites[0].bounds.size.y;
            f.localScale = new Vector3(size * Mathf.Sqrt(grow), size * grow * (1f + 0.12f * Mathf.Sin(time * 1.3f)), size);
        }

        if (glow != null)
        {
            glow.enabled = burning;
            glow.intensity = glowIntensity * fade * Mathf.Clamp01(age / spreadTime) * (0.85f + 0.3f * Mathf.PerlinNoise(age * 7f, 0.3f));
        }
    }
}
