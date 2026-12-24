using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pick-a-route exits. Besides the normal exit door (in the last room of the main path), each floor has 1-2 route
/// exit rooms at the end of side branches, each with an exit door. Each one is a route: it changes the NEXT floor
/// (an extra room, more coins, more elites, a heal). The player chooses where to go down, or just rushes the normal
/// exit. Edit the routes here. Asset: Resources/Dungeon/FloorRouteSettings (made by Tools > Dungeon > Build Floor Routes).
/// </summary>
[CreateAssetMenu(menuName = "Dungeon/Floor Route Settings", fileName = "FloorRouteSettings")]
public class FloorRouteSettings : ScriptableObject
{
    public const string ResourcePath = "Dungeon/FloorRouteSettings";

    /// <summary>A room a route adds to the next floor (taken from that floor's own Special Tile Injection list).</summary>
    public enum ExtraRoom { None, Treasure, Shop, Shrine, Challenge }

    [System.Serializable]
    public class Route
    {
        public string title = "ROUTE";
        [Tooltip("What the next floor gives / costs, shown at the exit and when you arrive. One effect per line.")]
        [TextArea(2, 4)] public string description = "";
        public Sprite icon;
        public Color color = Color.white;
        [Min(0f)] public float weight = 1f;

        [Header("Next floor")]
        public ExtraRoom extraRoom = ExtraRoom.None;
        [Min(1)] public int extraRoomCount = 1;
        [Tooltip("Coins dropped by enemies are multiplied by this.")]
        [Min(0f)] public float coinMultiplier = 1f;
        [Tooltip("Added to the elite chance (0.15 = +15%).")]
        [Range(0f, 1f)] public float eliteChanceBonus = 0f;
        [Tooltip("Heals this share of max HP when you arrive (0.35 = 35%).")]
        [Range(0f, 1f)] public float healOnArrival = 0f;
    }

    /// <summary>The room route exits are in, for one area (Prison, Castle...).</summary>
    [System.Serializable]
    public class ExitRoom
    {
        [Tooltip("Floors whose Dungeon Flow name contains this (e.g. Prison, Castle, Courtyard) use this room.")]
        public string flowNameContains = "Prison";
        [Tooltip("DunGen tile set with the route exit room (a room whose exit door has 'Is Route Door' on).")]
        public DunGen.TileSet tileSet;
    }

    public List<Route> routes = new List<Route>();

    [Header("Exits")]
    [Tooltip("Extra exits per floor (on top of the normal one). Each is its own room at the end of a side branch.")]
    [Min(0)] public int minRouteExits = 1;
    [Min(0)] public int maxRouteExits = 2;
    [Tooltip("No route exits on boss floors (the boss room is the way on).")]
    public bool noExitsOnBossFloors = true;
    [Tooltip("The route exit room of each area. A floor without a matching entry gets no route exits.")]
    public List<ExitRoom> exitRooms = new List<ExitRoom>();
    [Tooltip("On = every floor (but the last / boss ones) has at least one route exit: DunGen re-rolls a layout whose " +
             "branch ends are all taken by other rooms (now and then a little slower to build). The others are extra.")]
    public bool guaranteeOneRouteExit = true;
    [Tooltip("Where along its side branch the 2nd / 3rd route exit room may go (1 = only at the very end). Below 1 lets " +
             "them sit partway along a branch when the branch ends are taken (treasure, shop, shrine rooms...). The first " +
             "one is always at a branch end.")]
    [Range(0f, 1f)] public float laterExitsBranchDepth = 0.5f;
    [Tooltip("Where along the main path the side branches with route exit rooms start (0 = start, 1 = end). " +
             "The exits are spread over this range so two of them end up on different branches.")]
    public Vector2 exitRoomPathDepth = new Vector2(0f, 0.7f);
    public RouteHUD hudPrefab;

    [Header("Texts")]
    public string normalExitTitle = "ONWARD";
    [TextArea(1, 3)] public string normalExitDescription = "The next floor as it is";
    [Tooltip("Shown with the route's description when you arrive on its floor.")]
    public string arrivalPrefix = "";

    /// <summary>The route exit room tile set for this floor's flow (null = none).</summary>
    public DunGen.TileSet ExitRoomFor(DunGen.Graph.DungeonFlow flow)
    {
        if (flow == null || exitRooms == null) { return null; }
        foreach (ExitRoom r in exitRooms)
        {
            if (r != null && r.tileSet != null && !string.IsNullOrEmpty(r.flowNameContains) &&
                flow.name.IndexOf(r.flowNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0) { return r.tileSet; }
        }
        return null;
    }

    private static FloorRouteSettings cached;
    public static FloorRouteSettings Current
    {
        get
        {
            if (cached == null) { cached = Resources.Load<FloorRouteSettings>(ResourcePath); }
            return cached;
        }
    }
}
