using System.Linq;
using System.Collections.Generic;
using DunGen;
using DunGen.Generation;
using DunGen.Graph;
using UnityEngine;

/// <summary>
/// Pick-a-route exits (see FloorRouteSettings). When a floor is generated, 1-2 Route Exit Rooms are added at the end
/// of side branches (MakeRequest); once it's built, each of their exit doors gets a route (OnDungeonReady). Going
/// through one of them changes the next floor; the normal exit door leaves it as it is.
/// Effects of the route you took: CoinMultiplier / EliteChanceBonus (read by enemies), an extra room (injected
/// when the floor is generated) and a heal on arrival.
/// </summary>
public static class FloorRoutes
{
    /// <summary>The route that led to this floor (null = came down the normal way).</summary>
    public static FloorRouteSettings.Route Current { get; private set; }
    /// <summary>The exit door the player is at and facing, ready to use (null = none). Its Route is null for the normal exit.</summary>
    public static RouteExit ExitUnderPlayer { get; private set; }
    /// <summary>The last room of this floor has an exit door (if not, the whole room is the exit, the old way).</summary>
    public static bool LastRoomHasDoor { get; private set; }
    /// <summary>Route exit rooms asked for when this floor was generated (DungeonProbe compares it with what got built).</summary>
    public static int PlannedRouteRooms { get; private set; }

    public static float CoinMultiplier => Current != null ? Current.coinMultiplier : 1f;
    public static float EliteChanceBonus => Current != null ? Current.eliteChanceBonus : 0f;

    private static RouteHUD hud;
    private static readonly List<RouteExit> exits = new List<RouteExit>();
    private const string NormalExit = "normal";
    private static object shownFor; // what the exit panel shows right now (a RouteExit, NormalExit or null)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Current = null;
        ExitUnderPlayer = null;
        LastRoomHasDoor = false;
        hud = null;
        shownFor = null;
        exits.Clear();
        RoguelikeManager.OnDungeonReady -= OnDungeonReady;
        RoguelikeManager.OnDungeonReady += OnDungeonReady;
    }

    /// <summary>A new run: no route effects.</summary>
    public static void ResetRun()
    {
        Current = null;
        ExitUnderPlayer = null;
        shownFor = null;
    }

    /// <summary>Going down. route = the route exit used, null = the normal exit (or a cheat skip).</summary>
    public static void Choose(FloorRouteSettings.Route route)
    {
        Current = route;
        ExitUnderPlayer = null;
        shownFor = null;
        exits.Clear();
        Hud()?.HideAll();
    }

    internal static void SetPlayerOn(RouteExit exit, bool on)
    {
        if (on) { ExitUnderPlayer = exit; }
        else if (ExitUnderPlayer == exit) { ExitUnderPlayer = null; }
    }

    /// <summary>
    /// Called every frame by RoguelikeManager: shows where the exit door you're at leads (the normal exit too, on
    /// floors that have route exits). inDoorlessExitRoom = in a last room that has no exit door (the room is the exit).
    /// </summary>
    public static void Tick(bool inDoorlessExitRoom, bool active)
    {
        object want = null;
        if (active)
        {
            if (ExitUnderPlayer != null && ExitUnderPlayer.Route != null) { want = ExitUnderPlayer; }
            else if ((ExitUnderPlayer != null || inDoorlessExitRoom) && exits.Count > 0) { want = NormalExit; }
        }
        if (ReferenceEquals(want, shownFor)) { return; }
        shownFor = want;

        RouteHUD h = Hud();
        if (h == null) { return; }
        if (want == null) { h.HidePanel(); return; }
        if (want is RouteExit e && e.Route != null)
        {
            h.ShowPanel(e.Route.title, e.Route.description, e.Route.icon, e.Route.color);
        }
        else
        {
            FloorRouteSettings s = FloorRouteSettings.Current;
            if (s != null) { h.ShowPanel(s.normalExitTitle, s.normalExitDescription, null, MetaUI.Gold); }
        }
    }

    // =========================================================
    // NEXT FLOOR: the extra room of the route taken
    // =========================================================

    /// <summary>
    /// The generation request for a floor (settings.DungeonFlow): adds the extra room of the route taken, if any, and
    /// this floor's route exit rooms. The floor after it is worked out from RoguelikeManager's dungeonIndex.
    /// </summary>
    public static DungeonGenerationRequest MakeRequest(DungeonGeneratorSettings settings)
    {
        RoguelikeManager mgr = RoguelikeManager.instance;
        return MakeRequest(settings, mgr != null ? mgr.FlowAt(mgr.dungeonIndex + 1) : null);
    }

    /// <summary>The same, with the next floor's flow given (null = this is the last floor: no route exits).</summary>
    public static DungeonGenerationRequest MakeRequest(DungeonGeneratorSettings settings, DungeonFlow nextFlow)
    {
        var request = new DungeonGenerationRequest(settings);
        AddRouteExitRooms(request, settings, nextFlow);
        AddExtraRoom(request, settings);
        return request;
    }

    // 2-3 route exit rooms on side branches (spread along the main path): the first at a branch end, the others from
    // partway along a branch on (Floor Route Settings > Later Exits Branch Depth), as the ends are mostly taken
    private static void AddRouteExitRooms(DungeonGenerationRequest request, DungeonGeneratorSettings settings, DungeonFlow next)
    {
        PlannedRouteRooms = 0;
        FloorRouteSettings s = FloorRouteSettings.Current;
        DungeonFlow flow = settings != null ? settings.DungeonFlow : null;
        if (s == null || flow == null || next == null) { return; } // last floor: only the normal exit
        if (s.noExitsOnBossFloors && IsBoss(flow)) { return; }
        TileSet room = s.ExitRoomFor(flow);
        if (room == null) { Debug.LogWarning($"[Floor Routes] no route exit room for {flow.name} (Floor Route Settings > Exit Rooms)"); return; }

        int pool = 0;
        foreach (FloorRouteSettings.Route r in s.routes) { if (r != null && r.weight > 0f && CanServe(r, next)) { pool++; } }
        int want = Mathf.Min(pool, Random.Range(s.minRouteExits, Mathf.Max(s.minRouteExits, s.maxRouteExits) + 1));
        if (want <= 0) { return; }
        PlannedRouteRooms = want;

        Vector2 range = s.exitRoomPathDepth;
        float laterDepth = s.laterExitsBranchDepth;
        bool guarantee = s.guaranteeOneRouteExit;
        request.TileInjectionMethods.Add((RandomStream random, ref List<InjectedTile> tiles) =>
        {
            for (int i = 0; i < want; i++)
            {
                // DunGen puts it on the first free side branch that starts at or after this depth: each one gets the start
                // of its share of the range (spread out, but any free branch from there on will do)
                float from = Mathf.Lerp(range.x, range.y, i / (float)want);
                // The first at a branch end (required: the layout is re-rolled without it); the others may sit partway along one
                tiles.Add(new InjectedTile(room, false, from, i == 0 ? 1f : laterDepth, i == 0 && guarantee));
            }
        });
    }

    // The extra room of the route taken to get here
    private static void AddExtraRoom(DungeonGenerationRequest request, DungeonGeneratorSettings settings)
    {
        FloorRouteSettings.Route route = Current;
        if (route == null || route.extraRoom == FloorRouteSettings.ExtraRoom.None || settings == null) { return; }

        TileInjectionRule rule = FindRule(settings.DungeonFlow, route.extraRoom);
        if (rule == null || rule.TileSet == null)
        {
            Debug.LogWarning($"[Floor Routes] {route.title}: no {route.extraRoom} room in {(settings.DungeonFlow != null ? settings.DungeonFlow.name : "?")}");
            return;
        }

        int count = Mathf.Max(1, route.extraRoomCount);
        bool onMain = rule.CanAppearOnMainPath && !rule.CanAppearOnBranchPath;
        request.TileInjectionMethods.Add((RandomStream random, ref List<InjectedTile> tiles) =>
        {
            for (int i = 0; i < count; i++)
            {
                float pathDepth = Mathf.Lerp(0.15f, 0.85f, (float)random.NextDouble());
                float branchDepth = (float)random.NextDouble() * 0.5f;
                tiles.Add(new InjectedTile(rule.TileSet, onMain, pathDepth, branchDepth, true));
            }
        });
    }

    // The flow's own special room rule for that kind of room (its tile set name says what it is)
    private static TileInjectionRule FindRule(DungeonFlow flow, FloorRouteSettings.ExtraRoom room)
    {
        if (flow == null || flow.TileInjectionRules == null || room == FloorRouteSettings.ExtraRoom.None) { return null; }
        string key = room.ToString();
        foreach (TileInjectionRule r in flow.TileInjectionRules)
        {
            if (r != null && r.TileSet != null && r.TileSet.name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0) { return r; }
        }
        return null;
    }

    private static bool CanServe(FloorRouteSettings.Route r, DungeonFlow next) =>
        r.extraRoom == FloorRouteSettings.ExtraRoom.None || FindRule(next, r.extraRoom) != null;

    private static bool IsBoss(DungeonFlow flow) => flow != null && flow.name.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0;

    // =========================================================
    // FLOOR READY: arrival effects + give this floor's route exit doors their routes
    // =========================================================

    private static void OnDungeonReady()
    {
        exits.Clear();
        ExitUnderPlayer = null;
        LastRoomHasDoor = false;
        shownFor = null;

        FloorRouteSettings settings = FloorRouteSettings.Current;
        RoguelikeManager mgr = RoguelikeManager.instance;
        RouteHUD h = Hud();
        h?.HideAll();
        if (mgr == null || mgr.DungeonRuntime == null) { return; }

        if (Current != null && settings != null) { Arrive(Current, h, settings); }
        SetUpDoors(settings, mgr);
    }

    private static void Arrive(FloorRouteSettings.Route route, RouteHUD h, FloorRouteSettings settings)
    {
        PlayerController player = PlayerController.instance;
        if (route.healOnArrival > 0f && player != null && player.CharacterHealthComponent != null)
        {
            HealthComponent hp = player.CharacterHealthComponent;
            hp.Heal(hp.MaxHP * route.healOnArrival);
            player.HealthEffect(true);
        }
        h?.ShowArrival(settings.arrivalPrefix + route.title, route.description, route.color);
    }

    // Every exit door of the floor: route doors get a route each (different ones), the rest are the normal exit
    private static void SetUpDoors(FloorRouteSettings settings, RoguelikeManager mgr)
    {
        using var dice = new CoopRandom("routes"); // co-op: the same routes on every PC
        DungeonGenerator gen = mgr.DungeonRuntime.Generator;
        Dungeon dungeon = gen != null ? gen.CurrentDungeon : null;
        if (dungeon == null) { return; }

        DungeonFlow next = mgr.FlowAt(mgr.dungeonIndex + 1);
        var pool = new List<FloorRouteSettings.Route>();
        if (settings != null && next != null)
        {
            foreach (FloorRouteSettings.Route r in settings.routes) { if (r != null && r.weight > 0f && CanServe(r, next)) { pool.Add(r); } }
        }

        Tile last = dungeon.MainPathTiles.Count > 0 ? dungeon.MainPathTiles[dungeon.MainPathTiles.Count - 1] : null;
        var names = new List<string>();
        int normal = 0;
        foreach (RouteExit door in dungeon.GetComponentsInChildren<RouteExit>(true))
        {
            if (last != null && door.transform.IsChildOf(last.transform)) { LastRoomHasDoor = true; }
            FloorRouteSettings.Route route = door.isRouteDoor ? PickRoute(pool) : null;
            if (route != null)
            {
                pool.Remove(route);
                door.Setup(route);
                exits.Add(door);
                Tile t = door.GetComponentInParent<Tile>();
                names.Add(route.title + " in " + (t != null ? t.name : door.name));
            }
            else
            {
                door.SetupNormal(); // no route left for it (or the last floor): another way to the next floor as it is
                normal++;
            }
        }

        Debug.Log($"[Floor Routes] {(gen.Settings.DungeonFlow != null ? gen.Settings.DungeonFlow.name : "?")}: {exits.Count} route exit(s)" +
                  $" (asked for {PlannedRouteRooms}){(names.Count > 0 ? " - " + string.Join(", ", names) : "")}; {normal} normal exit door(s)");
    }

    /// <summary>
    /// Editor test (DungeonProbe): the exit doors of a built floor (route exit rooms built vs asked for, and whether
    /// the last room has its door). Call right after generating it with MakeRequest.
    /// </summary>
    public static string Probe(Dungeon dungeon)
    {
        if (dungeon == null) { return "no dungeon"; }
        Tile last = dungeon.MainPathTiles.Count > 0 ? dungeon.MainPathTiles[dungeon.MainPathTiles.Count - 1] : null;
        int route = 0, normal = 0, routeOnBranchEnd = 0;
        bool lastDoor = false;
        var rooms = new List<string>();
        foreach (RouteExit door in dungeon.GetComponentsInChildren<RouteExit>(true))
        {
            Tile t = door.GetComponentInParent<Tile>();
            if (last != null && t == last) { lastDoor = true; }
            if (!door.isRouteDoor) { normal++; continue; }
            route++;
            if (t != null && t.Placement != null)
            {
                if (t.UsedDoorways.Count == 1) { routeOnBranchEnd++; } // a dead end: only the way in
                rooms.Add($"{t.name} (branch {t.Placement.BranchId}, depth {t.Placement.BranchDepth}, path {t.Placement.PathDepth}, doors used {t.UsedDoorways.Count})");
            }
        }
        // The side branches (what took their ends), to see why fewer were built than asked for
        var branches = dungeon.BranchPathTiles.Where(t => t != null && t.Placement != null).GroupBy(t => t.Placement.BranchId).OrderBy(g => g.Key)
            .Select(g => $"b{g.Key}@{g.First().Placement.PathDepth}: " + string.Join(" > ", g.OrderBy(t => t.Placement.BranchDepth).Select(t => Short(t.name))));
        return $"route exit rooms {route} of {PlannedRouteRooms} asked for ({routeOnBranchEnd} dead ends); normal exit doors {normal}; last room has its door {lastDoor}" +
               (rooms.Count > 0 ? "\n      " + string.Join("\n      ", rooms) : "") +
               (route < PlannedRouteRooms ? "\n      branches: " + string.Join(" | ", branches) : "");
    }

    private static string Short(string tileName)
    {
        string n = tileName.Replace("(Clone)", "").Trim();
        foreach (string k in new[] { "Route Exit", "Treasure", "Shop", "Shrine", "Challenge", "Weapon" }) { if (n.Contains(k)) { return k.ToUpperInvariant(); } }
        return n.Length > 14 ? n.Substring(0, 14) : n;
    }

    private static FloorRouteSettings.Route PickRoute(List<FloorRouteSettings.Route> pool)
    {
        float total = 0f;
        foreach (FloorRouteSettings.Route r in pool) { total += r.weight; }
        if (pool.Count == 0 || total <= 0f) { return null; }
        float roll = Random.value * total;
        foreach (FloorRouteSettings.Route r in pool)
        {
            roll -= r.weight;
            if (roll <= 0f) { return r; }
        }
        return pool[pool.Count - 1];
    }

    private static RouteHUD Hud()
    {
        if (hud != null) { return hud; }
        FloorRouteSettings settings = FloorRouteSettings.Current;
        if (settings == null || settings.hudPrefab == null) { return null; }
        hud = Object.Instantiate(settings.hudPrefab);
        hud.name = "RouteHUD";
        return hud;
    }
}
