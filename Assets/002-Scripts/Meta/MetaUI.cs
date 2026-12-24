using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small helpers to build screens in code (1920x1080 layout). They use the game's UI Skin (Resources/UI/UISkin:
/// your panel / button sprites, fonts and colours); without a skin they fall back to plain boxes.
/// </summary>
public static class MetaUI
{
    private static UISkin S => UISkin.Current;

    public static Color Panel => S != null ? S.panelColor : new Color(0.07f, 0.055f, 0.04f, 0.94f);
    /// <summary>Title / heading colour.</summary>
    public static Color Gold => S != null ? S.titleColor : new Color(0.95f, 0.78f, 0.42f, 1f);
    public static Color Text => S != null ? S.textColor : new Color(1f, 0.95f, 0.85f, 1f);
    public static Color Dim => S != null ? S.dimColor : new Color(0.78f, 0.72f, 0.6f, 1f);
    public static Color Good => S != null ? S.goodColor : new Color(0.6f, 0.95f, 0.55f, 1f);
    public static Color Bad => S != null ? S.badColor : new Color(0.95f, 0.45f, 0.4f, 1f);
    public static Color Row => S != null ? S.rowColor : new Color(1f, 1f, 1f, 0.04f);
    public static Color SliderBack => S != null ? S.sliderBackColor : new Color(0f, 0f, 0f, 0.55f);
    public static Color SliderFill => S != null ? S.sliderFillColor : new Color(0.95f, 0.78f, 0.42f, 1f);

    /// <summary>A panel background: the skin's panel sprite (or a plain dark box).</summary>
    public static Image PanelImage(RectTransform rt, bool raycast = false)
    {
        Image img = Image(rt, Panel, raycast);
        if (S != null && S.panelSprite != null) { img.sprite = S.panelSprite; img.type = S.panelImageType; }
        return img;
    }

    public static Canvas NewCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    /// <summary>Box anchored to a point of the parent (anchor = pivot), at an offset, with a size.</summary>
    public static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static Image Image(RectTransform rt, Color color, bool raycast = false)
    {
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static TextMeshProUGUI Label(RectTransform rt, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
    {
        // A row can hold two labels (left text + right value), but an object can only have one text / image:
        // put any further label on a child that fills the row
        if (rt.GetComponent<Graphic>() != null)
        {
            var child = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(rt, false);
            child.anchorMin = Vector2.zero;
            child.anchorMax = Vector2.one;
            child.offsetMin = child.offsetMax = Vector2.zero;
            rt = child;
        }
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        // Skin fonts: the title font for big text (36 pt and up), the body font for the rest
        TMP_FontAsset font = S == null ? null : (size >= 36f && S.titleFont != null ? S.titleFont : S.bodyFont);
        if (font != null) { t.font = font; t.fontSharedMaterial = font.material; }
        else { GameFontSettings.Apply(t); }
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    /// <summary>Horizontal progress bar (0..1). Returns the fill image.</summary>
    public static Image Bar(RectTransform rt, float value, Color fill)
    {
        Image(rt, new Color(0f, 0f, 0f, 0.55f));
        RectTransform f = Rect("Fill", rt);
        f.anchorMin = Vector2.zero;
        f.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        f.offsetMin = f.offsetMax = Vector2.zero;
        return Image(f, fill);
    }

    public static Button Button(RectTransform rt, string text, float size, out TextMeshProUGUI label)
    {
        bool skinned = S != null && S.buttonSprite != null;
        Image bg = Image(rt, skinned ? Color.white : new Color(0.25f, 0.19f, 0.12f, 1f), true);
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        ColorBlock colors = b.colors;
        if (skinned)
        {
            // Like the pause menu buttons: the sprite tinted grey, full colour when highlighted / selected
            bg.sprite = S.buttonSprite;
            bg.type = S.buttonImageType;
            colors.normalColor = S.buttonNormal;
            colors.highlightedColor = S.buttonHighlighted;
            colors.selectedColor = S.buttonSelected;
            colors.pressedColor = S.buttonPressed;
            colors.colorMultiplier = 1f;
        }
        else
        {
            colors.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.highlightedColor = new Color(1.25f, 1.15f, 0.9f, 1f);
            colors.selectedColor = new Color(1.35f, 1.2f, 0.85f, 1f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.colorMultiplier = 1.4f;
        }
        b.colors = colors;

        RectTransform l = Rect("Label", rt);
        Stretch(l);
        l.offsetMin = new Vector2(8f, 4f);
        l.offsetMax = new Vector2(-8f, -4f);
        label = Label(l, text, size, S != null ? S.buttonTextColor : Text, TextAlignmentOptions.Center, FontStyles.Bold);
        if (S != null && S.buttonFont != null) { label.font = S.buttonFont; label.fontSharedMaterial = S.buttonFont.material; }
        return b;
    }
}
