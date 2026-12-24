using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DunGen;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Loops between rooms (see LoopCorridorSettings). DunGen only joins two doorways that land on exactly the same
/// spot, which almost never happens with rooms of different sizes. So after a floor is built (before the NavMesh
/// bake), this pairs up dead-end doorways (same floor height, rooms far apart on the map's path), searches a route
/// between them through empty space (a grid search: straight runs and right-angle turns, around rooms and anything
/// solid), opens both doorways the way DunGen opens a used one and builds the corridor from the rooms' own floor /
/// wall / ceiling materials.
/// </summary>
public static class LoopCorridors
{
    // Grid directions: +x, +z, -x, -z
    private static readonly Vector2Int[] Steps = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

    private class Door
    {
        public Doorway doorway;
        public Tile tile;
        public int tileIndex;
        public Vector3 center;   // middle of the opening, at floor height, on the doorway plane
        public int dir;          // out of the room (index into Steps)
        public float width, height;
        public float roomHeight; // the room's own ceiling just inside (the corridor matches it; the lintel is filled above the opening)
        public bool openAir;
        public Material floorMat, wallMat, ceilingMat;

        public bool AlongX => dir == 0 || dir == 2;
        public float Lat => AlongX ? center.z : center.x;    // across the doorway
        public float Plane => AlongX ? center.x : center.z;  // where the doorway plane is
        public Vector2 Flat => new Vector2(center.x, center.z);
        public Vector2 Out => Steps[dir];
    }

    private class Plan
    {
        public Door a, b;
        public List<Vector2> line;   // centre line (x, z): doorway A, corners, doorway B
        public List<Rect> rects;     // the floor, in straight pieces (x, z)
        public float width, height, y, length;
        public bool openAir;
        public int roomsApart;
        public Grid grid;
        // A niche off one side, halfway along (for a stash)
        public bool hasAlcove;
        public Rect alcove;                        // its floor (x, z); overlaps the corridor a little
        public Vector2 alcoveSpot, alcoveIn, alcoveAlong; // middle of its floor, the way into it, along the corridor
    }

    // Free space for one corridor size at one floor height. A node is the middle of a corridor square.
    private class Grid
    {
        public float step, y, height, wall, half;
        public Bounds[] rooms;
        public List<int> nearRooms;
        public readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
    }

    private struct Cell
    {
        public bool solid, many;
        public int t1, t2; // rooms (tile indices) whose box the square overlaps (-1 = none)
    }

    /// <summary>Why doorways were not joined (for the logs).</summary>
    public class Diag
    {
        public int doorways, notStraight, roomSideBlocked, skippedRooms, doors, measured;
        public int pairs, sameRoom, tooClose, height, width, tooFar, roomTaken, routed, exitBlocked, noPath, checkFailed, overBudget, built;
        public long ms;
        public readonly List<string> sizes = new List<string>();
        public readonly HashSet<Doorway> exitSeen = new HashSet<Doorway>();
        public readonly Dictionary<string, int> exitWhy = new Dictionary<string, int>();
        public readonly Dictionary<string, int> walledOff = new Dictionary<string, int>();

        public override string ToString() =>
            $"{doors} dead-end doorways usable (of {doorways}; {notStraight} not straight; {roomSideBlocked} walled off on the room side" +
            (walledOff.Count > 0 ? " [" + string.Join(", ", walledOff.Select(kv => $"{kv.Key} x{kv.Value}")) + "]" : "") +
            $"; {skippedRooms} special rooms skipped; width measured on {measured}). " +
            $"Pairs {pairs}: same room {sameRoom}, too few rooms apart {tooClose}, height differs {height}, width differs {width}, too far {tooFar}. " +
            $"Tried {routed}: doorway exit blocked {exitBlocked}, no route {noPath}, failed final check {checkFailed}; room already looped {roomTaken}, out of time {overBudget}. " +
            $"Built {built} in {ms} ms." + (sizes.Count > 0 ? " Doorway sizes (w x h): " + string.Join(", ", sizes) : "") +
            (exitSeen.Count > 0 ? $" Blocked doorway exits: {exitSeen.Count} doorway(s): " +
                string.Join("; ", exitWhy.OrderByDescending(kv => kv.Value).Take(8).Select(kv => $"{kv.Value} x {kv.Key}")) : "");
    }

    /// <summary>A built corridor: its object and both doorway ends (centre at floor height, direction out of the room).</summary>
    public struct Built
    {
        public GameObject corridor;
        public Vector3 a, outA, b, outB;
    }
    /// <summary>The corridors of the current floor (for editor tests).</summary>
    public static readonly List<Built> LastCorridors = new List<Built>();

    /// <summary>How many corridors the current floor got.</summary>
    public static int LastLoopCount { get; private set; }
    /// <summary>What happened on the last floor (counts of why doorways were not joined).</summary>
    public static string LastReport { get; private set; } = "";

    private static int EnvMask => LayerMask.GetMask("Default", "Obstacle", "Destructable");

    /// <summary>Called by RoguelikeManager when DunGen has finished a floor, before the NavMesh is baked.</summary>
    public static void Build(DungeonGenerator gen)
    {
        using var dice = new CoopRandom("loops"); // co-op: the same corridors on every PC
        LastLoopCount = 0;
        LastCorridors.Clear();
        LastReport = "";
        LoopCorridorSettings s = LoopCorridorSettings.Current;
        if (s != null && s.loopsEnabled && !s.ActiveHere) { LastReport = "loops off in builds (Loop Corridor Settings > In Builds)"; return; }
        if (s == null || !s.loopsEnabled || s.maxLoopsPerFloor <= 0 || gen == null) { LastReport = "loops off"; return; }
        Dungeon dungeon = gen.CurrentDungeon;
        DunGen.Graph.DungeonFlow flow = gen.Settings != null ? gen.Settings.DungeonFlow : null;
        if (dungeon == null || flow == null) { LastReport = "no dungeon"; return; }
        if (flow.DoorwayConnectionChance <= 0f) { LastReport = "off on this floor (Doorway Connection Chance 0)"; return; }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var diag = new Diag();
        Physics.SyncTransforms();

        // Rooms and how many doorways apart they are
        var tiles = new List<Tile>();
        foreach (Tile t in dungeon.AllTiles) { if (t != null) { tiles.Add(t); } }
        var index = new Dictionary<Tile, int>();
        for (int i = 0; i < tiles.Count; i++) { index[tiles[i]] = i; }
        var apart = new int[tiles.Count][];
        for (int i = 0; i < tiles.Count; i++) { apart[i] = Distances(i, tiles, index); }
        var rooms = new Bounds[tiles.Count];
        for (int i = 0; i < tiles.Count; i++) { rooms[i] = tiles[i].Bounds; }
        roomNames = new string[tiles.Count];
        for (int i = 0; i < tiles.Count; i++) { roomNames[i] = tiles[i].name.Replace("(Clone)", ""); }

        // Dead-end doorways of plain rooms
        var doors = new List<Door>();
        for (int i = 0; i < tiles.Count; i++)
        {
            Tile t = tiles[i];
            if ((t.OverrideConnectionChance && t.ConnectionChance <= 0f) || DungeonSpots.IsSpecialRoom(t)) { diag.skippedRooms++; continue; }
            foreach (Doorway d in t.UnusedDoorways)
            {
                if (d == null || !d.gameObject.activeInHierarchy || d.IsLocked) { continue; }
                diag.doorways++;
                if (RoomSideBlocked(d))
                {
                    diag.roomSideBlocked++;
                    string room = t.name.Replace("(Clone)", "").Trim();
                    diag.walledOff[room] = diag.walledOff.TryGetValue(room, out int n) ? n + 1 : 1;
                    continue;
                }
                Door info = Measure(d, t, i, s, diag);
                if (info == null) { diag.notStraight++; continue; }
                doors.Add(info);
                if (diag.sizes.Count < 6) { diag.sizes.Add($"{info.width:0.##}x{(info.openAir ? "sky" : info.height.ToString("0.##") + "/" + info.roomHeight.ToString("0.##"))}"); }
            }
        }
        diag.doors = doors.Count;

        // Pairs worth trying, most promising first (far apart on the path, close in space)
        var pairs = new List<(Door a, Door b, int apart, float score)>();
        for (int i = 0; i < doors.Count; i++)
        {
            for (int j = i + 1; j < doors.Count; j++)
            {
                Door a = doors[i], b = doors[j];
                diag.pairs++;
                if (a.tileIndex == b.tileIndex) { diag.sameRoom++; continue; }
                int roomsApart = apart[a.tileIndex][b.tileIndex];
                if (roomsApart < 0) { roomsApart = 99; }
                if (roomsApart < s.minRoomsApart) { diag.tooClose++; continue; }
                if (Mathf.Abs(a.center.y - b.center.y) > s.maxHeightDifference) { diag.height++; continue; }
                if (Mathf.Abs(a.width - b.width) > s.maxWidthDifference) { diag.width++; continue; }
                Vector2 d = (b.Flat + b.Out * 2f) - (a.Flat + a.Out * 2f);
                float reach = Mathf.Abs(d.x) + Mathf.Abs(d.y);
                if (reach > s.maxCorridorLength) { diag.tooFar++; continue; }
                pairs.Add((a, b, roomsApart, Mathf.Min(roomsApart, 12) * 3f - reach * 0.3f));
            }
        }
        pairs.Sort((p, q) => q.score.CompareTo(p.score));

        var grids = new Dictionary<string, Grid>();
        var built = new List<Bounds>();
        var usedTiles = new HashSet<int>();
        var lines = new List<string>();
        Transform root = null;
        for (int k = 0; k < pairs.Count; k++)
        {
            if (LastLoopCount >= s.maxLoopsPerFloor) { break; }
            var (a, b, roomsApart, _) = pairs[k];
            if (usedTiles.Contains(a.tileIndex) || usedTiles.Contains(b.tileIndex)) { diag.roomTaken++; continue; } // one loop per room
            if (watch.ElapsedMilliseconds > s.planningBudgetMs) { diag.overBudget += pairs.Count - k; break; }
            diag.routed++;

            Plan p = Route(a, b, roomsApart, rooms, grids, built, s, diag);
            if (p == null) { continue; }
            if (root == null)
            {
                root = new GameObject("Loop Corridors").transform;
                root.SetParent(dungeon.transform, false); // cleared with the floor
            }
            // What's inside: a stash in a niche, someone waiting, or nothing
            float roll = Random.value;
            GameObject ambusher = null;
            if (roll < s.stashChance) { FindAlcove(p, built, s); }
            else if (roll < s.stashChance + s.ambushChance) { ambusher = Pick(s.ambushEnemies); }

            GameObject corridor = BuildCorridor(p, root, s, built);
            Dress(p, corridor, root, s, ambusher);
            LastCorridors.Add(new Built
            {
                corridor = corridor,
                a = a.center, outA = new Vector3(a.Out.x, 0f, a.Out.y),
                b = b.center, outB = new Vector3(b.Out.x, 0f, b.Out.y),
            });
            usedTiles.Add(a.tileIndex);
            usedTiles.Add(b.tileIndex);
            LastLoopCount++;
            diag.built++;
            lines.Add($"{a.tile.name} <-> {b.tile.name} ({p.length:0.#} m, {p.line.Count - 2} turn(s), {roomsApart} rooms apart" +
                      (p.hasAlcove ? ", stash" : "") + (ambusher != null ? ", ambush: " + ambusher.name : "") + ")");
        }
        if (LastLoopCount > 0) { Physics.SyncTransforms(); }

        diag.ms = watch.ElapsedMilliseconds;
        LastReport = diag + (lines.Count > 0 ? "\n  " + string.Join("\n  ", lines) : "");
        if (s.logLoops) { Debug.Log($"[Loops] {flow.name}: {LastLoopCount} corridor(s). {LastReport}"); }
    }

    // Doorways between room i and every other room (BFS over the rooms DunGen connected)
    private static int[] Distances(int from, List<Tile> tiles, Dictionary<Tile, int> index)
    {
        int[] dist = new int[tiles.Count];
        for (int i = 0; i < dist.Length; i++) { dist[i] = -1; }
        var queue = new Queue<int>();
        dist[from] = 0;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            foreach (Doorway d in tiles[cur].UsedDoorways)
            {
                if (d == null || d.ConnectedDoorway == null || d.ConnectedDoorway.Tile == null) { continue; }
                if (!index.TryGetValue(d.ConnectedDoorway.Tile, out int next) || dist[next] >= 0) { continue; }
                dist[next] = dist[cur] + 1;
                queue.Enqueue(next);
            }
        }
        return dist;
    }

    // =========================================================
    // MEASURING A DOORWAY (its opening, floor, materials)
    // =========================================================

    private static Door Measure(Doorway d, Tile tile, int tileIndex, LoopCorridorSettings s, Diag diag)
    {
        Vector3 f = d.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.5f) { return null; }
        f.Normalize();
        if (Mathf.Abs(f.x) < 0.99f && Mathf.Abs(f.z) < 0.99f) { return null; } // only straight (axis aligned) doorways
        int dir = Mathf.Abs(f.x) > Mathf.Abs(f.z) ? (f.x > 0f ? 0 : 2) : (f.z > 0f ? 1 : 3);
        f = new Vector3(Steps[dir].x, 0f, Steps[dir].y);
        Vector3 right = Vector3.Cross(Vector3.up, f);
        Vector3 p = d.transform.position;

        var door = new Door { doorway = d, tile = tile, tileIndex = tileIndex, dir = dir };

        // Floor just inside the room
        float floorY = p.y;
        if (Cast(d, p + Vector3.up * 0.5f - f * 0.3f, Vector3.down, 2f, out RaycastHit fh))
        {
            floorY = fh.point.y;
            door.floorMat = MaterialOf(fh);
        }

        // Width: the jambs on each side of the opening (inside the wall's thickness)
        Vector3 o = new Vector3(p.x, floorY + 1f, p.z) - f * 0.15f;
        float r = -1f, l = -1f;
        if (Cast(d, o, right, 5f, out RaycastHit rh)) { r = rh.distance; door.wallMat = MaterialOf(rh); }
        if (Cast(d, o, -right, 5f, out RaycastHit lh)) { l = lh.distance; if (door.wallMat == null) { door.wallMat = MaterialOf(lh); } }
        Vector3 center = new Vector3(p.x, floorY, p.z);
        if (r > 0f && l > 0f && r + l >= 0.6f && r + l <= 7f)
        {
            door.width = r + l;
            center += right * ((r - l) * 0.5f);
            diag.measured++;
        }
        else { door.width = d.Socket != null && d.Socket.Size.x > 0.3f ? d.Socket.Size.x : s.defaultWidth; } // the socket = the designed opening
        door.center = center;

        // Height: the lintel above (none = open sky)
        if (Cast(d, center + Vector3.up * 0.3f - f * 0.15f, Vector3.up, 8f, out RaycastHit uh))
        {
            door.height = Mathf.Clamp(uh.distance + 0.3f, 1.5f, 7f);
            door.ceilingMat = MaterialOf(uh);
        }
        else
        {
            door.openAir = true;
            door.height = s.openAirWallHeight;
        }

        door.roomHeight = door.height;
        if (!door.openAir && Cast(d, center + Vector3.up * 0.3f - f * 1f, Vector3.up, 8f, out RaycastHit ih))
        {
            door.roomHeight = Mathf.Clamp(ih.distance + 0.3f, door.height, door.height + 1.5f);
            if (ih.distance + 0.3f > door.height + 0.05f) { door.ceilingMat = MaterialOf(ih) ?? door.ceilingMat; }
        }

        if (door.floorMat == null) { door.floorMat = s.fallbackMaterial; }
        if (door.wallMat == null) { door.wallMat = door.floorMat; }
        if (door.ceilingMat == null) { door.ceilingMat = door.wallMat; }
        return door;
    }

    // Something solid right behind the opening on the room's side (a wall that runs across the doorway, another
    // doorway's blocker on the same opening): the player could never get from the room into a tunnel there.
    // The doorway's own blocker (removed when it opens) and breakables don't count.
    private static bool RoomSideBlocked(Doorway d)
    {
        Vector3 f = d.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.5f) { return false; }
        f.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, f), p = d.transform.position;
        float half = d.Socket != null && d.Socket.Size.x > 0.3f ? Mathf.Clamp(d.Socket.Size.x * 0.5f - 0.2f, 0f, 0.25f) : 0.25f;
        foreach (float sd in new[] { -half, 0f, half })
        {
            foreach (float h in new[] { 0.4f, 1.0f, 1.5f })
            {
                // From 0.3 m outside (a wall flush with the plane can't hide the ray's start) to 0.65 m inside
                Vector3 o = p + f * 0.3f + side * sd + Vector3.up * h;
                foreach (RaycastHit hit in Physics.RaycastAll(o, -f, 0.95f, EnvMask, QueryTriggerInteraction.Ignore))
                {
                    if (Vector3.Dot(hit.point - p, f) > 0.1f) { continue; } // beyond the plane: the neighbour's side
                    if (IsBlocker(d, hit.collider.transform) || hit.collider.GetComponentInParent<Fracture>() != null) { continue; }
                    return true;
                }
            }
        }
        return false;
    }

    // Raycast that ignores the doorway's own blocker (it is about to be removed)
    private static bool Cast(Doorway d, Vector3 origin, Vector3 dir, float max, out RaycastHit hit)
    {
        hit = default;
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, max, EnvMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.distance >= best || IsBlocker(d, h.collider.transform)) { continue; }
            best = h.distance;
            hit = h;
            found = true;
        }
        return found;
    }

    private static bool IsBlocker(Doorway d, Transform t)
    {
        foreach (GameObject b in d.BlockerSceneObjects)
        {
            if (b != null && t.IsChildOf(b.transform)) { return true; }
        }
        return false;
    }

    // The material of the face that was hit (the right sub-mesh of a multi-material mesh)
    private static Material MaterialOf(RaycastHit hit)
    {
        Renderer r = hit.collider.GetComponent<Renderer>();
        if (r == null) { r = hit.collider.GetComponentInParent<Renderer>(); }
        if (r == null) { return null; }
        Material[] mats = r.sharedMaterials;
        if (mats == null || mats.Length == 0) { return null; }
        if (mats.Length > 1 && hit.collider is MeshCollider mc && mc.sharedMesh != null && hit.triangleIndex >= 0)
        {
            Mesh m = mc.sharedMesh;
            int idx = hit.triangleIndex * 3;
            for (int i = 0; i < m.subMeshCount && i < mats.Length; i++)
            {
                UnityEngine.Rendering.SubMeshDescriptor sub = m.GetSubMesh(i);
                if (idx >= sub.indexStart && idx < sub.indexStart + sub.indexCount) { return mats[i]; }
            }
        }
        return mats[0];
    }

    // =========================================================
    // FINDING A ROUTE BETWEEN TWO DOORWAYS
    // =========================================================

    private static Plan Route(Door a, Door b, int roomsApart, Bounds[] rooms, Dictionary<string, Grid> grids, List<Bounds> built,
                              LoopCorridorSettings s, Diag diag)
    {
        float width = Mathf.Max(a.width, b.width) + 0.1f;
        float height = Mathf.Max(Mathf.Max(a.height, b.height), Mathf.Min(a.roomHeight, b.roomHeight));
        Grid grid = GridFor(grids, rooms, s, a.center.y, width * 0.5f + s.wallThickness, height);

        bool exitA = ExitNode(grid, a, b, built, out Vector2Int from);
        bool exitB = ExitNode(grid, b, a, built, out Vector2Int to);
        if (!exitA || !exitB)
        {
            diag.exitBlocked++;
            if (!exitA) { ExitWhy(grid, a, b, built, diag); }
            if (!exitB) { ExitWhy(grid, b, a, built, diag); }
            return null;
        }
        List<Vector2Int> path = Search(grid, from, a.dir, to, a.tileIndex, b.tileIndex, built, s);
        if (path == null) { diag.noPath++; return null; }
        List<Vector2> line = MakeLine(a, b, path, grid.step);
        if (line == null) { diag.checkFailed++; return null; }
        List<Rect> rects = Pieces(line, width);
        if (!Check(grid, rects, a, b, built)) { diag.checkFailed++; return null; }

        float length = 0f;
        for (int i = 0; i + 1 < line.Count; i++) { length += Vector2.Distance(line[i], line[i + 1]); }
        return new Plan
        {
            a = a, b = b, line = line, rects = rects, roomsApart = roomsApart, grid = grid,
            width = width, height = height, y = a.center.y, length = length,
            openAir = a.openAir && b.openAir,
        };
    }

    private static Grid GridFor(Dictionary<string, Grid> grids, Bounds[] rooms, LoopCorridorSettings s, float y, float half, float height)
    {
        string key = $"{Mathf.RoundToInt(y * 20f)}|{Mathf.RoundToInt(half * 20f)}|{Mathf.RoundToInt(height * 20f)}";
        if (grids.TryGetValue(key, out Grid grid)) { return grid; }
        grid = new Grid
        {
            step = Mathf.Max(0.25f, s.gridStep), y = y, height = height, wall = s.wallThickness, half = half,
            rooms = rooms, nearRooms = new List<int>(),
        };
        float lo = y - s.wallThickness, hi = y + height + s.wallThickness;
        for (int i = 0; i < rooms.Length; i++) { if (rooms[i].max.y > lo && rooms[i].min.y < hi) { grid.nearRooms.Add(i); } }
        grids[key] = grid;
        return grid;
    }

    // The corridor square around node (i, j): walls, floor slab and ceiling slab included
    private static Bounds NodeBox(Grid g, int i, int j)
    {
        return new Bounds(new Vector3(i * g.step, g.y + g.height * 0.5f, j * g.step),
                          new Vector3(2f * g.half, g.height + 2f * g.wall, 2f * g.half));
    }

    private static Cell CellAt(Grid g, int i, int j)
    {
        long key = ((long)i << 32) ^ (uint)j;
        if (g.cells.TryGetValue(key, out Cell c)) { return c; }
        c = new Cell { t1 = -1, t2 = -1 };
        Bounds box = NodeBox(g, i, j);
        foreach (int r in g.nearRooms)
        {
            if (!Overlap(box, g.rooms[r])) { continue; }
            if (c.t1 < 0) { c.t1 = r; }
            else if (c.t2 < 0) { c.t2 = r; }
            else { c.many = true; break; }
        }
        if (!c.many)
        {
            // Anything solid (the floor itself is below the box)
            float lo = g.y + 0.15f, hi = g.y + g.height + g.wall;
            c.solid = Physics.CheckBox(new Vector3(i * g.step, (lo + hi) * 0.5f, j * g.step),
                                       new Vector3(g.half - 0.02f, (hi - lo) * 0.5f, g.half - 0.02f),
                                       Quaternion.identity, EnvMask, QueryTriggerInteraction.Ignore);
        }
        g.cells[key] = c;
        return c;
    }

    // Free for a corridor between rooms ta and tb (their own boxes don't count: their walls are solid anyway)
    private static bool Free(Grid g, int i, int j, int ta, int tb, List<Bounds> built)
    {
        Cell c = CellAt(g, i, j);
        if (c.solid || c.many) { return false; }
        if (c.t1 >= 0 && c.t1 != ta && c.t1 != tb) { return false; }
        if (c.t2 >= 0 && c.t2 != ta && c.t2 != tb) { return false; }
        if (built.Count > 0)
        {
            Bounds box = NodeBox(g, i, j);
            foreach (Bounds o in built) { if (Overlap(box, o)) { return false; } }
        }
        return true;
    }

    private static bool Overlap(Bounds a, Bounds b, float tol = 0.02f) =>
        a.min.x < b.max.x - tol && a.max.x > b.min.x + tol &&
        a.min.y < b.max.y - tol && a.max.y > b.min.y + tol &&
        a.min.z < b.max.z - tol && a.max.z > b.min.z + tol;

    // The first free node straight out of a doorway (a little further out if something sticks out of the wall)
    private static bool ExitNode(Grid g, Door d, Door other, List<Bounds> built, out Vector2Int node)
    {
        Vector2 p = d.Flat + d.Out * (g.half + 0.3f);
        int lat = Mathf.RoundToInt(d.Lat / g.step);
        int along;
        switch (d.dir)
        {
            case 0: along = Mathf.CeilToInt(p.x / g.step - 0.001f); break;
            case 1: along = Mathf.CeilToInt(p.y / g.step - 0.001f); break;
            case 2: along = Mathf.FloorToInt(p.x / g.step + 0.001f); break;
            default: along = Mathf.FloorToInt(p.y / g.step + 0.001f); break;
        }
        for (int k = 0; k < 3; k++)
        {
            node = d.AlongX ? new Vector2Int(along, lat) : new Vector2Int(lat, along);
            if (Free(g, node.x, node.y, d.tileIndex, other.tileIndex, built)) { return true; }
            along += d.dir < 2 ? 1 : -1;
        }
        node = default;
        return false;
    }

    private static string[] roomNames;

    // Why a doorway's way out is blocked (once per doorway, for the logs)
    private static void ExitWhy(Grid g, Door d, Door other, List<Bounds> built, Diag diag)
    {
        if (!diag.exitSeen.Add(d.doorway)) { return; }
        Vector2 p = d.Flat + d.Out * (g.half + 0.3f);
        int i = Mathf.RoundToInt(p.x / g.step), j = Mathf.RoundToInt(p.y / g.step);
        Cell c = CellAt(g, i, j);
        string why;
        if (c.many) { why = "3+ rooms in the way"; }
        else if (c.t1 >= 0 && c.t1 != d.tileIndex && c.t1 != other.tileIndex) { why = "room in the way"; }
        else if (c.t2 >= 0 && c.t2 != d.tileIndex && c.t2 != other.tileIndex) { why = "room in the way"; }
        else if (c.solid)
        {
            float lo = g.y + 0.15f, hi = g.y + g.height + g.wall;
            Collider[] hits = Physics.OverlapBox(new Vector3(i * g.step, (lo + hi) * 0.5f, j * g.step),
                                                 new Vector3(g.half - 0.02f, (hi - lo) * 0.5f, g.half - 0.02f),
                                                 Quaternion.identity, EnvMask, QueryTriggerInteraction.Ignore);
            var names = new List<string>();
            foreach (Collider h in hits)
            {
                Tile t = h.GetComponentInParent<Tile>();
                string n = (t == null ? "" : (t == d.tile ? "own room" : t == other.tile ? "other end" : "next room")) + "/" + h.name;
                if (!names.Contains(n)) { names.Add(n); }
            }
            names.Sort();
            why = "solid: " + string.Join(", ", names.Take(3));
        }
        else { why = "another loop corridor"; }
        diag.exitWhy[why] = diag.exitWhy.TryGetValue(why, out int n2) ? n2 + 1 : 1;
    }

    // ---- A* over the grid: straight steps, turns cost extra (fewer, longer runs) ----

    private static float[] bufCost;
    private static int[] bufParent, bufStamp, bufNodeStamp;
    private static sbyte[] bufNode;
    private static int stamp;
    private static readonly Heap open = new Heap();

    private static List<Vector2Int> Search(Grid g, Vector2Int from, int fromDir, Vector2Int to, int ta, int tb, List<Bounds> built, LoopCorridorSettings s)
    {
        float step = g.step;
        int margin = Mathf.CeilToInt(s.searchMargin / step);
        int i0 = Mathf.Min(from.x, to.x) - margin, j0 = Mathf.Min(from.y, to.y) - margin;
        int w = Mathf.Abs(from.x - to.x) + 2 * margin + 1, h = Mathf.Abs(from.y - to.y) + 2 * margin + 1;
        int nodes = w * h;
        if (bufCost == null || bufCost.Length < nodes * 4)
        {
            bufCost = new float[nodes * 4];
            bufParent = new int[nodes * 4];
            bufStamp = new int[nodes * 4];
            bufNode = new sbyte[nodes];
            bufNodeStamp = new int[nodes];
            stamp = 0;
        }
        if (++stamp == int.MaxValue)
        {
            System.Array.Clear(bufStamp, 0, bufStamp.Length);
            System.Array.Clear(bufNodeStamp, 0, bufNodeStamp.Length);
            stamp = 1;
        }

        int Index(int i, int j) => (j - j0) * w + (i - i0);
        float Guess(int i, int j) => (Mathf.Abs(i - to.x) + Mathf.Abs(j - to.y)) * step;
        float Cost(int st) => bufStamp[st] == stamp ? bufCost[st] : float.MaxValue;

        int goal = Index(to.x, to.y);
        int start = Index(from.x, from.y) * 4 + fromDir;
        bufNode[Index(from.x, from.y)] = 1;
        bufNodeStamp[Index(from.x, from.y)] = stamp;
        bufCost[start] = 0f;
        bufParent[start] = -1;
        bufStamp[start] = stamp;
        open.Clear();
        open.Push(start, Guess(from.x, from.y));

        float limit = s.maxCorridorLength + 2f * s.turnPenalty;
        int expanded = 0;
        while (open.Count > 0 && expanded < s.maxSearchSteps)
        {
            open.Pop(out int st, out float f);
            int node = st >> 2, dir = st & 3;
            int i = node % w + i0, j = node / w + j0;
            float cost = Cost(st);
            if (f > cost + Guess(i, j) + 0.001f) { continue; } // already reached more cheaply
            if (node == goal) { return Trace(st, w, i0, j0); }
            expanded++;

            for (int nd = 0; nd < 4; nd++)
            {
                if (nd == ((dir + 2) & 3)) { continue; } // no turning back on the spot
                int ni = i + Steps[nd].x, nj = j + Steps[nd].y;
                if (ni < i0 || nj < j0 || ni >= i0 + w || nj >= j0 + h) { continue; }
                int nn = Index(ni, nj);
                if (bufNodeStamp[nn] != stamp)
                {
                    bufNode[nn] = (sbyte)(Free(g, ni, nj, ta, tb, built) ? 1 : 2);
                    bufNodeStamp[nn] = stamp;
                }
                if (bufNode[nn] == 2) { continue; }
                float c = cost + step + (nd != dir ? s.turnPenalty : 0f);
                if (c + Guess(ni, nj) > limit) { continue; }
                int ns = nn * 4 + nd;
                if (c < Cost(ns) - 0.0001f)
                {
                    bufCost[ns] = c;
                    bufParent[ns] = st;
                    bufStamp[ns] = stamp;
                    open.Push(ns, c + Guess(ni, nj));
                }
            }
        }
        return null;
    }

    private static List<Vector2Int> Trace(int st, int w, int i0, int j0)
    {
        var path = new List<Vector2Int>();
        for (int k = st; k >= 0; k = bufParent[k])
        {
            int node = k >> 2;
            path.Add(new Vector2Int(node % w + i0, node / w + j0));
        }
        path.Reverse();
        return path;
    }

    private class Heap
    {
        private readonly List<int> items = new List<int>();
        private readonly List<float> keys = new List<float>();
        public int Count => items.Count;
        public void Clear() { items.Clear(); keys.Clear(); }

        public void Push(int item, float key)
        {
            items.Add(item);
            keys.Add(key);
            int i = items.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (keys[p] <= keys[i]) { break; }
                Swap(i, p);
                i = p;
            }
        }

        public void Pop(out int item, out float key)
        {
            item = items[0];
            key = keys[0];
            int last = items.Count - 1;
            items[0] = items[last];
            keys[0] = keys[last];
            items.RemoveAt(last);
            keys.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < items.Count && keys[l] < keys[m]) { m = l; }
                if (r < items.Count && keys[r] < keys[m]) { m = r; }
                if (m == i) { break; }
                Swap(i, m);
                i = m;
            }
        }

        private void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }

    // ---- From grid path to an exact centre line ----

    private static bool OnAxis(Vector2 p, Vector2 q, bool alongX) => alongX ? Mathf.Abs(p.y - q.y) < 0.001f : Mathf.Abs(p.x - q.x) < 0.001f;
    private static Vector2 WithLat(Vector2 p, bool alongX, float lat) => alongX ? new Vector2(p.x, lat) : new Vector2(lat, p.y);
    private static Vector2 WithAlong(Vector2 p, bool alongX, float v) => alongX ? new Vector2(v, p.y) : new Vector2(p.x, v);
    private static float Along(Vector2 p, bool alongX) => alongX ? p.x : p.y;

    // Corners of the grid path, moved so the corridor meets both doorways exactly (the grid is 0.5 m)
    private static List<Vector2> MakeLine(Door a, Door b, List<Vector2Int> path, float step)
    {
        var pts = new List<Vector2>();
        for (int k = 0; k < path.Count; k++)
        {
            if (k > 0 && k < path.Count - 1 && path[k] - path[k - 1] == path[k + 1] - path[k]) { continue; }
            pts.Add(new Vector2(path[k].x * step, path[k].y * step));
        }
        int last = pts.Count - 1;
        int r = 0;
        while (r < last && OnAxis(pts[r], pts[r + 1], a.AlongX)) { r++; }
        int q = last;
        while (q > 0 && OnAxis(pts[q - 1], pts[q], b.AlongX)) { q--; }

        if (a.AlongX == b.AlongX && r >= q)
        {
            // One straight run between facing doorways: a small jog in the middle if they don't line up
            Vector2 s0 = WithLat(pts[0], a.AlongX, a.Lat), s1 = WithLat(pts[last], b.AlongX, b.Lat);
            if (Mathf.Abs(a.Lat - b.Lat) < 0.01f) { pts = new List<Vector2> { s0, WithLat(pts[last], a.AlongX, a.Lat) }; }
            else
            {
                float mid = (Along(s0, a.AlongX) + Along(s1, a.AlongX)) * 0.5f;
                pts = new List<Vector2> { s0, WithAlong(s0, a.AlongX, mid), WithAlong(s1, a.AlongX, mid), s1 };
            }
        }
        else
        {
            for (int k = 0; k <= r; k++) { pts[k] = WithLat(pts[k], a.AlongX, a.Lat); }
            for (int k = q; k <= last; k++) { pts[k] = WithLat(pts[k], b.AlongX, b.Lat); }
        }
        pts.Insert(0, a.Flat);
        pts.Add(b.Flat);

        // Tidy: no repeated points, straight runs in one piece, never doubling back
        var line = new List<Vector2>();
        foreach (Vector2 p in pts) { if (line.Count == 0 || (p - line[line.Count - 1]).sqrMagnitude > 0.0001f) { line.Add(p); } }
        for (int k = line.Count - 2; k >= 1; k--)
        {
            Vector2 d0 = line[k] - line[k - 1], d1 = line[k + 1] - line[k];
            if (Mathf.Abs(d0.x * d1.y - d0.y * d1.x) > 0.0001f) { continue; }
            if (Vector2.Dot(d0, d1) < 0f) { return null; }
            line.RemoveAt(k);
        }
        if (line.Count < 2) { return null; }
        for (int k = 0; k + 1 < line.Count; k++)
        {
            Vector2 d = line[k + 1] - line[k];
            if (Mathf.Abs(d.x) > 0.001f && Mathf.Abs(d.y) > 0.001f) { return null; }
        }
        // Leaves doorway A straight out, enters doorway B straight in
        if (Vector2.Dot(line[1] - line[0], a.Out) <= 0.01f) { return null; }
        if (Vector2.Dot(line[line.Count - 1] - line[line.Count - 2], b.Out) >= -0.01f) { return null; }
        return line;
    }

    // The floor in straight pieces (corners filled; the two ends stop exactly at the doorway planes)
    private static List<Rect> Pieces(List<Vector2> line, float width)
    {
        var rects = new List<Rect>();
        float half = width * 0.5f;
        int n = line.Count - 1;
        for (int k = 0; k < n; k++)
        {
            Vector2 a = line[k], b = line[k + 1];
            Vector2 u = (b - a).normalized;
            Vector2 s = a - u * (k == 0 ? 0f : half), t = b + u * (k == n - 1 ? 0f : half);
            Vector2 v = new Vector2(-u.y, u.x) * half;
            Vector2 min = Vector2.Min(Vector2.Min(s + v, s - v), Vector2.Min(t + v, t - v));
            Vector2 max = Vector2.Max(Vector2.Max(s + v, s - v), Vector2.Max(t + v, t - v));
            rects.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }
        return rects;
    }

    // A piece with its walls / slabs around it, not reaching back past a doorway plane into the room
    private static Rect Outer(List<Rect> rects, int k, Door a, Door b, float m)
    {
        Rect r = rects[k];
        r = Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);
        if (k == 0) { r = Clip(r, a); }
        if (k == rects.Count - 1) { r = Clip(r, b); }
        return r;
    }

    private static Rect Clip(Rect r, Door d)
    {
        switch (d.dir)
        {
            case 0: r.xMin = Mathf.Max(r.xMin, d.Plane); break;
            case 1: r.yMin = Mathf.Max(r.yMin, d.Plane); break;
            case 2: r.xMax = Mathf.Min(r.xMax, d.Plane); break;
            default: r.yMax = Mathf.Min(r.yMax, d.Plane); break;
        }
        return r;
    }

    private static Bounds ToBounds(Rect r, float lo, float hi)
    {
        var b = new Bounds();
        b.SetMinMax(new Vector3(r.xMin, lo, r.yMin), new Vector3(r.xMax, hi, r.yMax));
        return b;
    }

    // The exact corridor (not the grid squares) must be clear too
    private static bool Check(Grid g, List<Rect> rects, Door a, Door b, List<Bounds> built)
    {
        float lo = g.y - g.wall, hi = g.y + g.height + g.wall;
        for (int k = 0; k < rects.Count; k++)
        {
            Bounds box = ToBounds(Outer(rects, k, a, b, g.wall), lo, hi);
            foreach (int r in g.nearRooms)
            {
                if (r != a.tileIndex && r != b.tileIndex && Overlap(box, g.rooms[r])) { return false; }
            }
            foreach (Bounds o in built) { if (Overlap(box, o)) { return false; } }

            Rect p = rects[k];
            Rect inner = Rect.MinMaxRect(p.xMin + 0.05f, p.yMin + 0.05f, p.xMax - 0.05f, p.yMax - 0.05f);
            if (inner.width <= 0f || inner.height <= 0f) { continue; }
            float y0 = g.y + 0.15f, y1 = g.y + g.height - 0.05f;
            Collider[] hits = Physics.OverlapBox(new Vector3(inner.center.x, (y0 + y1) * 0.5f, inner.center.y),
                                                 new Vector3(inner.width * 0.5f, (y1 - y0) * 0.5f, inner.height * 0.5f),
                                                 Quaternion.identity, EnvMask, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                if (!IsBlocker(a.doorway, c.transform) && !IsBlocker(b.doorway, c.transform)) { return false; }
            }
        }
        return true;
    }

    // =========================================================
    // BUILDING IT
    // =========================================================

    private class MeshParts
    {
        public Vector3 origin;
        public float tile, floorY;
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>() }; // floor, wall, ceiling

        public void Flat(int part, float x0, float x1, float z0, float z1, float y, Vector3 normal)
        {
            Quad(part, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), normal,
                 new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0));
        }

        // A quad facing 'normal' (the winding is flipped if needed). UVs in metres (world), divided by the texture repeat.
        public void Quad(int part, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f)
            {
                (p1, p3) = (p3, p1);
                (uv1, uv3) = (uv3, uv1);
            }
            int i = verts.Count;
            verts.Add(p0 - origin); verts.Add(p1 - origin); verts.Add(p2 - origin); verts.Add(p3 - origin);
            for (int k = 0; k < 4; k++) { normals.Add(normal); }
            uvs.Add(uv0 / tile); uvs.Add(uv1 / tile); uvs.Add(uv2 / tile); uvs.Add(uv3 / tile);
            List<int> t = tris[part];
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
    }

    private const int FloorPart = 0, WallPart = 1, CeilingPart = 2;

    // One straight stretch of the floor plan's outline. 'sign' = which way is inside (+/- along x or z).
    private struct Edge
    {
        public bool vertical; // a line of constant x (else constant z)
        public float line, from, to;
        public int sign;
        public Vector3 Inward => vertical ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign);
        public Vector3 At(float t, float y) => vertical ? new Vector3(line, y, t) : new Vector3(t, y, line);
        public float Length => to - from;
    }

    private static GameObject BuildCorridor(Plan p, Transform root, LoopCorridorSettings s, List<Bounds> built)
    {
        // Open both doorways the way DunGen opens a used one (blockers off, connector objects on)
        p.a.doorway.ProcessDoorwayObjects(true, null);
        p.b.doorway.ProcessDoorwayObjects(true, null);

        int layer = LayerMask.NameToLayer(s.layerName);
        var go = new GameObject($"Loop Corridor ({p.a.tile.name} - {p.b.tile.name})");
        if (layer >= 0) { go.layer = layer; }
        go.transform.SetParent(root, false);
        Vector3 origin = p.a.center;
        go.transform.SetPositionAndRotation(origin, Quaternion.identity);

        float y = p.y, h = p.height, wall = s.wallThickness;
        bool ceiling = !p.openAir;
        var mesh = new MeshParts { origin = origin, tile = Mathf.Max(0.1f, s.metresPerTextureRepeat), floorY = y };

        // The floor plan: the pieces (and the niche) together, cut into cells at every piece edge
        List<Rect> plan = FloorPlan(p);
        List<float> xs = Cuts(plan, true), zs = Cuts(plan, false);
        int nx = xs.Count - 1, nz = zs.Count - 1;
        var inside = new bool[nx, nz];
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                var c = new Vector2((xs[i] + xs[i + 1]) * 0.5f, (zs[j] + zs[j + 1]) * 0.5f);
                foreach (Rect r in plan) { if (r.Contains(c)) { inside[i, j] = true; break; } }
            }
        }

        // Floor and ceiling (one quad per row of cells)
        for (int j = 0; j < nz; j++)
        {
            for (int i = 0; i < nx; i++)
            {
                if (!inside[i, j]) { continue; }
                int k = i;
                while (k + 1 < nx && inside[k + 1, j]) { k++; }
                mesh.Flat(FloorPart, xs[i], xs[k + 1], zs[j], zs[j + 1], y, Vector3.up);
                if (ceiling) { mesh.Flat(CeilingPart, xs[i], xs[k + 1], zs[j], zs[j + 1], y + h, Vector3.down); }
                i = k;
            }
        }
        for (int k = 0; k < p.rects.Count; k++)
        {
            Rect o = Outer(p.rects, k, p.a, p.b, wall);
            Box(go.transform, "Floor", new Vector3(o.center.x, y - wall * 0.5f, o.center.y), new Vector3(o.width, wall, o.height));
            if (ceiling) { Box(go.transform, "Ceiling", new Vector3(o.center.x, y + h + wall * 0.5f, o.center.y), new Vector3(o.width, wall, o.height)); }
            built.Add(ToBounds(o, y - wall, y + h + wall));
        }
        if (p.hasAlcove)
        {
            Rect r = p.alcove;
            Rect o = Rect.MinMaxRect(r.xMin - wall, r.yMin - wall, r.xMax + wall, r.yMax + wall);
            Box(go.transform, "Floor", new Vector3(o.center.x, y - wall * 0.5f, o.center.y), new Vector3(o.width, wall, o.height));
            if (ceiling) { Box(go.transform, "Ceiling", new Vector3(o.center.x, y + h + wall * 0.5f, o.center.y), new Vector3(o.width, wall, o.height)); }
            built.Add(ToBounds(o, y - wall, y + h + wall));
        }

        // Walls round the outline, open where it meets the two doorways
        var torchSpots = new List<(Vector3 pos, Vector3 inward)>();
        foreach (Edge e in Outline(inside, xs, zs))
        {
            Door door = OpensInto(e, p.a) ?? OpensInto(e, p.b);
            if (door == null)
            {
                Wall(mesh, go.transform, e, e.from, e.to, y, y + h, wall);
                TorchSpots(e, y, s, torchSpots);
                continue;
            }
            // Beside the opening (a doorway narrower than the corridor) and above it (a lower lintel)
            float o0 = door.Lat - door.width * 0.5f, o1 = door.Lat + door.width * 0.5f;
            if (e.from < o0 - 0.01f) { Wall(mesh, go.transform, e, e.from, Mathf.Min(o0, e.to), y, y + h, 0.05f); }
            if (e.to > o1 + 0.01f) { Wall(mesh, go.transform, e, Mathf.Max(o1, e.from), e.to, y, y + h, 0.05f); }
            if (h > door.height + 0.02f) { Wall(mesh, go.transform, e, Mathf.Max(e.from, o0), Mathf.Min(e.to, o1), y + door.height, y + h, 0.05f); }
        }

        var m = new Mesh { name = go.name };
        m.SetVertices(mesh.verts);
        m.SetNormals(mesh.normals);
        m.SetUVs(0, mesh.uvs);
        m.subMeshCount = 3;
        for (int i = 0; i < 3; i++) { m.SetTriangles(mesh.tris[i], i); }
        m.RecalculateBounds();
        m.RecalculateTangents();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { p.a.floorMat, p.a.wallMat, p.a.ceilingMat };

        // Torches (their own light, no shadows by default), spread evenly along the walls: each one goes where it is darkest,
        // the wall spot farthest from the torches so far and from the two doorways (the rooms are lit), until every
        // stretch of wall is within about half a spacing of one. Opposite spots are too close to both get one, so they
        // end up staggered from wall to wall.
        if (s.torchPrefab != null && torchSpots.Count > 0)
        {
            float spacing = Mathf.Max(1f, s.torchSpacing);
            int max = Mathf.Max(1, Mathf.RoundToInt(p.length / spacing)); // about one per spacing of route
            var lit = new List<Vector3> { new Vector3(p.a.center.x, y + s.torchHeight, p.a.center.z), new Vector3(p.b.center.x, y + s.torchHeight, p.b.center.z) };
            var taken = new bool[torchSpots.Count];
            for (int placed = 0; placed < max; placed++)
            {
                int best = -1;
                float bestD = 0f;
                for (int i = 0; i < torchSpots.Count; i++)
                {
                    if (taken[i]) { continue; }
                    float d = float.MaxValue;
                    foreach (Vector3 q in lit) { d = Mathf.Min(d, (q - torchSpots[i].pos).sqrMagnitude); }
                    if (d > bestD) { bestD = d; best = i; }
                }
                // Stop once the darkest spot is already near a light (the first torch always goes in)
                if (best < 0 || (placed > 0 && bestD < spacing * spacing * 0.36f)) { break; }
                taken[best] = true;
                var t = torchSpots[best];
                lit.Add(t.pos);
                GameObject torch = Object.Instantiate(s.torchPrefab, t.pos, Quaternion.LookRotation(-t.inward, Vector3.up), go.transform);
                if (!s.torchShadows) { foreach (Light l in torch.GetComponentsInChildren<Light>(true)) { l.shadows = LightShadows.None; } }
            }
        }
        return go;
    }

    private static List<Rect> FloorPlan(Plan p)
    {
        if (!p.hasAlcove) { return p.rects; }
        var plan = new List<Rect>(p.rects) { p.alcove };
        return plan;
    }

    private static List<float> Cuts(List<Rect> rects, bool x)
    {
        var v = new List<float>();
        foreach (Rect r in rects) { v.Add(x ? r.xMin : r.yMin); v.Add(x ? r.xMax : r.yMax); }
        v.Sort();
        var o = new List<float>();
        foreach (float f in v) { if (o.Count == 0 || f - o[o.Count - 1] > 0.001f) { o.Add(f); } }
        return o;
    }

    // The floor plan's outline as straight edges (cell edges with the inside on one side only, joined up)
    private static List<Edge> Outline(bool[,] inside, List<float> xs, List<float> zs)
    {
        var list = new List<Edge>();
        int nx = xs.Count - 1, nz = zs.Count - 1;
        for (int i = 0; i <= nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                bool l = i > 0 && inside[i - 1, j], r = i < nx && inside[i, j];
                if (l != r) { AddEdge(list, new Edge { vertical = true, line = xs[i], sign = r ? 1 : -1, from = zs[j], to = zs[j + 1] }); }
            }
        }
        for (int j = 0; j <= nz; j++)
        {
            for (int i = 0; i < nx; i++)
            {
                bool d = j > 0 && inside[i, j - 1], u = j < nz && inside[i, j];
                if (d != u) { AddEdge(list, new Edge { vertical = false, line = zs[j], sign = u ? 1 : -1, from = xs[i], to = xs[i + 1] }); }
            }
        }
        return list;
    }

    private static void AddEdge(List<Edge> list, Edge e)
    {
        if (list.Count > 0)
        {
            Edge p = list[list.Count - 1];
            if (p.vertical == e.vertical && p.sign == e.sign && Mathf.Abs(p.line - e.line) < 0.001f && Mathf.Abs(p.to - e.from) < 0.001f)
            {
                p.to = e.to;
                list[list.Count - 1] = p;
                return;
            }
        }
        list.Add(e);
    }

    // The doorway this edge of the outline opens into (it lies on the doorway plane, inside facing out of the room)
    private static Door OpensInto(Edge e, Door d)
    {
        if (e.vertical != d.AlongX || Mathf.Abs(e.line - d.Plane) > 0.002f) { return null; }
        if (e.sign != (d.dir < 2 ? 1 : -1)) { return null; }
        float o0 = d.Lat - d.width * 0.5f, o1 = d.Lat + d.width * 0.5f;
        if (e.to < o0 || e.from > o1) { return null; }
        return d;
    }

    // A wall quad (facing into the corridor) plus its collider just outside it
    private static void Wall(MeshParts mesh, Transform parent, Edge e, float from, float to, float ya, float yb, float thick)
    {
        if (to - from < 0.005f || yb - ya < 0.005f) { return; }
        Vector3 n = e.Inward;
        Vector3 p0 = e.At(from, ya), p1 = e.At(to, ya);
        Vector3 up = Vector3.up * (yb - ya);
        float v0 = ya - mesh.floorY, v1 = yb - mesh.floorY;
        mesh.Quad(WallPart, p0, p0 + up, p1 + up, p1, n,
                  new Vector2(from, v0), new Vector2(from, v1), new Vector2(to, v1), new Vector2(to, v0));
        Vector3 size = e.vertical ? new Vector3(thick, yb - ya, to - from) : new Vector3(to - from, yb - ya, thick);
        Box(parent, "Wall", (p0 + p1) * 0.5f + up * 0.5f - n * (thick * 0.5f), size);
    }

    // Candidate torch spots along a wall, about a metre apart (BuildCorridor picks the evenly spread ones)
    private static void TorchSpots(Edge e, float y, LoopCorridorSettings s, List<(Vector3, Vector3)> spots)
    {
        if (e.Length < 1.2f) { return; }
        int count = Mathf.Max(1, Mathf.FloorToInt(e.Length));
        for (int k = 0; k < count; k++)
        {
            float t = e.from + (k + 0.5f) * e.Length / count;
            spots.Add((e.At(t, y + s.torchHeight) + e.Inward * 0.12f, e.Inward));
        }
    }

    // A solid slab (axis aligned, world position)
    private static void Box(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(center, Quaternion.identity);
        BoxCollider c = go.AddComponent<BoxCollider>();
        c.size = size;
    }

    // =========================================================
    // GAMEPLAY: hidden entrances, escape tunnel, stash / ambush
    // =========================================================

    private const float NicheLength = 1.6f, NicheDepth = 0.9f, NicheMargin = 1.5f;

    private static GameObject Pick(GameObject[] list)
    {
        if (list == null) { return null; }
        var ok = new List<GameObject>();
        foreach (GameObject g in list) { if (g != null) { ok.Add(g); } }
        return ok.Count > 0 ? ok[Random.Range(0, ok.Count)] : null;
    }

    // A niche off one side of a long straight piece (away from the doorways and corners), in empty space
    private static bool FindAlcove(Plan p, List<Bounds> built, LoopCorridorSettings s)
    {
        float hw = p.width * 0.5f, wall = s.wallThickness;
        var order = new List<int>();
        for (int k = 0; k + 1 < p.line.Count; k++) { order.Add(k); }
        order.Sort((i, j) => Vector2.Distance(p.line[j], p.line[j + 1]).CompareTo(Vector2.Distance(p.line[i], p.line[i + 1])));
        float[] spots = { 0.5f, 0.3f, 0.7f };
        int firstSide = Random.value < 0.5f ? 1 : -1;
        foreach (int k in order)
        {
            Vector2 a = p.line[k], b = p.line[k + 1];
            float len = Vector2.Distance(a, b);
            if (len < NicheLength + 2f * NicheMargin) { break; } // longest first: the rest are shorter
            Vector2 u = (b - a) / len;
            foreach (float t in spots)
            {
                float at = Mathf.Clamp(len * t, NicheMargin + NicheLength * 0.5f, len - NicheMargin - NicheLength * 0.5f);
                Vector2 c = a + u * at;
                for (int n = 0; n < 2; n++)
                {
                    Vector2 v = new Vector2(-u.y, u.x) * (n == 0 ? firstSide : -firstSide);
                    Rect outer = Span(c - u * (NicheLength * 0.5f + wall) + v * hw, c + u * (NicheLength * 0.5f + wall) + v * (hw + NicheDepth + wall));
                    if (!NicheFits(p, k, outer, built, wall)) { continue; }
                    p.hasAlcove = true;
                    p.alcove = Span(c - u * (NicheLength * 0.5f) + v * (hw - 0.2f), c + u * (NicheLength * 0.5f) + v * (hw + NicheDepth));
                    p.alcoveSpot = c + v * (hw + NicheDepth * 0.5f);
                    p.alcoveIn = v;
                    p.alcoveAlong = u;
                    return true;
                }
            }
        }
        return false;
    }

    private static Rect Span(Vector2 p, Vector2 q) =>
        Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y));

    private static bool NicheFits(Plan p, int piece, Rect outer, List<Bounds> built, float wall)
    {
        Grid g = p.grid;
        Bounds box = ToBounds(outer, p.y - wall, p.y + p.height + wall);
        foreach (int r in g.nearRooms) { if (Overlap(box, g.rooms[r])) { return false; } }
        foreach (Bounds o in built) { if (Overlap(box, o)) { return false; } }
        // Clear of the corridor's other pieces (a U-turn running alongside)
        for (int k = 0; k < p.rects.Count; k++)
        {
            if (k == piece) { continue; }
            Rect r = p.rects[k];
            if (Rect.MinMaxRect(r.xMin - wall, r.yMin - wall, r.xMax + wall, r.yMax + wall).Overlaps(outer)) { return false; }
        }
        float lo = p.y + 0.15f, hi = p.y + p.height + wall;
        return !Physics.CheckBox(new Vector3(outer.center.x, (lo + hi) * 0.5f, outer.center.y),
                                 new Vector3(outer.width * 0.5f - 0.02f, (hi - lo) * 0.5f, outer.height * 0.5f - 0.02f),
                                 Quaternion.identity, EnvMask, QueryTriggerInteraction.Ignore);
    }

    private static void Dress(Plan p, GameObject corridor, Transform root, LoopCorridorSettings s, GameObject ambusher)
    {
        if (s.keepLargeEnemiesOut) { KeepLargeEnemiesOut(corridor); }
        if (s.hiddenEntrances)
        {
            CrackedWall(p.a, root, s);
            CrackedWall(p.b, root, s);
        }

        LoopTunnel tunnel = corridor.AddComponent<LoopTunnel>();
        List<Rect> plan = FloorPlan(p);
        tunnel.volumes = new Bounds[plan.Count];
        for (int i = 0; i < plan.Count; i++) { tunnel.volumes[i] = ToBounds(plan[i], p.y - 0.3f, p.y + p.height); }
        tunnel.doorA = p.a.center;
        tunnel.doorB = p.b.center;
        tunnel.escape = s.escapeTunnels;
        tunnel.loseTrailDelay = s.loseTrailDelay;

        if (ambusher != null)
        {
            // Halfway along the longest straight piece, facing doorway A
            int best = 0;
            float bestLen = -1f;
            for (int k = 0; k + 1 < p.line.Count; k++)
            {
                float l = Vector2.Distance(p.line[k], p.line[k + 1]);
                if (l > bestLen) { bestLen = l; best = k; }
            }
            Vector2 m = (p.line[best] + p.line[best + 1]) * 0.5f;
            Vector2 back = (p.line[best] - p.line[best + 1]).normalized;
            tunnel.ambushPrefab = ambusher;
            tunnel.ambushSpot = new Vector3(m.x, p.y + 0.05f, m.y);
            tunnel.ambushFacing = new Vector3(back.x, 0f, back.y);
        }
        if (p.hasAlcove) { Stash(p, corridor.transform, s); }
    }

    // Only Humanoid-sized enemies fit: the corridor is not walkable on any other agent type's NavMesh (the Brute's)
    private static FieldInfo affectedAgentsField;
    private static void KeepLargeEnemiesOut(GameObject corridor)
    {
        var agents = new List<int>();
        for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
        {
            int id = NavMesh.GetSettingsByIndex(i).agentTypeID;
            if (id != 0) { agents.Add(id); } // 0 = Humanoid
        }
        if (agents.Count == 0) { return; }
        if (affectedAgentsField == null) { affectedAgentsField = typeof(NavMeshModifier).GetField("m_AffectedAgents", BindingFlags.NonPublic | BindingFlags.Instance); }
        if (affectedAgentsField == null) { return; }
        NavMeshModifier mod = corridor.AddComponent<NavMeshModifier>();
        affectedAgentsField.SetValue(mod, agents);
        mod.overrideArea = true;
        mod.area = 1; // Not Walkable
    }

    // A section of the room's wall that seals the doorway, with cracks on both faces. Broken like a wooden door.
    private static void CrackedWall(Door d, Transform parent, LoopCorridorSettings s)
    {
        Vector3 f = new Vector3(d.Out.x, 0f, d.Out.y);
        Vector3 side = new Vector3(-f.z, 0f, f.x);

        // The room's wall face beside the opening: the slab fills the wall's thickness, its room face just behind that face
        float face = -0.15f;
        bool found = false;
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 from = d.center - f * 1.2f + side * (k * (d.width * 0.5f + 0.35f)) + Vector3.up;
            if (!Physics.Raycast(from, f, out RaycastHit hit, 1.8f, EnvMask, QueryTriggerInteraction.Ignore)) { continue; }
            float at = Vector3.Dot(hit.point - d.center, f);
            if (at > -0.7f && at < 0f && (!found || at > face)) { face = at; found = true; }
        }
        float near = Mathf.Min(face + 0.01f, -0.05f), far = 0.03f; // a little proud of the corridor's end wall
        float w = d.width + 0.04f, h = d.height + 0.02f, thick = far - near;
        Material mat = d.wallMat != null ? d.wallMat : s.fallbackMaterial;

        var go = new GameObject("Cracked Wall");
        int layer = LayerMask.NameToLayer("Destructable");
        if (layer >= 0) { go.layer = layer; }
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(d.center + f * ((near + far) * 0.5f) + Vector3.up * (h * 0.5f), Quaternion.LookRotation(f, Vector3.up));
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(new Vector3(w, h, thick), s.metresPerTextureRepeat);
        MeshRenderer slab = go.AddComponent<MeshRenderer>();
        slab.sharedMaterial = mat;
        Shade(slab, mat, s.crackedWallShade); // a darker patch the shape of the doorway: the wall was filled in here
        go.AddComponent<BoxCollider>().size = new Vector3(w, h, thick);
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = true; // the pieces copy it

        Fracture fr = go.AddComponent<Fracture>();
        if (s.breakSettingsFrom != null) { JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(s.breakSettingsFrom), fr); }
        fr.callbackOptions = new CallbackOptions(); // not the source's listeners
        if (fr.fractureOptions == null) { fr.fractureOptions = new FractureOptions(); }
        if (fr.triggerOptions == null) { fr.triggerOptions = new TriggerOptions(); }
        if (fr.refractureOptions == null) { fr.refractureOptions = new RefractureOptions(); }
        fr.fractureOptions.insideMaterial = mat;
        fr.fractureOptions.asynchronous = false;
        fr.triggerOptions.triggerType = TriggerType.Collision;
        fr.collisionDamageMultiplier = 0f; // only blows break it, not flying debris
        fr.isCanBeDamage = true;
        fr.maxHealth = s.crackedWallHealth;
        fr.currentHealth = s.crackedWallHealth;
        fr.currentRefractureCount = 0;

        go.AddComponent<HiddenPassageWall>().breakSound = s.breakSound;

        // Not in the bake; cuts the NavMesh until it's broken (then enemies can follow through)
        go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        NavMeshObstacle ob = go.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.size = new Vector3(w, h, thick + 0.1f);
        ob.carving = true;
        ob.carveOnlyStationary = true;

        if (s.crackMaterial != null)
        {
            int variant = Random.Range(0, 2);
            bool flip = Random.value < 0.5f;
            Decal(go.transform, "Cracks (room side)", -thick * 0.5f - 0.01f, -1f, w - 0.06f, h - 0.04f, s.crackMaterial, variant, flip);
            Decal(go.transform, "Cracks (tunnel side)", thick * 0.5f + 0.01f, 1f, w - 0.06f, h - 0.04f, s.crackMaterial, variant, !flip);
        }

        // Bits of stone that have fallen out of it, on the room's floor (kept when the wall breaks)
        if (s.rubblePieces > 0)
        {
            var rubble = new GameObject("Rubble"); // Default layer, no colliders: not in the NavMesh bake, nothing to trip on
            rubble.transform.SetParent(parent, false);
            for (int i = 0; i < s.rubblePieces; i++)
            {
                float size = Random.Range(0.05f, 0.14f);
                Vector3 at = d.center + f * (near - Random.Range(0.04f, 0.4f)) + side * (Random.Range(-0.5f, 0.5f) * w * 0.9f);
                var chunk = new GameObject("Chunk");
                chunk.transform.SetParent(rubble.transform, false);
                chunk.transform.SetPositionAndRotation(at + Vector3.up * (size * 0.35f),
                    Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f)));
                chunk.AddComponent<MeshFilter>().sharedMesh = BoxMesh(new Vector3(size, size * Random.Range(0.6f, 1f), size * Random.Range(0.7f, 1.2f)), s.metresPerTextureRepeat);
                MeshRenderer cr = chunk.AddComponent<MeshRenderer>();
                cr.sharedMaterial = mat;
                cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Shade(cr, mat, s.crackedWallShade * 0.9f);
            }
        }
    }

    // Darken a renderer without a new material (a property block over the material's own colour)
    private static void Shade(Renderer r, Material mat, float shade)
    {
        if (mat == null || shade >= 0.999f) { return; }
        string prop = mat.HasProperty("_BaseColor") ? "_BaseColor" : mat.HasProperty("_Color") ? "_Color" : null;
        if (prop == null) { return; }
        Color c = mat.GetColor(prop);
        var block = new MaterialPropertyBlock();
        block.SetColor(prop, new Color(c.r * shade, c.g * shade, c.b * shade * 0.95f, c.a));
        r.SetPropertyBlock(block);
    }

    // A closed box (centred), UVs in metres: the room's wall texture repeats on it like on the walls
    private static Mesh BoxMesh(Vector3 size, float tile)
    {
        tile = Mathf.Max(0.1f, tile);
        Vector3 e = size * 0.5f;
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        void Face(Vector3 n, Vector3 a, Vector3 b, float ha, float hb, float hn)
        {
            int i = verts.Count;
            Vector3 c = n * hn;
            Vector3[] q = { c - a * ha - b * hb, c - a * ha + b * hb, c + a * ha + b * hb, c + a * ha - b * hb };
            foreach (Vector3 v in q)
            {
                verts.Add(v);
                norms.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(v, a) + ha, Vector3.Dot(v, b) + hb) / tile);
            }
            if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), n) > 0f) { tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            else { tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); }
        }
        Face(Vector3.forward, Vector3.right, Vector3.up, e.x, e.y, e.z);
        Face(Vector3.back, Vector3.right, Vector3.up, e.x, e.y, e.z);
        Face(Vector3.right, Vector3.forward, Vector3.up, e.z, e.y, e.x);
        Face(Vector3.left, Vector3.forward, Vector3.up, e.z, e.y, e.x);
        Face(Vector3.up, Vector3.right, Vector3.forward, e.x, e.z, e.y);
        Face(Vector3.down, Vector3.right, Vector3.forward, e.x, e.z, e.y);
        var m = new Mesh { name = "Cracked Wall" };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    // The cracks: a quad just off one face (local z), facing +z or -z. The texture holds two variants side by side.
    private static void Decal(Transform parent, string name, float z, float facing, float w, float h, Material mat, int variant, bool flip)
    {
        var go = new GameObject(name); // Default layer: not in the NavMesh bake, not hit by anything (no collider)
        go.transform.SetParent(parent, false);
        float x = w * 0.5f, y = h * 0.5f;
        Vector3 n = new Vector3(0f, 0f, facing);
        float u0 = variant * 0.5f, u1 = u0 + 0.5f;
        if (flip) { (u0, u1) = (u1, u0); }
        var m = new Mesh { name = name };
        m.vertices = new[] { new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, -y, z) };
        m.normals = new[] { n, n, n, n };
        m.uv = new[] { new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f) };
        m.triangles = facing < 0f ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        m.RecalculateTangents();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // The stash in the niche (plus sometimes an item box beside it)
    private static void Stash(Plan p, Transform parent, LoopCorridorSettings s)
    {
        Vector3 spot = new Vector3(p.alcoveSpot.x, p.y, p.alcoveSpot.y);
        Vector3 into = new Vector3(p.alcoveIn.x, 0f, p.alcoveIn.y);
        Vector3 along = new Vector3(p.alcoveAlong.x, 0f, p.alcoveAlong.y);
        Quaternion facing = Quaternion.LookRotation(-into, Vector3.up); // front towards the corridor
        GameObject item = Random.value < s.stashItemChance ? Pick(s.stashItemBoxes) : null;
        Vector3 at = spot - along * (item != null ? 0.35f : 0f);

        GameObject box = s.stashPrefab != null
            ? Object.Instantiate(s.stashPrefab, at, facing, parent)
            : DefaultStash(at, facing, parent, p.a.wallMat != null ? p.a.wallMat : s.fallbackMaterial);
        SitOnFloor(box, p.y);
        TunnelStash stash = box.GetComponentInChildren<TunnelStash>();
        if (stash == null) { stash = box.AddComponent<TunnelStash>(); }
        stash.emeralds = Random.Range(Mathf.Min(s.stashEmeralds.x, s.stashEmeralds.y), Mathf.Max(s.stashEmeralds.x, s.stashEmeralds.y) + 1);
        stash.coins = Random.Range(Mathf.Min(s.stashCoins.x, s.stashCoins.y), Mathf.Max(s.stashCoins.x, s.stashCoins.y) + 1);
        stash.key = Random.value < s.stashKeyChance ? s.stashKey : null;

        if (item != null) { SitOnFloor(Object.Instantiate(item, spot + along * 0.4f, facing, parent), p.y); }
    }

    private static GameObject DefaultStash(Vector3 at, Quaternion facing, Transform parent, Material mat)
    {
        var root = new GameObject("Tunnel Stash");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(at, facing);
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Box";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.17f, 0f);
        body.transform.localScale = new Vector3(0.6f, 0.34f, 0.42f);
        GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lid.name = "Lid";
        lid.transform.SetParent(root.transform, false);
        lid.transform.localPosition = new Vector3(0f, 0.38f, 0f);
        lid.transform.localScale = new Vector3(0.64f, 0.08f, 0.46f);
        Object.DestroyImmediate(lid.GetComponent<Collider>());
        if (mat != null) { body.GetComponent<Renderer>().sharedMaterial = mat; lid.GetComponent<Renderer>().sharedMaterial = mat; }
        root.AddComponent<TunnelStash>().SetLid(lid.transform);
        return root;
    }

    // Lift (or lower) an object so the bottom of its meshes is on the floor
    private static void SitOnFloor(GameObject go, float y)
    {
        MeshRenderer[] rs = go.GetComponentsInChildren<MeshRenderer>();
        if (rs.Length == 0) { return; }
        Bounds b = rs[0].bounds;
        foreach (MeshRenderer r in rs) { b.Encapsulate(r.bounds); }
        go.transform.position += Vector3.up * (y - b.min.y);
    }
}
