using UnityEngine;

/// <summary>
/// The Bell Monk: stays behind the others and rings his bell, which makes them faster for a while (BellBlessing, a golden ring at their feet).
///   - Any hit or kick before the bell sounds stops him. When he dies, or is stunned, everybody he helped is normal again.
///   - Alone, or when the player comes close, he strikes with the bell: slow, weak, can be blocked and parried.
/// </summary>
public class EnemyBellMonk : EnemyWithStates
{
    [Header("Bell")]
    [Tooltip("The golden ring: one spreads around him, one lies under everybody he helps.")]
    [SerializeField] private SpriteRenderer ringPrefab;
    [SerializeField] private float ringRadius = 9f;
    [Tooltip("How much faster the others move and fight.")]
    [SerializeField] private float speedBonus = 1.3f;
    [SerializeField] private float bonusDuration = 6f;
    [Tooltip("The moment the bell sounds in the Ring animation.")]
    [SerializeField] private float ringTime = 0.7f;
    [SerializeField] private float ringDuration = 1.5f;
    [Tooltip("Seconds between the end of one ringing and the next. Longer than the bonus: there is always a pause.")]
    [SerializeField] private float ringCooldown = 7f;
    [SerializeField] private float firstRingDelay = 1f;
    [Tooltip("Template for the sound of the bell.")]
    [SerializeField] private AudioSource bellSound;

    [Header("Strike")]
    [SerializeField] private float strikeRange = 1.9f;
    [Tooltip("The moment the blow lands in the Strike animation.")]
    [SerializeField] private float strikeTime = 0.533f;
    [SerializeField] private float strikeDuration = 0.933f;
    [SerializeField] private float strikeCooldown = 1.8f;
    [Tooltip("How close he comes when nobody is left to help.")]
    [SerializeField] private float aloneDistance = 1.5f;

    private float strikeWait, helperDistance, helperRetreat, lookTimer;
    private bool done, hasCompany;
    private static readonly Collider[] Near = new Collider[48];

    protected override void Awake()
    {
        helperDistance = preferredDistance;
        helperRetreat = retreatDistance;
        base.Awake();
    }

    protected override void OnNoticed() => cooldown = Mathf.Max(cooldown, firstRingDelay);

    protected override void Update()
    {
        if (strikeWait > 0f) { strikeWait -= Time.deltaTime * SpeedMultiplier; }
        base.Update();
    }

    protected override bool Decide(Vector3 toPlayer, float distance, bool sees)
    {
        lookTimer -= Time.deltaTime;
        if (lookTimer <= 0f)
        {
            lookTimer = 0.25f;
            hasCompany = ForCompany(null) > 0;
            preferredDistance = hasCompany ? helperDistance : aloneDistance;
            retreatDistance = hasCompany ? helperRetreat : 0f;
        }

        if (sees && strikeWait <= 0f && distance <= strikeRange && Faces(toPlayer, 30f) && MayAttack())
        {
            done = false;
            strikeWait = strikeDuration + strikeCooldown;
            SetState(State.Strike, strikeDuration);
            SoundManager.instance.HumanSound_Attack(SoundPosition);
            IncomingAttackIndicator.Warn(transform, strikeTime / SpeedMultiplier); // red warning if he's behind the player
            return true;
        }
        if (cooldown <= 0f && hasCompany)
        {
            done = false;
            cooldown = ringDuration + ringCooldown;
            SetState(State.Ring, ringDuration);
            return true;
        }
        return false;
    }

    protected override void UpdateAction(bool over)
    {
        if (currentState == State.Ring)
        {
            FacePlayer(turnSpeed);
            if (!done && stateTime >= ringTime) { done = true; RingBell(); }
        }
        else
        {
            if (!done) { FacePlayer(turnSpeed * 0.5f); }
            if (!done && stateTime >= strikeTime) { done = true; Strike(); }
        }
        if (!over || IsReacting) { return; }
        Release();
        SetState(State.Ready);
    }

    private bool IsReacting => currentState != State.Ring && currentState != State.Strike; // a parry happens inside Strike()

    private void RingBell()
    {
        if (bellSound != null) { SoundManager.instance.PlayNewSound(bellSound, SoundPosition, 100f); }
        BellBlessing.Pulse(ringPrefab, transform.position, ringRadius);
        CoopEnemies.SendShot(this, CoopEnemies.Shots.BellPulse, transform.position, transform.forward, ringRadius);
        ForCompany(e =>
        {
            BellBlessing.Give(e, this, speedBonus, bonusDuration, ringPrefab);
            CoopEnemies.SendShot(this, CoopEnemies.Shots.Bless, e.transform.position, transform.forward, bonusDuration, e.CoopId);
        });
    }

    // Everybody near who is after the player too. Bosses have their own speed, another monk rings for himself.
    private int ForCompany(System.Action<EnemyEntity> what)
    {
        int found = 0, n = Physics.OverlapSphereNonAlloc(transform.position, ringRadius, Near, 1 << gameObject.layer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            EnemyEntity e = Near[i].GetComponentInParent<EnemyEntity>();
            if (e == null || e == this || e.IsDead || !e.IsPlayerDetected || e is EnemyBellMonk || e.GetComponent<CastleLordPhases>() != null) { continue; }
            found++;
            what?.Invoke(e);
        }
        return found;
    }

    private void Strike()
    {
        SoundManager.instance.SwordSound_Air(SoundPosition);
        if (playerTransform == null) { return; }
        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.magnitude > strikeRange + 0.3f || !Faces(toPlayer, 45f) || !CanSee(PlayerAimPoint())) { return; }
        Players.Strike(playerTransform, this); // block, parry (GotParried) and damage like any enemy attack
    }

    private bool MayAttack() => EnemyDirector.instance == null || EnemyDirector.instance.RequestAttackPermission(this);
    private void Release() { if (EnemyDirector.instance != null) { EnemyDirector.instance.ReleaseAttackPermission(this); } }
    protected override void OnInterrupted() => Release();

    /// <summary>The bell only helps while he is on his feet.</summary>
    public bool KeepsBlessing => !isDied && !isExecuted && !isStunned;

    public override void Die()
    {
        base.Die();
        Release();
    }
}
