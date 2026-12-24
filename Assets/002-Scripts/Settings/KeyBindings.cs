using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's remapped keys / buttons, saved in PlayerPrefs and applied to the game's input actions
/// (InputSchemeManager.playerControls) when it starts. Changed by the Key Bindings tab of the Settings screen.
/// </summary>
public static class KeyBindings
{
    public const string PrefKey = "InputRebinds_v1";

    public static void ApplySaved(InputActionAsset asset)
    {
        if (asset == null) { return; }
        string json = PlayerPrefs.GetString(PrefKey, "");
        if (string.IsNullOrEmpty(json)) { return; }
        try { asset.LoadBindingOverridesFromJson(json); }
        catch (System.Exception e) { Debug.LogWarning("[KeyBindings] Couldn't load saved bindings: " + e.Message); }
    }

    public static void Save(InputActionAsset asset)
    {
        if (asset == null) { return; }
        PlayerPrefs.SetString(PrefKey, asset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }

    public static void ResetAll(InputActionAsset asset)
    {
        if (asset != null) { asset.RemoveAllBindingOverrides(); }
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerPrefs.Save();
    }
}
