using UnityEngine;

/// <summary>
/// What the Torch Peasant, the Bell Monk and the Crossbowman have in common: noticing the player, keeping a distance,
/// getting hit, kicked, stunned and executed, dying, and three looks that get bloodier.
/// Each state plays the animator state with its own name, so the controllers need no parameters or transitions.
/// A new enemy only says what he does when he is ready (Decide) and how his own actions go (UpdateAction).
/// </summary>
public abstract class EnemyWithStates : EnemyEntity
{
    public enum State { Idle, Walk, Ready, Run, Pour, Ring, Strike, Shoot, Reload, Kicked, Parried, HitLeft, HitRight, Stunned, Executed, Death }

    [SerializeField] protected CapsuleCollider capsuleCol;
    [SerializeField] protected Animator anim;
    [SerializeField] protected SpriteRenderer sprRndr;
    [SerializeField] protected float moveSpeed = 1.8f;
    [SerializeField] protected float turnSpeed = 8f;

    [Header("Distance")]
    [Tooltip("Comes closer when the player is further away than this.")]
    [SerializeField] protected float preferredDistance = 6f;
    [Tooltip("Backs away when the player is closer than this. 0 = never.")]
    [SerializeField] protected float retreatDistance = 3f;

    [Header("Reactions")]
    [SerializeField] private float hitDuration = 0.433f;
    [SerializeField] private float kickRecoveryTime = 0.867f;
    [SerializeField] protected float parryRecoveryTime = 0.933f;
    [SerializeField] private float stunRecoveryTime = 4f;
    [Tooltip("The moment his head comes off in the Executed animation.")]
    [SerializeField] private float executeDuration = 0.3f;

    [SerializeField] protected State currentState = State.Idle;
    protected float stateTime;    // seconds since the state started
    protected float stateLength;  // seconds until it ends, 0 = open end
    protected float cooldown;     // seconds until his next action
    private float stillTime;
    private bool approaching, retreating;
    protected bool isExecuted;
    private bool isExecutedOnce, isLowHealthStunnedOnce;
    private float executeTimer;

    protected Vector3 SoundPosition => sprRndr.transform.position;
    protected bool PlayerIsDead => TargetIsDown;

    // =========================================================
    // WHAT EVERY ENEMY DECIDES FOR HIMSELF
    // =========================================================

    /// <summary>Called while he is ready or walking. True = he started something else than walking.</summary>
    protected abstract bool Decide(Vector3 toPlayer, float distance, bool sees);

    /// <summary>Called every frame during his own actions (everything that isn't walking or a reaction).</summary>
    protected abstract void UpdateAction(bool over);

    /// <summary>He was hit, kicked, stunned or killed: stop what he was doing.</summary>
    protected virtual void OnInterrupted() { }

    protected virtual void OnNoticed() { }

    /// <summary>What he does when a reaction has worn off.</summary>
    protected virtual void Recover() => SetState(State.Ready);

    // =========================================================
    // STATES
    // =========================================================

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
        stateTime += Time.deltaTime * (currentState == State.Stunned ? 1f : SpeedMultiplier); // the animator runs faster too
        if (!isDied && !isExecuted) { UpdateState(); }
        ShowState();
        HandleExecute();
        ShowWounds();
        base.Update();
    }

    protected void SetState(State next, float length = 0f)
    {
        bool restart = next == currentState; // e.g. a second hit while he still reels from the first
        currentState = next;
        stateTime = 0f;
        stateLength = length;
        if (next != State.Walk && next != State.Run) { SafeStopAgent(true); }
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
        bool over = stateLength > 0f && stateTime >= stateLength;

        switch (currentState)
        {
            case State.Idle:
                if (!isPlayerDetected || PlayerIsDead) { break; }
                OnNoticed();
                Recover();
                break;

            case State.Walk:
            case State.Ready:
                UpdateReady();
                break;

            case State.Kicked:
            case State.Parried:
            case State.HitLeft:
            case State.HitRight:
            case State.Stunned:
                if (!over) { break; }
                isStunned = false;
                Recover();
                break;

            default:
                UpdateAction(over);
                break;
        }
    }

    private void UpdateReady()
    {
        if (playerTransform == null) { return; }
        if (IsTraversingLink) { if (currentState != State.Walk) { SetState(State.Walk); } return; }
        if (PlayerIsDead) { SetState(State.Idle); return; }

        FacePlayer(turnSpeed);
        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        bool sees = CanSee(PlayerAimPoint());
        if (Decide(toPlayer, distance, sees)) { return; }

        // Walk until well inside the distance he likes, so he doesn't stop and go at its edge
        float inner = Mathf.Min(1f, preferredDistance * 0.2f);
        approaching = !sees || distance > (approaching ? preferredDistance - inner : preferredDistance);
        retreating = !approaching && distance < (retreating ? retreatDistance + 1f : retreatDistance);
        if (approaching || retreating)
        {
            agent.speed = moveSpeed * SpeedMultiplier;
            SafeStopAgent(false);
            SafeSetDesitinationAgent(approaching ? playerTransform.position : transform.position - toPlayer.normalized * 3f);
        }
        else { SafeStopAgent(true); }

        // Nowhere to go (a wall behind him, a closed door): stand instead of walking on the spot
        stillTime = (approaching || retreating) && agent.velocity.sqrMagnitude < 0.02f ? stillTime + Time.deltaTime : 0f;
        State wanted = (approaching || retreating) && stillTime < 0.4f ? State.Walk : State.Ready;
        if (wanted != currentState) { SetState(wanted); }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    protected bool Faces(Vector3 toPlayer, float degrees) => Vector3.Angle(transform.forward, toPlayer) < degrees;

    protected void FacePlayer(float speed)
    {
        if (playerTransform == null) { return; }
        Vector3 look = playerTransform.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.0001f) { return; }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * speed);
    }

    // Chest height of the player's capsule
    protected Vector3 PlayerAimPoint()
    {
        Collider cc = Players.Body(playerTransform);
        if (cc == null) { return playerTransform.position + Vector3.up; }
        Bounds b = cc.bounds;
        return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.65f), b.center.z);
    }

    // =========================================================
    // GETTING HURT
    // =========================================================

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        GetHit(isLeft, damageValue, CoopEnemies.WeaponKnockback(isLeftHand), damageImpactSound);
    }

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        GetHit(isLeft, damageValue, knockBackValue, damageImpactSound);
    }

    private void GetHit(bool isLeft, float damageValue, float knockback, DamageImpactSound sound)
    {
        if (isDied || isExecuted) { return; }

        // A flame hits many times a second: let him finish most of the movement before it starts again
        bool reeling = currentState == State.HitLeft || currentState == State.HitRight;
        if (!isStunned && !(sound == DamageImpactSound.FireFlesh && reeling && stateTime < 0.3f)) { React(isLeft ? State.HitLeft : State.HitRight, hitDuration); }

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

    private void React(State reaction, float length)
    {
        OnInterrupted();
        SetState(reaction, length);
    }

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        if (isDied || isExecuted) { return; }
        if (!isStunned) { React(State.Kicked, kickRecoveryTime); }

        ApplyKnockback(knockBackValue);
        SpawnBlood(eyesTransform.position);
        SoundManager.instance.HumanSound_Grunt(SoundPosition);
        TakeDamage(damageValue);
    }

    public override void GotParried(bool isLeftHand)
    {
        if (isDied || isExecuted || isStunned) { return; }
        React(State.Parried, parryRecoveryTime);
        SoundManager.instance.HumanSound_Parried(SoundPosition);
    }

    public override void GotStunned()
    {
        if (isDied || isExecuted) { return; }
        isStunned = true;
        React(State.Stunned, stunRecoveryTime);
    }

    protected override bool OnKnockDown(float duration)
    {
        if (isDied || isExecuted) { return false; }
        React(State.Kicked, Mathf.Max(kickRecoveryTime, duration));
        return true;
    }

    protected override void OnKnockDownInterrupted()
    {
        if (currentState == State.Kicked) { stateTime = stateLength; } // up again, the hit's own reaction still plays
    }

    protected override bool OnLostTrail()
    {
        if (currentState != State.Idle && currentState != State.Walk && currentState != State.Ready) { return false; }
        SetState(State.Idle);
        return true;
    }

    // =========================================================
    // EXECUTION AND DEATH
    // =========================================================

    public override void GotExecuted()
    {
        OnInterrupted();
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

            if (!isExecuted) // an executed body finishes its own animation
            {
                OnInterrupted();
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
