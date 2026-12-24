using UnityEngine;
using UnityEngine.AI;

public partial class EnemyEntity : CharacterEntity // co-op: Coop/EnemyEntity.Coop.cs
{
    public GameObject decapitatedHeadPrefab;
    [SerializeField] protected FaceToCamera faceToCamera;
    public Transform executeTransform;

    [SerializeField] protected SpriteRenderer goreSprite_34HP;
    [SerializeField] protected SpriteRenderer goreSprite_67HP;
    [SerializeField] protected Animator animGore34;
    [SerializeField] protected Animator animGore67;

    [SerializeField] protected RuntimeAnimatorController animationController_34HP;
    [SerializeField] protected RuntimeAnimatorController animationController_67HP;
    [SerializeField] protected RuntimeAnimatorController animationController_100HP;
    [SerializeField] protected NavMeshAgent agent;

    [Header("Knockback Settings")]
    [SerializeField] protected float blockKnockbackForce = 3f;  // How hard they get pushed when blocking
    [SerializeField] protected float knockbackDecay = 10f;      // How quickly they stop sliding
    protected Vector3 currentKnockback = Vector3.zero;

    [Header("CombatBalance")]
    [SerializeField] protected float maxBalance = 100f;
    [SerializeField] protected float currentBalance = 100f;
    [SerializeField] protected float balanceRecoveryRate = 4f;
    public float attackDamage = 10f;
    public float staminaDamage = 18f;

    [Header("Detection Settings")]
    [SerializeField] protected float detectionRadius = 10f;     // Circle overlap range
    [SerializeField] protected float viewAngle = 90f;           // Human eye of sight cone (e.g., 90 degrees)
    public Transform eyesTransform;         // Where the raycast originates (head/eyes)
    [SerializeField] protected LayerMask playerLayer;
    [SerializeField] protected LayerMask obstacleLayer;         // Walls that block vision

    [Header("Backstab Settings")]
    [SerializeField] protected float backstabAngle = 60f;       // Cone behind enemy considered "the back"
    [SerializeField] protected float backstabRange = 2f;        // Max distance to register a stab
    [SerializeField] protected int backstabDamage = 100;        // Instant kill or massive damage

    [Header("State")]
    [SerializeField] protected bool isEnableAgentOnStartOnce = false;
    [HideInInspector] public bool isStunned = false;
    [SerializeField] protected bool isPlayerDetected = false;
    [SerializeField] protected bool isDied = false;
    [SerializeField] protected bool isDiedOnce = false; 

    protected Transform playerTransform;

    /// <summary>Set when this enemy is an elite (see EliteEnemy).</summary>
    [HideInInspector] public EliteEnemy Elite;

    /// <summary>Movement speed multiplier from elite traits (Swift).</summary>
    protected float SpeedMultiplier => (Elite != null ? Elite.SpeedMultiplier : 1f) * bonusSpeedMultiplier;

    /// <summary>Extra speed on top of elite traits (e.g. a boss enrage). Scales movement, animation and attack timings.</summary>
    [HideInInspector] public float bonusSpeedMultiplier = 1f;

    [Tooltip("Can this enemy roll as an elite (spawners, challenge rooms)? Off = always a normal enemy.")]
    public bool canBeElite = true;
    public bool IsPlayerDetected => isPlayerDetected;
    public bool IsDead => isDied;

    // ---- stealth: what it does before it notices the player, and how it loses them (EnemyStealth, StealthSettings) ----

    /// <summary>The enemy can be sneaked past: it has an Idle state in which EnemyStealth may walk it around. Bosses don't.</summary>
    protected virtual bool UsesStealth => false;
    /// <summary>In its Idle state: not fighting, hurt or knocked down.</summary>
    public virtual bool IsIdle => false;

    public EnemyStealth Stealth { get; protected set; }
    /// <summary>Walking around without knowing about the player: show the walking animation in the Idle state.</summary>
    protected bool CalmWalking => Stealth != null && Stealth.IsWalking;
    /// <summary>Never loses the player (a challenge room's waves).</summary>
    [HideInInspector] public bool KeepsTrail;
    public bool IsBeingExecuted => deathAnimSpeedLocked;
    public bool IsBreakingObstacle => blockingObstacle != null;
    public float DetectionRadius => detectionRadius;
    public float ViewAngle => viewAngle;
    /// <summary>Elites and Brutes: a sneak attack hurts them badly but doesn't kill them at once.</summary>
    public bool IsTough => Elite != null || !canBeElite;

    protected void OnEnable()
    {
        if (RoguelikeManager.instance != null)
        {
            if (RoguelikeManager.IsDungeonReady)
            {
                EnableAgent();
            }
            else
            {
                RoguelikeManager.OnDungeonReady += EnableAgent;
            }
        }
    }

    private void OnDisable()
    {
        OnDisableDropLink();
        if (RoguelikeManager.instance != null)
            RoguelikeManager.OnDungeonReady -= EnableAgent;
    }

    private void EnableAgent()
    {
        if (agent != null)
        {
            if (!isEnableAgentOnStartOnce)
            {
                isEnableAgentOnStartOnce = true;
            }

            agent.enabled = true;
        }
    }

    protected override void Awake()
    {
        if (RoguelikeManager.instance != null)
        {
            if (!RoguelikeManager.IsDungeonReady)
            {
                agent.enabled = false;
            }
        }
        if (agent != null) { agent.autoTraverseOffMeshLink = false; } // drop links are crossed by TraverseDropLink

        base.Awake();
    }

    // =========================================================
    // DROP LINKS (jump off a ledge / slide down a ladder, see EnemyDropLink)
    // =========================================================

    [Header("Drop Links")]
    [Tooltip("Seconds of hang time for a 1 m drop when jumping down (longer drops take a bit longer).")]
    [SerializeField] protected float dropJumpTime = 0.45f;
    [Tooltip("How high above the start the jump arcs (metres).")]
    [SerializeField] protected float dropJumpArc = 0.5f;
    [Tooltip("Metres per second sliding down a ladder.")]
    [SerializeField] protected float ladderSlideSpeed = 6f;
    [Tooltip("Seconds for a 1 m jump UP onto a higher spot (higher jumps take a bit longer).")]
    [SerializeField] protected float upJumpTime = 0.4f;
    [Tooltip("How far above the top the jump up arcs (metres).")]
    [SerializeField] protected float upJumpArc = 0.4f;
    [Tooltip("Metres per second climbing up a ladder.")]
    [SerializeField] protected float ladderClimbUpSpeed = 3f;

    private System.Collections.IEnumerator dropRoutine;
    private int dropHeartbeat; // last frame the jump / climb coroutine ran (it can be killed by StopAllCoroutines)

    /// <summary>True while jumping down / up or sliding down / climbing up a ladder.</summary>
    public virtual bool IsTraversingLink => dropRoutine != null;

    // ---- Drop animations: animator bools "IsJumpDown" / "IsLadderSlide" (states JumpDown / LadderSlide, see
    // EnemyDropAnimSetup). While one plays, the enemy's own state bool is held off and given back afterwards.
    public const string AnimParamJumpDown = "IsJumpDown";
    public const string AnimParamLadderSlide = "IsLadderSlide";
    public const string AnimParamJumpUp = "IsJumpUp";
    public const string AnimParamLadderClimb = "IsLadderClimb";
    private static readonly int HashJumpDown = Animator.StringToHash(AnimParamJumpDown);
    private static readonly int HashLadderSlide = Animator.StringToHash(AnimParamLadderSlide);
    private static readonly int HashJumpUp = Animator.StringToHash(AnimParamJumpUp);
    private static readonly int HashLadderClimb = Animator.StringToHash(AnimParamLadderClimb);
    private static bool IsDropBool(int h) => h == HashJumpDown || h == HashLadderSlide || h == HashJumpUp || h == HashLadderClimb;
    private Animator[] dropAnimators;
    private int dropAnimHash;                                 // the drop bool playing (0 = none)
    private readonly System.Collections.Generic.List<int> heldBools = new System.Collections.Generic.List<int>();

    private void BeginDropAnim(int hash)
    {
        if (dropAnimators == null)
        {
            var list = new System.Collections.Generic.List<Animator>();
            foreach (Animator a in GetComponentsInChildren<Animator>(true)) { if (HasBool(a, HashJumpDown)) { list.Add(a); } }
            dropAnimators = list.ToArray();
        }
        if (dropAnimators.Length == 0) { return; }
        dropAnimHash = hash;
        heldBools.Clear();
        HoldStateBools();
    }

    // Every frame of the drop: any state bool the enemy turns on is switched off again (and remembered)
    private void HoldStateBools()
    {
        if (dropAnimHash == 0) { return; }
        if (isDied) { EndDropAnim(); return; } // dying mid-drop: let the death play
        bool captured = false;
        foreach (Animator a in dropAnimators)
        {
            if (a == null || a.runtimeAnimatorController == null) { continue; }
            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.type != AnimatorControllerParameterType.Bool || IsDropBool(p.nameHash)) { continue; }
                if (!a.GetBool(p.nameHash)) { continue; }
                if (!captured) { heldBools.Clear(); captured = true; } // the enemy keeps one state bool on: keep the newest
                if (!heldBools.Contains(p.nameHash)) { heldBools.Add(p.nameHash); }
                a.SetBool(p.nameHash, false);
            }
            if (HasBool(a, dropAnimHash)) { a.SetBool(dropAnimHash, true); }
        }
    }

    private void EndDropAnim()
    {
        if (dropAnimHash == 0) { return; }
        foreach (Animator a in dropAnimators)
        {
            if (a == null || a.runtimeAnimatorController == null) { continue; }
            if (HasBool(a, dropAnimHash)) { a.SetBool(dropAnimHash, false); }

            // The enemy already set a newer state (e.g. IsDied when killed on the ladder): keep that one.
            // Otherwise give back the state it had when the climb took over.
            var on = new System.Collections.Generic.List<int>();
            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Bool && !IsDropBool(p.nameHash) && a.GetBool(p.nameHash)) { on.Add(p.nameHash); }
            }
            if (on.Count == 0)
            {
                foreach (int h in heldBools) { if (HasBool(a, h)) { a.SetBool(h, true); on.Add(h); } }
            }
            LeaveDropState(a, on);
        }
        dropAnimHash = 0;
        heldBools.Clear();
        if (!isDied) { OnDropLinkFinished(); }
    }

    // ---- Leaving the climb / jump state ----
    // The drop states have no frames drawn yet (and even with frames, relying only on the animator's
    // transitions could leave the enemy frozen on the ladder pose): when the climb ends, jump straight into
    // the state of the enemy's own bool, or Idle.
    private static readonly int[] DropStates =
    {
        Animator.StringToHash("Base Layer.JumpDown"), Animator.StringToHash("Base Layer.LadderSlide"),
        Animator.StringToHash("Base Layer.JumpUp"), Animator.StringToHash("Base Layer.LadderClimb"),
    };
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");

    private static bool InDropState(Animator a)
    {
        if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) { return false; }
        int cur = a.GetCurrentAnimatorStateInfo(0).fullPathHash;
        foreach (int s in DropStates) { if (cur == s) { return true; } }
        return false;
    }

    // "IsDamageLeft" -> Base Layer.DamageLeft, "IsAttack1" -> Base Layer.Attack1 (or Attack). 0 = no such state.
    protected static int StateForBool(Animator a, int boolHash)
    {
        if (a == null || a.runtimeAnimatorController == null || boolHash == 0) { return 0; }
        foreach (AnimatorControllerParameter p in a.parameters)
        {
            if (p.nameHash != boolHash) { continue; }
            string name = p.name.StartsWith("Is") ? p.name.Substring(2) : p.name;
            int h = Animator.StringToHash("Base Layer." + name);
            if (a.HasState(0, h)) { return h; }
            string trimmed = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            h = Animator.StringToHash("Base Layer." + trimmed);
            return trimmed != name && a.HasState(0, h) ? h : 0;
        }
        return 0;
    }

    private static void LeaveDropState(Animator a, System.Collections.Generic.List<int> bools)
    {
        if (!InDropState(a)) { return; }
        int target = 0;
        foreach (int h in bools) { target = StateForBool(a, h); if (target != 0) { break; } }
        if (target == 0 && a.HasState(0, IdleState)) { target = IdleState; }
        if (target != 0) { a.Play(target, 0, 0f); }
    }

    /// <summary>
    /// Called when a jump / ladder climb ends: re-apply the enemy's own animation state. The enemy's state may have
    /// changed (or its bool been lost) while the climb animation was holding it, and its ChooseAnimation only sets
    /// bools when the state changes, so override this to put the current state's bool back.
    /// </summary>
    protected virtual void OnDropLinkFinished() { }

    /// <summary>Puts this state bool back on (main + blood animators) and leaves a leftover climb / jump state.</summary>
    protected void ReassertStateBool(int boolHash, Animator main)
    {
        if (boolHash == 0) { return; }
        foreach (Animator a in new[] { main, animGore34, animGore67 })
        {
            if (a == null || a.runtimeAnimatorController == null || !HasBool(a, boolHash)) { continue; }
            a.SetBool(boolHash, true);
            if (InDropState(a))
            {
                int s = StateForBool(a, boolHash);
                if (s == 0 && a.HasState(0, IdleState)) { s = IdleState; }
                if (s != 0) { a.Play(s, 0, 0f); }
            }
        }
    }

    private static bool HasBool(Animator a, int hash)
    {
        if (a == null || a.runtimeAnimatorController == null) { return false; }
        foreach (AnimatorControllerParameter p in a.parameters) { if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Bool) { return true; } }
        return false;
    }

    private void UpdateDropLink()
    {
        if (dropRoutine != null || agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh || !agent.isOnOffMeshLink) { return; }

        OffMeshLinkData data = agent.currentOffMeshLinkData;
        EnemyDropLink drop = EnemyDropLink.FromOwner(data.owner, out bool up);
        if (drop != null && !(up ? drop.IsUpOpen : drop.IsOpen)) { return; } // the player started climbing / moved: wait here

        dropRoutine = TraverseDropLink(data, drop, up);
        StartCoroutine(dropRoutine);
    }

    private System.Collections.IEnumerator TraverseDropLink(OffMeshLinkData data, EnemyDropLink drop, bool up)
    {
        dropHeartbeat = Time.frameCount;
        Vector3 from = transform.position;
        Vector3 to = data.endPos + Vector3.up * agent.baseOffset;
        Vector3 flatDir = to - from; flatDir.y = 0f;
        if (flatDir.sqrMagnitude > 0.001f) { transform.rotation = Quaternion.LookRotation(flatDir.normalized); }
        currentKnockback = Vector3.zero;

        bool onLadder_ = drop != null && drop.kind == EnemyDropLink.DropKind.Ladder;
        if (drop == null) { up = to.y > from.y + 0.3f; }
        BeginDropAnim(onLadder_ ? (up ? HashLadderClimb : HashLadderSlide) : (up ? HashJumpUp : HashJumpDown));
        float speedScale = SpeedMultiplier > 0.01f ? Mathf.Sqrt(SpeedMultiplier) : 1f;

        if (onLadder_ && up)
        {
            // Step to the foot of the ladder, climb straight up it, step over onto the top
            Vector3 onLadder = drop.ladder != null ? drop.ladder.transform.position + drop.ladder.Out * 0.35f : Vector3.Lerp(from, to, 0.5f);
            Vector3 bottom = new Vector3(onLadder.x, from.y, onLadder.z);
            Vector3 top = new Vector3(onLadder.x, to.y, onLadder.z);
            yield return MoveTo(from, bottom, 0.15f, 0f);
            yield return MoveTo(bottom, top, Mathf.Abs(top.y - bottom.y) / Mathf.Max(0.5f, ladderClimbUpSpeed * speedScale), 0f);
            yield return MoveTo(top, to, 0.2f, 0f);
        }
        else if (up)
        {
            float rise = Mathf.Max(0f, to.y - from.y);
            yield return MoveTo(from, to, upJumpTime * Mathf.Sqrt(Mathf.Max(1f, rise)) / speedScale, upJumpArc, true);
        }
        else if (onLadder_)
        {
            // Step onto the ladder top, slide straight down it, step off at the bottom
            Vector3 onLadder = drop.ladder != null ? drop.ladder.transform.position + drop.ladder.Out * 0.35f : Vector3.Lerp(from, to, 0.5f);
            Vector3 top = new Vector3(onLadder.x, from.y, onLadder.z);
            Vector3 bottom = new Vector3(onLadder.x, to.y, onLadder.z);
            yield return MoveTo(from, top, 0.15f, 0f);
            yield return MoveTo(top, bottom, Mathf.Abs(top.y - bottom.y) / Mathf.Max(0.5f, ladderSlideSpeed), 0f);
            yield return MoveTo(bottom, to, 0.15f, 0f);
        }
        else
        {
            float drop_ = Mathf.Max(0f, from.y - to.y);
            float time = dropJumpTime * Mathf.Sqrt(Mathf.Max(1f, drop_)) / speedScale;
            yield return MoveTo(from, to, time, dropJumpArc);
        }

        if (agent != null && agent.isActiveAndEnabled && agent.isOnOffMeshLink) { agent.CompleteOffMeshLink(); }
        EndDropAnim();
        dropRoutine = null;
    }

    // Moves the transform from a to b over time, with an optional jump arc (down: accelerating fall,
    // rising: shoots up fast and slows into the top)
    private System.Collections.IEnumerator MoveTo(Vector3 a, Vector3 b, float time, float arc, bool rising = false)
    {
        float t = 0f;
        while (t < 1f)
        {
            t = time > 0.001f ? Mathf.Min(1f, t + Time.deltaTime / time) : 1f;
            Vector3 p = Vector3.Lerp(a, b, t);
            // hop up a little, then fall faster and faster (t squared)
            if (arc > 0f && rising)
            {
                // up past the top, then settle onto it; horizontal motion waits a little so it clears the edge
                float u = 1f - (1f - t) * (1f - t);
                p.y = a.y + (b.y - a.y) * u + arc * 4f * t * (1f - t);
                Vector3 flat = Vector3.Lerp(a, b, t * t);
                p.x = flat.x; p.z = flat.z;
            }
            else if (arc > 0f) { p.y = a.y + (b.y - a.y) * t * t + arc * 4f * t * (1f - t); }
            transform.position = p;
            dropHeartbeat = Time.frameCount;
            yield return null;
        }
    }

    private void OnDisableDropLink()
    {
        if (dropRoutine == null) { return; }
        StopCoroutine(dropRoutine);
        dropRoutine = null;
        EndDropAnim();
        if (agent != null && agent.isActiveAndEnabled && agent.isOnOffMeshLink) { agent.CompleteOffMeshLink(); }
    }

    protected override void Start()
    {
        GameObject playerObj = PlayerController.instance.gameObject;

        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }

        if(goreSprite_34HP != null && goreSprite_67HP != null)
        {
            goreSprite_34HP.enabled = false;
            goreSprite_67HP.enabled = false;
            FaceToCamera.KeepOnTop(goreSprite_67HP, 1);
            FaceToCamera.KeepOnTop(goreSprite_34HP, 2);
        }

        if (UsesStealth && StealthSettings.Load().stealthEnabled)
        {
            Stealth = gameObject.AddComponent<EnemyStealth>();
            Stealth.Setup(this, agent);
        }

        StartCoop();
        base.Start();
    }

    protected override void Update()
    {
        UpdateCoop(); // several players: whom to go for
        if (RoguelikeManager.IsDungeonReady && agent.enabled == false && !isEnableAgentOnStartOnce)
        {
            EnableAgent();
        }

        HandleGoreSprite();
        CheckPlayerVision();
        // The jump / climb coroutine was stopped from outside (e.g. StopAllCoroutines when executed on a ladder):
        // without this the enemy would stay "on the link" forever, frozen on the climb pose
        if (dropRoutine != null && Time.frameCount - dropHeartbeat > 2)
        {
            dropRoutine = null;
            EndDropAnim();
            if (agent != null && agent.isActiveAndEnabled && agent.isOnOffMeshLink) { agent.CompleteOffMeshLink(); }
        }

        UpdateDropLink();
        if (IsTraversingLink) { currentKnockback = Vector3.zero; HoldStateBools(); } // no knockback mid-jump / on the ladder
        HandleKnockback();

        base.Update();
    }

    public virtual void GotStunned()
    {

    }

    public virtual void GotParried(bool isLeftHand)
    {

    }

    public virtual void GotExecuted()
    {

    }

    public virtual void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {

    }

    protected void SafeStopAgent(bool stopStatus)
    {
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = stopStatus;
        }
    }

    protected void SafeMoveAgent(Vector3 offset)
    {
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.Move(offset);
        }
    }

    protected void SafeSetDesitinationAgent(Vector3 pos)
    {
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.SetDestination(pos);
        }
    }

    // =========================================================
    // OBSTACLE BREAKING
    // While chasing, if the path to the player is blocked by a breakable obstacle (closed door,
    // furniture), the enemy attacks the obstacle with its normal attack until it breaks.
    // =========================================================

    [Header("Coin Drop")]
    [Tooltip("Coins dropped on death (random between min and max, before the Greedy Raider perk bonus).")]
    [SerializeField] protected int coinDropMin = 3;
    [SerializeField] protected int coinDropMax = 7;
    [Tooltip("Most coin pickups one death spawns; the total is split across them.")]
    [SerializeField] protected int coinDropMaxPieces = 5;
    private bool hasDroppedCoins;

    [Header("Obstacle Breaking")]
    [SerializeField] protected bool canBreakObstacles = true;
    [Tooltip("Damage per hit on doors/furniture (door = 20 HP, crate = 5 HP).")]
    [SerializeField] protected float obstacleDamagePerHit = 4f;
    [Tooltip("How close the obstacle must be to attack it.")]
    [SerializeField] protected float obstacleReach = 1.7f;
    [SerializeField] protected LayerMask obstacleBreakLayers = 1 << 10; // Destructable
    [Tooltip("Seconds of not making progress before nearby furniture counts as blocking.")]
    [SerializeField] protected float obstacleStuckTime = 0.8f;

    protected Fracture blockingObstacle;
    private Collider blockingObstacleCollider;
    private float obstacleCheckTimer;
    private float obstacleStuckTimer;

    /// <summary>
    /// Call every frame while chasing the target. Returns true when a breakable obstacle is blocking the way
    /// and is within reach (the caller should face it and start its attack).
    /// </summary>
    protected bool UpdateBlockingObstacle(Vector3 targetPosition)
    {
        if (!canBreakObstacles || isDied || isStunned)
        {
            ClearBlockingObstacle();
            return false;
        }

        // Track "trying to move but not getting anywhere" (e.g. furniture in a corridor that doesn't carve)
        bool wantsToMove = agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh && !agent.isStopped &&
                           agent.hasPath && agent.remainingDistance > obstacleReach;
        obstacleStuckTimer = wantsToMove && agent.velocity.sqrMagnitude < 0.04f ? obstacleStuckTimer + Time.deltaTime : 0f;

        obstacleCheckTimer -= Time.deltaTime;
        if (obstacleCheckTimer <= 0f)
        {
            obstacleCheckTimer = 0.25f;

            bool pathBlocked = agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh && !agent.pathPending &&
                               agent.pathStatus != NavMeshPathStatus.PathComplete; // closed doors carve the NavMesh
            bool stuck = obstacleStuckTimer >= obstacleStuckTime;

            if (blockingObstacle == null || !IsObstacleUsable(blockingObstacle))
            {
                ClearBlockingObstacle();
                if (pathBlocked || stuck || IsLineToTargetBlocked(targetPosition))
                {
                    FindBlockingObstacle(targetPosition);
                }
            }
            else if (!pathBlocked && !stuck && !IsLineToTargetBlocked(targetPosition))
            {
                // The way opened up (door opened by the player, etc.)
                ClearBlockingObstacle();
            }
        }

        return blockingObstacle != null && DistanceToObstacle() <= obstacleReach;
    }

    /// <summary>Turn to face the current obstacle (call while attacking it).</summary>
    protected void FaceBlockingObstacle(float turnSpeed)
    {
        if (blockingObstacleCollider == null) { return; }

        Vector3 dir = blockingObstacleCollider.ClosestPoint(transform.position) - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * turnSpeed);
        }
    }

    /// <summary>
    /// Call at the moment an attack lands and missed the player. Damages the blocking obstacle if it's in reach.
    /// </summary>
    protected bool HitBlockingObstacle(float damageMultiplier = 1f)
    {
        if (blockingObstacle == null || !IsObstacleUsable(blockingObstacle)) { return false; }
        if (DistanceToObstacle() > obstacleReach + 0.3f) { return false; }

        Vector3 point = blockingObstacleCollider.ClosestPoint(eyesTransform != null ? eyesTransform.position : transform.position);
        blockingObstacle.TakeDamage(obstacleDamagePerHit * damageMultiplier, blockingObstacleCollider, point, point - transform.position);

        FractureTrigger trigger = blockingObstacle.GetComponent<FractureTrigger>();
        if (trigger != null && blockingObstacle.currentHealth > 0f) { trigger.TriggerMaterialSound_Hit(); }

        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Spark", point); }

        if (blockingObstacle.currentHealth <= 0f) { ClearBlockingObstacle(); }
        return true;
    }

    protected bool HasBlockingObstacle => blockingObstacle != null;

    private void FindBlockingObstacle(Vector3 targetPosition)
    {
        Vector3 origin = transform.position + Vector3.up * 0.9f;
        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;
        Vector3 toTargetDir = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;

        Fracture best = null;
        Collider bestCol = null;
        float bestScore = float.MaxValue;

        int found = PhysicsQuery.Overlap(origin, obstacleReach + 1.5f, obstacleBreakLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < found; i++)
        {
            Collider col = PhysicsQuery.Buffer[i];
            Fracture f = col.GetComponentInParent<Fracture>();
            if (f == null || !IsObstacleUsable(f)) { continue; }

            Vector3 closest = col.ClosestPoint(transform.position);
            Vector3 toObstacle = closest - transform.position;
            toObstacle.y = 0f;
            float dist = toObstacle.magnitude;

            // Must be roughly between us and the target
            float facing = dist > 0.05f ? Vector3.Dot(toObstacle / dist, toTargetDir) : 1f;
            if (facing < 0.2f) { continue; }

            // Prefer close obstacles that are straight ahead toward the target
            float score = dist - facing;
            if (score < bestScore)
            {
                bestScore = score;
                best = f;
                bestCol = col;
            }
        }

        blockingObstacle = best;
        blockingObstacleCollider = bestCol;
    }

    // A closed door sits on the straight line to the target. (Only doors: furniture is walked around
    // unless it actually blocks the path or gets the enemy stuck.)
    private bool IsLineToTargetBlocked(Vector3 targetPosition)
    {
        Vector3 origin = transform.position + Vector3.up * 0.9f;
        Vector3 dir = (targetPosition + Vector3.up * 0.9f) - origin;
        float dist = Mathf.Min(dir.magnitude, obstacleReach + 1.5f);
        if (dist < 0.05f) { return false; }

        if (!Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dist, obstacleBreakLayers, QueryTriggerInteraction.Ignore)) { return false; }

        DoorInteractable door = hit.collider.GetComponentInParent<DoorInteractable>();
        return door != null && !door.IsOpen && hit.collider.GetComponentInParent<Fracture>() != null;
    }

    private static bool IsObstacleUsable(Fracture f)
    {
        if (f == null || !f.isActiveAndEnabled || !f.isCanBeDamage || f.currentHealth <= 0f) { return false; }
        if (f.GetComponent<HiddenPassageWall>() != null) { return false; } // secret walls are the player's to find

        // An open door isn't in the way
        DoorInteractable door = f.GetComponent<DoorInteractable>();
        return door == null || !door.IsOpen;
    }

    private float DistanceToObstacle()
    {
        if (blockingObstacleCollider == null) { return float.MaxValue; }
        Vector3 closest = blockingObstacleCollider.ClosestPoint(transform.position);
        closest.y = transform.position.y;
        return Vector3.Distance(transform.position, closest);
    }

    protected void ClearBlockingObstacle()
    {
        blockingObstacle = null;
        blockingObstacleCollider = null;
    }

    protected float SafeGetRemainingDistance()
    {
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            return agent.remainingDistance;
        }

        return 0f;
    }

    protected void HandleGoreSprite()
    {
        if(goreSprite_34HP == null || goreSprite_67HP == null)
        {
            // no blood of his own (layers in the prefab, or drawn health versions): FaceToCamera lays it over him
            if (faceToCamera != null && animationController_67HP == null)
            {
                float health = CharacterHealthComponent.CurrentHP / CharacterHealthComponent.MaxHP;
                faceToCamera.BloodLevel = health <= 0.34f ? 2 : health <= 0.67f ? 1 : 0;
            }
            return;
        }

        if (CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * 0.34f)
        {
            if (!goreSprite_34HP.enabled)
            {
                goreSprite_34HP.enabled = true;
            }

            if (!goreSprite_67HP.enabled)
            {
                goreSprite_67HP.enabled = true;
            }
        }
        else if (CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * 0.67f)
        {
            if (!goreSprite_67HP.enabled)
            {
                goreSprite_67HP.enabled = true;
            }

            if (goreSprite_34HP.enabled)
            {
                goreSprite_34HP.enabled = false;
            }
        }
        else if(CharacterHealthComponent.CurrentHP > CharacterHealthComponent.MaxHP * 0.67f)
        {
            if (goreSprite_67HP.enabled || goreSprite_34HP.enabled)
            {
                goreSprite_34HP.enabled = false;
                goreSprite_67HP.enabled = false;
            }
        }
    }


    protected virtual void HandleKnockback()
    {
        if (isDied) { return; }

        if (currentKnockback.magnitude > 0.1f)
        {
            SafeMoveAgent(currentKnockback * Time.deltaTime);

            currentKnockback = Vector3.Lerp(currentKnockback, Vector3.zero, Time.deltaTime * knockbackDecay);
        }
    }

    protected void ApplyKnockback(float force)
    {
        Transform from = Attacker;
        if (from != null)
        {
            Vector3 pushDirection = (transform.position - from.position).normalized;
            pushDirection.y = 0;
            currentKnockback = pushDirection * force;
        }
    }

    protected void CheckPlayerVision()
    {
        if (Stealth != null) { Stealth.Tick(); return; } // sees, hears, patrols and searches

        if(playerTransform == null) { return; }
        if(isPlayerDetected) { return; }

        // 1. Circle Overlap Check (Is player inside the general radius?)
        bool playerInRadius = PhysicsQuery.Any(transform.position, detectionRadius, playerLayer);

        if (playerInRadius)
        {
            // Player is inside the circle, now check "Eye of Sight" cone
            Vector3 directionToPlayer = (playerTransform.position - eyesTransform.position).normalized;
            float angleToPlayer = Vector3.Angle(eyesTransform.forward, directionToPlayer);

            // 2. Check if player is within the field of view angle
            if (angleToPlayer < viewAngle / 2f)
            {
                // 3. Raycast to ensure no walls are blocking line of sight
                float distanceToPlayer = Vector3.Distance(eyesTransform.position, playerTransform.position);

                if (!Physics.Raycast(eyesTransform.position, directionToPlayer, distanceToPlayer, obstacleLayer))
                {
                    if(slider_HP != null)
                    {
                        slider_HP.gameObject.SetActive(true);
                    }

                    isPlayerDetected = true;
                    Debug.Log("Player spotted in line of sight!");
                    return;
                }
            }
        }

        // If player successfully hid or left the range
        // isPlayerDetected = false; 
    }

    /// <summary>It knows nothing yet and this position is close behind its back (Backstab Settings).</summary>
    public virtual bool CanBeSneakAttacked(Vector3 from)
    {
        if (Stealth == null || isPlayerDetected || isDied || IsBeingExecuted || !IsIdle || IsTraversingLink) { return false; }
        Vector3 to = from - transform.position;
        if (Mathf.Abs(to.y) > 1.5f) { return false; }
        to.y = 0f;
        return to.magnitude <= backstabRange && Vector3.Angle(-transform.forward, to) <= backstabAngle;
    }

    /// <summary>A sneak attack on an enemy that is too tough for an execution: heavy damage, and it goes to its knees.</summary>
    public virtual void TakeSneakHit(float weaponDamage)
    {
        StealthSettings s = StealthSettings.Load();
        SpotPlayer();

        Vector3 point = eyesTransform != null ? eyesTransform.position : transform.position + Vector3.up;
        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Blood", point); }
        if (SoundManager.instance != null)
        {
            SoundManager.instance.SwordSound_Flesh(point);
            SoundManager.instance.SwordSound_Execute(point);
        }
        if (Elite != null) { Elite.OnKicked(); } // a Warded elite's ward breaks, like after a kick
        TakeDamage(Mathf.Max(weaponDamage * s.toughWeaponMultiplier, CharacterHealthComponent.MaxHP * s.toughDamageShare));
        KnockDown(s.toughStagger);
    }

    /// <summary>How far it can look in this direction before a wall, up to <paramref name="distance"/>.</summary>
    public float FreeView(Vector3 direction, float distance)
    {
        Vector3 from = eyesTransform != null ? eyesTransform.position : transform.position + Vector3.up;
        return Physics.Raycast(from, direction, out RaycastHit hit, distance, obstacleLayer, QueryTriggerInteraction.Ignore) ? hit.distance : distance;
    }

    /// <summary>
    /// Called by the player's attack script to check if this enemy can be backstabbed.
    /// </summary>
    public bool CanBeBackstabbed(Transform playerCamTransform)
    {
        // Check distance
        float distanceToPlayer = Vector3.Distance(transform.position, playerCamTransform.position);
        if (distanceToPlayer > backstabRange) return false;

        // Check if player is behind the enemy
        // Vector pointing from player to enemy
        Vector3 toEnemy = transform.position - playerCamTransform.position;
        float angleFromBehind = Vector3.Angle(transform.forward, playerCamTransform.forward);

        // If enemy and player are facing roughly the same direction, player is behind them
        if (angleFromBehind < backstabAngle)
        {
            return true;
        }

        return false;
    }

    public virtual void PlayerDetected()
    {
        bool isNew = !isPlayerDetected;
        isPlayerDetected = true;
        if (isNew && Stealth != null) { Stealth.OnDetected(); }
    }

    /// <summary>It noticed the player itself: the fight starts and its health bar shows.</summary>
    public virtual void SpotPlayer()
    {
        if (isPlayerDetected) { return; }
        if (slider_HP != null) { slider_HP.gameObject.SetActive(true); }
        PlayerDetected();
    }

    /// <summary>
    /// The player got away (e.g. through a loop tunnel): stop chasing and stand where it is until it spots them again.
    /// False if it can't right now (mid-attack, stunned, an enemy that never gives up...): try again later.
    /// </summary>
    public virtual bool LoseTrail()
    {
        if (isDied || !isPlayerDetected) { return false; }
        if (agent != null && agent.isActiveAndEnabled && agent.isOnOffMeshLink) { return false; }
        if (!OnLostTrail()) { return false; }

        isPlayerDetected = false;
        ClearBlockingObstacle();
        if (EnemyDirector.instance != null) { EnemyDirector.instance.ReleaseAttackPermission(this); }
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) { agent.ResetPath(); }
        if (slider_HP != null) { slider_HP.gameObject.SetActive(false); }
        if (Stealth != null) { Stealth.OnTrailLost(); } // searches the last place it saw the player
        return true;
    }

    /// <summary>Back to the idle state when the trail is lost. False = busy (or never gives up).</summary>
    protected virtual bool OnLostTrail() { return false; }

    /// <summary>Clear line of sight from the eyes to a point (walls and breakables block it).</summary>
    public bool CanSee(Vector3 point)
    {
        Vector3 from = eyesTransform != null ? eyesTransform.position : transform.position + Vector3.up;
        Vector3 d = point - from;
        return !Physics.Raycast(from, d, d.magnitude, obstacleLayer, QueryTriggerInteraction.Ignore);
    }

    public virtual void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {

    }

    public virtual void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {

    }

    public virtual void AttackSuccessful()
    {

    }

    public virtual void TakeDamage(float damage)
    {
        RememberHitter(); // co-op
        if (Elite != null) { damage *= Elite.IncomingDamageMultiplier; } // Warded elites

        // Any damage wakes a knocked-down enemy up
        if (isKnockedDown)
        {
            isKnockedDown = false;
            OnKnockDownInterrupted();
        }

        CharacterHealthComponent.TakeDamage(damage);
    }

    // =========================================================
    // KNOCKDOWN (e.g. Battering Ram): stays in its Kicked state for a while, ends early when damaged.
    // Unlike a stun it does NOT open the enemy up for an execution.
    // =========================================================

    private bool isKnockedDown;

    /// <summary>Keeps the enemy in its Kicked state for <paramref name="duration"/> seconds, or until it takes damage.</summary>
    public virtual void KnockDown(float duration)
    {
        if (CharacterHealthComponent.CurrentHP <= 0f || isStunned) { return; }
        if (OnKnockDown(duration)) { isKnockedDown = true; }
    }

    /// <summary>Enter / extend the Kicked state. Return false if this enemy can't be knocked down.</summary>
    protected virtual bool OnKnockDown(float duration) { return false; }

    /// <summary>Took damage while knocked down: end the Kicked state now.</summary>
    protected virtual void OnKnockDownInterrupted() { }

    public override void Die()
    {
        // Die() runs every frame while HP is 0: report the kill to the perks only once
        // (an execution already reported it as an execution kill)
        if (!hasReportedKill)
        {
            hasReportedKill = true;
            if (!CoopEnemies.CreditKill(lastHitBy) && PlayerPerkManager.Instance != null) { PlayerPerkManager.Instance.OnEnemyKilled(false); }
        }

        DropCoins();
        base.Die();
    }

    private bool hasReportedKill;

    // Death / execution animations always play at normal speed. Movement code sets the animator speed
    // every frame (running 1.8x, elite speed...), so this runs after it in LateUpdate.
    private bool deathAnimSpeedLocked;
    private Animator[] deathAnimators;

    /// <summary>
    /// Another hit from the same side as the hit animation already playing: the state doesn't change, so the
    /// animator wouldn't be told anything and the one-shot clip would stay frozen on its last frame.
    /// This restarts the playing (or incoming) animation from the start on the main and blood animators.
    /// </summary>
    protected void ReplayHitAnimation(Animator main)
    {
        Replay(main);
        Replay(animGore34);
        Replay(animGore67);
    }

    private static void Replay(Animator a)
    {
        if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) { return; }
        AnimatorStateInfo info = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
        a.Play(info.fullPathHash, 0, 0f);
    }

    /// <summary>Called when an execution starts: from now on the animators play at speed 1.</summary>
    protected void LockDeathAnimSpeed() => deathAnimSpeedLocked = true;

    protected virtual void LateUpdate()
    {
        if (!deathAnimSpeedLocked && !isDied) { return; }
        if (deathAnimators == null) { deathAnimators = GetComponentsInChildren<Animator>(true); }
        foreach (Animator a in deathAnimators)
        {
            if (a != null && a.speed != 1f) { a.speed = 1f; }
        }
    }

    /// <summary>Called when the kill was already reported to the perks (e.g. as an execution).</summary>
    public virtual void MarkKillReported()
    {
        hasReportedKill = true;
    }

    /// <summary>A random coin amount for this enemy, including the Greedy Raider bonus.</summary>
    public int RollCoinDrop()
    {
        int coins = Random.Range(Mathf.Min(coinDropMin, coinDropMax), Mathf.Max(coinDropMin, coinDropMax) + 1);
        if (PlayerPerkManager.Instance != null) { coins = PlayerPerkManager.Instance.CalculateGoldDrop(coins); } // Greedy Raider
        coins = Mathf.RoundToInt(coins * PlayerCurses.CoinDropMultiplier * FloorRoutes.CoinMultiplier); // curses (e.g. Greedless), the route taken
        return coins;
    }

    // Die() runs every frame while HP is 0, so drop only once
    private void DropCoins()
    {
        if (hasDroppedCoins) { return; }
        hasDroppedCoins = true;

        Transform from = eyesTransform != null ? eyesTransform : transform;
        Vector3 origin = new Vector3(transform.position.x, Mathf.Max(transform.position.y + 0.6f, from.position.y - 0.4f), transform.position.z);

        // Emeralds (meta currency, kept between runs): bosses > elites / Brute > a chance on normal enemies
        bool boss = this is EnemyBigKnight;
        bool tough = Elite != null || !canBeElite;
        CoinPickup.DropEmeralds(origin, MetaRun.RollEmeraldDrop(boss, tough));

        // Treasure to sell at a shop (Regular / Gold / Rainbow): bosses and elites / Brutes roll better tables
        TreasurePickup.DropFromEnemy(origin, boss, tough);

        int coins = RollCoinDrop();
        if (coins <= 0) { return; }
        CoinPickup.Drop(origin, coins, coinDropMaxPieces);
    }

    private void OnDrawGizmosSelected()
    {
        Transform eyeRef = eyesTransform != null ? eyesTransform : transform;

        // 1. Draw the Outer Detection Radius (Yellow Circle)
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        // 2. Draw the Backstab Range (Red Circle)
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, backstabRange);

        // 3. Draw the Field of View Cone (Cyan Lines)
        Gizmos.color = Color.cyan;

        // Calculate the left and right boundaries of the vision cone
        Vector3 leftRayDirection = Quaternion.Euler(0, -viewAngle / 2f, 0) * eyeRef.forward;
        Vector3 rightRayDirection = Quaternion.Euler(0, viewAngle / 2f, 0) * eyeRef.forward;

        Gizmos.DrawRay(eyeRef.position, leftRayDirection * detectionRadius);
        Gizmos.DrawRay(eyeRef.position, rightRayDirection * detectionRadius);

        // 4. Draw Backstab Angle Cone (Magenta Lines behind the enemy)
        Gizmos.color = Color.magenta;
        Vector3 backLeftRay = Quaternion.Euler(0, -backstabAngle / 2f, 0) * (-transform.forward);
        Vector3 backRightRay = Quaternion.Euler(0, backstabAngle / 2f, 0) * (-transform.forward);

        Gizmos.DrawRay(transform.position, backLeftRay * backstabRange);
        Gizmos.DrawRay(transform.position, backRightRay * backstabRange);
    }
}
