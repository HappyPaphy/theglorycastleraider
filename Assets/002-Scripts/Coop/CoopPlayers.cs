using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Shows the others where this player is and what they do, keeps an avatar for everybody else, and lets players help
/// each other up.
/// </summary>
public class CoopPlayers : MonoBehaviour
{
    [Flags]
    public enum Doing : ushort
    {
        None = 0, Sneak = 1, Slide = 2, Down = 4, BlockLeft = 8, BlockRight = 16, Airborne = 32, Climb = 64,
        Held = 128, Execute = 256, Menu = 512, Cast = 1024,
    }

    /// <summary>What travels 20 times a second.</summary>
    public struct State
    {
        public Vector3 position;
        public float yaw, pitch;
        public Doing doing;
        public ushort health, maxHealth;
        public byte bodyHeight;          // in cm / 2
        public byte attacks, kicks, hurts; // how often so far: a new number = it happened again
        public byte attackKind;          // 1-3
        public byte helping;             // who is being helped up (255 = nobody)

        public void Write(BinaryWriter w)
        {
            w.V3(position); w.Angle(yaw); w.Write((sbyte)Mathf.Clamp(pitch, -90f, 90f)); w.Write((ushort)doing);
            w.Write(health); w.Write(maxHealth); w.Write(bodyHeight); w.Write(attacks); w.Write(kicks); w.Write(hurts); w.Write(attackKind); w.Write(helping);
        }

        public static State Read(BinaryReader r) => new State
        {
            position = r.V3(), yaw = r.Angle(), pitch = r.ReadSByte(), doing = (Doing)r.ReadUInt16(),
            health = r.ReadUInt16(), maxHealth = r.ReadUInt16(), bodyHeight = r.ReadByte(), attacks = r.ReadByte(), kicks = r.ReadByte(), hurts = r.ReadByte(),
            attackKind = r.ReadByte(), helping = r.ReadByte(),
        };
    }

    public static readonly List<CoopAvatar> Avatars = new List<CoopAvatar>();

    private const float SendEvery = 0.05f;
    private const byte Nobody = 255;

    private static State mine;
    private static float nextSend;
    private static PerformActionState lastLeft, lastRight;
    private static bool wasKicking;
    private static float lastHealth;

    // Helping somebody up
    private static CoopAvatar helped;
    private static float helpTime;
    private static bool letGo = true; // the button has to be released first

    /// <summary>0-1 while this player helps somebody up.</summary>
    public static float HelpProgress => helped != null ? Mathf.Clamp01(helpTime / Mathf.Max(0.1f, CoopSettings.Load().reviveSeconds)) : 0f;
    /// <summary>The fallen teammate next to this player.</summary>
    public static CoopAvatar CanHelp { get; private set; }

    public static CoopAvatar Avatar(int id)
    {
        foreach (CoopAvatar a in Avatars) { if (a != null && a.Id == id) { return a; } }
        return null;
    }

    private void Awake()
    {
        CoopNet.On(CoopMsg.PlayerState, true, (from, r) => { State s = State.Read(r); CoopAvatar a = Avatar(from); if (a != null) { a.Take(s); } });
        CoopNet.On(CoopMsg.Down, true, (from, r) =>
        {
            CoopAvatar a = Avatar(from);
            if (a == null || a.IsDown) { return; }
            a.SetDown(true);
            if (PlayerController.instance == null || !PlayerController.instance.IsDown) { CoopHud.Toast(CoopSession.NameOf(from) + " is down! Help them up."); }
        });
        CoopNet.On(CoopMsg.Up, true, (from, r) => { CoopAvatar a = Avatar(from); if (a != null) { a.SetDown(false); } });
        CoopNet.On(CoopMsg.Revive, true, (from, r) =>
        {
            PlayerController p = PlayerController.instance;
            if (p == null || !p.IsDown) { return; }
            p.GetUp(CoopSettings.Load().reviveHealth);
            CoopNet.ToAll(CoopMsg.Up);
            CoopHud.Toast(CoopSession.NameOf(from) + " helped you up.");
        });
    }

    // ---------- Floors ----------

    /// <summary>The run starts or ends, or the scene is gone.</summary>
    public static void Clear()
    {
        foreach (CoopAvatar a in Avatars) { if (a != null) { Destroy(a.gameObject); } }
        Avatars.Clear();
        helped = CanHelp = null;
        mine = default;
        lastHealth = 0f;
    }

    /// <summary>A new floor is being built: nobody stands around while the walls and the enemies' paths are made.</summary>
    public static void HideAll() { foreach (CoopAvatar a in Avatars) { if (a != null) { a.Hide(); } } }

    public static void FloorReady()
    {
        Physics.IgnoreLayerCollision(6, Coop.AvatarLayer, true);  // walk through each other
        Physics.IgnoreLayerCollision(15, Coop.AvatarLayer, true); // spells pass friends
        foreach (CoopSession.Player p in CoopSession.Players) { if (p.id != CoopSession.MyId && Avatar(p.id) == null) { Avatars.Add(CoopAvatar.Create(p.id)); } }
        foreach (CoopAvatar a in Avatars) { if (a != null) { a.Hide(); } }

        PlayerController player = PlayerController.instance;
        if (player == null) { return; }
        if (player.IsDown) { player.GetUp(CoopSettings.Load().reviveHealth); } // everybody gets up again on the next floor
        lastHealth = player.CharacterHealthComponent.CurrentHP;
        nextSend = 0f;
    }

    /// <summary>The start of a floor for this player: next to the others instead of inside them.</summary>
    public static Vector3 StartAt(Vector3 start)
    {
        if (!Coop.Online || CoopSession.MyId == 0) { return start; }
        float angle = CoopSession.MyId * 90f * Mathf.Deg2Rad;
        Vector3 side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.9f;
        return Physics.SphereCast(start, 0.35f, side.normalized, out _, 1f, (1 << 0) | (1 << 8) | (1 << 10), QueryTriggerInteraction.Ignore) ? start : start + side;
    }

    public static void Remove(int id)
    {
        CoopAvatar a = Avatar(id);
        if (a == null) { return; }
        Avatars.Remove(a);
        Destroy(a.gameObject);
    }

    /// <summary>This player fell.</summary>
    public static void WentDown()
    {
        CoopNet.ToAll(CoopMsg.Down);
        nextSend = 0f;
    }

    // ---------- This player ----------

    private void Update()
    {
        if (!Coop.Online || !CoopRun.Ready || CoopRun.IsOver) { CanHelp = helped = null; return; }
        PlayerController p = PlayerController.instance;
        PlayerWeaponManager hands = PlayerWeaponManager.instance;
        if (p == null || hands == null) { return; }

        Watch(p, hands);
        UpdateHelp(p);

        if (Time.unscaledTime < nextSend) { return; }
        nextSend = Time.unscaledTime + SendEvery;
        Fill(p, hands);
        State s = mine;
        CoopNet.ToAll(CoopMsg.PlayerState, w => s.Write(w), false);
    }

    private static bool IsSwing(PerformActionState s) => s == PerformActionState.Press1 || s == PerformActionState.Press2 || s == PerformActionState.Press3;

    // Swings, kicks and wounds are counted, so none gets lost between two messages
    private static void Watch(PlayerController p, PlayerWeaponManager hands)
    {
        if (hands.currentState_LeftHand != lastLeft) { lastLeft = hands.currentState_LeftHand; if (IsSwing(lastLeft)) { Swing(lastLeft); } }
        if (hands.currentState_Righthand != lastRight) { lastRight = hands.currentState_Righthand; if (IsSwing(lastRight)) { Swing(lastRight); } }
        if (p.isKicking != wasKicking) { wasKicking = p.isKicking; if (wasKicking) { mine.kicks++; } }
        float health = p.CharacterHealthComponent.CurrentHP;
        if (health < lastHealth - 0.5f) { mine.hurts++; }
        lastHealth = health;
    }

    private static void Swing(PerformActionState which)
    {
        mine.attacks++;
        mine.attackKind = (byte)(which == PerformActionState.Press1 ? 1 : which == PerformActionState.Press2 ? 2 : 3);
    }

    private static void Fill(PlayerController p, PlayerWeaponManager hands)
    {
        HealthComponent hp = p.CharacterHealthComponent;
        mine.position = p.transform.position;
        mine.yaw = p.transform.eulerAngles.y;
        mine.pitch = p.verticalRotation;
        mine.health = (ushort)Mathf.Clamp(Mathf.CeilToInt(hp.CurrentHP), 0, 65535);
        mine.maxHealth = (ushort)Mathf.Clamp(Mathf.CeilToInt(hp.MaxHP), 1, 65535);
        mine.bodyHeight = (byte)Mathf.Clamp(Mathf.RoundToInt(p.BodyHeight * 50f), 10, 255);
        mine.helping = helped != null ? (byte)helped.Id : Nobody;

        Doing d = Doing.None;
        if (p.IsSneaking) { d |= Doing.Sneak; }
        if (p.isSliding) { d |= Doing.Slide; }
        if (p.IsDown) { d |= Doing.Down; }
        if (hands.isBlockingLeft) { d |= Doing.BlockLeft; }
        if (hands.isBlockingRight) { d |= Doing.BlockRight; }
        if (!p.isGrounded && !p.IsClimbing) { d |= Doing.Airborne; }
        if (p.IsClimbing) { d |= Doing.Climb; }
        if (p.isHeld) { d |= Doing.Held; }
        if (p.isExecuting) { d |= Doing.Execute; }
        if (hands.currentState_LeftHand == PerformActionState.Hold1 || hands.currentState_Righthand == PerformActionState.Hold1) { d |= Doing.Cast; }
        mine.doing = d;
    }

    // ---------- Helping up ----------

    private static void UpdateHelp(PlayerController p)
    {
        CoopSettings s = CoopSettings.Load();
        InputSchemeManager input = InputSchemeManager.instance;
        CanHelp = null;
        if (p.IsDown || p.isHeld || p.isExecuting || input == null) { helped = null; return; }

        float best = s.reviveRange;
        foreach (CoopAvatar a in Avatars)
        {
            if (a == null || !a.IsDown || !a.IsHere) { continue; }
            float d = Vector3.Distance(a.transform.position, p.transform.position);
            if (d < best) { best = d; CanHelp = a; }
        }

        bool held = input.currentPlayerInputState == PlayerInputState.Active && input.IsInteractHeld;
        if (!held) { letGo = true; }
        if (CanHelp == null || !held || !letGo || helped != null && helped != CanHelp) { helped = null; helpTime = 0f; return; }
        if (helped == null) { helped = CanHelp; helpTime = 0f; }
        helpTime += Time.unscaledDeltaTime;
        if (helpTime < s.reviveSeconds) { return; }
        CoopNet.Send(CoopMsg.Revive, helped.Id);
        CoopHud.Toast("You helped " + CoopSession.NameOf(helped.Id) + " up.");
        helped = null;
        helpTime = 0f;
        letGo = false;
    }

    /// <summary>Somebody is helping this player up right now.</summary>
    public static bool BeingHelped(out string by)
    {
        foreach (CoopAvatar a in Avatars) { if (a != null && a.IsHere && !a.IsDown && a.Helping == CoopSession.MyId) { by = CoopSession.NameOf(a.Id); return true; } }
        by = "";
        return false;
    }
}
