using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CameraPostProcessEffect : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Volume postProcessVolume;

    [Header("Settings")]
    [SerializeField] private Color colorVignette_Default;
    [SerializeField] private Color colorVignette_Damage;
    [SerializeField] private Color colorVignette_Heal;
    [SerializeField] private Color colorVignette_Mana;
    [SerializeField] private float vignetteIntensity = 0.75f; // Peak intensity when hit
    [SerializeField] private float defaultVignetteIntensity = 0f; // Normal baseline
    [SerializeField] private float recoverySpeed = 5f;

    [Header("Flash thickness (damage / health potion / mana potion)")]
    [Tooltip("How far the coloured border reaches into the screen at the peak of a flash (0..1, higher = thicker).")]
    [SerializeField, Range(0f, 1f)] private float flashVignetteSmoothness = 1f;
    [Tooltip("How strongly the flash colour also washes over the whole screen at its peak (0 = border only).")]
    [SerializeField, Range(0f, 1f)] private float flashScreenTint = 0.35f;

    [Header("Riposte Ready (blue border)")]
    [SerializeField] private Color colorVignette_Riposte = new Color(0.2f, 0.55f, 1f, 1f);
    [SerializeField] private float riposteVignetteIntensity = 0.55f;
    [Tooltip("Seconds the blue border stays at full strength before fading out.")]
    [SerializeField] private float riposteHoldDuration = 0.5f;

    [Header("Sword Time (parry slow-down): camera turns blue")]
    [Tooltip("Colour filter while time is slowed (white = no change).")]
    [SerializeField] private Color swordTimeColorFilter = new Color(0.35f, 0.55f, 1f, 1f);
    [Tooltip("Saturation change while slowed (-100..100).")]
    [SerializeField] private float swordTimeSaturation = -45f;
    [Tooltip("How much of the colour filter / saturation above reaches the whole screen (0 = border only, 1 = full tint). " +
             "The border always shows at full strength.")]
    [SerializeField, Range(0f, 1f)] private float swordTimeScreenTint = 0.2f;
    [Tooltip("Blue border while slowed (0 = none).")]
    [SerializeField, Range(0f, 1f)] private float swordTimeVignette = 0.5f;
    [SerializeField] private Color swordTimeVignetteColor = new Color(0.15f, 0.4f, 1f, 1f);
    [Tooltip("Seconds (real time) to blend in / out.")]
    [SerializeField] private float swordTimeFadeIn = 0.06f;
    [SerializeField] private float swordTimeFadeOut = 0.25f;

    [Header("Exhausted (low stamina): screen turns gray")]
    [Tooltip("Below this share of max stamina the screen starts to lose its colour (0.25 = 25%).")]
    [SerializeField, Range(0.01f, 1f)] private float exhaustedThreshold = 0.25f;
    [Tooltip("Saturation at 0 stamina (-100 = fully gray).")]
    [SerializeField, Range(-100f, 0f)] private float exhaustedSaturation = -90f;
    [Tooltip("Colour filter at 0 stamina (slightly darker gray; white = no change).")]
    [SerializeField] private Color exhaustedColorFilter = new Color(0.82f, 0.82f, 0.82f, 1f);
    [Tooltip("Seconds to fully gray out / to get the colour back.")]
    [SerializeField] private float exhaustedFadeIn = 0.25f;
    [SerializeField] private float exhaustedFadeOut = 0.6f;

    [Header("Low health: pulsing red border")]
    [Tooltip("Below this share of max HP the red starts (0.3 = 30%).")]
    [SerializeField, Range(0.01f, 1f)] private float lowHealthThreshold = 0.3f;
    [SerializeField] private Color lowHealthColor = new Color(0.75f, 0f, 0f, 1f);
    [Tooltip("Red border strength at 0 HP (between heartbeats).")]
    [SerializeField, Range(0f, 1f)] private float lowHealthVignette = 0.45f;
    [Tooltip("Extra border on each heartbeat.")]
    [SerializeField, Range(0f, 1f)] private float lowHealthPulse = 0.15f;
    [Tooltip("Heartbeats per second at the threshold / at almost 0 HP.")]
    [SerializeField] private float lowHealthBeatSlow = 1.1f;
    [SerializeField] private float lowHealthBeatFast = 2.2f;
    [Tooltip("How much the whole picture is tinted red at 0 HP (0 = border only).")]
    [SerializeField, Range(0f, 1f)] private float lowHealthTint = 0.25f;
    [Tooltip("Seconds for the red to fade in / out (keep it short, e.g. 0.3 - 0.6).")]
    [SerializeField] private float lowHealthFade = 0.4f;

    [Header("Low health: extra strength")]
    [Tooltip("Colour the whole picture is pushed toward (used with Low Health Tint). Deeper red = stronger.")]
    [SerializeField] private Color lowHealthTintColor = new Color(1f, 0.3f, 0.3f, 1f);
    [Tooltip("Extra red tint on each heartbeat (0..1).")]
    [SerializeField, Range(0f, 1f)] private float lowHealthBeatTint = 0.5f;
    [Tooltip("How far the red border reaches into the screen (0..1, higher = thicker).")]
    [SerializeField, Range(0.01f, 1f)] private float lowHealthSmoothness = 0.85f;
    [Tooltip("Colour drained from the picture at 0 HP (-100 = black and white; the red border stays red).")]
    [SerializeField, Range(-100f, 0f)] private float lowHealthDesaturate = -30f;
    [Tooltip("Darkening at 0 HP (exposure in stops, e.g. -0.5).")]
    [SerializeField, Range(-2f, 0f)] private float lowHealthDarken = -0.4f;
    [Tooltip("Colour fringing that throbs with each heartbeat (0 = none).")]
    [SerializeField, Range(0f, 1f)] private float lowHealthAberration = 0.6f;

    public static CameraPostProcessEffect Instance { get; private set; }

    private Vignette vignette;
    private Bloom bloom;
    private LensDistortion lensDistortion;
    private ColorAdjustments colorAdjustments;
    private float vignetteHoldTimer;

    // Original grading, restored when no effect is running
    private Color baseColorFilter = Color.white;
    private float baseSaturation;
    private float baseSmoothness = 0.2f;
    private bool baseBloomActive; // the profile's own Bloom on/off (e.g. off in the tutorial's outdoor profile)

    // Sword Time blend (0 = normal, 1 = full blue)
    private bool swordTimeOn;
    private float swordTimeBlend;

    // Exhausted blend (0 = normal, 1 = gray at 0 stamina)
    private float exhaustedBlend;

    // Low health blend (0 = healthy, 1 = almost dead) and the heartbeat phase
    private float lowHealthBlend;
    private float heartbeat;

    // Flash screen wash (1 at the peak, fades with the vignette)
    private float flashAmount;
    private Color flashColor = Color.white;
    private bool gradingDirty;

    private void Awake()
    {
        // Grab the overrides from the Volume's Profile
        if (postProcessVolume != null && postProcessVolume.profile != null)
        {
            postProcessVolume.profile.TryGet(out vignette);
            postProcessVolume.profile.TryGet(out lensDistortion);
            postProcessVolume.profile.TryGet(out bloom);
            baseBloomActive = bloom != null && bloom.active;

            // .profile is this camera's own runtime copy, so adding the override doesn't touch the asset
            if (!postProcessVolume.profile.TryGet(out colorAdjustments))
            {
                colorAdjustments = postProcessVolume.profile.Add<ColorAdjustments>(false);
            }
            baseColorFilter = colorAdjustments.colorFilter.overrideState ? colorAdjustments.colorFilter.value : Color.white;
            baseSaturation = colorAdjustments.saturation.overrideState ? colorAdjustments.saturation.value : 0f;
            if (vignette != null && vignette.smoothness.overrideState) { baseSmoothness = vignette.smoothness.value; }
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; }
        if (grayCamera != null)
        {
            Camera baseCamera = grayCamera.transform.parent != null ? grayCamera.transform.parent.GetComponent<Camera>() : null;
            UniversalAdditionalCameraData baseData = baseCamera != null ? baseCamera.GetUniversalAdditionalCameraData() : null;
            if (baseData != null && baseData.cameraStack != null) { baseData.cameraStack.Remove(grayCamera); }
            Destroy(grayCamera.gameObject);
        }
        if (grayProfile != null) { Destroy(grayProfile); }
    }

    /// <summary>Sword Time slow-down on/off: blends the camera to blue and back (in real time).</summary>
    public void SetSwordTime(bool on) => swordTimeOn = on;

    private void Update()
    {
        // Sword Time blend runs in real time (the game itself is slowed)
        float target = swordTimeOn ? 1f : 0f;
        float blendTime = Mathf.Max(0.01f, swordTimeOn ? swordTimeFadeIn : swordTimeFadeOut);
        swordTimeBlend = Mathf.MoveTowards(swordTimeBlend, target, Time.unscaledDeltaTime / blendTime);

        UpdateExhausted();
        // Settings > Bloom can only switch it off: a profile with Bloom off keeps it off
        if (bloom != null) { bloom.active = baseBloomActive && VideoSettings.Bloom; }

        // Smoothly fade the vignette intensity back to normal over time
        if (vignette != null)
        {
            if (PlayerController.instance != null && PlayerController.instance.CharacterHealthComponent.CurrentHP <= 0)
            {
                defaultVignetteIntensity = 0.8f;
            }

            // Hold the current flash (e.g. Riposte ready) before fading
            if (vignetteHoldTimer > 0f)
            {
                vignetteHoldTimer -= Time.deltaTime;
            }
            else
            {
                vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, defaultVignetteIntensity, Time.deltaTime * recoverySpeed);
            }

            // Thick border at the flash peak, back to the normal edge as it fades
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = Mathf.Lerp(baseSmoothness, flashVignetteSmoothness, Mathf.Max(flashAmount, swordTimeBlend));

            // Sword Time's blue border is drawn by the final camera (UpdateGrayCamera)

            if (vignette.intensity.value <= 0.001f)
            {
                vignette.color.value = colorVignette_Default;
            }
        }

        // The flash's whole-screen wash fades at the same pace as the border
        flashAmount = Mathf.Lerp(flashAmount, 0f, Time.deltaTime * recoverySpeed);
        if (flashAmount < 0.005f) { flashAmount = 0f; }

        ApplyGrading();

        if (lensDistortion != null && PlayerController.instance != null)
        {
            if (PlayerController.instance.CharacterHealthComponent.CurrentHP > 0)
            {
                lensDistortion.intensity.value = Mathf.Lerp(lensDistortion.intensity.value, 0f, Time.deltaTime * recoverySpeed);
            }
            else
            {
                lensDistortion.intensity.value = Mathf.Lerp(lensDistortion.intensity.value, -0.75f, Time.deltaTime * recoverySpeed);
            }
        }
    }

    // Low stamina: the lower it gets under the threshold, the grayer the screen (none while dead)
    private void UpdateExhausted()
    {
        float target = 0f;
        PlayerController p = PlayerController.instance;
        if (p != null && p.CharacterStaminaComponent != null && p.CharacterHealthComponent.CurrentHP > 0f && p.CharacterStaminaComponent.MaxStamina > 0f)
        {
            float share = Mathf.Max(0f, p.CharacterStaminaComponent.CurrentStamina) / p.CharacterStaminaComponent.MaxStamina;
            target = Mathf.Clamp01(1f - share / exhaustedThreshold) * VideoSettings.ScreenEffects; // Settings > Screen Effects
        }
        float time = Mathf.Max(0.01f, target > exhaustedBlend ? exhaustedFadeIn : exhaustedFadeOut);
        exhaustedBlend = Mathf.MoveTowards(exhaustedBlend, target, Time.unscaledDeltaTime / time);
        UpdateLowHealth(p);
        UpdateGrayCamera();
    }

    // Low HP: a red border that pulses like a heartbeat (faster the lower it gets), none while dead.
    // Settings > Screen Effects scales it, but it never goes fully away (it's a warning).
    private void UpdateLowHealth(PlayerController p)
    {
        float target = 0f, share = 1f;
        if (p != null && p.CharacterHealthComponent.MaxHP > 0f && p.CharacterHealthComponent.CurrentHP > 0f)
        {
            share = p.CharacterHealthComponent.CurrentHP / p.CharacterHealthComponent.MaxHP;
            target = Mathf.Clamp01(1f - share / lowHealthThreshold);
            if (target > 0f) { target = Mathf.Lerp(0.35f, 1f, target) * Mathf.Max(0.35f, VideoSettings.ScreenEffects); }
        }
        lowHealthBlend = Mathf.MoveTowards(lowHealthBlend, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, lowHealthFade));

        float beatsPerSecond = Mathf.Lerp(lowHealthBeatSlow, lowHealthBeatFast, Mathf.Clamp01(1f - share / lowHealthThreshold));
        heartbeat += Time.unscaledDeltaTime * beatsPerSecond;
        if (heartbeat > 1f) { heartbeat -= Mathf.Floor(heartbeat); }
    }

    // 0..1 "lub-dub": two quick bumps at the start of every beat
    private float HeartbeatPulse()
    {
        float a = Mathf.Exp(-Mathf.Pow((heartbeat - 0.08f) / 0.05f, 2f));
        float b = 0.6f * Mathf.Exp(-Mathf.Pow((heartbeat - 0.26f) / 0.05f, 2f));
        return Mathf.Clamp01(a + b);
    }

    // ---- Exhausted gray over the WHOLE picture ----
    // Enemies, items, particles and spells (NoPostProcessCam) and the hands (UI overlay camera) are drawn by overlay
    // cameras without post-processing, so the main camera's grading never reaches them. Instead a camera that draws
    // nothing sits at the very end of the camera stack with its own volume (only a Color Adjustments) and grays
    // everything drawn before it. It is only switched on while exhausted.
    private const int GrayVolumeLayer = 31; // a layer no other volume uses
    private Camera grayCamera;
    private Volume grayVolume;
    private VolumeProfile grayProfile;
    private ColorAdjustments grayAdjustments;
    private Vignette grayVignette;
    private ChromaticAberration grayAberration;

    private void UpdateGrayCamera()
    {
        float brightness = VideoSettings.Brightness; // Settings > Brightness, over the whole picture like the gray
        bool on = exhaustedBlend > 0.001f || lowHealthBlend > 0.001f || swordTimeBlend > 0.001f || Mathf.Abs(brightness) > 0.01f;
        if (!on && grayCamera == null) { return; }
        if (grayCamera == null && !CreateGrayCamera()) { return; }

        grayCamera.enabled = on;
        if (!on) { return; }

        // Always last in the stack, so it covers every camera before it
        Camera baseCamera = grayCamera.transform.parent != null ? grayCamera.transform.parent.GetComponent<Camera>() : null;
        UniversalAdditionalCameraData baseData = baseCamera != null ? baseCamera.GetUniversalAdditionalCameraData() : null;
        if (baseData != null && baseData.cameraStack != null)
        {
            var stack = baseData.cameraStack;
            if (stack.Count == 0 || stack[stack.Count - 1] != grayCamera) { stack.Remove(grayCamera); stack.Add(grayCamera); }
        }

        grayAdjustments.saturation.value = Mathf.Lerp(0f, exhaustedSaturation, exhaustedBlend);
        float beat = lowHealthBlend > 0.001f ? HeartbeatPulse() : 0f;
        Color filter = Color.Lerp(Color.white, exhaustedColorFilter, exhaustedBlend);
        float tint = Mathf.Clamp01(lowHealthTint + lowHealthBeatTint * beat);
        Color red = Color.Lerp(Color.white, lowHealthTintColor, tint);
        // Sword Time: blue tint over everything (world, enemies, hands) on top of the other effects
        // Only a light wash over the whole screen; the blue is mostly in the border below
        float screenBlue = swordTimeBlend * swordTimeScreenTint;
        Color blue = Color.Lerp(Color.white, swordTimeColorFilter, screenBlue);
        grayAdjustments.colorFilter.value = filter * Color.Lerp(Color.white, red, lowHealthBlend) * blue;
        grayAdjustments.saturation.value = Mathf.Clamp(grayAdjustments.saturation.value + lowHealthDesaturate * lowHealthBlend + swordTimeSaturation * screenBlue, -100f, 100f);
        grayAdjustments.postExposure.value = brightness + lowHealthDarken * lowHealthBlend;

        // Low health red border (over enemies and hands too). The heartbeat pushes it in from wherever the
        // base strength is, so it still throbs when the border is already strong.
        float baseBorder = Mathf.Clamp01(lowHealthVignette) * lowHealthBlend;
        float redBorder = Mathf.Clamp01(baseBorder + (1f - baseBorder) * Mathf.Clamp01(lowHealthPulse) * beat * lowHealthBlend);
        float blueBorder = swordTimeVignette * swordTimeBlend;

        // Sword Time's blue border wins while it's on
        grayVignette.color.value = Color.Lerp(lowHealthColor, swordTimeVignetteColor, swordTimeBlend);
        grayVignette.intensity.value = Mathf.Max(redBorder, blueBorder);
        grayVignette.smoothness.value = Mathf.Lerp(Mathf.Lerp(0.2f, lowHealthSmoothness, lowHealthBlend), flashVignetteSmoothness, swordTimeBlend);
        grayVignette.active = lowHealthBlend > 0.001f || swordTimeBlend > 0.001f;

        grayAberration.intensity.value = lowHealthAberration * lowHealthBlend * (0.35f + 0.65f * beat);
        grayAberration.active = lowHealthBlend > 0.001f && lowHealthAberration > 0f;
    }

    private bool CreateGrayCamera()
    {
        Camera baseCamera = Camera.main;
        if (baseCamera == null) { return false; }
        UniversalAdditionalCameraData baseData = baseCamera.GetUniversalAdditionalCameraData();
        if (baseData == null || baseData.renderType != CameraRenderType.Base) { return false; }

        var camObject = new GameObject("Exhausted Gray Camera");
        camObject.transform.SetParent(baseCamera.transform, false);
        grayCamera = camObject.AddComponent<Camera>();
        grayCamera.cullingMask = 0; // draws nothing, only post-processes
        grayCamera.clearFlags = CameraClearFlags.Nothing;
        grayCamera.fieldOfView = baseCamera.fieldOfView;
        grayCamera.nearClipPlane = baseCamera.nearClipPlane;
        grayCamera.farClipPlane = baseCamera.farClipPlane;
        UniversalAdditionalCameraData data = grayCamera.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Overlay;
        data.renderPostProcessing = true;
        data.volumeLayerMask = 1 << GrayVolumeLayer;
        data.volumeTrigger = camObject.transform;
        data.renderShadows = false;
        baseData.cameraStack.Add(grayCamera);

        var volumeObject = new GameObject("Exhausted Gray Volume") { layer = GrayVolumeLayer };
        volumeObject.transform.SetParent(camObject.transform, false);
        grayVolume = volumeObject.AddComponent<Volume>();
        grayVolume.isGlobal = true;
        grayProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        grayAdjustments = grayProfile.Add<ColorAdjustments>(false);
        grayAdjustments.saturation.overrideState = true;
        grayAdjustments.colorFilter.overrideState = true;
        grayAdjustments.postExposure.overrideState = true;
        grayVignette = grayProfile.Add<Vignette>(false);
        grayVignette.color.overrideState = true;
        grayVignette.intensity.overrideState = true;
        grayVignette.smoothness.overrideState = true;
        grayVignette.smoothness.value = 0.7f;
        grayVignette.intensity.value = 0f;
        grayAberration = grayProfile.Add<ChromaticAberration>(false);
        grayAberration.intensity.overrideState = true;
        grayAberration.intensity.value = 0f;
        grayVolume.sharedProfile = grayProfile;

        grayCamera.enabled = false;
        return true;
    }

    // Colour filter / saturation: the original grading, blended toward Sword Time blue and the flash colour
    private void ApplyGrading()
    {
        if (colorAdjustments == null) { return; }
        // (Sword Time's blue is applied by the final camera, see UpdateGrayCamera)
        bool active = flashAmount > 0f;
        if (!active && !gradingDirty) { return; }

        Color filter = Color.Lerp(baseColorFilter, flashColor, flashAmount * flashScreenTint);

        colorAdjustments.active = true;
        colorAdjustments.colorFilter.overrideState = true;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.colorFilter.value = filter;
        colorAdjustments.saturation.value = baseSaturation;

        gradingDirty = active; // one more pass after everything ends writes the original values back
    }

    // Damage / heal / mana: strong, thick coloured flash
    private void Flash(Color color)
    {
        if (vignette != null)
        {
            vignette.color.value = color;
            vignette.intensity.value = vignetteIntensity * VideoSettings.ScreenEffects; // Settings > Screen Effects
        }
        flashColor = color;
        flashAmount = VideoSettings.ScreenEffects;
        gradingDirty = true;

        if (lensDistortion != null)
        {
            // Optional: You can punch or warp lens distortion on impact too
            lensDistortion.intensity.value = -0.4f * VideoSettings.ScreenEffects;
        }
    }

    /// <summary>
    /// Call this whenever the player takes damage!
    /// </summary>
    public void TriggerDamageEffect()
    {
        vignetteHoldTimer = 0f; // getting hit always overrides other flashes
        Flash(colorVignette_Damage);
    }

    public void TriggerHealEffect()
    {
        Flash(colorVignette_Heal);
    }

    public void TriggerManaEffect()
    {
        Flash(colorVignette_Mana);
    }

    /// <summary>Blue screen border: Riposte Echo charges are full and ready to release.</summary>
    public void TriggerRiposteReadyEffect()
    {
        if (vignette != null)
        {
            vignette.color.value = colorVignette_Riposte;
            vignette.intensity.value = riposteVignetteIntensity * Mathf.Max(0.35f, VideoSettings.ScreenEffects); // still readable at 0
            vignetteHoldTimer = riposteHoldDuration;
        }

        if (lensDistortion != null)
        {
            lensDistortion.intensity.value = -0.2f * VideoSettings.ScreenEffects;
        }
    }
}
