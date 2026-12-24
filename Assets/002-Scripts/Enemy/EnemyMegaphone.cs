using UnityEngine;

/// <summary>
/// The man with a megaphone for a head. He doesn't fight up close, he shouts:
///   - Alarm: the first time he spots the player he shouts in all directions. If nobody interrupts him he wakes the
///     enemies around him.
///   - Attack: a deep breath, then a sound wave that flies at the player (ShoutWave). It can be dodged and blocked.
///     Parry it and the shout goes back into his head.
///   - In between he keeps his distance and dances. He never blocks.
/// Each state plays the animator state with its own name, so the controller needs no parameters or transitions.
/// </summary>
public class EnemyMegaphone : EnemyEntity
{
    public enum State { Idle, Shout, Walk, Dance, Attack, Hit, Kicked, Parried, Stunned, Executed, Death }

    [SerializeField] private CapsuleCollider capsuleCol;
    [SerializeField] private Animator anim;
    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private float moveSpeed = 1.6f;

    [Header("Alarm")]
    [Tooltip("Enemies within this distance come for the player when his alarm isn't interrupted. 0 = no alarm.")]
    [SerializeField] private float alarmRadius = 12f;
    [Tooltip("Only wakes enemies on his own storey: the largest height difference.")]
    [SerializeField] private float alarmHeight = 3f;
    [Tooltip("Length of the Shout animation.")]
    [SerializeField] private float alarmDuration = 1.6f;
    [Tooltip("The moment the others hear him (the last shout of the animation).")]
    [SerializeField] private float alarmWakeTime = 1.3f;

    [Header("Shout Attack")]
    [SerializeField] private ShoutWave shoutWavePrefab;
    [SerializeField] private Transform mouth;
    [SerializeField] private float shoutRange = 8f;
    [SerializeField] private float shoutCooldown = 2.5f;
    [Tooltip("Breath before the shout: the wave leaves at this moment of the Attack animation.")]
    [SerializeField] private float preAttackDuration = 0.6f;
    [Tooltip("Length of the Attack animation.")]
    [SerializeField] private float attackDuration = 1.2f;
    [Tooltip("How hard the shout shoves the player back (half when blocked).")]
    [SerializeField] private float shoutPush = 6f;

    [Header("Distance")]
    [Tooltip("Comes closer when the player is further away than this.")]
    [SerializeField] private float preferredDistance = 6f;
    [Tooltip("Backs away when the player is closer than this.")]
    [SerializeField] private float retreatDistance = 2.5f;

    [Header("Reactions")]
    [SerializeField] private float hitDuration = 0.733f;
    [SerializeField] private float kickRecoveryTime = 0.8f;
    [SerializeField] private float parryRecoveryTime = 1.167f;
    [SerializeField] private float stunRecoveryTime = 4f;
    [Tooltip("The moment his head comes off in the Executed animation.")]
    [SerializeField] private float executeDuration = 0.3f;

    [Header("Voice")]
    [Tooltip("Pitch of his voice. Every sound below has its own volume.")]
    [SerializeField] private AudioSource voice;
    [Tooltip("Keep these short: the alarm repeats them every 0.4 s.")]
    [SerializeField] private Sound alarmSound;
    [Tooltip("Starts together with the Attack animation.")]
    [SerializeField] private Sound breathSound;
    [Tooltip("The moment the wave leaves.")]
    [SerializeField] private Sound attackSound;
    [SerializeField] private Sound hitSound;
    [SerializeField] private Sound kickedSound;
    [SerializeField] private Sound parriedSound;
    [SerializeField] private Sound diedSound;

    [System.Serializable]
    private class Sound
    {
        [Tooltip("One of these is picked each time. Empty = the sound that other human enemies make.")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
    }

    private const float ShoutBeat = 0.4f; // the alarm animation shouts on this beat

    [SerializeField] private State currentState = State.Idle;
    private float stateTime;    // seconds since the state started
    private float stateLength;  // seconds until it ends, 0 = open end
    private float cooldown;
    private int shoutsHeard;
    private bool alarmDone, wokeOthers, waveSent, waveLanded;
    private bool approaching;
    private float stillTime;
    private bool isExecuted, isExecutedOnce, isLowHealthStunnedOnce;
    private float executeTimer;

    private Vector3 SoundPosition => sprRndr.transform.position;

    protected override void Awake()
    {
        agent.speed = moveSpeed * SpeedMultiplier;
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
        if (!isDied && !isExecuted) { UpdateState(); }
        ShowState();
        HandleExecute();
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
        stillTime = 0f;
        faceToCamera.Mirrored = false;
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

    private void UpdateState()
    {
        if (cooldown > 0f) { cooldown -= Time.deltaTime; }

        // Swift elites play these two faster, so they also shout earlier
        bool shouting = currentState == State.Shout || currentState == State.Attack;
        stateTime += Time.deltaTime * (shouting ? SpeedMultiplier : 1f);
        bool over = stateLength > 0f && stateTime >= stateLength;

        switch (currentState)
        {
            case State.Idle:
                if (!isPlayerDetected) { break; }
                if (!alarmDone && alarmRadius > 0f) { StartAlarm(); } else { SetState(State.Walk); }
                break;

            case State.Shout:
                FacePlayer();
                UpdateAlarm();
                if (over) { SetState(State.Walk); }
                break;

            case State.Walk:
            case State.Dance:
                UpdateDistance();
                break;

            case State.Attack:
                FacePlayer();
                if (!waveSent && stateTime >= preAttackDuration) { SendWave(); }
                if (over) { SetState(State.Walk); }
                break;

            default: // Hit, Kicked, Parried, Stunned: wait until it wears off
                if (!over) { break; }
                isStunned = false;
                SetState(State.Walk);
                break;
        }
    }

    // ---- alarm ----

    private void StartAlarm()
    {
        alarmDone = true; // one try: stop him and the others sleep on
        wokeOthers = false;
        shoutsHeard = 0;
        SetState(State.Shout, alarmDuration);
    }

    private void UpdateAlarm()
    {
        if (stateTime >= shoutsHeard * ShoutBeat + 0.1f && stateTime < alarmDuration)
        {
            shoutsHeard++;
            if (!Say(alarmSound)) { SoundManager.instance.HumanSound_Attack(SoundPosition); }
        }

        if (wokeOthers || stateTime < alarmWakeTime) { return; }
        wokeOthers = true;

        int found = PhysicsQuery.Overlap(transform.position, alarmRadius, 1 << gameObject.layer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < found; i++)
        {
            EnemyEntity other = PhysicsQuery.Buffer[i].GetComponentInParent<EnemyEntity>();
            if (other == null || other == this || other.IsDead || other is EnemyBigKnight) { continue; } // bosses wait in their own room
            if (Mathf.Abs(other.transform.position.y - transform.position.y) > alarmHeight) { continue; }
            if (other is EnemyMegaphone colleague) { colleague.alarmDone = true; } // no chain of alarms through the whole floor
            other.PlayerDetected();
        }
    }

    // ---- distance and attack ----

    private void UpdateDistance()
    {
        if (playerTransform == null) { return; }
        if (IsTraversingLink) { if (currentState != State.Walk) { SetState(State.Walk); } return; }

        if (TargetIsDown) // he won
        {
            if (currentState != State.Dance) { SetState(State.Dance); }
            return;
        }

        FacePlayer();
        Vector3 toPlayer = playerTransform.position - transform.position;
        float distance = toPlayer.magnitude;
        bool sees = CanSee(PlayerAimPoint());

        if (cooldown <= 0f && sees && distance <= shoutRange)
        {
            StartShout();
            return;
        }

        // Walk until well inside the preferred distance, so he doesn't stop and go at its edge
        approaching = !sees || distance > (approaching ? preferredDistance - 1f : preferredDistance);
        bool retreating = !approaching && distance < retreatDistance;
        toPlayer.y = 0f;

        if (approaching || retreating)
        {
            SafeStopAgent(false);
            SafeSetDesitinationAgent(approaching ? playerTransform.position : transform.position - toPlayer.normalized * 4f);
        }
        else { SafeStopAgent(true); }

        // Standing still, also with his back against a wall: dance
        stillTime = (approaching || retreating) && agent.velocity.sqrMagnitude > 0.05f ? 0f : stillTime + Time.deltaTime;
        State wanted = stillTime > 0.25f ? State.Dance : State.Walk;
        if (wanted == currentState) { return; }
        currentState = wanted;
        ShowState();
    }

    private void StartShout()
    {
        waveSent = false;
        cooldown = shoutCooldown / SpeedMultiplier;
        SetState(State.Attack, attackDuration);
        Say(breathSound);
        IncomingAttackIndicator.Warn(transform, preAttackDuration / SpeedMultiplier); // red warning if he's behind the player
    }

    private void SendWave()
    {
        waveSent = true;
        if (!Say(attackSound)) { SoundManager.instance.HumanSound_Attack(SoundPosition); }
        Vector3 from = mouth.position;
        Vector3 direction = PlayerAimPoint() - from;
        if (shoutWavePrefab == null || direction.sqrMagnitude < 0.01f) { return; }
        Instantiate(shoutWavePrefab, from, Quaternion.LookRotation(direction)).Launch(this, playerLayer, obstacleLayer, shoutRange + 2f);
        CoopEnemies.SendShot(this, CoopEnemies.Shots.Wave, from, direction, shoutRange + 2f);
    }

    /// <summary>The wave reached the player: blocking, parrying and damage work like any enemy attack.</summary>
    public void WaveHit(PlayerController player, Vector3 direction)
    {
        if (isDied) { return; }
        float before = player.CharacterHealthComponent.CurrentHP;
        waveLanded = false;
        player.TakeSwordHit(this);
        if (!waveLanded) { return; } // parried, or the player can't be hit right now
        bool hurt = player.CharacterHealthComponent.CurrentHP < before;
        player.Push(direction.normalized * (hurt ? shoutPush : shoutPush * 0.5f));
    }

    /// <summary>Called by the player when the shout wasn't parried (hit or blocked).</summary>
    public override void AttackSuccessful() => waveLanded = true;

    public override bool ShotHit(PlayerController player, Vector3 direction) { WaveHit(player, direction); return false; }

    // =========================================================
    // HELPERS
    // =========================================================

    private void FacePlayer()
    {
        if (playerTransform == null) { return; }
        Vector3 look = playerTransform.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.0001f) { return; }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 10f);
    }

    // Chest height of the player's capsule
    private Vector3 PlayerAimPoint()
    {
        Collider cc = Players.Body(playerTransform);
        if (cc == null) { return playerTransform.position + Vector3.up; }
        Bounds b = cc.bounds;
        return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.65f), b.center.z);
    }

    /// <summary>Plays one of the clips. False when there are none.</summary>
    private bool Say(Sound sound)
    {
        if (voice == null || sound.clips == null || sound.clips.Length == 0) { return false; }
        voice.clip = sound.clips[Random.Range(0, sound.clips.Length)];
        voice.volume = sound.volume;
        SoundManager.instance.PlayNewSound(voice, SoundPosition, 100f);
        return true;
    }

    // A blow that kills him only plays his death sound
    private void CryOut(Sound sound)
    {
        if (CharacterHealthComponent.CurrentHP <= 0f) { return; }
        if (!Say(sound)) { SoundManager.instance.HumanSound_Grunt(SoundPosition); }
    }

    // =========================================================
    // GETTING HURT
    // =========================================================

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound damageImpactSound)
    {
        GetHurt(isLeft, damageValue, CoopEnemies.WeaponKnockback(isLeftHand), damageImpactSound);
    }

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound damageImpactSound)
    {
        GetHurt(isLeft, damageValue, knockBackValue, damageImpactSound);
    }

    private void GetHurt(bool isLeft, float damageValue, float knockback, DamageImpactSound sound)
    {
        if (isDied || isExecuted) { return; }

        if (!isStunned)
        {
            SetState(State.Hit, hitDuration);
            faceToCamera.Mirrored = !isLeft; // drawn reeling to the left
        }

        SpawnBlood(eyesTransform.position);
        switch (sound)
        {
            case DamageImpactSound.MetalFlesh:
                SoundManager.instance.SwordSound_Flesh(SoundPosition);
                break;
            case DamageImpactSound.FireFlesh:
                SoundManager.instance.FireSound_Impact(SoundPosition);
                break;
        }

        ApplyKnockback(knockback);
        TakeDamage(damageValue);
        if (sound == DamageImpactSound.MetalFlesh) { CryOut(hitSound); } // not for fire: a flame hits him many times a second
    }

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue)
    {
        if (isDied || isExecuted) { return; }
        if (!isStunned) { SetState(State.Kicked, kickRecoveryTime); }

        ApplyKnockback(knockBackValue);
        SpawnBlood(eyesTransform.position);
        TakeDamage(damageValue);
        CryOut(kickedSound);
    }

    /// <summary>His own shout goes back into his head.</summary>
    public override void GotParried(bool isLeftHand)
    {
        if (isDied || isExecuted || isStunned) { return; }
        SetState(State.Parried, parryRecoveryTime);
        if (!Say(parriedSound)) { SoundManager.instance.HumanSound_Parried(SoundPosition); }
    }

    public override void GotStunned()
    {
        if (isDied || isExecuted) { return; }
        isStunned = true;
        SetState(State.Stunned, stunRecoveryTime);
    }

    protected override bool OnKnockDown(float duration)
    {
        if (isExecuted) { return false; }
        SetState(State.Kicked, Mathf.Max(kickRecoveryTime, duration));
        return true;
    }

    protected override void OnKnockDownInterrupted()
    {
        if (currentState == State.Kicked) { stateTime = stateLength; } // up again, the hit's own reaction still plays
    }

    protected override bool OnLostTrail()
    {
        if (currentState != State.Idle && currentState != State.Walk && currentState != State.Dance) { return false; }
        SetState(State.Idle);
        return true;
    }

    // =========================================================
    // EXECUTION AND DEATH
    // =========================================================

    public override void GotExecuted()
    {
        StopAllCoroutines();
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
            if (!isLowHealthStunnedOnce && hp.CurrentHP <= hp.MaxHP * hp.ExecutePercentage)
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
            StopAllCoroutines();
            isDied = true;
            isDiedOnce = true;
            isStunned = false;
            faceToCamera.isFaceYAxis = true;
            capsuleCol.enabled = false;
            agent.enabled = false;

            if (!isExecuted) // an executed body finishes its own animation
            {
                SetState(State.Death);
                if (!Say(diedSound)) { SoundManager.instance.HumanSound_Died(SoundPosition); }
            }
        }
        base.Die();
    }

    private static void SpawnBlood(Vector3 position)
    {
        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject("Blood", position); }
    }
}
