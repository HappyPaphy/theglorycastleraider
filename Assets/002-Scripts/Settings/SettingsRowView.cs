using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One row of the Settings prefab (the templates inside its list). The Settings screen copies a template per
/// option and fills it in. Restyle / move the children freely; keep the references that template uses set:
///  - Slider Row: label, slider, valueText
///  - Choice Row: label, valueText, leftButton, rightButton (the row itself is selectable; Left / Right change it)
///  - Key Row: label, keyboardButton + keyboardLabel, gamepadButton + gamepadLabel
///  - Button Row: button + buttonLabel
/// </summary>
public class SettingsRowView : MonoBehaviour, IMoveHandler
{
    public TMP_Text label;

    [Header("Slider row")]
    public Slider slider;
    public TMP_Text valueText;

    [Header("Choice row")]
    [Tooltip("Selectable on the row itself (gamepad / keyboard focus). Left / Right on it change the value.")]
    public Selectable rowSelectable;
    public Button leftButton;
    public Button rightButton;

    [Header("Key row")]
    public Button keyboardButton;
    public TMP_Text keyboardLabel;
    public Button gamepadButton;
    public TMP_Text gamepadLabel;

    [Header("Button row")]
    public Button button;
    public TMP_Text buttonLabel;

    /// <summary>Choice rows: called with -1 / +1.</summary>
    [NonSerialized] public Action<int> onStep;

    public void OnMove(AxisEventData e)
    {
        if (onStep == null || rowSelectable == null || EventSystem.current == null) { return; }
        if (EventSystem.current.currentSelectedGameObject != rowSelectable.gameObject) { return; }
        if (e.moveDir == MoveDirection.Left) { onStep(-1); }
        else if (e.moveDir == MoveDirection.Right) { onStep(1); }
    }
}
