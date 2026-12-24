using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Extra life for the picture, all at runtime (no prefab, scene or material is changed):
///   Living torches  - plays the drawn flame frames, flickers the torch light, pixel glow, embers
///   Air and depth   - haze colour / distance per area, floating dust, moonlight tint in the Maze Yard
///   Enemy shadows   - a small pixel shadow on the ground under each living enemy
/// Settings and on/off boxes: Assets/Resources/Rendering/GraphicsExtras.asset. Creates itself; delete that asset
/// (or untick the boxes) to get the old look back.
/// </summary>
[DefaultExecutionOrder(200)] // after FaceToCamera (torch sprites) and enemy movement
public class GraphicsExtras : MonoBehaviour
{
    private const string SettingsPath = "Rendering/GraphicsExtras";
    private const int FloorsPerBiome = 3;
    private const float TorchRange = 35f, EmberRange = 18f, ShadowRange = 28f, EnemyScanInterval = 0.5f;

    private static GraphicsExtras instance;
    private GraphicsExtrasSettings settings;
    private Camera cam;

    private class Torch
    {
        public SpriteRenderer sprite, glow;
        public Sprite originalSprite;
        public Light light;
        public float lightIntensity, seed;
        public bool changed;
    }
    private readonly List<Torch> torches = new List<Torch>();

    private class Shadow
    {
        public EnemyEntity enemy;
        public SpriteRenderer body, blob;
        public float width;
    }
    private readonly List<Shadow> shadows = new List<Shadow>();
    private readonly HashSet<EnemyEntity> known = new HashSet<EnemyEntity>();
    private readonly RaycastHit[] hits = new RaycastHit[12];
    private float nextEnemyScan;

    private struct Moon { public Light light; public Color color; }
    private readonly List<Moon> moons = new List<Moon>();

    private Texture2D glowTexture, shadowTexture;
    private Sprite glowSprite, shadowSprite;
    private ParticleSystem embers, dust;
    private int dustBiome = -1, dustMax = -1;

    private bool airApplied, fogSaved;
    private Color oldFogColor;
    private float oldFogStart, oldFogEnd;

    // ---------- Setup ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Create();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Create();

    // One per scene: it goes away with the scene, like everything it looks after
    private static void Create()
    {
        if (instance != null) { return; }
        GraphicsExtrasSettings s = Resources.Load<GraphicsExtrasSettings>(SettingsPath);
        if (s == null || s.spriteMaterial == null) { return; }
        instance = new GameObject("GraphicsExtras").AddComponent<GraphicsExtras>();
        instance.settings = s;
        instance.BuildSprites();
        instance.FindSceneObjects();
    }

    private void OnEnable() { RoguelikeManager.OnDungeonReady += FindSceneObjects; }
    private void OnDisable() { RoguelikeManager.OnDungeonReady -= FindSceneObjects; }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; }
        Destroy(glowSprite); Destroy(shadowSprite);
        Destroy(glowTexture); Destroy(shadowTexture);
    }

    // Small stepped circles, so they look like pixel art
    private void BuildSprites()
    {
        glowSprite = Disc(24, out glowTexture, d => Mathf.Ceil(Mathf.Pow(1f - d, 1.8f) * 5f) / 5f);
        shadowSprite = Disc(16, out shadowTexture, d => d < 0.5f ? 1f : d < 0.75f ? 0.65f : 0.35f);
    }

    private static Sprite Disc(int size, out Texture2D texture, System.Func<float, float> alpha)
    {
        texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float middle = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - middle, y - middle).magnitude / (size * 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, d < 1f ? alpha(d) : 0f));
            }
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size); // 1 unit wide
    }

    // When the scene starts and after each new floor
    private void FindSceneObjects()
    {
        torches.RemoveAll(t => t.sprite == null);
        moons.RemoveAll(m => m.light == null);

        var frames = new HashSet<Sprite>(settings.flameFrames ?? new Sprite[0]);
        var have = new HashSet<SpriteRenderer>();
        foreach (Torch t in torches) { have.Add(t.sprite); }
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.sprite == null || !frames.Contains(r.sprite) || have.Contains(r)) { continue; }
            var t = new Torch { sprite = r, originalSprite = r.sprite, seed = Random.value * 100f };
            t.light = r.transform.parent != null ? r.transform.parent.GetComponentInChildren<Light>(true) : null;
            if (t.light != null) { t.lightIntensity = t.light.intensity; }
            torches.Add(t);
        }

        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional || moons.Exists(m => m.light == l)) { continue; }
            moons.Add(new Moon { light = l, color = l.color });
        }
        airApplied = false;
    }

    // ---------- Every frame ----------

    private void LateUpdate()
    {
        if (cam == null || !cam.isActiveAndEnabled) { cam = Camera.main; }
        if (cam == null) { return; }
        Vector3 eye = cam.transform.position;
        UpdateTorches(eye);
        UpdateAir(eye);
        UpdateShadows(eye);
    }

    private void UpdateTorches(Vector3 eye)
    {
        bool on = settings.livingTorches && settings.flameFrames != null && settings.flameFrames.Length > 0;
        if (!on && torches.Count == 0) { return; }
        float emberChance = settings.embersPerSecond * Time.deltaTime;

        for (int i = torches.Count - 1; i >= 0; i--)
        {
            Torch t = torches[i];
            if (t.sprite == null) { torches.RemoveAt(i); continue; }
            if (!on)
            {
                if (t.changed)
                {
                    t.sprite.sprite = t.originalSprite;
                    if (t.light != null) { t.light.intensity = t.lightIntensity; }
                    if (t.glow != null) { t.glow.enabled = false; }
                    t.changed = false;
                }
                continue;
            }

            // Hidden rooms (TileRenderOptimization) switch the torch off: its glow goes with it
            bool shown = t.sprite.enabled && t.sprite.gameObject.activeInHierarchy;
            if (t.glow != null && t.glow.enabled != shown) { t.glow.enabled = shown; }
            if (!shown) { continue; }
            float distance = (t.sprite.transform.position - eye).sqrMagnitude;
            if (distance > TorchRange * TorchRange) { continue; }

            t.changed = true;
            t.sprite.sprite = settings.flameFrames[(int)(Time.time * settings.flameFps + t.seed) % settings.flameFrames.Length];
            float wave = Mathf.PerlinNoise(t.seed, Time.time * settings.flickerSpeed) * 2f - 1f;
            if (t.light != null) { t.light.intensity = t.lightIntensity * (1f + wave * settings.flicker); }

            if (t.glow == null) { t.glow = NewSprite("Torch Glow", glowSprite, t.sprite.transform, t.sprite.gameObject.layer); }
            float height = t.sprite.sprite.bounds.size.y;
            Transform g = t.glow.transform;
            g.localPosition = new Vector3(0f, height * 0.25f, -0.02f); // just behind the flame (the torch faces the camera)
            g.localScale = Vector3.one * (height * settings.glowSize * (1f + wave * settings.flicker * 0.5f));
            t.glow.sortingLayerID = t.sprite.sortingLayerID;
            t.glow.sortingOrder = t.sprite.sortingOrder - 1;
            t.glow.color = settings.glowColor;

            if (emberChance > 0f && distance < EmberRange * EmberRange && t.sprite.isVisible && Random.value < emberChance)
            {
                EmitEmber(t.sprite.transform.TransformPoint(0f, height * 0.3f, 0.02f), t.sprite.transform.lossyScale.y * height);
            }
        }
    }

    private void EmitEmber(Vector3 position, float torchHeight)
    {
        if (embers == null)
        {
            embers = NewParticles("Torch Embers", 200, 0.008f);
            ParticleSystem.EmissionModule emission = embers.emission;
            emission.enabled = false; // only EmitEmber
            embers.Play();
        }
        Vector3 spread = Random.insideUnitSphere * torchHeight * 0.12f;
        embers.Emit(new ParticleSystem.EmitParams
        {
            position = position + spread,
            velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.4f, 0.95f), Random.Range(-0.2f, 0.2f)),
            startLifetime = Random.Range(0.6f, 1.5f),
            startSize = Random.Range(0.02f, 0.045f),
            startColor = Color.Lerp(settings.emberHot, settings.emberCold, Random.value),
        }, 1);
    }

    // ---------- Air and depth ----------

    private void UpdateAir(Vector3 eye)
    {
        RoguelikeManager manager = RoguelikeManager.instance;
        if (manager == null) { return; }
        int biome = Mathf.Max(0, manager.dungeonIndex) / FloorsPerBiome;
        bool on = settings.airAndDepth && settings.areas != null && biome < settings.areas.Length;

        if (!fogSaved)
        {
            fogSaved = true;
            oldFogColor = RenderSettings.fogColor;
            oldFogStart = RenderSettings.fogStartDistance;
            oldFogEnd = RenderSettings.fogEndDistance;
        }

        if (on || airApplied)
        {
            GraphicsExtrasSettings.AreaAir area = on ? settings.areas[biome] : null;
            Color haze = on ? area.hazeColor : oldFogColor;
            haze.a = 1f;
            if (RenderSettings.fogColor != haze) { RenderSettings.fogColor = haze; }
            RenderSettings.fogStartDistance = on ? area.hazeStart : oldFogStart;
            RenderSettings.fogEndDistance = on ? area.hazeEnd : oldFogEnd;
            // Same colour behind the rooms (BiomeSkybox picks solid colour or sky)
            if (cam.clearFlags == CameraClearFlags.SolidColor && cam.backgroundColor != haze) { cam.backgroundColor = haze; }
            for (int i = 0; i < moons.Count; i++)
            {
                if (moons[i].light != null) { moons[i].light.color = on ? moons[i].color * area.moonTint : moons[i].color; }
            }
            airApplied = on;
        }

        if (on && settings.dustCount > 0)
        {
            if (dust == null) { dust = NewDust(); }
            if (dustBiome != biome || dustMax != settings.dustCount)
            {
                dustBiome = biome;
                dustMax = settings.dustCount;
                ParticleSystem.MainModule main = dust.main;
                main.maxParticles = dustMax;
                main.startColor = settings.areas[biome].dustColor;
                ParticleSystem.EmissionModule emission = dust.emission;
                emission.rateOverTime = dustMax / 8f;
                dust.transform.position = eye;
                dust.Clear();
                dust.Simulate(8f, true, true); // the air is already full
                dust.Play();
            }
            dust.transform.position = eye;
        }
        else if (dust != null)
        {
            Destroy(dust.gameObject);
            dust = null;
            dustBiome = -1;
        }
    }

    private ParticleSystem NewDust()
    {
        ParticleSystem p = NewParticles("Air Dust", 1, 0.0035f);
        ParticleSystem.MainModule main = p.main;
        main.startLifetime = 8f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        ParticleSystem.ShapeModule shape = p.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 5f, 14f);
        ParticleSystem.VelocityOverLifetimeModule drift = p.velocityOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        drift.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        drift.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        return p;
    }

    // ---------- Enemy ground shadows ----------

    private void UpdateShadows(Vector3 eye)
    {
        if (settings.enemyShadows && Time.unscaledTime >= nextEnemyScan)
        {
            nextEnemyScan = Time.unscaledTime + EnemyScanInterval;
            known.RemoveWhere(e => e == null);
            foreach (EnemyEntity e in FindObjectsByType<EnemyEntity>(FindObjectsSortMode.None))
            {
                if (known.Add(e)) { shadows.Add(NewShadow(e)); }
            }
        }

        for (int i = shadows.Count - 1; i >= 0; i--)
        {
            Shadow s = shadows[i];
            if (s.enemy == null)
            {
                if (s.blob != null) { Destroy(s.blob.gameObject); }
                shadows.RemoveAt(i);
                continue;
            }
            Vector3 feet = s.enemy.transform.position;
            bool show = settings.enemyShadows && !s.enemy.IsDead && s.enemy.isActiveAndEnabled && s.body != null && s.body.enabled &&
                        (feet - eye).sqrMagnitude < ShadowRange * ShadowRange;
            if (show && FindGround(feet + Vector3.up * 0.5f, out RaycastHit ground))
            {
                float height = Mathf.Max(0f, feet.y - ground.point.y);
                float fade = Mathf.Clamp01(1f - height / 4f); // jumping / falling: smaller and lighter
                Transform b = s.blob.transform;
                b.SetPositionAndRotation(ground.point + ground.normal * 0.02f, Quaternion.LookRotation(-ground.normal));
                b.localScale = Vector3.one * (s.width * settings.shadowSize * Mathf.Lerp(0.6f, 1f, fade));
                s.blob.color = new Color(0f, 0f, 0f, settings.shadowStrength * fade * s.body.color.a);
            }
            else { show = false; }
            if (s.blob.enabled != show) { s.blob.enabled = show; }
        }
    }

    private Shadow NewShadow(EnemyEntity enemy)
    {
        NavMeshAgent agent = enemy.GetComponentInChildren<NavMeshAgent>(true);
        float scale = Mathf.Max(enemy.transform.lossyScale.x, enemy.transform.lossyScale.z);
        return new Shadow
        {
            enemy = enemy,
            body = enemy.GetComponentInChildren<SpriteRenderer>(true),
            blob = NewSprite("Enemy Shadow", shadowSprite, transform, 0),
            width = Mathf.Clamp((agent != null ? agent.radius : 0.4f) * 2f * scale, 0.5f, 2.2f),
        };
    }

    // Nearest floor below, ignoring characters
    private bool FindGround(Vector3 from, out RaycastHit ground)
    {
        ground = default;
        float best = float.MaxValue;
        int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 6f, settings.shadowGround, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= best || hits[i].collider.GetComponentInParent<CharacterEntity>() != null) { continue; }
            best = hits[i].distance;
            ground = hits[i];
        }
        return best < float.MaxValue;
    }

    // ---------- Small builders ----------

    private SpriteRenderer NewSprite(string objectName, Sprite sprite, Transform parent, int layer)
    {
        var go = new GameObject(objectName) { layer = layer };
        go.transform.SetParent(parent, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = settings.spriteMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    private ParticleSystem NewParticles(string objectName, int max, float maxScreenSize)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        ParticleSystem p = go.AddComponent<ParticleSystem>();
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = p.main;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = settings.spriteMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.maxParticleSize = maxScreenSize; // never a big square right in front of the camera
        return p;
    }
}
