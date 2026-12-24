using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sneaking: hold the Sneak key, or press Dash while standing still to switch it on and off (gamepad).
/// Slower, lower and silent; enemies see you later and less far (StealthSettings).
/// </summary>
public partial class PlayerController
{
    private bool sneaking;
    private bool sneakToggled;

    public bool IsSneaking => sneaking && !isSliding && !IsClimbing;

    private float Scale => transform.lossyScale.y; // the controller's sizes are before the player's own scale

    /// <summary>The top of the head, lower while sneaking or sliding.</summary>
    public Vector3 HeadPoint => transform.position + Vector3.up * (controller != null ? controller.height * 0.5f * Scale - 0.12f : 0.6f);

    public string SneakHint
    {
        get
        {
            InputSchemeManager input = InputSchemeManager.instance;
            bool pad = input != null && input.CurrentInputMode != InputMode.PC;
            string key = input == null ? "" : pad ? KeyName(input.input_Dash, "Gamepad") : KeyName(input.input_Sneak, "Keyboard&Mouse");
            return (pad ? $"Stand still and press {key}" : $"Hold {key}") + ", then strike from behind";
        }
    }

    private static string KeyName(InputAction action, string group) =>
        action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions, group);

    // Every frame, before the movement
    private void UpdateSneak(bool moving)
    {
        InputSchemeManager input = InputSchemeManager.instance;
        if (input.isDashPressed && !moving && isGrounded && !isSliding && !isAttacking && !isExecuting && !isHeld) { sneakToggled = !sneakToggled; }
        if (input.isJumpPressed || (input.isSprintHeld && moving) || isHeld) { sneakToggled = false; }
        if (isSliding) { sneakToggled = false; return; } // the slide has its own height

        bool wanted = (input.isSneakHeld || sneakToggled) && !isHeld;
        if (!wanted && sneaking && !HasRoomToStand()) { wanted = true; } // under a table: stay down
        sneaking = wanted;
        SetHeight(sneaking ? normalHeight * StealthSettings.Load().sneakHeight : normalHeight);
    }

    private void StopSneaking()
    {
        sneakToggled = false;
        if (!sneaking) { return; }
        sneaking = false;
        SetHeight(normalHeight);
    }

    // The feet stay where they are
    private void SetHeight(float height)
    {
        float change = height - controller.height;
        if (Mathf.Abs(change) < 0.001f) { return; }
        if (change > 0f)
        {
            controller.Move(Vector3.up * change * 0.5f * Scale);
            controller.height = height;
        }
        else
        {
            controller.height = height;
            if (isGrounded) { controller.Move(Vector3.up * change * 0.5f * Scale); }
        }
    }

    // Default, Obstacle, Destructable: what can be above your head
    private const int CeilingMask = (1 << 0) | (1 << 8) | (1 << 10);

    private bool HasRoomToStand()
    {
        float radius = controller.radius * 0.9f * Scale;
        float up = (normalHeight - controller.height * 0.5f) * Scale - radius;
        return !Physics.SphereCast(transform.position, radius, Vector3.up, out _, up, CeilingMask, QueryTriggerInteraction.Ignore);
    }
}
