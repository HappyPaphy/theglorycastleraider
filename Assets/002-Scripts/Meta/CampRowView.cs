using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One unlock row of the Camp prefab (the "Row Template" inside the list). The Camp copies the template once per
/// unlock and fills these in. Restyle / move the children freely; just keep these references set.
/// </summary>
public class CampRowView : MonoBehaviour
{
    [Tooltip("The unlock's picture (hidden when the unlock has no icon).")]
    public Image icon;
    public TMP_Text title;
    public TMP_Text description;
    [Tooltip("\"Lv 1 / 3\" or \"Owned\".")]
    public TMP_Text level;
    public Button buyButton;
    public TMP_Text buyLabel;
}
