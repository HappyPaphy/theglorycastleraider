using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Things on the floor that all players share: doors, breakable things, chests, coins, the challenge room and the boss
/// room. Every PC has its own copy of the floor; when somebody changes something, the same happens on the others.
/// Things are matched by where they stood when the floor was built.
/// </summary>
public class CoopWorld : MonoBehaviour
{
    /// <summary>Right now something is repeated that another player did: no loot, no perks, no message back.</summary>
    public static bool Replaying { get; private set; }

    private const byte Coin = 0, Emerald = 1, Treasure = 2;
    private const byte Boss = 0, ChallengeAsk = 1, ChallengeStart = 2, ChallengeNews = 3, ChallengeDone = 4;
    private const float Tolerance = 0.6f;

    private static CoopWorld instance;
    private static readonly Dictionary<Component, Vector3> placeOf = new Dictionary<Component, Vector3>();
    private static readonly HashSet<GameObject> brokenByOthers = new HashSet<GameObject>();
    private static readonly HashSet<int> taken = new HashSet<int>();
    private static readonly Dictionary<int, MonoBehaviour> lying = new Dictionary<int, MonoBehaviour>();
    private static int nextId, onlyMine;

    // ---------- Finding the same thing on every PC ----------

    public static void Clear()
    {
        placeOf.Clear();
        brokenByOthers.Clear();
        taken.Clear();
        lying.Clear();
        nextId = 0;
        Replaying = false;
        if (instance != null) { instance.StopAllCoroutines(); }
    }

    /// <summary>Remembers where everything stands. Called when the floor is built and once more when everything on it has started.</summary>
    public static void FloorReady()
    {
        Remember<DoorInteractable>();
        Remember<Fracture>();
        Remember<TreasureChest>();
        Remember<SecretCache>();
        Remember<TunnelStash>();
        Remember<ChallengeRoom>();
        Remember<BossRoomTrigger>();
    }

    private static void Remember<T>() where T : Component
    {
        foreach (T c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!placeOf.ContainsKey(c)) { placeOf[c] = c.transform.position; }
        }
    }

    private static Vector3 PlaceOf(Component c) => placeOf.TryGetValue(c, out Vector3 at) ? at : c.transform.position;

    private static T At<T>(Vector3 place) where T : Component
    {
        T best = null;
        float least = Tolerance;
        for (int round = 0; round < 2 && best == null; round++)
        {
            if (round == 1) { Remember<T>(); } // it appeared later, like the challenge room's chest
            foreach (KeyValuePair<Component, Vector3> p in placeOf)
            {
                if (!(p.Key is T c) || c == null) { continue; }
                float d = Vector3.Distance(p.Value, place);
                if (d < least) { least = d; best = c; }
            }
        }
        return best;
    }

    private static void Replay(Action what)
    {
        bool before = Replaying;
        Replaying = true;
        try { what(); }
        catch (Exception e) { Debug.LogException(e); }
        finally { Replaying = before; }
    }

    private static bool Tells => Coop.Online && CoopRun.Ready && !Replaying;

    private void Awake()
    {
        instance = this;
        CoopNet.On(CoopMsg.Door, true, OnDoor);
        CoopNet.On(CoopMsg.Broken, true, OnDamaged);
        CoopNet.On(CoopMsg.Opened, true, OnOpened);
        CoopNet.On(CoopMsg.CoinDrop, true, OnDrop);
        CoopNet.On(CoopMsg.CoinTaken, true, OnTaken);
        CoopNet.On(CoopMsg.Room, true, OnRoom);
    }

    // ---------- Doors ----------

    public static void DoorMoved(DoorInteractable door, DoorInteractable.Move move, Vector3 opener)
    {
        if (!Tells) { return; }
        CoopNet.ToAll(CoopMsg.Door, w => { w.V3(PlaceOf(door)); w.Write((byte)move); w.V3(opener); });
    }

    private static void OnDoor(int from, BinaryReader r)
    {
        Vector3 place = r.V3();
        var move = (DoorInteractable.Move)r.ReadByte();
        Vector3 opener = r.V3();
        DoorInteractable door = At<DoorInteractable>(place);
        if (door != null && instance != null) { instance.StartCoroutine(MoveDoor(door, move, opener)); }
    }

    private static IEnumerator MoveDoor(DoorInteractable door, DoorInteractable.Move move, Vector3 opener)
    {
        for (float t = 0f; t < 2f && door != null && door.IsMoving; t += Time.deltaTime) { yield return null; } // it is still swinging from before
        if (door != null && door.gameObject.activeInHierarchy) { Replay(() => door.MoveFromOther(move, opener)); }
    }

    // ---------- Things that break ----------

    /// <summary>Something breakable was hit on this PC.</summary>
    public static void Damaged(Fracture thing, float damage, Vector3 point, Vector3 direction)
    {
        if (!Tells) { return; }
        CoopNet.ToAll(CoopMsg.Broken, w => { w.V3(PlaceOf(thing)); w.Write(damage); w.V3(point); w.V3(direction); });
    }

    private static void OnDamaged(int from, BinaryReader r)
    {
        Fracture thing = At<Fracture>(r.V3());
        float damage = r.ReadSingle();
        Vector3 point = r.V3(), direction = r.V3();
        if (thing == null || thing.currentHealth <= 0f) { return; }
        if (thing.currentHealth <= damage) { brokenByOthers.Add(thing.gameObject); }
        Replay(() => thing.TakeDamage(damage, null, point, direction));
    }

    /// <summary>Another player broke it: their perks and the shared loot are theirs to handle.</summary>
    public static bool WasBrokenByOther(Component part)
    {
        if (!Coop.Online) { return false; }
        Fracture thing = part.GetComponentInParent<Fracture>(true);
        return thing != null && brokenByOthers.Contains(thing.gameObject);
    }

    // ---------- Chests, caches and stashes ----------

    public static void Opened(Component box)
    {
        if (!Tells) { return; }
        CoopNet.ToAll(CoopMsg.Opened, w => { w.Write((byte)(box is TreasureChest ? 0 : box is SecretCache ? 1 : 2)); w.V3(PlaceOf(box)); });
    }

    private static void OnOpened(int from, BinaryReader r)
    {
        byte kind = r.ReadByte();
        Vector3 place = r.V3();
        Replay(() =>
        {
            if (kind == 0) { TreasureChest c = At<TreasureChest>(place); if (c != null) { c.Open(); } }
            else if (kind == 1) { SecretCache c = At<SecretCache>(place); if (c != null) { c.Open(); } }
            else { TunnelStash s = At<TunnelStash>(place); if (s != null) { s.Open(); } }
        });
    }

    // ---------- Coins, emeralds and treasure: lie there for everybody, and whoever picks one up, everybody gets it ----------

    /// <summary>Drops in here are only for the player on this PC (their own bet at a shrine).</summary>
    public static IDisposable OnlyMine { get { onlyMine++; return new Mine(); } }
    private class Mine : IDisposable { public void Dispose() => onlyMine--; }

    /// <summary>Whatever another player's box holds, their PC drops it for all.</summary>
    public static bool LeavesDropsToOther => Coop.Online && Replaying;

    private static int NewIds(int count)
    {
        int first = (CoopSession.MyId + 1) * 1000000 + nextId + 1;
        nextId += count;
        return first;
    }

    /// <summary>Numbers for the pieces (0 = playing alone).</summary>
    public static int CoinsDropped(CoinPickup.Currency currency, Vector3 at, int total, int pieces)
    {
        if (!Tells || onlyMine > 0) { return 0; }
        int first = NewIds(pieces);
        CoopNet.ToAll(CoopMsg.CoinDrop, w => { w.Write(currency == CoinPickup.Currency.Emerald ? Emerald : Coin); w.V3(at); w.Write(first); w.Write(total); w.Write((byte)pieces); });
        return first;
    }

    public static int TreasureDropped(Vector3 at, TreasureTier tier, TreasureItem item, int index)
    {
        if (!Tells || onlyMine > 0) { return 0; }
        int id = NewIds(1);
        CoopNet.ToAll(CoopMsg.CoinDrop, w => { w.Write(Treasure); w.V3(at); w.Write(id); w.Write((byte)tier); w.Write(item != null ? item.name : ""); w.Write((byte)index); });
        return id;
    }

    private static void OnDrop(int from, BinaryReader r)
    {
        byte kind = r.ReadByte();
        Vector3 at = r.V3();
        int first = r.ReadInt32();
        if (kind == Treasure)
        {
            var tier = (TreasureTier)r.ReadByte();
            TreasureItem item = Item(r.ReadString());
            TreasurePickup.DropFromOther(at, tier, item, r.ReadByte(), first);
            return;
        }
        int total = r.ReadInt32();
        CoinPickup.DropFromOther(kind == Emerald ? CoinPickup.Currency.Emerald : CoinPickup.Currency.Coin, at, total, r.ReadByte(), first);
    }

    private static TreasureItem Item(string name)
    {
        TreasureSettings s = TreasureSettings.Load();
        return name == "" || s == null ? null : s.items.Find(i => i != null && i.name == name);
    }

    public static void Lies(int id, MonoBehaviour piece)
    {
        if (id == 0) { return; }
        if (taken.Contains(id)) { Destroy(piece.gameObject); return; }
        lying[id] = piece;
    }

    /// <summary>The player on this PC reached it. False = somebody else was a moment faster (then it already counted for everybody).</summary>
    public static bool Take(int id, CoinPickup.Currency currency, int value)
    {
        if (id == 0 || !Coop.Online) { return true; }
        if (!taken.Add(id)) { return false; }
        lying.Remove(id);
        CoopNet.ToAll(CoopMsg.CoinTaken, w => { w.Write(currency == CoinPickup.Currency.Emerald ? Emerald : Coin); w.Write(id); w.Write(value); });
        return true;
    }

    public static bool Take(int id, TreasureTier tier, TreasureItem item)
    {
        if (id == 0 || !Coop.Online) { return true; }
        if (!taken.Add(id)) { return false; }
        lying.Remove(id);
        CoopNet.ToAll(CoopMsg.CoinTaken, w => { w.Write(Treasure); w.Write(id); w.Write((int)tier); w.Write(item != null ? item.name : ""); });
        return true;
    }

    private static void OnTaken(int from, BinaryReader r)
    {
        byte kind = r.ReadByte();
        int id = r.ReadInt32(), value = r.ReadInt32();
        if (!taken.Add(id)) { return; }
        if (lying.TryGetValue(id, out MonoBehaviour piece) && piece != null)
        {
            if (piece is CoinPickup coin) { coin.TakenByOther(); }
            else if (piece is TreasurePickup t) { t.TakenByOther(); }
        }
        lying.Remove(id);
        if (kind == Treasure) { TreasurePickup.Receive((TreasureTier)value, Item(r.ReadString()), CoopSession.NameOf(from)); }
        else { CoinPickup.Receive(kind == Emerald ? CoinPickup.Currency.Emerald : CoinPickup.Currency.Coin, value); }
    }

    // ---------- Boss room and challenge room ----------

    /// <summary>The fight in a room starts. Gates fall behind whoever is inside; the others can still come in.</summary>
    public static void Shut(ChallengeGate gate, Component inRoom)
    {
        if (gate == null) { return; }
        DunGen.Tile tile = Coop.Online ? inRoom.GetComponentInParent<DunGen.Tile>() : null;
        if (tile == null) { gate.Close(); } else { gate.CloseBehind(tile.Bounds); }
    }

    public static void BossFightStarted(BossRoomTrigger room)
    {
        if (Tells) { CoopNet.ToAll(CoopMsg.Room, w => { w.Write(Boss); w.V3(PlaceOf(room)); }); }
    }

    /// <summary>A player who isn't the host touched the altar.</summary>
    public static void AskChallenge(ChallengeRoom room)
    {
        if (Tells) { CoopNet.ToHost(CoopMsg.Room, w => { w.Write(ChallengeAsk); w.V3(PlaceOf(room)); }); }
    }

    public static void ChallengeStarted(ChallengeRoom room)
    {
        if (Coop.IsHost) { CoopNet.ToAll(CoopMsg.Room, w => { w.Write(ChallengeStart); w.V3(PlaceOf(room)); }); }
    }

    /// <summary>The host tells what the challenge panel shows (text "" = only the number of enemies changed).</summary>
    public static void ChallengeTold(ChallengeRoom room, string text)
    {
        if (Coop.IsHost) { CoopNet.ToAll(CoopMsg.Room, w => { w.Write(ChallengeNews); w.V3(PlaceOf(room)); w.Write(text); w.Write((byte)room.CurrentWave); w.Write((byte)room.AliveCount); }); }
    }

    public static void ChallengeFinished(ChallengeRoom room, float seconds)
    {
        if (Coop.IsHost) { CoopNet.ToAll(CoopMsg.Room, w => { w.Write(ChallengeDone); w.V3(PlaceOf(room)); w.Write(seconds); }); }
    }

    private static void OnRoom(int from, BinaryReader r)
    {
        byte kind = r.ReadByte();
        Vector3 place = r.V3();
        if (kind == Boss)
        {
            BossRoomTrigger boss = At<BossRoomTrigger>(place);
            if (boss != null) { boss.StartedByOther(); }
            return;
        }
        ChallengeRoom room = At<ChallengeRoom>(place);
        if (room == null) { return; }
        switch (kind)
        {
            case ChallengeAsk: if (Coop.IsHost) { room.Begin(); } break;
            case ChallengeStart: room.StartedByHost(); break;
            case ChallengeNews: room.NewsFromHost(r.ReadString(), r.ReadByte(), r.ReadByte()); break;
            case ChallengeDone: room.DoneByHost(r.ReadSingle()); break;
        }
    }
}
