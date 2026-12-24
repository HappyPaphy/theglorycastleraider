using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// What an enemy does while it doesn't know about the player: walk between spots or stand guard, see (only in front of
/// it), hear, get suspicious, go and look, and search the last place it saw the player after losing them.
/// EnemyEntity adds it at the start and calls Tick every frame; the numbers are in StealthSettings.
/// Fighting stays in each enemy's own script: this only works while that script is in its Idle state.
/// </summary>
public class EnemyStealth : MonoBehaviour
{
    public static readonly List<EnemyStealth> All = new List<EnemyStealth>();

    public enum Mode
    {
        Calm,        // on patrol or on guard
        Suspicious,  // stands still and looks at what it noticed
        GoLook,      // walks there
        LookAround,  // looks around there, then back to Calm
    }

    public Mode CurrentMode { get; private set; }
    public bool IsPatroller { get; private set; }

    /// <summary>Walking calmly: the enemy's own script shows its walking animation instead of standing.</summary>
    public bool IsWalking { get; private set; }

    /// <summary>How sure it is that somebody is there, 0 to 1. At 1 it attacks.</summary>
    public float Suspicion { get; private set; }

    /// <summary>It lost the player and is still looking for them.</summary>
    public bool IsSearching { get; private set; }

    private const float NoticeMemory = 1f;    // seconds it keeps looking after the last glimpse
    private const float StuckTime = 1.5f;
    private const float LegTimeout = 14f;
    private const float SightCheckEvery = 0.2f;

    private EnemyEntity enemy;
    private NavMeshAgent agent;
    private StealthSettings settings;
    private Animator[] animators;
    private float[] animatorSpeeds;

    private bool ready;                       // it stands on the floor of the finished level
    private Vector3 home;
    private float homeYaw;
    private readonly List<Vector3> spots = new List<Vector3>();
    private int spot;

    private Vector3 interest;                 // what it noticed, or where it last saw the player
    private float lastNoticed = -100f;
    private float modeTime;
    private float modeLength;
    private float wantedYaw;
    private float lookTimer;

    private Vector3 walkTarget;
    private float walkSpeed, agentSpeed, walkTime, stillTime;

    private float unseenTime;
    private float nextSightCheck;
    private float frozenUntil;

    // =========================================================
    // CALLED BY ENEMYENTITY
    // =========================================================

    public void Setup(EnemyEntity owner, NavMeshAgent owned)
    {
        enemy = owner;
        agent = owned;
        settings = StealthSettings.Load();
        IsPatroller = Random.value < settings.patrolShare;
        wantedYaw = transform.eulerAngles.y;
        lookTimer = Random.Range(0.5f, settings.guardLookEvery.y);
    }

    private void OnEnable() { All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    public void Tick()
    {
        UpdateSign();
        if (enemy.IsDead || enemy.IsBeingExecuted || Time.time < frozenUntil) { StopWalking(); return; }

        Transform player = Player;
        if (enemy.IsPlayerDetected) { TickFight(player); return; }
        if (!enemy.IsIdle) { enemy.SpotPlayer(); return; } // hit, kicked, stunned...: it knows
        if (enemy.IsTraversingLink) { return; }

        float distance = player != null ? Vector3.Distance(player.position, transform.position) : float.MaxValue;
        if (distance > settings.activeDistance) { StopWalking(); return; }

        if (player != null && Look(player, distance)) { return; } // spotted
        if (Coop.IsHost && LookForOthers(player)) { return; }
        TickMode();
    }

    /// <summary>The fight starts, for whatever reason.</summary>
    public void OnDetected()
    {
        StopWalking();
        unseenTime = Time.time - lastNoticed < NoticeMemory ? 0f : -settings.calledOverTime; // called over: it still has to get here
        if (Player != null) { interest = Player.position; }
        Suspicion = 0f;
        IsSearching = false;
        CurrentMode = Mode.Calm;
    }

    /// <summary>It lost the player: go to the last place it saw them.</summary>
    public void OnTrailLost()
    {
        IsSearching = true;
        Suspicion = settings.suspiciousAt;
        lastNoticed = Time.time;
        SetMode(Mode.GoLook);
    }

    /// <summary>The sneak attack has begun: too late to notice anything.</summary>
    public void Freeze(float seconds)
    {
        frozenUntil = Time.time + seconds;
        StopWalking();
    }

    public void Hear(Vector3 position, float radius)
    {
        if (!ready || enemy.IsDead || enemy.IsBeingExecuted || enemy.IsPlayerDetected || Time.time < frozenUntil) { return; }

        Vector3 to = position - transform.position;
        if (to.sqrMagnitude > radius * radius) { return; }
        if (to.sqrMagnitude > radius * radius * 0.3f && !enemy.CanSee(position + Vector3.up * 0.5f)) { return; } // walls: about half as far

        Notice(position);
        Suspicion = Mathf.Max(Suspicion, settings.suspiciousAt);
        if (CurrentMode != Mode.Suspicious) { SetMode(Mode.Suspicious); }
    }

    // =========================================================
    // SENSES
    // =========================================================

    private bool LookForOthers(Transform butNot)
    {
        foreach (Transform p in Players.Living)
        {
            if (p != butNot && Look(p, Vector3.Distance(p.position, transform.position))) { return true; }
        }
        return false;
    }

    private Transform Player
    {
        get
        {
            if (Coop.IsHost) { return enemy.IsPlayerDetected && !Players.IsDown(enemy.Target) ? enemy.Target : Players.Nearest(transform.position); }
            PlayerController p = PlayerController.instance;
            return p != null && p.CharacterHealthComponent != null && p.CharacterHealthComponent.CurrentHP > 0f ? p.transform : null;
        }
    }

    // Is the head or the body in plain sight, never mind where the enemy looks?
    private bool InSight(Transform player)
    {
        return enemy.CanSee(Players.HeadPoint(player)) || enemy.CanSee(player.position);
    }

    private bool Look(Transform player, float distance)
    {
        bool sneaking = Players.IsSneaking(player);
        float range = enemy.DetectionRadius * (sneaking ? settings.sneakSightRange : 1f);

        if (distance <= range)
        {
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            float half = (enemy.ViewAngle < 360f ? enemy.ViewAngle : settings.viewAngle) * 0.5f;
            float angle = to.sqrMagnitude > 0.01f ? Vector3.Angle(transform.forward, to) : 0f;

            if (angle <= half && InSight(player))
            {
                float seconds = Mathf.Lerp(settings.noticeTimeNear, settings.noticeTimeFar, Mathf.InverseLerp(2f, enemy.DetectionRadius, distance));
                if (sneaking) { seconds *= settings.sneakNoticeTime; }
                if (angle > half * 0.6f) { seconds *= settings.edgeNoticeTime; }
                if (IsSearching) { seconds *= 0.5f; } // it knows somebody is around

                Notice(player.position);
                Suspicion += Time.deltaTime / seconds;
                if (Suspicion >= 1f) { enemy.SetTarget(player); Spot(player.position); return true; }
                if (Suspicion >= settings.suspiciousAt && CurrentMode != Mode.Suspicious) { SetMode(Mode.Suspicious); }
                if (Players.IsLocal(player)) { ShowHint(); }
                return false;
            }
        }

        if (Time.time - lastNoticed > NoticeMemory && CurrentMode == Mode.Calm)
        {
            Suspicion = Mathf.MoveTowards(Suspicion, 0f, settings.forgetPerSecond * Time.deltaTime);
        }
        return false;
    }

    private void Notice(Vector3 position)
    {
        interest = position;
        lastNoticed = Time.time;
    }

    private void Spot(Vector3 position)
    {
        enemy.SpotPlayer();
        ShowSpotted();

        // The others nearby turn towards the player and see for themselves
        for (int i = All.Count - 1; i >= 0; i--)
        {
            EnemyStealth other = All[i];
            if (other == this || !other.ready || other.enemy.IsPlayerDetected) { continue; }
            Vector3 to = other.transform.position - transform.position;
            if (to.sqrMagnitude > settings.warnRadius * settings.warnRadius || !enemy.CanSee(other.transform.position + Vector3.up)) { continue; }
            other.Hear(position, 1000f);
        }
    }

    // While it fights: does it still see the player? If not for a while, it loses them.
    private void TickFight(Transform player)
    {
        if (player == null || enemy.KeepsTrail) { return; }

        if (Time.time >= nextSightCheck)
        {
            nextSightCheck = Time.time + SightCheckEvery;
            bool sees = Vector3.Distance(player.position, transform.position) < enemy.DetectionRadius * 1.6f && InSight(player);
            if (!sees && Coop.IsHost) // it lost this one, but there is somebody else
            {
                foreach (Transform other in Players.Living)
                {
                    if (other == player || Vector3.Distance(other.position, transform.position) >= enemy.DetectionRadius * 1.6f || !InSight(other)) { continue; }
                    sees = true;
                    player = other;
                    enemy.SetTarget(other);
                    break;
                }
            }
            if (sees)
            {
                unseenTime = 0f;
                Notice(player.position);
            }
        }
        if (Time.time - lastNoticed <= SightCheckEvery * 1.5f) { return; }

        // Breaking down the door you shut behind you is worth more time
        unseenTime += Time.deltaTime * (enemy.IsBreakingObstacle ? 0.3f : 1f);
        if (unseenTime >= settings.loseSightTime) { enemy.LoseTrail(); } // false while it is busy (attacking, hurt): again next frame
    }

    // =========================================================
    // WHAT IT DOES
    // =========================================================

    private void SetMode(Mode mode)
    {
        CurrentMode = mode;
        modeTime = 0f;
        StopWalking();
        switch (mode)
        {
            case Mode.Suspicious:
                modeLength = Random.Range(0.7f, 1.2f);
                break;
            case Mode.LookAround:
                modeLength = IsSearching ? settings.searchLookTime : settings.noiseLookTime;
                lookTimer = 0f;
                break;
            case Mode.Calm:
                IsSearching = false;
                lookTimer = 0f;
                break;
        }
    }

    private void TickMode()
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) { return; }
        if (!ready) { GetReady(); }

        modeTime += Time.deltaTime;
        switch (CurrentMode)
        {
            case Mode.Suspicious:
                TurnTo(interest, 2.5f);
                if (Time.time - lastNoticed > modeLength) { SetMode(Mode.GoLook); }
                break;

            case Mode.GoLook:
                if (!IsWalking && modeTime < 1f) { WalkTo(interest, settings.searchSpeed); }
                if (Arrived()) { SetMode(Mode.LookAround); }
                break;

            case Mode.LookAround:
                LookAbout(new Vector2(0.9f, 1.6f), 90f, transform.eulerAngles.y);
                if (modeTime >= modeLength) { SetMode(Mode.Calm); }
                break;

            default:
                if (IsPatroller && spots.Count > 1) { Patrol(); } else { Guard(); }
                break;
        }

        if (IsWalking) { FaceWalkDirection(); }
    }

    private void Patrol()
    {
        if (IsWalking)
        {
            if (!Arrived()) { return; }
            StopWalking();
            spot = (spot + 1) % spots.Count;
            modeTime = 0f;
            modeLength = Random.Range(settings.waitAtSpot.x, settings.waitAtSpot.y);
            return;
        }

        LookAbout(new Vector2(1.2f, 2.2f), 70f, transform.eulerAngles.y);
        if (modeTime >= modeLength) { WalkTo(spots[spot], settings.patrolSpeed); }
    }

    private void Guard()
    {
        if (IsWalking)
        {
            if (!Arrived()) { return; }
            StopWalking();
            lookTimer = 0f;
        }
        Vector3 off = home - transform.position;
        off.y = 0f;
        if (off.magnitude > 1.2f && modeTime < 1f) { WalkTo(home, settings.patrolSpeed); return; } // back to its post
        LookAbout(settings.guardLookEvery, 110f, homeYaw);
    }

    // Now and then another direction, but not into a wall
    private void LookAbout(Vector2 every, float spread, float middle)
    {
        lookTimer -= Time.deltaTime;
        if (lookTimer <= 0f)
        {
            lookTimer = Random.Range(every.x, every.y);
            float best = 0f;
            for (int i = 0; i < 4; i++)
            {
                float yaw = middle + Random.Range(-spread, spread);
                float free = enemy.FreeView(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, 4f);
                if (free > best) { best = free; wantedYaw = yaw; }
                if (free >= 4f) { break; }
            }
        }
        Turn(wantedYaw, 1f);
    }

    private void TurnTo(Vector3 point, float faster)
    {
        Vector3 to = point - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.04f) { Turn(Quaternion.LookRotation(to).eulerAngles.y, faster); }
    }

    private void Turn(float yaw, float faster)
    {
        wantedYaw = yaw;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), settings.turnSpeed * faster * Time.deltaTime);
    }

    // =========================================================
    // WALKING
    // =========================================================

    private void GetReady()
    {
        ready = true;
        home = transform.position;
        homeYaw = transform.eulerAngles.y;
        if (!IsPatroller) { return; }

        // Spots it can walk to in a straight line from where it stands, so it stays in its own room
        spots.Add(home);
        for (int i = 0; i < 14 && spots.Count < 4; i++)
        {
            Vector2 random = Random.insideUnitCircle.normalized * Random.Range(settings.patrolRadius * 0.4f, settings.patrolRadius);
            if (!NavMesh.SamplePosition(home + new Vector3(random.x, 0f, random.y), out NavMeshHit hit, 1f, agent.areaMask)) { continue; }
            if (NavMesh.Raycast(home, hit.position, out _, agent.areaMask)) { continue; }

            bool apart = true;
            foreach (Vector3 other in spots) { apart &= (other - hit.position).sqrMagnitude > 4f; }
            if (apart) { spots.Add(hit.position); }
        }
        spot = spots.Count > 1 ? 1 : 0;
        modeLength = Random.Range(0f, settings.waitAtSpot.y); // not all at the same moment
    }

    private void WalkTo(Vector3 target, float speed)
    {
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, agent.areaMask)) { target = hit.position; }
        if (!agent.SetDestination(target)) { return; }

        if (!IsWalking)
        {
            agentSpeed = agent.speed;
            animators ??= GetComponentsInChildren<Animator>(true);
            animatorSpeeds = System.Array.ConvertAll(animators, a => a != null ? a.speed : 1f);
        }
        IsWalking = true;
        walkTarget = target;
        walkSpeed = speed;
        walkTime = stillTime = 0f;
        agent.isStopped = false;
        agent.speed = speed;
        float pace = settings.patrolAnimationSpeed * (speed > settings.patrolSpeed ? 1.35f : 1f);
        foreach (Animator a in animators) { if (a != null) { a.speed = pace; } }
    }

    private void StopWalking()
    {
        if (!IsWalking) { return; }
        IsWalking = false;
        for (int i = 0; i < animators.Length; i++) { if (animators[i] != null) { animators[i].speed = animatorSpeeds[i]; } }
        if (agent == null) { return; }
        agent.speed = agentSpeed;
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh || agent.isOnOffMeshLink) { return; }
        agent.ResetPath();
        agent.isStopped = true;
    }

    private bool Arrived()
    {
        if (!IsWalking) { return true; }
        walkTime += Time.deltaTime;
        if (agent.pathPending) { return false; }

        Vector3 to = walkTarget - transform.position;
        to.y = 0f;
        if (to.magnitude <= Mathf.Max(0.35f, agent.stoppingDistance + 0.15f)) { return true; }
        stillTime = agent.velocity.sqrMagnitude < 0.01f ? stillTime + Time.deltaTime : 0f; // something is in the way
        return stillTime > StuckTime || walkTime > LegTimeout;
    }

    private void FaceWalkDirection()
    {
        Vector3 direction = agent.velocity;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f) { Turn(Quaternion.LookRotation(direction).eulerAngles.y, 2f); }
    }

    // =========================================================
    // SIGNS: "?" while it gets suspicious, "!" when it is sure
    // =========================================================

    private TextMeshPro sign;
    private float spottedUntil;

    private void ShowSpotted() => spottedUntil = Time.time + 0.9f;

    /// <summary>Its "!" is up.</summary>
    public bool IsSpottedShown => Time.time < spottedUntil;

    private bool wasSpotted;

    /// <summary>Co-op: a puppet only shows what the real one on the host's PC thinks.</summary>
    public void ShowOnly(Mode mode, float suspicion, bool spotted)
    {
        CurrentMode = mode;
        Suspicion = suspicion;
        if (spotted && !wasSpotted) { ShowSpotted(); }
        wasSpotted = spotted;
    }

    public void UpdateSign()
    {
        bool spotted = Time.time < spottedUntil;
        bool suspicious = !enemy.IsPlayerDetected && (CurrentMode != Mode.Calm || Suspicion > 0.12f);
        bool show = !enemy.IsDead && !enemy.IsBeingExecuted && (spotted || suspicious);
        if (sign == null)
        {
            if (!show) { return; }
            BuildSign();
        }
        if (sign.gameObject.activeSelf != show) { sign.gameObject.SetActive(show); }
        if (!show) { return; }

        string text = spotted ? "!" : "?";
        if (sign.text != text) { sign.text = text; }
        float pop = spotted ? 1f + 0.5f * Mathf.Clamp01((spottedUntil - Time.time - 0.7f) / 0.2f) : 0.7f + 0.3f * Mathf.Clamp01(Suspicion);
        sign.transform.localScale = signScale * pop;
        Color color = spotted ? settings.spottedColor : settings.suspiciousColor;
        color.a = spotted || CurrentMode != Mode.Calm ? 1f : Mathf.Clamp01(Suspicion / Mathf.Max(0.01f, settings.suspiciousAt));
        sign.color = color;

        Transform head = enemy.eyesTransform != null ? enemy.eyesTransform : enemy.transform;
        sign.transform.position = head.position + Vector3.up * (settings.signHeight + (enemy.Elite != null ? 0.35f : 0f)); // above an elite's name
        Camera cam = Camera.main;
        if (cam != null) { sign.transform.rotation = Quaternion.LookRotation(sign.transform.position - cam.transform.position); }
    }

    private Vector3 signScale;

    private void BuildSign()
    {
        GameObject go = new GameObject("Stealth Sign");
        go.transform.SetParent(enemy.transform, false);
        signScale = Vector3.one / Mathf.Max(0.01f, enemy.transform.lossyScale.y);
        sign = go.AddComponent<TextMeshPro>();
        GameFontSettings.Apply(sign); // the game's own font
        sign.alignment = TextAlignmentOptions.Center;
        sign.fontSize = settings.signSize;
        sign.textWrappingMode = TextWrappingModes.NoWrap;
        sign.rectTransform.sizeDelta = new Vector2(1f, 0.6f);
        sign.outlineWidth = 0.25f;
        sign.outlineColor = new Color32(0, 0, 0, 220);
        SharpWorldText.Attach(sign); // full resolution, hidden behind walls
    }

    // =========================================================
    // A short explanation, the first few times an enemy looks your way
    // =========================================================

    private const string HintKey = "Stealth.HintsShown";
    private static bool hintDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() { hintDone = false; All.Clear(); }

    private void ShowHint()
    {
        if (hintDone || Time.timeSinceLevelLoad < 2f || PlayerController.instance == null) { return; }
        hintDone = true;
        int shown = PlayerPrefs.GetInt(HintKey, 0);
        if (shown >= settings.hintCount) { return; }
        PlayerPrefs.SetInt(HintKey, shown + 1);
        ItemPickupPopup.Show("Sneak", PlayerController.instance.SneakHint, null, "stealth:hint");
    }
}
