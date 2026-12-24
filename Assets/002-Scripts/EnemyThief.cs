using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum EnemyThiefState
{
    Idle,
    Run,
    Flank,
    Attack1,
    Attack2,
    DamageLeft,
    DamageRight,
    BlockLeft,
    BlockRight,
    Parried,
    Kicked,
    Stunned,
    Executed,
    Died,
    // Brute only
    PreAttack,   // grab wind-up (kick opening)
    Hug,         // holding the player
    BlockKick,   // shrugs off a kick outside the wind-up
    KickedLoop   // knocked down, back in the sitting loop after a hit
}

public class EnemyThief : EnemyEntity
{
    [SerializeField] private CapsuleCollider capsuleCol;

    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private EnemyThiefState currentState;
    [SerializeField] private Animator anim;
    [SerializeField] private float moveSpeed;

    [Header("Combat Dynamics")]
    [SerializeField] private int maxAttackComboCount = 1;
    [SerializeField] private int maxHitsBeforeBlock = 2; // X times enemy can be hit before blocking
    [SerializeField] private int maxBlocksBeforeHit = 2; // X times enemy can be hit before blocking
    [SerializeField] private int currentHitCount = 0;
    [SerializeField] private float comboResetTime = 1.5f; // How long before the hit counter resets
    [SerializeField] private float attackRadius = 0.5f;
    [SerializeField] private float attackRange = 1.4f;
    private float hitResetTimer = 0f;
    private float flankTimer = 0f;
    private Vector3 currentFlankDestination;
    private bool isOpenForParry = false;

    [SerializeField] protected float preAttackRadius = 10f;     // Circle overlap range
    [SerializeField] protected float preAttackAngle = 90f;

    [Header("Parry & Recovery")]
    [SerializeField] private bool isParried = false;
    [SerializeField] private float parryRecoveryTime = 1.167f; // How long enemy is vulnerable after being parried
    private float parryTimer = 0f;

    [Header("Kick & Recovery")]
    [SerializeField] private bool isKicked = false;
    [SerializeField] private float kickRecoveryTime = 0.8f; // How long enemy is vulnerable after being parried
    private float kickTimer = 0f;

    [Header("Stunned & Recovery")]
    [SerializeField] private float stunRecoveryTime = 4f;
    private float stunTimer = 0f;

    [Header("Executed & Head")]
    [SerializeField] private GameObject headPrefab;
    [SerializeField] private Transform headSpawnTransform;
    [SerializeField] private RuntimeAnimatorController headAnimationController;

    private bool isExecuted = false;
    private bool isExecutedOnce = false;
    [SerializeField] private float executeDuration = 0.1466f; // All 0.293f
    private float executeTimer = 0f;

    [Header("State Timers")]
    [SerializeField] private float damageStunDuration = 0.5f; // How long the damage animation plays
    [SerializeField] private float blockDuration = 1f;        // How long the block animation plays
    private float stateTimer = 0f;

    private bool isBlockingActive = false;

    [Header("Turn-Swapping Settings")]
    [SerializeField] private float turnCooldownDuration = 3f;   // Cooldown before they can volunteer to attack again
    private float engagementTimer = 0f;
    private float turnCooldownTimer = 0f;

    private float attackCooldownDuration = 1.5f;
    private float currentAttackCooldown = 0f;
    private float preAttackDuration = 0.438f;
    private bool isPreAttackOnce = false;
    private bool isLowHealthStunnedOnce = false;

    private BruteGrab grab; // Brute: grabs instead of swinging

    [Header("Brute")]
    [Tooltip("Brute only: how long he holds the Block Kicked pose after shrugging off a kick.")]
    [SerializeField] private float blockKickDuration = 0.7f;
    private float bruteDamagedTime = 0.4f; // length of his Damaged animation (read from the animator)

    protected override void Awake()
    {
        grab = GetComponent<BruteGrab>();
        if (grab != null && anim != null && anim.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in anim.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name.Contains("Damaged")) { bruteDamagedTime = Mathf.Max(bruteDamagedTime, clip.length); }
            }
        }
        agent.speed = (moveSpeed) * SpeedMultiplier;
        agent.updateRotation = false;

        base.Awake();
    }

    protected override void Start()
    {
        moveSpeed *= GameManager.instance.enemyMoveSpeed;
        executeTimer = executeDuration;
        faceToCamera.isFaceYAxis = false;
        base.Start();
    }

    protected override void Update()
    {
        // Once executed, nothing may change the state back (it plays the headless death)
        if (isExecuted) { currentState = EnemyThiefState.Executed; }

        ChooseAnimation();
        HandleState();
        HandleBalance();
        if (currentState == EnemyThiefState.BlockLeft || currentState == EnemyThiefState.BlockRight || currentState == EnemyThiefState.BlockKick ||
            currentState == EnemyThiefState.DamageLeft || currentState == EnemyThiefState.DamageRight)
        {
            anim.speed = 1f; // block / hit animations always play at normal speed (not the 1.8x run speed)
        }
        HandleExecute();
        HandleGoreAnimController();

        base.Update();
    }

    private void CheckAttackVision()
    {
        if (isDied) { return; }
        if (playerTransform == null) { return; }
        if (TargetIsDown) { return; }

        bool playerInReach = PhysicsQuery.Any(transform.position, preAttackRadius, playerLayer);

        if (playerInReach)
        {
            Vector3 directionToPlayer = (playerTransform.position - eyesTransform.position).normalized;

            // FIX: Use transform.forward instead of eyesTransform.forward!
            float angleToPlayer = Vector3.Angle(transform.forward, directionToPlayer);

            if (angleToPlayer < preAttackAngle / 2)
            {
                float distanceToPlayer = Vector3.Distance(eyesTransform.position, playerTransform.position);

                if (!Physics.Raycast(eyesTransform.position, directionToPlayer, distanceToPlayer, obstacleLayer) && stateTimer <= 0f && kickTimer <= 0f)
                {
                    currentState = EnemyThiefState.Attack1;
                    return;
                }
            }
        }
    }

    private void HandleBalance()
    {
        if (isDied || !isPlayerDetected) { return; }

        if (turnCooldownTimer > 0f)
        {
            turnCooldownTimer -= Time.deltaTime;
        }

        // 1. Decay the combo hit counter if the player stops attacking
        if (hitResetTimer > 0 && !isParried)
        {
            hitResetTimer -= Time.deltaTime;
            if (hitResetTimer <= 0)
            {
                //currentHitCount = 0; // Reset the hit counter
            }
        }

        if (!isParried && !isKicked && !isStunned || isExecuted) { return; }

        // 2. Handle the parry vulnerability timer
        if (isParried)
        {
            engagementTimer -= Time.deltaTime;
            parryTimer -= Time.deltaTime;
            if (parryTimer <= 0)
            {
                // Enemy recovered from parry, back to normal
                isParried = false;
                currentHitCount = 0;
            }
        }

        if(isKicked)
        {
            engagementTimer -= Time.deltaTime;
            kickTimer -= Time.deltaTime;
            if(kickTimer <= 0)
            {
                isKicked = false;
            }
        }

        if(isStunned)
        {
            engagementTimer -= Time.deltaTime;
            stunTimer -= Time.deltaTime;
            if(stunTimer <= 0)
            {
                isStunned = false;
            }
        }

        if(!isParried && !isKicked && !isStunned && !isExecuted)
        {
            currentState = EnemyThiefState.Run;
        }

        if (currentState == EnemyThiefState.Run)
        {
            anim.speed = (1.8f) * SpeedMultiplier;
            agent.speed = (moveSpeed * 1.8f) * SpeedMultiplier;
        }
        else
        {
            anim.speed = (1f) * SpeedMultiplier;
            agent.speed = (moveSpeed) * SpeedMultiplier;
        }
    }

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        if (isDied) { return; }

        // Brute: blocks every weapon hit unless he's knocked down (kicked), stunned or parried
        if (grab != null)
        {
            if (BruteIsOpen()) { ApplyDamageState(isLeft, hitPoint, damageValue, isLeftHand, damageImpactSound); BruteHitTimer(); }
            else { ApplyBlockState(isLeft); }
            return;
        }

        // Refresh the combo reset timer every time a hit lands
        hitResetTimer = comboResetTime;

        if (isParried)
        {
            // If the enemy is in a parried state, they take the hit no matter what
            ApplyDamageState(isLeft, hitPoint, damageValue, isLeftHand, damageImpactSound);
        }
        else
        {
            if(isBlockable)
            {
                if (!isBlockingActive)
                {
                    if (currentHitCount >= maxHitsBeforeBlock && maxHitsBeforeBlock > 0)
                    {
                        currentHitCount = maxBlocksBeforeHit;
                        maxBlocksBeforeHit--;
                        isBlockingActive = true;

                        currentHitCount--;
                        ApplyBlockState(isLeft);
                    }
                    else
                    {
                        // Enemy takes the hit and increments the counter
                        currentHitCount++;
                        ApplyDamageState(isLeft, hitPoint, damageValue, isLeftHand, damageImpactSound);
                    }
                }
                else
                {
                    if (currentHitCount > 0)
                    {
                        currentHitCount--;
                        ApplyBlockState(isLeft);
                    }
                    else
                    {
                        isBlockingActive = false;
                        ApplyDamageState(isLeft, hitPoint, damageValue, isLeftHand, damageImpactSound);
                    }
                }
            }
            else
            {
                ApplyDamageState(isLeft, hitPoint, damageValue, isLeftHand, damageImpactSound);
            }       
        }
    }

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        if (isDied) { return; }

        // Brute: blocks blockable spells too, unless he's knocked down / stunned / parried
        if (grab != null)
        {
            if (BruteIsOpen() || !isBlockable) { ApplyDamageState(isLeft, hitPoint, damageValue, knockBackValue, damageImpactSound); BruteHitTimer(); }
            else { ApplyBlockState(isLeft); }
            return;
        }

        // Refresh the combo reset timer every time a hit lands
        hitResetTimer = comboResetTime;

        if (isParried)
        {
            // If the enemy is in a parried state, they take the hit no matter what
            ApplyDamageState(isLeft, hitPoint, damageValue, knockBackValue, damageImpactSound);
        }
        else
        {
            if (isBlockable)
            {
                if (!isBlockingActive)
                {
                    if (currentHitCount >= maxHitsBeforeBlock && maxHitsBeforeBlock > 0)
                    {
                        currentHitCount = maxBlocksBeforeHit;
                        maxBlocksBeforeHit--;
                        isBlockingActive = true;

                        currentHitCount--;
                        ApplyBlockState(isLeft);
                    }
                    else
                    {
                        // Enemy takes the hit and increments the counter
                        currentHitCount++;
                        ApplyDamageState(isLeft, hitPoint, damageValue, knockBackValue, damageImpactSound);
                    }
                }
                else
                {
                    if (currentHitCount > 0)
                    {
                        currentHitCount--;
                        ApplyBlockState(isLeft);
                    }
                    else
                    {
                        isBlockingActive = false;
                        ApplyDamageState(isLeft, hitPoint, damageValue, knockBackValue, damageImpactSound);
                    }
                }
            }
            else
            {
                ApplyDamageState(isLeft, hitPoint, damageValue, knockBackValue, damageImpactSound);
            }
        }
    }

    /// <summary>
    /// Call this method from your player's script when the player successfully parries this enemy.
    /// </summary>
    public override void GotParried(bool isLeftHand)
    {
        if(!isOpenForParry) { return; }

        currentState = EnemyThiefState.Parried;
        isParried = true;
        parryTimer = parryRecoveryTime;
        currentHitCount = 0;

        SoundManager.instance.HumanSound_Parried(sprRndr.transform.position);

        SafeStopAgent(true);

        float damageKnockbackForce = 0f;

        if(isLeftHand)
        {
            damageKnockbackForce = CoopEnemies.WeaponKnockback(true);
        }
        else
        {
            damageKnockbackForce = CoopEnemies.WeaponKnockback(false);
        }

        ApplyKnockback(damageKnockbackForce);
    }

    protected override bool OnKnockDown(float duration)
    {
        if (isExecuted) { return false; }
        currentState = EnemyThiefState.Kicked;
        isKicked = true;
        kickTimer = Mathf.Max(kickTimer, duration);
        SafeStopAgent(true);
        return true;
    }

    protected override void OnKnockDownInterrupted()
    {
        // Back up next frame (the hit's own reaction still plays)
        if (isKicked) { kickTimer = 0f; }
    }

    public override void GotExecuted()
    {
        // Stop attack / kick / leap coroutines: when they finish they set Run/Chase and would undo the execution
        StopAllCoroutines();
        currentState = EnemyThiefState.Executed;
        isExecuted = true;
        LockDeathAnimSpeed(); // the execution animation plays at normal speed

        SafeStopAgent(true);
    }

    public override void GotStunned()
    {
        if (grab != null) { grab.ForceRelease(); }
        currentState = EnemyThiefState.Stunned;
        isStunned = true;
        stunTimer = stunRecoveryTime;
        currentHitCount = 0;

        if (EnemyDirector.instance != null)
        {
            EnemyDirector.instance.UnregisterEnemy(this);
        }

        SafeStopAgent(true);
    }

    private void HandleExecute()
    {
        if(CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * CharacterHealthComponent.ExecutePercentage && !isLowHealthStunnedOnce)
        {
            isLowHealthStunnedOnce = true;
            GotStunned();
        }

        if(!isExecutedOnce && isExecuted)
        {
            if(executeTimer <= 0f)
            {
                isExecutedOnce = true;

                SoundManager.instance.SwordSound_Flesh(sprRndr.transform.position);
                SoundManager.instance.SwordSound_Execute(sprRndr.transform.position);

                if (ObjectPoolingManager.instance != null)
                {
                    ObjectPoolingManager.instance.SpawnObject("Blood", headSpawnTransform.position);
                }

                /*GameObject headObj = Instantiate(headPrefab);
                headObj.transform.position = headSpawnTransform.position;
                headObj.GetComponent<Animator>().runtimeAnimatorController = headAnimationController;*/
                CharacterHealthComponent.SetHP(0f);
            }
            else
            {
                executeTimer -= Time.deltaTime;
            }
        }
    }

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        // Brute: a kick during the grab wind-up cancels the grab and knocks him down for kickRecoveryTime
        // (Kicked -> Loop Kicked). Kicks while he's down just hurt (the timer isn't reset). Any other time he blocks it.
        if (grab != null && !isStunned && !isDied)
        {
            if (isKicked)
            {
                { var hitState = Random.value < 0.5f ? EnemyThiefState.DamageLeft : EnemyThiefState.DamageRight; currentState = hitState; hitRestart = true; } // replays from the 1st frame if it's the same side again (ChooseAnimation)
                BruteHitTimer();
                if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Blood", eyesTransform.position); }
                SoundManager.instance.HumanSound_Grunt(sprRndr.transform.position);
                TakeDamage(damageValue);
                return;
            }
            if (!grab.InterruptByKick())
            {
                BlockKick();
                return;
            }
        }
        if (!isStunned)
        {
            currentState = EnemyThiefState.Kicked;
            isKicked = true;
            kickTimer = kickRecoveryTime;
        }
            
        if (currentHitCount > 0)
        {
            currentHitCount -= 2;
        }

        SafeStopAgent(true);

        ApplyKnockback(knockBackValue);

        if (ObjectPoolingManager.instance != null)
        {
            ObjectPoolingManager.instance.SpawnObject("Blood", eyesTransform.position);
        }

        SoundManager.instance.HumanSound_Grunt(sprRndr.transform.position);

        TakeDamage(damageValue);
    }

    private void ApplyDamageState(bool isLeft, Vector3 hitPoint, float damageValue, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        if (isDied) { return; }

        if(!isStunned)
        {
            { var hitState = isLeft ? EnemyThiefState.DamageLeft : EnemyThiefState.DamageRight; currentState = hitState; hitRestart = true; } // replays from the 1st frame if it's the same side again (ChooseAnimation)
            stateTimer = damageStunDuration;
        }


        if (ObjectPoolingManager.instance != null)
        {
            ObjectPoolingManager.instance.SpawnObject("Blood", eyesTransform.position);
        }

        switch(damageImpactSound)
        {
            case DamageImpactSound.MetalFlesh:
                {
                    SoundManager.instance.SwordSound_Flesh(sprRndr.transform.position);
                    SoundManager.instance.HumanSound_Grunt(sprRndr.transform.position);
                }
                break;

            case DamageImpactSound.FireFlesh:
                {
                    SoundManager.instance.FireSound_Impact(sprRndr.transform.position);
                }
                break;
        }

        SafeStopAgent(true);

        float damageKnockbackForce = 0f;

        if (isLeftHand)
        {
            damageKnockbackForce = CoopEnemies.WeaponKnockback(true);
        }
        else
        {
            damageKnockbackForce = CoopEnemies.WeaponKnockback(false);
        }

        ApplyKnockback(damageKnockbackForce);

        TakeDamage(damageValue);
    }

    private void ApplyDamageState(bool isLeft, Vector3 hitPoint, float damageValue, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        if (isDied) { return; }

        if (!isStunned)
        {
            { var hitState = isLeft ? EnemyThiefState.DamageLeft : EnemyThiefState.DamageRight; currentState = hitState; hitRestart = true; } // replays from the 1st frame if it's the same side again (ChooseAnimation)
            stateTimer = damageStunDuration;
        }


        if (ObjectPoolingManager.instance != null)
        {
            ObjectPoolingManager.instance.SpawnObject("Blood", eyesTransform.position);
        }

        switch (damageImpactSound)
        {
            case DamageImpactSound.MetalFlesh:
                {
                    SoundManager.instance.SwordSound_Flesh(sprRndr.transform.position);
                    SoundManager.instance.HumanSound_Grunt(sprRndr.transform.position);
                }
                break;

            case DamageImpactSound.FireFlesh:
                {
                    SoundManager.instance.FireSound_Impact(sprRndr.transform.position);
                }
                break;
        }

        SafeStopAgent(true);

        ApplyKnockback(knockBackValue);

        TakeDamage(damageValue);
    }

    public override void Die()
    {
        if (grab != null) { grab.ForceRelease(); }
        if(!isDiedOnce)
        {
            isDied = true;
            isDiedOnce = true;

            faceToCamera.isFaceYAxis = true;
            capsuleCol.enabled = false;
            agent.enabled = false;

            if (EnemyDirector.instance != null)
            {
                EnemyDirector.instance.UnregisterEnemy(this);
            }

            if (!isExecuted)
            {
                currentState = EnemyThiefState.Died;
                SoundManager.instance.HumanSound_Died(sprRndr.transform.position);
            }
        }

        base.Die();
    }

    // Brute: open to hits only while knocked down, stunned or parried
    private bool BruteIsOpen() => isKicked || isStunned || isParried;

    // Brute: a hit while knocked down plays the whole Damaged animation, then returns to the sitting loop
    private void BruteHitTimer()
    {
        if (isKicked && !isStunned) { stateTimer = bruteDamagedTime; }
    }

    // Brute: shrugs off a kick outside the grab wind-up
    private void BlockKick()
    {
        currentState = EnemyThiefState.BlockKick;
        hitRestart = true; // blocks again: replay the block from its 1st frame
        stateTimer = blockKickDuration;
        SafeStopAgent(true);
        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Spark", eyesTransform.position); }
        SoundManager.instance.KickSound_Human(sprRndr.transform.position);
    }

    private void ApplyBlockState(bool isLeft)
    {
        if(isStunned) { return; }

        currentState = isLeft ? EnemyThiefState.BlockLeft : EnemyThiefState.BlockRight;
        hitRestart = true; // same side again: replay the block from its 1st frame
        stateTimer = blockDuration;

        if (ObjectPoolingManager.instance != null)
        {
            ObjectPoolingManager.instance.SpawnObject("Spark", eyesTransform.position);
        }

        SoundManager.instance.SwordSound_Metal(sprRndr.transform.position);

        SafeStopAgent(true);

        // Apply Light Knockback (sliding backward while blocking)
        ApplyKnockback(blockKnockbackForce);
    }

    public override void AttackSuccessful()
    {
        currentState = EnemyThiefState.Run;
    }

    private void HandleState()
    {
        if(isDied) { return; }

        // Brute winding up / holding the player: stand still and let the grab play out
        if (grab != null && grab.IsBusy)
        {
            SafeStopAgent(true);
            if (!isStunned && !isKicked) { currentState = grab.IsHolding ? EnemyThiefState.Hug : EnemyThiefState.PreAttack; }
            return;
        }
        if (currentState == EnemyThiefState.PreAttack || currentState == EnemyThiefState.Hug) { currentState = EnemyThiefState.Run; }

        // Countdown the timer for temporary states (Damage, Block, etc.)
        if ((stateTimer > 0) && !isStunned)
        {
            engagementTimer -= Time.deltaTime;
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0 && kickTimer <= 0)
            {
                // Timer finished, return to default behavior
                currentState = EnemyThiefState.Run;
            }
            else if (stateTimer <= 0 && grab != null && isKicked)
            {
                // Brute still knocked down: back to sitting (Loop Kicked), without replaying the fall
                currentState = EnemyThiefState.KickedLoop;
            }
        }

        if (currentAttackCooldown > 0f)
        {
            currentAttackCooldown -= Time.deltaTime;
        }

        switch (currentState)
        {
            case EnemyThiefState.Idle:
                {
                    if (!CalmWalking) { SafeStopAgent(true); }

                    if (isPlayerDetected)
                    {
                        if (EnemyDirector.instance != null && EnemyDirector.instance.RequestAttackPermission(this))
                        {
                            engagementTimer = Random.Range(5f, 8f);
                            currentState = EnemyThiefState.Run;
                        }
                        else
                        {
                            // If slots are full, enter a flanking/waiting pattern instead of swarming!
                            currentState = EnemyThiefState.Flank;
                        }
                    }
                }
                break;

            case EnemyThiefState.Run:
                {
                    SafeStopAgent(false);

                    isPreAttackOnce = false;

                    engagementTimer -= Time.deltaTime;
                    if (engagementTimer <= 0f)
                    {
                        YieldTurn();
                        break;
                    }

                    if (playerTransform != null)
                    {
                        Transform target = playerTransform;
                        SafeSetDesitinationAgent(target.position);

                        // Door/furniture in the way: hit it with the normal attack until it breaks
                        if (UpdateBlockingObstacle(target.position))
                        {
                            FaceBlockingObstacle(10f);
                            if (currentAttackCooldown <= 0f && stateTimer <= 0f && kickTimer <= 0f)
                            {
                                currentState = EnemyThiefState.Attack1;
                                break;
                            }
                        }

                        Vector3 lookDir = (target.position - transform.position).normalized;
                        lookDir.y = 0;
                        if (lookDir != Vector3.zero && !HasBlockingObstacle)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 10f);
                        }

                        // FIX 2: Only tick the engagement timer if they are close enough to be a threat!
                        // (e.g., within 6 meters). If they are far away, the clock pauses so they can catch up.
                        if (Vector3.Distance(transform.position, target.position) <= 6f)
                        {
                            engagementTimer -= Time.deltaTime;

                            if (engagementTimer <= 0f)
                            {
                                YieldTurn();
                                break;
                            }
                        }
                    }

                    if (grab != null)
                    {
                        grab.TryStart(); // Brute: grab instead of the normal attack
                    }
                    else if(currentAttackCooldown <= 0f)
                    {
                        CheckAttackVision();
                    }
                }
                break;

            case EnemyThiefState.Flank:
                {
                    SafeStopAgent(false);

                    // Periodically check if an attacker slot has opened up
                    if (turnCooldownTimer <= 0f && EnemyDirector.instance != null && EnemyDirector.instance.RequestAttackPermission(this))
                    {
                        engagementTimer = Random.Range(5f, 8f);
                        currentState = EnemyThiefState.Run;
                        break;
                    }

                    if (playerTransform != null)
                    {
                        Transform target = playerTransform;

                        // REALISM FIX: Always keep eyes on the player while flanking!
                        Vector3 lookDir = (target.position - transform.position).normalized;
                        lookDir.y = 0;
                        if (lookDir != Vector3.zero)
                        {
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 10f);
                        }

                        // REALISM FIX: Tactical Backpedaling. If player gets within 3 meters, back away!
                        if (Vector3.Distance(transform.position, target.position) < 3f)
                        {
                            Vector3 retreatPos = transform.position - lookDir * 4f; // Push destination backward
                            SafeSetDesitinationAgent(retreatPos);
                        }
                        else
                        {
                            // Normal Strafe Logic
                            flankTimer -= Time.deltaTime;
                            if (flankTimer <= 0f || SafeGetRemainingDistance() < 1f)
                            {
                                float randomAngleOffset = Random.Range(-80f, 80f);
                                float randomRadius = Random.Range(3, 5);

                                Vector3 forwardDir = target.forward;
                                Vector3 rotatedDirection = Quaternion.Euler(0f, randomAngleOffset, 0f) * forwardDir;

                                Vector3 offset = rotatedDirection * randomRadius;
                                currentFlankDestination = target.position + offset;

                                flankTimer = Random.Range(1.8f, 2.5f);
                            }
                            SafeSetDesitinationAgent(currentFlankDestination);
                        }
                    }
                }
                break;

            case EnemyThiefState.Attack1:
                {
                    SafeStopAgent(false);
                    engagementTimer -= Time.deltaTime;

                    if(stateTimer <= 0 && kickTimer <= 0)
                    {
                        if (!isPreAttackOnce)
                        {
                            isPreAttackOnce = true;
                            StartCoroutine(AttackSequence());
                        }
                    }
                }
                break;
        }
    }

    private void YieldTurn()
    {
        if (EnemyDirector.instance != null)
        {
            // FIX: Always release the slot so the next enemy can take their turn!
            EnemyDirector.instance.ReleaseAttackPermission(this);
        }

        currentState = EnemyThiefState.Flank;
        turnCooldownTimer = turnCooldownDuration; // Force them to wait before attacking again
    }

    private IEnumerator AttackSequence()
    {
        isOpenForParry = false;

        for(int i = 0; i < maxAttackComboCount; i++)
        {
            if(i == maxAttackComboCount - 1)
            {
                currentState = EnemyThiefState.Attack2;
                hitRestart = true; // Thief (no IsAttack2): the last swing replays the attack from its 1st frame
                isOpenForParry = true;
            }

            SoundManager.instance.HumanSound_Attack(sprRndr.transform.position);
            IncomingAttackIndicator.Warn(transform, preAttackDuration / SpeedMultiplier); // red warning if it's behind the player
            yield return new WaitForSeconds(preAttackDuration / SpeedMultiplier);

            if(stateTimer > 0 || kickTimer > 0 && isParried && isDied) { yield break; }

            if (currentState == EnemyThiefState.Attack1 || currentState == EnemyThiefState.Attack2)
            {
                Vector3 startPos = sprRndr.gameObject.transform.position;
                Vector3 endPos = startPos + (SwingDirection(sprRndr.transform) * attackRange);

                Collider[] hitPlayers = Physics.OverlapCapsule(startPos, endPos, attackRadius, playerLayer);

                if (hitPlayers.Length > 0)
                {
                    Players.Strike(hitPlayers, this);
                }
                else
                {
                    HitBlockingObstacle();
                }

                // Apply the cooldown
                currentAttackCooldown = attackCooldownDuration / SpeedMultiplier;

                // 3. IMPORTANT: Free the enemy from the Attack state so they can move again

            }
        }

        if(!isParried)
            currentState = EnemyThiefState.Run;
    }

    protected void HandleGoreAnimController()
    {
        if (animationController_34HP == null || animationController_67HP == null || animationController_100HP == null) { return; }

        RuntimeAnimatorController targetController = null;

        if (CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * 0.34f)
        {
            targetController = animationController_34HP;
        }
        else if (CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * 0.67f)
        {
            targetController = animationController_67HP;
        }
        else
        {
            targetController = animationController_100HP;
        }

        if (anim.runtimeAnimatorController != targetController)
        {
            // 1. Get current state info before switching
            AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);
            int stateNameHash = stateInfo.fullPathHash;
            float normalizedTime = stateInfo.normalizedTime;

            // 2. Switch the controller
            anim.runtimeAnimatorController = targetController;

            // 3. Restore the state. The hit that crossed the HP line has usually just switched the state
            //    (e.g. Run -> DamageLeft) before the old animator played it, so jump straight into the state of
            //    the current bool from its start; otherwise carry on where the old controller was.
            int wanted = StateForBool(lastStateHash);
            if (wanted != 0 && wanted != stateNameHash) { anim.Play(wanted, 0, 0f); }
            else { anim.Play(stateNameHash, 0, normalizedTime); }

            // 4. A new controller starts with all its parameters off. Put the current state's bool back,
            //    otherwise e.g. a killing blow that also swaps the blood version leaves IsDied off and the
            //    corpse drifts back to Idle (ChooseAnimation only sets bools when the state changes).
            if (lastStateHash != 0) { anim.SetBool(lastStateHash, true); }
        }
    }

    // The animator state an "IsX" bool leads to: "IsDamageLeft" -> Base Layer.DamageLeft, "IsAttack1" -> Base Layer.Attack.
    // 0 if the controller has no state of that name.
    private int StateForBool(int boolHash)
    {
        if (boolHash == 0 || anim == null || anim.runtimeAnimatorController == null) { return 0; }
        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.nameHash != boolHash) { continue; }
            string name = p.name.StartsWith("Is") ? p.name.Substring(2) : p.name;
            int h = Animator.StringToHash("Base Layer." + name);
            if (anim.HasState(0, h)) { return h; }
            h = Animator.StringToHash("Base Layer." + name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));
            return anim.HasState(0, h) ? h : 0;
        }
        return 0;
    }

    private static readonly Dictionary<EnemyThiefState, int> StateToHash = new Dictionary<EnemyThiefState, int>
    {
        { EnemyThiefState.Idle, Animator.StringToHash("IsIdle") },
        { EnemyThiefState.Run, Animator.StringToHash("IsRun") },
        { EnemyThiefState.Flank, Animator.StringToHash("IsRun") },
        { EnemyThiefState.Attack1, Animator.StringToHash("IsAttack1") },
        { EnemyThiefState.Attack2, Animator.StringToHash("IsAttack2") },
        { EnemyThiefState.BlockLeft, Animator.StringToHash("IsBlockLeft") },
        { EnemyThiefState.BlockRight, Animator.StringToHash("IsBlockRight") },
        { EnemyThiefState.DamageLeft, Animator.StringToHash("IsDamageLeft") },
        { EnemyThiefState.DamageRight, Animator.StringToHash("IsDamageRight") },
        { EnemyThiefState.Parried, Animator.StringToHash("IsParried") },
        { EnemyThiefState.Kicked, Animator.StringToHash("IsKicked") },
        { EnemyThiefState.Stunned, Animator.StringToHash("IsStunned") },
        { EnemyThiefState.Executed, Animator.StringToHash("IsExecuted") },
        { EnemyThiefState.Died, Animator.StringToHash("IsDied") },
        { EnemyThiefState.PreAttack, Animator.StringToHash("IsAttack1") },
        { EnemyThiefState.Hug, Animator.StringToHash("IsAttack2") },
        { EnemyThiefState.BlockKick, Animator.StringToHash("IsBlockLeft") },
        { EnemyThiefState.KickedLoop, Animator.StringToHash("IsKicked") }
    };

    // Brute animator (Enemy_Brute.controller): Idle, Run, PreAttack, Attack, Kicked -> Loop Kicked, Block Kicked,
    // Block Sword (Left/Right), Damaged Left/Right, Stunned -> Loop Stunned, Died, Executed
    private static readonly Dictionary<EnemyThiefState, int> BruteStateToHash = new Dictionary<EnemyThiefState, int>
    {
        { EnemyThiefState.Idle, Animator.StringToHash("IsIdle") },
        { EnemyThiefState.Run, Animator.StringToHash("IsRun") },
        { EnemyThiefState.Flank, Animator.StringToHash("IsRun") },
        { EnemyThiefState.Attack1, Animator.StringToHash("IsPreAttack") },  // door / furniture bashing
        { EnemyThiefState.Attack2, Animator.StringToHash("IsAttack") },
        { EnemyThiefState.PreAttack, Animator.StringToHash("IsPreAttack") },
        { EnemyThiefState.Hug, Animator.StringToHash("IsAttack") },
        { EnemyThiefState.Kicked, Animator.StringToHash("IsKicked") },
        { EnemyThiefState.Parried, Animator.StringToHash("IsKicked") },
        { EnemyThiefState.BlockKick, Animator.StringToHash("IsBlockKick") },
        { EnemyThiefState.KickedLoop, Animator.StringToHash("IsKickedLoop") },
        { EnemyThiefState.BlockLeft, Animator.StringToHash("IsBlockLeft") },
        { EnemyThiefState.BlockRight, Animator.StringToHash("IsBlockRight") },
        { EnemyThiefState.DamageLeft, Animator.StringToHash("IsDamageLeft") },
        { EnemyThiefState.DamageRight, Animator.StringToHash("IsDamageRight") },
        { EnemyThiefState.Stunned, Animator.StringToHash("IsStunned") },
        { EnemyThiefState.Executed, Animator.StringToHash("IsExecuted") },
        { EnemyThiefState.Died, Animator.StringToHash("IsDied") }
    };

    private int lastStateHash; // Keep track of the last active hash

    // After a jump / ladder climb: put the current state's animation back (see EnemyEntity.OnDropLinkFinished)
    protected override void OnDropLinkFinished() => ReassertStateBool(lastStateHash, anim);

    // Lost the player (loop tunnel): only while running about, not mid-attack, grabbing or hurt
    protected override bool OnLostTrail()
    {
        if (isStunned || isKicked || stateTimer > 0f || (grab != null && grab.IsBusy)) { return false; }
        if (currentState != EnemyThiefState.Idle && currentState != EnemyThiefState.Run && currentState != EnemyThiefState.Flank) { return false; }
        currentState = EnemyThiefState.Idle;
        return true;
    }
    private bool hitRestart;   // a hit / block landed: replay its animation if the state stays the same

    private static readonly int IsAttack1Hash = Animator.StringToHash("IsAttack1");
    private static readonly int IsAttack2Hash = Animator.StringToHash("IsAttack2");
    private int hasAttack2 = -1; // -1 not checked yet, 0 no, 1 yes (the Thief's animator only has IsAttack1, the Soldier's has both)

    // The Thief's animator has no IsAttack2: its last combo swing plays the IsAttack1 animation again instead
    private int ResolveHash(int hash)
    {
        if (hash != IsAttack2Hash || anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) { return hash; }
        if (hasAttack2 < 0)
        {
            hasAttack2 = 0;
            foreach (AnimatorControllerParameter p in anim.parameters) { if (p.nameHash == IsAttack2Hash) { hasAttack2 = 1; break; } }
        }
        return hasAttack2 == 1 ? hash : IsAttack1Hash;
    }

    protected override bool UsesStealth => true;
    public override bool IsIdle => currentState == EnemyThiefState.Idle;
    private EnemyThiefState Shown => currentState == EnemyThiefState.Idle && CalmWalking ? EnemyThiefState.Run : currentState; // on patrol

    private void ChooseAnimation()
    {
        // 1. Get the hash for the current state (the Brute has his own animator parameters)
        var stateMap = grab != null ? BruteStateToHash : StateToHash;
        if (stateMap.TryGetValue(Shown, out int currentHash))
        {
            currentHash = ResolveHash(currentHash);
            // 2. Only update if the state actually changed. Same hit side again: the bool doesn't change, so the
            //    hit animation is restarted from its 1st frame instead (on the main and blood animators).
            if (currentHash == lastStateHash)
            {
                if (hitRestart) { hitRestart = false; ReplayHitAnimation(anim); }
                return;
            }
            hitRestart = false; // a new state plays from its start anyway

            // 3. Reset the previous animation and set the new one
            if (lastStateHash != 0)
            {
                anim.SetBool(lastStateHash, false);

                if(animGore34 != null)
                    animGore34.SetBool(lastStateHash, false);

                if (animGore67 != null)
                    animGore67.SetBool(lastStateHash, false);
            }

            anim.SetBool(currentHash, true);

            if (animGore34 != null)
                animGore34.SetBool(currentHash, true);

            if (animGore67 != null)
                animGore67.SetBool(currentHash, true);

            lastStateHash = currentHash;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 trueForward = sprRndr.gameObject.transform.forward;
        Vector3 originPos = sprRndr.gameObject.transform.position;

        // --- 1. PRE-ATTACK VISION CONE (Orange) ---
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(originPos, preAttackRadius);

        Vector3 leftPreAttackRay = Quaternion.Euler(0, -preAttackAngle, 0) * trueForward;
        Vector3 rightPreAttackRay = Quaternion.Euler(0, preAttackAngle, 0) * trueForward;

        Gizmos.DrawRay(originPos, leftPreAttackRay * preAttackRadius);
        Gizmos.DrawRay(originPos, rightPreAttackRay * preAttackRadius);

        // --- 2. PHYSICAL ATTACK SPHERECAST (Red) ---
        Gizmos.color = Color.red;

        Gizmos.DrawRay(originPos, trueForward * attackRange);
        Gizmos.DrawWireSphere(originPos, attackRadius);

        Vector3 endPosition = originPos + (trueForward * attackRange);
        Gizmos.DrawWireSphere(endPosition, attackRadius);
    }
}
