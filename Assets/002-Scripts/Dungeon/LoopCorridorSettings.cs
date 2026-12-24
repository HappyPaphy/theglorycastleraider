using UnityEngine;

/// <summary>
/// Loops between rooms. After a floor is built, LoopCorridors looks for two dead-end doorways of rooms that are far
/// apart on the map's path but close in space, finds a route between them through empty space (straight runs and
/// right-angle turns), opens both and builds the corridor from the rooms' own floor / wall materials. Floors whose
/// Dungeon Flow has Doorway Connection Chance 0 (the boss floors) get none. Asset: Resources/Dungeon/LoopCorridorSettings.
/// </summary>
[CreateAssetMenu(menuName = "Dungeon/Loop Corridor Settings", fileName = "LoopCorridorSettings")]
public class LoopCorridorSettings : ScriptableObject
{
    public const string ResourcePath = "Dungeon/LoopCorridorSettings";

    [Header("Secret passages on / off")]
    [Tooltip("Off = no secret passages anywhere (Editor and builds).")]
    public bool loopsEnabled = true;
    [Tooltip("Secret passages in a built game (the .exe). Off = only in the Unity Editor, so you can keep working on " +
             "them while builds you send out have none. Needs 'Loops Enabled' on too.")]
    public bool inBuilds = false;

    /// <summary>Secret passages are built in this run (Editor: Loops Enabled; a build: Loops Enabled and In Builds).</summary>
    public bool ActiveHere => loopsEnabled && ((Application.isEditor && !ActAsBuild) || inBuilds);

    /// <summary>Editor tests only: behave as in a build (DungeonProbe asbuild=1).</summary>
    public static bool ActAsBuild;

    [Space]
    [Tooltip("Most corridors added to one floor.")]
    [Min(0)] public int maxLoopsPerFloor = 3;
    [Tooltip("Only join rooms at least this many doorways apart (so the loop is a real shortcut).")]
    [Min(2)] public int minRoomsApart = 3;
    [Tooltip("Longest corridor (metres, walked along it).")]
    [Min(2f)] public float maxCorridorLength = 30f;
    [Tooltip("Both doorways must be about the same width (metres).")]
    public float maxWidthDifference = 0.4f;
    [Tooltip("Both doorways' floors must be this close in height (metres).")]
    public float maxHeightDifference = 0.15f;

    [Header("Route search")]
    [Tooltip("Grid the route is searched on (metres).")]
    [Min(0.25f)] public float gridStep = 0.5f;
    [Tooltip("Each turn counts as this many extra metres (fewer, longer straight runs).")]
    [Min(0f)] public float turnPenalty = 3f;
    [Tooltip("How far the route may swing wide of the two doorways (metres).")]
    [Min(0f)] public float searchMargin = 6f;
    [Tooltip("Search effort per pair of doorways.")]
    [Min(100)] public int maxSearchSteps = 20000;
    [Tooltip("Time allowed per floor for finding corridors (ms, while the floor loads).")]
    [Min(10)] public int planningBudgetMs = 200;

    [Header("Corridor shape")]
    public float wallThickness = 0.3f;
    [Tooltip("Used when a doorway's width / height can't be measured.")]
    public float defaultWidth = 4f;
    public float defaultHeight = 4f;
    [Tooltip("Wall height where the room has no ceiling (courtyards).")]
    public float openAirWallHeight = 4f;
    [Tooltip("Metres per texture repeat (your rooms use 1).")]
    public float metresPerTextureRepeat = 1f;
    [Tooltip("Used if a room's floor / wall material can't be found.")]
    public Material fallbackMaterial;
    [Tooltip("Physics layer of the corridor (the NavMesh is baked from it, like the rooms).")]
    public string layerName = "Obstacle";

    [Header("Lights")]
    public GameObject torchPrefab;
    [Tooltip("Roughly one torch every this many metres, staggered across both walls (at least one per corridor).")]
    public float torchSpacing = 4f;
    public float torchHeight = 2f;
    [Tooltip("Off keeps the corridor torches out of the shadow budget.")]
    public bool torchShadows = false;

    [Header("Hidden entrances")]
    [Tooltip("Both ends are sealed by a cracked wall section the player breaks open (like a wooden door). Off = open doorways.")]
    public bool hiddenEntrances = true;
    [Tooltip("Damage to break a cracked wall (weapons do about 8-25 a hit).")]
    [Min(1f)] public float crackedWallHealth = 40f;
    [Tooltip("How the wall breaks (pieces, push...): copied from this breakable (your WoodenDoor).")]
    public Fracture breakSettingsFrom;
    [Tooltip("The cracks drawn on both faces of the wall (alpha cut-out; the glow is its emission).")]
    public Material crackMaterial;
    [Tooltip("Colour of the sealed section compared with the wall around it (1 = the same; lower = darker, easier to spot).")]
    [Range(0.4f, 1f)] public float crackedWallShade = 0.75f;
    [Tooltip("Broken bits of stone on the floor in front of the room side (0 = none).")]
    [Range(0, 16)] public int rubblePieces = 7;
    [Tooltip("Played when a cracked wall breaks (empty = the door break sound).")]
    public AudioClip breakSound;

    [Header("Escape tunnel")]
    [Tooltip("Enemies chasing you lose your trail once you've been in the tunnel this long (if they're outside it and can't see you).")]
    public bool escapeTunnels = true;
    [Min(0f)] public float loseTrailDelay = 2.5f;
    [Tooltip("Big enemies (any NavMesh agent type but Humanoid, e.g. the Brute) can't fit through the tunnels.")]
    public bool keepLargeEnemiesOut = true;

    [Header("Inside the tunnel")]
    [Tooltip("Chance of a small stash in an alcove halfway along.")]
    [Range(0f, 1f)] public float stashChance = 0.45f;
    [Tooltip("Chance of an enemy waiting inside instead (rolled after the stash).")]
    [Range(0f, 1f)] public float ambushChance = 0.2f;
    [Tooltip("The stash box (opens when the player gets close). Empty = a small box built from the secret cache material.")]
    public GameObject stashPrefab;
    [Tooltip("Stash: emeralds (min, max).")]
    public Vector2Int stashEmeralds = new Vector2Int(1, 3);
    [Tooltip("Stash: gold coins (min, max).")]
    public Vector2Int stashCoins = new Vector2Int(10, 25);
    [Tooltip("Chance the stash also has a breakable item box beside it (one of these, picked at random).")]
    [Range(0f, 1f)] public float stashItemChance = 0.35f;
    public GameObject[] stashItemBoxes;
    [Tooltip("Chance the stash also has a key.")]
    [Range(0f, 1f)] public float stashKeyChance = 0.15f;
    public ShopItemDefinition stashKey;
    [Tooltip("Who waits inside (one of these, picked at random).")]
    public GameObject[] ambushEnemies;

    [Tooltip("Write what was joined to the Console.")]
    public bool logLoops = true;

    private static LoopCorridorSettings cached;
    public static LoopCorridorSettings Current
    {
        get
        {
            if (cached == null) { cached = Resources.Load<LoopCorridorSettings>(ResourcePath); }
            return cached;
        }
    }
}
