using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The party: opening a game, joining one, who is in it, starting the run and what happens when somebody leaves.
/// It stays alive between scenes, so the party is still together after a run.
/// </summary>
[DefaultExecutionOrder(-500)]
public class CoopSession : MonoBehaviour
{
    /// <summary>Raise it whenever a message changes: players with another number can't join.</summary>
    public const int Protocol = 1;

    public enum Phase { Off, Connecting, Lobby, Run }

    public class Player
    {
        public int id;             // 0 = the host
        public string name = "";
        public int peer = -1;      // host only: its number on the wire
        public bool inLobby = true; // back from the last run
        public int floorWanted = -1; // host only: ready to build this floor
        public int built;          // host only: the checksum of the floor it built
        public byte builtFloor;
        public float heard;        // host only: last time anything came in
    }

    public static Phase State { get; private set; } = Phase.Off;
    public static bool IsHost { get; private set; }
    public static bool OnSteam { get; private set; }
    public static int MyId { get; private set; }
    public static CoopLink Link { get; private set; }
    public static readonly List<Player> Players = new List<Player>();
    public static int Difficulty { get; private set; } = 1;

    /// <summary>What went wrong last (shown in the co-op menu).</summary>
    public static string Notice { get; private set; } = "";
    /// <summary>The party, the state or the notice changed.</summary>
    public static event Action Changed;

    private const float PingEvery = 1f;
    private const float SilentFor = 40f; // building a floor can keep a slow PC busy for a while
    private const string NameKey = "Coop.Name";

    private static CoopSession instance;
    private static LanFinder caller;
    private readonly Dictionary<int, float> strangers = new Dictionary<int, float>(); // host: connected, not let in yet
    private float nextPing, hostHeard;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        State = Phase.Off;
        IsHost = OnSteam = false;
        MyId = 0;
        Link = null;
        Players.Clear();
        Notice = "";
        Changed = null;
        instance = null;
        caller = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("Co-op");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CoopSession>();
        go.AddComponent<CoopPlayers>();
        go.AddComponent<CoopEnemies>();
        go.AddComponent<CoopWorld>();
        go.AddComponent<CoopStart>();
        CoopRun.Register();
        CoopFx.Register();
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
        CoopSteam.InviteAccepted += lobby => JoinSteam(lobby);
    }

    public static Player Find(int id) => Players.Find(p => p.id == id);
    public static string NameOf(int id) => Find(id)?.name ?? "Player";

    /// <summary>The name the others see. On Steam it is always the Steam name.</summary>
    public static string MyName
    {
        get => OnSteam && CoopSteam.Running ? CoopSteam.MyName : Clean(PlayerPrefs.GetString(NameKey, ""));
        set => PlayerPrefs.SetString(NameKey, Clean(value));
    }

    private static string Clean(string name)
    {
        name = (name ?? "").Replace("<", "").Replace(">", "").Trim(); // no text tags
        return name.Length > 20 ? name.Substring(0, 20) : name;
    }

    private static void Say(string notice)
    {
        Notice = notice ?? "";
        if (Notice != "") { Debug.Log("[Co-op] " + Notice); }
        Changed?.Invoke();
    }

    public static void ClearNotice() { if (Notice != "") { Say(""); } }

    // ---------- Open or join ----------

    /// <summary>Opens a game for this PC and the same network.</summary>
    public static bool HostLocal(int port = 0)
    {
        Leave();
        if (port <= 0) { port = CoopSettings.Load().port; }
        try { Begin(new TcpLink(port), true, false); }
        catch (Exception e)
        {
            Debug.LogWarning("[Co-op] " + e.Message);
            Say("Couldn't open a game: another one is already running on this PC.");
            return false;
        }
        caller = new LanFinder(port + 1, true);
        gamePort = port;
        BecomeHost();
        return true;
    }

    private static int gamePort;
    /// <summary>Where the second window on this PC finds this game.</summary>
    public static int LocalPort => gamePort;

    /// <summary>Joins a game on this PC (127.0.0.1) or the same network. "address" or "address:port".</summary>
    public static void JoinLocal(string address, int port = 0)
    {
        Leave();
        address = (address ?? "").Trim();
        if (port <= 0) { port = CoopSettings.Load().port; }
        int colon = address.LastIndexOf(':');
        if (colon > 0 && int.TryParse(address.Substring(colon + 1), out int typed)) { port = typed; address = address.Substring(0, colon); }
        if (address == "") { Say("Type the address of the host first."); return; }
        Begin(new TcpLink(address, port), false, false);
        State = Phase.Connecting;
        Say("");
    }

    /// <summary>Opens a game your Steam friends can join.</summary>
    public static void HostSteam(bool isPrivate = false)
    {
        Leave();
        if (!CoopSteam.Start()) { Say(CoopSteam.Problem); return; }
        State = Phase.Connecting;
        OnSteam = true;
        int mine = ++attempt;
        Say("");
        CoopSteam.OpenLobby(CoopSettings.Load().maxPlayers, isPrivate, ok =>
        {
            if (mine != attempt) { return; } // cancelled meanwhile
            if (!ok) { End(CoopSteam.Problem); return; }
            Begin(CoopSteam.NewHostLink(), true, true);
            BecomeHost();
        });
    }

    /// <summary>Joins a friend's game: through an invite, or from the list of friends.</summary>
    public static void JoinSteam(ulong lobby)
    {
        if (Coop.Online) { CoopHud.Toast("Finish this run first, then accept the invite again."); return; }
        Leave();
        if (!CoopSteam.Start()) { Say(CoopSteam.Problem); return; }
        State = Phase.Connecting;
        OnSteam = true;
        int mine = ++attempt;
        Say("");
        CoopSteam.EnterLobby(lobby, host =>
        {
            if (mine != attempt) { return; }
            if (host == 0) { End(CoopSteam.Problem); return; }
            Begin(CoopSteam.NewClientLink(host), false, true);
            State = Phase.Connecting;
            Say("");
        });
        CoopMenuUI.OpenFromInvite();
    }

    private static int attempt;

    private static void Begin(CoopLink link, bool host, bool steam)
    {
        CoopNet.Reset();
        Link = link;
        IsHost = host;
        OnSteam = steam;
        MyId = 0;
        Players.Clear();
        instance.strangers.Clear();
        instance.hostHeard = Time.unscaledTime;
        link.Connected = instance.OnConnected;
        link.Disconnected = instance.OnDisconnected;
        link.Received = instance.OnReceived;
    }

    private static void BecomeHost()
    {
        string name = MyName;
        Players.Add(new Player { id = 0, name = name == "" ? "Player 1" : name });
        State = Phase.Lobby;
        Difficulty = PlayerPrefs.GetInt("difficultyIndex", 1);
        Say("");
    }

    // ---------- Leaving ----------

    /// <summary>Out of the party. When the host does this, the game is over for everybody.</summary>
    public static void Leave() => End("");

    private static void End(string notice)
    {
        attempt++;
        bool wasRun = State == Phase.Run;
        CoopLink link = Link;
        if (link != null && IsHost) { CoopNet.ToAll(CoopMsg.Bye); }
        Link = null;
        link?.Close();
        caller?.Close();
        caller = null;
        CoopSteam.LeaveLobby();
        State = Phase.Off;
        IsHost = OnSteam = false;
        MyId = 0;
        Players.Clear();
        CoopRun.Stopped(wasRun, notice);
        CoopNet.Reset();
        Say(notice);
    }

    private void OnApplicationQuit() => Leave();

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "MainMenu") { return; }
        bool cutShort = CoopRun.IsLost && State == Phase.Off;
        CoopRun.BackInMenu();
        if (cutShort) { CoopMenuUI.OpenAfterRun(); } // it says why
        if (State != Phase.Run) { return; }
        if (!CoopRun.IsOver) { Leave(); return; } // left through the pause menu
        State = Phase.Lobby;
        Player me = Find(MyId);
        if (me != null) { me.inLobby = true; }
        if (IsHost) { SendRoster(); CoopSteam.SetJoinable(true); } else { CoopNet.ToHost(CoopMsg.InLobby); }
        Changed?.Invoke();
        CoopMenuUI.OpenAfterRun();
    }

    // ---------- The run ----------

    /// <summary>Host: everybody is back from the last run.</summary>
    public static bool CanStart => IsHost && State == Phase.Lobby && Players.Count > 0 && Players.TrueForAll(p => p.inLobby);

    public static void SetDifficulty(int index)
    {
        if (!IsHost) { return; }
        Difficulty = Mathf.Clamp(index, 0, 3);
        SendRoster();
        Changed?.Invoke();
    }

    public static void StartRun()
    {
        if (!CanStart || AsyncLoaderManager.instance == null || AsyncLoaderManager.instance.isTransitioning) { return; }
        CoopSteam.SetJoinable(false);
        CoopNet.ToAll(CoopMsg.StartRun, w => w.Write((byte)Difficulty));
        EnterRun();
    }

    private static void EnterRun()
    {
        State = Phase.Run;
        foreach (Player p in Players) { p.inLobby = false; p.floorWanted = -1; p.built = 0; p.builtFloor = 0; }
        CoopRun.Starting();
        if (GameManager.instance != null) { GameManager.instance.AdjustDifficulty(Difficulty); }
        else { PlayerPrefs.SetInt("difficultyIndex", Difficulty); }
        Time.timeScale = 1f;
        Changed?.Invoke();
        if (AsyncLoaderManager.instance != null) { AsyncLoaderManager.instance.LoadLevel("RoguelikeScene", false); }
        else { SceneManager.LoadScene("RoguelikeScene"); }
    }

    // ---------- Messages ----------

    private void Awake()
    {
        CoopNet.On(CoopMsg.Welcome, false, OnWelcome);
        CoopNet.On(CoopMsg.Reject, false, (from, r) => End(r.ReadString()));
        CoopNet.On(CoopMsg.Roster, false, OnRoster);
        CoopNet.On(CoopMsg.Bye, false, (from, r) => End("The host left the game."));
        CoopNet.On(CoopMsg.Ping, false, (from, r) => { });
        CoopNet.On(CoopMsg.StartRun, false, (from, r) => { Difficulty = r.ReadByte(); EnterRun(); });
        CoopNet.On(CoopMsg.InLobby, false, (from, r) =>
        {
            if (!IsHost || Find(from) == null) { return; }
            Find(from).inLobby = true;
            SendRoster();
            Changed?.Invoke();
        });
        CoopNet.On(CoopMsg.Toast, false, (from, r) => CoopHud.Toast(r.ReadString()));
    }

    private void OnConnected(int peer)
    {
        if (IsHost) { strangers[peer] = Time.unscaledTime; return; } // waits for its Hello
        CoopNet.ToHost(CoopMsg.Hello, w =>
        {
            w.Write(Protocol);
            w.Write(Application.version);
            w.Write(MyName);
            w.Write(CoopEnemies.CatalogKey);
        });
    }

    private void OnDisconnected(int peer)
    {
        if (!IsHost)
        {
            End(State == Phase.Connecting ? "No game found there." : "Lost the connection to the host.");
            return;
        }
        strangers.Remove(peer);
        Player gone = Players.Find(p => p.peer == peer && p.id != 0);
        if (gone == null) { return; }
        Players.Remove(gone);
        SendRoster();
        Changed?.Invoke();
        string text = gone.name + " left the game.";
        CoopHud.Toast(text);
        CoopNet.ToAll(CoopMsg.Toast, w => w.Write(text));
        CoopRun.PlayerLeft(gone.id);
    }

    private void OnReceived(int peer, byte[] data, int length)
    {
        CoopLink link = Link;
        if (link == null) { return; }
        if (!IsHost)
        {
            hostHeard = Time.unscaledTime;
            CoopNet.Received(link, 0, data, length);
            return;
        }
        Player p = Players.Find(x => x.peer == peer && x.id != 0);
        if (p != null) { p.heard = Time.unscaledTime; CoopNet.Received(link, p.id, data, length); }
        else if (length > 5 && data[0] == (byte)CoopMsg.Hello && strangers.ContainsKey(peer)) { LetIn(peer, data, length); }
    }

    private void LetIn(int peer, byte[] data, int length)
    {
        strangers.Remove(peer);
        var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data, 5, length - 5, false));
        string no = null, name = "";
        try
        {
            int protocol = r.ReadInt32();
            string version = r.ReadString();
            name = Clean(r.ReadString());
            string catalog = r.ReadString();
            if (protocol != Protocol || version != Application.version || catalog != CoopEnemies.CatalogKey) { no = "You need the same version of the game as the host."; }
            else if (State != Phase.Lobby) { no = "Their run has already started. Try again when it's over."; }
            else if (Players.Count >= CoopSettings.Load().maxPlayers) { no = "That game is full."; }
        }
        catch (Exception) { no = "You need the same version of the game as the host."; }

        if (no != null)
        {
            SendTo(peer, CoopMsg.Reject, w => w.Write(no));
            Link.Drop(peer);
            return;
        }

        int id = 1;
        while (Find(id) != null) { id++; }
        if (name == "" || Players.Exists(p => p.name == name)) { name = name == "" ? "Player " + (id + 1) : name + " " + (id + 1); }
        var player = new Player { id = id, name = name, peer = peer, heard = Time.unscaledTime };
        Players.Add(player);
        SendTo(peer, CoopMsg.Welcome, w => w.Write((byte)id));
        SendRoster();
        Changed?.Invoke();
    }

    // To somebody who isn't in the party (yet)
    private static void SendTo(int peer, CoopMsg msg, Action<System.IO.BinaryWriter> body)
    {
        var stream = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(stream);
        w.Write(new byte[] { (byte)msg, 0, 0, 0, 0 });
        body(w);
        w.Flush();
        Link.Send(peer, stream.GetBuffer(), (int)stream.Length, true);
    }

    private void OnWelcome(int from, System.IO.BinaryReader r)
    {
        if (IsHost) { return; }
        MyId = r.ReadByte();
        State = Phase.Lobby;
        Say("");
    }

    private static void SendRoster()
    {
        if (!IsHost) { return; }
        CoopNet.ToAll(CoopMsg.Roster, w =>
        {
            w.Write((byte)Difficulty);
            w.Write((byte)Players.Count);
            foreach (Player p in Players) { w.Write((byte)p.id); w.Write(p.name); w.Write(p.inLobby); }
        });
    }

    private void OnRoster(int from, System.IO.BinaryReader r)
    {
        if (IsHost) { return; }
        Difficulty = r.ReadByte();
        var before = new List<Player>(Players);
        Players.Clear();
        for (int n = r.ReadByte(); n > 0; n--) { Players.Add(new Player { id = r.ReadByte(), name = r.ReadString(), inLobby = r.ReadBoolean() }); }
        Changed?.Invoke();
        foreach (Player p in before) { if (Find(p.id) == null) { CoopRun.PlayerLeft(p.id); } }
    }

    // ---------- Every frame ----------

    private void Update()
    {
        CoopSteam.Tick();
        Link?.Poll();
        if (Link == null || State == Phase.Off) { return; }

        if (IsHost && State == Phase.Lobby && caller != null)
        {
            caller.Call(Players[0].name, gamePort, Players.Count, CoopSettings.Load().maxPlayers);
        }

        float now = Time.unscaledTime;
        if (now >= nextPing)
        {
            nextPing = now + PingEvery;
            if (IsHost) { CoopNet.ToAll(CoopMsg.Ping); }
            else if (State != Phase.Connecting) { CoopNet.ToHost(CoopMsg.Ping); }

            if (Time.unscaledDeltaTime > 2f) // this PC itself was busy: give the others their time back
            {
                hostHeard = now;
                foreach (Player p in Players) { p.heard = now; }
            }
            if (IsHost)
            {
                foreach (Player p in new List<Player>(Players)) { if (p.id != 0 && now - p.heard > SilentFor) { Link?.Drop(p.peer); } }
                foreach (int peer in new List<int>(strangers.Keys)) { if (now - strangers[peer] > 15f) { strangers.Remove(peer); Link?.Drop(peer); } }
            }
            else if (now - hostHeard > SilentFor) { End("Lost the connection to the host."); return; }
        }

        if (State == Phase.Run) { CoopRun.Tick(); }
    }
}
