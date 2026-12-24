using System.Collections.Generic;
using DunGen;
using UnityEngine;

/// <summary>
/// The run everybody plays together: all PCs build the same floor from the same number, go down together, and the run
/// ends for all. The host decides; RoguelikeManager still does the actual building and going down.
/// </summary>
public static class CoopRun
{
    /// <summary>Counts every floor that is built (1-255, 0 = none yet). Messages about a floor carry it.</summary>
    public static byte Floor { get; private set; }
    /// <summary>The number this floor is built from.</summary>
    public static int Seed { get; private set; }
    /// <summary>The floor stands on this PC and what happened meanwhile has been caught up with.</summary>
    public static bool Ready { get; private set; }
    /// <summary>Won, lost or broken off: on the way back to the menu.</summary>
    public static bool IsOver { get; private set; }
    /// <summary>The run ended because everybody is down, or the host is gone: GameOver shows it.</summary>
    public static bool IsLost { get; private set; }
    /// <summary>Why it was broken off ("" = everybody went down).</summary>
    public static string EndText { get; private set; } = "";
    /// <summary>GameOver waits for the whole party instead of this player's health.</summary>
    public static bool HandlesGameOver => Coop.Online || IsLost;
    /// <summary>The party is on its way down.</summary>
    public static bool Leaving { get; private set; }

    private const int Tries = 3;

    private static int readyFrame, tries;
    private static bool compared;
    private static int floorIndex;

    // Somebody waits at the exit
    private static int exitBy = -1;
    private static bool exitHasDoor;
    private static Vector3 exitAt;
    private static float exitUntil, allDownSince;

    public static bool IsLater(byte floor)
    {
        int ahead = (floor - Floor) & 255;
        return ahead != 0 && ahead < 128;
    }

    public static void Register()
    {
        CoopNet.On(CoopMsg.FloorWanted, false, (from, r) => Wanted(from, r.ReadInt32()));
        CoopNet.On(CoopMsg.BeginFloor, false, (from, r) => Build(r.ReadByte(), r.ReadInt32(), r.ReadInt32()));
        CoopNet.On(CoopMsg.FloorBuilt, false, (from, r) => Built(from, r.ReadByte(), r.ReadInt32()));
        CoopNet.On(CoopMsg.ExitAsk, true, (from, r) => OnExitAsk(from, r.ReadBoolean(), r.V3()));
        CoopNet.On(CoopMsg.ExitWait, true, (from, r) => ShowExitWait(r.ReadByte(), r.ReadSingle()));
        CoopNet.On(CoopMsg.ExitGo, true, (from, r) => Go(r.ReadBoolean(), r.V3(), r.ReadInt32()));
        CoopNet.On(CoopMsg.RunOver, false, (from, r) => Lose(""));
        RoguelikeManager.OnDungeonReady -= OnDungeonReady;
        RoguelikeManager.OnDungeonReady += OnDungeonReady;
    }

    /// <summary>The host pressed start: the scene is loading.</summary>
    public static void Starting()
    {
        Floor = 0;
        Seed = 0;
        Ready = IsOver = IsLost = Leaving = false;
        EndText = "";
        readyFrame = tries = 0;
        exitBy = -1;
        allDownSince = 0f;
        CoopEnemies.Clear();
        CoopWorld.Clear();
        CoopPlayers.Clear();
    }

    /// <summary>The connection is gone. In the middle of a run that is the end of it.</summary>
    public static void Stopped(bool inRun, string why)
    {
        CoopPlayers.Clear();
        if (!inRun || IsOver) { IsLost = false; return; }
        IsOver = true;
        IsLost = why != "";
        EndText = why;
        Ready = false;
        CoopHud.HideAll();
    }

    /// <summary>The last floor is cleared.</summary>
    public static void Win() { if (Coop.Online) { IsOver = true; } }

    /// <summary>The main menu is back: the next run may be one alone.</summary>
    public static void BackInMenu()
    {
        IsLost = false;
        CoopCatalog.Forget();
    }

    private static void Lose(string why)
    {
        if (IsOver) { return; }
        IsOver = IsLost = true;
        EndText = why;
    }

    // =========================================================
    // THE SAME FLOOR EVERYWHERE
    // =========================================================

    /// <summary>This PC can build floor number index now (the scene is loaded, or the old floor is cleared away).</summary>
    public static void WantFloor(int index) => CoopNet.ToHost(CoopMsg.FloorWanted, w => w.Write(index));

    private static void Wanted(int from, int index)
    {
        CoopSession.Player p = CoopSession.Find(from);
        if (p != null) { p.floorWanted = index; }
    }

    private static void BeginFloor(int index)
    {
        byte next = Floor == 255 ? (byte)1 : (byte)(Floor + 1);
        int seed = new System.Random().Next(1, int.MaxValue);
        CoopNet.ToAll(CoopMsg.BeginFloor, w => { w.Write(next); w.Write(index); w.Write(seed); });
        Build(next, index, seed);
    }

    private static void Build(byte floor, int index, int seed)
    {
        if (RoguelikeManager.instance == null || IsOver) { return; }
        CoopCatalog.Load(); // the loading screen is still up
        Floor = floor;
        Seed = seed;
        floorIndex = index;
        Ready = Leaving = compared = false;
        readyFrame = 0;
        exitBy = -1;
        allDownSince = 0f;
        CoopHud.HideExit();
        CoopEnemies.Clear();
        CoopWorld.Clear();
        RoguelikeManager.instance.CoopBuildFloor(index, seed);
    }

    private static void OnDungeonReady()
    {
        if (!Coop.Online) { return; }
        readyFrame = Time.frameCount + 3; // everything on the floor has had its Start by then
        CoopEnemies.TakeOverPlaced();
        CoopWorld.FloorReady(); // exactly where everything was put, before anything falls or moves
    }

    // The rooms, where they are and where the route exits lead
    private static int Checksum()
    {
        int sum = 17;
        RoguelikeManager mgr = RoguelikeManager.instance;
        Dungeon dungeon = mgr != null && mgr.DungeonRuntime != null ? mgr.DungeonRuntime.Generator.CurrentDungeon : null;
        if (dungeon == null) { return 0; }
        unchecked
        {
            foreach (Tile t in dungeon.AllTiles)
            {
                sum = sum * 31 + CoopRandom.Hash(t.name);
                sum = sum * 31 + CoopRandom.Hash(t.transform.position);
                sum = sum * 31 + Mathf.RoundToInt(t.transform.eulerAngles.y);
            }
            foreach (RouteExit door in dungeon.GetComponentsInChildren<RouteExit>(true)) { sum = sum * 31 + CoopRandom.Hash(door.Route != null ? door.Route.title : "-"); }
        }
        return sum * 31 + LoopCorridors.LastLoopCount;
    }

    private static void Built(int from, byte floor, int sum)
    {
        CoopSession.Player p = CoopSession.Find(from);
        if (p == null) { return; }
        p.builtFloor = floor;
        p.built = sum;
    }

    // Host: did everybody get the same rooms? If not, once more with another number.
    private static void Compare()
    {
        if (compared || Floor == 0) { return; }
        foreach (CoopSession.Player p in CoopSession.Players) { if (p.builtFloor != Floor) { return; } }
        compared = true;
        int mine = CoopSession.Players[0].built;
        CoopSession.Player other = CoopSession.Players.Find(p => p.built != mine);
        if (other == null) { tries = 0; Debug.Log($"[Co-op] Floor {floorIndex + 1}: the same on all {CoopSession.Players.Count} PCs"); return; }
        Debug.LogWarning($"[Co-op] Floor {floorIndex + 1} came out differently for {other.name}");
        if (++tries < Tries) { BeginFloor(floorIndex); } else { tries = 0; }
    }

    // =========================================================
    // GOING DOWN TOGETHER
    // =========================================================

    /// <summary>The local player opens the exit (door = null: a last room without a door).</summary>
    public static void AskExit(RouteExit door)
    {
        if (Leaving || IsOver || !Ready) { return; }
        CoopNet.ToHost(CoopMsg.ExitAsk, w => { w.Write(door != null); w.V3(door != null ? door.transform.position : Vector3.zero); });
    }

    private static void OnExitAsk(int from, bool hasDoor, Vector3 door)
    {
        if (!Coop.IsHost || Leaving || IsOver || exitBy >= 0) { return; }
        exitBy = from;
        exitHasDoor = hasDoor;
        exitAt = hasDoor ? door : Players.PositionOf(from);
        if (AllAtExit()) { SendGo(-1); return; }
        float seconds = CoopSettings.Load().exitCountdown;
        exitUntil = Time.time + seconds;
        CoopNet.ToAll(CoopMsg.ExitWait, w => { w.Write((byte)from); w.Write(seconds); });
        ShowExitWait(from, seconds);
    }

    private static bool AllAtExit()
    {
        float radius = CoopSettings.Load().exitRadius;
        foreach (CoopSession.Player p in CoopSession.Players)
        {
            if (!Players.IsDown(p.id) && Vector3.Distance(Players.PositionOf(p.id), exitAt) > radius) { return false; }
        }
        return true;
    }

    private static void TickExit()
    {
        if (exitBy < 0 || Leaving) { return; }
        bool given = Players.IsDown(exitBy) || Vector3.Distance(Players.PositionOf(exitBy), exitAt) > CoopSettings.Load().exitRadius;
        if (given || CoopSession.Find(exitBy) == null)
        {
            exitBy = -1;
            CoopNet.ToAll(CoopMsg.ExitWait, w => { w.Write((byte)255); w.Write(0f); });
            ShowExitWait(255, 0f);
            return;
        }
        if (AllAtExit() || Time.time >= exitUntil) { SendGo(-1); }
    }

    private static void ShowExitWait(int by, float seconds)
    {
        if (by == 255) { CoopHud.HideExit(); } else { CoopHud.ShowExit(by, seconds); }
    }

    /// <summary>Host only (dev shortcut): everybody to this floor.</summary>
    public static bool SkipTo(int index)
    {
        if (!Coop.IsHost || Leaving || !Ready || IsOver) { return false; }
        exitHasDoor = false;
        SendGo(index);
        return true;
    }

    private static void SendGo(int skipTo)
    {
        bool hasDoor = exitHasDoor && skipTo < 0;
        Vector3 at = exitAt;
        CoopNet.ToAll(CoopMsg.ExitGo, w => { w.Write(hasDoor); w.V3(at); w.Write(skipTo); });
        Go(hasDoor, at, skipTo);
    }

    private static void Go(bool hasDoor, Vector3 at, int skipTo)
    {
        if (Leaving || IsOver || RoguelikeManager.instance == null) { return; }
        Leaving = true;
        exitBy = -1;
        CoopHud.HideExit();
        RouteExit door = null;
        if (hasDoor)
        {
            float best = 1f;
            foreach (RouteExit e in Object.FindObjectsByType<RouteExit>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(e.transform.position, at);
                if (d < best) { best = d; door = e; }
            }
        }
        RoguelikeManager.instance.CoopLeaveFloor(door, skipTo);
    }

    // =========================================================
    // EVERY FRAME / SOMEBODY LEFT
    // =========================================================

    public static void Tick()
    {
        CoopHud.Tick();
        if (!Ready && readyFrame > 0 && Time.frameCount >= readyFrame)
        {
            readyFrame = 0;
            Ready = true;
            CoopWorld.FloorReady();
            CoopPlayers.FloorReady();
            CoopNet.FlushWaiting();
            int sum = Checksum();
            byte floor = Floor;
            CoopNet.ToHost(CoopMsg.FloorBuilt, w => { w.Write(floor); w.Write(sum); });
        }
        if (!CoopSession.IsHost || IsOver) { return; }

        List<CoopSession.Player> party = CoopSession.Players;
        int index = party.Count > 0 ? party[0].floorWanted : -1;
        if (index >= 0 && party.TrueForAll(p => p.floorWanted == index))
        {
            foreach (CoopSession.Player p in party) { p.floorWanted = -1; }
            tries = 0;
            BeginFloor(index);
            return;
        }

        Compare();
        if (!Ready || Leaving) { return; }
        TickExit();

        // Nobody left standing
        bool allDown = party.TrueForAll(p => Players.IsDown(p.id));
        allDownSince = !allDown ? 0f : allDownSince > 0f ? allDownSince : Time.time;
        if (allDown && Time.time - allDownSince > 1.2f)
        {
            CoopNet.ToAll(CoopMsg.RunOver);
            Lose("");
        }
    }

    public static void PlayerLeft(int id) => CoopPlayers.Remove(id);
}
