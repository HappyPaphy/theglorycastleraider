using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the gems set in a treasure over its UI icon: each gem's own icon, small, at that treasure's socket
/// positions (TreasureItem.sockets). No extra art needed. Added as a child of the icon at runtime
/// ("Set Gems"), so prefabs are left alone; call <see cref="Apply"/> with no gems to hide it again.
/// </summary>
public static class TreasureIconOverlay
{
    private const string ContainerName = "Set Gems";

    /// <summary>Shows <paramref name="gems"/> in <paramref name="item"/>'s sockets over <paramref name="icon"/> (none = hidden).</summary>
    public static void Apply(Image icon, TreasureItem item, IReadOnlyList<TreasureItem> gems)
    {
        if (icon == null) { return; }
        Transform existing = icon.transform.Find(ContainerName);
        bool show = item != null && gems != null && gems.Count > 0 && item.SocketCount > 0 && icon.enabled && icon.sprite != null;
        if (!show)
        {
            if (existing != null) { existing.gameObject.SetActive(false); }
            return;
        }

        // A square-ish box matching where the (aspect-kept) icon sprite is actually drawn
        RectTransform box;
        if (existing != null) { box = (RectTransform)existing; }
        else
        {
            box = new GameObject(ContainerName, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(icon.transform, false);
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;
            box.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }
        box.gameObject.SetActive(true);
        Rect r = icon.sprite.rect;
        box.GetComponent<AspectRatioFitter>().aspectRatio = r.height > 0f ? r.width / r.height : 1f;

        TreasureSettings s = TreasureSettings.Load();
        float size = s != null ? s.setGemIconSize : 0.28f;
        int shown = Mathf.Min(gems.Count, item.sockets.Count);

        for (int i = 0; i < Mathf.Max(shown, box.childCount); i++)
        {
            Image g;
            if (i < box.childCount) { g = box.GetChild(i).GetComponent<Image>(); }
            else
            {
                RectTransform rt = new GameObject("Gem " + i, typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(box, false);
                g = rt.gameObject.AddComponent<Image>();
                g.raycastTarget = false;
                g.preserveAspect = true;
            }

            bool on = i < shown && gems[i] != null && gems[i].icon != null;
            g.gameObject.SetActive(on);
            if (!on) { continue; }

            g.sprite = gems[i].icon;
            g.color = icon.color;
            Vector2 spot = item.sockets[i];
            RectTransform grt = g.rectTransform;
            grt.anchorMin = spot - Vector2.one * (size * 0.5f);
            grt.anchorMax = spot + Vector2.one * (size * 0.5f);
            grt.offsetMin = grt.offsetMax = Vector2.zero;
        }
    }
}
