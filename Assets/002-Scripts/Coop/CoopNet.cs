using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Every kind of message. Add new ones at the end and raise CoopSession.Protocol when something changes.</summary>
public enum CoopMsg : byte
{
    None,
    // Lobby
    Hello, Welcome, Reject, Roster, Bye, Ping, StartRun, InLobby,
    // Floors
    FloorWanted, BeginFloor, FloorBuilt, ExitAsk, ExitWait, ExitGo, RunOver,
    // Players
    PlayerState, PlayerAction, Down, Up, Revive,
    // Enemies
    EnemySpawn, EnemyStates, EnemyGone, EnemyHit, EnemyEvent, HitPlayer, HitAnswer, KillCredit, Warn, Noise, Shot, ShotAnswer, Head,
    // World
    Door, Broken, Opened, CoinDrop, CoinTaken, Room, Pushed, Effect, Sound, Toast,
}

/// <summary>
/// Sends and hands out messages. Clients only talk to the host; the host passes on what is meant for others.
/// Messages about the floor carry its number: one for the old floor is dropped, one for a floor that is still being
/// built here waits until it stands.
/// </summary>
public static class CoopNet
{
    public const int Everyone = 255; // everyone else
    public const int Host = 254;

    public delegate void Handler(int from, BinaryReader r);

    private const int HeaderSize = 5; // message, from, to, floor, flags
    private const byte Unreliable = 1;

    private static readonly Handler[] handlers = new Handler[256];
    private static readonly bool[] aboutFloor = new bool[256];

    private struct Waiting { public int from; public byte floor; public CoopMsg msg; public byte[] body; }
    private static readonly List<Waiting> waiting = new List<Waiting>();

    public static long BytesSent { get; private set; }
    public static long BytesReceived { get; private set; }

    /// <summary>aboutTheFloor: only makes sense on the floor it was sent from.</summary>
    public static void On(CoopMsg msg, bool aboutTheFloor, Handler handler)
    {
        handlers[(int)msg] = handler;
        aboutFloor[(int)msg] = aboutTheFloor;
    }

    public static void Reset() { waiting.Clear(); BytesSent = BytesReceived = 0; }

    // ---------- Sending ----------

    public static void ToAll(CoopMsg msg, Action<BinaryWriter> body = null, bool reliable = true) => Send(msg, Everyone, body, reliable);
    public static void ToHost(CoopMsg msg, Action<BinaryWriter> body = null, bool reliable = true) => Send(msg, Host, body, reliable);

    /// <summary>to: a player number, Everyone or Host. What the host sends to itself is handled right away.</summary>
    public static void Send(CoopMsg msg, int to, Action<BinaryWriter> body = null, bool reliable = true)
    {
        CoopLink link = CoopSession.Link;
        if (link == null) { return; }

        var stream = new MemoryStream(64);
        var w = new BinaryWriter(stream);
        w.Write((byte)msg);
        w.Write((byte)CoopSession.MyId);
        w.Write((byte)to);
        w.Write(aboutFloor[(int)msg] ? CoopRun.Floor : (byte)0);
        w.Write(reliable ? (byte)0 : Unreliable);
        body?.Invoke(w);
        w.Flush();
        byte[] data = stream.GetBuffer();
        int length = (int)stream.Length;

        if (!link.IsHost) { BytesSent += length; link.Send(0, data, length, reliable); return; }

        if (to == Host || to == CoopSession.MyId) { Take(CoopSession.MyId, data, length); return; }
        Deliver(link, to, -1, data, length, reliable);
    }

    private static void Deliver(CoopLink link, int to, int except, byte[] data, int length, bool reliable)
    {
        foreach (CoopSession.Player p in CoopSession.Players)
        {
            if (p.id == CoopSession.MyId || p.id == except || (to != Everyone && p.id != to)) { continue; }
            BytesSent += length;
            link.Send(p.peer, data, length, reliable);
        }
    }

    // ---------- Receiving ----------

    /// <summary>Host: from = the player at the other end (-1 = not let in yet). Client: everything comes from the host.</summary>
    public static void Received(CoopLink link, int from, byte[] data, int length)
    {
        if (length < HeaderSize) { return; }
        BytesReceived += length;
        if (link.IsHost)
        {
            if (from < 0) { return; }
            data[1] = (byte)from; // nobody can speak for somebody else
            int to = data[2];
            if (to != Host && to != CoopSession.MyId)
            {
                Deliver(link, to, from, data, length, (data[4] & Unreliable) == 0);
                if (to != Everyone) { return; }
            }
        }
        Take(data[1], data, length);
    }

    private static void Take(int from, byte[] data, int length)
    {
        CoopMsg msg = (CoopMsg)data[0];
        byte floor = data[3];
        if (floor != 0)
        {
            bool now = floor == CoopRun.Floor;
            if (now && !CoopRun.Ready || !now && CoopRun.IsLater(floor))
            {
                if ((data[4] & Unreliable) != 0 || msg == CoopMsg.EnemyStates || msg == CoopMsg.PlayerState) { return; } // old news by then
                var body = new byte[length - HeaderSize];
                Buffer.BlockCopy(data, HeaderSize, body, 0, body.Length);
                waiting.Add(new Waiting { from = from, floor = floor, msg = msg, body = body });
                return;
            }
            if (!now) { return; } // about the floor we left
        }
        Handle(from, msg, new MemoryStream(data, HeaderSize, length - HeaderSize, false));
    }

    /// <summary>The floor stands: what arrived while it was being built.</summary>
    public static void FlushWaiting()
    {
        if (waiting.Count == 0) { return; }
        var list = new List<Waiting>(waiting);
        waiting.Clear();
        foreach (Waiting w in list)
        {
            if (w.floor == CoopRun.Floor) { Handle(w.from, w.msg, new MemoryStream(w.body, false)); }
            else if (CoopRun.IsLater(w.floor)) { waiting.Add(w); }
        }
    }

    private static void Handle(int from, CoopMsg msg, MemoryStream body)
    {
        Handler h = handlers[(int)msg];
        if (h == null) { return; }
        try { h(from, new BinaryReader(body)); }
        catch (Exception e) { Debug.LogError($"[Co-op] {msg} from player {from}: {e}"); } // one bad message must not stop the rest
    }

    // ---------- Short forms ----------

    public static void V3(this BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    public static Vector3 V3(this BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    /// <summary>0-360 in two bytes.</summary>
    public static void Angle(this BinaryWriter w, float a) => w.Write((ushort)(Mathf.Repeat(a, 360f) / 360f * 65535f));
    public static float Angle(this BinaryReader r) => r.ReadUInt16() / 65535f * 360f;
    /// <summary>Small numbers with two decimals, -327 to 327.</summary>
    public static void Small(this BinaryWriter w, float v) => w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue));
    public static float Small(this BinaryReader r) => r.ReadInt16() / 100f;
}
