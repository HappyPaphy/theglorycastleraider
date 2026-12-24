using UnityEngine;

/// <summary>
/// All co-op numbers and prefabs in one place: Assets/Resources/Coop/CoopSettings.
/// Nothing here matters while you play alone.
/// </summary>
[CreateAssetMenu(fileName = "CoopSettings", menuName = "Co-op/Co-op Settings")]
public class CoopSettings : ScriptableObject
{
    [Header("Connection")]
    [Tooltip("Your game's Steam App ID. 480 is Valve's public test game (\"Spacewar\"): fine for testing, not for a release.")]
    public uint steamAppId = 480;
    [Range(2, 4)] public int maxPlayers = 4;
    [Tooltip("Port for games on this PC and on the same network.")]
    public int port = 27315;

    [Header("Enemies, for every extra player")]
    [Tooltip("0.6 = 60 % more enemies for each player after the first.")]
    public float extraEnemies = 0.6f;
    [Tooltip("0.25 = 25 % more health for each player after the first.")]
    public float extraHealth = 0.25f;

    [Header("Down and revive")]
    public float reviveSeconds = 3f;
    public float reviveRange = 2.2f;
    [Range(0.05f, 1f)] public float reviveHealth = 0.3f;

    [Header("Going to the next floor")]
    [Tooltip("Everybody this close to the player at the exit counts as being there.")]
    public float exitRadius = 7f;
    [Tooltip("Seconds the others get to reach the exit before the party goes down anyway.")]
    public float exitCountdown = 20f;

    [Header("Two players on one PC")]
    [Tooltip("Off = the two windows stand side by side, on = one above the other.")]
    public bool splitTopAndBottom = false;

    [Header("How the other players look (their body is the prefab CoopAvatar in this folder)")]
    [Tooltip("Tint per player: host, second, third, fourth.")]
    public Color[] playerColors =
    {
        new Color(1f, 0.86f, 0.5f), new Color(0.55f, 0.8f, 1f), new Color(0.62f, 1f, 0.6f), new Color(1f, 0.6f, 0.85f),
    };

    [Header("Filled in by itself")]
    [Tooltip("Stands for the enemies in CoopCatalog: only games with the same ones play together.")]
    public string catalogKey = "";

    private static CoopSettings loaded;

    public static CoopSettings Load()
    {
        if (loaded == null) { loaded = Resources.Load<CoopSettings>("Coop/CoopSettings"); }
        if (loaded == null) { loaded = CreateInstance<CoopSettings>(); } // the asset is missing: the numbers above
        return loaded;
    }

    public Color ColorOf(int player) => playerColors != null && playerColors.Length > 0 ? playerColors[Mathf.Abs(player) % playerColors.Length] : Color.white;
}
