using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

/// <summary>
/// Games on the same network: the host calls out once a second, everybody looking for a game listens.
/// </summary>
public sealed class LanFinder
{
    public class Game { public string name, address; public int port, players, maxPlayers; public float heard; }

    private const string Mark = "TGCR-COOP";
    private const float Every = 1f, Forget = 3.5f;

    private UdpClient udp;
    private readonly int port;
    private readonly bool calls;
    private float nextCall;
    public readonly List<Game> Games = new List<Game>();

    /// <summary>calls: this is the host. Otherwise it listens.</summary>
    public LanFinder(int port, bool calls)
    {
        this.port = port;
        this.calls = calls;
        try
        {
            udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
            TcpLink.OnlyThisWindow(udp.Client);
            if (!calls)
            {
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); // two copies of the game on one PC
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            udp.Client.Blocking = false;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Co-op] Can't search the network: " + e.Message);
            Close();
        }
    }

    public void Call(string name, int gamePort, int players, int maxPlayers)
    {
        if (udp == null || !calls || Time.unscaledTime < nextCall) { return; }
        nextCall = Time.unscaledTime + Every;
        byte[] text = Encoding.UTF8.GetBytes(string.Join("|", Mark, CoopSession.Protocol, gamePort, players, maxPlayers, name.Replace('|', ' ')));
        try { udp.Send(text, text.Length, new IPEndPoint(IPAddress.Broadcast, port)); }
        catch (SocketException) { /* no network right now */ }
        try { udp.Send(text, text.Length, new IPEndPoint(IPAddress.Loopback, port)); } // a second copy on this PC
        catch (SocketException) { }
    }

    /// <summary>True when the list changed.</summary>
    public bool Listen()
    {
        if (udp == null || calls) { return false; }
        bool changed = false;
        try
        {
            while (udp != null && udp.Available > 0)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                string[] p = Encoding.UTF8.GetString(udp.Receive(ref from)).Split('|');
                if (p.Length < 6 || p[0] != Mark || p[1] != CoopSession.Protocol.ToString()) { continue; }
                if (!int.TryParse(p[2], out int gamePort) || !int.TryParse(p[3], out int players) || !int.TryParse(p[4], out int max)) { continue; }
                string address = from.Address.ToString();
                Game game = Games.Find(g => g.port == gamePort && g.name == p[5]); // the same game heard on two addresses
                if (game == null) { Games.Add(game = new Game { address = address, port = gamePort }); changed = true; }
                changed |= game.players != players;
                game.name = p[5]; game.players = players; game.maxPlayers = max; game.heard = Time.unscaledTime;
                if (game.address != address && IPAddress.IsLoopback(IPAddress.Parse(game.address))) { game.address = address; }
            }
        }
        catch (SocketException) { }
        changed |= Games.RemoveAll(g => Time.unscaledTime - g.heard > Forget) > 0;
        return changed;
    }

    public void Close()
    {
        try { udp?.Close(); } catch (Exception) { }
        udp = null;
    }

    /// <summary>This PC's address on the network, for a friend to type in.</summary>
    public static string MyAddress()
    {
        string other = null;
        try
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) { continue; }
                IPInterfaceProperties p = n.GetIPProperties();
                if (p.GatewayAddresses.Count == 0) { continue; } // a virtual adapter
                foreach (UnicastIPAddressInformation a in p.UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork) { continue; }
                    byte[] b = a.Address.GetAddressBytes();
                    if (b[0] == 192 && b[1] == 168 || b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32) { return a.Address.ToString(); } // the home network
                    other ??= a.Address.ToString(); // Hamachi, Radmin and the like
                }
            }
        }
        catch (Exception) { }
        return other ?? "127.0.0.1";
    }
}
