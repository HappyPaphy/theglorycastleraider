using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_64 && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
#endif

/// <summary>
/// Everything that touches Steam: starting it, the lobby friends join through, invites.
/// The App ID is on Resources/Coop/CoopSettings (480 is Valve's test game: put your own there before you release).
/// The game runs fine without Steam; only the two Steam buttons need it.
/// </summary>
public static class CoopSteam
{
    public class FriendGame { public string name; public ulong lobby; public int players; }

    /// <summary>A friend's invite was accepted (in the Steam overlay or the friends list): the lobby to join.</summary>
    public static event Action<ulong> InviteAccepted;
    public static string Problem { get; private set; } = "";

#if UNITY_64 && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
    private const string LobbyKey = "tgcr", LobbyName = "name";
    private static bool started;
    private static Lobby? lobby;
    private static ulong invitedTo;

    public static bool Supported => true;
    public static bool Running => started && SteamClient.IsValid;
    public static string MyName => Running ? SteamClient.Name : "";
    public static bool InLobby => lobby.HasValue;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() { started = false; lobby = null; invitedTo = 0; Problem = ""; InviteAccepted = null; }

    /// <summary>Connects to the running Steam. False (and Problem says why) when it can't.</summary>
    public static bool Start()
    {
        if (Running) { return true; }
        try
        {
            SteamClient.Init(CoopSettings.Load().steamAppId, false);
            started = true;
            SteamNetworkingUtils.InitRelayNetworkAccess();
            SteamFriends.OnGameLobbyJoinRequested -= OnJoinRequested;
            SteamFriends.OnGameLobbyJoinRequested += OnJoinRequested;
            Application.quitting -= Stop;
            Application.quitting += Stop;
            Problem = "";
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Co-op] Steam didn't start: " + e.Message);
            Problem = "Steam isn't running. Start Steam, log in and try again.";
            started = false;
            return false;
        }
    }

    public static void Stop()
    {
        LeaveLobby();
        if (Running) { SteamLink.CloseOld(true); }
        if (started) { try { SteamClient.Shutdown(); } catch (Exception) { } }
        started = false;
    }

    public static void Tick()
    {
        if (!Running) { return; }
        SteamClient.RunCallbacks();
        SteamLink.CloseOld(false);
        if (invitedTo == 0) { return; }
        ulong id = invitedTo;
        invitedTo = 0;
        InviteAccepted?.Invoke(id);
    }

    private static void OnJoinRequested(Lobby to, SteamId friend) => invitedTo = to.Id;

    /// <summary>Opens a lobby only friends can join. done(true) when it is there.</summary>
    public static async void OpenLobby(int maxPlayers, bool isPrivate, Action<bool> done)
    {
        bool ok = false;
        try
        {
            LeaveLobby();
            Lobby? made = await SteamMatchmaking.CreateLobbyAsync(maxPlayers);
            if (made.HasValue)
            {
                Lobby l = made.Value;
                if (isPrivate) { l.SetPrivate(); } else { l.SetFriendsOnly(); }
                l.SetData(LobbyKey, CoopSession.Protocol.ToString());
                l.SetData(LobbyName, MyName);
                l.SetJoinable(true);
                lobby = l;
                ok = true;
            }
            else { Problem = "Steam couldn't open a lobby."; }
        }
        catch (Exception e) { Debug.LogWarning("[Co-op] Lobby: " + e.Message); Problem = "Steam couldn't open a lobby."; }
        done(ok);
    }

    /// <summary>Joins a lobby. done(the host's Steam ID), or 0 when it didn't work.</summary>
    public static async void EnterLobby(ulong id, Action<ulong> done)
    {
        ulong host = 0;
        try
        {
            LeaveLobby();
            Lobby? joined = await SteamMatchmaking.JoinLobbyAsync(id);
            if (joined.HasValue)
            {
                lobby = joined;
                host = joined.Value.Owner.Id;
                if (joined.Value.GetData(LobbyKey) != CoopSession.Protocol.ToString() || host == SteamClient.SteamId)
                {
                    Problem = "That game has a different version.";
                    host = 0;
                    LeaveLobby();
                }
            }
            else { Problem = "Couldn't join that lobby."; }
        }
        catch (Exception e) { Debug.LogWarning("[Co-op] Join: " + e.Message); Problem = "Couldn't join that lobby."; }
        done(host);
    }

    public static void LeaveLobby()
    {
        if (!lobby.HasValue) { return; }
        try { lobby.Value.Leave(); } catch (Exception) { }
        lobby = null;
    }

    /// <summary>A friend, or somebody a friend brought into the lobby.</summary>
    public static bool MayJoin(ulong who)
    {
        if (!Running) { return false; }
        if (new Friend(who).IsFriend) { return true; }
        if (!lobby.HasValue) { return false; }
        foreach (Friend f in lobby.Value.Members) { if (f.Id == who) { return true; } }
        return false;
    }

    /// <summary>No more players once the run has started.</summary>
    public static void SetJoinable(bool on) { if (lobby.HasValue && Running) { lobby.Value.SetJoinable(on); } }

    /// <summary>Steam's own window to invite friends.</summary>
    public static bool OpenInvite()
    {
        if (!Running || !lobby.HasValue || !SteamUtils.IsOverlayEnabled) { return false; }
        SteamFriends.OpenGameInviteOverlay(lobby.Value.Id);
        return true;
    }

    /// <summary>Friends who are online, for a game without the overlay (in the Editor for example).</summary>
    public static List<(ulong id, string name)> OnlineFriends()
    {
        var list = new List<(ulong, string)>();
        if (!Running) { return list; }
        foreach (Friend f in SteamFriends.GetFriends()) { if (f.IsOnline) { list.Add((f.Id, f.Name)); } }
        return list;
    }

    public static bool Invite(ulong friend) => Running && lobby.HasValue && lobby.Value.InviteFriend(friend);

    /// <summary>Friends who are in a lobby of this game right now.</summary>
    public static List<FriendGame> FriendGames()
    {
        var list = new List<FriendGame>();
        if (!Running) { return list; }
        foreach (Friend f in SteamFriends.GetFriends())
        {
            if (!f.IsPlayingThisGame) { continue; }
            Friend.FriendGameInfo? info = f.GameInfo;
            if (!info.HasValue || !info.Value.Lobby.HasValue) { continue; }
            Lobby l = info.Value.Lobby.Value;
            if (l.Id == 0 || list.Exists(g => g.lobby == l.Id)) { continue; }
            list.Add(new FriendGame { name = f.Name, lobby = l.Id, players = l.MemberCount });
        }
        return list;
    }

    public static CoopLink NewHostLink() => new SteamLink();
    public static CoopLink NewClientLink(ulong host) => new SteamLink(host);
#else
    public static bool Supported => false;
    public static bool Running => false;
    public static bool InLobby => false;
    public static string MyName => "";
    public static bool Start() { Problem = "Steam co-op needs the Windows version."; return false; }
    public static void Stop() { }
    public static void Tick() { if (false) { InviteAccepted?.Invoke(0); } }
    public static void OpenLobby(int maxPlayers, bool isPrivate, Action<bool> done) => done(false);
    public static void EnterLobby(ulong id, Action<ulong> done) => done(0);
    public static void LeaveLobby() { }
    public static void SetJoinable(bool on) { }
    public static bool OpenInvite() => false;
    public static List<(ulong id, string name)> OnlineFriends() => new List<(ulong, string)>();
    public static bool Invite(ulong friend) => false;
    public static List<FriendGame> FriendGames() => new List<FriendGame>();
    public static CoopLink NewHostLink() => null;
    public static CoopLink NewClientLink(ulong host) => null;
#endif
}
