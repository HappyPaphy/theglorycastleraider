using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class EnemySpawnData
{
    public GameObject enemyPrefab;
    [Range(0f, 100f)] public float spawnChance;
    public int levelIndexRequirement = 0;
}

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] List<EnemySpawnData> enemySpawnData;
    [SerializeField] private bool isGuaranteedSpawn = false;

    private List<EnemySpawnData> validEnemies = new List<EnemySpawnData>();
    private bool isSpawned = false;

    /// <summary>This room's own enemy list (used when the floor has no FloorEnemyTable).</summary>
    public List<EnemySpawnData> SpawnData => enemySpawnData;

    void Start()
    {
        if (Coop.IsClient) { return; } // co-op: they come from the host's PC
        SpawnEnemy();
    }

    void SpawnEnemy()
    {
        if (RoguelikeManager.instance == null || enemySpawnData == null || enemySpawnData.Count == 0) return;

        int currentDungeonIndex = RoguelikeManager.instance.dungeonIndex;

        // A biome can override the room's list (e.g. the Castle's own enemies)
        List<EnemySpawnData> source = FloorEnemyTable.ForFloor(currentDungeonIndex) ?? enemySpawnData;

        // 1. Filter valid enemies based on the level index requirement
        
        foreach (EnemySpawnData data in source)
        {
            if (data.enemyPrefab != null && currentDungeonIndex >= data.levelIndexRequirement)
            {
                validEnemies.Add(data);
            }
        }

        if (validEnemies.Count == 0) return;

        // 2. Roll for spawn chances
        RandomEnemy();

        // Co-op: more players, more enemies
        for (int extra = isSpawned ? Coop.EnemyCount(1) - 1 : 0; extra > 0; extra--)
        {
            Vector2 aside = Random.insideUnitCircle.normalized * 1.4f;
            offset = UnityEngine.AI.NavMesh.SamplePosition(transform.position + new Vector3(aside.x, 0f, aside.y), out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position - transform.position : Vector3.zero;
            isSpawned = false;
            RandomEnemy();
        }
    }

    private Vector3 offset;

    private void RandomEnemy()
    {
        foreach (EnemySpawnData data in validEnemies)
        {
            float roll = Random.Range(0f, 100f);
            if (roll <= data.spawnChance)
            {
                GameObject enemy = Instantiate(data.enemyPrefab, transform.position + offset, transform.rotation);

                // Floor 1 = index 0. Elites get more common deeper in the run.
                int floorIndex = RoguelikeManager.instance != null ? Mathf.Max(0, RoguelikeManager.instance.dungeonIndex) : 0;
                EliteEnemy.TryMakeElite(enemy, floorIndex);

                if (RoguelikeManager.instance != null)
                {
                    RoguelikeManager.instance.obj_Enemies.Add(enemy);
                }

                isSpawned = true;
                break; // Spawn only one enemy per spawner node
            }
        }

        // 3. Fallback: If nothing spawned and guaranteed spawn is checked, pick a random valid enemy
        if (!isSpawned && isGuaranteedSpawn)
        {
            RandomEnemy();
        }
    }
}
