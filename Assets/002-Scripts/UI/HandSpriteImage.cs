using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>
/// For the player's hands and foot. Their smooth animations (Tools/PixelArt/v2/PlayerHand) are trimmed and packed, but a UI
/// Image stretches any sprite over its whole rect. This puts a trimmed sprite back where it was in its full cell; the pivot
/// of every trimmed sprite is the centre of that cell. The original hand sprites fill their cell and are left alone.
/// </summary>
[RequireComponent(typeof(Image))]
public class HandSpriteImage : BaseMeshEffect
{
    [Tooltip("Size in pixels of one full animation cell.")]
    [SerializeField] private Vector2 cell = new Vector2(722f, 543f);

    private Image image;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount != 4) { return; }
        if (image == null) { image = GetComponent<Image>(); }
        Sprite sprite = image.overrideSprite;
        if (sprite == null) { return; }

        Vector2 size = sprite.rect.size, pivot = sprite.pivot;
        if (size.y >= cell.y && (pivot - size * 0.5f).sqrMagnitude < 0.01f) { return; } // a full, untrimmed cell

        Rect rect = image.GetPixelAdjustedRect();
        var scale = new Vector2(rect.width / cell.x, rect.height / cell.y);
        Vector2 min = rect.min + Vector2.Scale(cell * 0.5f - pivot, scale), max = min + Vector2.Scale(size, scale);
        Vector4 uv = DataUtility.GetOuterUV(sprite);
        Color32 color = image.color;

        vh.Clear();
        vh.AddVert(new Vector3(min.x, min.y), color, new Vector2(uv.x, uv.y));
        vh.AddVert(new Vector3(min.x, max.y), color, new Vector2(uv.x, uv.w));
        vh.AddVert(new Vector3(max.x, max.y), color, new Vector2(uv.z, uv.w));
        vh.AddVert(new Vector3(max.x, min.y), color, new Vector2(uv.z, uv.y));
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }
}
