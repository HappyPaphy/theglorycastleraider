using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One player in a list: in the lobby and in the corner of the screen during a run. Empty fields are skipped.</summary>
public class CoopPlayerRow : MonoBehaviour
{
    public TMP_Text playerName;
    public TMP_Text status;
    [Tooltip("Takes the player's colour.")]
    public Graphic mark;
    [Tooltip("The name is written in the player's colour too.")]
    public bool colourName = true;
    [Tooltip("Its right anchor moves with the health.")]
    public RectTransform healthFill;

    public void Show(string name, string state, Color color, float health = 1f)
    {
        if (playerName != null && playerName.text != name) { playerName.text = name; }
        if (status != null && status.text != state) { status.text = state; }
        if (mark != null) { mark.color = color; }
        if (playerName != null && colourName) { playerName.color = color; }
        if (healthFill != null) { healthFill.anchorMax = new Vector2(Mathf.Clamp01(health), healthFill.anchorMax.y); }
    }
}
