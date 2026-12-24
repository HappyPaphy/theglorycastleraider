#if UNITY_64 && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;

/// <summary>
/// Players over the internet through Steam's own network: no open ports needed, and nobody sees anybody's address.
/// Needs CoopSteam.Start() first.
/// </summary>
public sealed class SteamLink : CoopLink, ISocketManager, IConnectionManager
{
    private readonly SocketManager socket;       // host
    private readonly ConnectionManager toHost;   // client
    private readonly Dictionary<uint, int> peerOf = new Dictionary<uint, int>();
    private readonly Dictionary<int, Connection> connections = new Dictionary<int, Connection>();
    private readonly List<(Connection line, ulong who, float since)> atTheDoor = new List<(Connection, ulong, float)>();
    private int nextPeer = 1;
    private bool closed, reported;
    private byte[] buffer = new byte[4096];

    public override bool IsHost => socket != null;

    /// <summary>Host.</summary>
    public SteamLink()
    {
        CloseOld(true);
        socket = SteamNetworkingSockets.CreateRelaySocket<SocketManager>();
        socket.Interface = this;
    }

    /// <summary>Joins the player with this Steam ID.</summary>
    public SteamLink(ulong host)
    {
        toHost = SteamNetworkingSockets.ConnectRelay<ConnectionManager>(host);
        toHost.Interface = this;
    }

    public override void Send(int peer, byte[] data, int length, bool reliable)
    {
        if (closed) { return; }
        SendType type = reliable ? SendType.Reliable | SendType.NoNagle : SendType.Unreliable | SendType.NoNagle;
        if (toHost != null) { toHost.Connection.SendMessage(data, 0, length, type); }
        else if (connections.TryGetValue(peer, out Connection c)) { c.SendMessage(data, 0, length, type); }
    }

    public override void Drop(int peer)
    {
        if (!connections.TryGetValue(peer, out Connection c)) { return; }
        c.Flush();
        c.Close(true); // what is on its way still arrives
        Gone(c.Id);    // Steam only tells when the other side hangs up
    }

    public override void Poll()
    {
        if (closed) { return; }
        LetIn();
        socket?.Receive();
        if (!closed) { toHost?.Receive(); }
    }

    public override void Close()
    {
        if (closed) { return; }
        closed = true;
        foreach (Connection c in connections.Values) { c.Flush(); c.Close(true); }
        if (toHost != null) { toHost.Connection.Flush(); toHost.Connection.Close(true); }
        if (socket != null) { old = socket; oldUntil = UnityEngine.Time.unscaledTime + 2f; }
    }

    // Closing the host's socket cuts everybody off at once, and the goodbye would never arrive: it waits a moment
    private static SocketManager old;
    private static float oldUntil;

    public static void CloseOld(bool now)
    {
        if (old == null || !now && UnityEngine.Time.unscaledTime < oldUntil) { return; }
        SocketManager s = old;
        old = null;
        s.Close();
    }

    private void Got(int peer, IntPtr data, int size)
    {
        if (closed || size <= 0) { return; }
        if (buffer.Length < size) { buffer = new byte[size * 2]; }
        Marshal.Copy(data, buffer, 0, size);
        Received?.Invoke(peer, buffer, size);
    }

    // ---------- Host ----------

    void ISocketManager.OnConnecting(Connection connection, ConnectionInfo info) => atTheDoor.Add((connection, info.Identity.SteamId, UnityEngine.Time.unscaledTime));

    // Only friends and whoever is in the lobby. Steam may tell about a new face in the lobby a moment later.
    private void LetIn()
    {
        for (int i = atTheDoor.Count - 1; i >= 0; i--)
        {
            (Connection line, ulong who, float since) = atTheDoor[i];
            bool welcome = CoopSteam.MayJoin(who);
            if (!welcome && UnityEngine.Time.unscaledTime < since + 8f) { continue; }
            atTheDoor.RemoveAt(i);
            if (welcome) { line.Accept(); } else { line.Close(); }
        }
    }

    void ISocketManager.OnConnected(Connection connection, ConnectionInfo info)
    {
        if (closed || peerOf.ContainsKey(connection.Id)) { return; }
        int peer = nextPeer++;
        peerOf[connection.Id] = peer;
        connections[peer] = connection;
        Connected?.Invoke(peer);
    }

    void ISocketManager.OnDisconnected(Connection connection, ConnectionInfo info)
    {
        connection.Close();
        Gone(connection.Id);
    }

    private void Gone(uint connection)
    {
        if (!peerOf.TryGetValue(connection, out int peer)) { return; }
        peerOf.Remove(connection);
        connections.Remove(peer);
        if (!closed) { Disconnected?.Invoke(peer); }
    }

    void ISocketManager.OnMessage(Connection connection, NetIdentity identity, IntPtr data, int size, long messageNum, long recvTime, int channel)
    {
        if (peerOf.TryGetValue(connection.Id, out int peer)) { Got(peer, data, size); }
    }

    // ---------- Client ----------

    void IConnectionManager.OnConnecting(ConnectionInfo info) { }

    void IConnectionManager.OnConnected(ConnectionInfo info) { if (!closed) { Connected?.Invoke(0); } }

    void IConnectionManager.OnDisconnected(ConnectionInfo info)
    {
        if (closed || reported) { return; }
        reported = true;
        toHost.Receive(); // the last words: why they left, or why we can't come in
        if (closed) { return; }
        Disconnected?.Invoke(0);
    }

    void IConnectionManager.OnMessage(IntPtr data, int size, long messageNum, long recvTime, int channel) => Got(0, data, size);
}
#endif
