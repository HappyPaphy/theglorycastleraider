using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

/// <summary>
/// What the others see and hear of things that happen on one PC only: blood, sparks, blows, screams, spells, a shaking
/// camera. SoundManager and ObjectPoolingManager report here.
/// </summary>
public static class CoopFx
{
    private const byte Pool = 0, ShakeCamera = 1, Spell = 2;
    private const byte Known = 0, OfEnemy = 1, Loop = 2;

    // Every PC plays these itself: doors swing and things break everywhere
    private static readonly string[] Everywhere = { "sfx_Door", "sfx_Wooden_Break", "sfx_Potion", "sfx_Chicken", "sfx_FireSound_Combustion", "music" };

    private static int quiet;
    private static SoundManager tableOf;
    private static readonly List<AudioSource> sounds = new List<AudioSource>();
    private static readonly HashSet<AudioSource> skipped = new HashSet<AudioSource>();
    private static AudioSource blockSound;

    private static bool Tells => Coop.Online && CoopRun.Ready && quiet == 0 && !CoopWorld.Replaying;

    /// <summary>using (CoopFx.OnEveryPC) { ... } = this happens on every PC anyway, don't pass it on.</summary>
    public static IDisposable OnEveryPC { get { quiet++; return new Quiet(); } }
    private class Quiet : IDisposable { private bool done; public void Dispose() { if (!done) { done = true; quiet--; } } }

    public static void Register()
    {
        CoopNet.On(CoopMsg.Effect, true, OnEffect);
        CoopNet.On(CoopMsg.Sound, true, OnSound);
    }

    // ---------- Effects ----------

    public static void Effect(string pool, Vector3 at)
    {
        if (!Tells || pool != "Blood" && pool != "Spark") { return; }
        CoopNet.ToAll(CoopMsg.Effect, w => { w.Write(Pool); w.V3(at); w.Write(pool == "Blood"); }, false);
    }

    /// <summary>Something heavy landed: shakes the camera of everybody close to it (this PC does its own).</summary>
    public static void Shake(Vector3 at, float seconds, float strength, float radius)
    {
        if (!Tells) { return; }
        CoopNet.ToAll(CoopMsg.Effect, w => { w.Write(ShakeCamera); w.V3(at); w.Write(seconds); w.Write(strength); w.Write(radius); });
    }

    /// <summary>The player on this PC cast something: the others see it fly, it hurts nobody there.</summary>
    public static void SpellCast(GameObject prefab, Transform at)
    {
        if (!Tells) { return; }
        int index = CoopCatalog.Load().spells.IndexOf(prefab);
        if (index < 0) { return; }
        CoopNet.ToAll(CoopMsg.Effect, w => { w.Write(Spell); w.V3(at.position); w.V3(at.eulerAngles); w.Write((byte)index); });
    }

    private static void OnEffect(int from, BinaryReader r)
    {
        byte kind = r.ReadByte();
        Vector3 at = r.V3();
        using (OnEveryPC)
        {
            switch (kind)
            {
                case Pool:
                    if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.SpawnObject(r.ReadBoolean() ? "Blood" : "Spark", at); }
                    break;
                case ShakeCamera:
                    float seconds = r.ReadSingle(), strength = r.ReadSingle(), radius = r.ReadSingle();
                    PlayerController p = PlayerController.instance;
                    if (p != null && p.cameraBob != null && Vector3.Distance(p.transform.position, at) <= radius) { p.cameraBob.TriggerShake(seconds, strength); }
                    break;
                case Spell:
                    Vector3 angles = r.V3();
                    int index = r.ReadByte();
                    List<GameObject> spells = CoopCatalog.Load().spells;
                    if (index >= spells.Count || spells[index] == null) { return; }
                    var hand = new GameObject("Spell of player " + (from + 1)).transform; // spells start as a child of the camera that casts them
                    hand.SetPositionAndRotation(at, Quaternion.Euler(angles));
                    GameObject spell = UnityEngine.Object.Instantiate(spells[index], at, hand.rotation, hand);
                    foreach (SpellProjectile s in spell.GetComponentsInChildren<SpellProjectile>(true)) { s.onlyLook = true; }
                    foreach (SpellContinuous s in spell.GetComponentsInChildren<SpellContinuous>(true)) { s.onlyLook = true; }
                    UnityEngine.Object.Destroy(hand.gameObject, 1f);
                    break;
            }
        }
    }

    // ---------- Sounds ----------

    private static void BuildTable(SoundManager manager)
    {
        if (tableOf == manager) { return; }
        tableOf = manager;
        sounds.Clear();
        skipped.Clear();
        blockSound = null;
        var fields = new List<FieldInfo>(typeof(SoundManager).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
        fields.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        foreach (FieldInfo f in fields)
        {
            AudioSource[] list = f.GetValue(manager) is AudioSource one ? new[] { one } : f.GetValue(manager) as AudioSource[];
            if (list == null) { continue; }
            bool everywhere = Array.Exists(Everywhere, e => f.Name.StartsWith(e, StringComparison.Ordinal));
            foreach (AudioSource s in list)
            {
                if (s == null) { continue; }
                sounds.Add(s);
                if (everywhere) { skipped.Add(s); }
            }
            if (f.Name == "sfx_BlockAndParried" && list.Length > 0) { blockSound = list[0]; }
        }
    }

    public static void Sound(SoundManager manager, AudioSource template, Vector3 at, float maxDistance)
    {
        if (!Tells) { return; }
        BuildTable(manager);
        int index = sounds.IndexOf(template);
        if (index >= 0)
        {
            if (skipped.Contains(template)) { return; }
            string clip = template == blockSound && template.clip != null ? template.clip.name : ""; // this one changes its clip
            CoopNet.ToAll(CoopMsg.Sound, w => { w.Write(Known); w.Write((byte)index); w.V3(at); w.Write((byte)Mathf.Clamp(maxDistance, 1f, 255f)); w.Write(clip); }, false);
            return;
        }

        // A sound of the enemy itself (the bell, the megaphone)
        if (!Coop.IsHost) { return; }
        EnemyEntity enemy = template.GetComponentInParent<EnemyEntity>();
        if (enemy == null || enemy.CoopId <= 0) { return; }
        int own = Array.IndexOf(enemy.GetComponentsInChildren<AudioSource>(true), template);
        if (own >= 0) { CoopNet.ToAll(CoopMsg.Sound, w => { w.Write(OfEnemy); w.Write((byte)own); w.V3(at); w.Write((byte)Mathf.Clamp(maxDistance, 1f, 255f)); w.Write((ushort)enemy.CoopId); }); }
    }

    /// <summary>A sound that goes on until it is stopped (the big knight out of breath).</summary>
    public static void LoopSound(SoundManager manager, AudioSource template, Vector3 at, float maxDistance, bool play)
    {
        if (!Tells) { return; }
        BuildTable(manager);
        int index = sounds.IndexOf(template);
        if (index < 0 || skipped.Contains(template)) { return; }
        CoopNet.ToAll(CoopMsg.Sound, w => { w.Write(Loop); w.Write((byte)index); w.V3(at); w.Write((byte)Mathf.Clamp(maxDistance, 1f, 255f)); w.Write(play); });
    }

    private static void OnSound(int from, BinaryReader r)
    {
        SoundManager manager = SoundManager.instance;
        if (manager == null) { return; }
        BuildTable(manager);
        byte kind = r.ReadByte();
        int index = r.ReadByte();
        Vector3 at = r.V3();
        float distance = r.ReadByte();

        // Two windows on one PC share the speakers: the other one plays it, unless its player is too far away to hear it
        if (CoopStart.SplitScreen && kind != Loop && Vector3.Distance(Players.PositionOf(from), at) < 10f) { return; }

        using (OnEveryPC)
        {
            if (kind == OfEnemy)
            {
                EnemyEntity enemy = CoopEnemies.Find(r.ReadUInt16());
                AudioSource[] own = enemy != null ? enemy.GetComponentsInChildren<AudioSource>(true) : Array.Empty<AudioSource>();
                if (index < own.Length) { manager.PlayNewSound(own[index], at, distance); }
                return;
            }
            if (index >= sounds.Count || sounds[index] == null) { return; }
            AudioSource template = sounds[index];
            if (kind == Loop) { manager.PlaySound(template, at, distance, r.ReadBoolean()); return; }
            string clip = r.ReadString();
            if (clip != "" && (template.clip == null || template.clip.name != clip))
            {
                AudioClip found = Clip(clip);
                if (found != null) { template.clip = found; }
            }
            manager.PlayNewSound(template, at, distance);
        }
    }

    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    private static AudioClip Clip(string name)
    {
        if (clips.TryGetValue(name, out AudioClip c) && c != null) { return c; }
        foreach (AudioClip a in Resources.FindObjectsOfTypeAll<AudioClip>()) { clips[a.name] = a; }
        return clips.TryGetValue(name, out c) ? c : null;
    }
}
