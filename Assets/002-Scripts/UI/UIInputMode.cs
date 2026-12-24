/// <summary>
/// Which way the player is driving the UI right now, so screens handle each one separately:
///  Pointer = mouse: hover highlights / selects, click (or hold) acts on what's under the mouse.
///  Navigation = keyboard / gamepad: the selection moves with arrows / stick, Submit (or holding it) acts.
/// Follows GameManager.navigationMode (any mouse input switches to Pointer, keys / gamepad to Navigation).
/// </summary>
public static class UIInputMode
{
    /// <summary>True while the mouse drives the UI.</summary>
    public static bool IsPointer => GameManager.instance != null && GameManager.instance.navigationMode == UINavigtionMode.Pointer;

    /// <summary>True while the keyboard / gamepad drives the UI (the default when there's no GameManager).</summary>
    public static bool IsNavigation => !IsPointer;
}
