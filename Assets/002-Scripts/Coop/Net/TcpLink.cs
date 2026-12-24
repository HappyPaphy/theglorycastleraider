using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

/// <summary>
/// Players on this PC or the same network, over TCP: always in order, nothing gets lost.
/// Every connection has a reading and a writing thread, so a slow network never holds the game up.
/// </summary>
public sealed class TcpLink : CoopLink
{
    private const int MaxMessage = 1 << 20;
    private const int ConnectTimeout = 6000;

    private enum What { Connected, Disconnected, Data }
    private struct Happening { public What what; public int peer; public byte[] data; }

    private sealed class Peer
    {
        public int id;
        public TcpClient tcp;
        public readonly BlockingCollection<byte[]> outbox = new BlockingCollection<byte[]>();
        public int gone; // 1 once its end has been reported
    }

    private readonly ConcurrentQueue<Happening> happenings = new ConcurrentQueue<Happening>();
    private readonly ConcurrentDictionary<int, Peer> peers = new ConcurrentDictionary<int, Peer>();
    private readonly bool host;
    private TcpListener listener;
    private volatile bool closed;
    private int nextPeer = 1;

    public override bool IsHost => host;

    /// <summary>Waits for players. Throws when the port is taken.</summary>
    public TcpLink(int port)
    {
        host = true;
        listener = new TcpListener(IPAddress.Any, port);
        OnlyThisWindow(listener.Server);
        listener.Start();
        Run("Co-op listen", Listen);
    }

    /// <summary>Connects to a host. Disconnected comes when nobody answers.</summary>
    public TcpLink(string address, int port)
    {
        host = false;
        Run("Co-op connect", () =>
        {
            var tcp = new TcpClient();
            bool ok = false;
            try { ok = tcp.ConnectAsync(address, port).Wait(ConnectTimeout) && tcp.Connected; }
            catch (Exception) { /* nobody there */ }
            if (!ok || closed)
            {
                try { tcp.Close(); } catch (Exception) { }
                happenings.Enqueue(new Happening { what = What.Disconnected, peer = 0 });
                return;
            }
            Add(0, tcp);
        });
    }

    /// <summary>
    /// Player 2's window on the same PC is started by this one and would get a copy of the connection:
    /// the port would then stay taken for as long as that window is open.
    /// </summary>
    public static void OnlyThisWindow(Socket socket)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try { SetHandleInformation(socket.Handle, 1, 0); } catch (Exception) { }
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
#endif

    private static void Run(string name, ThreadStart body) => new Thread(body) { IsBackground = true, Name = name }.Start();

    private void Listen()
    {
        while (!closed)
        {
            try { Add(nextPeer++, listener.AcceptTcpClient()); }
            catch (Exception) { if (closed) { return; } Thread.Sleep(50); }
        }
    }

    private void Add(int id, TcpClient tcp)
    {
        tcp.NoDelay = true;
        OnlyThisWindow(tcp.Client);
        tcp.SendTimeout = 15000;
        var peer = new Peer { id = id, tcp = tcp };
        peers[id] = peer;
        happenings.Enqueue(new Happening { what = What.Connected, peer = id });
        Run("Co-op read " + id, () => Read(peer));
        Run("Co-op write " + id, () => Write(peer));
    }

    private void Read(Peer peer)
    {
        try
        {
            NetworkStream stream = peer.tcp.GetStream();
            var head = new byte[4];
            while (!closed)
            {
                if (!Fill(stream, head, 4)) { break; }
                int length = BitConverter.ToInt32(head, 0);
                if (length <= 0 || length > MaxMessage) { break; } // not one of ours
                var data = new byte[length];
                if (!Fill(stream, data, length)) { break; }
                happenings.Enqueue(new Happening { what = What.Data, peer = peer.id, data = data });
            }
        }
        catch (Exception) { /* the connection broke */ }
        End(peer);
    }

    private static bool Fill(NetworkStream stream, byte[] into, int count)
    {
        int at = 0;
        while (at < count)
        {
            int got = stream.Read(into, at, count - at);
            if (got <= 0) { return false; }
            at += got;
        }
        return true;
    }

    private void Write(Peer peer)
    {
        try
        {
            NetworkStream stream = peer.tcp.GetStream();
            foreach (byte[] frame in peer.outbox.GetConsumingEnumerable()) { stream.Write(frame, 0, frame.Length); }
            peer.tcp.Client.Shutdown(SocketShutdown.Send); // everything queued before leaving still arrives
        }
        catch (Exception) { End(peer); }
    }

    private void End(Peer peer)
    {
        if (Interlocked.Exchange(ref peer.gone, 1) == 1) { return; }
        peers.TryRemove(peer.id, out _);
        try { peer.outbox.CompleteAdding(); } catch (Exception) { }
        try { peer.tcp.Close(); } catch (Exception) { }
        happenings.Enqueue(new Happening { what = What.Disconnected, peer = peer.id });
    }

    public override void Send(int peer, byte[] data, int length, bool reliable)
    {
        if (!peers.TryGetValue(peer, out Peer to)) { return; }
        var frame = new byte[length + 4];
        frame[0] = (byte)length; frame[1] = (byte)(length >> 8); frame[2] = (byte)(length >> 16); frame[3] = (byte)(length >> 24);
        Buffer.BlockCopy(data, 0, frame, 4, length);
        try { to.outbox.Add(frame); } catch (InvalidOperationException) { /* it is leaving */ }
    }

    public override void Drop(int peer)
    {
        if (peers.TryGetValue(peer, out Peer p)) { Finish(p); }
    }

    // Lets the writer send what is waiting, then closes
    private void Finish(Peer p)
    {
        try { p.outbox.CompleteAdding(); } catch (Exception) { }
        Run("Co-op close", () => { Thread.Sleep(400); End(p); });
    }

    public override void Poll()
    {
        // Only what is there now: a message that starts a new connection must not keep this frame going
        for (int left = happenings.Count; left > 0 && !closed && happenings.TryDequeue(out Happening h); left--)
        {
            switch (h.what)
            {
                case What.Connected: Connected?.Invoke(h.peer); break;
                case What.Disconnected: Disconnected?.Invoke(h.peer); break;
                default: Received?.Invoke(h.peer, h.data, h.data.Length); break;
            }
        }
    }

    public override void Close()
    {
        if (closed) { return; }
        closed = true;
        try { listener?.Stop(); } catch (Exception) { }
        foreach (Peer p in peers.Values) { Finish(p); }
    }
}
