using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

/// <summary>
/// The enemies of a co-op run. They think on the host's PC only; the others see puppets (EnemyPuppet) that copy them.
/// Hits travel to the host, blows against a player travel to that player's PC, which decides about block and parry.
/// </summary>
public class CoopEnemies : MonoBehaviour
{
    public enum Hit : byte { Strike, Shove, Grab, LetGo, Unblockable }
    public enum Answer : byte { Parried, Landed, Drained, Freed, ShotBack }
    public enum Blow : byte { Sword, Spell, Kick, Parry, Stun, Execute, Sneak, KnockDown, Damage, Spot, Freeze, WardKick }
    public enum Shots : byte { Arrow, Bolt, Bottle, Wave, FirePlace, FireLight, FireDry, SlamRing, BellPulse, Bless }

    [Flags]
    public enum Flags : ushort
    {
        Detected = 1, Stunned = 2, Dead = 4, Executed = 8, Idle = 16, FaceUp = 32, Mirrored = 64, Tinted = 128,
        Stealth = 256, OnLink = 512, Bar = 1024, Spotted = 2048, Again = 4096, Busy = 8192,
    }

    /// <summary>How an enemy looks right now.</summary>
    public struct Look
    {
        public Vector3 position;
        public float yaw;
        public ushort health;     // share of the full health
        public Flags flags;
        public int state;         // animator state
        public float time;        // normalized
        public float speed;
        public uint bools;
        public byte controller;   // 255 = none of its own
        public Color32 tint;
        public byte mode, suspicion;
        public byte second;       // its second bar (the Big Knight's balance)

        public void Write(BinaryWriter w)
        {
            w.V3(position); w.Angle(yaw); w.Write(health); w.Write((ushort)flags); w.Write(state);
            w.Write((ushort)Mathf.Clamp(time * 1000f, 0f, 65535f)); w.Write((byte)Mathf.Clamp(speed * 40f, 0f, 255f)); w.Write(bools); w.Write(controller); w.Write(second);
            if ((flags & Flags.Tinted) != 0) { w.Write(tint.r); w.Write(tint.g); w.Write(tint.b); w.Write(tint.a); }
            if ((flags & Flags.Stealth) != 0) { w.Write(mode); w.Write(suspicion); }
        }

        public static Look Read(BinaryReader r)
        {
            var l = new Look
            {
                position = r.V3(), yaw = r.Angle(), health = r.ReadUInt16(), flags = (Flags)r.ReadUInt16(), state = r.ReadInt32(),
                time = r.ReadUInt16() / 1000f, speed = r.ReadByte() / 40f, bools = r.ReadUInt32(), controller = r.ReadByte(), second = r.ReadByte(), tint = new Color32(255, 255, 255, 255),
            };
            if ((l.flags & Flags.Tinted) != 0) { l.tint = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); }
            if ((l.flags & Flags.Stealth) != 0) { l.mode = r.ReadByte(); l.suspicion = r.ReadByte(); }
            return l;
        }
    }

    // One enemy, on the host with what was sent last
    private class Entry
    {
        public int id;
        public EnemyEntity enemy;
        public EnemyParts parts;
        public Look sent;
        public float sentAt;
        public bool gone;
        public int again;        // the same animation started over: how often
        public float lastTime;
        public int lastState;
    }

    private const float SendEvery = 1f / 15f;
    private const float AtLeastEvery = 1f;
    private const int PlacedIds = 1, SpawnedIds = 1000;
    private const float DodgedBy = 0.9f; // metres
    private const int PackSize = 1000; // bytes in one message, so it stays in one packet

    private static readonly List<Entry> all = new List<Entry>();
    private static readonly Dictionary<int, Entry> byId = new Dictionary<int, Entry>();
    private static int nextId = SpawnedIds;
    private static float nextSend;
    private static Transform nursery; // switched off: puppets are put together here

    // ---------- Who is hitting (host) ----------

    /// <summary>The player whose blow is being handled right now.</summary>
    public static int HitterId { get; private set; }
    private static bool remoteHit;
    private static float remoteKnockback;

    /// <summary>The player who is hitting an enemy right now: another one while their message is handled, else the one on this PC.</summary>
    public static Transform Attacker => remoteHit ? Players.TransformOf(HitterId) : PlayerController.instance != null ? PlayerController.instance.transform : null;

    /// <summary>How hard the weapon of whoever is hitting pushes.</summary>
    public static float WeaponKnockback(bool leftHand)
    {
        if (remoteHit) { return remoteKnockback; }
        PlayerWeaponManager hands = PlayerWeaponManager.instance;
        Weapon weapon = hands == null ? null : leftHand ? hands.leftHandWeapon : hands.rightHandWeapon;
        return weapon != null ? weapon.damageKnockbackForce : 0f;
    }

    private static void As(int player, float knockback, Action what)
    {
        int before = HitterId;
        HitterId = player;
        remoteHit = player != CoopSession.MyId;
        remoteKnockback = knockback;
        try { what(); }
        finally { HitterId = before; remoteHit = false; }
    }

    // ---------- The list of enemies ----------

    /// <summary>Which enemies this version of the game knows: only the same versions play together.</summary>
    public static string CatalogKey => CoopSettings.Load().catalogKey;

    private static int CatalogIndex(string name)
    {
        int clone = name.IndexOf("(Clone)", StringComparison.Ordinal);
        if (clone >= 0) { name = name.Substring(0, clone); }
        name = name.Trim();
        return CoopCatalog.Load().enemies.FindIndex(g => g != null && g.name == name);
    }

    public static EnemyEntity Find(int id) => byId.TryGetValue(id, out Entry e) ? e.enemy : null;
    public static int IdOf(EnemyEntity enemy) => enemy != null ? enemy.CoopId : 0;

    /// <summary>A new floor, or the run is over.</summary>
    public static void Clear()
    {
        foreach (Entry e in all) { if (e.enemy is EnemyPuppet puppet && puppet != null) { Destroy(puppet.gameObject); } }
        all.Clear();
        byId.Clear();
        nextId = SpawnedIds;
        nextSend = 0f;
    }

    private static Entry Add(int id, EnemyEntity enemy)
    {
        var e = new Entry { id = id, enemy = enemy, parts = enemy is EnemyPuppet p ? p.Parts : new EnemyParts(enemy) };
        enemy.CoopId = id;
        all.Add(e);
        byId[id] = e;
        return e;
    }

    // ---------- Enemies that stand in a room from the start (the bosses) ----------

    /// <summary>The floor was just built, nothing on it has started yet: number the placed enemies the same way everywhere, and turn them into puppets on the other PCs.</summary>
    public static void TakeOverPlaced()
    {
        RoguelikeManager mgr = RoguelikeManager.instance;
        DunGen.Dungeon dungeon = mgr != null && mgr.DungeonRuntime != null ? mgr.DungeonRuntime.Generator.CurrentDungeon : null;
        if (dungeon == null) { return; }
        var placed = new List<EnemyEntity>(dungeon.GetComponentsInChildren<EnemyEntity>(true));
        placed.Sort((a, b) =>
        {
            int byName = string.CompareOrdinal(a.name, b.name);
            if (byName != 0) { return byName; }
            Vector3 p = a.transform.position, q = b.transform.position;
            if (Mathf.Abs(p.x - q.x) > 0.05f) { return p.x.CompareTo(q.x); }
            return Mathf.Abs(p.z - q.z) > 0.05f ? p.z.CompareTo(q.z) : p.y.CompareTo(q.y);
        });
        for (int i = 0; i < placed.Count; i++)
        {
            EnemyEntity enemy = placed[i];
            if (Coop.IsClient)
            {
                Transform root = enemy.transform;
                bool on = root.gameObject.activeSelf;
                root.gameObject.SetActive(false);
                enemy = EnemyPuppet.TakeOver(enemy);
                root.gameObject.SetActive(on);
            }
            Add(PlacedIds + i, enemy);
        }
    }

    // ---------- Host: a new enemy ----------

    /// <summary>Every enemy calls this when it starts. More players: it is tougher, and the other PCs get its puppet.</summary>
    public static void Started(EnemyEntity enemy)
    {
        if (!Coop.IsHost) { return; }
        HealthComponent hp = enemy.CharacterHealthComponent;
        hp.SetMaxHP(hp.MaxHP * Coop.HealthFactor);
        bool placed = enemy.CoopId > 0 && byId.ContainsKey(enemy.CoopId);
        int catalog = placed ? -1 : CatalogIndex(enemy.name);
        if (!placed)
        {
            if (catalog < 0) { Debug.LogWarning($"[Co-op] {enemy.name} isn't in the enemy list: the others can't see it. Use Tools > Co-op > Refresh Lists."); return; }
            Add(nextId++, enemy);
        }
        byte[] traits = enemy.Elite != null ? enemy.Elite.TraitNumbers() : Array.Empty<byte>();
        CoopNet.ToAll(CoopMsg.EnemySpawn, w =>
        {
            w.Write((ushort)enemy.CoopId); w.Write((short)catalog);
            w.V3(enemy.transform.position); w.Angle(enemy.transform.eulerAngles.y);
            w.Write(hp.MaxHP); w.Write(enemy.attackDamage); w.Write(enemy.staminaDamage);
            w.Write((byte)traits.Length); w.Write(traits);
        });
    }

    private static void OnSpawn(int from, BinaryReader r)
    {
        if (!Coop.IsClient) { return; }
        int id = r.ReadUInt16(), catalog = r.ReadInt16();
        Vector3 at = r.V3();
        float yaw = r.Angle(), health = r.ReadSingle(), damage = r.ReadSingle(), stamina = r.ReadSingle();
        byte[] traits = r.ReadBytes(r.ReadByte());

        EnemyPuppet puppet;
        if (catalog < 0) { puppet = Find(id) as EnemyPuppet; }
        else
        {
            GameObject prefab = CoopCatalog.Load().enemies[catalog];
            if (nursery == null)
            {
                nursery = new GameObject("Co-op Nursery").transform;
                nursery.gameObject.SetActive(false);
            }
            GameObject go = Instantiate(prefab, at, Quaternion.Euler(0f, yaw, 0f), nursery); // nothing wakes up in here
            puppet = EnemyPuppet.TakeOver(go.GetComponentInChildren<EnemyEntity>(true));
            Add(id, puppet);
            go.transform.SetParent(null, true);
            if (RoguelikeManager.instance != null) { RoguelikeManager.instance.obj_Enemies.Add(go); }
        }
        if (puppet == null) { return; }
        if (traits.Length > 0) { EliteEnemy.MakeLook(puppet, traits); }
        puppet.CharacterHealthComponent.SetMaxHP(health);
        puppet.CharacterHealthComponent.SetHP(health);
        puppet.attackDamage = damage;
        puppet.staminaDamage = stamina;
    }

    // ---------- How they look, 15 times a second ----------

    private void Update()
    {
        if (!Coop.IsHost || !CoopRun.Ready || CoopSession.Players.Count < 2) { return; }

        foreach (Entry e in all) { if (e.enemy != null) { Watch(e); } }
        if (Time.unscaledTime < nextSend) { return; }
        nextSend = Time.unscaledTime + SendEvery;

        List<Entry> changed = null;
        foreach (Entry e in all)
        {
            if (e.gone) { continue; }
            if (e.enemy == null)
            {
                e.gone = true;
                int id = e.id;
                CoopNet.ToAll(CoopMsg.EnemyGone, w => w.Write((ushort)id));
                continue;
            }
            if (!e.enemy.isActiveAndEnabled) { continue; }
            Look now = e.parts.Read(e.enemy);
            if ((e.again & 1) != 0) { now.flags |= Flags.Again; }
            if (!Differs(now, e.sent) && Time.unscaledTime - e.sentAt < AtLeastEvery) { continue; }
            e.sent = now;
            e.sentAt = Time.unscaledTime;
            (changed ??= new List<Entry>()).Add(e);
        }
        if (changed == null) { return; }

        for (int first = 0; first < changed.Count;)
        {
            int count = Mathf.Min(changed.Count - first, PackSize / 39), start = first;
            CoopNet.ToAll(CoopMsg.EnemyStates, w =>
            {
                w.Write((byte)count);
                for (int i = start; i < start + count; i++) { w.Write((ushort)changed[i].id); changed[i].sent.Write(w); }
            }, false);
            first += count;
        }
    }

    // The same animation from the start again (a second hit)
    private static void Watch(Entry e)
    {
        Animator a = e.parts.Main;
        if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) { return; }
        AnimatorStateInfo info = a.GetCurrentAnimatorStateInfo(0);
        if (info.fullPathHash == e.lastState && info.normalizedTime < e.lastTime - 0.05f) { e.again++; }
        e.lastState = info.fullPathHash;
        e.lastTime = info.normalizedTime;
    }

    private static bool Differs(Look a, Look b) =>
        (a.position - b.position).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) > 1f || a.health != b.health || a.flags != b.flags || a.state != b.state ||
        a.bools != b.bools || a.controller != b.controller || a.second != b.second || Mathf.Abs(a.speed - b.speed) > 0.03f || a.mode != b.mode || Mathf.Abs(a.suspicion - b.suspicion) > 12 ||
        a.tint.r != b.tint.r || a.tint.g != b.tint.g || a.tint.b != b.tint.b;

    private static void OnStates(int from, BinaryReader r)
    {
        for (int n = r.ReadByte(); n > 0; n--)
        {
            int id = r.ReadUInt16();
            Look look = Look.Read(r);
            if (Find(id) is EnemyPuppet puppet && puppet != null) { puppet.Take(look); }
        }
    }

    // ---------- Messages ----------

    private void Awake()
    {
        CoopNet.On(CoopMsg.EnemySpawn, true, OnSpawn);
        CoopNet.On(CoopMsg.EnemyStates, true, OnStates);
        CoopNet.On(CoopMsg.EnemyGone, true, (from, r) =>
        {
            if (Find(r.ReadUInt16()) is EnemyPuppet puppet && puppet != null) { Destroy(puppet.gameObject); }
        });
        CoopNet.On(CoopMsg.EnemyHit, true, OnEnemyHit);
        CoopNet.On(CoopMsg.HitPlayer, true, OnHitPlayer);
        CoopNet.On(CoopMsg.HitAnswer, true, OnHitAnswer);
        CoopNet.On(CoopMsg.Shot, true, (from, r) => { if (Find(r.ReadUInt16()) is EnemyPuppet puppet && puppet != null) { puppet.Shoot((Shots)r.ReadByte(), r); } });
        CoopNet.On(CoopMsg.EnemyEvent, true, (from, r) => // a ward was kicked down
        {
            EnemyEntity enemy = Find(r.ReadUInt16());
            if (enemy != null && enemy.Elite != null) { enemy.Elite.BreakWard(); }
        });
        CoopNet.On(CoopMsg.Warn, true, (from, r) =>
        {
            EnemyEntity enemy = Find(r.ReadUInt16());
            if (enemy != null) { IncomingAttackIndicator.Warn(enemy.transform, r.ReadSingle()); }
        });
        CoopNet.On(CoopMsg.KillCredit, true, (from, r) => { if (PlayerPerkManager.Instance != null) { PlayerPerkManager.Instance.OnEnemyKilled(false); } });
        CoopNet.On(CoopMsg.Noise, true, (from, r) => { if (Coop.IsHost) { StealthNoise.Make(r.V3(), r.ReadSingle()); } });
        CoopNet.On(CoopMsg.Head, true, (from, r) => { EnemyEntity enemy = Find(r.ReadUInt16()); Vector3 at = r.V3(); if (enemy != null) { DropHead(enemy, at); } });
    }

    // ---------- A player hits an enemy ----------

    /// <summary>The player on this PC hit a puppet: the host's PC does it for real.</summary>
    public static void Send(EnemyEntity enemy, Blow blow, bool left = false, Vector3 point = default, float damage = 0f, bool blockable = false, bool leftHand = false,
        float knockback = 0f, DamageImpactSound sound = DamageImpactSound.None)
    {
        if (enemy == null || enemy.CoopId <= 0) { return; }
        CoopNet.ToHost(CoopMsg.EnemyHit, w =>
        {
            w.Write((ushort)enemy.CoopId); w.Write((byte)blow); w.Write((byte)((left ? 1 : 0) | (blockable ? 2 : 0) | (leftHand ? 4 : 0)));
            w.V3(point); w.Write(damage); w.Write(knockback); w.Write((byte)sound);
        });
    }

    private static void OnEnemyHit(int from, BinaryReader r)
    {
        EnemyEntity enemy = Find(r.ReadUInt16());
        Blow blow = (Blow)r.ReadByte();
        int bits = r.ReadByte();
        bool left = (bits & 1) != 0, blockable = (bits & 2) != 0, leftHand = (bits & 4) != 0;
        Vector3 point = r.V3();
        float damage = r.ReadSingle(), knockback = r.ReadSingle();
        var sound = (DamageImpactSound)r.ReadByte();
        if (!Coop.IsHost || enemy == null) { return; }

        As(from, knockback, () =>
        {
            switch (blow)
            {
                case Blow.Sword: enemy.TakeSwordHit(left, point, damage, blockable, leftHand, sound); break;
                case Blow.Spell: enemy.TakeSpellHit(left, point, damage, blockable, knockback, sound); break;
                case Blow.Kick: enemy.GotKicked(point, damage, knockback); break;
                case Blow.Stun: enemy.GotStunned(); break;
                case Blow.Execute:
                    if (enemy.IsDead || enemy.IsBeingExecuted) { break; }
                    enemy.MarkKillReported(); // whoever does it counts it
                    enemy.GotExecuted();
                    break;
                case Blow.Sneak: enemy.TakeSneakHit(damage); break;
                case Blow.KnockDown: enemy.KnockDown(damage); break;
                case Blow.Damage: enemy.TakeDamage(damage); break;
                case Blow.Spot: if (damage > 0f) { enemy.PlayerDetected(); } else { enemy.SpotPlayer(); } break;
                case Blow.Freeze: if (enemy.Stealth != null) { enemy.Stealth.Freeze(damage); } break;
                case Blow.WardKick: if (enemy.Elite != null) { enemy.Elite.OnKicked(); } break;
            }
        });
    }

    /// <summary>The host's dead enemy: who gets the kill? True = somebody else, and they have been told.</summary>
    public static bool CreditKill(int killer)
    {
        if (!Coop.IsHost || killer == CoopSession.MyId || CoopSession.Find(killer) == null) { return false; }
        CoopNet.Send(CoopMsg.KillCredit, killer);
        return true;
    }

    public static void SendWard(EnemyEntity enemy)
    {
        if (Coop.IsHost && enemy.CoopId > 0) { CoopNet.ToAll(CoopMsg.EnemyEvent, w => w.Write((ushort)enemy.CoopId)); }
    }

    // ---------- An enemy hits a player on another PC ----------

    public static void HitOther(CoopAvatar who, EnemyEntity by, Hit kind, float damage, Vector3 vector)
    {
        if (!Coop.IsHost || who == null || by == null) { return; }
        CoopNet.Send(CoopMsg.HitPlayer, who.Id, w =>
        {
            w.Write((ushort)by.CoopId); w.Write((byte)kind); w.V3(by.transform.position); w.V3(vector);
            w.Write(Vector3.Distance(who.transform.position, by.transform.position));
            w.Write(kind == Hit.Strike ? by.attackDamage : damage); w.Write(by.staminaDamage);
        });
    }

    private static void OnHitPlayer(int from, BinaryReader r)
    {
        var enemy = Find(r.ReadUInt16()) as EnemyPuppet;
        Hit kind = (Hit)r.ReadByte();
        Vector3 at = r.V3(), vector = r.V3();
        float reach = r.ReadSingle(), damage = r.ReadSingle(), stamina = r.ReadSingle();
        PlayerController player = PlayerController.instance;
        if (player == null) { return; }
        if (kind == Hit.Shove) { player.Push(vector); return; }
        if (kind == Hit.Unblockable) { player.TakeUnblockableHit(damage, vector); return; }
        if (enemy == null) { return; }
        // On a slow connection the player may have jumped out of the way already: what they see on their own screen counts
        if ((kind == Hit.Strike || kind == Hit.Grab) && Vector3.Distance(player.transform.position, at) > reach + DodgedBy)
        {
            if (kind == Hit.Grab) { enemy.Tell(Answer.Freed); }
            return;
        }
        switch (kind)
        {
            case Hit.Strike:
                enemy.attackDamage = damage;
                enemy.staminaDamage = stamina;
                player.TakeSwordHit(enemy);
                break;
            case Hit.Grab:
                BruteGrab grab = enemy.GetComponent<BruteGrab>();
                if (grab == null || !grab.HoldHere(vector)) { enemy.Tell(Answer.Freed); }
                break;
            case Hit.LetGo:
                BruteGrab holding = enemy.GetComponent<BruteGrab>();
                if (holding != null) { holding.LetGoHere(vector); }
                break;
        }
    }

    public static void SendAnswer(EnemyEntity enemy, Answer answer, bool left, float value)
    {
        if (enemy == null || enemy.CoopId <= 0) { return; }
        CoopNet.ToHost(CoopMsg.HitAnswer, w => { w.Write((ushort)enemy.CoopId); w.Write((byte)answer); w.Write(left); w.Write(value); });
    }

    private static void OnHitAnswer(int from, BinaryReader r)
    {
        EnemyEntity enemy = Find(r.ReadUInt16());
        Answer answer = (Answer)r.ReadByte();
        bool left = r.ReadBoolean();
        float value = r.ReadSingle();
        if (!Coop.IsHost || enemy == null) { return; }
        As(from, value, () =>
        {
            switch (answer)
            {
                case Answer.Parried: enemy.GotParried(left); break;
                case Answer.Landed: enemy.AttackSuccessful(); break;
                case Answer.Drained: if (enemy.Elite != null) { enemy.Elite.OnDealtDamage(value); } break;
                case Answer.ShotBack: enemy.ShotCameBack(); break;
                case Answer.Freed: BruteGrab grab = enemy.GetComponent<BruteGrab>(); if (grab != null) { grab.OtherGotFree(); } break;
            }
        });
    }

    // ---------- Shots and other things they set loose ----------

    /// <summary>Host: every PC lets its own copy fly, and each only hurts its own player.</summary>
    public static void SendShot(EnemyEntity enemy, Shots kind, Vector3 from, Vector3 way, float value = 0f, int other = 0)
    {
        if (!Coop.IsHost || enemy == null || enemy.CoopId <= 0) { return; }
        CoopNet.ToAll(CoopMsg.Shot, w =>
        {
            w.Write((ushort)enemy.CoopId); w.Write((byte)kind); w.V3(from); w.V3(way); w.Write(value); w.Write((ushort)other);
            w.Write(enemy.attackDamage); w.Write(enemy.staminaDamage);
        });
    }

    /// <summary>The red warning belongs on the screen of whoever is being attacked. True = not on this one.</summary>
    public static bool WarnOther(Transform attacker, float windup)
    {
        if (!Coop.IsHost || attacker == null) { return false; }
        EnemyEntity enemy = attacker.GetComponent<EnemyEntity>();
        CoopAvatar who = enemy != null ? Players.Avatar(enemy.Target) : null;
        if (who == null) { return false; }
        CoopNet.Send(CoopMsg.Warn, who.Id, w => { w.Write((ushort)enemy.CoopId); w.Write(windup); });
        return true;
    }

    public static void WarnEverybodyElse(EnemyEntity enemy, float windup)
    {
        if (Coop.IsHost && enemy != null) { CoopNet.ToAll(CoopMsg.Warn, w => { w.Write((ushort)enemy.CoopId); w.Write(windup); }); }
    }

    // ---------- Heads ----------

    public static void SendHead(EnemyEntity enemy, Vector3 at)
    {
        if (Coop.Online && enemy != null && enemy.CoopId > 0) { CoopNet.ToAll(CoopMsg.Head, w => { w.Write((ushort)enemy.CoopId); w.V3(at); }); }
    }

    private static void DropHead(EnemyEntity enemy, Vector3 at)
    {
        if (enemy.decapitatedHeadPrefab != null) { Instantiate(enemy.decapitatedHeadPrefab, at, UnityEngine.Random.rotation); }
    }
}

/// <summary>
/// What an enemy's own script holds (its animator, picture, look for every level of health, what it shoots), found by
/// the names of its fields: every enemy has its own script, and this works for all of them, also for new ones.
/// </summary>
public class EnemyParts
{
    public readonly Animator Main;
    public readonly SpriteRenderer Picture;
    public readonly FaceToCamera Facing;
    public readonly Collider Body;
    public readonly List<RuntimeAnimatorController> Looks = new List<RuntimeAnimatorController>();
    public readonly Dictionary<string, object> Own = new Dictionary<string, object>();
    public readonly UnityEngine.UI.Slider Second;
    private readonly UnityEngine.UI.Slider bar;
    private readonly Color plain = Color.white;
    private readonly List<int> bools = new List<int>();
    private RuntimeAnimatorController boolsOf;

    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public EnemyParts(EnemyEntity enemy)
    {
        for (Type t = enemy.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
        {
            foreach (FieldInfo f in t.GetFields(Fields))
            {
                if (!Own.ContainsKey(f.Name)) { Own[f.Name] = f.GetValue(enemy); }
            }
        }
        Facing = Get<FaceToCamera>("faceToCamera");
        Main = Get<Animator>("anim");
        if (Main == null) { Main = enemy.GetComponentInChildren<Animator>(true); }
        Picture = Get<SpriteRenderer>("sprRndr");
        if (Picture == null && Main != null) { Picture = Main.GetComponent<SpriteRenderer>(); }
        if (Picture == null) { Picture = enemy.GetComponentInChildren<SpriteRenderer>(true); }
        Body = Get<Collider>("capsuleCol");
        if (Body == null) { Body = enemy.GetComponent<Collider>(); }
        bar = Get<UnityEngine.UI.Slider>("slider_HP");
        foreach (object o in Own.Values) { if (o is UnityEngine.UI.Slider s && s != null && s != bar) { Second = s; break; } }
        if (Picture != null) { plain = Picture.color; }

        // Every look it can have, in the same order everywhere
        var names = new List<string>(Own.Keys);
        names.Sort(string.CompareOrdinal);
        if (Main != null && Main.runtimeAnimatorController != null) { Looks.Add(Main.runtimeAnimatorController); }
        foreach (string name in names) { if (Own[name] is RuntimeAnimatorController c && c != null && !Looks.Contains(c)) { Looks.Add(c); } }
        if (Facing != null && Facing.animController_Front != null && !Looks.Contains(Facing.animController_Front)) { Looks.Add(Facing.animController_Front); }
    }

    public T Get<T>(string name) where T : class => Own.TryGetValue(name, out object o) ? o as T : null;
    public float Number(string name, float otherwise) => Own.TryGetValue(name, out object o) && o is float f ? f : otherwise;

    /// <summary>The bool parameters of the animator, in order.</summary>
    public List<int> Bools()
    {
        RuntimeAnimatorController c = Main != null ? Main.runtimeAnimatorController : null;
        if (c == boolsOf || c == null) { return bools; }
        boolsOf = c;
        bools.Clear();
        foreach (AnimatorControllerParameter p in Main.parameters) { if (p.type == AnimatorControllerParameterType.Bool && bools.Count < 32) { bools.Add(p.nameHash); } }
        return bools;
    }

    public CoopEnemies.Look Read(EnemyEntity enemy)
    {
        HealthComponent hp = enemy.CharacterHealthComponent;
        var l = new CoopEnemies.Look
        {
            position = enemy.transform.position,
            yaw = enemy.transform.eulerAngles.y,
            health = (ushort)(Mathf.Clamp01(hp.CurrentHP / Mathf.Max(1f, hp.MaxHP)) * 65535f),
            controller = 255,
            second = Second != null ? (byte)Mathf.RoundToInt(Second.normalizedValue * 255f) : (byte)0,
            tint = new Color32(255, 255, 255, 255),
        };
        CoopEnemies.Flags f = 0;
        if (enemy.IsPlayerDetected) { f |= CoopEnemies.Flags.Detected; }
        if (enemy.isStunned) { f |= CoopEnemies.Flags.Stunned; }
        if (enemy.IsDead) { f |= CoopEnemies.Flags.Dead; }
        if (enemy.IsBeingExecuted) { f |= CoopEnemies.Flags.Executed; }
        if (enemy.IsIdle) { f |= CoopEnemies.Flags.Idle; }
        if (enemy.IsTraversingLink) { f |= CoopEnemies.Flags.OnLink; }
        if (Facing != null && Facing.isFaceYAxis) { f |= CoopEnemies.Flags.FaceUp; }
        if (Facing != null && Facing.IsMirrored) { f |= CoopEnemies.Flags.Mirrored; }
        if (bar != null && bar.gameObject.activeSelf) { f |= CoopEnemies.Flags.Bar; }
        if (Picture != null && Picture.color != plain) { f |= CoopEnemies.Flags.Tinted; l.tint = Picture.color; }
        if (enemy.Stealth != null)
        {
            f |= CoopEnemies.Flags.Stealth;
            l.mode = (byte)enemy.Stealth.CurrentMode;
            l.suspicion = (byte)(Mathf.Clamp01(enemy.Stealth.Suspicion) * 255f);
            if (enemy.Stealth.IsSpottedShown) { f |= CoopEnemies.Flags.Spotted; }
        }
        l.flags = f;

        if (Main != null && Main.isActiveAndEnabled && Main.runtimeAnimatorController != null)
        {
            AnimatorStateInfo info = Main.IsInTransition(0) ? Main.GetNextAnimatorStateInfo(0) : Main.GetCurrentAnimatorStateInfo(0);
            l.state = info.fullPathHash;
            l.time = info.loop ? Mathf.Repeat(info.normalizedTime, 1f) : Mathf.Min(info.normalizedTime, 1f);
            l.speed = Main.speed;
            List<int> list = Bools();
            for (int i = 0; i < list.Count; i++) { if (Main.GetBool(list[i])) { l.bools |= 1u << i; } }
            int look = Looks.IndexOf(Main.runtimeAnimatorController);
            if (look >= 0) { l.controller = (byte)look; }
        }
        return l;
    }
}
