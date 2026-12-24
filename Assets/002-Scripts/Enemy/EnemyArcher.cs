using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum EnemyArcherState
{
    Idle,
    Reposition, // Replaces Flank/Run to maintain distance
    Attack,
    DamageLeft,
    DamageRight,
    Kicked,
    Stunned,
    Executed,
    Died
}

public class EnemyArcher : EnemyEntity
{
    [SerializeField] private CapsuleCollider capsuleCol;
    [SerializeField] private Animator anim;
    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private float moveSpeed = 3.5f;

    [Header("Ranged Combat Settings")]
    [SerializeField] private GameObject arrowPrefab;
    [SerializeField] private Transform firePoint;            // Where the arrow spawns (e.g., the bow)
    [SerializeField] private float preferredDistance = 12f;  // Ideal distance to shoot from
    [SerializeField] private float retreatDistance = 6f;     // Distance at which the archer runs away
    [SerializeField] private float shootCooldown = 2.5f;
    [SerializeField] private float preAttackDuration = 0.5f; // How long the draw-bow animation takes

    [Header("Kick & Recovery")]
    [SerializeField] private bool isKicked = false;
    [SerializeField] private float kickRecoveryTime = 0.8f; // How long enemy is vulnerable after being parried
    private float kickTimer = 0f;

    private float currentCooldown = 0f;
    private bool isShootingOnce = false;

    [Header("State Settings")]
    [SerializeField] private EnemyArcherState currentState;
    [SerializeField] private float damageStunDuration = 0.5f;
    private float stateTimer = 0f;
    private float stunTimer = 0f;
    [SerializeField] private float stunRecoveryTime = 4f;

    [Header("Gore & Execution")]
    [SerializeField] private Transform headSpawnTransform;
    private bool isExecuted = false;
    private bool isExecutedOnce = false;
    private float executeTimer = 0.1466f;

    private bool isLowHealthStunnedOnce = false;

    protected override void Awake()
    {
        agent.speed = (moveSpeed) * SpeedMultiplier;
        agent.updateRotation = false;
        base.Awake();
    }

    protected override void Start()
    {
        faceToCamera.isFaceYAxis = false;
        base.Start();
    }

    protected override void Update()
    {
        // Once executed, nothing may change the state back (it plays the headless death)
        if (isExecuted) { currentState = EnemyArcherState.Executed; }

        ChooseAnimation();
        HandleState();
        HandleBalance();
        HandleExecute();
        base.Update();
    }

    private void HandleState()
    {
        if (isDied) { return; }
        if (isExecuted || isStunned) { return; }

        // Tick down cooldowns
        if (currentCooldown > 0f) currentCooldown -= Time.deltaTime;
        if (stateTimer > 0f)
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f && !isDied) currentState = EnemyArcherState.Idle;
        }

        switch (currentState)
        {
            case EnemyArcherState.Idle:
                if (!CalmWalking) { SafeStopAgent(true); }
                if (isPlayerDetected && stateTimer <= 0f)
                {
                    currentState = EnemyArcherState.Reposition;
                }
                break;

            case EnemyArcherState.Reposition:
                SafeStopAgent(false);
                isShootingOnce = false;

                if (playerTransform != null)
                {
                    float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
                    Vector3 lookDir = (playerTransform.position - transform.position).normalized;
                    lookDir.y = 0;

                    // Always look at the player
                    if (lookDir != Vector3.zero)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 10f);
                    }

                    // Tactical Movement: Back away if too close, move forward if too far
                    if (distanceToPlayer < retreatDistance)
                    {
                        Vector3 retreatPos = transform.position - (lookDir * 5f);
                        SafeSetDesitinationAgent(retreatPos);
                    }
                    else if (distanceToPlayer > preferredDistance)
                    {
                        SafeSetDesitinationAgent(playerTransform.position);
                    }
                    else
                    {
                        // In the "Goldilocks" zone - stop moving and shoot
                        SafeStopAgent(true);

                        // Raycast to ensure we aren't shooting a wall[cite: 6]
                        // Check the real 3D line to the player's chest (the arrow's path), not a flat one at eye level
                        Vector3 eyes = eyesTransform.position;
                        Vector3 toTarget = PlayerAimPoint() - eyes;
                        if (currentCooldown <= 0f && !Physics.Raycast(eyes, toTarget.normalized, toTarget.magnitude, obstacleLayer))
                        {
                            currentState = EnemyArcherState.Attack;
                        }
                    }
                }
                break;

            case EnemyArcherState.Attack:
                SafeStopAgent(true);

                if (TargetIsDown) { return; }

                if (!isShootingOnce)
                {
                    isShootingOnce = true;
                    StartCoroutine(ShootSequence());
                }
                break;
        }
    }

    private void HandleBalance()
    {
        if (isDied || !isPlayerDetected) { return; }

        if (!isKicked && !isStunned || isExecuted) { return; }

        if (isKicked)
        {
            kickTimer -= Time.deltaTime;
            if (kickTimer <= 0)
            {
                isKicked = false;
            }
        }

        if (isStunned)
        {
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0)
            {
                isStunned = false;
            }
        }

        if (!isKicked && !isStunned && !isExecuted && !isDied)
        {
            currentState = EnemyArcherState.Reposition;
        }
    }

    // Chest height of the player's capsule (the transform pivot is at the feet or the middle depending on setup)
    private Vector3 PlayerAimPoint()
    {
        Collider cc = Players.Body(playerTransform);
        if (cc != null)
        {
            Bounds b = cc.bounds;
            return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.65f), b.center.z);
        }
        return playerTransform.position + Vector3.up * 1f;
    }

    private IEnumerator ShootSequence()
    {
        if(isDied) { yield break; }

        // 1. Pre-attack: Draw the bow (Aiming phase)
        SoundManager.instance.BowSound_String(sprRndr.transform.position);
        IncomingAttackIndicator.Warn(transform, preAttackDuration / SpeedMultiplier); // red warning if it's behind the player

        yield return new WaitForSeconds(preAttackDuration / SpeedMultiplier);

        // 2. Fire if not interrupted by damage/death
        if (!isDied && currentState == EnemyArcherState.Attack && playerTransform != null)
        {
            // Aim at the player's chest in 3D, so arrows tilt up/down at players above or below (stairs, ledges)
            Vector3 targetPos = PlayerAimPoint();

            Vector3 shootDir = (targetPos - firePoint.position).normalized;

            GameObject arrowObj = Instantiate(arrowPrefab, firePoint.position, Quaternion.LookRotation(shootDir));
            ArrowProjectile arrow = arrowObj.GetComponent<ArrowProjectile>();

            CoopEnemies.SendShot(this, CoopEnemies.Shots.Arrow, firePoint.position, shootDir);

            if (arrow != null)
            {
                arrow.damage = attackDamage;
                arrow.staminaDamage = staminaDamage;
            }

            // Optional: Play bow string sound
            // SoundManager.instance.BowSound_Release();

            currentCooldown = shootCooldown / SpeedMultiplier;
            currentState = EnemyArcherState.Reposition;
        }
    }

    // --- Damage & Execution Overrides (Mirrors EnemyThief[cite: 7]) ---

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        if (isDied) return;

        // Archers don't block. They just take the hit.
        if(!isStunned)
        {
            { var hitState = isLeft ? EnemyArcherState.DamageLeft : EnemyArcherState.DamageRight; bool sameSide = hitState == currentState; currentState = hitState; if (sameSide) { ReplayHitAnimation(anim); } } // same side again: replay the hit instead of freezing
            stateTimer = damageStunDuration;
        }

        SafeStopAgent(true);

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

        TakeDamage(damageValue); // Derived from EnemyEntity[cite: 6]
    }

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        if (isDied) return;

        // Archers don't block. They just take the hit.
        if (!isStunned)
        {
            { var hitState = isLeft ? EnemyArcherState.DamageLeft : EnemyArcherState.DamageRight; bool sameSide = hitState == currentState; currentState = hitState; if (sameSide) { ReplayHitAnimation(anim); } } // same side again: replay the hit instead of freezing
            stateTimer = damageStunDuration;
        }

        SafeStopAgent(true);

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

        ApplyKnockback(knockBackValue);

        TakeDamage(damageValue); // Derived from EnemyEntity[cite: 6]
    }

    public override void GotStunned()
    {
        currentState = EnemyArcherState.Stunned;
        isStunned = true;
        stunTimer = stunRecoveryTime;
        SafeStopAgent(true);
    }

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        if (!isStunned)
        {
            currentState = EnemyArcherState.Kicked;
            isKicked = true;
            kickTimer = kickRecoveryTime;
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


    protected override bool OnKnockDown(float duration)
    {
        if (isExecuted) { return false; }
        currentState = EnemyArcherState.Kicked;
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
        currentState = EnemyArcherState.Executed;
        isExecuted = true;
        LockDeathAnimSpeed(); // the execution animation plays at normal speed
        SafeStopAgent(true);
    }

    private void HandleExecute()
    {
        if (CharacterHealthComponent.CurrentHP <= CharacterHealthComponent.MaxHP * CharacterHealthComponent.ExecutePercentage && !isLowHealthStunnedOnce)
        {
            isLowHealthStunnedOnce = true;
            GotStunned();
        }

        if (isExecuted && !isExecutedOnce)
        {
            if (executeTimer <= 0f)
            {
                isExecutedOnce = true;
                SoundManager.instance.SwordSound_Flesh(sprRndr.transform.position);
                SoundManager.instance.SwordSound_Execute(sprRndr.transform.position);

                if (ObjectPoolingManager.instance != null)
                {
                    ObjectPoolingManager.instance.SpawnObject("Blood", headSpawnTransform.position);
                }

                CharacterHealthComponent.SetHP(0f);
            }
            else
            {
                executeTimer -= Time.deltaTime;
            }
        }
    }

    public override void Die()
    {
        StopAllCoroutines();

        if (!isDiedOnce)
        {
            isDied = true;
            isDiedOnce = true;
            faceToCamera.isFaceYAxis = true;
            capsuleCol.enabled = false;
            agent.enabled = false;

            if (!isExecuted)
            {
                currentState = EnemyArcherState.Died;
                SoundManager.instance.HumanSound_Died(sprRndr.transform.position);
            }
        }
        base.Die();
    }

    // --- Animation Handling ---
    private static readonly Dictionary<EnemyArcherState, int> StateToHash = new Dictionary<EnemyArcherState, int>
    {
        { EnemyArcherState.Idle, Animator.StringToHash("IsIdle") },
        { EnemyArcherState.Reposition, Animator.StringToHash("IsRun") },
        { EnemyArcherState.Attack, Animator.StringToHash("IsAttack") },
        { EnemyArcherState.DamageLeft, Animator.StringToHash("IsDamageLeft") },
        { EnemyArcherState.DamageRight, Animator.StringToHash("IsDamageRight") },
        { EnemyArcherState.Kicked, Animator.StringToHash("IsKicked") },
        { EnemyArcherState.Stunned, Animator.StringToHash("IsStunned") },
        { EnemyArcherState.Executed, Animator.StringToHash("IsExecuted") },
        { EnemyArcherState.Died, Animator.StringToHash("IsDied") }
    };

    private int lastStateHash;

    // After a jump / ladder climb: put the current state's animation back (see EnemyEntity.OnDropLinkFinished)
    protected override void OnDropLinkFinished() => ReassertStateBool(lastStateHash, anim);

    // Lost the player (loop tunnel): only while moving about, not mid-shot or hurt
    protected override bool OnLostTrail()
    {
        if (isExecuted || isStunned) { return false; }
        if (currentState != EnemyArcherState.Idle && currentState != EnemyArcherState.Reposition) { return false; }
        currentState = EnemyArcherState.Idle;
        stateTimer = 0f;
        return true;
    }
    protected override bool UsesStealth => true;
    public override bool IsIdle => currentState == EnemyArcherState.Idle;
    private EnemyArcherState Shown => currentState == EnemyArcherState.Idle && CalmWalking ? EnemyArcherState.Reposition : currentState; // on patrol

    private void ChooseAnimation()
    {
        if (StateToHash.TryGetValue(Shown, out int currentHash))
        {
            if (currentHash == lastStateHash) return;

            if (lastStateHash != 0)
            {
                anim.SetBool(lastStateHash, false);
                animGore34.SetBool(lastStateHash, false);
                animGore67.SetBool(lastStateHash, false);
            }

            anim.SetBool(currentHash, true);
            lastStateHash = currentHash;
            animGore34.SetBool(currentHash, true);
            animGore67.SetBool(currentHash, true);
        }
    }
}