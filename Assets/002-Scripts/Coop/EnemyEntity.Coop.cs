using UnityEngine;

/// <summary>
/// Enemies and more than one player: whom to go for, who is hitting, and shots that hit somebody on another PC.
/// Alone the target is always PlayerController.instance.
/// </summary>
public partial class EnemyEntity
{
    /// <summary>The same number on every PC in a co-op run (0 = not shared).</summary>
    public int CoopId { get; set; }

    /// <summary>The player it is after.</summary>
    public Transform Target => playerTransform;

    /// <summary>That player is dead or down.</summary>
    protected bool TargetIsDown => Players.IsDown(playerTransform);

    private const float TargetCheckEvery = 0.3f;
    private const float KeepAttackerFor = 3f;

    private float nextTargetCheck, keepTargetUntil;
    private int lastHitBy;

    private void StartCoop()
    {
        if (!Coop.Online) { return; }
        playerLayer |= 1 << Coop.AvatarLayer;
        CoopEnemies.Started(this);
        ChooseTarget();
    }

    /// <summary>Goes for this player for a while (the one it saw, or the one who hit it).</summary>
    public void SetTarget(Transform who, float seconds = KeepAttackerFor)
    {
        if (who == null || Players.IsDown(who)) { return; }
        playerTransform = who;
        keepTargetUntil = Time.time + seconds;
    }

    // The nearest one it can see, but no turning back and forth between two players who stand equally close
    private void ChooseTarget()
    {
        nextTargetCheck = Time.time + TargetCheckEvery;
        bool down = Players.IsDown(playerTransform) || Players.Avatar(playerTransform) is CoopAvatar a && a != null && !a.IsHere;
        if (!down && Time.time < keepTargetUntil) { return; }
        Transform best = null;
        float least = float.MaxValue;
        foreach (Transform who in Players.Living)
        {
            float far = Reach(who);
            if (who == playerTransform && !down) { far *= 0.7f; }
            if (far < least) { least = far; best = who; }
        }
        if (best != null) { playerTransform = best; }
    }

    // Somebody behind a wall is further away than it looks: there is a way to walk round it
    private float Reach(Transform who)
    {
        Vector3 from = eyesTransform != null ? eyesTransform.position : transform.position + Vector3.up;
        float far = Vector3.Distance(transform.position, who.position);
        return Physics.Linecast(from, who.position, obstacleLayer, QueryTriggerInteraction.Ignore) ? far * 2f + 5f : far;
    }

    private void UpdateCoop()
    {
        if (Coop.IsHost && (playerTransform == null || Time.time >= nextTargetCheck)) { ChooseTarget(); }
    }

    /// <summary>Where the blow or push comes from: the player who is hitting it right now.</summary>
    protected Transform Attacker
    {
        get
        {
            Transform t = Coop.IsHost ? CoopEnemies.Attacker : null;
            return t != null ? t : playerTransform;
        }
    }

    private void RememberHitter()
    {
        if (!Coop.IsHost) { return; }
        lastHitBy = CoopEnemies.HitterId;
        SetTarget(CoopEnemies.Attacker);
    }

    /// <summary>Where a swing goes. The picture always looks at this PC's camera, so for somebody else it aims at them.</summary>
    protected Vector3 SwingDirection(Transform picture)
    {
        if (!Coop.IsHost || playerTransform == null || Players.IsLocal(playerTransform)) { return picture.forward; }
        Vector3 to = playerTransform.position - transform.position;
        to.y = 0f;
        return to.sqrMagnitude > 0.001f ? to.normalized : transform.forward;
    }

    // ---------- Shots (bolts, bottles, shouts): they only know this class, so they also work for puppets ----------

    /// <summary>Its shot reached the player on this PC. True = parried.</summary>
    public virtual bool ShotHit(PlayerController player, Vector3 direction) => false;

    /// <summary>A parried shot flew back and hit it.</summary>
    public virtual void ShotCameBack() { }
}
