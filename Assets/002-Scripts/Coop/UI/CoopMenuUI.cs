using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The co-op screen of the main menu: how to play together, the games found, and the lobby.
/// Edit the prefab Resources/Coop/CoopMenu as you like; the buttons are connected here.
/// </summary>
public class CoopMenuUI : MonoBehaviour
{
    public const string PrefabPath = "Coop/CoopMenu";

    [Header("All pages")]
    public TMP_Text titleText;
    [Tooltip("What went wrong, or what to do next.")]
    public TMP_Text noticeText;
    public Button backButton;
    public TMP_Text backLabel;

    [Header("Page 1: how to play together")]
    public GameObject startPage;
    public Button splitScreenButton;
    public Button hostNetworkButton;
    public Button joinNetworkButton;
    public Button hostSteamButton;
    public Button joinSteamButton;
    [Tooltip("Explains the button that is selected.")]
    public TMP_Text hintText;
    public TMP_InputField nameField;

    [Header("Page 2: games found")]
    public GameObject findPage;
    public TMP_Text findText;
    public RectTransform findList;
    [Tooltip("Follows the selected button when the list is long.")]
    public ScrollRect findScroll;
    [Tooltip("Copied once per game. Kept switched off in the prefab.")]
    public Button gameTemplate;
    [Tooltip("Only on the same network: type the address of the host.")]
    public GameObject addressRow;
    public TMP_InputField addressField;
    public Button addressButton;

    [Header("Page 3: the lobby")]
    public GameObject lobbyPage;
    public RectTransform playerList;
    [Tooltip("Copied once per player. Kept switched off in the prefab.")]
    public CoopPlayerRow playerTemplate;
    public TMP_Text howToJoinText;
    [Tooltip("Easy to hardest. Only the host can press them.")]
    public Button[] difficultyButtons;
    public Button inviteButton;
    public Button secondPlayerButton;
    public Button startButton;
    public TMP_Text startLabel;

    [Header("Texts")]
    public string splitScreenHint = "Two players on this PC. Player 2 plays with a controller in a second window next to yours.";
    public string hostNetworkHint = "Open a game for players in the same home network.";
    public string joinNetworkHint = "Join a game in the same home network.";
    public string hostSteamHint = "Open a game on Steam. Your Steam friends can join, or you invite them.";
    public string joinSteamHint = "Join a Steam friend who has opened a game.";

    private enum Page { Start, FindLan, FindSteam, Lobby, Invite }

    private static CoopMenuUI instance;
    public static bool IsOpen => instance != null;

    private Page page;
    private Selectable returnTo;
    private LanFinder finder;
    private readonly List<Button> games = new List<Button>();
    private readonly List<CoopPlayerRow> players = new List<CoopPlayerRow>();
    private string shownGames = "?";
    private float nextLook;
    private string ownNotice = "";
    private float ownNoticeUntil;

    // ---------- Opening and closing ----------

    public static void Open(Selectable returnTo)
    {
        if (instance != null) { return; }
        CoopMenuUI prefab = Resources.Load<CoopMenuUI>(PrefabPath);
        if (prefab == null) { Debug.LogError("[Co-op] Missing prefab Resources/" + PrefabPath + " (Tools > Co-op > Build Missing Parts creates it)."); return; }
        instance = Instantiate(prefab);
        instance.name = "Co-op Menu";
        instance.returnTo = returnTo;
    }

    public static void OpenFromInvite()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu") { Open(null); }
    }

    public static void OpenAfterRun() => OpenFromInvite();

    private void Close()
    {
        Selectable back = returnTo;
        instance = null;
        Destroy(gameObject);
        if (back != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(back.gameObject); }
    }

    private void Awake()
    {
        if (gameTemplate != null) { gameTemplate.gameObject.SetActive(false); }
        if (playerTemplate != null) { playerTemplate.gameObject.SetActive(false); }

        Press(backButton, Back);
        Press(splitScreenButton, StartSecondPlayer);
        Press(secondPlayerButton, StartSecondPlayer);
        Press(hostNetworkButton, () => CoopSession.HostLocal());
        Press(joinNetworkButton, () => Show(Page.FindLan));
        Press(hostSteamButton, () => CoopSession.HostSteam());
        Press(joinSteamButton, FindSteam);
        Press(addressButton, () => CoopSession.JoinLocal(addressField != null ? addressField.text : ""));
        Press(inviteButton, () => { if (!CoopSteam.OpenInvite()) { Show(Page.Invite); } }); // no Steam overlay (started outside Steam): a list of our own
        Press(startButton, CoopSession.StartRun);
        for (int i = 0; i < difficultyButtons.Length; i++) { int index = i; Press(difficultyButtons[i], () => CoopSession.SetDifficulty(index)); }

        if (nameField != null)
        {
            nameField.characterLimit = 20;
            nameField.text = CoopSession.MyName;
            nameField.onEndEdit.AddListener(t => CoopSession.MyName = t);
        }
        if (addressField != null)
        {
            addressField.text = PlayerPrefs.GetString("Coop.Address", "");
            addressField.onEndEdit.AddListener(t => PlayerPrefs.SetString("Coop.Address", t.Trim()));
        }
    }

    private static void Press(Button b, UnityEngine.Events.UnityAction what) { if (b != null) { b.onClick.AddListener(what); } }

    private void Start() => Show(Where());

    private void OnEnable() => CoopSession.Changed += OnChanged;
    private void OnDisable() { CoopSession.Changed -= OnChanged; finder?.Close(); finder = null; }
    private void OnDestroy() { if (instance == this) { instance = null; } }

    // ---------- Pages ----------

    private Page Where() => CoopSession.State == CoopSession.Phase.Lobby ? (page == Page.Invite ? page : Page.Lobby) : page == Page.Lobby || page == Page.Invite ? Page.Start : page;

    private void OnChanged()
    {
        if (CoopSession.State == CoopSession.Phase.Run) { return; } // the run is loading: nothing changes on the screen any more
        if (Where() != page) { Show(Where()); } else { Refresh(); }
    }

    private void Show(Page next)
    {
        page = next;
        if (startPage != null) { startPage.SetActive(page == Page.Start); }
        if (findPage != null) { findPage.SetActive(page == Page.FindLan || page == Page.FindSteam || page == Page.Invite); }
        if (lobbyPage != null) { lobbyPage.SetActive(page == Page.Lobby); }
        if (addressRow != null) { addressRow.SetActive(page == Page.FindLan); }

        if (page != Page.FindLan) { finder?.Close(); finder = null; }
        else if (finder == null) { finder = new LanFinder(CoopSettings.Load().port + 1, false); }
        shownGames = "?";
        nextLook = 0f;
        Refresh();

        Selectable first = page == Page.Start ? splitScreenButton : page == Page.Lobby ? (CoopSession.IsHost ? startButton : backButton) : backButton;
        Select(first);
    }

    // The mouse needs nothing selected, the keyboard and a controller do
    private static void Select(Selectable s)
    {
        if (EventSystem.current == null) { return; }
        EventSystem.current.SetSelectedGameObject(s != null && UIInputMode.IsNavigation ? s.gameObject : null);
    }

    private void Back()
    {
        if (page == Page.Invite) { Show(Page.Lobby); return; }
        if (CoopSession.State != CoopSession.Phase.Off) { CoopSession.Leave(); page = Page.Start; Show(Page.Start); return; }
        CoopSession.ClearNotice();
        if (page == Page.Start) { Close(); } else { Show(Page.Start); }
    }

    private void StartSecondPlayer()
    {
        string problem = CoopStart.StartSecond();
        if (problem != "") { Tell(problem); }
    }

    private void FindSteam()
    {
        if (!CoopSteam.Start()) { Tell(CoopSteam.Problem); return; }
        Show(Page.FindSteam);
    }

    private void Tell(string text)
    {
        ownNotice = text;
        ownNoticeUntil = Time.unscaledTime + 6f;
        Refresh();
    }

    // ---------- What is on the pages ----------

    private void Refresh()
    {
        bool connecting = CoopSession.State == CoopSession.Phase.Connecting;
        if (noticeText != null)
        {
            string text = ownNotice != "" ? ownNotice : connecting ? "Connecting..." : CoopSession.Notice;
            if (noticeText.text != text) { noticeText.text = text; }
        }
        if (backLabel != null) { backLabel.text = page == Page.Lobby ? "Leave" : connecting ? "Cancel" : "Back"; }
        foreach (Button b in new[] { splitScreenButton, hostNetworkButton, joinNetworkButton, hostSteamButton, joinSteamButton }) { if (b != null) { b.interactable = !connecting; } }

        if (titleText != null) { titleText.text = page == Page.Lobby ? "LOBBY" : page == Page.FindLan ? "GAMES ON THIS NETWORK" : page == Page.FindSteam ? "GAMES OF STEAM FRIENDS" : page == Page.Invite ? "INVITE A STEAM FRIEND" : "CO-OP"; }
        if (page == Page.Lobby) { RefreshLobby(); }
    }

    private void RefreshLobby()
    {
        CoopSettings s = CoopSettings.Load();
        int n = 0;
        foreach (CoopSession.Player p in CoopSession.Players)
        {
            if (playerTemplate == null) { break; }
            if (n == players.Count) { players.Add(Instantiate(playerTemplate, playerList != null ? playerList : playerTemplate.transform.parent)); }
            players[n].gameObject.SetActive(true);
            string status = !p.inLobby ? "Still in the last run" : p.id == 0 ? "Host" : "Ready";
            players[n].Show(p.id == CoopSession.MyId ? p.name + "  (you)" : p.name, status, s.ColorOf(p.id));
            n++;
        }
        for (int i = n; i < players.Count; i++) { players[i].gameObject.SetActive(false); }

        bool host = CoopSession.IsHost;
        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            if (difficultyButtons[i] == null) { continue; }
            bool chosen = i == CoopSession.Difficulty;
            difficultyButtons[i].interactable = host;
            TMP_Text label = difficultyButtons[i].GetComponentInChildren<TMP_Text>(true);
            if (label != null) { label.color = chosen ? MetaUI.Gold : MetaUI.Dim; }
        }
        if (howToJoinText != null)
        {
            howToJoinText.text = !host ? "The host starts the run."
                : CoopSession.OnSteam ? "Your Steam friends can join now."
                : CoopStart.SplitScreen ? "Player 1: keyboard and mouse.   Player 2: controller."
                : "Others on this network see your game. Address: " + LanFinder.MyAddress();
        }
        if (inviteButton != null) { inviteButton.gameObject.SetActive(host && CoopSession.OnSteam); }
        if (secondPlayerButton != null) { secondPlayerButton.gameObject.SetActive(host && !CoopSession.OnSteam && !CoopStart.SplitScreen); }
        if (startButton != null) { startButton.gameObject.SetActive(host); startButton.interactable = CoopSession.CanStart; }
        if (startLabel != null) { startLabel.text = CoopSession.Players.Count > 1 ? "Start the run" : "Start alone"; }
    }

    private void Update()
    {
        if (ownNotice != "" && Time.unscaledTime > ownNoticeUntil) { ownNotice = ""; Refresh(); }

        bool typing = nameField != null && nameField.isFocused || addressField != null && addressField.isFocused;
        InputSchemeManager input = InputSchemeManager.instance;
        if (!typing && input != null && input.IsCancelPressed)
        {
            input.IsCancelPressed = false;
            Back();
            return;
        }

        // The buttons of the main menu behind this screen are out of reach
        EventSystem es = EventSystem.current;
        if (es != null)
        {
            GameObject on = es.currentSelectedGameObject;
            if (UIInputMode.IsNavigation && (on == null || !on.activeInHierarchy || !on.transform.IsChildOf(transform)))
            {
                Select(page == Page.Start ? splitScreenButton : page == Page.Lobby && CoopSession.IsHost ? startButton : games.Count > 0 && games[0].gameObject.activeSelf ? games[0] : backButton);
            }
        }

        if (es != null && UIInputMode.IsNavigation && page != Page.Start && page != Page.Lobby) { ScrollTo(es.currentSelectedGameObject); }

        if (page == Page.Start) { ShowHint(); }
        else if (page != Page.Lobby && Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + (page == Page.FindLan ? 0.5f : 2f);
            ShowGames();
        }
    }

    private void ScrollTo(GameObject selected)
    {
        if (findScroll == null || selected == null || !selected.transform.IsChildOf(findScroll.content)) { return; }
        float view = findScroll.viewport.rect.height, all = findScroll.content.rect.height;
        if (all <= view) { return; }
        var row = (RectTransform)selected.transform;
        float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y), bottom = top + row.rect.height;
        Vector2 at = findScroll.content.anchoredPosition;
        at.y = Mathf.Clamp(Mathf.Clamp(at.y, bottom - view, top), 0f, all - view);
        findScroll.content.anchoredPosition = at;
    }

    private Button hovered;

    private void ShowHint()
    {
        if (hintText == null) { return; }
        Button on = null;
        foreach (Button b in new[] { splitScreenButton, hostNetworkButton, joinNetworkButton, hostSteamButton, joinSteamButton })
        {
            if (b == null) { continue; }
            if (UIInputMode.IsPointer)
            {
                UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, mouse.position.ReadValue(), null)) { on = b; }
            }
            else if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == b.gameObject) { on = b; }
        }
        if (on != null) { hovered = on; }
        string text = hovered == splitScreenButton ? splitScreenHint : hovered == hostNetworkButton ? hostNetworkHint : hovered == joinNetworkButton ? joinNetworkHint
            : hovered == hostSteamButton ? hostSteamHint : hovered == joinSteamButton ? joinSteamHint : "";
        if (hintText.text != text) { hintText.text = text; }
    }

    private void ShowGames()
    {
        var found = new List<(string text, UnityEngine.Events.UnityAction join)>();
        if (page == Page.FindLan && finder != null)
        {
            finder.Listen();
            foreach (LanFinder.Game g in finder.Games) { string at = g.address + ":" + g.port; found.Add(($"{g.name}    {g.players} / {g.maxPlayers}", () => CoopSession.JoinLocal(at))); }
        }
        else if (page == Page.FindSteam)
        {
            foreach (CoopSteam.FriendGame g in CoopSteam.FriendGames()) { ulong lobby = g.lobby; found.Add(($"{g.name}    {g.players} / {CoopSettings.Load().maxPlayers}", () => CoopSession.JoinSteam(lobby))); }
        }
        else if (page == Page.Invite)
        {
            foreach ((ulong id, string friend) in CoopSteam.OnlineFriends())
            {
                ulong to = id;
                string who = friend.Replace("<", "").Replace(">", "");
                found.Add((who, () => Tell(CoopSteam.Invite(to) ? who + " has got an invite." : "Couldn't send the invite.")));
            }
            found.Sort((a, b) => string.Compare(a.text, b.text, System.StringComparison.CurrentCultureIgnoreCase));
        }

        string all = string.Join("\n", found.ConvertAll(f => f.text));
        if (findText != null)
        {
            findText.text = page == Page.Invite ? (found.Count > 0 ? "Who gets an invite?" : "None of your Steam friends is online.")
                : found.Count > 0 ? "Choose a game:" : page == Page.FindLan ? "Looking for games...  The host chooses \"Host on this network\"." : "None of your friends has opened a game yet. You can also accept a Steam invite.";
        }
        if (all == shownGames) { return; }
        shownGames = all;
        for (int i = 0; i < found.Count && gameTemplate != null; i++)
        {
            if (i == games.Count) { games.Add(Instantiate(gameTemplate, findList != null ? findList : gameTemplate.transform.parent)); }
            Button b = games[i];
            b.gameObject.SetActive(true);
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { label.text = found[i].text; }
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(found[i].join);
        }
        for (int i = found.Count; i < games.Count; i++) { games[i].gameObject.SetActive(false); }
        if (found.Count > 0 && (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == backButton?.gameObject)) { Select(games[0]); }
    }
}
