using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponSway : MonoBehaviour
{
    [SerializeField] private PlayerController playerController;

    [Header("Look Sway Settings")]
    [SerializeField] private float swayMultiplier = 40f; // How much the weapon moves
    [SerializeField] private float maxSway = 200f;      // The absolute limit it can move
    [SerializeField] private float smoothTime = 0.15f; // How fast it catches back up to center

    [Header("Movement Bob Settings")]
    [SerializeField] private float bobFrequency = 12f;  // How fast the hand bobs
    [SerializeField] private float bobAmplitudeX = 15f; // Side-to-side sway distance
    [SerializeField] private float bobAmplitudeY = 10f; // Up-and-down sway distance
    [SerializeField] private float sprintMultiplier = 1.5f; // Speeds up the bob when sprinting

    [Header("Wall Run")]
    [Tooltip("Hand bob size while wall running (x the normal bob).")]
    [SerializeField] private float wallRunBobScale = 1.6f;
    [Tooltip("Hands lean away from the wall by this much (UI units) and dip a little.")]
    [SerializeField] private Vector2 wallRunLean = new Vector2(160f, -70f);
    [Tooltip("Hands tilt with the camera roll (x the roll).")]
    [SerializeField] private float wallRunRollFollow = 0.8f;
    [Tooltip("Knock when landing on a wall (x = away from the wall, y = down).")]
    [SerializeField] private Vector2 wallRunHitImpulse = new Vector2(420f, -500f);
    [Tooltip("Swing when jumping off a wall (x = toward the next wall, y = down).")]
    [SerializeField] private Vector2 wallJumpImpulse = new Vector2(380f, -650f);

    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private Vector3 velocity = Vector3.zero;
    private float bobTimer = 0f;

    private Vector3 dynamicOffset = Vector3.zero;
    private float returnSpeed = 5f;
    private Vector3 wallLean;
    private float handRoll;

    void Start()
    {
        // Store the starting UI position
        initialPosition = transform.localPosition;
        initialRotation = transform.localRotation;
    }

    void Update()
    {
        if(playerController.CharacterHealthComponent.CurrentHP <= 0f) { return; }

        Vector2 lookDelta = InputSchemeManager.instance.playerControls.Player.Look.ReadValue<Vector2>();

        float moveX = Mathf.Clamp(-lookDelta.x * swayMultiplier, -maxSway, maxSway);
        float moveY = Mathf.Clamp(-lookDelta.y * swayMultiplier, -maxSway, maxSway);

        Vector3 lookSwayPosition = new Vector3(moveX, moveY, 0);

        // 2. Calculate Movement Bob (Figure-8 pattern)
        Vector3 movementBobPosition = Vector3.zero;

        Vector2 moveValue = InputSchemeManager.instance.playerControls.Player.Move.ReadValue<Vector2>();
        bool isMoving = moveValue.sqrMagnitude > 0.01f;

        // Read the sprint bool directly from the controller
        bool isSprinting = InputSchemeManager.instance.isSprintHeld;
        bool wallRunning = playerController.IsWallRunning;

        if (wallRunning)
        {
            // Wall run: bob in step with the feet on the wall, bigger than walking
            float phase = playerController.WallRunStepPhase * Mathf.PI;
            float bobX = Mathf.Cos(phase * 0.5f) * bobAmplitudeX * wallRunBobScale;
            float bobY = Mathf.Sin(phase) * bobAmplitudeY * wallRunBobScale;
            movementBobPosition = new Vector3(bobX, Mathf.Abs(bobY) * -1f, 0);
        }
        else if (isMoving && !playerController.isAttacking && playerController.isGrounded && !playerController.isSliding)
        {
            float currentFrequency = isSprinting ? bobFrequency * sprintMultiplier : bobFrequency;
            bobTimer += Time.deltaTime * currentFrequency;

            float bobX = Mathf.Cos(bobTimer / 2) * bobAmplitudeX;
            float bobY = Mathf.Sin(bobTimer) * bobAmplitudeY;

            movementBobPosition = new Vector3(bobX, Mathf.Abs(bobY) * -1f, 0);
        }
        else
        {
            bobTimer = 0f;
        }

        // Wall run: hands lean away from the wall and tilt with the camera roll
        Vector3 targetLean = wallRunning ? new Vector3(-playerController.WallRunSide * wallRunLean.x, wallRunLean.y, 0f) : Vector3.zero;
        wallLean = Vector3.Lerp(wallLean, targetLean, Time.deltaTime * 8f);
        handRoll = Mathf.Lerp(handRoll, playerController.WallRunRoll * wallRunRollFollow, Time.deltaTime * 10f);
        transform.localRotation = initialRotation * Quaternion.Euler(0f, 0f, handRoll);

        // 3. Recover dynamic impulses back to zero over time
        dynamicOffset = Vector3.Lerp(dynamicOffset, Vector3.zero, Time.deltaTime * returnSpeed);

        // 4. Combine all offsets with the original position
        Vector3 targetPosition = initialPosition + lookSwayPosition + movementBobPosition + dynamicOffset + wallLean;

        // 5. Smoothly glide the UI to the final combined target
        transform.localPosition = Vector3.SmoothDamp(transform.localPosition, targetPosition, ref velocity, smoothTime);
    }

    // --- PUBLIC TRIGGERS FOR PLAYER MOVEMENT ---

    public void TriggerJumpImpulse()
    {
        // Push the weapon down sharply when jumping, then let it bounce back
        dynamicOffset += new Vector3(0f, -800f, 0f);
    }

    public void TriggerSlideImpulse()
    {
        // Slam the weapon down and slightly to the side when initiating a slide
        dynamicOffset += new Vector3(0f, 800f, 0f);
    }

    /// <summary>Landing on a wall: hands knocked away from it. side = +1 wall on the right, -1 left.</summary>
    public void TriggerWallRunImpulse(float side)
    {
        dynamicOffset += new Vector3(-side * wallRunHitImpulse.x, wallRunHitImpulse.y, 0f);
    }

    /// <summary>Jumping off a wall: hands swing toward the next wall. side = the wall you leave.</summary>
    public void TriggerWallJumpImpulse(float side)
    {
        dynamicOffset += new Vector3(-side * wallJumpImpulse.x, wallJumpImpulse.y, 0f);
    }
}
