using UnityEngine;

/// <summary>
/// Down but not out: in a co-op run you fall over instead of dying, and a teammate can help you up.
/// </summary>
public partial class PlayerController
{
    public bool IsDown { get; private set; }

    /// <summary>Just helped up: nothing hurts for a moment.</summary>
    private bool CantBeHurt => IsDown || Time.time < safeUntil;

    /// <summary>How tall the body is right now, in metres (for the others).</summary>
    public float BodyHeight => controller != null ? controller.height * Scale : 1.8f;
    public float BodyRadius => controller != null ? controller.radius * Scale : 0.4f;

    private float safeUntil, downYaw, downPitch, downTime;
    private Transform downCamera, standingCamera;
    private bool leftHandShown, rightHandShown;

    private void GoDown()
    {
        if (IsDown) { return; }
        IsDown = true;
        downTime = 0f;
        StopAllCoroutines();
        isAttacking = isExecuting = isSliding = isKicking = false;
        if (isHeld) { EndHeld(Vector3.zero); }
        StopSneaking();
        image_Foot.enabled = false;
        footState = FootState.Idle;
        velocity = Vector3.zero;

        leftHandShown = playerWeaponManager.image_LeftHand.enabled;
        rightHandShown = playerWeaponManager.image_RightHand.enabled;
        playerWeaponManager.CoopDropEverything();
        playerWeaponManager.image_LeftHand.enabled = playerWeaponManager.image_RightHand.enabled = false;

        standingCamera = cameraFollow.cameraPos;
        downCamera = new GameObject("Down Camera").transform;
        downCamera.SetPositionAndRotation(cameraTransform.position, cameraTransform.rotation);
        downYaw = transform.eulerAngles.y;
        downPitch = -8f;
        cameraFollow.cameraPos = downCamera;
        CoopPlayers.WentDown();
    }

    /// <summary>Back on their feet with this share of the full health.</summary>
    public void GetUp(float share)
    {
        if (!IsDown) { return; }
        IsDown = false;
        CharacterHealthComponent.SetHP(Mathf.Max(1f, CharacterHealthComponent.MaxHP * share));
        CharacterStaminaComponent.SetStamina(CharacterStaminaComponent.MaxStamina);
        safeUntil = Time.time + 2f;
        cameraFollow.cameraPos = standingCamera != null ? standingCamera : cameraTransform;
        if (downCamera != null) { Destroy(downCamera.gameObject); }
        verticalRotation = 0f;
        playerWeaponManager.image_LeftHand.enabled = leftHandShown;
        playerWeaponManager.image_RightHand.enabled = rightHandShown;
        HealthEffect(true);
        InputSchemeManager input = InputSchemeManager.instance;
        if (input != null) { input.OnInputActiveChange?.Invoke(); } // the buttons work again
    }

    // Lying on the floor: only looking around
    private void UpdateDown()
    {
        downTime += Time.deltaTime;
        if (controller.enabled)
        {
            velocity.y = controller.isGrounded ? -2f : velocity.y + gravity * Time.deltaTime;
            controller.Move(velocity * Time.deltaTime);
        }
        InputSchemeManager input = InputSchemeManager.instance;
        if (input != null) { input.currentPlayerInputState = PlayerInputState.Inactive; } // no doors, items or attacks
        if (input != null && (PauseGame.instance == null || !PauseGame.instance.IsPaused))
        {
            Vector2 look = input.input_Look.ReadValue<Vector2>() * (mouseSensitivity * LookSensitivity.ForCurrentInput() * (input.CurrentInputMode == InputMode.PC ? 0.05f : 1f));
            downYaw += look.x;
            downPitch = Mathf.Clamp(downPitch - look.y, -60f, 35f);
        }
        if (downCamera == null) { return; }
        float fall = 1f - Mathf.Pow(1f - Mathf.Clamp01(downTime / 0.5f), 2f);
        Vector3 low = transform.position + Vector3.up * (0.35f - BodyHeight * 0.5f);
        downCamera.position = Vector3.Lerp(downCamera.position, low, fall);
        downCamera.rotation = Quaternion.Slerp(downCamera.rotation, Quaternion.Euler(downPitch, downYaw, 14f), Mathf.Clamp01(fall + 0.1f));
    }

    /// <summary>A new floor: next to each other instead of inside each other.</summary>
    public void MoveTo(Vector3 position)
    {
        bool on = controller.enabled;
        controller.enabled = false;
        transform.position = position;
        Physics.SyncTransforms();
        controller.enabled = on;
        velocity = Vector3.zero;
    }
}
