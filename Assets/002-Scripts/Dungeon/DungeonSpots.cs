using System.Collections.Generic;
using DunGen;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Finds a free spot on a room's floor: on the NavMesh, inside the room, with nothing standing there (furniture,
/// walls) and reachable on foot from where the player walks into the room. Used for things placed after a floor
/// is built. NavMesh is sampled from floor level: from the middle of a room the nearest NavMesh can be its roof.
/// Reachability is checked per room, from its doorways: the doors between rooms (breakable, on the Destructable
/// layer) cut the NavMesh, so a path from the start of the floor never gets past the first door.
/// </summary>
public static class DungeonSpots
{
    /// <summary>Why spots were refused (for the logs).</summary>
    public class Diag
    {
        public int rooms, found, noEntry, points, noNav, outside, moved, blocked, unreachable;
        public override string ToString() =>
            $"{found}/{rooms} rooms ok (no walkable doorway {noEntry}); points {points}: no navmesh {noNav}, outside {outside}, snapped away {moved}, blocked {blocked}, unreachable {unreachable}";
    }

    // Environment layers that count as "something is standing there"
    private static int BlockMask => LayerMask.GetMask("Default", "Obstacle", "Destructable");

    private static NavMeshPath Path => pathCache ??= new NavMeshPath();
    private static NavMeshPath pathCache;

    // The player's NavMesh (Humanoid), so the Brute's bigger mesh never mixes in
    private static NavMeshQueryFilter Filter
    {
        get
        {
            var f = new NavMeshQueryFilter { areaMask = NavMesh.AllAreas };
            if (NavMesh.GetSettingsCount() > 0) { f.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID; }
            return f;
        }
    }

    /// <summary>Where reachability is measured from: the player's start point, or the start room's floor.</summary>
    public static bool StartPoint(Dungeon dungeon, out Vector3 start)
    {
        start = Vector3.zero;
        NavMeshQueryFilter filter = Filter;
        RoguelikeManager mgr = RoguelikeManager.instance;
        if (mgr != null && mgr.PlayerStart != null &&
            NavMesh.SamplePosition(mgr.PlayerStart.position, out NavMeshHit ph, 3f, filter))
        {
            start = ph.position;
            return true;
        }
        if (dungeon == null || dungeon.MainPathTiles.Count == 0) { return false; }
        return FindFloorSpot(dungeon.MainPathTiles[0], Vector3.zero, false, 0.3f, out start);
    }

    /// <summary>
    /// A free floor spot in the tile, as near its centre as possible. clearRadius = how much room it needs around it.
    /// checkReachable: the spot must be reachable on foot from one of the room's doorways (or from start, if start
    /// is in this room).
    /// </summary>
    public static bool FindFloorSpot(Tile tile, Vector3 start, bool checkReachable, float clearRadius, out Vector3 spot, Diag diag = null)
    {
        spot = Vector3.zero;
        if (tile == null) { return false; }
        if (diag != null) { diag.rooms++; }
        Bounds b = tile.Bounds;
        Vector3 c = b.center;
        NavMeshQueryFilter filter = Filter;

        List<Vector3> entries = null;
        if (checkReachable)
        {
            entries = Entries(tile, filter);
            if (b.Contains(start)) { entries.Insert(0, start); }
            if (entries.Count == 0) { if (diag != null) { diag.noEntry++; } return false; }
        }

        // Grid of candidate points over the room (half a metre apart), nearest the centre first
        const float step = 0.5f;
        var points = new List<Vector2>();
        int nx = Mathf.FloorToInt(Mathf.Max(0f, b.extents.x - 0.5f) / step), nz = Mathf.FloorToInt(Mathf.Max(0f, b.extents.z - 0.5f) / step);
        for (int i = -nx; i <= nx; i++)
        {
            for (int j = -nz; j <= nz; j++) { points.Add(new Vector2(c.x + i * step, c.z + j * step)); }
        }
        var c2 = new Vector2(c.x, c.z);
        points.Sort((p, q) => (p - c2).sqrMagnitude.CompareTo((q - c2).sqrMagnitude));

        Bounds inside = b;
        inside.Expand(new Vector3(-0.5f, 0.5f, -0.5f));
        float floorProbe = b.min.y + 0.6f; // floor level (the bounds' bottom is the floor slab)
        Vector3 half = new Vector3(clearRadius, 0.7f, clearRadius);
        int tested = 0;
        foreach (Vector2 p in points)
        {
            if (diag != null) { diag.points++; }
            if (!NavMesh.SamplePosition(new Vector3(p.x, floorProbe, p.y), out NavMeshHit hit, 1.6f, filter)) { if (diag != null) { diag.noNav++; } continue; }
            Vector3 q = hit.position;
            if (!inside.Contains(q)) { if (diag != null) { diag.outside++; } continue; }
            if (new Vector2(q.x - p.x, q.z - p.y).sqrMagnitude > 0.35f * 0.35f) { if (diag != null) { diag.moved++; } continue; } // snapped elsewhere

            // Nothing standing here, up to head height (the floor itself is below the box)
            if (Physics.CheckBox(q + Vector3.up * 0.95f, half, Quaternion.identity, BlockMask, QueryTriggerInteraction.Ignore)) { if (diag != null) { diag.blocked++; } continue; }

            // Reachable on foot (not on top of a shelf, not on a separate NavMesh island like a ledge)
            if (checkReachable)
            {
                if (++tested > 60) { break; }
                if (!Reachable(entries, q, filter)) { if (diag != null) { diag.unreachable++; } continue; }
            }

            // The NavMesh sits a little above / below the real floor: snap to the floor itself
            if (Physics.Raycast(q + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 1.5f, BlockMask, QueryTriggerInteraction.Ignore))
            {
                q.y = floor.point.y;
            }
            spot = q;
            if (diag != null) { diag.found++; }
            return true;
        }
        return false;
    }

    // Just inside each doorway the room is entered by, on its NavMesh
    private static List<Vector3> Entries(Tile tile, NavMeshQueryFilter filter)
    {
        var list = new List<Vector3>();
        foreach (Doorway d in tile.UsedDoorways)
        {
            if (d == null) { continue; }
            Vector3 f = d.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.01f) { continue; }
            f.Normalize(); // a doorway faces out of its room
            if (NavMesh.SamplePosition(d.transform.position - f * 0.7f + Vector3.up * 0.3f, out NavMeshHit h, 0.8f, filter)) { list.Add(h.position); }
        }
        return list;
    }

    private static bool Reachable(List<Vector3> from, Vector3 to, NavMeshQueryFilter filter)
    {
        foreach (Vector3 e in from)
        {
            if (NavMesh.CalculatePath(e, to, filter, Path) && Path.status == NavMeshPathStatus.PathComplete) { return true; }
        }
        return false;
    }

    /// <summary>Shops, shrines, treasure / challenge rooms, the boss room, the exit and the start.</summary>
    public static bool IsSpecialRoom(Tile t)
    {
        if (t == null) { return true; }
        if (t.GetComponentInChildren<ShopKeeper>(true) != null) { return true; }
        if (t.GetComponentInChildren<ShrineRoom>(true) != null) { return true; }
        if (t.GetComponentInChildren<ChallengeRoom>(true) != null) { return true; }
        if (t.GetComponentInChildren<TreasureChest>(true) != null) { return true; }
        if (t.GetComponentInChildren<BossRoomTrigger>(true) != null) { return true; }
        if (t.GetComponentInChildren<LastRoomTrigger>(true) != null) { return true; }
        if (t.GetComponentInChildren<RouteExit>(true) != null) { return true; } // exit rooms (normal and route)
        string n = t.name;
        foreach (string k in new[] { "Treasure", "Shop", "Shrine", "Challenge", "Boss", "(End)", "(Start)" })
        {
            if (n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
        }
        return false;
    }
}
