using System.Collections.Generic;
using DunGen;
using UnityEngine;

/// <summary>
/// Hides a room (walls, floor AND furniture) when the player can't see it: outside the camera view, or both
/// more than a few doorways away and further than the view distance. Rooms you can see across an open
/// area (courtyards, hedge maze) stay shown even when they're many doorways away.
/// Also tells the RoguelikeManager which room the player is in.
///
/// Optimised: each room caches its bounds and renderers once; the camera frustum and the set of nearby rooms
/// are computed once per frame for the whole dungeon (the nearby set only when the player changes room);
/// renderers are only switched when the room's visibility actually changes. No per-frame allocations.
/// </summary>
public class TileRenderOptimization : MonoBehaviour
{
    public GameObject structureRoot;
    [SerializeField] private Tile tile;
    [SerializeField] private bool isThisTileStart = false;
    private const int MaxNeighborDepth = 4;

    [Tooltip("Rooms closer than this to the camera (metres) are shown whenever they're in view, however many doorways away they are. " +
             "Further away, only rooms within a few doorways are shown.")]
    [SerializeField] private float viewDistance = 80f;

    [Tooltip("No roof: while the player is in this room, every room in view is shown however far away it is. " +
             "Rooms with \"Courtyard\" in their name are treated as open sky automatically.")]
    [SerializeField] private bool openSky = false;

    // ---------- per room (cached once) ----------
    private Renderer[] structureRenderers;
    private bool[] wasEnabled; // which renderers were on when the room was hidden (only those get turned back on)
    private Bounds bounds;
    private bool boundsReady;
    private int visibilityState = -1; // -1 unknown, 0 hidden, 1 shown
    private Transform playerTransform;

    // ---------- shared by every room, refreshed once per frame ----------
    private static Camera mainCam;
    private static readonly Plane[] FrustumPlanes = new Plane[6];
    private static int frustumFrame = -1;

    private static readonly HashSet<Tile> NearTiles = new HashSet<Tile>();
    private static readonly Queue<(Tile tile, int depth)> SearchQueue = new Queue<(Tile, int)>();
    private static Tile nearTilesCenter;

    // Last frame the player stood inside a room that has this script, and whether that room is open sky.
    // Most courtyard rooms don't have the script at all, so "not inside any of them" also counts as open sky.
    private static int playerInsideFrame = -10;
    private static bool playerUnderOpenSky;

    private void Awake()
    {
        // Rooms made by the room builders don't fill these in: find them (the room's Tile / its Environment)
        if (tile == null) { tile = GetComponent<Tile>(); }
        if (tile == null) { tile = GetComponentInParent<Tile>(); }
        if (structureRoot == null)
        {
            Transform environment = transform.Find("Environment");
            structureRoot = environment != null ? environment.gameObject : gameObject;
        }

        if (name.IndexOf("Courtyard", System.StringComparison.OrdinalIgnoreCase) >= 0) { openSky = true; }
    }

    private void Start()
    {
        if (isThisTileStart && RoguelikeManager.instance != null)
        {
            RoguelikeManager.instance.currentActiveTile = tile;
        }

        if (PlayerController.instance != null)
        {
            playerTransform = PlayerController.instance.transform;
        }

        if (RoguelikeManager.instance != null && tile != null)
        {
            RoguelikeManager.instance.allDungeonTiles.Add(tile);
        }

        // Everything in the room, not just the structure, so furniture never floats when the walls are hidden.
        // Enemies are left alone (they manage their own sprites).
        Transform root = tile != null ? tile.transform : (structureRoot != null ? structureRoot.transform : transform);
        Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
        var list = new List<Renderer>(all.Length);
        foreach (Renderer r in all)
        {
            if (r != null && r.GetComponentInParent<EnemyEntity>(true) == null) { list.Add(r); }
        }
        structureRenderers = list.ToArray();
        wasEnabled = new bool[structureRenderers.Length];
    }

    private void Update()
    {
        if (!boundsReady) { CacheBounds(); }

        CheckPlayerPosition();
        EvaluateVisibility();
    }

    // Bounds of everything in the room, measured once (the room doesn't move after the dungeon is built)
    private void CacheBounds()
    {
        boundsReady = true; // never retry every frame, even if something below is missing
        bounds = tile != null ? CalculateBounds(tile) : new Bounds(transform.position, Vector3.one * 10f);
    }

    private void EvaluateVisibility()
    {
        RoguelikeManager manager = RoguelikeManager.instance;
        if (manager == null) { return; }

        if (!RefreshFrustum()) { return; }

        // 1. In the camera view?
        if (!GeometryUtility.TestPlanesAABB(FrustumPlanes, bounds))
        {
            SetStructureVisible(false);
            return;
        }

        // 2. Under open sky you can see far: show every room in view
        bool outdoors = playerUnderOpenSky || Time.frameCount - playerInsideFrame > 2;
        if (outdoors)
        {
            SetStructureVisible(true);
            return;
        }

        // 3. Indoors: close enough to see, or within a few doorways of the player's room
        bool close = bounds.SqrDistance(mainCam.transform.position) <= viewDistance * viewDistance;
        SetStructureVisible(close || IsTileWithinDepthRange(manager));
    }

    // Camera frustum, computed once per frame for all rooms (non-allocating)
    private static bool RefreshFrustum()
    {
        if (mainCam == null || !mainCam.isActiveAndEnabled) { mainCam = Camera.main; }
        if (mainCam == null) { return false; }

        if (frustumFrame != Time.frameCount)
        {
            GeometryUtility.CalculateFrustumPlanes(mainCam, FrustumPlanes);
            frustumFrame = Time.frameCount;
        }
        return true;
    }

    private bool IsTileWithinDepthRange(RoguelikeManager manager)
    {
        Tile current = manager.currentActiveTile;
        if (current == null || current == tile) { return true; }

        // The nearby set only changes when the player changes room
        if (nearTilesCenter != current) { RebuildNearTiles(current); }
        return NearTiles.Contains(tile);
    }

    // Breadth-first search from the player's room, up to MaxNeighborDepth doorways away
    private static void RebuildNearTiles(Tile center)
    {
        nearTilesCenter = center;
        NearTiles.Clear();
        SearchQueue.Clear();

        NearTiles.Add(center);
        SearchQueue.Enqueue((center, 0));

        while (SearchQueue.Count > 0)
        {
            var (current, depth) = SearchQueue.Dequeue();
            if (depth >= MaxNeighborDepth || current == null || current.UsedDoorways == null) { continue; }

            foreach (Doorway doorway in current.UsedDoorways)
            {
                if (doorway == null || doorway.ConnectedDoorway == null) { continue; }
                Tile neighbor = doorway.ConnectedDoorway.Tile;
                if (neighbor != null && NearTiles.Add(neighbor))
                {
                    SearchQueue.Enqueue((neighbor, depth + 1));
                }
            }
        }
    }

    // Only touches the renderers when the visibility actually changes
    private void SetStructureVisible(bool visible)
    {
        int state = visible ? 1 : 0;
        if (state == visibilityState || structureRenderers == null) { return; }
        bool first = visibilityState == -1;
        visibilityState = state;
        if (first && visible) { return; } // starts shown: leave everything as the room set it up

        for (int i = 0; i < structureRenderers.Length; i++)
        {
            Renderer r = structureRenderers[i];
            if (r == null) { continue; }
            if (!visible)
            {
                wasEnabled[i] = r.enabled; // something switched off on purpose stays off
                r.enabled = false;
            }
            else if (wasEnabled[i])
            {
                r.enabled = true;
            }
        }
    }

    private void CheckPlayerPosition()
    {
        RoguelikeManager manager = RoguelikeManager.instance;
        if (manager == null || playerTransform == null || !boundsReady) { return; }
        if (!bounds.Contains(playerTransform.position)) { return; }

        // Rooms overlap a little at doorways: indoor wins, so the open-sky view only kicks in once you're out
        if (playerInsideFrame != Time.frameCount) { playerUnderOpenSky = openSky; }
        else { playerUnderOpenSky &= openSky; }
        playerInsideFrame = Time.frameCount;

        if (manager.currentActiveTile != tile)
        {
            manager.ChangeCurrentTile(tile);
        }
    }

    private static Bounds CalculateBounds(Tile tile)
    {
        // Everything rendered inside the room
        Renderer[] renderers = tile.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { return new Bounds(tile.transform.position, Vector3.one * 10f); }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) { b.Encapsulate(renderers[i].bounds); }
        return b;
    }

    private void OnDrawGizmos()
    {
        if (tile == null) { tile = GetComponent<Tile>(); }
        if (tile == null) { return; }

        Bounds b = boundsReady ? bounds : CalculateBounds(tile);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
