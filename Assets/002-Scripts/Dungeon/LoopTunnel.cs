using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The gameplay side of a loop corridor (built by LoopCorridors, settings in LoopCorridorSettings):
/// - Escape tunnel: once the player has been inside for a moment, enemies chasing them that are outside the tunnel
///   and can't see them lose the trail (they stop and stand until they spot the player again). Big enemies can't
///   get in at all (the tunnel isn't on their NavMesh).
/// - Ambush: an enemy may be waiting inside (spawned once the floor's NavMesh is ready).
/// - Minimap: MinimapUI draws the tunnel (its volumes and both ends) only while PlayerInside.
/// </summary>
public class LoopTunnel : MonoBehaviour
{
    /// <summary>Every tunnel on the current floor.</summary>
    public static readonly List<LoopTunnel> All = new List<LoopTunnel>();

    [Tooltip("The inside (floor to ceiling), world space.")]
    public Bounds[] volumes;
    [Tooltip("Where it meets the two rooms (the cracked walls), world space.")]
    public Vector3 doorA, doorB;
    public bool escape = true;
    public float loseTrailDelay = 2.5f;

    /// <summary>The player's body is inside the tunnel this frame.</summary>
    public bool PlayerInside { get; private set; }

    [Header("Ambush")]
    public GameObject ambushPrefab;
    public Vector3 ambushSpot;
    public Vector3 ambushFacing = Vector3.forward;

    private const float CheckInterval = 0.3f;
    private float insideTime, nextCheck;
    private bool told, subscribed;
    private GameObject ambusher;

    /// <summary>True if the point is inside the tunnel.</summary>
    public bool Contains(Vector3 point)
    {
        if (volumes == null) { return false; }
        foreach (Bounds b in volumes) { if (b.Contains(point)) { return true; } }
        return false;
    }

    private void OnEnable() { if (!All.Contains(this)) { All.Add(this); } }

    private void OnDisable()
    {
        All.Remove(this);
        PlayerInside = false;
    }

    private void Start()
    {
        if (ambushPrefab == null) { return; }
        if (RoguelikeManager.IsDungeonReady) { SpawnAmbush(); }
        else { RoguelikeManager.OnDungeonReady += SpawnAmbush; subscribed = true; }
    }

    private void OnDestroy()
    {
        if (subscribed) { RoguelikeManager.OnDungeonReady -= SpawnAmbush; }
    }

    private void SpawnAmbush()
    {
        if (subscribed) { RoguelikeManager.OnDungeonReady -= SpawnAmbush; subscribed = false; }
        if (ambusher != null || ambushPrefab == null || this == null || Coop.IsClient) { return; } // co-op: the host's PC has the enemies
        Quaternion rot = ambushFacing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ambushFacing, Vector3.up) : Quaternion.identity;
        ambusher = Instantiate(ambushPrefab, ambushSpot, rot);
        if (RoguelikeManager.instance != null) { RoguelikeManager.instance.obj_Enemies.Add(ambusher); } // cleared with the floor
    }

    private void Update()
    {
        PlayerController player = PlayerController.instance;
        if (player == null) { PlayerInside = false; return; }
        Vector3 body = player.transform.position + Vector3.up * 0.9f;
        PlayerInside = Contains(body);
        if (!PlayerInside)
        {
            insideTime = 0f;
            told = false;
            return;
        }
        if (!escape) { return; }
        insideTime += Time.deltaTime;
        if (insideTime < loseTrailDelay || Time.time < nextCheck) { return; }
        nextCheck = Time.time + CheckInterval;

        int lost = 0;
        foreach (EnemyEntity e in FindObjectsByType<EnemyEntity>(FindObjectsSortMode.None))
        {
            if (e == null || !e.IsPlayerDetected || Coop.Online && !Players.IsLocal(e.Target)) { continue; }
            if (Contains(e.transform.position + Vector3.up * 0.5f)) { continue; } // followed the player in
            if (e.CanSee(body)) { continue; }
            if (e.LoseTrail()) { lost++; }
        }
        if (lost > 0 && !told)
        {
            told = true;
            ItemPickupPopup.Show("Lost them", lost == 1 ? "It lost your trail" : "They lost your trail", null, "loop:lost");
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (volumes == null) { return; }
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
        foreach (Bounds b in volumes) { Gizmos.DrawWireCube(b.center, b.size); }
        if (ambushPrefab != null) { Gizmos.color = Color.red; Gizmos.DrawWireSphere(ambushSpot + Vector3.up * 0.4f, 0.4f); }
    }
}
