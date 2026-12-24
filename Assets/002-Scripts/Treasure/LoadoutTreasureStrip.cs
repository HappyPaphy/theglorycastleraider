using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The treasure the player carries, shown in the top-right corner of the loadout screen (across from the
/// "EQUIPMENT" title): an icon and count for every tier, and what the lot sells for at a shop.
/// Added in code by LoadoutScreenUI when the screen is first opened (nothing is saved into the prefab).
/// Uses the UI Skin fonts and colours through MetaUI.
/// </summary>
public class LoadoutTreasureStrip : MonoBehaviour
{
    private const float Height = 56f;
    private const float IconSize = 44f;

    private readonly Image[] icons = new Image[3];
    private readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[3];
    private TextMeshProUGUI worth;

    /// <summary>Adds the strip to the loadout screen's panel (top-right) and returns it.</summary>
    public static LoadoutTreasureStrip Create(RectTransform panel, Vector2 offset, string title)
    {
        RectTransform rt = MetaUI.Box("Treasure Strip", panel, new Vector2(1f, 1f), offset, new Vector2(900f, Height));
        LoadoutTreasureStrip strip = rt.gameObject.AddComponent<LoadoutTreasureStrip>();
        strip.Build(rt, title);
        return strip;
    }

    private void Build(RectTransform rt, string title)
    {
        HorizontalLayoutGroup layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleRight;
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        TextWithWidth(rt, "Title", title, 34f, MetaUI.Gold);

        TreasureSettings s = TreasureSettings.Load();
        foreach (TreasureTier tier in TreasureSettings.AllTiers)
        {
            int i = (int)tier;
            TreasureSettings.Tier info = s != null ? s.Get(tier) : null;

            RectTransform iconRt = MetaUI.Rect(tier + " Icon", rt);
            LayoutElement le = iconRt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = IconSize;
            le.preferredHeight = le.minHeight = IconSize;
            Image icon = MetaUI.Image(iconRt, Color.white);
            icon.sprite = info != null ? info.icon : null;
            icon.preserveAspect = true;
            icons[i] = icon;

            counts[i] = TextWithWidth(rt, tier + " Count", "x0", 30f, info != null ? info.color : MetaUI.Text);
        }

        worth = TextWithWidth(rt, "Worth", "", 26f, MetaUI.Dim);
    }

    private static TextMeshProUGUI TextWithWidth(RectTransform parent, string name, string text, float size, Color color)
    {
        RectTransform rt = MetaUI.Rect(name, parent);
        TextMeshProUGUI t = MetaUI.Label(rt, text, size, color, TextAlignmentOptions.MidlineLeft);
        t.textWrappingMode = TextWrappingModes.NoWrap; // width comes from the text (layout group)
        return t;
    }

    /// <summary>Show the current counts (called whenever the loadout screen refreshes).</summary>
    public void Redraw()
    {
        TreasureSettings s = TreasureSettings.Load();
        foreach (TreasureTier tier in TreasureSettings.AllTiers)
        {
            int i = (int)tier;
            int n = TreasureBag.Count(tier);
            counts[i].text = "x" + n;
            Color c = s != null ? s.Get(tier).color : MetaUI.Text;
            counts[i].color = n > 0 ? c : new Color(c.r, c.g, c.b, 0.4f);
            icons[i].color = n > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            icons[i].enabled = icons[i].sprite != null;
        }

        int value = TreasureBag.TotalValue;
        worth.text = value > 0 ? $"(sells for {value} coins)" : "(sell it at a shop)";
    }
}
