using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Play-mode check of the minimap's secret tunnels: enters Play mode (the open scene), waits for the dungeon, puts the
/// player in the middle of a loop tunnel, counts the tunnel pieces shown on the minimap and takes a screenshot, then
/// puts the player back where they were and checks the pieces are hidden again, and leaves Play mode.
/// Create Library/PrisonDecor/minimap_test_request.txt. Report: minimap_test.txt (+ minimap_inside.png / _outside.png).
/// </summary>
public static class MinimapTunnelPlayTest
{
    private const string Request = "Library/PrisonDecor/minimap_test_request.txt";
    private const string Report = "Library/PrisonDecor/minimap_test.txt";
    private const string Key = "MinimapTunnelPlayTest_";

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static int Step { get => SessionState.GetInt(Key + "step", 0); set => SessionState.SetInt(Key + "step", value); }
    private static double At { get => double.Parse(SessionState.GetString(Key + "at", "0")); set => SessionState.SetString(Key + "at", value.ToString("R")); }
    private static string Log { get => SessionState.GetString(Key + "log", ""); set => SessionState.SetString(Key + "log", value); }
    private static Vector3 Home
    {
        get => new Vector3(SessionState.GetFloat(Key + "hx", 0f), SessionState.GetFloat(Key + "hy", 0f), SessionState.GetFloat(Key + "hz", 0f));
        set { SessionState.SetFloat(Key + "hx", value.x); SessionState.SetFloat(Key + "hy", value.y); SessionState.SetFloat(Key + "hz", value.z); }
    }

    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextPoll) { return; }
        nextPoll = now + 0.25;

        if (Step == 0)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            File.Delete(Request);
            Log = "";
            Step = 1;
            At = now;
            EditorApplication.isPlaying = true;
            return;
        }
        if (Step == 9) // back in edit mode: write the report
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            File.WriteAllText(Report, Log);
            Step = 0;
            return;
        }
        if (!EditorApplication.isPlaying)
        {
            if (now - At > 120) { Note("gave up: not in Play mode"); Finish(); }
            return;
        }

        PlayerController player = PlayerController.instance;
        switch (Step)
        {
            case 1: // wait for the dungeon (and a moment for the minimap to build)
                if (RoguelikeManager.IsDungeonReady && player != null && LoopTunnel.All.Count > 0 && now - At > 4)
                {
                    LoopTunnel t = LoopTunnel.All.OrderByDescending(x => x.volumes.Sum(b => b.size.x * b.size.z)).First();
                    Home = player.transform.position;
                    Bounds mid = t.volumes[t.volumes.Length / 2];
                    Note($"floor ready: {LoopTunnel.All.Count} tunnel(s); using {t.name} ({t.volumes.Length} pieces)");
                    Note("before entering: " + Count());
                    Teleport(player, new Vector3(mid.center.x, mid.min.y + 0.3f, mid.center.z));
                    Step = 2;
                    At = now;
                }
                else if (now - At > 60) { Note($"gave up waiting: ready {RoguelikeManager.IsDungeonReady}, player {player != null}, tunnels {LoopTunnel.All.Count}"); Finish(); }
                break;
            case 2: // inside
                if (now - At < 1.2) { break; }
                Note($"inside: player in a tunnel {LoopTunnel.All.Any(x => x.PlayerInside)}; " + Count());
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/minimap_inside.png");
                Step = 3;
                At = now;
                break;
            case 3: // back out
                if (now - At < 0.6) { break; }
                if (player != null) { Teleport(player, Home); }
                Step = 4;
                At = now;
                break;
            case 4:
                if (now - At < 1.2) { break; }
                Note($"after leaving: player in a tunnel {LoopTunnel.All.Any(x => x.PlayerInside)}; " + Count());
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/minimap_outside.png");
                Step = 5;
                At = now;
                break;
            case 5:
                if (now - At < 0.8) { break; }
                Finish();
                break;
        }
    }

    // Tunnel pieces and ends on the minimap that are drawn right now
    private static string Count()
    {
        GameObject map = GameObject.Find("Minimap");
        if (map == null) { return "no minimap"; }
        Transform layer = map.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Tunnels");
        if (layer == null) { return "no tunnel layer"; }
        Image[] all = layer.GetComponentsInChildren<Image>(true);
        int pieces = all.Count(i => i.name == "Tunnel"), ends = all.Count(i => i.name == "Tunnel End");
        int shownPieces = all.Count(i => i.name == "Tunnel" && i.enabled && i.color.a > 0.05f);
        int shownEnds = all.Count(i => i.name == "Tunnel End" && i.enabled && i.color.a > 0.05f);
        float alpha = map.GetComponent<CanvasGroup>() != null ? map.GetComponent<CanvasGroup>().alpha : -1f;
        return $"minimap tunnel pieces shown {shownPieces}/{pieces}, ends shown {shownEnds}/{ends} (minimap alpha {alpha:0.##})";
    }

    private static void Teleport(PlayerController player, Vector3 feet)
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        float offset = cc != null ? player.transform.position.y - cc.bounds.min.y : 0f;
        if (cc != null) { cc.enabled = false; }
        player.transform.position = feet + Vector3.up * (offset + 0.05f);
        if (cc != null) { cc.enabled = true; }
        Physics.SyncTransforms();
    }

    private static void Note(string line) { Log = Log + line + "\n"; }

    private static void Finish()
    {
        Step = 9;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; }
    }
}
