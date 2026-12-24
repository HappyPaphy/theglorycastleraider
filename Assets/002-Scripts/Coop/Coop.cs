using UnityEngine;

/// <summary>
/// The questions the game's own scripts ask. Playing alone everything here says "no" and nothing changes.
/// Each PC keeps its own normal player; the others are shown as CoopAvatars. The host's PC runs the enemies.
/// </summary>
public static class Coop
{
    /// <summary>The layer of the other players (unused by the rest of the game).</summary>
    public const int AvatarLayer = 16;
    public const int AvatarMask = 1 << AvatarLayer;

    /// <summary>A co-op run is on.</summary>
    public static bool Online => CoopSession.State == CoopSession.Phase.Run;
    public static bool IsHost => Online && CoopSession.IsHost;
    /// <summary>In a co-op run on somebody else's PC: enemies, doors and drops are decided there.</summary>
    public static bool IsClient => Online && !CoopSession.IsHost;
    public static int PlayerCount => Online ? Mathf.Max(1, CoopSession.Players.Count) : 1;

    /// <summary>Menus and slow motion: time never stops for the others, so it isn't touched in a co-op run.</summary>
    public static void SetTimeScale(float scale) => Time.timeScale = Online ? 1f : scale;

    // ---------- Harder with more players ----------

    public static float HealthFactor => PlayerCount <= 1 ? 1f : 1f + CoopSettings.Load().extraHealth * (PlayerCount - 1);

    /// <summary>How many enemies a room gets that has this many alone.</summary>
    public static int EnemyCount(int alone)
    {
        if (PlayerCount <= 1 || alone <= 0) { return alone; }
        float many = alone * (1f + CoopSettings.Load().extraEnemies * (PlayerCount - 1));
        int whole = Mathf.FloorToInt(many);
        return whole + (Random.value < many - whole ? 1 : 0);
    }
}

/// <summary>
/// The same dice on every PC: inside using (new CoopRandom(...)) Unity's Random gives the same numbers for the same
/// floor and place. Alone it does nothing.
/// </summary>
public readonly struct CoopRandom : System.IDisposable
{
    private readonly bool on;
    private readonly Random.State before;

    public CoopRandom(string what) : this(Hash(what)) { }
    public CoopRandom(string what, Vector3 where) : this(Hash(what) * 31 + Hash(where)) { }

    private CoopRandom(int key)
    {
        on = Coop.Online;
        before = Random.state;
        if (on) { Random.InitState(CoopRun.Seed * 486187739 + key); }
    }

    public void Dispose() { if (on) { Random.state = before; } }

    public static int Hash(string text)
    {
        int h = 5381;
        unchecked { foreach (char c in text) { h = h * 33 ^ c; } }
        return h;
    }

    /// <summary>The same number for the same spot on every PC (to 20 cm).</summary>
    public static int Hash(Vector3 p)
    {
        unchecked { return (Mathf.RoundToInt(p.x * 5f) * 73856093) ^ (Mathf.RoundToInt(p.y * 5f) * 19349663) ^ (Mathf.RoundToInt(p.z * 5f) * 83492791); }
    }
}
