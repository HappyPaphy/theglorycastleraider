using System;

/// <summary>
/// The wire between the players: sends blocks of bytes, nothing more. One host, up to three clients.
/// TcpLink: this PC or the same network. SteamLink: over the internet through Steam.
/// On a client the host is always peer 0; on the host every client has its own peer number.
/// </summary>
public abstract class CoopLink
{
    public Action<int> Connected;
    public Action<int> Disconnected;
    public Action<int, byte[], int> Received; // peer, buffer, length; the buffer is only valid during the call

    public abstract bool IsHost { get; }
    /// <summary>Unreliable is only a wish: a link without it sends everything reliably.</summary>
    public abstract void Send(int peer, byte[] data, int length, bool reliable);
    public abstract void Drop(int peer);
    /// <summary>Called every frame: hands out what arrived.</summary>
    public abstract void Poll();
    public abstract void Close();
}
