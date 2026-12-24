using UnityEngine;

/// <summary>
/// Marks a wall the player can wall-run on (once Wall Run is bought at the Camp). Put it on the wall's
/// GameObject (or a parent of its collider). Only walls with this component can be run on, so level design
/// decides where wall running is possible.
/// Optional hint: a renderer (e.g. a stripe along the wall) that glows when the player owns Wall Run and
/// stays dim when they don't, so locked areas still look like "come back later".
/// </summary>
public class WallRunSurface : MonoBehaviour
{
    [Tooltip("Optional stripe / marking along the wall (its material's colour and emission are driven by this).")]
    [SerializeField] private Renderer hint;
    [SerializeField] private Color unlockedColor = new Color(1f, 0.75f, 0.3f, 1f);
    [SerializeField] private Color lockedColor = new Color(0.35f, 0.3f, 0.25f, 1f);

    private MaterialPropertyBlock block;

    private void Start()
    {
        if (hint == null) { return; }
        block = new MaterialPropertyBlock();
        bool unlocked = MetaUnlocks.HasWallRun;
        Color c = unlocked ? unlockedColor : lockedColor;
        hint.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        block.SetColor("_EmissionColor", unlocked ? c * 1.5f : Color.black);
        hint.SetPropertyBlock(block);
    }
}
