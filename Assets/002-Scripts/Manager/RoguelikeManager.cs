using DG.Tweening;
using DunGen;
using DunGen.Graph;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEngine;

public class RoguelikeManager : MonoBehaviour
{
    public static event Action OnDungeonReady;
    public static bool IsDungeonReady { get; private set; }
    /// <summary>The "Floor X-Y" title is on screen (or about to be). Other floor-start banners wait until it's gone.</summary>
    public static bool IsFloorTitleShowing { get; private set; }

    public string[] str_DungeonIndex;
    public int dungeonIndex = 0;

    public List<GameObject> obj_Enemies; 

    [SerializeField] private DungeonFlow[] dungeonFlows;
    [SerializeField] private RuntimeDungeon runtimeDungeon;
    /// <summary>The DunGen runtime dungeon (its Generator has the current floor's flow and layout).</summary>
    public RuntimeDungeon DungeonRuntime => runtimeDungeon;
    [SerializeField] private NavMeshSurface navMeshSurface;

    [SerializeField] private TextMeshProUGUI text_FloorIndex;

    [SerializeField] private Transform playerResetTransform;
    /// <summary>Where the player is put at the start of each floor.</summary>
    public Transform PlayerStart => playerResetTransform;

    public List<Tile> allDungeonTiles = new List<Tile>();
    public Tile currentActiveTile;

    [SerializeField] private CanvasGroup canvasGroup_TextFloorIndex;
    [SerializeField] private CanvasGroup canvasGroup_ProceedNextFloor;
    [SerializeField] private CanvasGroup canvasGroup_BlackFadeUI;

    [Header("Modifiers")]
    [Tooltip("Off = no enemy becomes an elite (room spawns, challenge waves, curses included). " +
             "Applies to enemies spawned from now on; can be switched during play.")]
    public bool eliteEnemiesEnabled = true;

    /// <summary>True unless a RoguelikeManager has elites switched off.</summary>
    public static bool EliteEnemiesEnabled => instance == null || instance.eliteEnemiesEnabled;

    /// <summary>Turn elite enemies on/off from code (menus, run modifiers...).</summary>
    public void SetEliteEnemies(bool enabled) => eliteEnemiesEnabled = enabled;

    [Header("First floor")]
    [Tooltip("Build Floor 1-1 from here (with its route exit rooms, like every other floor). The DunGen demo " +
             "'Generator' component in the scene is switched off so it doesn't build one first.")]
    [SerializeField] private bool buildFirstFloor = true;

    [HideInInspector] public bool isPlayerInTheLastRoom = false;
    private bool isProceedNextFloorOnce = false;
    private bool isSkippingFloor = false;
    private Coroutine floorTitleRoutine;

    public static RoguelikeManager instance;

    private void Awake()
    {
        instance = this;
        IsDungeonReady = false;
        IsFloorTitleShowing = false;

        // The DunGen demo Generator builds a floor in its Start without route exit rooms: this builds it instead
        if (buildFirstFloor)
        {
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (mb != null && mb.GetType().FullName == "DunGen.Demo.Generator") { mb.enabled = false; }
            }
        }
    }

    private void OnEnable()
    {
        if (runtimeDungeon != null)
        {
            runtimeDungeon.Generator.OnGenerationStatusChanged += HandleGenerationStatusChanged;
        }
    }

    private void OnDisable()
    {
        IsFloorTitleShowing = false; // its coroutine stops with this object
        if (runtimeDungeon != null)
        {
            runtimeDungeon.Generator.OnGenerationStatusChanged -= HandleGenerationStatusChanged;
        }
    }

    private void Start()
    {
        isPlayerInTheLastRoom = false; 

        FloorRoutes.ResetRun(); // a new run: no route effects
        MetaRun.BeginRun(); // meta progression: a new run starts (Emeralds, records)

        SetUpUI();

        if (buildFirstFloor && Coop.Online) { CoopRun.WantFloor(dungeonIndex); return; } // co-op: everybody builds the same floor (CoopBuildFloor)
        if (buildFirstFloor && runtimeDungeon != null)
        {
            runtimeDungeon.Generate(FloorRoutes.MakeRequest(runtimeDungeon.Generator.Settings)); // + its route exit rooms
        }
    }

    private void Update()
    {
        obj_Enemies.RemoveAll(item => item == null);

        // Exits: an exit door you're at and facing (the normal one in the last room, or a route exit door in its own
        // room at the end of a side branch, see FloorRoutes). A last room without an exit door is the exit itself.
        RouteExit exitDoor = FloorRoutes.ExitUnderPlayer;
        bool doorlessExitRoom = isPlayerInTheLastRoom && !FloorRoutes.LastRoomHasDoor;
        FloorRoutes.Tick(doorlessExitRoom, IsDungeonReady && !isProceedNextFloorOnce);

        // Loadout / inventory screen open (the game is paused): no "proceed" prompt over it, and no going down
        if (EquipmentLoadOut.instance != null && EquipmentLoadOut.instance.isPanelActive)
        {
            canvasGroup_ProceedNextFloor.DOKill();
            canvasGroup_ProceedNextFloor.alpha = 0f; // set, not faded: fades run on game time, which is stopped
            InputSchemeManager.instance.IsMinimapPressed = false; // a press made in the menu doesn't count after it closes
            return;
        }

        if (exitDoor != null || doorlessExitRoom)
        {
            if (canvasGroup_ProceedNextFloor.alpha == 0f)
            {
                canvasGroup_ProceedNextFloor.DOFade(1f, 0.3f).SetUpdate(false);
            }
            else if(canvasGroup_ProceedNextFloor.alpha == 1f)
            {
                canvasGroup_ProceedNextFloor.DOFade(0f, 0.3f).SetUpdate(false);
            }

            if (InputSchemeManager.instance.IsMinimapPressed && !isProceedNextFloorOnce)
            {
                InputSchemeManager.instance.IsMinimapPressed = false;
                if (Coop.Online) { CoopRun.AskExit(exitDoor); return; } // co-op: the party goes down together (CoopLeaveFloor)
                isProceedNextFloorOnce = true;

                // The way taken decides the next floor (a route exit's route, or none for the normal exit)
                if (exitDoor != null) { exitDoor.PlayOpen(); }
                FloorRoutes.Choose(exitDoor != null ? exitDoor.Route : null);
                StartCoroutine(ProceedToNextFloor(exitDoor != null ? exitDoor.openDuration * 0.8f : 0f)); // let the door swing open first
            }
        }
        else
        {
            canvasGroup_ProceedNextFloor.DOKill();
            canvasGroup_ProceedNextFloor.DOFade(0f, 0.3f).SetUpdate(false);
        }
        
    }

    public int FloorCount => dungeonFlows != null ? dungeonFlows.Length : 0;

    /// <summary>The Dungeon Flow of a floor (0 = Floor 1-1), null past the last floor.</summary>
    public DungeonFlow FlowAt(int index) => dungeonFlows != null && index >= 0 && index < dungeonFlows.Length ? dungeonFlows[index] : null;

    /// <summary>
    /// Dev shortcut (DevFloorSkipper): jump straight to a floor (0 = Floor 1-1) through the normal
    /// next-floor transition, so everything a new floor does still happens.
    /// </summary>
    public bool SkipToFloor(int floorIndex)
    {
        if (isProceedNextFloorOnce || !IsDungeonReady || FloorCount == 0) { return false; }

        floorIndex = Mathf.Clamp(floorIndex, 0, FloorCount - 1);
        if (Coop.Online) { return CoopRun.SkipTo(floorIndex); }
        isProceedNextFloorOnce = true;
        isSkippingFloor = true; // cheat skip (floor records only)
        FloorRoutes.Choose(null);
        dungeonIndex = floorIndex - 1; // ProceedToNextFloor steps it up by one
        StartCoroutine(ProceedToNextFloor());
        return true;
    }

    // ---------- Co-op (CoopRun decides when) ----------

    /// <summary>Builds a floor from this number: the same number gives the same floor on every PC.</summary>
    public void CoopBuildFloor(int index, int seed)
    {
        IsDungeonReady = false;
        CoopPlayers.HideAll();
        foreach (GameObject enemy in obj_Enemies) { if (enemy != null) { Destroy(enemy); } }
        obj_Enemies.Clear();
        allDungeonTiles.Clear();
        FloorCleanup.Clear();

        DunGen.Generation.DungeonGeneratorSettings settings = runtimeDungeon.Generator.Settings;
        if (index != dungeonIndex)
        {
            dungeonIndex = index;
            settings.DungeonFlow = dungeonFlows[index];
        }
        bool randomize = settings.ShouldRandomizeSeed;
        UnityEngine.Random.State dice = UnityEngine.Random.state;
        settings.ShouldRandomizeSeed = false;
        settings.Seed = seed;
        UnityEngine.Random.InitState(seed);
        runtimeDungeon.Generate(FloorRoutes.MakeRequest(settings));
        settings.ShouldRandomizeSeed = randomize;
        UnityEngine.Random.state = dice;
        isPlayerInTheLastRoom = false;
        isProceedNextFloorOnce = false;
    }

    /// <summary>The whole party goes down: through this exit, or (skipTo 0 or more) by a cheat to that floor.</summary>
    public void CoopLeaveFloor(RouteExit door, int skipTo)
    {
        if (isProceedNextFloorOnce) { return; }
        isProceedNextFloorOnce = true;
        if (door != null) { door.PlayOpen(); }
        FloorRoutes.Choose(door != null ? door.Route : null);
        if (skipTo >= 0)
        {
            isSkippingFloor = true;
            dungeonIndex = skipTo - 1; // ProceedToNextFloor steps it up by one
        }
        StartCoroutine(ProceedToNextFloor(door != null ? door.openDuration * 0.8f : 0f));
    }

    private IEnumerator ProceedToNextFloor(float delay = 0f)
    {
        if (delay > 0f)
        {
            canvasGroup_ProceedNextFloor.DOKill();
            canvasGroup_ProceedNextFloor.DOFade(0f, 0.2f).SetUpdate(false);
            yield return new WaitForSeconds(delay);
        }
        IsDungeonReady = false;
        canvasGroup_ProceedNextFloor.DOKill();
        canvasGroup_ProceedNextFloor.DOFade(0f, 0.3f).SetUpdate(false);
        canvasGroup_BlackFadeUI.DOFade(1f, 0.5f).SetUpdate(false);

        yield return new WaitForSeconds(1f);

        foreach(GameObject enemy in obj_Enemies)
        {
            Destroy(enemy);
        }

        allDungeonTiles.Clear();

        // Meta progression: reaching the exit clears this floor (cheat skips don't count)
        if (!isSkippingFloor) { MetaRun.FloorCleared(dungeonIndex); }
        bool wasSkip = isSkippingFloor;
        isSkippingFloor = false;

        if(dungeonIndex < dungeonFlows.Length - 1)
        {
            dungeonIndex++;

            // Curses only last one floor
            PlayerCurses.OnNewFloor();

            // Each new floor unlocks another perk card slot
            if (PerkSelectionManager.instance != null && PerkSelectionManager.instance.Inventory != null &&
                PerkSelectionManager.instance.Inventory.UnlockNextSlot())
            {
                PerkSelectionManager.instance.NotifyChanged();
            }
        }
        else
        {
            // Last floor cleared: the run is over
            // Run won: show the run summary (Emeralds earned), then the main menu
            CoopRun.Win();
            if (!wasSkip)
            {
                MetaRun.EndRun(true);
                canvasGroup_BlackFadeUI.DOKill();
                canvasGroup_BlackFadeUI.DOFade(0.85f, 0.3f).SetUpdate(true);
                yield return RunSummaryUI.ShowAndWait(true);
            }
            AsyncLoaderManager.instance.LoadLevel("MainMenu", false);
            yield break;
        }

        // Remove loose loot, orbs, chests and pieces from the old floor (DunGen only clears its tiles)
        FloorCleanup.Clear();

        runtimeDungeon.Generator.Settings.DungeonFlow = dungeonFlows[dungeonIndex];

        if (Coop.Online) // co-op: when everybody has got this far, all build the next floor (CoopBuildFloor)
        {
            isPlayerInTheLastRoom = false;
            isProceedNextFloorOnce = false;
            CoopRun.WantFloor(dungeonIndex);
            yield break;
        }

        runtimeDungeon.Generate(FloorRoutes.MakeRequest(runtimeDungeon.Generator.Settings)); // + the route's extra room
        isPlayerInTheLastRoom = false;
        isProceedNextFloorOnce = false;
    }

    private void HandleGenerationStatusChanged(DungeonGenerator generator, GenerationStatus status)
    {
        // Only trigger the bake when the dungeon is 100% finished

        if (status != GenerationStatus.Complete)
        {
            IsDungeonReady = false;
        }

        if (status == GenerationStatus.Complete)
        {
            StartCoroutine(TeleportPlayerSafe());

            IsDungeonReady = true;

            if (EnemyDirector.instance != null)
            {
                EnemyDirector.instance.ResetDirector();
            }

            canvasGroup_ProceedNextFloor.DOKill();
            canvasGroup_ProceedNextFloor.alpha = 0f;
            canvasGroup_BlackFadeUI.DOFade(0f, 0.5f).SetUpdate(false);
            LoopCorridors.Build(generator); // loops between rooms (before the bake so enemies can use them)
            IsFloorTitleShowing = true; // set before the bake: OnDungeonReady starts banners (route arrival) that wait for the title
            BakeDungeonNavMesh();

            if (floorTitleRoutine != null) { StopCoroutine(floorTitleRoutine); }
            floorTitleRoutine = StartCoroutine(ShowFloorNumber());

            // Meta progression: record the floor; on the first floor of the run, apply bought Camp boosts
            MetaRun.EnteredFloor(dungeonIndex);
            MetaRun.ApplyBoosts();
        }
    }

    private IEnumerator ShowFloorNumber()
    {
        IsFloorTitleShowing = true;
        text_FloorIndex.text = $"{str_DungeonIndex[dungeonIndex]}";
        yield return new WaitForSeconds(0.7f);
        canvasGroup_TextFloorIndex.DOFade(1f, 0.5f).SetUpdate(false);
        yield return new WaitForSeconds(2f);
        canvasGroup_TextFloorIndex.DOFade(0f, 0.5f).SetUpdate(false);
        yield return new WaitForSeconds(0.5f); // until the fade-out is done
        IsFloorTitleShowing = false;
        floorTitleRoutine = null;
    }

    private IEnumerator TeleportPlayerSafe()
    {
        // Wait exactly one physics step so DunGen's new floor colliders wake up and become solid
        yield return new WaitForFixedUpdate();

        if (PlayerController.instance != null && playerResetTransform != null)
        {
            // If you are using a CharacterController, it MUST be disabled before teleporting
            CharacterController cc = PlayerController.instance.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            // Teleport the player
            PlayerController.instance.transform.position = CoopPlayers.StartAt(playerResetTransform.position);

            // Force Unity's physics engine to instantly recognize the new position
            Physics.SyncTransforms();

            // Turn the controller back on
            if (cc != null) cc.enabled = true;
        }
    }

    public void BakeDungeonNavMesh()
    {
        if (navMeshSurface != null)
        {
            // One surface per agent type (Humanoid, Large for the Brute) on the same object
            foreach (NavMeshSurface surface in navMeshSurface.GetComponents<NavMeshSurface>()) { surface.BuildNavMesh(); }

            IsDungeonReady = true;
            OnDungeonReady?.Invoke();

        }
    }

    public void ChangeCurrentTile(Tile newTile)
    {
        if (currentActiveTile == null) { return; }

        currentActiveTile = newTile;
        //UpdateRoomVisibility();
    }

    public void UpdateRoomVisibility()
    {
        if (currentActiveTile == null) return;

        // Gather current tile + immediate neighbors (depth 1) using UsedDoorways
        HashSet<Tile> visibleTiles = new HashSet<Tile> { currentActiveTile };

        if (currentActiveTile.UsedDoorways != null)
        {
            foreach (Doorway doorway in currentActiveTile.UsedDoorways)
            {
                if (doorway.ConnectedDoorway != null && doorway.ConnectedDoorway.Tile != null)
                {
                    visibleTiles.Add(doorway.ConnectedDoorway.Tile);
                }
            }
        }

        // Enable or disable renderers based on the visibility set
        foreach (Tile tile in allDungeonTiles)
        {
            if (tile == null) continue;
            bool isVisible = visibleTiles.Contains(tile);
            //SetTileRenderersActive(tile, isVisible);
        }
    }

    private void SetTileRenderersActive(Tile tile, bool state)
    {
        Renderer[] renderers = tile.GetComponent<TileRenderOptimization>().structureRoot.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in renderers)
        {
            rend.enabled = state;
        }
    }

    private void SetUpUI()
    {
        canvasGroup_TextFloorIndex.alpha = 0f;
        canvasGroup_BlackFadeUI.alpha = 1f;
        canvasGroup_ProceedNextFloor.alpha = 0f;
    }
}
