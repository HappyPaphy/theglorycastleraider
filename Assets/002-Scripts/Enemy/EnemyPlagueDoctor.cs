using UnityEngine;

/// <summary>
/// The Plague Doctor: throws bottles of poison (PoisonBottle) that leave a cloud on the floor (PoisonCloud).
///   - He aims at where the player stands, so whoever keeps moving is never hit. The cloud blocks that spot for a while.
///   - The bottle can be blocked. Parry it and it bursts on his own mask.
///   - He is helpless up close: he can't throw, only back away slowly. Any hit or kick stops a throw.
///   - He never chases fast, so running past him always works.
/// Each state plays the animator state with its own name, so the controllers need no parameters or transitions.
/// </summary>
public class EnemyPlagueDoctor : EnemyEntity
{
    public enum State { Idle, Walk, Ready, Throw, Kicked, Parried, HitLeft, HitRight, Stunned, Executed, Death }

    [SerializeField] private CapsuleCollider capsuleCol;
    [SerializeField] private Animator anim;
    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private float moveSpeed = 1.6f;
    [SerializeField] private float turnSpeed = 8f;

    [Header("Bottle")]
    [SerializeField] private PoisonBottle bottlePrefab;
    [Tooltip("Where the bottle leaves his hand.")]
    [SerializeField] private Transform hand;
    [Tooltip("He throws when the player is between these distances. Closer than the first he only backs away.")]
    [SerializeField] private float minThrowDistance = 2.4f;
    [SerializeField] private float maxThrowDistance = 8f;
    [Tooltip("The moment of the Throw animation when the bottle leaves his hand.")]
    [SerializeField] private float releaseTime = 0.6f;
    [Tooltip("Length of the Throw animation: he also takes a new bottle out of his bag.")]
    [SerializeField] private float throwDuration = 1.5f;
    [Tooltip("Seconds between the end of a throw and the next one.")]
    [SerializeField] private float throwCooldown = 2.8f;
    [Tooltip("Seconds before the first throw after he has seen the player.")]
    [SerializeField] private float firstThrowDelay = 0.7f;
    [Tooltip("Damage of one hit of the cloud, as a part of Attack Damage (that is what the bottle itself does).")]
    [SerializeField] private float cloudDamagePart = 0.75f;
    [Tooltip("Damage he takes from his own bottle after a parry.")]
    [SerializeField] private float returnedBottleDamage = 15f;

    [Header("Distance")]
    [Tooltip("Comes closer when the player is further away than this.")]
    [SerializeField] private float preferredDistance = 6f;
    [Tooltip("Backs away when the player is closer than this.")]
    [SerializeField] private float retreatDistance = 3f;

    [Header("Reactions")]
    [SerializeField] private float hitDuration = 0.433f;
    [SerializeField] private float kickRecoveryTime = 0.867f;
    [SerializeField] private float parryRecoveryTime = 0.933f;
    [SerializeField] private float stunRecoveryTime = 4f;
    [Tooltip("The moment his head comes off in the Executed animation.")]
    [SerializeField] private float executeDuration = 0.3f;

    [SerializeField] private State currentState = State.Idle;
    private float stateTime;    // seconds since the state started
    private float stateLength;  // seconds until it ends, 0 = open end
    private float cooldown;
    private float stillTime;
    private bool approaching, retreating, thrown, bottleParried;
    private bool isExecuted, isExecutedOnce, isLowHealthStunnedOnce;
    private float executeTimer;

    private Vector3 SoundPosition => sprRndr.transform.position;

    /// <summary>Damage of one hit of the cloud.</summary>
    public float CloudDamage => attackDamage * cloudDamagePart;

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
        bool over = stateLength > 0f && stateTime >= stateLength;

        switch (currentState)
        {
            case State.Idle:
                if (isPlayerDetected && !PlayerIsDead)
                {
                    cooldown = Mathf.Max(cooldown, firstThrowDelay);
                    SetState(State.Ready);
                }
                break;

            case State.Walk:
            case State.Ready:
                UpdateDistance();
                break;

            case State.Throw:
                if (!thrown) { FacePlayer(turnSpeed); }
                if (!thrown && stateTime >= releaseTime) { ThrowBottle(); }
                if (over) { SetState(State.Ready); }
                break;

            default: // Kicked, Parried, HitLeft, HitRight, Stunned: wait until it wears off
                if (!over) { break; }
                isStunned = false;
                SetState(State.Ready);
                break;
        }
    }

    private bool PlayerIsDead => TargetIsDown;

    // ---- keeping his distance and throwing ----

    private void UpdateDistance()
    {
        if (playerTransform == null) { return; }
        if (IsTraversingLink) { if (currentState != State.Walk) { SetState(State.Walk); } return; }
        if (PlayerIsDead) { SetState(State.Idle); return; }

        FacePlayer(turnSpeed);
        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        bool sees = CanSee(PlayerAimPoint());

        if (cooldown <= 0f && sees && distance >= minThrowDistance && distance <= maxThrowDistance && Vector3.Angle(transform.forward, toPlayer) < 25f)
        {
            StartThrow();
            return;
        }

        // Walk until well inside the distance he likes, so he doesn't stop and go at its edge
        approaching = !sees || distance > (approaching ? preferredDistance - 1f : preferredDistance);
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

    private void StartThrow()
    {
        thrown = false;
        SetState(State.Throw, throwDuration);
        cooldown = throwDuration + throwCooldown;
        SoundManager.instance.HumanSound_Attack(SoundPosition);
        IncomingAttackIndicator.Warn(transform, releaseTime / SpeedMultiplier); // red warning if he's behind the player
    }

    private void ThrowBottle()
    {
        thrown = true;
        SoundManager.instance.SwordSound_Air(SoundPosition);
        if (bottlePrefab == null) { return; }
        Vector3 eyes = eyesTransform.position, from = hand.position;
        if (Physics.Linecast(eyes, from, obstacleLayer, QueryTriggerInteraction.Ignore)) { from = eyes; } // his hand is inside a wall
        Vector3 feet = PlayerAimPoint();
        Collider cc = Players.Body(playerTransform);
        if (cc != null) { feet.y = cc.bounds.min.y; }
        Instantiate(bottlePrefab, from, Quaternion.identity).Launch(this, feet, playerLayer, CloudDamage);
        CoopEnemies.SendShot(this, CoopEnemies.Shots.Bottle, from, feet, CloudDamage);
    }

    /// <summary>The bottle touches the player: blocking, parrying and damage work like any enemy attack. True when it was parried.</summary>
    public bool BottleHit(PlayerController player)
    {
        bottleParried = false;
        player.TakeSwordHit(this); // calls GotParried when it was parried
        return bottleParried;
    }

    /// <summary>The player sent the bottle back: it bursts on his mask.</summary>
    public void BottleCameBack()
    {
        if (isDied || isExecuted) { return; }
        if (!isStunned) { SetState(State.Parried, parryRecoveryTime); }
        SoundManager.instance.HumanSound_Parried(SoundPosition);
        TakeDamage(returnedBottleDamage);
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
        if (!isStunned && !(sound == DamageImpactSound.FireFlesh && reeling && stateTime < 0.3f)) { SetState(isLeft ? State.HitLeft : State.HitRight, hitDuration); }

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

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        if (isDied || isExecuted) { return; }
        if (!isStunned) { SetState(State.Kicked, kickRecoveryTime); }

        ApplyKnockback(knockBackValue);
        SpawnBlood(eyesTransform.position);
        SoundManager.instance.HumanSound_Grunt(SoundPosition);
        TakeDamage(damageValue);
    }

    /// <summary>Only his bottle can be parried. He feels it when it is back (BottleCameBack).</summary>
    public override void GotParried(bool isLeftHand) => bottleParried = true;

    public override bool ShotHit(PlayerController player, Vector3 direction) => BottleHit(player);
    public override void ShotCameBack() => BottleCameBack();

    public override void GotStunned()
    {
        if (isDied || isExecuted) { return; }
        isStunned = true;
        SetState(State.Stunned, stunRecoveryTime);
    }

    protected override bool OnKnockDown(float duration)
    {
        if (isDied || isExecuted) { return false; }
        SetState(State.Kicked, Mathf.Max(kickRecoveryTime, duration));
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
