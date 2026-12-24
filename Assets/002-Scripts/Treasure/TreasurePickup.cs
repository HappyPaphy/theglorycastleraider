using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A treasure on the floor: one named item (Ruby, Golden Goblet...) of a tier (Regular, Gold or Rainbow). Pops out of
/// a broken box or a dying enemy, bounces to the floor, then flies to the player when they come close and goes into
/// the TreasureBag (no button press needed). Sell it at a shop. Its sprite and name come from the item, its colour and
/// shimmer from the tier, so one prefab serves every treasure: Resources/Pickups/TreasurePickup.
/// Drop treasure with <see cref="RollAndDrop"/> (a drop table) or <see cref="Drop"/> (one of a tier / one item).
/// </summary>
public class TreasurePickup : MonoBehaviour
{
    private const string PrefabPath = "Pickups/TreasurePickup";

    [Header("Visual")]
    [Tooltip("The treasure sprite. Billboarded towards the camera and bobbing.")]
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private float bobHeight = 0.06f;
    [SerializeField] private float bobSpeed = 3f;
    [Tooltip("Rainbow (shimmer) tier: how fast its colour cycles and how much it pulses.")]
    [SerializeField] private float shimmerSpeed = 0.6f;
    [SerializeField] [Range(0f, 1f)] private float shimmerSaturation = 0.45f;
    [SerializeField] private float shimmerPulse = 0.08f;

    [Header("Burst (when dropped)")]
    [SerializeField] private float burstSpeed = 1.8f;
    [SerializeField] private float burstUpSpeed = 3.6f;
    [SerializeField] private float gravity = 14f;
    [SerializeField] private float bounce = 0.35f;
    [SerializeField] private float restHeight = 0.25f;
    [SerializeField] private LayerMask groundLayers = (1 << 0) | (1 << 8);
    [Tooltip("Dropped inside a wall or over a gap and fell this far below where it spawned: put back on the nearest floor.")]
    [SerializeField] private float fallRescueDepth = 6f;

    [Header("Collect")]
    [Tooltip("Can't be collected for this long after dropping (so the burst is visible).")]
    [SerializeField] private float collectDelay = 0.6f;
    [Tooltip("Player within this distance pulls the treasure in.")]
    [SerializeField] private float magnetRadius = 3f;
    [SerializeField] private float magnetAcceleration = 26f;
    [SerializeField] private float collectDistance = 0.6f;
    [SerializeField] private AudioClip collectSound;
    [SerializeField] [Range(0f, 1f)] private float collectVolume = 0.7f;
    [SerializeField] private float textHeight = 0.15f;
    [SerializeField] private float textRise = 0.4f;

    [Header("Lifetime")]
    [Tooltip("Uncollected treasure disappears after this many seconds (0 = never).")]
    [SerializeField] private float lifetime = 0f;

    private int id; // co-op: the same piece on every PC
    private TreasureTier tier;
    private TreasureItem item;
    private Vector3 velocity;
    private bool grounded;
    private bool collected;
    private float age;
    private float magnetSpeed;
    private float bobPhase;
    private Vector3 visualScale = Vector3.one;
    private Vector3 spawnPosition;
    private bool rescued;

    private static TreasurePickup prefab;
    private static bool prefabMissingLogged;

    public TreasureTier Tier => tier;
    /// <summary>The named treasure (null = a plain treasure of the tier, when the tier has no items).</summary>
    public TreasureItem Item => item;

    // =========================================================
    // SPAWNING
    // =========================================================

    /// <summary>
    /// Rolls a drop table and drops whatever it gives. Returns how many treasures dropped.
    /// <paramref name="chanceMultiplier"/> scales the table's chances (1 = as set).
    /// </summary>
    public static int RollAndDrop(TreasureSettings.DropTable table, Vector3 position, float chanceMultiplier = 1f)
    {
        if (table == null || TreasureSettings.Load() == null || CoopWorld.LeavesDropsToOther) { return 0; }

        int dropped = 0;
        for (int i = 0; i < table.rolls; i++)
        {
            if (TreasureSettings.Roll(table, chanceMultiplier, out TreasureTier t))
            {
                Drop(position, t, dropped);
                dropped++;
            }
        }
        return dropped;
    }

    /// <summary>Treasure from a dying enemy: bosses, then elites / Brutes, then normal enemies.</summary>
    public static int DropFromEnemy(Vector3 position, bool boss, bool tough)
    {
        TreasureSettings s = TreasureSettings.Load();
        if (s == null) { return 0; }
        return RollAndDrop(boss ? s.bosses : tough ? s.elites : s.enemies, position);
    }

    /// <summary>Drops one treasure of a tier: a random item of it. <paramref name="index"/> spreads several out.</summary>
    public static TreasurePickup Drop(Vector3 position, TreasureTier tier, int index = 0)
    {
        TreasureSettings s = TreasureSettings.Load();
        return Drop(position, tier, s != null ? s.PickItem(tier) : null, index);
    }

    /// <summary>Drops one named treasure. <paramref name="index"/> spreads several out.</summary>
    public static TreasurePickup Drop(Vector3 position, TreasureItem treasure, int index = 0)
    {
        return treasure != null ? Drop(position, treasure.tier, treasure, index) : null;
    }

    private static TreasurePickup Drop(Vector3 position, TreasureTier tier, TreasureItem treasure, int index, int id = 0)
    {
        TreasurePickup source = Prefab;
        if (source == null)
        {
            TreasureBag.Put(tier, treasure); // no prefab: straight into the bag
            return null;
        }

        TreasurePickup pickup = Instantiate(source, position, Quaternion.identity);
        pickup.Init(tier, treasure, index);
        pickup.id = id != 0 ? id : CoopWorld.TreasureDropped(position, tier, treasure, index);
        CoopWorld.Lies(pickup.id, pickup);
        return pickup;
    }

    private static TreasurePickup Prefab
    {
        get
        {
            if (prefab != null) { return prefab; }
            TreasureSettings s = TreasureSettings.Load();
            prefab = s != null && s.pickupPrefab != null ? s.pickupPrefab : Resources.Load<TreasurePickup>(PrefabPath);
            if (prefab == null && !prefabMissingLogged)
            {
                prefabMissingLogged = true;
                Debug.LogWarning("[Treasure] Missing prefab at Resources/" + PrefabPath + ". Treasure goes straight to the bag.");
            }
            return prefab;
        }
    }

    private void Init(TreasureTier treasureTier, TreasureItem treasure, int index)
    {
        tier = treasureTier;
        item = treasure;
        TreasureSettings.Tier info = TreasureSettings.Load()?.Get(tier);
        if (visual != null)
        {
            Sprite icon = item != null && item.icon != null ? item.icon : info?.icon;
            if (icon != null) { visual.sprite = icon; }
            visualScale = visual.transform.localScale;
        }
        name = "Treasure (" + (item != null ? item.DisplayName : tier.ToString()) + ")";
        spawnPosition = transform.position;

        // A little upward pop, spread around so several don't stack
        float angle = index * 137.5f + Random.Range(0f, 360f);
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        velocity = dir * burstSpeed * Random.Range(0.5f, 1f) + Vector3.up * burstUpSpeed * Random.Range(0.9f, 1.1f);
        bobPhase = Random.Range(0f, Mathf.PI * 2f);

        transform.localScale = Vector3.one * 0.2f;
        transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetLink(gameObject);
    }

    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        if (collected) { return; }

        float dt = Time.deltaTime;
        age += dt;

        if (lifetime > 0f && age > lifetime)
        {
            collected = true;
            transform.DOScale(0f, 0.25f).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
            return;
        }

        PlayerController player = PlayerController.instance;
        bool canCollect = age >= collectDelay && player != null && player.CharacterHealthComponent.CurrentHP > 0f;
        Vector3 target = player != null ? player.transform.position + Vector3.up * 0.9f : transform.position;
        float distance = Vector3.Distance(transform.position, target);

        if (canCollect && distance <= collectDistance)
        {
            Collect();
            return;
        }

        if (canCollect && distance <= magnetRadius)
        {
            magnetSpeed += magnetAcceleration * dt;
            transform.position = Vector3.MoveTowards(transform.position, target, magnetSpeed * dt);
            grounded = false;
        }
        else
        {
            magnetSpeed = 0f;
            Fall(dt);
        }

        AnimateVisual();
    }

    // Simple ballistic fall with a bounce, resting a little above the floor
    private void Fall(float dt)
    {
        if (grounded) { return; }

        velocity.y -= gravity * dt;
        Vector3 next = transform.position + velocity * dt;

        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z) * dt;
        if (flat.sqrMagnitude > 0f && Physics.Raycast(transform.position, flat.normalized, flat.magnitude + 0.1f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            velocity.x = velocity.z = 0f;
            next = new Vector3(transform.position.x, next.y, transform.position.z);
        }

        if (velocity.y < 0f &&
            Physics.Raycast(next + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 0.5f + restHeight, groundLayers, QueryTriggerInteraction.Ignore))
        {
            next.y = hit.point.y + restHeight;
            if (-velocity.y > 1.5f)
            {
                velocity.y = -velocity.y * bounce;
                velocity.x *= 0.5f;
                velocity.z *= 0.5f;
            }
            else
            {
                velocity = Vector3.zero;
                grounded = true;
            }
        }

        transform.position = next;

        if (next.y < spawnPosition.y - fallRescueDepth) { Rescue(); }
    }

    // Fell out of the level (spawned inside a wall, or over a gap): back onto the nearest walkable floor
    private void Rescue()
    {
        velocity = Vector3.zero;
        if (!rescued && NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            transform.position = hit.position + Vector3.up * (restHeight + 0.4f); // falls the last bit and lands
        }
        else if (PlayerController.instance != null)
        {
            transform.position = PlayerController.instance.transform.position + Vector3.up; // last resort: to the player
        }
        rescued = true;
    }

    private void AnimateVisual()
    {
        if (visual == null) { return; }
        Transform v = visual.transform;

        // Face the camera (upright)
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 toCam = cam.transform.position - v.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.0001f) { v.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up); }
        }

        v.localPosition = grounded ? Vector3.up * (Mathf.Sin(age * bobSpeed + bobPhase) * bobHeight) : Vector3.zero;

        TreasureSettings.Tier info = TreasureSettings.Load()?.Get(tier);
        if (info != null && info.shimmer)
        {
            float hue = Mathf.Repeat(age * shimmerSpeed, 1f);
            visual.color = Color.HSVToRGB(hue, shimmerSaturation, 1f);
            v.localScale = visualScale * (1f + Mathf.Sin(age * 6f) * shimmerPulse);
        }
    }

    // =========================================================
    // COLLECT
    // =========================================================

    // ---------- Co-op: what is picked up counts for everybody ----------

    public static void DropFromOther(Vector3 position, TreasureTier tier, TreasureItem treasure, int index, int id) => Drop(position, tier, treasure, index, id);

    /// <summary>Another player picked it up: this one gets the same.</summary>
    public static void Receive(TreasureTier tier, TreasureItem item, string finder)
    {
        TreasureBag.Put(tier, item);
        TreasureSettings.Tier info = TreasureSettings.Load()?.Get(tier);
        string label = item != null ? item.DisplayName : info != null ? info.displayName : tier.ToString();
        ItemPickupPopup.Show(label, "Found by " + finder, item != null && item.icon != null ? item.icon : info?.icon, "treasure:" + (item != null ? item.name : tier.ToString()));
    }

    public void TakenByOther()
    {
        if (collected) { return; }
        collected = true;
        transform.DOKill();
        transform.DOScale(0f, 0.12f).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
    }

    private void Collect()
    {
        collected = true;
        if (!CoopWorld.Take(id, tier, item)) { Destroy(gameObject); return; }
        TreasureBag.Put(tier, item);

        TreasureSettings s = TreasureSettings.Load();
        TreasureSettings.Tier info = s != null ? s.Get(tier) : null;
        string tierName = info != null ? info.displayName : tier.ToString();
        string label = item != null ? item.DisplayName : tierName;
        Color color = info != null ? info.color : Color.white;
        int value = s != null ? s.SellValue(tier, item) : 0;
        int carried = item != null ? TreasureBag.Count(item) : TreasureBag.Count(tier);
        Sprite icon = item != null && item.icon != null ? item.icon : info?.icon;

        if (collectSound != null) { AudioSource.PlayClipAtPoint(collectSound, transform.position, collectVolume); }
        SpawnFloatingText("+1 " + label, transform.position + Vector3.up * textHeight, textRise, color);
        // Gems and socketed treasure hint at setting gems (loadout screen, Treasure tab)
        string subtitle = item == null ? $"Treasure  x{carried}  -  sell for {value} each"
            : item.gem ? $"Gem  x{carried}  -  set it in a treasure: loadout, Treasure tab"
            : item.SocketCount > 0 ? $"{tierName}  -  {item.SocketCount} gem socket{(item.SocketCount > 1 ? "s" : "")}  -  sell for {value}"
            : $"{tierName}  x{carried}  -  sell for {value} each";
        ItemPickupPopup.Show(label, subtitle, icon, "treasure:" + (item != null ? item.name : tier.ToString()));

        transform.DOKill();
        transform.DOScale(0f, 0.12f).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
    }

    private static void SpawnFloatingText(string text, Vector3 position, float rise, Color color)
    {
        GameObject go = new GameObject("Treasure Text");
        go.transform.position = position;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        GameFontSettings.Apply(tmp);
        tmp.text = text;
        tmp.fontSize = 2.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(3f, 0.4f);
        SharpWorldText.Attach(tmp).hideBehindWalls = false;

        Camera cam = Camera.main;
        if (cam != null) { go.transform.rotation = Quaternion.LookRotation(position - cam.transform.position); }

        go.transform.DOMoveY(position.y + rise, 0.8f).SetEase(Ease.OutCubic).SetLink(go);
        tmp.DOFade(0f, 0.4f).SetDelay(0.5f).SetLink(go).OnComplete(() => Destroy(go));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.9f, 0.6f, 1f);
        Gizmos.DrawWireSphere(transform.position, magnetRadius);
    }
}
