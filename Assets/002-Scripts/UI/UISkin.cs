using TMPro;
using UnityEngine;

/// <summary>
/// The game's UI look for screens built in code (Camp, Settings, Game Over buttons, run results...): your panel /
/// button sprites, fonts and colours. Lives at Resources/UI/UISkin (created by Tools > UI > Build UI Skin from the
/// sprites and fonts the pause / main menus use). Change it here to restyle all of those screens; prefabs made
/// from it (Camp, Settings) take the look when they are (re)built.
/// </summary>
[CreateAssetMenu(fileName = "UISkin", menuName = "UI/UI Skin")]
public class UISkin : ScriptableObject
{
    public const string ResourcePath = "UI/UISkin";

    [Header("Panels")]
    public Sprite panelSprite;
    public Color panelColor = new Color(0.255f, 0.196f, 0.216f, 1f);
    [Tooltip("Simple = stretched like the pause menu panels; Sliced needs borders set in the Sprite Editor.")]
    public UnityEngine.UI.Image.Type panelImageType = UnityEngine.UI.Image.Type.Simple;

    [Header("Buttons")]
    public Sprite buttonSprite;
    [Tooltip("Tint when not selected (the pause menu buttons use a grey tint, white when highlighted).")]
    public Color buttonNormal = new Color(0.64f, 0.64f, 0.64f, 1f);
    public Color buttonHighlighted = Color.white;
    public Color buttonSelected = new Color(1f, 1f, 0.75f, 1f);
    public Color buttonPressed = new Color(0.5f, 0.5f, 0.5f, 1f);
    public UnityEngine.UI.Image.Type buttonImageType = UnityEngine.UI.Image.Type.Simple;

    [Header("Rows / sliders")]
    public Color rowColor = new Color(1f, 1f, 1f, 0.05f);
    public Color sliderBackColor = new Color(0f, 0f, 0f, 0.55f);
    public Color sliderFillColor = new Color(0f, 0.98f, 1f, 1f);

    [Header("Fonts")]
    [Tooltip("Big titles and headings (36 pt and up).")]
    public TMP_FontAsset titleFont;
    [Tooltip("Everything else.")]
    public TMP_FontAsset bodyFont;
    [Tooltip("Button labels (empty = body font).")]
    public TMP_FontAsset buttonFont;

    [Header("Text colours")]
    public Color titleColor = new Color(0.978f, 1f, 0f, 1f);
    public Color textColor = new Color(0.745f, 0.995f, 1f, 1f);
    public Color dimColor = new Color(0.55f, 0.75f, 0.78f, 1f);
    public Color buttonTextColor = new Color(0f, 0.98f, 1f, 1f);
    public Color goodColor = new Color(0.6f, 0.95f, 0.55f, 1f);
    public Color badColor = new Color(0.95f, 0.45f, 0.4f, 1f);

    private static UISkin cached;
    private static bool loaded;

    /// <summary>The skin in Resources (null if it doesn't exist; MetaUI then uses its plain look).</summary>
    public static UISkin Current
    {
        get
        {
            if (!loaded || cached == null) { cached = Resources.Load<UISkin>(ResourcePath); loaded = true; }
            return cached;
        }
    }
}
