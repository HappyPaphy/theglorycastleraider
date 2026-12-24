using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds Assets/008-ParticleEffect/ExplosionParticleEffect.prefab from the game's own particle materials (the square
/// pixel particles of SparkParticleEffect, the smoke of SmokeParticleEffect) and plugs it into Elite Settings
/// (Bombard explosions). Runs once automatically; never overwrites an existing prefab (delete it to rebuild).
/// Report: Library/PrisonDecor/explosion_effect.txt
/// </summary>
public static class ExplosionEffectBuilder
{
    private const string AutoKey = "ExplosionEffectBuilder_v1";
    private const string Folder = "Assets/008-ParticleEffect";
    private const string PrefabPath = Folder + "/ExplosionParticleEffect.prefab";

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) { return; }
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
            Build();
        };
    }

    [MenuItem("Tools/VFX/Build Explosion Effect")]
    public static void Build()
    {
        string report = "";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            prefab = BuildPrefab(out string mats);
            report += "created " + PrefabPath + " (" + mats + ")\n";
        }
        else { report += "kept " + PrefabPath + "\n"; }

        EliteSettings settings = Resources.Load<EliteSettings>(EliteSettings.ResourcePath);
        if (settings != null && settings.explosionEffect == null && prefab != null)
        {
            settings.explosionEffect = prefab;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            report += "Elite Settings: explosion effect set\n";
        }
        else if (settings != null) { report += "Elite Settings: explosion effect " + (settings.explosionEffect != null ? "already set (" + settings.explosionEffect.name + ")" : "not set") + "\n"; }

        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText("Library/PrisonDecor/explosion_effect.txt", report);
        Debug.Log("[Explosion] " + report.Trim().Replace("\n", " | "));
    }

    private static Material MaterialOf(string prefabPath)
    {
        GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        ParticleSystemRenderer r = p != null ? p.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
        return r != null ? r.sharedMaterial : null;
    }

    private static GameObject BuildPrefab(out string mats)
    {
        Material pixel = MaterialOf(Folder + "/SparkParticleEffect.prefab");
        Material smoke = MaterialOf(Folder + "/SmokeParticleEffect.prefab") ?? pixel;
        mats = $"pixel {(pixel != null ? pixel.name : "MISSING")}, smoke {(smoke != null ? smoke.name : "MISSING")}";

        var root = new GameObject("ExplosionParticleEffect");
        try
        {
            ExplosionEffect fx = root.AddComponent<ExplosionEffect>();
            fx.designRadius = 3f;
            fx.lifetime = 3f;

            // Light flash
            var lightGo = new GameObject("Flash Light");
            lightGo.transform.SetParent(root.transform, false);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.intensity = 6f;
            light.range = 8f;
            light.shadows = LightShadows.None;
            fx.flashLight = light;
            fx.lightTime = 0.35f;

            // 1. Flash: one big white-hot square for a split second
            ParticleSystem flash = System(root, "Flash", pixel, 1, 0f,
                lifetime: (0.1f, 0.14f), speed: (0f, 0f), size: (3.2f, 3.6f), gravity: 0f, shapeRadius: 0f);
            Fade(flash, new Color(1f, 0.97f, 0.8f), new Color(1f, 0.75f, 0.3f), 0.9f);
            Grow(flash, 0.6f, 1.25f);

            // 2. Fireball: chunky squares bursting out, yellow -> orange -> dark red, shrinking
            ParticleSystem fire = System(root, "Fireball", pixel, 34, 0f,
                lifetime: (0.35f, 0.65f), speed: (2f, 6.5f), size: (0.45f, 1.1f), gravity: -0.25f, shapeRadius: 0.5f);
            Gradient(fire, new[] { (0f, new Color(1f, 1f, 0.75f)), (0.25f, new Color(1f, 0.6f, 0.1f)), (0.6f, new Color(0.8f, 0.15f, 0.05f)), (1f, new Color(0.2f, 0.05f, 0.03f)) },
                new[] { (0f, 1f), (0.7f, 0.9f), (1f, 0f) });
            Grow(fire, 1f, 0.25f);
            Drag(fire, 0.25f);

            // 3. Embers: small fast sparks flying out and falling
            ParticleSystem embers = System(root, "Embers", pixel, 48, 0f,
                lifetime: (0.6f, 1.3f), speed: (7f, 15f), size: (0.05f, 0.12f), gravity: 1.3f, shapeRadius: 0.3f);
            Gradient(embers, new[] { (0f, new Color(1f, 0.95f, 0.6f)), (0.5f, new Color(1f, 0.55f, 0.1f)), (1f, new Color(0.7f, 0.15f, 0.05f)) },
                new[] { (0f, 1f), (0.8f, 1f), (1f, 0f) });
            Drag(embers, 0.08f);
            ParticleSystemRenderer er = embers.GetComponent<ParticleSystemRenderer>();
            er.renderMode = ParticleSystemRenderMode.Stretch;
            er.velocityScale = 0.04f;
            er.lengthScale = 1.5f;

            // 4. Debris: dark chunks thrown up that drop
            ParticleSystem debris = System(root, "Debris", pixel, 12, 0f,
                lifetime: (0.9f, 1.6f), speed: (5f, 10f), size: (0.1f, 0.22f), gravity: 2.6f, shapeRadius: 0.3f);
            ParticleSystem.MainModule dm = debris.main;
            dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.12f, 0.1f), new Color(0.35f, 0.22f, 0.15f));
            Gradient(debris, null, new[] { (0f, 1f), (0.85f, 1f), (1f, 0f) });

            // 5. Smoke: big dark puffs that rise and grow, a moment after the blast
            ParticleSystem puffs = System(root, "Smoke", smoke, 14, 0.06f,
                lifetime: (1.4f, 2.4f), speed: (0.8f, 2.5f), size: (1.2f, 2.2f), gravity: -0.06f, shapeRadius: 0.8f);
            ParticleSystem.MainModule sm = puffs.main;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.14f, 0.13f, 0.75f), new Color(0.3f, 0.27f, 0.25f, 0.6f));
            Gradient(puffs, null, new[] { (0f, 0f), (0.12f, 1f), (0.6f, 0.7f), (1f, 0f) });
            Grow(puffs, 0.7f, 1.6f);
            Drag(puffs, 0.35f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            return saved;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ---------- particle system helpers ----------

    private static ParticleSystem System(GameObject root, string name, Material material, int burst, float delay,
        (float, float) lifetime, (float, float) speed, (float, float) size, float gravity, float shapeRadius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = true;
        m.loop = false;
        m.duration = 0.2f;
        m.startDelay = delay;
        m.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.Item1, lifetime.Item2);
        m.startSpeed = new ParticleSystem.MinMaxCurve(speed.Item1, speed.Item2);
        m.startSize = new ParticleSystem.MinMaxCurve(size.Item1, size.Item2);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = gravity;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.scalingMode = ParticleSystemScalingMode.Hierarchy;
        m.maxParticles = Mathf.Max(8, burst * 2);
        m.startColor = Color.white;

        ParticleSystem.EmissionModule e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });

        ParticleSystem.ShapeModule s = ps.shape;
        s.enabled = shapeRadius > 0f;
        s.shapeType = ParticleSystemShapeType.Sphere;
        s.radius = Mathf.Max(0.01f, shapeRadius);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static void Gradient(ParticleSystem ps, (float t, Color c)[] colors, (float t, float a)[] alphas)
    {
        var g = new Gradient();
        var ck = colors != null ? new GradientColorKey[colors.Length] : new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
        if (colors != null) { for (int i = 0; i < colors.Length; i++) { ck[i] = new GradientColorKey(colors[i].c, colors[i].t); } }
        var ak = new GradientAlphaKey[alphas.Length];
        for (int i = 0; i < alphas.Length; i++) { ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t); }
        g.SetKeys(ck, ak);
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    private static void Fade(ParticleSystem ps, Color from, Color to, float alpha)
    {
        Gradient(ps, new[] { (0f, from), (1f, to) }, new[] { (0f, alpha), (1f, 0f) });
    }

    private static void Grow(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
    }

    private static void Drag(ParticleSystem ps, float dampen)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule l = ps.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = 1000f;           // no speed cap, just air drag
        l.dampen = 0f;
        l.drag = dampen * 10f;     // e.g. 0.25 -> 2.5
        l.multiplyDragByParticleSize = false;
        l.multiplyDragByParticleVelocity = true;
    }
}
