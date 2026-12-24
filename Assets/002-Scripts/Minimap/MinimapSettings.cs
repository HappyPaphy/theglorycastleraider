using UnityEngine;

/// <summary>
/// Look and behaviour of the minimap. Lives at Resources/UI/MinimapSettings (Tools > UI > Build Minimap Settings).
/// </summary>
[CreateAssetMenu(fileName = "MinimapSettings", menuName = "UI/Minimap Settings")]
public class MinimapSettings : ScriptableObject
{
    public const string ResourcePath = "UI/MinimapSettings";

    [Header("Placement (1920x1080 reference)")]
    [Tooltip("Diameter of the round minimap.")]
    public float size = 260f;
    [Tooltip("Distance from the top-right corner.")]
    public Vector2 margin = new Vector2(28f, 28f);

    [Header("Map")]
    [Tooltip("Map scale: screen pixels per metre. Higher = zoomed in.")]
    public float pixelsPerMeter = 7f;
    [Tooltip("Turn the map with the player so 'forward' is always up. Off = north is always up.")]
    public bool rotateWithPlayer = false;
    [Tooltip("Gap between rooms on the map, in metres.")]
    public float roomGap = 0.5f;
    [Tooltip("Rooms next to explored ones show faintly (fog of war). Off = only explored rooms show.")]
    public bool showNeighbourRooms = true;

    [Header("Height levels")]
    [Tooltip("Rooms above or below the player's level are drawn faded and underneath the player's level.")]
    [Range(0f, 1f)] public float otherLevelAlpha = 0.3f;
    [Tooltip("How far (metres) the player's feet may be below a room's floor and still count as being in it.")]
    public float levelTolerance = 1f;
    [Tooltip("A room's ceiling space (metres) that doesn't count as walkable when deciding the level.")]
    public float ceilingClearance = 1.8f;
    [Tooltip("Show a small up/down arrow on rooms that are above/below the player.")]
    public bool showLevelMarkers = true;
    public float levelMarkerSize = 12f;
    public Color levelMarkerColor = new Color(0.95f, 0.85f, 0.6f, 0.9f);

    [Header("Colours")]
    public Color backgroundColor = new Color(0.05f, 0.04f, 0.03f, 0.6f);
    public Color borderColor = new Color(0.85f, 0.7f, 0.4f, 1f);
    public Color exploredRoomColor = new Color(0.62f, 0.56f, 0.46f, 0.9f);
    public Color currentRoomColor = new Color(0.95f, 0.85f, 0.6f, 1f);
    public Color neighbourRoomColor = new Color(0.5f, 0.5f, 0.5f, 0.35f);
    public Color doorColor = new Color(0.85f, 0.75f, 0.55f, 1f);
    public Color playerColor = new Color(1f, 0.95f, 0.85f, 1f);

    [Header("Secret tunnels")]
    [Tooltip("Draw a secret loop tunnel while the player is inside it (it disappears again when they leave).")]
    public bool showSecretTunnels = true;
    public Color tunnelColor = new Color(0.86f, 0.55f, 0.28f, 0.95f);
    [Tooltip("The two ends of the tunnel (the cracked walls into the rooms).")]
    public Color tunnelEndColor = new Color(1f, 0.82f, 0.45f, 1f);
    [Tooltip("While in a tunnel, the room you came from keeps its 'current room' colour. Off = it shows as explored.")]
    public bool keepCurrentRoomInTunnel = false;
    [Tooltip("Seconds to fade the tunnel in and out.")]
    [Min(0f)] public float tunnelFade = 0.25f;

    [Header("Room icons")]
    public float iconSize = 22f;
    public Sprite shopIcon;
    public Sprite shrineIcon;
    public Sprite challengeIcon;
    public Sprite treasureIcon;
    public Sprite exitIcon;
    public Sprite bossIcon;

    private static MinimapSettings cached;
    public static MinimapSettings Load()
    {
        if (cached == null) { cached = Resources.Load<MinimapSettings>(ResourcePath); }
        if (cached == null) { cached = CreateInstance<MinimapSettings>(); } // defaults if the asset is missing
        return cached;
    }
}
