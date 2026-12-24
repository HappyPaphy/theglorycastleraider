using UnityEngine;

/// <summary>
/// Wall Run (Camp ability). In the air, holding forward, touching a wall marked with WallRunSurface at your
/// side starts a run along it: a small lift, weaker gravity, camera leaning toward the wall.
/// A run on one wall is SHORT (wallRunMaxTime) and level (no lift, no sinking): to keep going you jump across to the
/// opposite wall (Jump during the run = wall jump, straight across - sideways only, no height) and run on that one.
/// Gravity stays low during the short hop between the walls so you arrive at about the same height. The wall you just left can't be run on
/// again until you touch the ground, so crossing a gap means hopping wall to wall.
/// A run ends when forward is released, its time runs out, the wall ends or you land.
/// </summary>
public partial class PlayerController
{
    [Header("Wall Run (Camp ability)")]
    [Tooltip("How long one run on a single wall lasts (s). Short on purpose: jump to the opposite wall to keep going.")]
    [SerializeField] private float wallRunMaxTime = 0.5f;
    [SerializeField] private float wallRunSpeed = 7f;
    [Tooltip("Vertical speed set when a run starts. 0 = the run is level (you keep your height).")]
    [SerializeField] private float wallRunEntryLift = 0f;
    [Tooltip("Gravity multiplier while running on the wall. 0 = level run.")]
    [SerializeField] private float wallRunGravityScale = 0f;
    [Tooltip("Wall jump: multiple of the normal jump speed, upwards. 0 = straight across, no height.")]
    [SerializeField] private float wallJumpUpMultiplier = 0f;
    [Tooltip("Wall jump: push across, away from the wall (m/s) - the passage is 2.4 m wide.")]
    [SerializeField] private float wallJumpPush = 6f;
    [Tooltip("Gravity multiplier during the hop from one wall to the other.")]
    [SerializeField] private float wallHopGravityScale = 0.25f;
    [Tooltip("How long the low hop gravity lasts after a wall jump (or until the next run / landing).")]
    [SerializeField] private float wallHopTime = 0.5f;
    [Tooltip("Wall jump: forward speed kept along the wall (m/s).")]
    [SerializeField] private float wallJumpForward = 4f;
    [Tooltip("Camera roll while running (degrees). Positive = the top of the view leans toward the wall.")]
    [SerializeField] private float wallRunCameraTilt = 15f;
    [Tooltip("Seconds before you can start another run after one ends (any wall).")]
    [SerializeField] private float wallRunCooldown = 0.1f;

    [Header("Wall Run camera impact")]
    [Tooltip("Camera kick (pitch, yaw, roll degrees) when you land on the wall.")]
    [SerializeField] private Vector3 wallRunEntryJolt = new Vector3(-7f, 0f, 6f);
    [Tooltip("Steps per second of the running head-bob.")]
    [SerializeField] private float wallRunStepRate = 4f;
    [Tooltip("Head-bob up/down (degrees of pitch) per step.")]
    [SerializeField] private float wallRunBobPitch = 2.2f;
    [Tooltip("Head-bob side-to-side roll (degrees) per step.")]
    [SerializeField] private float wallRunBobRoll = 1.6f;
    [Tooltip("Controller rumble on every step (0 = off).")]
    [SerializeField] private float wallRunStepRumble = 0.35f;

    private float wallRunBobTime;
    private float wallRunPitch;     // head-bob pitch added to the camera
    private float wallRunBobWeight; // fades the bob in/out
    private float wallRunRoll;      // tilt + bob, used by the camera

    private bool isWallRunning;
    private float wallRunTimer;
    private float wallRunCooldownTimer;
    private Vector3 wallRunNormal;
    private float wallRunSide;      // +1 wall on the right, -1 on the left
    private float wallRunTilt;      // current camera roll (degrees)
    private Collider wallRunCollider;
    private float wallHopTimer;     // low gravity while hopping across to the next wall

    // The wall you last ran on: can't run on it again until you've been on the ground
    private bool hasLastRunWall;
    private Vector3 lastRunWallNormal;

    /// <summary>True while running along a wall.</summary>
    public bool IsWallRunning => isWallRunning;
    /// <summary>+1 = wall on the right, -1 = on the left (hands lean away from it).</summary>
    public float WallRunSide => wallRunSide;
    /// <summary>Current camera roll from the wall run, in degrees (hands follow it).</summary>
    public float WallRunRoll => wallRunRoll;
    /// <summary>Head-bob step phase while wall running (hands bob in step).</summary>
    public float WallRunStepPhase => wallRunBobTime * wallRunStepRate;

    private float WallRunGravityScale => isWallRunning ? wallRunGravityScale : (wallHopTimer > 0f ? wallHopGravityScale : 1f);

    /// <summary>Called from HandleMovement before the move is applied. Overrides the move while wall running.</summary>
    private void UpdateWallRun(Vector2 moveInput, ref Vector3 finalMove, ref float currentSpeed)
    {
        if (wallRunCooldownTimer > 0f) { wallRunCooldownTimer -= Time.deltaTime; }
        if (wallHopTimer > 0f) { wallHopTimer -= Time.deltaTime; }
        if (isGrounded) { hasLastRunWall = false; wallHopTimer = 0f; } // back on the ground: every wall is fair game again

        // Camera roll leans into the wall while running, plus a running head-bob
        UpdateWallRunCamera();

        bool canRun = MetaUnlocks.HasWallRun && !isGrounded && !isSliding && !isAttacking && !isExecuting && !isHeld;

        if (!isWallRunning)
        {
            if (!canRun || wallRunCooldownTimer > 0f || moveInput.y < 0.3f) { return; }
            if (!FindRunWall(out RaycastHit hit, out float side)) { return; }
            if (hasLastRunWall && Vector3.Dot(hit.normal, lastRunWallNormal) > 0.9f) { return; } // same wall again: jump across instead

            isWallRunning = true;
            wallRunTimer = wallRunMaxTime;
            wallRunNormal = hit.normal;
            wallRunSide = side;
            wallRunCollider = hit.collider;
            velocity.y = wallRunEntryLift; // level run: stop rising / falling
            wallHopTimer = 0f;

            // Impact of landing on the wall: camera kick toward the wall, hands knocked away from it, rumble
            wallRunBobTime = 0f;
            TriggerMeleeJolt(new Vector3(wallRunEntryJolt.x, wallRunEntryJolt.y, wallRunEntryJolt.z * wallRunSide));
            if (weaponSway != null) { weaponSway.TriggerWallRunImpulse(wallRunSide); }
            if (RumbleManager.instance != null) { RumbleManager.instance.RumblePulse(0.6f, 1.2f, 0.12f); }
        }

        // --- Running ---
        wallRunTimer -= Time.deltaTime;

        // Still on the same marked wall?
        bool stillOnWall = FindRunWall(out RaycastHit wallHit, out float wallSide) && Mathf.Approximately(wallSide, wallRunSide);
        if (stillOnWall) { wallRunNormal = wallHit.normal; wallRunCollider = wallHit.collider; }

        if (!canRun || !stillOnWall || wallRunTimer <= 0f || moveInput.y < 0.1f)
        {
            StopWallRun();
            return;
        }

        // Wall jump: up and across, away from the wall, keeping some forward speed
        if (InputSchemeManager.instance.isJumpPressed)
        {
            Vector3 along = AlongWall();
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity) * wallJumpUpMultiplier; // 0 = sideways only
            pushVelocity = wallRunNormal * wallJumpPush + along * wallJumpForward;
            wallHopTimer = wallHopTime;
            if (weaponSway != null) { weaponSway.TriggerWallJumpImpulse(wallRunSide); }
            TriggerMeleeJolt(new Vector3(-8f, 0f, -5f * wallRunSide));
            if (RumbleManager.instance != null) { RumbleManager.instance.RumblePulse(0.5f, 1f, 0.1f); }
            StopWallRun();
            return;
        }

        // Run along the wall, pressed lightly into it so it doesn't drift off
        finalMove = AlongWall() - wallRunNormal * 0.2f;
        currentSpeed = Mathf.Max(currentSpeed, wallRunSpeed);
        if (wallRunGravityScale <= 0f) { velocity.y = 0f; }       // level run
        else if (velocity.y < -1f) { velocity.y = -1f; }         // slide down slowly at worst
    }

    // Roll toward the wall and a footstep bob: pitch dips on each step, roll sways, each step gives a small rumble.
    private void UpdateWallRunCamera()
    {
        float targetTilt = isWallRunning ? wallRunSide * wallRunCameraTilt : 0f;
        wallRunBobWeight = Mathf.MoveTowards(wallRunBobWeight, isWallRunning ? 1f : 0f, Time.deltaTime * 6f);

        float bobRoll = 0f;
        wallRunPitch = 0f;
        if (wallRunBobWeight > 0f)
        {
            float before = wallRunBobTime * wallRunStepRate;
            if (isWallRunning) { wallRunBobTime += Time.deltaTime; }
            float phase = wallRunBobTime * wallRunStepRate; // one unit = one step
            wallRunPitch = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * wallRunBobPitch * wallRunBobWeight;
            bobRoll = Mathf.Sin(phase * Mathf.PI) * wallRunBobRoll * wallRunBobWeight;

            if (isWallRunning && wallRunStepRumble > 0f && Mathf.FloorToInt(phase) != Mathf.FloorToInt(before) && RumbleManager.instance != null)
            {
                RumbleManager.instance.RumblePulse(wallRunStepRumble, wallRunStepRumble * 2f, 0.06f);
            }
        }

        wallRunTilt = Mathf.Lerp(wallRunTilt, targetTilt, Time.deltaTime * 10f);
        wallRunRoll = wallRunTilt + bobRoll;
    }

    private void StopWallRun()
    {
        if (!isWallRunning) { return; }
        isWallRunning = false;
        wallRunCollider = null;
        wallRunCooldownTimer = wallRunCooldown;
        hasLastRunWall = true;               // this wall is used up until you land
        lastRunWallNormal = wallRunNormal;
    }

    // Direction along the wall, the way the player is facing
    private Vector3 AlongWall()
    {
        Vector3 along = Vector3.Cross(wallRunNormal, Vector3.up).normalized;
        if (Vector3.Dot(along, transform.forward) < 0f) { along = -along; }
        return along;
    }

    // A marked, upright wall right next to the player on the left or right
    private bool FindRunWall(out RaycastHit hit, out float side)
    {
        Vector3 origin = transform.position + Vector3.up * (controller != null ? controller.height * 0.5f : 0.9f);
        float reach = (controller != null ? controller.radius : 0.5f) + 0.45f;

        foreach (float s in new[] { 1f, -1f })
        {
            if (Physics.Raycast(origin, transform.right * s, out hit, reach, ~0, QueryTriggerInteraction.Ignore) &&
                Mathf.Abs(hit.normal.y) < 0.3f &&
                hit.collider.GetComponentInParent<WallRunSurface>() != null)
            {
                // Running along it, not straight into it
                if (Mathf.Abs(Vector3.Dot(transform.forward, hit.normal)) < 0.8f)
                {
                    side = s;
                    return true;
                }
            }
        }
        hit = default;
        side = 0f;
        return false;
    }
}
