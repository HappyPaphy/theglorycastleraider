using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Boss room: walking in starts the fight and drops the iron bar gates in the room's doorways (ChallengeGate,
/// placed by DunGen as the doorways' connectors - same as Challenge Rooms). The bars rise again once the boss dies.
/// The old breakable doors (Fracture) are no longer used; they're kept switched off.
/// </summary>
public class BossRoomTrigger : MonoBehaviour
{
    [SerializeField] private EnemyEntity enemyBoss;
    [SerializeField] private List<GameObject> doorWays;
    [Tooltip("Old breakable doors. No longer used: kept switched off (the bar gates lock the room now).")]
    [SerializeField] private List<Fracture> doors;

    private readonly List<ChallengeGate> gates = new List<ChallengeGate>();
    private bool isBossDiedOnce = false;
    private bool isRoomTriggered = false;

    private void Start()
    {
        // Old doors stay off
        if (doors != null)
        {
            foreach (Fracture d in doors) { if (d != null) { d.gameObject.SetActive(false); } }
        }
    }

    // The gates are DunGen connectors in this room's doorways, so find them once the dungeon is built
    private void FindGates()
    {
        gates.Clear();
        DunGen.Tile tile = GetComponentInParent<DunGen.Tile>();
        Transform root = tile != null ? tile.transform : transform.root;
        gates.AddRange(root.GetComponentsInChildren<ChallengeGate>(true));

        // Connectors may be parented to the neighbouring room: also take gates sitting in this room's doorways
        if (tile != null && tile.UsedDoorways != null)
        {
            foreach (DunGen.Doorway d in tile.UsedDoorways)
            {
                if (d == null || !d.HasDoorPrefabInstance) { continue; }
                ChallengeGate g = d.UsedDoorPrefabInstance.GetComponentInChildren<ChallengeGate>(true);
                if (g != null && !gates.Contains(g)) { gates.Add(g); }
                if (d.ConnectedDoorway != null && d.ConnectedDoorway.HasDoorPrefabInstance)
                {
                    g = d.ConnectedDoorway.UsedDoorPrefabInstance.GetComponentInChildren<ChallengeGate>(true);
                    if (g != null && !gates.Contains(g)) { gates.Add(g); }
                }
            }
        }
    }

    private void Update()
    {
        if (!isRoomTriggered || isBossDiedOnce || enemyBoss == null && !Coop.IsClient) { return; }

        if (enemyBoss == null || enemyBoss.CharacterHealthComponent.CurrentHP <= 0f)
        {
            isBossDiedOnce = true;
            foreach (ChallengeGate g in gates) { if (g != null) { g.Open(); } }
            BiomeAudioPlayer.BossFightEnded();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || isRoomTriggered || enemyBoss == null) { return; }
        if (enemyBoss.CharacterHealthComponent.CurrentHP <= 0f) { return; }

        StartFight();
        CoopWorld.BossFightStarted(this);
    }

    // ---------- Co-op ----------

    /// <summary>Another player walked in first.</summary>
    public void StartedByOther()
    {
        if (!isRoomTriggered && enemyBoss != null && enemyBoss.CharacterHealthComponent.CurrentHP > 0f) { StartFight(); }
    }

    /// <summary>On the other PCs the boss is a puppet of the host's.</summary>
    public void ReplaceBoss(EnemyEntity boss) { enemyBoss = boss; }

    public static bool IsBossOf(EnemyEntity enemy, out BossRoomTrigger room)
    {
        foreach (BossRoomTrigger t in FindObjectsByType<BossRoomTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (t.enemyBoss == enemy) { room = t; return true; } }
        room = null;
        return false;
    }

    private void StartFight()
    {
        isRoomTriggered = true;
        FindGates();
        foreach (ChallengeGate g in gates) { CoopWorld.Shut(g, this); }
        enemyBoss.PlayerDetected();
        BiomeAudioPlayer.BossFightStarted(); // the boss music starts with the fight, not when the floor loads
    }
}
