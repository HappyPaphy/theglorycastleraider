using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Play-mode check of the exit doors and the floor-start banners:
/// 1. captures the game view facing a route exit door (its name and icon) from 3 m and from 1.1 m (where it can be
///    used), then the normal exit door; checks which door counts as the one the player is at;
/// 2. opens / closes the loadout screen there (the proceed prompt must hide while it's open);
/// 3. presses Q (the proceed button) at the route door: the door swings open, its route is taken and Floor 1-1 is
///    rebuilt with it; times the "Floor X-Y" title against the route's arrival banner (banner only after the title).
/// Create Library/PrisonDecor/route_timing_request.txt. Report: route_timing.txt (+ door_*.png, route_title.png,
/// route_banner.png, route_loadout.png). The rebuilt floor stays Floor 1-1, so no new floor record is saved.
/// </summary>
public static class RouteTimingPlayTest
{
    private const string Request = "Library/PrisonDecor/route_timing_request.txt";
    private const string Report = "Library/PrisonDecor/route_timing.txt";
    private const string Key = "RouteTimingPlayTest_";
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private static double nextPoll;

    // Timing samples (only used during Play mode)
    private static bool sawNotReady, sawTitle, shotTitle, shotBanner;
    private static double t0 = -1, titleOn = -1, titleFull = -1, titleOff = -1, bannerOn = -1, bannerFull = -1, bannerOff = -1, lastSample;
    private static int overlapFrames;
    private static float maxTitleWhileBanner;
    private static RouteExit exitUsed, normalDoor;
    private static float promptMax;

    private static float Prompt(RoguelikeManager mgr)
    {
        var g = mgr != null ? (CanvasGroup)typeof(RoguelikeManager).GetField("canvasGroup_ProceedNextFloor", Private).GetValue(mgr) : null;
        return g != null ? g.alpha : -1f;
    }

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static int Step { get => SessionState.GetInt(Key + "step", 0); set => SessionState.SetInt(Key + "step", value); }
    private static double At { get => double.Parse(SessionState.GetString(Key + "at", "0")); set => SessionState.SetString(Key + "at", value.ToString("R")); }
    private static string Log { get => SessionState.GetString(Key + "log", ""); set => SessionState.SetString(Key + "log", value); }

    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (Step != 6 && now < nextPoll) { return; } // step 6 samples every frame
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
        if (Step == 9)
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
        RoguelikeManager mgr = RoguelikeManager.instance;
        switch (Step)
        {
            case 1: // Floor 1-1 ready, its title gone, doors set up
                if (RoguelikeManager.IsDungeonReady && player != null && mgr != null && now - At > 5 && !RoguelikeManager.IsFloorTitleShowing)
                {
                    RouteExit[] doors = Object.FindObjectsByType<RouteExit>(FindObjectsSortMode.None);
                    RouteExit[] routes = doors.Where(d => d.Route != null).ToArray();
                    normalDoor = doors.FirstOrDefault(d => d.Route == null && !d.isRouteDoor);
                    Note($"floor ready: {doors.Length} exit door(s), {routes.Length} with a route ({string.Join(", ", routes.Select(d => d.Route.title))});" +
                         $" normal door {(normalDoor != null ? normalDoor.GetComponentInParent<DunGen.Tile>()?.name : "none")}; last room has its door {FloorRoutes.LastRoomHasDoor}");
                    if (routes.Length > 0)
                    {
                        exitUsed = routes.OrderByDescending(e => e.icon != null && e.icon.enabled).First(); // one with an icon if any
                        Note($"route door in {exitUsed.GetComponentInParent<DunGen.Tile>()?.name}: name '{(exitUsed.banner != null ? exitUsed.banner.text : "")}'" +
                             $" shown {(exitUsed.banner != null && exitUsed.banner.gameObject.activeInHierarchy)} at {(exitUsed.banner != null ? exitUsed.banner.transform.position.y - exitUsed.transform.position.y : -1f):0.00} m," +
                             $" icon shown {(exitUsed.icon != null && exitUsed.icon.enabled)}");
                        Teleport(player, Front(exitUsed, 3f));
                        Face(player, exitUsed);
                        Step = 2;
                    }
                    else { Step = 5; }
                    At = now;
                }
                else if (now - At > 60) { Note($"gave up waiting for the floor: ready {RoguelikeManager.IsDungeonReady}"); Finish(); }
                break;
            case 2: // 3 m away: too far to use it
                if (now - At < 0.8) { break; }
                Capture(player, exitUsed, "Library/PrisonDecor/door_route_far.png");
                Note($"  at 3 m: counts as at the door {FloorRoutes.ExitUnderPlayer == exitUsed}, door prompt {Shown(exitUsed)}");
                Step = 4;
                At = now;
                break;
            case 4: // the capture is taken at the end of a later frame: move only after it
                if (now - At < 0.5) { break; }
                Teleport(player, Front(exitUsed, 1.1f));
                Face(player, exitUsed);
                Step = 3;
                At = now;
                break;
            case 3: // in front of it
                if (now - At < 0.8) { break; }
                Capture(player, exitUsed, "Library/PrisonDecor/door_route_near.png");
                Note($"  at 1.1 m: counts as at the door {FloorRoutes.ExitUnderPlayer == exitUsed}, door prompt {Shown(exitUsed)}, proceed prompt alpha {Prompt(mgr):0.00}");
                Step = normalDoor != null ? 20 : 10;
                At = now;
                break;
            case 20: // the normal exit door
                if (now - At < 0.5) { break; }
                Teleport(player, Front(normalDoor, 1.1f));
                Face(player, normalDoor);
                Step = 21;
                At = now;
                break;
            case 21:
                if (now - At < 0.8) { break; }
                Capture(player, normalDoor, "Library/PrisonDecor/door_normal.png");
                Note($"  normal door at 1.1 m: counts as at the door {FloorRoutes.ExitUnderPlayer == normalDoor}, door prompt {Shown(normalDoor)}, name shown {(normalDoor.banner != null && normalDoor.banner.gameObject.activeInHierarchy)}");
                Step = 22;
                At = now;
                break;
            case 22: // back to the route door
                if (now - At < 0.5) { break; }
                Teleport(player, Front(exitUsed, 1.1f));
                Face(player, exitUsed);
                Step = 10;
                At = now;
                break;
            case 10: // the loadout / inventory screen
                if (now - At < 0.5) { break; }
                if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.OpenScreen(); Step = 11; }
                else { Note("no EquipmentLoadOut: loadout screen not checked"); Step = 5; }
                At = now;
                break;
            case 11:
                if (now - At < 1.0) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/route_loadout.png");
                Note($"shot route_loadout.png (loadout screen open; proceed prompt alpha {Prompt(mgr):0.00})");
                Step = 12;
                At = now;
                break;
            case 12:
                if (now - At < 0.5) { break; }
                EquipmentLoadOut.instance.CloseScreen();
                Step = 13;
                At = now;
                promptMax = 0f;
                break;
            case 13: // the prompt comes back once the screen is closed (still on the exit)
                promptMax = Mathf.Max(promptMax, Prompt(mgr));
                if (now - At < 1.5) { break; }
                Note($"after closing: proceed prompt back (max alpha {promptMax:0.00}), still on the exit {FloorRoutes.ExitUnderPlayer == exitUsed}, floor not left {RoguelikeManager.IsDungeonReady}");
                Step = 5;
                At = now;
                break;
            case 5: // press Q at the route door: it opens, its route is taken and Floor 1-1 is rebuilt with it
            {
                if (mgr == null || InputSchemeManager.instance == null) { Note("no manager / input"); Finish(); break; }
                if (exitUsed == null)
                {
                    FloorRouteSettings s = FloorRouteSettings.Current;
                    FloorRouteSettings.Route route = s != null ? s.routes.FirstOrDefault(r => r != null) : null;
                    if (route == null) { Note("no route to take"); Finish(); break; }
                    FloorRoutes.Choose(route);
                    typeof(RoguelikeManager).GetField("isProceedNextFloorOnce", Private).SetValue(mgr, true);
                    mgr.StartCoroutine((IEnumerator)typeof(RoguelikeManager).GetMethod("ProceedToNextFloor", Private).Invoke(mgr, new object[] { 0f }));
                    Note($"no route door: took route '{route.title}' directly");
                }
                else
                {
                    Note($"  before Q: counts as at the door {FloorRoutes.ExitUnderPlayer == exitUsed}");
                    InputSchemeManager.instance.IsMinimapPressed = true; // read by RoguelikeManager next frame
                }
                mgr.dungeonIndex = -1; // ProceedToNextFloor steps it up: Floor 1-1 again
                typeof(RoguelikeManager).GetField("isSkippingFloor", Private).SetValue(mgr, true);
                sawNotReady = sawTitle = shotTitle = shotBanner = false;
                t0 = titleOn = titleFull = titleOff = bannerOn = bannerFull = bannerOff = -1;
                overlapFrames = 0;
                maxTitleWhileBanner = 0f;
                lastSample = 0;
                Step = exitUsed != null ? 14 : 6;
                At = now;
                break;
            }
            case 14: // the door swinging open (the screen fades out after it)
                if (now - At < 0.2) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/door_open.png");
                Note($"  after Q: door open {exitUsed.IsOpen}, hinge turned {Mathf.DeltaAngle(0f, exitUsed.hinge != null ? exitUsed.hinge.localEulerAngles.y : 0f):0} deg," +
                     $" route taken '{(FloorRoutes.Current != null ? FloorRoutes.Current.title : "none")}' (door's '{(exitUsed.Route != null ? exitUsed.Route.title : "none")}')");
                Step = 6;
                break;
            case 6: // every frame: the title's and the banner's alpha
                Sample(mgr, now);
                break;
            case 7:
                if (now - At > 0.5) { Finish(); }
                break;
        }
    }

    private static void Sample(RoguelikeManager mgr, double now)
    {
        if (!RoguelikeManager.IsDungeonReady) { sawNotReady = true; }
        if (t0 < 0)
        {
            if (sawNotReady && RoguelikeManager.IsDungeonReady) { t0 = now; Note("new floor ready (t = 0)"); }
            else if (now - At > 40) { Note("gave up: the new floor never got ready"); Step = 7; At = now; }
            return;
        }
        double t = now - t0;
        var titleGroup = (CanvasGroup)typeof(RoguelikeManager).GetField("canvasGroup_TextFloorIndex", Private).GetValue(mgr);
        RouteHUD hud = Object.FindFirstObjectByType<RouteHUD>();
        float title = titleGroup != null ? titleGroup.alpha : -1f;
        float banner = hud != null && hud.arrival != null ? hud.arrival.alpha : -1f;

        if (titleOn < 0 && title > 0.02f) { titleOn = t; sawTitle = true; }
        if (titleFull < 0 && title > 0.98f) { titleFull = t; }
        if (sawTitle && titleOff < 0 && title <= 0.02f) { titleOff = t; }
        if (bannerOn < 0 && banner > 0.02f) { bannerOn = t; }
        if (bannerFull < 0 && banner > 0.98f) { bannerFull = t; }
        if (bannerOn >= 0 && bannerOff < 0 && banner <= 0.02f) { bannerOff = t; }
        if (title > 0.02f && banner > 0.02f) { overlapFrames++; maxTitleWhileBanner = Mathf.Max(maxTitleWhileBanner, title); }

        if (!shotTitle && titleFull >= 0 && t - titleFull > 0.3)
        {
            shotTitle = true;
            ScreenCapture.CaptureScreenshot("Library/PrisonDecor/route_title.png");
            Note($"t {t:0.00}: title shot (title {title:0.00}, banner {banner:0.00})");
        }
        if (!shotBanner && bannerFull >= 0 && t - bannerFull > 0.3)
        {
            shotBanner = true;
            ScreenCapture.CaptureScreenshot("Library/PrisonDecor/route_banner.png");
            Note($"t {t:0.00}: banner shot (title {title:0.00}, banner {banner:0.00})");
        }
        if (t - lastSample >= 0.25)
        {
            lastSample = t;
            Note($"  t {t:0.00}: title {title:0.00}  banner {banner:0.00}  titleShowing {RoguelikeManager.IsFloorTitleShowing}");
        }

        if (bannerOff >= 0 || t > 16)
        {
            Note($"title: in {titleOn:0.00}, full {titleFull:0.00}, gone {titleOff:0.00}");
            Note($"banner: in {bannerOn:0.00}, full {bannerFull:0.00}, gone {bannerOff:0.00}");
            Note($"both on screen together: {overlapFrames} frame(s) (title up to {maxTitleWhileBanner:0.00})");
            Note(bannerOn >= 0 && titleOff >= 0 && bannerOn >= titleOff ? $"OK: the banner comes in {bannerOn - titleOff:0.00} s after the title has gone" : "PROBLEM: the banner shows while the title is up (or never shows)");
            Step = 7;
            At = now;
        }
    }

    // A spot on the NavMesh 'dist' in front of the door (its forward points into the room)
    private static Vector3 Front(RouteExit door, float dist)
    {
        Vector3 p = door.transform.position + door.transform.forward * dist;
        return NavMesh.SamplePosition(p, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) ? hit.position : p;
    }

    private static string Shown(RouteExit door) => door.uiButtonPrompt != null && door.uiButtonPrompt.activeInHierarchy ? "shown" : "hidden";

    // Turn the player (body yaw + head pitch) to look at the door
    private static void Face(PlayerController player, RouteExit exit)
    {
        Transform eye = Eye(player);
        Vector3 target = exit.UsePoint + Vector3.up * 0.3f;
        Vector3 flat = target - player.transform.position; flat.y = 0f;
        if (flat.sqrMagnitude > 0.001f) { player.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up); }
        float eyeY = eye != null ? eye.position.y : player.transform.position.y + 1.5f;
        player.verticalRotation = -Mathf.Atan2(target.y - eyeY, Mathf.Max(0.1f, flat.magnitude)) * Mathf.Rad2Deg;
    }

    private static Transform Eye(PlayerController player) =>
        (Transform)typeof(PlayerController).GetField("cameraTransform", Private).GetValue(player);

    // The game view as the player sees it (HUD included)
    private static void Capture(PlayerController player, RouteExit exit, string file)
    {
        ScreenCapture.CaptureScreenshot(file);
        Transform eye = Eye(player);
        CharacterController cc = player.GetComponent<CharacterController>();
        float feet = cc != null ? cc.bounds.min.y : player.transform.position.y;
        Vector3 d = exit.transform.position - player.transform.position; d.y = 0f;
        Note($"shot {Path.GetFileName(file)}: {d.magnitude:0.0} m from the exit, eye {(eye != null ? eye.position.y - feet : -1f):0.00} m above the feet," +
             $" main camera {(Camera.main != null ? Vector3.Distance(Camera.main.transform.position, eye != null ? eye.position : Vector3.zero) : -1f):0.00} m from the eye");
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
