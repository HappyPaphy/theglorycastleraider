using UnityEngine;

/// <summary>
/// The Bell Monk's gift to another enemy: faster for a while, with a golden ring at his feet. Added while the game runs, takes everything
/// back when the time is up, when the monk falls or when the enemy dies. Ringing again only makes it last longer, it never adds up.
/// </summary>
public class BellBlessing : MonoBehaviour
{
    private const float MarkerSize = 1.15f;

    private EnemyEntity enemy;
    private EnemyBellMonk giver;
    private float factor, timeLeft;
    private bool lookOnly; // co-op: the host's PC does the rest
    private SpriteRenderer marker;

    public static void Give(EnemyEntity to, EnemyBellMonk from, float speed, float seconds, SpriteRenderer ringPrefab)
    {
        BellBlessing b = to.GetComponent<BellBlessing>();
        if (b == null)
        {
            b = to.gameObject.AddComponent<BellBlessing>();
            b.enemy = to;
            b.factor = speed;
            to.bonusSpeedMultiplier *= speed;
            b.Scale(speed);
            if (ringPrefab != null)
            {
                b.marker = Instantiate(ringPrefab, to.transform);
                b.marker.name = "Bell Ring";
            }
        }
        b.giver = from;
        b.timeLeft = seconds;
        b.ShowMarker();
    }

    /// <summary>Co-op: only the ring under a puppet.</summary>
    public static void GiveLook(EnemyEntity to, float seconds, SpriteRenderer ringPrefab)
    {
        if (!to.TryGetComponent(out BellBlessing b))
        {
            b = to.gameObject.AddComponent<BellBlessing>();
            b.enemy = to;
            b.factor = 1f;
            b.lookOnly = true;
            if (ringPrefab != null)
            {
                b.marker = Instantiate(ringPrefab, to.transform);
                b.marker.name = "Bell Ring";
            }
        }
        b.timeLeft = seconds;
        b.ShowMarker();
    }

    /// <summary>The ring that spreads over the floor when the bell sounds.</summary>
    public static void Pulse(SpriteRenderer ringPrefab, Vector3 at, float radius)
    {
        if (ringPrefab == null) { return; }
        Instantiate(ringPrefab, at + Vector3.up * 0.04f, Quaternion.Euler(90f, 0f, 0f)).gameObject.AddComponent<BellPulse>().radius = radius;
    }

    // Some enemies set these again with every step, always with the bonus in it, so taking it back works either way
    private void Scale(float by)
    {
        UnityEngine.AI.NavMeshAgent agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) { agent.speed *= by; }
        foreach (Animator a in enemy.GetComponentsInChildren<Animator>(true)) { a.speed *= by; }
    }

    private void Update()
    {
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f || enemy.IsDead || !lookOnly && (giver == null || !giver.KeepsBlessing)) { End(); return; }
        ShowMarker();
    }

    private void End()
    {
        enemy.bonusSpeedMultiplier /= factor;
        Scale(1f / factor);
        if (marker != null) { Destroy(marker.gameObject); }
        DestroyImmediate(this); // at once, so a new blessing can't find this one
    }

    private void ShowMarker()
    {
        if (marker == null) { return; }
        Transform m = marker.transform;
        m.SetPositionAndRotation(enemy.transform.position + Vector3.up * 0.04f, Quaternion.Euler(90f, Time.time * 40f, 0f));
        float size = MarkerSize * (1f + 0.05f * Mathf.Sin(Time.time * 6f)) / marker.sprite.bounds.size.x, parent = Mathf.Max(0.01f, enemy.transform.lossyScale.x);
        m.localScale = Vector3.one * (size / parent);
        marker.color = new Color(1f, 1f, 1f, 0.8f * Mathf.Clamp01(timeLeft / 0.6f));
    }

    private class BellPulse : MonoBehaviour
    {
        public float radius;
        private float age;
        private SpriteRenderer sprite;

        private void Update()
        {
            if (sprite == null) { sprite = GetComponent<SpriteRenderer>(); }
            age += Time.deltaTime / 0.7f;
            if (age >= 1f) { Destroy(gameObject); return; }
            transform.localScale = Vector3.one * (2f * radius * (1f - (1f - age) * (1f - age)) / sprite.sprite.bounds.size.x);
            sprite.color = new Color(1f, 1f, 1f, 0.28f * (1f - age));
        }
    }
}
