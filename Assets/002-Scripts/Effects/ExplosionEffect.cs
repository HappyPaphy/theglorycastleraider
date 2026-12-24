using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-shot explosion (Bombard elites, and anything else that blows up): flash, fireball, flying embers, smoke and
/// a light flash. The prefab is Assets/008-ParticleEffect/ExplosionParticleEffect (made by
/// Tools > VFX > Build Explosion Effect from the game's own spark / smoke materials) - edit its particle systems freely.
/// Spawn(prefab, position, radius) sizes it to the blast radius and removes it when it's done.
/// </summary>
public class ExplosionEffect : MonoBehaviour
{
    [Tooltip("The blast radius this prefab is built for; bigger blasts scale it up.")]
    public float designRadius = 3f;
    [Tooltip("Flash light (optional). Fades out over Light Time.")]
    public Light flashLight;
    public float lightTime = 0.35f;
    [Tooltip("Removed after this many seconds.")]
    public float lifetime = 3f;

    private float lightStart, age;

    public static ExplosionEffect Spawn(GameObject prefab, Vector3 position, float radius)
    {
        if (prefab == null) { return null; }
        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        ExplosionEffect e = go.GetComponent<ExplosionEffect>();
        if (e != null && e.designRadius > 0.01f && radius > 0.01f)
        {
            go.transform.localScale = Vector3.one * Mathf.Clamp(radius / e.designRadius, 0.4f, 3f);
        }
        PrepareForMainCamera(go);
        float longest = 0f;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule m = ps.main;
            longest = Mathf.Max(longest, m.startDelay.constantMax + m.duration + m.startLifetime.constantMax);
            ps.Play(false);
        }
        if (e == null) { Destroy(go, Mathf.Clamp(longest + 0.5f, 1f, 10f)); } // e.g. a Particle Pack prefab
        return e;
    }

    // Effects like the Particle Pack explosions use soft particles and heat distortion, which need the depth / screen
    // textures only the main camera makes. On the Particle layer they'd be drawn by the overlay camera that skips
    // post-processing, and the distortion shows up as a blue square. So the effect goes on the Default layer (main
    // camera, with bloom), and the distortion is switched off where the screen texture isn't available.
    private static void PrepareForMainCamera(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = 0; }

        bool screenTexture = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.supportsCameraOpaqueTexture;
        if (screenTexture) { return; }
        foreach (ParticleSystemRenderer r in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            Material m = r.sharedMaterial;
            if (m != null && m.HasProperty("_DistortionEnabled") && m.GetFloat("_DistortionEnabled") > 0.5f) { r.enabled = false; }
        }
    }

    private void Start()
    {
        if (flashLight != null) { lightStart = flashLight.intensity; flashLight.range *= transform.localScale.x; }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (flashLight != null)
        {
            float k = lightTime > 0f ? Mathf.Clamp01(age / lightTime) : 1f;
            flashLight.intensity = lightStart * (1f - k) * (1f - k);
            if (k >= 1f) { flashLight.enabled = false; }
        }
        if (age >= lifetime) { Destroy(gameObject); }
    }
}
