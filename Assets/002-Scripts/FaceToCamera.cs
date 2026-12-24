using System.Collections.Generic;
using UnityEngine;

public class FaceToCamera : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprRndr;
    [SerializeField] private GameObject obj_RotateObject;
    [SerializeField] private Animator anim;
    [SerializeField] private bool isFaceToPlayer = true;

    public bool isFaceYAxis = false;

    [Header("Sprites")]
    [SerializeField] private Sprite spr_Front;
    [SerializeField] private Sprite spr_FrontSide;
    [SerializeField] private Sprite spr_Side;
    [SerializeField] private Sprite spr_BackSide;
    [SerializeField] private Sprite spr_Back;

    [Header("AnimationController")]
    public RuntimeAnimatorController animController_Front;
    public RuntimeAnimatorController animController_FrontSide;
    public RuntimeAnimatorController animController_Side;
    public RuntimeAnimatorController animController_BackSide;
    public RuntimeAnimatorController animController_Back;

    private Camera mainCamera;
    private float angle;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void LateUpdate()
    {
        if(isFaceToPlayer)
            UpdateCameraDirection();

        if (anim != null)
        {
            UpdateAnimation();
        }
        else
        {
            UpdateSingleSprite();
        }

        if (isFaceToPlayer) { ShowSide(); }
    }

    // ---------- eight sides: the animator plays the front, here it is swapped for the same frame seen from the camera's side ----------

    private const float SideMargin = 6f; // degrees past the border before the picture changes, so it does not flicker there

    private class Layer { public SpriteRenderer renderer; public Sprite front, shown, turned; } // his body, or the blood drawn over it

    private Layer[] layers;
    private int side; // in steps of 45 degrees, -3 to 4; positive: he looks to the right on the screen
    private bool mirrored, shownSide;

    /// <summary>The move he plays is the mirror image of how it was drawn (the Megaphone's hit has one drawing for both sides).</summary>
    public bool Mirrored
    {
        set
        {
            mirrored = value;
            if (!shownSide && sprRndr != null) { sprRndr.flipX = value; }
        }
    }

    public bool IsMirrored => mirrored;

    private void ShowSide()
    {
        if (mainCamera == null || obj_RotateObject == null) { return; }
        layers ??= obj_RotateObject.GetComponentInChildren<Animator>(true) == null ? System.Array.Empty<Layer>() // a torch: it has its own pictures above
            : System.Array.ConvertAll(obj_RotateObject.GetComponentsInChildren<SpriteRenderer>(true), r => new Layer { renderer = r });
        if (layers.Length == 0) { return; }

        Transform body = obj_RotateObject.transform.parent != null ? obj_RotateObject.transform.parent : transform; // the picture itself always looks at the camera
        Vector3 toCamera = mainCamera.transform.position - body.position, forward = body.forward;
        toCamera.y = forward.y = 0f;
        if (toCamera.sqrMagnitude > 0.01f && forward.sqrMagnitude > 0.0001f)
        {
            float turned = Vector3.SignedAngle(forward, toCamera, Vector3.up);
            if (Mathf.Abs(Mathf.DeltaAngle(side * 45f, turned)) > 22.5f + SideMargin)
            {
                side = Mathf.RoundToInt(turned / 45f);
                if (side == -4) { side = 4; }
            }
        }

        int view = mirrored && side != 4 ? -side : side;
        foreach (Layer layer in layers)
        {
            SpriteRenderer r = layer.renderer;
            if (r == null) { continue; }
            if (r.sprite != layer.shown) { layer.front = r.sprite; } // the animator went on to another frame
            EnemySideSprites sides = EnemySideSprites.For(layer.front, out bool loading);
            if (sides == null)
            {
                if (loading && view != 0 && layer.turned != null) { r.sprite = layer.turned; } // another level of blood: hold the last picture for that moment
                else if (shownSide) { r.flipX = mirrored; }
                layer.shown = r.sprite;
                continue;
            }

            Sprite turned = view == 0 ? null : sides.Find(layer.front, Mathf.Abs(view) - 1);
            layer.turned = turned;
            layer.shown = turned != null ? turned : layer.front;
            r.sprite = layer.shown;
            r.flipX = (turned != null && view > 0 && view < 4) != mirrored; // the camera sees the back of the sprite, so unflipped is mirrored
            shownSide = true;
        }
        ShowBlood(view);
    }

    // ---------- blood for enemies without drawn health versions: a layer over his body that shows the same frame from the same side ----------

    private SpriteRenderer blood;
    private Layer bloodyBody;

    /// <summary>0 = clean, 1 = from 67% health down, 2 = from 34%. Only seen on enemies that have blood layers in Resources/EnemySides.</summary>
    public int BloodLevel { get; set; }

    private void ShowBlood(int view)
    {
        if (BloodLevel == 0 && blood == null) { return; }
        bloodyBody ??= System.Array.Find(layers, l => l.renderer == sprRndr);
        if (bloodyBody == null || sprRndr == null) { return; }

        Sprite spots = null;
        for (int level = BloodLevel; level > 0 && spots == null; level--) // while the second one loads, the first one stays
        {
            EnemySideSprites look = EnemySideSprites.For(bloodyBody.front, out _, EnemySideSprites.Blood(level));
            if (look != null) { spots = look.Find(bloodyBody.front, bloodyBody.turned != null ? Mathf.Abs(view) : 0); }
        }
        if (blood == null)
        {
            if (spots == null) { return; }
            blood = new GameObject("Blood").AddComponent<SpriteRenderer>();
            blood.gameObject.layer = sprRndr.gameObject.layer;
            blood.transform.SetParent(sprRndr.transform, false);
            blood.transform.localPosition = new Vector3(0f, 0f, 0.005f); // a hair closer to the camera, like the Archer's
            blood.shadowCastingMode = sprRndr.shadowCastingMode;
            blood.receiveShadows = sprRndr.receiveShadows;
            blood.sortingLayerID = sprRndr.sortingLayerID;
            blood.sortingOrder = sprRndr.sortingOrder;
            KeepOnTop(blood, 1);
        }
        blood.enabled = spots != null && sprRndr.enabled;
        if (!blood.enabled) { return; }
        blood.sprite = spots;
        blood.flipX = sprRndr.flipX;
        blood.color = sprRndr.color;
        blood.sharedMaterial = sprRndr.sharedMaterial;
    }

    /// <summary>For a picture that lies on his body. Unity sorts sprites by the middle of their picture, and blood has another middle than he has,
    /// so from some sides it would be drawn behind him. In a group it stays on top of him, and only of him.</summary>
    public static void KeepOnTop(SpriteRenderer layer, int order)
    {
        GameObject body = layer.transform.parent.gameObject;
        if (!body.TryGetComponent(out UnityEngine.Rendering.SortingGroup group))
        {
            group = body.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerID = layer.sortingLayerID;
            group.sortingOrder = layer.sortingOrder;
        }
        layer.sortingOrder += order; // only counts within the group
    }

    private void UpdateCameraDirection()
    {
        if (mainCamera == null || obj_RotateObject == null) return;

        Vector3 targetDir = mainCamera.transform.position - obj_RotateObject.transform.position;

        if (!isFaceYAxis)
            targetDir.y = 0;

        if (targetDir != Vector3.zero)
        {
            obj_RotateObject.transform.rotation = Quaternion.LookRotation(targetDir, Vector3.up);
        }

        Vector3 dirToCamera = mainCamera.transform.position - transform.position;

        if(!isFaceYAxis)
            dirToCamera.y = 0;

        Vector3 baseForward = transform.forward;

        if (!isFaceYAxis)
            baseForward.y = 0;

        angle = Vector3.SignedAngle(baseForward, dirToCamera, Vector3.up);
    }

    private void UpdateSingleSprite()
    {
        if (angle > -22.5f && angle <= 22.5f)
        {
            // Front
            if (spr_Front == null) { return; }
            sprRndr.sprite = spr_Front;
            sprRndr.flipX = false;
        }
        else if (angle > 22.5f && angle <= 67.5f)
        {
            // Front-Right
            if (spr_FrontSide == null) { return; }
            sprRndr.sprite = spr_FrontSide;
            sprRndr.flipX = true;
        }
        else if (angle > 67.5f && angle <= 112.5f)
        {
            // Right Side
            if (spr_Side == null) { return; }
            sprRndr.sprite = spr_Side;
            sprRndr.flipX = true;
        }
        else if (angle > 112.5f && angle <= 157.5f)
        {
            // Back-Right
            if (spr_BackSide == null) { return; }
            sprRndr.sprite = spr_BackSide;
            sprRndr.flipX = true;
        }
        else if (angle > 157.5f || angle <= -157.5f)
        {
            // Back
            if (spr_Back == null) { return; }
            sprRndr.sprite = spr_Back;
            sprRndr.flipX = false;
        }
        else if (angle > -157.5f && angle <= -112.5f)
        {
            // Back-Left
            if (spr_BackSide == null) { return; }
            sprRndr.sprite = spr_BackSide;
            sprRndr.flipX = false;
        }
        else if (angle > -112.5f && angle <= -67.5f)
        {
            // Left Side
            if (spr_Side == null) { return; }
            sprRndr.sprite = spr_Side;
            sprRndr.flipX = false;
        }
        else // angle > -67.5f && angle <= -22.5f
        {
            // Front-Left
            if (spr_FrontSide == null) { return; }
            sprRndr.sprite = spr_FrontSide;
            sprRndr.flipX = false;
        }
    }

    private void UpdateAnimation()
    {
        if (angle > -22.5f && angle <= 22.5f)
        {
            // Front
            if (animController_Front == null) { return; }
            anim.runtimeAnimatorController = animController_Front;
            sprRndr.flipX = false;
        }
        else if (angle > 22.5f && angle <= 67.5f)
        {
            // Front-Right
            if (animController_FrontSide == null) { return; }
            anim.runtimeAnimatorController = animController_FrontSide;
            sprRndr.flipX = true;
        }
        else if (angle > 67.5f && angle <= 112.5f)
        {
            // Right Side
            if (animController_Side == null) { return; }
            anim.runtimeAnimatorController = animController_Side;
            sprRndr.flipX = true;
        }
        else if (angle > 112.5f && angle <= 157.5f)
        {
            // Back-Right
            if (animController_BackSide == null) { return; }
            anim.runtimeAnimatorController = animController_BackSide;
            sprRndr.flipX = true;
        }
        else if (angle > 157.5f || angle <= -157.5f)
        {
            // Back
            if (animController_Back == null) { return; }
            anim.runtimeAnimatorController = animController_Back;
            sprRndr.flipX = false;
        }
        else if (angle > -157.5f && angle <= -112.5f)
        {
            // Back-Left
            if (animController_BackSide == null) { return; }
            anim.runtimeAnimatorController = animController_BackSide;
            sprRndr.flipX = false;
        }
        else if (angle > -112.5f && angle <= -67.5f)
        {
            // Left Side
            if (animController_Side == null) { return; }
            anim.runtimeAnimatorController = animController_Side;
            sprRndr.flipX = false;
        }
        else // angle > -67.5f && angle <= -22.5f
        {
            // Front-Left
            if (animController_FrontSide == null) { return; }
            anim.runtimeAnimatorController = animController_FrontSide;
            sprRndr.flipX = false;
        }
    }
}