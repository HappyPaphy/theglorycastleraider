using UnityEngine;

/// <summary>
/// The Shield Guard: walks up slowly behind his shield and stabs from further away than a sword reaches.
///   - The shield stops every weapon hit from the front. Spells and blasts that can't be blocked still hurt him.
///   - Kick him, or parry his spear, and the shield swings aside for a while (guardOpenTime): then he can be hurt.
///   - He also opens up for a moment while he stabs, and behind his back there is no shield.
///   - He is slow to walk and to turn, so running past him always works.
/// Each state plays the animator state with its own name, so the controllers need no parameters or transitions.
/// </summary>
public class EnemyShieldGuard : EnemyEntity
{
    public enum State { Idle, Walk, Guard, Attack, Block, Kicked, Opened, Recover, Parried, HitLeft, HitRight, Stunned, Executed, Death }

    [SerializeField] private CapsuleCollider capsuleCol;
    [SerializeField] private Animator anim;
    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private float moveSpeed = 1.5f;
    [Tooltip("How fast he turns towards the player. The others turn with 10.")]
    [SerializeField] private float turnSpeed = 5f;

    [Header("Spear")]
    [Tooltip("Stabs when the player is closer than this.")]
    [SerializeField] private float attackDistance = 2.3f;
    [Tooltip("How far the spear reaches, measured from his body.")]
    [SerializeField] private float spearReach = 2.1f;
    [SerializeField] private float spearRadius = 0.4f;
    [Tooltip("The moment of the Attack animation when the spear hits.")]
    [SerializeField] private float preAttackDuration = 0.6f;
    [Tooltip("Length of the Attack animation.")]
    [SerializeField] private float attackDuration = 1.2f;
    [SerializeField] private float attackCooldown = 1.4f;
    [Tooltip("While he stabs the shield is out of the way for this long: hits get through.")]
    [SerializeField] private float exposedTime = 0.28f;

    [Header("Shield")]
    [Tooltip("The shield covers this many degrees in front of him.")]
    [SerializeField] private float shieldAngle = 160f;
    [Tooltip("A kick or a parry keeps the shield out of the way for this long.")]
    [SerializeField] private float guardOpenTime = 2.2f;
    [Tooltip("Length of the Block animation.")]
    [SerializeField] private float blockDuration = 0.467f;
    [Tooltip("Length of the Recover animation: the shield comes back up. Still open until it ends.")]
    [SerializeField] private float recoverDuration = 0.433f;

    [Header("Reactions")]
    [SerializeField] private float hitDuration = 0.433f;
    [SerializeField] private float kickRecoveryTime = 0.867f;
    [SerializeField] private float parryRecoveryTime = 0.867f;
    [SerializeField] private float stunRecoveryTime = 4f;
    [Tooltip("The moment his head comes off in the Executed animation.")]
    [SerializeField] private float executeDuration = 0.3f;

    [SerializeField] private State currentState = State.Idle;
    private float stateTime;    // seconds since the state started
    private float stateLength;  // seconds until it ends, 0 = open end
    private float cooldown;
    private float guardOpenLeft; // seconds the shield still stays out of the way
    private float stillTime;
    private bool approaching, stabbed;
    private bool isExecuted, isExecutedOnce, isLowHealthStunnedOnce;
    private float executeTimer;

    private Vector3 SoundPosition => sprRndr.transform.position;
    private Vector3 ChestPosition => Vector3.Lerp(transform.position, eyesTransform.position, 0.7f);

    /// <summary>The shield is out of the way: every hit lands.</summary>
    public bool IsOpen
    {
        get
        {
            switch (currentState)
            {
                case State.Walk:
                case State.Guard:
                case State.Block:
                case State.Idle:
                    return false;
                case State.Attack:
                    return stateTime >= preAttackDuration && stateTime < preAttackDuration + exposedTime;
                default:
                    return true;
            }
        }
    }

    protected override void Awake()
    {
        agent.speed = moveSpeed * SpeedMultiplier;
        agent.updateRotation = false;
        base.Awake();
    }

    protected override void Start()
    {
        if (GameManager.instance != null) { moveSpeed *= GameManager.instance.enemyMoveSpeed; }
        faceToCamera.isFaceYAxis = false;
        base.Start();
    }

    protected override void Update()
    {
        stateTime += Time.deltaTime * (currentState == State.Stunned ? 1f : SpeedMultiplier); // the animator of a Swift elite runs faster too
        if (!isDied && !isExecuted) { UpdateState(); }
        ShowState();
        HandleExecute();
        ShowWounds();
        base.Update();
    }

    // =========================================================
    // STATES
    // =========================================================

    private void SetState(State next, float length = 0f)
    {
        if (currentState == State.Attack && next != State.Attack && EnemyDirector.instance != null)
        {
            EnemyDirector.instance.ReleaseAttackPermission(this); // the next one may attack
        }

        bool restart = next == currentState; // e.g. a second hit while he still reels from the first
        currentState = next;
        stateTime = 0f;
        stateLength = length;
        if (next != State.Walk) { SafeStopAgent(true); }
        if (restart) { anim.Play(StateHash(next), 0, 0f); } else { ShowState(); }
    }

    private static readonly int[] Hashes = System.Array.ConvertAll(System.Enum.GetNames(typeof(State)), Animator.StringToHash);
    private static int StateHash(State s) => Hashes[(int)s];

    protected override bool UsesStealth => true;
    public override bool IsIdle => currentState == State.Idle;
    private State Shown => currentState == State.Idle && CalmWalking ? State.Walk : currentState; // on patrol

    // Checked every frame, so the right animation is also back after the enemy was switched off and on
    private void ShowState()
    {
        if (!anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) { return; }
        if (anim.GetCurrentAnimatorStateInfo(0).shortNameHash != StateHash(Shown)) { anim.Play(StateHash(Shown), 0, 0f); }
    }

    // The more he is hurt, the bloodier he looks: the same animations in other colours, so the new one goes on where the old one was
    private void ShowWounds()
    {
        float health = CharacterHealthComponent.CurrentHP / CharacterHealthComponent.MaxHP;
        RuntimeAnimatorController wanted = health <= 0.34f ? animationController_34HP : health <= 0.67f ? animationController_67HP : animationController_100HP;
        if (wanted == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == wanted) { return; }
        anim.runtimeAnimatorController = wanted;
        anim.PlayInFixedTime(StateHash(Shown), 0, stateTime);
    }

    private void UpdateState()
    {
        if (cooldown > 0f) { cooldown -= Time.deltaTime * SpeedMultiplier; }
        if (guardOpenLeft > 0f) { guardOpenLeft -= Time.deltaTime; }
        bool over = stateLength > 0f && stateTime >= stateLength;

        switch (currentState)
        {
            case State.Idle:
                if (isPlayerDetected && !PlayerIsDead) { SetState(State.Walk); }
                break;

            case State.Walk:
            case State.Guard:
                UpdateDistance();
                break;

            case State.Block:
                FacePlayer(turnSpeed);
                if (over) { SetState(State.Guard); }
                break;

            case State.Attack:
                // He follows the player while he draws back, then the stab goes where he aimed
                if (HasBlockingObstacle) { FaceBlockingObstacle(10f); }
                else if (stateTime < preAttackDuration - 0.15f) { FacePlayer(turnSpeed); }
                if (!stabbed && stateTime >= preAttackDuration) { Stab(); }
                if (over && currentState == State.Attack) { SetState(State.Guard); } // not when the player parried just now
                break;

            case State.Opened:
                FacePlayer(turnSpeed * 0.5f);
                if (guardOpenLeft <= recoverDuration) { SetState(State.Recover, recoverDuration); }
                break;

            case State.Recover:
                FacePlayer(turnSpeed);
                if (over) { guardOpenLeft = 0f; SetState(State.Guard); }
                break;

            default: // Kicked, Parried, HitLeft, HitRight, Stunned: wait until it wears off
                if (!over) { break; }
                isStunned = false;
                if (guardOpenLeft > recoverDuration) { SetState(State.Opened); } else { SetState(State.Recover, recoverDuration); }
                break;
        }
    }

    private bool PlayerIsDead => TargetIsDown;

    // ---- walking up and stabbing ----

    private void UpdateDistance()
    {
        if (playerTransform == null) { return; }
        if (IsTraversingLink) { if (currentState != State.Walk) { SetState(State.Walk); } return; }
        if (PlayerIsDead) { SetState(State.Idle); return; }

        // A door or furniture in the way: stab it until it breaks
        if (UpdateBlockingObstacle(playerTransform.position))
        {
            FaceBlockingObstacle(10f);
            if (cooldown <= 0f) { StartAttack(); return; }
        }
        else { FacePlayer(turnSpeed); }

        Vector3 toPlayer = playerTransform.position - transform.position;
        float height = Mathf.Abs(toPlayer.y);
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        bool inReach = distance <= attackDistance && height < 1.5f && CanSee(PlayerAimPoint());

        if (inReach && cooldown <= 0f && Vector3.Angle(transform.forward, toPlayer) < 25f &&
            (EnemyDirector.instance == null || EnemyDirector.instance.RequestAttackPermission(this)))
        {
            StartAttack();
            return;
        }

        // Walk until well inside his reach, so he doesn't stop and go at its edge
        approaching = !inReach || distance > (approaching ? attackDistance - 0.4f : attackDistance);
        if (approaching)
        {
            agent.speed = moveSpeed * SpeedMultiplier;
            SafeStopAgent(false);
            SafeSetDesitinationAgent(playerTransform.position);
        }
        else { SafeStopAgent(true); }

        // Nowhere to go (the player stands on something he can't reach): wait behind the shield instead of walking on the spot
        stillTime = approaching && agent.velocity.sqrMagnitude < 0.02f ? stillTime + Time.deltaTime : 0f;
        State wanted = approaching && stillTime < 0.4f ? State.Walk : State.Guard;
        if (wanted != currentState) { SetState(wanted); }
    }

    private void StartAttack()
    {
        stabbed = false;
        SetState(State.Attack, attackDuration);
        cooldown = attackDuration + attackCooldown;
        SoundManager.instance.HumanSound_Attack(SoundPosition);
        if (!HasBlockingObstacle) { IncomingAttackIndicator.Warn(transform, preAttackDuration / SpeedMultiplier); } // red warning if he's behind the player
    }

    private void Stab()
    {
        stabbed = true;
        SoundManager.instance.SwordSound_Air(SoundPosition);

        // Straight ahead, but up or down to the player's height (stairs)
        Vector3 from = ChestPosition, direction = transform.forward;
        Vector3 toPlayer = PlayerAimPoint() - from;
        direction.y = Mathf.Clamp(toPlayer.y / Mathf.Max(0.5f, new Vector2(toPlayer.x, toPlayer.z).magnitude), -0.7f, 0.7f);
        Vector3 tip = from + direction.normalized * spearReach;

        foreach (Collider hit in Physics.OverlapCapsule(from, tip, spearRadius, playerLayer))
        {
            if (!CanSee(PlayerAimPoint()) || !Players.Strike(hit, this)) { continue; } // calls GotParried when he was parried
            return;
        }
        HitBlockingObstacle();
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private void FacePlayer(float speed)
    {
        if (playerTransform == null) { return; }
        Vector3 look = playerTransform.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.0001f) { return; }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * speed);
    }

    // Chest height of the player's capsule
    private Vector3 PlayerAimPoint()
    {
        Collider cc = Players.Body(playerTransform);
        if (cc == null) { return playerTransform.position + Vector3.up; }
        Bounds b = cc.bounds;
        return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.65f), b.center.z);
    }

    private bool ShieldStops()
    {
        Transform from = Attacker;
        if (IsOpen || from == null) { return false; }
        if (currentState == State.Idle && !isPlayerDetected) { return false; } // taken by surprise
        Vector3 toPlayer = from.position - transform.position;
        toPlayer.y = 0f;
        return Vector3.Angle(transform.forward, toPlayer) <= shieldAngle * 0.5f;
    }

    // =========================================================
    // GETTING HURT
    // =========================================================

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        GetHit(isLeft, damageValue, isBlockable, CoopEnemies.WeaponKnockback(isLeftHand), damageImpactSound);
    }

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        GetHit(isLeft, damageValue, isBlockable, knockBackValue, damageImpactSound);
    }

    private void GetHit(bool isLeft, float damageValue, bool isBlockable, float knockback, DamageImpactSound sound)
    {
        if (isDied || isExecuted) { return; }
        bool behindShield = ShieldStops();

        if (behindShield && isBlockable)
        {
            if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Spark", ChestPosition + transform.forward * 0.4f); }
            SoundManager.instance.SwordSound_Metal(SoundPosition);
            if (currentState == State.Attack) { return; } // a hit on the shield doesn't stop the stab
            SetState(State.Block, blockDuration);
            ApplyKnockback(blockKnockbackForce);
            return;
        }

        if (behindShield) // a flame hits many times a second: he ducks behind the shield, but only once
        {
            if (currentState != State.Attack && currentState != State.Block) { SetState(State.Block, blockDuration); }
        }
        else if (!isStunned) { SetState(isLeft ? State.HitLeft : State.HitRight, hitDuration); }

        SpawnBlood(eyesTransform.position);
        switch (sound)
        {
            case DamageImpactSound.MetalFlesh:
                SoundManager.instance.SwordSound_Flesh(SoundPosition);
                SoundManager.instance.HumanSound_Grunt(SoundPosition);
                break;
            case DamageImpactSound.FireFlesh:
                SoundManager.instance.FireSound_Impact(SoundPosition);
                break;
        }

        ApplyKnockback(knockback);
        TakeDamage(damageValue);
    }

    // Kicking him again while he is open throws him back, but doesn't keep him open any longer
    private void OpenGuard(State reaction, float length, float openTime)
    {
        if (guardOpenLeft <= 0f) { guardOpenLeft = openTime; }
        SetState(reaction, length);
    }

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        if (isDied || isExecuted) { return; }
        if (!isStunned) { OpenGuard(State.Kicked, kickRecoveryTime, guardOpenTime); }

        ApplyKnockback(knockBackValue);
        SpawnBlood(eyesTransform.position);
        SoundManager.instance.HumanSound_Grunt(SoundPosition);
        TakeDamage(damageValue);
    }

    public override void GotParried(bool isLeftHand)
    {
        if (isDied || isExecuted || isStunned) { return; }
        OpenGuard(State.Parried, parryRecoveryTime, guardOpenTime);
        SoundManager.instance.HumanSound_Parried(SoundPosition);

        if (CoopEnemies.WeaponKnockback(isLeftHand) > 0f) { ApplyKnockback(CoopEnemies.WeaponKnockback(isLeftHand)); }
    }

    public override void GotStunned()
    {
        if (isDied || isExecuted) { return; }
        isStunned = true;
        guardOpenLeft = 0f;
        SetState(State.Stunned, stunRecoveryTime);
        if (EnemyDirector.instance != null) { EnemyDirector.instance.UnregisterEnemy(this); }
    }

    protected override bool OnKnockDown(float duration)
    {
        if (isDied || isExecuted) { return false; }
        guardOpenLeft = Mathf.Max(guardOpenLeft, duration, guardOpenTime);
        if (currentState != State.Kicked) { SetState(State.Kicked, kickRecoveryTime); } // then he stays open
        return true;
    }

    protected override bool OnLostTrail()
    {
        if (currentState != State.Idle && currentState != State.Walk && currentState != State.Guard) { return false; }
        SetState(State.Idle);
        return true;
    }

    // =========================================================
    // EXECUTION AND DEATH
    // =========================================================

    public override void GotExecuted()
    {
        isExecuted = true;
        executeTimer = executeDuration;
        SetState(State.Executed);
        LockDeathAnimSpeed(); // plays at normal speed
    }

    private void HandleExecute()
    {
        if (isDied) { return; }

        if (!isExecuted)
        {
            HealthComponent hp = CharacterHealthComponent;
            if (!isLowHealthStunnedOnce && hp.CurrentHP > 0f && hp.CurrentHP <= hp.MaxHP * hp.ExecutePercentage)
            {
                isLowHealthStunnedOnce = true;
                GotStunned();
            }
            return;
        }

        executeTimer -= Time.deltaTime;
        if (executeTimer > 0f || isExecutedOnce) { return; }
        isExecutedOnce = true;
        SoundManager.instance.SwordSound_Flesh(SoundPosition);
        SoundManager.instance.SwordSound_Execute(SoundPosition);
        SpawnBlood(eyesTransform.position);
        CharacterHealthComponent.SetHP(0f);
    }

    public override void Die()
    {
        if (!isDiedOnce)
        {
            isDied = true;
            isDiedOnce = true;
            isStunned = false;
            faceToCamera.isFaceYAxis = true;
            capsuleCol.enabled = false;
            agent.enabled = false;
            if (EnemyDirector.instance != null) { EnemyDirector.instance.UnregisterEnemy(this); }

            if (!isExecuted) // an executed body finishes its own animation
            {
                SetState(State.Death);
                SoundManager.instance.HumanSound_Died(SoundPosition);
            }
        }
        base.Die();
    }

    private static void SpawnBlood(Vector3 position)
    {
        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Blood", position); }
    }
}
