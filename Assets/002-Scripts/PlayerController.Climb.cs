using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ladders and ledges (marked with Ladder / Ledge components).
///  Grab: face it, move toward it and press Jump (ledges also mid-jump).
///  Ladder: forward / back = up / down (stop anywhere), Jump = hop off backwards, top = climb over onto its Top Exit,
///          down onto the ground = let go.
///  Ledge:  hang still, left / right = shuffle along, Jump + forward = climb up, back = drop.
/// While climbing: no gravity, no kicks / attacks, free look; the weapon hands hide and the Climb Hands animator
/// plays the climb animations (state names below - draw the sprites into those clips).
/// </summary>
public partial class PlayerController
{
    private enum ClimbState { None, Ladder, Ledge, Mantle }

    // Animator state names in the Climb Hands controller
    public const string AnimClimbNone = "None";
    public const string AnimLadderIdle = "Ladder Idle";
    public const string AnimLadderUp = "Ladder Up";
    public const string AnimLadderDown = "Ladder Down";
    public const string AnimLadderClimbOff = "Ladder Climb Off";
    public const string AnimLedgeGrab = "Ledge Grab";
    public const string AnimLedgeHang = "Ledge Hang";
    public const string AnimLedgeShimmyLeft = "Ledge Shimmy Left";
    public const string AnimLedgeShimmyRight = "Ledge Shimmy Right";
    public const string AnimLedgeClimbUp = "Ledge Climb Up";

    [Header("Climbing (ladders / ledges)")]
    [SerializeField] private float ladderClimbSpeed = 2.5f;
    [Tooltip("Jumping off a ladder: push away from it and up (m/s).")]
    [SerializeField] private float ladderJumpOffPush = 4f;
    [SerializeField] private float ladderJumpOffUp = 3f;
    [Tooltip("Shuffle speed along a ledge (m/s).")]
    [SerializeField] private float ledgeShimmySpeed = 1.4f;
    [Tooltip("How far below the edge the player's feet hang (metres). Eyes end up just under the edge.")]
    [SerializeField] private float ledgeHangDepth = 1.7f;
    [Tooltip("Distance kept between the player's centre and the wall while hanging.")]
    [SerializeField] private float ledgeStandOff = 0.45f;
    [Tooltip("Seconds to climb off the top of a ladder (the Ladder Climb Off clip is sped up / slowed to fit).")]
    [SerializeField] private float ladderClimbOffTime = 0.3f;
    [Tooltip("Seconds to climb up onto a ledge (the Ledge Climb Up clip is sped up / slowed to fit).")]
    [SerializeField] private float ledgeClimbUpTime = 0.7f;
    [Tooltip("How directly the player must face a ledge to grab it (1 = straight at it, 0 = up to 90 degrees off).")]
    [SerializeField, Range(0f, 1f)] private float ledgeGrabFacing = 0.2f;
    [Tooltip("Seconds to settle onto a ledge after grabbing it.")]
    [SerializeField] private float ledgeGrabTime = 0.15f;

    [Header("Climbing animation (Climb Hands)")]
    [SerializeField] private Animator climbHandsAnimator;
    [SerializeField] private Image climbHandsImage;

    [Header("Ledge hands (slide sideways with the player, height fixed on the edge)")]
    [Tooltip("Arms reaching up (PixelArt_Hand_LedgeClimb). While hanging / climbing up a ledge it is drawn in the world " +
             "in front of the player, facing the wall: it slides left / right with the player but its height stays on the " +
             "edge (no bobbing, doesn't rise when climbing up), and turning the camera doesn't turn it. " +
             "Empty = the Climb Hands image's sprite.")]
    [SerializeField] private Sprite ledgeHandsSprite;
    [Tooltip("Height of the whole picture in the world (metres).")]
    [SerializeField] private float ledgeHandsHeight = 1.2f;
    [Tooltip("Longer arms: 1 = as drawn, 1.5 = sleeves half as long again. Only the arms stretch, the gloves keep their shape " +
             "(needs the sprite's top border set to the gloves: Tools > Climbing > Assign Ledge Hands Art does it).")]
    [SerializeField, Min(1f)] private float ledgeArmLength = 1.8f;
    [Tooltip("Top part of the picture that never stretches (the gloves and cuffs), as a share of its height. " +
             "Used when the sprite has no top border of its own.")]
    [SerializeField, Range(0.05f, 0.95f)] private float ledgeHandsGlovesPart = 0.42f;
    private Sprite stretchSource, stretchSprite;
    [Tooltip("On: the picture always turns to face the player's camera (it stays in its place). Off: it faces straight out from the wall.")]
    [SerializeField] private bool ledgeHandsFaceCamera = true;
    [Tooltip("Where the gloves grip, measured from the top of the picture (0 = top, 1 = bottom).")]
    [SerializeField, Range(0f, 1f)] private float ledgeHandsGripFromTop = 0.33f;
    [Tooltip("How far above the ledge edge the gloves sit (metres; negative = below the edge).")]
    [SerializeField] private float ledgeHandsAboveEdge = 0.04f;
    [Tooltip("How far in front of the player the hands are (metres, toward the wall).")]
    [SerializeField] private float ledgeHandsFaceDistance = 0.35f;
    [Tooltip("Sideways offset (metres, + = player's right while facing the wall).")]
    [SerializeField] private float ledgeHandsSideOffset = 0f;
    private SpriteRenderer ledgeHands;

    private ClimbState climbState;
    private Ladder currentLadder;
    private Ledge currentLedge;
    private Vector3 ledgeEdgePoint;
    private float ledgeGrabTimer;
    private string climbAnim = AnimClimbNone;

    // Mantle (climbing up onto a ledge / off the top of a ladder)
    private Vector3 mantleFrom, mantleTo;
    private float mantleTime, mantleDuration;

    /// <summary>True while on a ladder, hanging on a ledge or climbing up.</summary>
    public bool IsClimbing => climbState != ClimbState.None;

    private float FeetY => controller != null ? controller.bounds.min.y : transform.position.y;
    private float FeetOffset => transform.position.y - FeetY; // pivot height above the feet

    /// <summary>Runs before HandleMovement. Returns true while climbing (normal movement is skipped).</summary>
    private bool UpdateClimb()
    {
        if (isHeld || isExecuting || CharacterHealthComponent.CurrentHP <= 0f) { if (IsClimbing) { StopClimb(); } return false; }

        Vector2 move = InputSchemeManager.instance.input_Move.ReadValue<Vector2>();
        bool jump = InputSchemeManager.instance.isJumpPressed;

        switch (climbState)
        {
            case ClimbState.None:
                if (jump && move.y > 0.3f && !isSliding && !isAttacking && !IsWallRunning && TryGrab())
                {
                    InputSchemeManager.instance.isJumpPressed = false; // the grab used the jump
                    return true;
                }
                return false;

            case ClimbState.Ladder: UpdateLadder(move, jump); return true;
            case ClimbState.Ledge: UpdateLedge(move, jump); return true;
            case ClimbState.Mantle: UpdateMantle(); return true;
        }
        return false;
    }

    // ---------- Grab ----------

    private bool TryGrab()
    {
        Vector3 pos = transform.position;
        Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
        float feet = FeetY;

        // Ladders first (nearest one in reach that we face)
        Ladder bestLadder = null;
        float bestDist = float.MaxValue;
        foreach (Ladder l in Ladder.All)
        {
            if (l == null) { continue; }
            if (feet < l.Bottom.y - 0.4f || feet > l.Top.y - 0.6f) { continue; }
            Vector3 to = l.ClimbPoint(feet) - pos; to.y = 0f;
            float d = to.magnitude;
            if (d > l.grabDistance || Vector3.Dot(fwd, -l.Out) < 0.5f) { continue; }
            if (d < bestDist) { bestDist = d; bestLadder = l; }
        }
        if (bestLadder != null)
        {
            currentLadder = bestLadder;
            climbState = ClimbState.Ladder;
            BeginClimbCommon();
            PlayClimbAnim(AnimLadderIdle);
            return true;
        }

        // Ledges
        Ledge bestLedge = null;
        Vector3 bestEdge = Vector3.zero;
        bestDist = float.MaxValue;
        foreach (Ledge l in Ledge.All)
        {
            if (l == null) { continue; }
            Vector3 edge = l.ClosestEdgePoint(pos);
            float h = l.EdgeY - feet;
            if (h < l.minGrabHeight || h > l.maxGrabHeight) { continue; }
            Vector3 to = pos - edge; to.y = 0f;
            if (Vector3.Dot(to, l.Out) < -0.4f) { continue; }        // must be on the hanging side (or just past the edge)
            float d = to.magnitude;
            if (d > l.grabDistance || Vector3.Dot(fwd, -l.Out) < ledgeGrabFacing) { continue; }
            if (l.type == Ledge.LedgeType.AutoClimb && !RoomToStand(l.TopPoint(edge) + Vector3.up * 0.02f)) { continue; } // nowhere to climb to
            if (d < bestDist) { bestDist = d; bestLedge = l; bestEdge = edge; }
        }
        if (bestLedge != null && bestLedge.type == Ledge.LedgeType.AutoClimb)
        {
            // Can't be held: climb straight up onto the top
            currentLedge = bestLedge;
            ledgeEdgePoint = bestEdge;
            BeginClimbCommon();
            StartMantle(bestLedge.TopPoint(bestEdge) + Vector3.up * 0.02f, AnimLedgeClimbUp);
            return true;
        }
        if (bestLedge != null)
        {
            currentLedge = bestLedge;
            ledgeEdgePoint = bestEdge;
            ledgeGrabTimer = ledgeGrabTime;
            climbState = ClimbState.Ledge;
            BeginClimbCommon();
            PlayClimbAnim(AnimLedgeGrab);
            return true;
        }
        return false;
    }

    private void BeginClimbCommon()
    {
        velocity = Vector3.zero;
        pushVelocity = Vector3.zero;
        if (PlayerWeaponManager.instance != null) { PlayerWeaponManager.instance.SetHandsHidden(true); }
        if (weaponSway != null) { weaponSway.TriggerJumpImpulse(); }
    }

    // ---------- Ladder ----------

    private void UpdateLadder(Vector2 move, bool jump)
    {
        Ladder l = currentLadder;
        if (l == null) { StopClimb(); return; }

        if (jump)
        {
            // Hop off backwards
            StopClimb();
            pushVelocity = l.Out * ladderJumpOffPush;
            velocity.y = ladderJumpOffUp;
            InputSchemeManager.instance.isJumpPressed = false;
            return;
        }

        float v = Mathf.Abs(move.y) > 0.15f ? move.y : 0f;
        float feet = FeetY + v * ladderClimbSpeed * Time.deltaTime;

        // Off the top: climb over onto the top exit
        if (v > 0f && feet >= l.Top.y - 0.9f && l.topExit != null)
        {
            StartMantle(l.topExit.position, AnimLadderClimbOff);
            return;
        }
        float maxFeet = l.Top.y - (l.topExit != null ? 0.9f : controller.height * 0.6f);
        feet = Mathf.Clamp(feet, l.Bottom.y, maxFeet);

        // Down onto the ground: let go
        if (v < 0f && feet <= l.Bottom.y + 0.01f)
        {
            StopClimb();
            return;
        }

        Vector3 target = l.ClimbPoint(feet) + Vector3.up * FeetOffset;
        controller.Move(target - transform.position);
        PlayClimbAnim(v > 0f ? AnimLadderUp : v < 0f ? AnimLadderDown : AnimLadderIdle); // stops (holds) when no input
    }

    // ---------- Ledge ----------

    private void UpdateLedge(Vector2 move, bool jump)
    {
        Ledge l = currentLedge;
        if (l == null) { StopClimb(); return; }

        // Climb up: Jump while pushing toward the ledge
        if (jump && move.y > 0.3f)
        {
            InputSchemeManager.instance.isJumpPressed = false;
            Vector3 top = l.TopPoint(ledgeEdgePoint) + Vector3.up * 0.02f;
            if (RoomToStand(top)) { StartMantle(top, AnimLedgeClimbUp); }
            return;
        }
        // Drop: pull back
        if (move.y < -0.5f)
        {
            StopClimb();
            return;
        }

        // Shuffle along the edge
        float s = ledgeGrabTimer <= 0f && Mathf.Abs(move.x) > 0.3f ? Mathf.Sign(move.x) : 0f;
        // "right" from the player's view while facing the wall = -Along when Out faces the player
        Vector3 viewRight = transform.right; viewRight.y = 0f;
        float alongSign = Vector3.Dot(viewRight, l.Along) >= 0f ? 1f : -1f;
        ledgeEdgePoint = l.ClosestEdgePoint(ledgeEdgePoint + l.Along * (s * alongSign * ledgeShimmySpeed * Time.deltaTime));

        Vector3 hang = ledgeEdgePoint + l.Out * ledgeStandOff;
        hang.y = l.EdgeY - ledgeHangDepth + FeetOffset;
        Vector3 delta = hang - transform.position;
        if (ledgeGrabTimer > 0f)
        {
            // Settle onto the ledge
            ledgeGrabTimer -= Time.deltaTime;
            delta *= Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.01f, ledgeGrabTimer + Time.deltaTime));
        }
        controller.Move(delta);

        if (ledgeGrabTimer > 0f) { PlayClimbAnim(AnimLedgeGrab); }
        else { PlayClimbAnim(s > 0f ? AnimLedgeShimmyRight : s < 0f ? AnimLedgeShimmyLeft : AnimLedgeHang); }
    }

    // Is there room for the player to stand at this spot (feet position)?
    private bool RoomToStand(Vector3 feet)
    {
        float r = controller.radius * 0.9f;
        Vector3 bottom = feet + Vector3.up * (r + 0.05f);
        Vector3 top = feet + Vector3.up * (controller.height - r);
        return !Physics.CheckCapsule(bottom, top, r, ~0 & ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
    }

    // ---------- Mantle (climb up / over) ----------

    private void StartMantle(Vector3 feetTarget, string anim)
    {
        climbState = ClimbState.Mantle;
        mantleFrom = transform.position;
        mantleTo = feetTarget + Vector3.up * FeetOffset;
        mantleTime = 0f;
        mantleDuration = Mathf.Max(0.05f, anim == AnimLadderClimbOff ? ladderClimbOffTime : ledgeClimbUpTime);
        PlayClimbAnim(anim);
        // Fit the drawn clip (if any) into the climb time
        float clip = ClipLength(anim);
        if (climbHandsAnimator != null) { climbHandsAnimator.speed = clip > 0.05f ? clip / mantleDuration : 1f; }
        if (controller != null) { controller.enabled = false; } // move exactly, without snagging on the edge
    }

    private void UpdateMantle()
    {
        mantleTime += Time.deltaTime;
        float t = Mathf.Clamp01(mantleTime / mantleDuration);
        // Up first (to the top height), then forward onto it
        float up = Mathf.Clamp01(t / 0.6f), fwd = Mathf.Clamp01((t - 0.45f) / 0.55f);
        Vector3 p = new Vector3(
            Mathf.Lerp(mantleFrom.x, mantleTo.x, Mathf.SmoothStep(0f, 1f, fwd)),
            Mathf.Lerp(mantleFrom.y, mantleTo.y + 0.1f, Mathf.SmoothStep(0f, 1f, up)) - (fwd > 0.95f ? 0.1f : 0f),
            Mathf.Lerp(mantleFrom.z, mantleTo.z, Mathf.SmoothStep(0f, 1f, fwd)));
        transform.position = p;

        if (t >= 1f)
        {
            transform.position = mantleTo;
            if (controller != null) { controller.enabled = true; }
            Physics.SyncTransforms();
            StopClimb();
            if (weaponSway != null) { weaponSway.TriggerJumpImpulse(); }
        }
    }

    // ---------- Shared ----------

    private void StopClimb()
    {
        if (controller != null && !controller.enabled) { controller.enabled = true; }
        climbState = ClimbState.None;
        currentLadder = null;
        currentLedge = null;
        velocity = Vector3.zero;
        PlayClimbAnim(AnimClimbNone);
        if (PlayerWeaponManager.instance != null) { PlayerWeaponManager.instance.SetHandsHidden(false); }
    }

    private void PlayClimbAnim(string state)
    {
        if (climbAnim == state) { UpdateClimbHandsVisibility(); return; }
        climbAnim = state;
        if (climbHandsAnimator != null && climbHandsAnimator.runtimeAnimatorController != null && climbHandsAnimator.isActiveAndEnabled)
        {
            climbHandsAnimator.speed = 1f; // StartMantle re-times the climb-up clips after this
            climbHandsAnimator.Play(state, 0, 0f);
        }
        UpdateClimbHandsVisibility();
    }

    // The climb hands show only while climbing and only once a sprite is drawn (an empty Image would be a white box)
    private void UpdateClimbHandsVisibility()
    {
        if (climbHandsImage == null) { return; }
        bool show = IsClimbing && climbHandsImage.sprite != null && !(OnLedge && LedgeHandsSprite != null);
        if (climbHandsImage.enabled != show) { climbHandsImage.enabled = show; }
    }

    private float ClipLength(string state)
    {
        if (climbHandsAnimator == null || climbHandsAnimator.runtimeAnimatorController == null) { return 0f; }
        foreach (AnimationClip c in climbHandsAnimator.runtimeAnimatorController.animationClips)
        {
            if (c != null && c.name == state) { return c.length; }
        }
        return 0f;
    }

    private void LateUpdate()
    {
        // The animator sets the sprite during the frame: show / hide the climb hands accordingly
        if (IsClimbing) { UpdateClimbHandsVisibility(); }
        UpdateLedgeHands();
    }

    // ---------- Ledge hands in the world ----------

    // True while the hands belong on a ledge (hanging, or climbing up from one)
    private bool OnLedge => currentLedge != null && (climbState == ClimbState.Ledge || climbState == ClimbState.Mantle);

    private Sprite LedgeHandsSprite => ledgeHandsSprite != null ? ledgeHandsSprite : (climbHandsImage != null ? climbHandsImage.sprite : null);

    private void UpdateLedgeHands()
    {
        Sprite sprite = OnLedge ? LedgeHandsSprite : null;
        if (sprite == null)
        {
            if (ledgeHands != null && ledgeHands.enabled) { ledgeHands.enabled = false; }
            return;
        }

        if (ledgeHands == null)
        {
            var go = new GameObject("Ledge Hands (world)");
            int layer = LayerMask.NameToLayer("Particle"); // drawn with the enemies / particles: no post-processing tint
            go.layer = layer >= 0 ? layer : 0;
            ledgeHands = go.AddComponent<SpriteRenderer>();
            ledgeHands.sortingOrder = 100;
            ledgeHands.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ledgeHands.receiveShadows = false;
        }
        sprite = StretchableSprite(sprite);
        if (ledgeHands.sprite != sprite) { ledgeHands.sprite = sprite; }
        ledgeHands.enabled = true;

        Ledge l = currentLedge;
        Transform h = ledgeHands.transform;

        // Upright and facing the wall: turning the camera doesn't turn it
        h.rotation = Quaternion.LookRotation(-l.Out, Vector3.up);
        Bounds b = sprite.bounds; // local, at scale 1 (as drawn)
        float scale = ledgeHandsHeight / Mathf.Max(0.001f, b.size.y);
        h.localScale = Vector3.one * scale;

        // Longer arms: 9-slice the sprite so the gloves (top border) stay as drawn and only the arms below stretch
        float topBorder = sprite.border.w / sprite.pixelsPerUnit;
        bool stretch = ledgeArmLength > 1.001f && topBorder > 0f && topBorder < b.size.y;
        float drawnH = stretch ? topBorder + (b.size.y - topBorder) * ledgeArmLength : b.size.y;
        if (stretch)
        {
            if (ledgeHands.drawMode != SpriteDrawMode.Sliced) { ledgeHands.drawMode = SpriteDrawMode.Sliced; }
            ledgeHands.size = new Vector2(b.size.x, drawnH);
            // A sliced sprite is drawn around its pivot: work out its top / centre at this size
            Vector2 piv = sprite.pivot / sprite.pixelsPerUnit;
            Vector2 pivN = new Vector2(piv.x / b.size.x, piv.y / b.size.y);
            b = new Bounds(new Vector3((0.5f - pivN.x) * b.size.x, (0.5f - pivN.y) * drawnH, 0f), new Vector3(b.size.x, drawnH, 0f));
        }
        else if (ledgeHands.drawMode != SpriteDrawMode.Simple) { ledgeHands.drawMode = SpriteDrawMode.Simple; }
        float drawnTopToGrip = ledgeHandsGripFromTop * sprite.bounds.size.y; // grip measured on the picture as drawn

        // Sideways: follows the player (body, not the bobbing camera). Height: fixed on the ledge edge.
        Vector3 viewRight = Vector3.Cross(Vector3.up, -l.Out); // the player's right while facing the wall
        Vector3 anchor = transform.position - l.Out * ledgeHandsFaceDistance + viewRight * ledgeHandsSideOffset;
        anchor.y = l.EdgeY + ledgeHandsAboveEdge;
        // Never into the wall (climbing up moves the player toward it): stop just in front of the edge
        float outOfWall = Vector3.Dot(anchor - ledgeEdgePoint, l.Out);
        if (outOfWall < 0.03f) { anchor += l.Out * (0.03f - outOfWall); }
        // Turned to face the player's camera (around the grip point, so the gloves stay on the edge)
        if (ledgeHandsFaceCamera && cameraTransform != null)
        {
            Vector3 toHands = anchor - cameraTransform.position;
            if (toHands.sqrMagnitude > 0.0001f) { h.rotation = Quaternion.LookRotation(toHands, Vector3.up); }
        }
        float gripY = b.max.y - drawnTopToGrip; // in the sprite's own units (the gloves don't stretch)
        Vector3 local = new Vector3(b.center.x, gripY, 0f) * scale;
        h.position = anchor - h.rotation * local;
    }

    // A copy of the picture with a top border over the gloves, so only the arms stretch. Made at runtime, so it
    // works whatever the sprite's import settings are (the import border is used if it has one).
    private Sprite StretchableSprite(Sprite src)
    {
        if (src == null || src.border.w > 0f || ledgeArmLength <= 1.001f) { return src; }
        if (stretchSource == src && stretchSprite != null) { return stretchSprite; }
        Rect r = src.rect;
        Vector2 pivot = new Vector2(src.pivot.x / r.width, src.pivot.y / r.height);
        Vector4 border = new Vector4(0f, 0f, 0f, Mathf.Round(r.height * ledgeHandsGlovesPart));
        stretchSprite = Sprite.Create(src.texture, r, pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        stretchSprite.name = src.name + " (stretchable)";
        stretchSource = src;
        return stretchSprite;
    }

    private void OnDestroy()
    {
        if (ledgeHands != null) { Destroy(ledgeHands.gameObject); }
    }
}
