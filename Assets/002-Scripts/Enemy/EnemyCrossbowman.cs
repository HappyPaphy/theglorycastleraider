using UnityEngine;

/// <summary>
/// The Crossbowman: one strong bolt after a long aim, then an even longer reload.
///   - He stops following the player just before he shoots, so a step aside at the right moment is enough.
///   - The bolt can be blocked. Parry it and it flies back into him.
///   - While he reloads he can't do anything. Any hit or kick costs him the bolt, so he has to start reloading again.
/// </summary>
public class EnemyCrossbowman : EnemyWithStates
{
    [Header("Crossbow")]
    [SerializeField] private CrossbowBolt boltPrefab;
    [Tooltip("Where the bolt starts.")]
    [SerializeField] private Transform muzzle;
    [SerializeField] private float maxShootDistance = 13f;
    [Tooltip("The moment of the Shoot animation when the bolt leaves.")]
    [SerializeField] private float releaseTime = 1f;
    [Tooltip("Seconds before that when he stops following the player.")]
    [SerializeField] private float holdStill = 0.25f;
    [SerializeField] private float shootDuration = 1.4f;
    [SerializeField] private float reloadDuration = 2.5f;
    [Tooltip("Seconds between reloading and the next shot.")]
    [SerializeField] private float shootDelay = 0.7f;
    [Tooltip("Damage he takes from his own bolt after a parry.")]
    [SerializeField] private float returnedBoltDamage = 30f;

    private bool loaded = true, shot, aimed, parried;
    private Vector3 target;

    protected override void OnNoticed() => cooldown = Mathf.Max(cooldown, shootDelay);

    protected override bool Decide(Vector3 toPlayer, float distance, bool sees)
    {
        if (!loaded) { StartReload(); return true; }
        if (cooldown > 0f || !sees || distance > maxShootDistance || !Faces(toPlayer, 20f)) { return false; }
        shot = aimed = false;
        SetState(State.Shoot, shootDuration);
        IncomingAttackIndicator.Warn(transform, releaseTime / SpeedMultiplier); // red warning if he's behind the player
        return true;
    }

    private void StartReload() => SetState(State.Reload, reloadDuration);

    protected override void Recover()
    {
        if (loaded) { SetState(State.Ready); } else { StartReload(); }
    }

    protected override void UpdateAction(bool over)
    {
        if (currentState == State.Reload)
        {
            FacePlayer(turnSpeed * 0.5f);
            if (!over) { return; }
            loaded = true;
            cooldown = shootDelay;
            SetState(State.Ready);
            return;
        }

        if (!aimed)
        {
            FacePlayer(turnSpeed);
            if (stateTime >= releaseTime - holdStill) { aimed = true; target = PlayerAimPoint(); }
        }
        if (!shot && stateTime >= releaseTime) { Shoot(); }
        if (over) { StartReload(); }
    }

    private void Shoot()
    {
        shot = true;
        loaded = false;
        SoundManager.instance.BowSound_String(SoundPosition);
        if (boltPrefab == null) { return; }
        Vector3 eyes = eyesTransform.position, from = muzzle.position;
        if (Physics.Linecast(eyes, from, obstacleLayer, QueryTriggerInteraction.Ignore)) { from = eyes; } // the crossbow is inside a wall
        Instantiate(boltPrefab, from, Quaternion.LookRotation(target - from)).Launch(this, playerLayer);
        CoopEnemies.SendShot(this, CoopEnemies.Shots.Bolt, from, target - from);
    }

    /// <summary>The bolt touches the player: blocking, parrying and damage work like any enemy attack. True when it was parried.</summary>
    public bool BoltHit(PlayerController player)
    {
        parried = false;
        player.TakeSwordHit(this); // calls GotParried when it was parried
        return parried;
    }

    /// <summary>Only his bolt can be parried. He feels it when it is back (BoltCameBack).</summary>
    public override void GotParried(bool isLeftHand) => parried = true;

    public override bool ShotHit(PlayerController player, Vector3 direction) => BoltHit(player);
    public override void ShotCameBack() => BoltCameBack();

    public void BoltCameBack()
    {
        if (isDied || isExecuted) { return; }
        base.GotParried(false);
        TakeDamage(returnedBoltDamage);
    }

    protected override void OnInterrupted() => loaded = false;
}
