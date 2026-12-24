using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The Torch Peasant: pours a line of oil between himself and the player, lights it (FireLine) and runs away.
///   - The fire always leaves a gap to walk around it, and running through costs one small hit at most.
///   - Any hit or kick before the torch touches the oil stops him, and nothing burns.
///   - He has no other attack, so running past him always works.
/// </summary>
public class EnemyTorchPeasant : EnemyWithStates
{
    [Header("Fire")]
    [SerializeField] private FireLine firePrefab;
    [Tooltip("He pours when the player is between these distances.")]
    [SerializeField] private float minPourDistance = 1.7f;
    [SerializeField] private float maxPourDistance = 5f;
    [Tooltip("How far in front of him the oil lands.")]
    [SerializeField] private float oilDistance = 1.35f;
    [Tooltip("The part of the Pour animation in which oil runs out of the jug.")]
    [SerializeField] private float pourStart = 0.2f, pourEnd = 0.7f;
    [Tooltip("The moment the torch touches the oil.")]
    [SerializeField] private float lightTime = 0.933f;
    [SerializeField] private float pourDuration = 1.5f;
    [Tooltip("Seconds between the end of one fire trick and the next.")]
    [SerializeField] private float pourCooldown = 4.5f;
    [SerializeField] private float firstPourDelay = 0.5f;

    [Header("Running away")]
    [SerializeField] private float runSpeed = 3.4f;
    [SerializeField] private float runDuration = 2.4f;

    private FireLine line;
    private bool lit;
    private float blockedTime;

    protected override void OnNoticed() => cooldown = Mathf.Max(cooldown, firstPourDelay);

    protected override bool Decide(Vector3 toPlayer, float distance, bool sees)
    {
        if (cooldown > 0f || !sees || distance < minPourDistance || distance > maxPourDistance || !Faces(toPlayer, 25f)) { return false; }
        lit = false;
        SetState(State.Pour, pourDuration);
        cooldown = pourDuration + runDuration + pourCooldown;
        SoundManager.instance.HumanSound_Attack(SoundPosition);
        return true;
    }

    protected override void UpdateAction(bool over)
    {
        if (currentState == State.Pour)
        {
            if (line == null && !lit && stateTime >= pourStart && firePrefab != null)
            {
                line = Instantiate(firePrefab, transform.position, Quaternion.identity);
                line.Place(transform.position, transform.forward, oilDistance);
                CoopEnemies.SendShot(this, CoopEnemies.Shots.FirePlace, transform.position, transform.forward, oilDistance);
            }
            if (line != null && !lit)
            {
                line.Pour(Mathf.InverseLerp(pourStart, pourEnd, stateTime));
                if (stateTime >= lightTime)
                {
                    lit = true;
                    line.Ignite(attackDamage);
                    CoopEnemies.SendShot(this, CoopEnemies.Shots.FireLight, transform.position, transform.forward, attackDamage);
                    SoundManager.instance.FireSound_Impact(line.transform.position);
                    line = null; // it burns on without him
                }
            }
            if (over) { blockedTime = 0f; SetState(State.Run, runDuration); }
            return;
        }

        // Run: away from the player, his face to the fire
        if (over || PlayerIsDead || playerTransform == null || blockedTime > 0.35f) { SetState(State.Ready); return; }
        if (IsTraversingLink) { return; }
        FacePlayer(turnSpeed);
        agent.speed = runSpeed * SpeedMultiplier;
        SafeStopAgent(false);
        SafeSetDesitinationAgent(WayOut());
        blockedTime = stateTime > 0.2f && agent.velocity.sqrMagnitude < 0.05f ? blockedTime + Time.deltaTime : 0f;
    }

    // Straight away from the player, or along the wall when that is blocked
    private Vector3 WayOut()
    {
        Vector3 from = transform.position, away = from - playerTransform.position, best = from;
        away.y = 0f;
        away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;
        float most = 0f;
        for (int i = 0; i < 5; i++)
        {
            float degrees = i == 0 ? 0f : (i % 2 == 0 ? -1f : 1f) * (i < 3 ? 45f : 85f);
            Vector3 to = from + Quaternion.Euler(0f, degrees, 0f) * away * 3.5f;
            if (NavMesh.Raycast(from, to, out NavMeshHit hit, NavMesh.AllAreas)) { to = hit.position; }
            float gain = Vector3.Distance(to, from) * (1f - i * 0.08f);
            if (gain > most) { most = gain; best = to; }
        }
        return best;
    }

    /// <summary>He was stopped before he could light it: the oil dries up.</summary>
    protected override void OnInterrupted()
    {
        if (line != null) { line.Dry(); CoopEnemies.SendShot(this, CoopEnemies.Shots.FireDry, transform.position, transform.forward); }
        line = null;
    }
}
