using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Play-mode check of the treasure loop on Floor 1-1:
///  1. breaks a real breakable (Fracture.TakeDamage, so its onFracture -> DropItemOnDead.DropItem runs) and checks a
///     treasure pickup comes out, then walks onto it: the bag count goes up and the HUD counter shows;
///  2. kills a real enemy (HP to 0, its own Die -> drop path) and collects the treasure it drops;
///  3. drops a Rainbow treasure next to the player (magnet pick-up, shimmer);
///  4. opens the loadout screen (treasure strip);
///  5. opens the floor's shop, sells one tier, then sells all: coins go up by the sell values, the bag empties;
///  6. gems: the shop's Buy / Sell tabs, then the loadout screen's TREASURE tab, which opens the treasure view:
///     combine (place gems as a try, Remove All, the preview, Confirm), a gem first, switching treasure, Cancel;
///     then sells the socketed treasure.
/// For the test only, the drop chances are swapped for an in-memory copy of TreasureSettings with 100% chances
/// (the asset on disk is not changed). Emerald pickups the enemy drops are removed before walking near them,
/// so the test doesn't add emeralds to the save.
/// Create Library/PrisonDecor/treasure_test_request.txt. Report: Library/PrisonDecor/treasure_test.txt (+ treasure_*.png).
/// </summary>
public static class TreasurePlayTest
{
    private const string Request = "Library/PrisonDecor/treasure_test_request.txt";
    private const string Report = "Library/PrisonDecor/treasure_test.txt";
    private const string Key = "TreasurePlayTest_";
    private const BindingFlags AnyStatic = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const BindingFlags AnyInstance = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    private static double nextPoll;
    private static Vector3 boxPos, enemyPos;
    private static EnemyEntity enemy;
    private static ShopKeeper keeper;
    private static int coinsBefore;
    private static int failures;
    private static int before;
    private static float rescueY;
    private static TreasurePickup rescued;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static int Step { get => SessionState.GetInt(Key + "step", 0); set => SessionState.SetInt(Key + "step", value); }
    private static double At { get => double.Parse(SessionState.GetString(Key + "at", "0")); set => SessionState.SetString(Key + "at", value.ToString("R")); }
    private static string Log { get => SessionState.GetString(Key + "log", ""); set => SessionState.SetString(Key + "log", value); }

    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextPoll) { return; }
        nextPoll = now + 0.2;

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
        if (Step == 99)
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
        double dt = now - At;
        try
        {
            Run(player, now, dt);
        }
        catch (System.Exception e)
        {
            Note("EXCEPTION in step " + Step + ": " + e);
            failures++;
            Finish();
        }
    }

    private static void Run(PlayerController player, double now, double dt)
    {
        switch (Step)
        {
            case 1: // Floor 1-1 ready and its title gone
                if (RoguelikeManager.IsDungeonReady && player != null && dt > 5 && !RoguelikeManager.IsFloorTitleShowing)
                {
                    failures = 0;
                    InstallTestSettings();
                    coinsBefore = Coins;
                    Note($"floor ready. coins {Coins}, treasure carried {TreasureBag.TotalCount}");

                    // The nearest breakable that is active and can actually break
                    var boxes = Object.FindObjectsByType<DropItemOnDead>(FindObjectsSortMode.None)
                        .Where(d => d.isActiveAndEnabled && d.GetComponentInParent<Fracture>() != null)
                        .OrderBy(d => (d.transform.position - player.transform.position).sqrMagnitude).ToList();
                    Note($"breakables found: {boxes.Count}");
                    if (boxes.Count == 0) { Note("FAIL: no breakable to test"); failures++; Step = 20; At = now; break; }

                    DropItemOnDead box = boxes[0];
                    boxPos = box.transform.position;
                    before = Total(TreasureTier.Regular);
                    Teleport(player, NearOnNavMesh(boxPos, 4.5f));
                    Face(player, boxPos + Vector3.up * 0.3f);
                    Note($"breaking '{box.name}' ({Root(box.transform).name}) at {boxPos}, player {Vector3.Distance(player.transform.position, boxPos):0.0} m away");
                    box.GetComponentInParent<Fracture>().TakeDamage(99999f);
                    Step = 2;
                    At = now;
                }
                else if (dt > 90) { Note($"gave up waiting for the floor: ready {RoguelikeManager.IsDungeonReady}"); failures++; Finish(); }
                break;

            case 2: // the treasure popped out of the box
                if (dt < 1.4) { break; }
                {
                    var drops = Pickups().Where(p => Vector3.Distance(p.transform.position, boxPos) < 4f).ToList();
                    Note($"box drop: {drops.Count} treasure pickup(s) on the floor near the box: {string.Join(", ", drops.Select(p => $"{p.Tier} at {p.transform.position.y - boxPos.y:0.00} m above the box base"))}; items: {Names(drops)};" +
                         $" Regular on the floor + carried {before} -> {Total(TreasureTier.Regular)} (player {Vector3.Distance(player.transform.position, boxPos):0.0} m away, magnet 3 m)");
                    if (Total(TreasureTier.Regular) != before + 1) { Note("FAIL: expected one Regular treasure from the box"); failures++; }
                    if (drops.Any(p => p.Item == null || p.Item.tier != p.Tier)) { Note("FAIL: box drop isn't a named item of its tier"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_box_drop.png");
                    Step = 3;
                    At = now;
                }
                break;

            case 3: // walk onto it
                if (dt < 0.5) { break; }
                {
                    TreasurePickup p = Pickups().OrderBy(x => (x.transform.position - boxPos).sqrMagnitude).FirstOrDefault();
                    if (p != null) { Teleport(player, NearOnNavMesh(p.transform.position, 0.2f)); }
                    Step = 4;
                    At = now;
                }
                break;

            case 4:
                if (dt < 1.5) { break; }
                Note($"after walking onto it: Regular carried {TreasureBag.Count(TreasureTier.Regular)}, pickups left near the box {Pickups().Count(p => Vector3.Distance(p.transform.position, boxPos) < 4f)}");
                if (TreasureBag.Count(TreasureTier.Regular) < 1) { Note("FAIL: Regular count should be 1+"); failures++; }
                Note($"HUD counter: {HudState()}");
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_hud.png");
                Step = 5;
                At = now;
                break;

            case 5: // an enemy
                if (dt < 0.5) { break; }
                {
                    enemy = Object.FindObjectsByType<EnemyEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .Where(e => e.CharacterHealthComponent != null && e.CharacterHealthComponent.CurrentHP > 0f && !(e is EnemyBigKnight))
                        .OrderBy(e => (e.gameObject.activeInHierarchy ? 0f : 10000f) + (e.transform.position - player.transform.position).sqrMagnitude)
                        .FirstOrDefault();
                    if (enemy == null) { Note("FAIL: no enemy on the floor"); failures++; Step = 10; At = now; break; }
                    enemyPos = enemy.transform.position;
                    Teleport(player, NearOnNavMesh(enemyPos, 5f));
                    Face(player, enemyPos + Vector3.up * 1f);
                    Note($"enemy '{enemy.name}' (elite {enemy.Elite != null}) active {enemy.gameObject.activeInHierarchy}, player {Vector3.Distance(player.transform.position, enemyPos):0.0} m away");
                    Step = 6;
                    At = now;
                }
                break;

            case 6: // kill it (its own Die runs when HP is 0)
                if (dt < 1.0) { break; }
                if (enemy == null) { Note("FAIL: enemy gone before the kill"); failures++; Step = 10; At = now; break; }
                Note($"enemy active now {enemy.gameObject.activeInHierarchy}; setting its HP to 0");
                enemyPos = enemy.transform.position;
                before = Total(TreasureTier.Gold);
                enemy.CharacterHealthComponent.SetHP(0f);
                Step = 7;
                At = now;
                break;

            case 7:
                if (dt < 1.5) { break; }
                {
                    var drops = Pickups().Where(p => Vector3.Distance(p.transform.position, enemyPos) < 5f).ToList();
                    Note($"enemy drop: {drops.Count} treasure pickup(s) on the floor: {Names(drops)};" +
                         $" Gold on the floor + carried {before} -> {Total(TreasureTier.Gold)} (player {Vector3.Distance(player.transform.position, enemyPos):0.0} m away)");
                    if (Total(TreasureTier.Gold) != before + 1) { Note("FAIL: expected one Gold treasure from the enemy (test table)"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_enemy_drop.png");

                    // Don't let the test bank emeralds into the save
                    int removed = 0;
                    foreach (CoinPickup c in Object.FindObjectsByType<CoinPickup>(FindObjectsSortMode.None))
                    {
                        if (c.name.StartsWith("EmeraldPickup")) { Object.Destroy(c.gameObject); removed++; }
                    }
                    if (removed > 0) { Note($"(removed {removed} emerald pickup(s) so the test doesn't bank them)"); }
                    Step = 8;
                    At = now;
                }
                break;

            case 8:
                if (dt < 0.5) { break; }
                {
                    TreasurePickup p = Pickups().OrderBy(x => (x.transform.position - enemyPos).sqrMagnitude).FirstOrDefault();
                    if (p != null) { Teleport(player, NearOnNavMesh(p.transform.position, 0.2f)); }
                    Step = 9;
                    At = now;
                }
                break;

            case 9:
                if (dt < 1.5) { break; }
                Note($"after walking onto it: Gold carried {TreasureBag.Count(TreasureTier.Gold)}");
                if (TreasureBag.Count(TreasureTier.Gold) != 1) { Note("FAIL: Gold count should be 1"); failures++; }
                Step = 10;
                At = now;
                break;

            case 10: // a Rainbow treasure next to the player: the magnet pulls it in
                {
                    Vector3 fwd = player.transform.forward; fwd.y = 0f;
                    Vector3 at = player.transform.position + fwd.normalized * 2.2f + Vector3.up * 0.6f;
                    TreasurePickup.Drop(at, TreasureTier.Rainbow);
                    Step = 11;
                    At = now;
                }
                break;

            case 11:
                if (dt < 0.35) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_rainbow.png"); // still in the air / on the floor
                Step = 12;
                At = now;
                break;

            case 12:
                if (dt < 2.5) { break; }
                Note($"rainbow: Rainbow {TreasureBag.Count(TreasureTier.Rainbow)} (picked up by the magnet), pickups left {Pickups().Count}");
                if (TreasureBag.Count(TreasureTier.Rainbow) != 1) { Note("FAIL: Rainbow count should be 1"); failures++; }
                TreasureBag.Add(TreasureTier.Regular, 2); // a few more, so 'Sell all' has several kinds and counts
                Note($"bag now: Regular {TreasureBag.Count(TreasureTier.Regular)}, Gold {TreasureBag.Count(TreasureTier.Gold)}, Rainbow {TreasureBag.Count(TreasureTier.Rainbow)}, worth {TreasureBag.TotalValue}; HUD {HudState()}");
                {
                    List<TreasureBag.Stack> stacks = TreasureBag.Stacks();
                    int sum = stacks.Sum(st => st.count * (st.item != null ? st.item.sellValue : -100000));
                    Note($"bag items: {BagText()} (item prices add up to {sum})");
                    if (stacks.Any(st => st.item == null) || sum != TreasureBag.TotalValue || stacks.Sum(st => st.count) != TreasureBag.TotalCount)
                    {
                        Note("FAIL: the bag's worth isn't the sum of its items' prices");
                        failures++;
                    }
                }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_hud_all.png");
                Step = 13;
                At = now;
                break;

            case 13: // loadout screen
                if (dt < 0.5) { break; }
                if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.OpenScreen(); }
                Step = 14;
                At = now;
                break;

            case 14:
                if (dt < 0.6) { break; }
                {
                    LoadoutTreasureStrip strip = Object.FindAnyObjectByType<LoadoutTreasureStrip>();
                    Note(strip != null
                        ? $"loadout strip: shown {strip.gameObject.activeInHierarchy}, texts: {string.Join(" | ", strip.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text))}"
                        : "FAIL: no treasure strip on the loadout screen");
                    if (strip == null) { failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_loadout.png");
                    Step = 15;
                    At = now;
                }
                break;

            case 15:
                if (dt < 0.5) { break; }
                if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.CloseScreen(); }
                Step = 20;
                At = now;
                break;

            case 20: // the shop
                if (dt < 0.5) { break; }
                keeper = Object.FindObjectsByType<ShopKeeper>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
                if (keeper == null)
                {
                    Note("no shop on this floor: using a stand-in ShopKeeper (empty stock) to open the shop window");
                    keeper = new GameObject("Test ShopKeeper").AddComponent<ShopKeeper>();
                }
                else
                {
                    Teleport(player, NearOnNavMesh(keeper.transform.position - keeper.transform.forward * 1.6f, 0.5f));
                    Face(player, keeper.transform.position + Vector3.up * 1f);
                }
                Step = 21;
                At = now;
                break;

            case 21:
                if (dt < 1.0) { break; }
                coinsBefore = Coins;
                Note($"opening shop '{keeper.ShopName}' with {Coins} coins");
                keeper.OpenShop();
                Step = 22;
                At = now;
                break;

            case 22: // after the input guard
                if (dt < 0.8) { break; }
                Note("shop rows: " + string.Join(" | ", RowTexts().Take(8)));
                Note("shop details (first row selected): " + ShopDetail());
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop.png");
                Step = 23;
                At = now;
                break;

            case 23: // sell one tier (Gold)
                if (dt < 0.5) { break; }
                {
                    int i = RowTexts().FindIndex(t => t.StartsWith("Sell Gold"));
                    if (i < 0) { Note("FAIL: no 'Sell Gold Treasure' row"); failures++; Step = 25; At = now; break; }
                    int c0 = Coins;
                    int expected = TreasureBag.Value(TreasureTier.Gold);
                    ClickRow(i);
                    Note($"sold Gold: coins {c0} -> {Coins} (+{Coins - c0}, expected +{expected}), Gold left {TreasureBag.Count(TreasureTier.Gold)}");
                    if (Coins - c0 != expected || TreasureBag.Count(TreasureTier.Gold) != 0) { Note("FAIL: selling Gold"); failures++; }
                    Step = 24;
                    At = now;
                }
                break;

            case 24:
                if (dt < 0.4) { break; }
                Note("shop rows after selling Gold: " + string.Join(" | ", RowTexts().Take(6)) + $"  message '{ShopMessage()}'");
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop_sold_one.png");
                Step = 25;
                At = now;
                break;

            case 25: // sell all
                if (dt < 0.5) { break; }
                {
                    int i = RowTexts().FindIndex(t => t.StartsWith("Sell all"));
                    if (i < 0) { Note("FAIL: no 'Sell all treasure' row"); failures++; Step = 27; At = now; break; }
                    int c0 = Coins;
                    int expected = TreasureBag.TotalValue;
                    ClickRow(i);
                    Note($"sold all: coins {c0} -> {Coins} (+{Coins - c0}, expected +{expected}), carried now {TreasureBag.TotalCount}");
                    if (Coins - c0 != expected || TreasureBag.TotalCount != 0) { Note("FAIL: selling all"); failures++; }
                    Step = 26;
                    At = now;
                }
                break;

            case 26:
                if (dt < 0.4) { break; }
                {
                    List<string> rows = RowTexts();
                    Note("shop rows after selling all: " + string.Join(" | ", rows.Take(4)) + $"  message '{ShopMessage()}'");
                    if (rows.Any(r => r.StartsWith("Sell"))) { Note("FAIL: sell rows still listed with nothing to sell"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop_sold_all.png");
                    Step = 27;
                    At = now;
                }
                break;

            case 27:
                if (dt < 0.5) { break; }
                {
                    ShopUI ui = (ShopUI)typeof(ShopUI).GetField("instance", AnyStatic).GetValue(null);
                    if (ui != null) { ui.Close(); }
                    Step = 28;
                    At = now;
                }
                break;

            case 28:
                if (dt < 1.0) { break; }
                Note($"shop closed (open {ShopUI.IsOpen}), time scale {Time.timeScale}, HUD {HudState()}; coins over the shop visit {coinsBefore} -> {Coins}");
                if (ShopUI.IsOpen || TreasureBag.TotalCount != 0) { failures++; }
                Step = 40;
                At = now;
                break;

            // ---------------- SHOP TABS, THEN GEMS IN THE LOADOUT'S TREASURE TAB ----------------

            case 40: // the combo rules, then a bag of treasures with sockets and loose gems; the shop opens on its Sell tab
                if (dt < 0.5) { break; }
                {
                    CheckCombos();
                    foreach (string n in new[] { "King's Crown", "Golden Goblet", "Silver Ring", "Ruby", "Sapphire", "Diamond", "Pearl", "Pearl" })
                    {
                        TreasureBag.Add(Item(n));
                    }
                    Note($"gem test bag: {BagText()}; loose gems {string.Join(", ", TreasureBag.LooseGems().Select(g => g.DisplayName))}, open sockets on {string.Join(", ", TreasureBag.OpenSockets().Select(p => p.item.DisplayName))}");
                    coinsBefore = Coins;
                    keeper.OpenShop();
                    Step = 41;
                    At = now;
                }
                break;

            case 41: // Sell tab: only sell rows; the tip about setting gems first; then click the Buy tab
                if (dt < 0.8) { break; }
                {
                    List<string> rows = RowTexts();
                    Note($"shop opened on tab {ShopTab()} (tabs: {ShopTabLabels()}); rows: {string.Join(" | ", rows)}; message '{ShopMessage()}'; hint '{ShopHint()}'");
                    if (ShopTab() != "Sell" || rows.Count == 0 || rows.Any(r => !r.StartsWith("Sell"))) { Note("FAIL: carrying treasure, the shop should open on Sell with only sell rows"); failures++; }
                    if (!ShopMessage().Contains("Treasure tab")) { Note("FAIL: the Sell tab should remind to set gems first"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop_sell_tab.png");
                    Step = 141;
                    At = now;
                }
                break;

            case 42: // Buy tab: only the stock
                if (dt < 0.4) { break; }
                {
                    List<string> rows = RowTexts();
                    Note($"after clicking BUY: tab {ShopTab()}; rows: {string.Join(" | ", rows.Take(6))} ({rows.Count} rows); hint '{ShopHint()}'; details: {ShopDetail()}");
                    if (ShopTab() != "Buy" || rows.Any(r => r.StartsWith("Sell"))) { Note("FAIL: the Buy tab should list only the stock"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop_buy_tab.png");
                    Step = 142;
                    At = now;
                }
                break;

            case 43: // the loadout screen...
                if (dt < 1.0) { break; }
                Note($"shop closed (open {ShopUI.IsOpen})");
                if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.OpenScreen(); }
                Step = 44;
                At = now;
                break;

            case 44: // ...its TREASURE tab
                if (dt < 0.6) { break; }
                Note($"loadout tabs: {LoadoutTabs()}; layout: {LoadoutLayout()}");
                {
                    // Readability pass: wider details, full-size tabs, a message line under the grid
                    LoadoutScreenUI ui = Loadout();
                    RectTransform details = ui != null ? ui.transform.Find("Panel/Details") as RectTransform : null;
                    TMPro.TMP_Text tabLabel = LoadoutTabLabel();
                    if (details == null || details.rect.width < 430f) { Note("FAIL: the details column should be about 440 wide"); failures++; }
                    if (tabLabel == null || tabLabel.fontSize < 22f) { Note("FAIL: the tabs should keep their full font size (22)"); failures++; }
                    if (LoadoutField<TMPro.TMP_Text>("messageText") == null) { Note("FAIL: no message line under the grid"); failures++; }
                }
                // A picture of equipment details too (the first tab with something in it)
                foreach (string tabName in new[] { "Weapons", "Items", "Spells", "Rings" })
                {
                    ClickLoadoutTab(tabName);
                    if (Grid().Count > 0) { UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(Grid()[0].gameObject); break; }
                }
                Step = 143;
                At = now;
                break;

            case 143:
                if (dt < 0.3) { break; }
                Note($"equipment details: {LoadoutDetail()}");
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_loadout_equipment.png");
                Step = 144;
                At = now;
                break;

            case 144:
                if (dt < 0.3) { break; }
                ClickLoadoutTab("Treasure");
                Step = 45;
                At = now;
                break;

            case 45: // the TREASURE tab opens the treasure view: every treasure carried (alike ones stacked)
                if (dt < 0.4) { break; }
                {
                    TreasureViewUI view = View();
                    LoadoutScreenUI ui = Loadout();
                    Transform loadoutCol = ui != null ? ui.transform.Find("Panel/Loadout") : null;
                    Note($"treasure view: open {view != null && view.gameObject.activeInHierarchy}, loadout column shown {loadoutCol != null && loadoutCol.gameObject.activeSelf}, {Grid().Count} slots: {GridText()}");
                    if (view == null || !view.gameObject.activeInHierarchy) { Note("FAIL: the TREASURE tab should open the treasure view"); failures++; }
                    if (loadoutCol != null && loadoutCol.gameObject.activeSelf) { Note("FAIL: the view should cover the loadout column"); failures++; }
                    if (Grid().Count != 7 || Grid().Count(g => g.treasure == null) > 0) { Note("FAIL: expected 7 treasure slots (Pearl x2 stacked)"); failures++; }
                    object openTab = ui != null ? typeof(LoadoutScreenUI).GetField("tab", AnyInstance).GetValue(ui) : null;
                    if (openTab == null || openTab.ToString() != "Treasure") { Note($"FAIL: the TREASURE tab should be the open one (it is {openTab})"); failures++; }
                    SelectSlot("King's Crown");
                    Step = 46;
                    At = now;
                }
                break;

            case 46:
                if (dt < 0.3) { break; }
                Note($"crown in the view: {ViewInfo()}; hint '{LoadoutHint()}'");
                if (View()?.Shown?.item != Item("King's Crown")) { Note("FAIL: the showcase should draw the selected crown"); failures++; }
                if (!LoadoutHint().Contains("COMBINE")) { Note("FAIL: the hints should offer COMBINE for the crown"); failures++; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_view_browse.png");
                Step = 146;
                At = now;
                break;

            case 47: // combining the Ring: the list is the loose gems; then Cancel
                if (dt < 0.4) { break; }
                Note($"ring: combining {View()?.IsCombining}, target {View()?.Target?.item?.DisplayName}, list '{View()?.listTitle?.text}': {GridText()}; hint '{LoadoutHint()}'");
                if (View() == null || !View().IsCombining || View().Target?.item != Item("Silver Ring") || Grid().Count != 4 || Grid()[0].treasure.item != Item("Diamond"))
                {
                    Note("FAIL: combining the Silver Ring should list the 4 loose gems (Diamond first)"); failures++;
                }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_view_gems.png");
                Step = 147;
                At = now;
                break;

            case 48: // Cancel: back to the treasure list (still open, on the Ring); now the Crown
                if (dt < 0.4) { break; }
                Note($"after Cancel: loadout open {LoadoutOpen()}, combining {View()?.IsCombining}, selected {SelectedSlotName()}, {Grid().Count} slots");
                if (!LoadoutOpen() || View() == null || View().IsCombining || Grid().Count != 7 || SelectedSlotName() != "Silver Ring") { Note("FAIL: Cancel should go back to the treasure list, on the Ring"); failures++; }
                ClickSlot("King's Crown");
                Step = 49;
                At = now;
                break;

            case 49:
                if (dt < 0.4) { break; }
                ClickSlot("Ruby");
                Step = 50;
                At = now;
                break;

            case 50: // a Ruby placed: only a try, nothing set yet. Remove All takes it back out
                if (dt < 0.4) { break; }
                {
                    TreasureBag.Piece crown = View()?.Target;
                    Note($"crown after placing a Ruby: placed {string.Join(", ", View().Placed.Select(g => g.DisplayName))}, set {crown?.Gems.Count}, Ruby in the bag {TreasureBag.Count(Item("Ruby"))}; list: {GridText()}");
                    if (View().Placed.Count != 1 || crown == null || crown.Gems.Count != 0 || TreasureBag.Count(Item("Ruby")) != 1 || FindSlotQuiet("Ruby") != null)
                    {
                        Note("FAIL: placing should only try the Ruby (still in the bag, gone from the list)"); failures++;
                    }
                    View().RemoveAll();
                    Step = 150;
                    At = now;
                }
                break;

            case 150:
                if (dt < 0.3) { break; }
                Note($"after Remove All: placed {View().Placed.Count}, banner '{View().BannerText}', list: {GridText()}");
                if (View().Placed.Count != 0 || FindSlotQuiet("Ruby") == null) { Note("FAIL: Remove All should put the Ruby back in the list"); failures++; }
                ClickSlot("Ruby");
                Step = 151;
                At = now;
                break;

            case 151:
                if (dt < 0.3) { break; }
                ClickSlot("Sapphire");
                Step = 51;
                At = now;
                break;

            case 51: // the cursor on the Diamond: the crown is previewed with all three (the Royal Set)
                if (dt < 0.4) { break; }
                SelectSlot("Diamond");
                Step = 52;
                At = now;
                break;

            case 52:
                if (dt < 0.3) { break; }
                {
                    string info = ViewInfo();
                    Note($"Diamond preview: {info}; gems drawn: {OverlayGems(View().showcaseImage)} + try {TryShown()}");
                    if (OverlayGems(View().showcaseImage) != 2 || !TryShown() || !info.Contains("> Royal Set") || !info.Contains("2526"))
                    {
                        Note("FAIL: the preview should draw 2 placed gems + the Diamond to try, mark the Royal Set and show 2526"); failures++;
                    }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_view_preview.png");
                    Step = 152;
                    At = now;
                }
                break;

            case 152: if (dt < 0.3) { break; } ClickSlot("Diamond"); Step = 153; At = now; break;

            case 153: // all three placed (not set yet), then Confirm
                if (dt < 0.4) { break; }
                {
                    TreasureBag.Piece crown = View()?.Target;
                    Note($"three placed: placed {View().Placed.Count}, set {crown?.Gems.Count}, banner '{View().BannerText}', hint '{LoadoutHint()}'");
                    if (View().Placed.Count != 3 || crown == null || crown.Gems.Count != 0) { Note("FAIL: three gems should be placed, none set yet"); failures++; }
                    if (!View().BannerText.Contains("ROYAL SET")) { Note("FAIL: placing the third gem should say Royal Set"); failures++; }
                    View().Confirm();
                    Step = 53;
                    At = now;
                }
                break;

            case 53: // confirmed: set for good; check the price (after the count-up)
                if (dt < 1.1) { break; }
                {
                    TreasureSettings s = TreasureSettings.Load();
                    TreasureBag.Piece crown = TreasureBag.Pieces.FirstOrDefault(p => p.item == Item("King's Crown"));
                    int expected = Expected(crown?.item, 3f, "Ruby", "Sapphire", "Diamond");
                    Note($"crown: gems {(crown != null ? string.Join(", ", crown.Gems.Select(g => g.DisplayName)) : "none")}, combo {s.BestCombo(crown?.Gems)?.displayName ?? "none"}," +
                         $" worth {TreasureBag.ValueOf(crown)} (expected {expected}); banner '{View().BannerText}'; total '{View().totalValue?.text}'; selected {SelectedSlotName()}; list: {GridText()}");
                    if (crown == null || crown.Gems.Count != 3 || TreasureBag.ValueOf(crown) != expected) { Note("FAIL: Royal Set crown"); failures++; }
                    if (!View().BannerText.Contains("ROYAL SET")) { Note($"FAIL: Confirm should say Royal Set (it says '{View().BannerText}')"); failures++; }
                    if (View().IsCombining || TreasureBag.Count(Item("Ruby")) != 0 || TreasureBag.Count(Item("Diamond")) != 0) { Note("FAIL: set gems should leave the bag and combining end"); failures++; }
                    if (View().totalValue == null || !View().totalValue.text.Contains(expected.ToString())) { Note("FAIL: the total should count up to the new price"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_view_confirmed.png");
                    Step = 253;
                    At = now;
                }
                break;

            case 253: if (dt < 0.3) { break; } ClickSlot("Pearl"); Step = 54; At = now; break; // a gem first

            case 54: // a gem first: combining the first treasure it fits (the Goblet; the crown is full), the Pearl ready
                if (dt < 0.4) { break; }
                Note($"pearl first: combining {View().IsCombining}, target {View().Target?.item?.DisplayName}, selected {SelectedSlotName()}; list: {GridText()}");
                if (!View().IsCombining || View().Target?.item != Item("Golden Goblet") || SelectedSlotName() != "Pearl") { Note("FAIL: a Pearl should start combining the Goblet"); failures++; }
                View().Step(1); // Q / E: the next treasure with a free socket
                Step = 154;
                At = now;
                break;

            case 154:
                if (dt < 0.3) { break; }
                Note($"after Step: target {View().Target?.item?.DisplayName}");
                if (View().Target?.item != Item("Silver Ring")) { Note("FAIL: Step should move to the Silver Ring"); failures++; }
                View().Step(1); // wraps back to the Goblet
                Step = 55;
                At = now;
                break;

            case 55:
                if (dt < 0.3) { break; }
                if (View().Target?.item != Item("Golden Goblet")) { Note("FAIL: Step should wrap back to the Goblet"); failures++; }
                ClickSlot("Pearl");
                Step = 56;
                At = now;
                break;

            case 56: if (dt < 0.3) { break; } ClickSlot("Pearl"); Step = 57; At = now; break;

            case 57: // goblet: a Pair once confirmed
                if (dt < 0.3) { break; }
                View().Confirm();
                Step = 157;
                At = now;
                break;

            case 157:
                if (dt < 0.4) { break; }
                {
                    TreasureBag.Piece goblet = TreasureBag.Pieces.FirstOrDefault(p => p.item == Item("Golden Goblet"));
                    int expected = Expected(goblet?.item, 1.5f, "Pearl", "Pearl");
                    Note($"goblet: worth {TreasureBag.ValueOf(goblet)} (expected {expected}), combo {TreasureSettings.Load().BestCombo(goblet?.Gems)?.displayName ?? "none"}; banner '{View().BannerText}'; list: {GridText()}");
                    if (goblet == null || TreasureBag.ValueOf(goblet) != expected) { Note("FAIL: Pair goblet"); failures++; }
                    ClickSlot("Silver Ring");
                    Step = 58;
                    At = now;
                }
                break;

            case 58: // no loose gems left: the Ring can't combine
                if (dt < 0.3) { break; }
                Note($"ring with no loose gems: combining {View().IsCombining}, banner '{View().BannerText}'");
                if (View().IsCombining || !View().BannerText.Contains("NO LOOSE GEMS")) { Note("FAIL: the Ring should say there are no loose gems"); failures++; }
                SelectSlot("King's Crown");
                Step = 59;
                At = now;
                break;

            case 59:
                if (dt < 2.2) { break; } // the banner has faded
                Note($"crown in the view now: {ViewInfo()}; strip: {StripText()}");
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_view_gems_set.png");
                Step = 159;
                At = now;
                break;

            case 60: // the shop again: Sell tab, sell all: then it moves on to the Buy tab
                if (dt < 1.0) { break; }
                keeper.OpenShop();
                Step = 61;
                At = now;
                break;

            case 61:
                if (dt < 0.8) { break; }
                {
                    List<string> rows = RowTexts();
                    int i = rows.FindIndex(r => r.StartsWith("Sell all"));
                    if (i >= 0) { typeof(ShopUI).GetMethod("Select", AnyInstance).Invoke(Ui(), new object[] { i }); }
                    Note($"tab {ShopTab()} ({ShopTabLabels()}); rows: {string.Join(" | ", rows)}; message '{ShopMessage()}'; sell-all details: {ShopDetail()}");
                    if (ShopMessage().Contains("Treasure tab")) { Note("FAIL: no gem tip once no gem fits"); failures++; }
                    ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_gems_sell.png");
                    Step = 161;
                    At = now;
                }
                break;

            case 161: // (the picture above is taken before this click)
                if (dt < 0.3) { break; }
                {
                    int i = RowTexts().FindIndex(r => r.StartsWith("Sell all"));
                    int c0 = Coins, worth = TreasureBag.TotalValue;
                    int sum = TreasureBag.Pieces.Sum(p => TreasureBag.ValueOf(p));
                    if (i >= 0) { ClickRow(i); }
                    Note($"sold all: coins {c0} -> {Coins} (+{Coins - c0}, expected +{worth} = pieces {sum}), carried now {TreasureBag.TotalCount}; now on tab {ShopTab()}, message '{ShopMessage()}', rows: {string.Join(" | ", RowTexts().Take(3))}");
                    if (i < 0 || Coins - c0 != worth || worth != sum || TreasureBag.TotalCount != 0) { Note("FAIL: selling socketed treasure"); failures++; }
                    if (ShopTab() != "Buy") { Note("FAIL: with nothing left to sell the shop should move to the Buy tab"); failures++; }
                    Step = 62;
                    At = now;
                }
                break;

            case 62:
                if (dt < 0.4) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_shop_after_sell.png");
                Step = 162;
                At = now;
                break;

            case 63:
                if (dt < 1.0) { break; }
                Note($"shop closed (open {ShopUI.IsOpen}) after the gem test");
                Step = 29;
                At = now;
                break;

            // Actions that follow a picture: a step of their own, so the picture (taken when the next frame renders)
            // shows the state before them
            case 141: if (dt < 0.3) { break; } ClickShopTab(0); Step = 42; At = now; break;
            case 142: if (dt < 0.3) { break; } Ui()?.Close(); Step = 43; At = now; break;
            case 146: if (dt < 0.3) { break; } ClickSlot("Silver Ring"); Step = 47; At = now; break;
            case 159: if (dt < 0.3) { break; } if (EquipmentLoadOut.instance != null) { EquipmentLoadOut.instance.CloseScreen(); } Step = 60; At = now; break;
            case 147: if (dt < 0.3) { break; } InputSchemeManager.instance.IsCancelPressed = true; Step = 48; At = now; break;
            case 162: if (dt < 0.3) { break; } Ui()?.Close(); Step = 63; At = now; break;

            case 29: // back to where the box was; full health (no low-health red screen) for the picture
                Teleport(player, NearOnNavMesh(boxPos, 0.5f));
                player.CharacterHealthComponent.SetHP(player.CharacterHealthComponent.MaxHP);
                Step = 30;
                At = now;
                break;

            case 30: // a picture of every item on the floor, a spot ~4 m away in clear view (outside the 3 m magnet)
                if (dt < 1.0) { break; }
                {
                    Vector3 feet = NavMesh.SamplePosition(player.transform.position, out NavMeshHit fh, 2.5f, NavMesh.AllAreas) ? fh.position : player.transform.position;
                    boxPos = NearOnNavMesh(feet, 4.4f);
                    Vector3 toBox = boxPos - player.transform.position; toBox.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, toBox.normalized).normalized;
                    // Every item, in two rows (Regular + Gold in front, Rainbow behind)
                    List<TreasureItem> all = TreasureSettings.Load().items.Where(x => x != null).OrderBy(x => x.tier).ThenBy(x => x.sellValue).ToList();
                    Vector3 back = toBox.normalized;
                    for (int i = 0; i < all.Count; i++)
                    {
                        bool rear = all[i].tier == TreasureTier.Rainbow;
                        int slot = rear ? all.Where(x => x.tier == TreasureTier.Rainbow).ToList().IndexOf(all[i]) : i;
                        int slots = rear ? all.Count(x => x.tier == TreasureTier.Rainbow) : all.Count(x => x.tier != TreasureTier.Rainbow);
                        Vector3 at = boxPos + side * (slot - (slots - 1) * 0.5f) * 0.42f + back * (rear ? 0.6f : 0f) + Vector3.up * 0.6f;
                        TreasurePickup.Drop(at, all[i]); // pops with a small random burst like a real drop
                    }
                    Face(player, boxPos);
                    Note($"floor picture: dropped every item ({all.Count}) where the box was, {toBox.magnitude:0.0} m away");
                    Step = 31;
                    At = now;
                }
                break;

            case 31:
                if (dt < 2.0) { break; }
                Note($"pickups on the floor: {string.Join(", ", Pickups().Select(p => $"{(p.Item != null ? p.Item.DisplayName : p.Tier.ToString())} {Vector3.Distance(p.transform.position, player.transform.position):0.0} m"))}; carried {TreasureBag.TotalCount}");
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_world_pickups.png");
                Step = 32;
                At = now;
                break;

            case 32: // fall rescue: a pickup pushed 7 m under the floor comes back up
                if (dt < 0.6) { break; }
                {
                    TreasurePickup gold = Pickups().FirstOrDefault(p => p.Tier == TreasureTier.Gold);
                    if (gold == null) { Note("rescue check skipped: no Gold pickup on the floor"); Step = 34; At = now; break; }
                    rescueY = gold.transform.position.y;
                    rescued = gold;
                    before = TreasureBag.Count(TreasureTier.Gold);
                    typeof(TreasurePickup).GetField("grounded", AnyInstance).SetValue(gold, false);
                    gold.transform.position += Vector3.down * 7f;
                    Step = 33;
                    At = now;
                }
                break;

            case 33:
                if (dt < 1.5) { break; }
                {
                    // Back up (it may have rested on top of furniture before, so compare with where it was pushed to) and resting
                    // Either back on a walkable floor, or (no floor near its spawn) sent to the player and collected
                    bool collected = rescued == null && TreasureBag.Count(TreasureTier.Gold) == before + 1;
                    float y = rescued != null ? rescued.transform.position.y : float.NaN;
                    bool grounded = rescued != null && (bool)typeof(TreasurePickup).GetField("grounded", AnyInstance).GetValue(rescued);
                    bool onNavFloor = rescued != null && NavMesh.SamplePosition(rescued.transform.position, out NavMeshHit nh, 0.8f, NavMesh.AllAreas);
                    bool ok = collected || (rescued != null && y > rescueY - 7f + 3f && grounded && onNavFloor);
                    Note($"fall rescue: pushed 7 m down from {rescueY:0.00} to {rescueY - 7f:0.00}; " +
                         (collected ? "no floor near its spawn, sent to the player and collected" : $"now at {y:0.00}, resting {grounded}, on walkable floor {onNavFloor}") +
                         $" -> {(ok ? "rescued" : "NOT rescued")}");
                    if (!ok) { failures++; }
                    Step = 70;
                    At = now;
                }
                break;

            case 70: // the cheat panel's Treasure tab (F6): open it on that tab for a picture
                if (dt < 0.5) { break; }
                {
                    DevItemGiver dev = Object.FindAnyObjectByType<DevItemGiver>();
                    if (dev == null) { Note("FAIL: no cheat panel"); failures++; Step = 34; break; }
                    DevCall(dev, "Open");
                    System.Type tabType = typeof(DevItemGiver).GetNestedType("Tab", AnyInstance);
                    typeof(DevItemGiver).GetField("tab", AnyInstance).SetValue(dev, System.Enum.Parse(tabType, "Treasure"));
                    Step = 71;
                    At = now;
                }
                break;

            case 71:
                if (dt < 0.4) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_cheat_panel.png");
                Step = 72;
                At = now;
                break;

            case 72: // its Give buttons: a named gem, a random tier, one of each gem / treasure
                if (dt < 0.4) { break; }
                {
                    DevItemGiver dev = Object.FindAnyObjectByType<DevItemGiver>();
                    TreasureSettings s = TreasureSettings.Load();
                    int ruby = TreasureBag.Count(Item("Ruby")), total = TreasureBag.TotalCount, gold = TreasureBag.Count(TreasureTier.Gold);
                    int gems = s.items.Count(i => i != null && i.gem), treasures = s.items.Count(i => i != null && !i.gem);
                    DevCall(dev, "GiveTreasure", Item("Ruby"), 3);
                    bool rubyOk = TreasureBag.Count(Item("Ruby")) == ruby + 3;
                    DevCall(dev, "GiveTreasure", s, TreasureTier.Gold, 2);
                    bool tierOk = TreasureBag.Count(TreasureTier.Gold) == gold + 2 + 3; // the 3 Rubies are Gold too
                    int beforeEach = TreasureBag.TotalCount;
                    DevCall(dev, "GiveEach", s, true, 1);
                    bool gemsOk = TreasureBag.TotalCount == beforeEach + gems;
                    DevCall(dev, "GiveEach", s, false, 1);
                    bool treasureOk = TreasureBag.TotalCount == beforeEach + gems + treasures;
                    Note($"cheat panel: Ruby x3 {(rubyOk ? "ok" : "WRONG")}, 2 random Gold {(tierOk ? "ok" : "WRONG")}, one of each gem ({gems}) {(gemsOk ? "ok" : "WRONG")}," +
                         $" one of each treasure ({treasures}) {(treasureOk ? "ok" : "WRONG")}; bag {total} -> {TreasureBag.TotalCount}; message '{typeof(DevItemGiver).GetField("message", AnyInstance).GetValue(dev)}'");
                    if (!rubyOk || !tierOk || !gemsOk || !treasureOk) { Note("FAIL: the cheat panel's treasure buttons"); failures++; }
                    Step = 73;
                    At = now;
                }
                break;

            case 73:
                if (dt < 0.3) { break; }
                ScreenCapture.CaptureScreenshot("Library/PrisonDecor/treasure_cheat_panel_given.png");
                Step = 74;
                At = now;
                break;

            case 74:
                if (dt < 0.4) { break; }
                DevCall(Object.FindAnyObjectByType<DevItemGiver>(), "Close");
                Step = 34;
                At = now;
                break;

            case 34:
                Note(failures == 0 ? "RESULT: PASS" : $"RESULT: {failures} FAILURE(S)");
                Finish();
                break;
        }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    // A copy of the settings with sure drops, used only while this test runs (the asset is untouched)
    private static void InstallTestSettings()
    {
        FieldInfo cachedField = typeof(TreasureSettings).GetField("cached", AnyStatic);
        TreasureSettings real = TreasureSettings.Load();
        TreasureSettings copy = Object.Instantiate(real);
        copy.boxes = new TreasureSettings.DropTable { regularChance = 100f, rolls = 1 };
        copy.enemies = new TreasureSettings.DropTable { goldChance = 100f, rolls = 1 };
        copy.elites = new TreasureSettings.DropTable { goldChance = 100f, rolls = 1 };
        cachedField.SetValue(null, copy);
        Note($"test drop tables in use (asset unchanged): boxes 100% Regular, enemies 100% Gold. Plain tier prices {real.regular.sellValue} / {real.gold.sellValue} / {real.rainbow.sellValue}");
        CheckItemPicks(real);
    }

    // The settings' items: every tier has some, and picking many times gives each item of the rolled tier, never another tier's
    private static void CheckItemPicks(TreasureSettings s)
    {
        Note($"items in the settings: {s.items.Count(i => i != null)}: " +
             string.Join(", ", s.items.Where(i => i != null).Select(i => $"{i.DisplayName} ({i.tier}, {i.sellValue}, w{i.weight})")));
        foreach (TreasureTier tier in TreasureSettings.AllTiers)
        {
            var counts = new Dictionary<TreasureItem, int>();
            int wrongTier = 0, none = 0;
            for (int n = 0; n < 3000; n++)
            {
                TreasureItem item = s.PickItem(tier);
                if (item == null) { none++; continue; }
                if (item.tier != tier) { wrongTier++; }
                counts[item] = counts.TryGetValue(item, out int c) ? c + 1 : 1;
            }
            int expectedKinds = s.items.Count(i => i != null && i.tier == tier && i.weight > 0f);
            Note($"  3000 {tier} picks: {string.Join(", ", counts.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key.DisplayName} {kv.Value}"))}" +
                 $" (none {none}, wrong tier {wrongTier})");
            if (expectedKinds == 0 || none > 0 || wrongTier > 0 || counts.Count != expectedKinds)
            {
                Note($"FAIL: {tier} items: expected {expectedKinds} kinds, all of that tier");
                failures++;
            }
        }
    }

    private static TreasureItem Item(string displayName) =>
        TreasureSettings.Load().items.FirstOrDefault(i => i != null && i.DisplayName == displayName);

    private static ShopUI Ui() => (ShopUI)typeof(ShopUI).GetField("instance", AnyStatic).GetValue(null);

    // The shop's tab (Buy / Sell), its tab labels, a tab click, the controls line
    private static string ShopTab() => Ui() != null ? typeof(ShopUI).GetField("tab", AnyInstance).GetValue(Ui()).ToString() : "";

    private static List<UnityEngine.UI.Button> ShopTabButtons() =>
        Ui() != null ? (List<UnityEngine.UI.Button>)typeof(ShopUI).GetField("tabButtons", AnyInstance).GetValue(Ui()) : new List<UnityEngine.UI.Button>();

    private static string ShopTabLabels() =>
        string.Join(" / ", ShopTabButtons().Select(b => b.GetComponentInChildren<TMPro.TMP_Text>(true)?.text));

    private static void ClickShopTab(int i)
    {
        List<UnityEngine.UI.Button> tabs = ShopTabButtons();
        if (i >= tabs.Count) { Note($"FAIL: the shop has {tabs.Count} tab(s)"); failures++; return; }
        tabs[i].onClick.Invoke();
    }

    private static string ShopHint()
    {
        TMPro.TMP_Text t = Ui() != null ? (TMPro.TMP_Text)typeof(ShopUI).GetField("hintText", AnyInstance).GetValue(Ui()) : null;
        return t != null ? t.text : "(none)";
    }

    // ----- the loadout screen -----

    private static LoadoutScreenUI Loadout() => Object.FindAnyObjectByType<LoadoutScreenUI>();

    private static bool LoadoutOpen() => Loadout() != null && Loadout().IsOpen;

    private static T LoadoutField<T>(string name) where T : class =>
        Loadout() != null ? typeof(LoadoutScreenUI).GetField(name, AnyInstance).GetValue(Loadout()) as T : null;

    // The slots on show: the treasure view's list while it is open, else the loadout grid
    private static List<LoadoutSlotView> Grid()
    {
        TreasureViewUI view = View();
        IEnumerable<LoadoutSlotView> all = view != null && view.gameObject.activeInHierarchy
            ? view.Slots
            : (LoadoutField<List<LoadoutSlotView>>("gridSlots") ?? new List<LoadoutSlotView>());
        return all.Where(g => g != null && g.gameObject.activeSelf).ToList();
    }

    private static TreasureViewUI View() => Loadout() != null ? Loadout().TreasureView : null;

    private static LoadoutSlotView FindSlotQuiet(string itemName) => Grid().FirstOrDefault(g => SlotName(g) == itemName);

    // The treasure view's texts: name / kind / words / value rows / total / bonuses
    private static string ViewInfo()
    {
        TreasureViewUI v = View();
        if (v == null) { return "no view"; }
        string T(TMPro.TMP_Text t) => t != null ? t.text.Replace("\n", " ; ") : "-";
        string rows = v.breakdownParent != null
            ? string.Join(" ; ", v.breakdownParent.Cast<Transform>().Where(r => r.gameObject.activeSelf)
                .Select(r => r.GetComponentsInChildren<TMPro.TMP_Text>().Aggregate("", (a, x) => a + (a.Length > 0 ? " " : "") + x.text)))
            : "-";
        return $"{T(v.nameText)} / {T(v.typeText)} / {T(v.descriptionText)} / rows: {rows} / total {T(v.totalValue)} / bonuses: {T(v.bonusList)}";
    }

    // The gem under the cursor is drawn faintly in the next socket
    private static bool TryShown()
    {
        Transform t = View() != null && View().showcaseImage != null ? View().showcaseImage.transform.Find("Next Socket/Try") : null;
        return t != null && t.gameObject.activeInHierarchy;
    }

    private static string SlotName(LoadoutSlotView g)
    {
        if (g == null) { return "none"; }
        if (g.treasure == null) { return g.item != null ? g.item.equipmentName : g.name; }
        return g.treasure.item != null ? g.treasure.item.DisplayName : "plain " + g.treasure.tier;
    }

    private static string GridText() => string.Join(" | ", Grid().Select(g =>
        SlotName(g) + (g.treasure != null && g.treasure.Gems.Count > 0 ? "[" + string.Join("+", g.treasure.Gems.Select(x => x.DisplayName)) + "]" : "") +
        (g.treasureCount > 1 ? " x" + g.treasureCount : "")));

    private static LoadoutSlotView FindSlot(string itemName)
    {
        LoadoutSlotView s = Grid().FirstOrDefault(g => SlotName(g) == itemName);
        if (s == null) { Note($"FAIL: no '{itemName}' slot in the grid ({GridText()})"); failures++; }
        return s;
    }

    // The same path as a click / Submit on the slot
    private static void ClickSlot(string itemName) { FindSlot(itemName)?.button.onClick.Invoke(); }

    private static void SelectSlot(string itemName)
    {
        LoadoutSlotView s = FindSlot(itemName);
        if (s != null) { UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(s.gameObject); }
    }

    private static string SelectedSlotName()
    {
        GameObject sel = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
        return sel != null ? SlotName(sel.GetComponent<LoadoutSlotView>()) : "none";
    }


    private static string LoadoutTitle() => LoadoutField<TMPro.TMP_Text>("inventoryTitle")?.text ?? "";

    // What just happened (the message line under the grid; without one, the grid's title shows it)
    private static string LoadoutMessage()
    {
        TMPro.TMP_Text m = LoadoutField<TMPro.TMP_Text>("messageText");
        return m != null ? m.text : LoadoutTitle();
    }

    private static TMPro.TMP_Text LoadoutTabLabel()
    {
        Transform tabs = Loadout() != null ? Loadout().transform.Find("Panel/Inventory/Tabs") : null;
        return tabs != null ? tabs.GetComponentsInChildren<TMPro.TMP_Text>().FirstOrDefault() : null;
    }

    private static string LoadoutLayout()
    {
        LoadoutScreenUI ui = Loadout();
        if (ui == null) { return "no loadout"; }
        string W(string path) { RectTransform r = ui.transform.Find(path) as RectTransform; return r != null ? r.rect.width.ToString("0") : "-"; }
        TMPro.TMP_Text tab = LoadoutTabLabel();
        UnityEngine.UI.GridLayoutGroup g = ui.gridContent != null ? ui.gridContent.GetComponent<UnityEngine.UI.GridLayoutGroup>() : null;
        return $"loadout {W("Panel/Loadout")}, inventory {W("Panel/Inventory")}, details {W("Panel/Details")}; tab label {(tab != null ? tab.fontSize : 0)}" +
               $"; grid {(g != null ? g.constraintCount + " x " + g.cellSize : "-")}; description {ui.detailDescription?.fontSize}";
    }

    private static string LoadoutHint()
    {
        Transform bar = Loadout() != null ? Loadout().transform.Find("Panel/Hint Icons") : null;
        if (bar != null && bar.gameObject.activeInHierarchy) { return string.Join(" ", bar.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)); }
        return LoadoutField<TMPro.TMP_Text>("hintText")?.text ?? "";
    }

    private static string LoadoutDetail()
    {
        string F(string name) => LoadoutField<TMPro.TMP_Text>(name)?.text?.Replace("\n", " ; ");
        return $"{F("detailName")} / {F("detailCategory")} / {F("detailDescription")} / {F("detailStats")}";
    }

    private static UnityEngine.UI.Image LoadoutDetailIcon() => LoadoutField<UnityEngine.UI.Image>("detailIcon");

    private static string LoadoutTabs()
    {
        var tabs = LoadoutField<System.Collections.IDictionary>("tabButtons");
        if (tabs == null) { return "none"; }
        var parts = new List<string>();
        foreach (System.Collections.DictionaryEntry e in tabs)
        {
            var b = (UnityEngine.UI.Button)e.Value;
            TMPro.TMP_Text l = b.GetComponentInChildren<TMPro.TMP_Text>(true);
            parts.Add($"{l?.text} ({((RectTransform)b.transform).rect.width:0} wide, font {l?.fontSize:0})");
        }
        return string.Join(", ", parts);
    }

    private static void ClickLoadoutTab(string tab)
    {
        var tabs = LoadoutField<System.Collections.IDictionary>("tabButtons");
        if (tabs != null)
        {
            foreach (System.Collections.DictionaryEntry e in tabs)
            {
                if (e.Key.ToString() == tab) { ((UnityEngine.UI.Button)e.Value).onClick.Invoke(); return; }
            }
        }
        Note($"FAIL: no '{tab}' tab on the loadout screen");
        failures++;
    }

    private static string StripText()
    {
        LoadoutTreasureStrip strip = Object.FindAnyObjectByType<LoadoutTreasureStrip>();
        return strip != null ? string.Join(" ", strip.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "none";
    }

    // How many set gems are drawn over an icon right now
    private static int OverlayGems(UnityEngine.UI.Image icon)
    {
        Transform box = icon != null ? icon.transform.Find("Set Gems") : null;
        if (box == null || !box.gameObject.activeInHierarchy) { return 0; }
        int n = 0;
        foreach (Transform c in box) { if (c.gameObject.activeSelf) { n++; } }
        return n;
    }

    // The price rule worked out by hand: (treasure + each gem x1.5) x combo
    private static int Expected(TreasureItem item, float combo, params string[] gems)
    {
        if (item == null) { return -1; }
        float v = item.sellValue;
        foreach (string g in gems) { v += Mathf.RoundToInt(Item(g).sellValue * 1.5f); }
        return Mathf.RoundToInt(v * combo);
    }

    // Which combo each set of gems makes, and the gem / socket setup of the items
    private static void CheckCombos()
    {
        TreasureSettings s = TreasureSettings.Load();
        string[][] cases =
        {
            new string[0], new[] { "Ruby" }, new[] { "Ruby", "Ruby" }, new[] { "Ruby", "Ruby", "Ruby" },
            new[] { "Pearl", "Ruby", "Diamond" }, new[] { "Ruby", "Sapphire", "Diamond" }, new[] { "Diamond", "Ruby", "Sapphire" },
            new[] { "Ruby", "Pearl" }, new[] { "Amethyst", "Sapphire", "Diamond" }, new[] { "Ruby", "Ruby", "Diamond" }
        };
        string[] want = { null, null, "Pair", "Three of a Kind", "One of Each", "Royal Set", "Royal Set", null, "One of Each", "Pair" };
        var results = new List<string>();
        for (int i = 0; i < cases.Length; i++)
        {
            string got = s.BestCombo(cases[i].Select(Item).ToList())?.displayName;
            results.Add($"[{string.Join("+", cases[i])}] {got ?? "none"}");
            if (got != want[i]) { Note($"FAIL: [{string.Join(", ", cases[i])}] should be {want[i] ?? "no combo"}, got {got ?? "none"}"); failures++; }
        }
        Note("combos: " + string.Join(", ", results));
        Note($"combo settings: {string.Join(", ", s.combos.Select(c => $"{c.displayName} x{c.multiplier} ({c.rule}{(c.gems.Count > 0 ? ": " + string.Join("+", c.gems.Select(g => g.DisplayName)) : "")})"))}; set gem x{s.setGemValueMultiplier}");

        string gems = string.Join(", ", s.items.Where(i => i.gem).Select(i => i.DisplayName));
        string sockets = string.Join(", ", s.items.Where(i => i.SocketCount > 0).Select(i => $"{i.DisplayName} {i.SocketCount}"));
        Note($"gems: {gems}; sockets: {sockets}");
        if (s.items.Count(i => i.gem) != 5) { Note("FAIL: expected 5 gems"); failures++; }
        if (Item("Silver Ring").SocketCount != 1 || Item("Golden Goblet").SocketCount != 2 || Item("King's Crown").SocketCount != 3) { Note("FAIL: sockets 1 / 2 / 3"); failures++; }

        int royal = s.SellValue(TreasureTier.Rainbow, Item("King's Crown"), new List<TreasureItem> { Item("Ruby"), Item("Sapphire"), Item("Diamond") });
        int byHand = Expected(Item("King's Crown"), 3f, "Ruby", "Sapphire", "Diamond");
        Note($"Royal Set crown price {royal} (by hand {byHand}); loose it would be {Item("King's Crown").sellValue + Item("Ruby").sellValue + Item("Sapphire").sellValue + Item("Diamond").sellValue}");
        if (royal != byHand) { Note("FAIL: Royal Set price"); failures++; }
    }

    private static string Names(IEnumerable<TreasurePickup> pickups) =>
        string.Join(", ", pickups.Select(p => p.Item != null ? $"{p.Item.DisplayName} ({p.Tier})" : $"plain {p.Tier}"));

    private static string BagText() =>
        string.Join(", ", TreasureBag.Stacks().Select(st => $"{(st.item != null ? st.item.DisplayName : "plain " + st.tier)} x{st.count} = {st.Value}"));

    private static string ShopDetail()
    {
        ShopUI ui = (ShopUI)typeof(ShopUI).GetField("instance", AnyStatic).GetValue(null);
        if (ui == null) { return ""; }
        string Field(string name) => ((TMPro.TMP_Text)typeof(ShopUI).GetField(name, AnyInstance).GetValue(ui))?.text;
        return $"{Field("detailName")} / {Field("detailPrice")} / {Field("detailOwned")} / {Field("detailDescription")?.Replace("\n", " ; ")}";
    }

    private static List<TreasurePickup> Pickups() => Object.FindObjectsByType<TreasurePickup>(FindObjectsSortMode.None).ToList();

    // On the floor (not yet collected) + carried
    private static int Total(TreasureTier tier) =>
        TreasureBag.Count(tier) + Pickups().Count(p => p.Tier == tier && (bool)typeof(TreasurePickup).GetField("collected", AnyInstance).GetValue(p) == false);

    private static int Coins => PlayerController.instance != null && PlayerController.instance.coinWallet != null ? PlayerController.instance.coinWallet.Coins : -1;

    private static string HudState()
    {
        TreasureHud hud = Object.FindAnyObjectByType<TreasureHud>();
        if (hud == null) { return "none"; }
        CanvasGroup g = hud.GetComponent<CanvasGroup>();
        string texts = string.Join(" ", hud.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(t => t.text));
        return $"alpha {(g != null ? g.alpha : -1f):0.00}, showing [{texts}]";
    }

    private static List<ShopRowUI> Rows()
    {
        ShopUI ui = (ShopUI)typeof(ShopUI).GetField("instance", AnyStatic).GetValue(null);
        if (ui == null) { return new List<ShopRowUI>(); }
        return ((List<ShopRowUI>)typeof(ShopUI).GetField("rows", AnyInstance).GetValue(ui)).ToList();
    }

    private static List<string> RowTexts() =>
        Rows().Select(r => $"{r.nameText?.text} {r.stockText?.text} {r.priceText?.text}".Trim()).ToList();

    private static string ShopMessage()
    {
        ShopUI ui = (ShopUI)typeof(ShopUI).GetField("instance", AnyStatic).GetValue(null);
        TMPro.TMP_Text t = ui != null ? (TMPro.TMP_Text)typeof(ShopUI).GetField("messageText", AnyInstance).GetValue(ui) : null;
        return t != null ? t.text : "";
    }

    // The same path as a click / Submit on the row's button
    private static void ClickRow(int index) => Rows()[index].button.onClick.Invoke();

    private static Transform Root(Transform t) { while (t.parent != null && t.parent.GetComponent<DunGen.Tile>() == null) { t = t.parent; } return t; }

    private static Vector3 NearOnNavMesh(Vector3 target, float dist)
    {
        // Try a few directions for a free spot 'dist' away (then a bit closer)
        foreach (float d in new[] { dist, dist * 0.8f, dist * 0.65f })
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
            Vector3 p = target + dir * d;
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 0.6f, NavMesh.AllAreas) &&
                !Physics.Linecast(target + Vector3.up * 0.8f, hit.position + Vector3.up * 0.8f, (1 << 0) | (1 << 8), QueryTriggerInteraction.Ignore))
            {
                return hit.position;
            }
        }
        return NavMesh.SamplePosition(target, out NavMeshHit h, 2f, NavMesh.AllAreas) ? h.position : target;
    }

    private static void Face(PlayerController player, Vector3 target)
    {
        Transform eye = (Transform)typeof(PlayerController).GetField("cameraTransform", AnyInstance).GetValue(player);
        Vector3 flat = target - player.transform.position; flat.y = 0f;
        if (flat.sqrMagnitude > 0.001f) { player.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up); }
        float eyeY = eye != null ? eye.position.y : player.transform.position.y + 1.5f;
        player.verticalRotation = -Mathf.Atan2(target.y - eyeY, Mathf.Max(0.1f, flat.magnitude)) * Mathf.Rad2Deg;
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

    // Calls one of the cheat panel's private methods (the same ones its buttons call)
    private static void DevCall(DevItemGiver dev, string method, params object[] args)
    {
        System.Reflection.MethodInfo m = typeof(DevItemGiver).GetMethods(AnyInstance)
            .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length &&
                                 x.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(ok => ok));
        if (m == null) { Note($"FAIL: no {method} on the cheat panel"); failures++; return; }
        m.Invoke(dev, args);
    }

    private static void Finish()
    {
        typeof(TreasureSettings).GetField("cached", AnyStatic).SetValue(null, null); // back to the asset
        Step = 99;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; }
    }
}
