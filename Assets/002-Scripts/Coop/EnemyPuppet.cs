using System;
using System.IO;
using System.Reflection;
using UnityEngine;

/// <summary>
/// An enemy as the other PCs show it: the same prefab without its brain. It moves and looks like the real one on the
/// host's PC. Everything that is done to it is sent there. (To the rest of the game it is an EnemyEntity like any other.)
/// </summary>
public class EnemyPuppet : EnemyEntity
{
    public EnemyParts Parts { get; private set; }

    private const float Delay = 0.1f;
    private const float SnapDistance = 3f;

    private struct Point { public float time; public Vector3 position; public float yaw; }
    private readonly Point[] points = new Point[12];
    private int count;

    private CoopEnemies.Look look;
    private bool seen, idle, onLink, barShown;
    private Animator[] animators = Array.Empty<Animator>();
    private Color plain = Color.white;

    // While its shot hits the player on this PC
    private bool shooting, parried, landed;
    private FireLine fire;
    private float firePoured;

    // ---------- Taking over ----------

    /// <summary>Swaps an enemy's own script for this one. Do it before it has started (its object is switched off).</summary>
    public static EnemyPuppet TakeOver(EnemyEntity original)
    {
        GameObject go = original.gameObject;
        var parts = new EnemyParts(original);
        foreach (EnemyStealth s in go.GetComponents<EnemyStealth>()) { DestroyImmediate(s); }
        var puppet = go.AddComponent<EnemyPuppet>();

        // What every enemy has: health, damage, eyes, blood...
        foreach (Type t in new[] { typeof(CharacterEntity), typeof(EnemyEntity) })
        {
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (!f.IsInitOnly) { f.SetValue(puppet, f.GetValue(original)); }
            }
        }
        puppet.Parts = parts;
        if (BossRoomTrigger.IsBossOf(original, out BossRoomTrigger room)) { room.ReplaceBoss(puppet); }
        DestroyImmediate(original);
        return puppet;
    }

    protected new void OnEnable() { }  // no walking on its own
    private void OnDisable() { if (fire != null) { fire.Dry(); } }

    protected override void Awake()
    {
        if (agent != null) { agent.enabled = false; }
        playerLayer |= 1 << Coop.AvatarLayer;
    }

    protected override void Start()
    {
        if (PlayerController.instance != null) { playerTransform = PlayerController.instance.transform; }
        if (agent != null) { agent.enabled = false; }
        if (faceToCamera != null) { faceToCamera.isFaceYAxis = false; }
        if (goreSprite_34HP != null && goreSprite_67HP != null)
        {
            goreSprite_34HP.enabled = goreSprite_67HP.enabled = false;
            FaceToCamera.KeepOnTop(goreSprite_67HP, 1);
            FaceToCamera.KeepOnTop(goreSprite_34HP, 2);
        }
        if (slider_HP != null) { slider_HP.minValue = 0; }
        animators = GetComponentsInChildren<Animator>(true);
        if (Parts.Picture != null) { plain = Parts.Picture.color; }
        if (!seen) { CharacterHealthComponent.SetHP(CharacterHealthComponent.MaxHP); }
    }

    // ---------- Following the real one ----------

    public void Take(CoopEnemies.Look l)
    {
        if (count > 0 && Vector3.Distance(points[count - 1].position, l.position) > SnapDistance) { count = 0; }
        if (count == points.Length) { Array.Copy(points, 1, points, 0, --count); }
        if (count > 0 && Time.unscaledTime - points[count - 1].time > 0.25f) // it stood still, nothing was sent: it starts moving now, not back then
        {
            points[count - 1].time = Time.unscaledTime - 0.07f;
        }
        points[count++] = new Point { time = Time.unscaledTime, position = l.position, yaw = l.yaw };
        bool first = !seen;
        seen = true;

        CoopEnemies.Flags f = l.flags;
        bool wasDead = isDied;
        isPlayerDetected = (f & CoopEnemies.Flags.Detected) != 0;
        isStunned = (f & CoopEnemies.Flags.Stunned) != 0;
        isDied = (f & CoopEnemies.Flags.Dead) != 0;
        idle = (f & CoopEnemies.Flags.Idle) != 0;
        onLink = (f & CoopEnemies.Flags.OnLink) != 0;
        barShown = (f & CoopEnemies.Flags.Bar) != 0;
        if ((f & CoopEnemies.Flags.Executed) != 0) { LockDeathAnimSpeed(); }
        if (faceToCamera != null)
        {
            faceToCamera.isFaceYAxis = (f & CoopEnemies.Flags.FaceUp) != 0;
            faceToCamera.Mirrored = (f & CoopEnemies.Flags.Mirrored) != 0;
        }
        HealthComponent hp = CharacterHealthComponent;
        hp.SetHP(isDied ? 0f : Mathf.Max(l.health > 0 ? 0.01f : 0f, hp.MaxHP * l.health / 65535f));
        if (isDied && !wasDead && Parts.Body != null) { Parts.Body.enabled = false; }
        if (slider_HP != null && slider_HP.gameObject.activeSelf != barShown) { slider_HP.gameObject.SetActive(barShown); }
        if (Parts.Second != null) { Parts.Second.normalizedValue = l.second / 255f; }
        if (Parts.Picture != null) { Parts.Picture.color = (f & CoopEnemies.Flags.Tinted) != 0 ? (Color)l.tint : plain; }

        if ((f & CoopEnemies.Flags.Stealth) != 0)
        {
            if (Stealth == null) { Stealth = gameObject.AddComponent<EnemyStealth>(); Stealth.Setup(this, agent); }
            Stealth.ShowOnly((EnemyStealth.Mode)l.mode, l.suspicion / 255f, (f & CoopEnemies.Flags.Spotted) != 0);
        }

        ShowAnimation(l, first);
        look = l;
    }

    private void ShowAnimation(CoopEnemies.Look l, bool first)
    {
        Animator main = Parts.Main;
        if (main == null || !main.isActiveAndEnabled) { return; }
        if (l.controller < Parts.Looks.Count && main.runtimeAnimatorController != Parts.Looks[l.controller])
        {
            main.runtimeAnimatorController = Parts.Looks[l.controller];
            first = true;
        }
        if (l.state == 0 || main.runtimeAnimatorController == null) { return; }

        System.Collections.Generic.List<int> bools = Parts.Bools();
        bool again = !first && ((l.flags ^ look.flags) & CoopEnemies.Flags.Again) != 0;
        foreach (Animator a in animators.Length > 0 ? animators : new[] { main })
        {
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null || !a.HasState(0, l.state)) { continue; }
            if (a == main || a == animGore34 || a == animGore67) { for (int i = 0; i < bools.Count; i++) { a.SetBool(bools[i], (l.bools & (1u << i)) != 0); } }
            a.speed = l.speed;
            AnimatorStateInfo info = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
            bool other = info.fullPathHash != l.state;
            if (!other && !again && !first)
            {
                float mine = info.loop ? Mathf.Repeat(info.normalizedTime, 1f) : Mathf.Min(1f, info.normalizedTime);
                float off = Mathf.Abs(mine - l.time);
                if (info.loop) { off = Mathf.Min(off, 1f - off); }
                if (off * Mathf.Max(0.1f, info.length) < 0.2f) { continue; } // near enough
            }
            a.Play(l.state, 0, l.time);
        }
    }

    protected override void Update()
    {
        if (count > 0) { Follow(); }
        HandleGoreSprite();
        if (Stealth != null) { Stealth.UpdateSign(); }
        if (slider_HP != null)
        {
            slider_HP.maxValue = CharacterHealthComponent.MaxHP;
            slider_HP.value = CharacterHealthComponent.CurrentHP;
        }
        if (fire != null && firePoured < 1f) { firePoured += Time.deltaTime / 0.5f; fire.Pour(firePoured); }
    }

    protected override void LateUpdate() { }

    private void Follow()
    {
        float at = Time.unscaledTime - Delay;
        while (count > 2 && points[1].time <= at) { Array.Copy(points, 1, points, 0, --count); }
        Point a = points[0], b = count > 1 ? points[1] : a;
        float t = b.time > a.time ? Mathf.Clamp01((at - a.time) / (b.time - a.time)) : 1f;
        transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, t), Quaternion.Euler(0f, Mathf.LerpAngle(a.yaw, b.yaw, t), 0f));
    }

    // ---------- What the player on this PC does to it ----------

    public override bool IsIdle => idle;
    public override bool IsTraversingLink => onLink;

    public override void TakeSwordHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, bool isLeftHand, DamageImpactSound sound) =>
        CoopEnemies.Send(this, CoopEnemies.Blow.Sword, isLeft, hitPoint, damageValue, isBlockable, isLeftHand, CoopEnemies.WeaponKnockback(isLeftHand), sound);

    public override void TakeSpellHit(bool isLeft, Vector3 hitPoint, float damageValue, bool isBlockable, float knockBackValue, DamageImpactSound sound) =>
        CoopEnemies.Send(this, CoopEnemies.Blow.Spell, isLeft, hitPoint, damageValue, isBlockable, false, knockBackValue, sound);

    public override void GotKicked(Vector3 hitPoint, float damageValue, float knockBackValue) =>
        CoopEnemies.Send(this, CoopEnemies.Blow.Kick, false, hitPoint, damageValue, false, false, knockBackValue);

    public override void GotStunned() => CoopEnemies.Send(this, CoopEnemies.Blow.Stun);
    public override void GotExecuted() => CoopEnemies.Send(this, CoopEnemies.Blow.Execute);
    public override void TakeSneakHit(float weaponDamage) => CoopEnemies.Send(this, CoopEnemies.Blow.Sneak, damage: weaponDamage);
    public override void KnockDown(float duration) => CoopEnemies.Send(this, CoopEnemies.Blow.KnockDown, damage: duration);
    public override void TakeDamage(float damage) => CoopEnemies.Send(this, CoopEnemies.Blow.Damage, damage: damage);
    public override void PlayerDetected() => CoopEnemies.Send(this, CoopEnemies.Blow.Spot, damage: 1f); // for sure, not only seen
    public override void SpotPlayer() => CoopEnemies.Send(this, CoopEnemies.Blow.Spot);
    public override bool LoseTrail() => false;
    public override void MarkKillReported() { }
    public override void Die() { }

    // ---------- What it does to the player on this PC ----------

    public void Tell(CoopEnemies.Answer answer, bool left = false, float value = 0f) => CoopEnemies.SendAnswer(this, answer, left, value);

    public override void GotParried(bool isLeftHand)
    {
        parried = true;
        if (!shooting) { Tell(CoopEnemies.Answer.Parried, isLeftHand, CoopEnemies.WeaponKnockback(isLeftHand)); }
    }

    public override void AttackSuccessful()
    {
        landed = true;
        if (!shooting) { Tell(CoopEnemies.Answer.Landed); }
    }

    public override bool ShotHit(PlayerController player, Vector3 direction)
    {
        bool wave = Parts.Own.ContainsKey("shoutPush");
        float before = player.CharacterHealthComponent.CurrentHP;
        parried = landed = false;
        shooting = !wave; // a parried bolt or bottle doesn't bother the shooter, it flies back at him
        player.TakeSwordHit(this);
        shooting = false;
        if (wave && landed)
        {
            float push = Parts.Number("shoutPush", 6f);
            player.Push(direction.normalized * (player.CharacterHealthComponent.CurrentHP < before ? push : push * 0.5f));
        }
        return parried;
    }

    public override void ShotCameBack() => Tell(CoopEnemies.Answer.ShotBack);

    /// <summary>The real one shot, poured, rang or slammed.</summary>
    public void Shoot(CoopEnemies.Shots kind, BinaryReader r)
    {
        Vector3 from = r.V3(), way = r.V3();
        float value = r.ReadSingle();
        int other = r.ReadUInt16();
        attackDamage = r.ReadSingle();
        staminaDamage = r.ReadSingle();
        switch (kind)
        {
            case CoopEnemies.Shots.Arrow:
                if (!(Parts.Get<GameObject>("arrowPrefab") is GameObject arrowPrefab) || arrowPrefab == null) { return; }
                ArrowProjectile arrow = Instantiate(arrowPrefab, from, Quaternion.LookRotation(way)).GetComponent<ArrowProjectile>();
                if (arrow != null) { arrow.damage = attackDamage; arrow.staminaDamage = staminaDamage; }
                break;
            case CoopEnemies.Shots.Bolt:
                CrossbowBolt bolt = Parts.Get<CrossbowBolt>("boltPrefab");
                if (bolt != null) { Instantiate(bolt, from, Quaternion.LookRotation(way)).Launch(this, playerLayer); }
                break;
            case CoopEnemies.Shots.Bottle:
                PoisonBottle bottle = Parts.Get<PoisonBottle>("bottlePrefab");
                if (bottle != null) { Instantiate(bottle, from, Quaternion.identity).Launch(this, way, playerLayer, value); } // way = where to
                break;
            case CoopEnemies.Shots.Wave:
                ShoutWave wave = Parts.Get<ShoutWave>("shoutWavePrefab");
                if (wave != null) { Instantiate(wave, from, Quaternion.LookRotation(way)).Launch(this, playerLayer, obstacleLayer, value); }
                break;
            case CoopEnemies.Shots.FirePlace:
                FireLine line = Parts.Get<FireLine>("firePrefab");
                if (line == null) { return; }
                fire = Instantiate(line, from, Quaternion.identity);
                fire.Place(from, way, value);
                firePoured = 0f;
                break;
            case CoopEnemies.Shots.FireLight:
                if (fire != null) { fire.Ignite(value); }
                if (SoundManager.instance != null) { using (CoopFx.OnEveryPC) { SoundManager.instance.FireSound_Impact(transform.position); } }
                fire = null;
                break;
            case CoopEnemies.Shots.FireDry:
                if (fire != null) { fire.Dry(); }
                fire = null;
                break;
            case CoopEnemies.Shots.SlamRing:
                CastleLordPhases lord = GetComponent<CastleLordPhases>();
                if (lord != null) { lord.PlayRing(from); }
                break;
            case CoopEnemies.Shots.BellPulse:
                BellBlessing.Pulse(Parts.Get<SpriteRenderer>("ringPrefab"), from, value);
                break;
            case CoopEnemies.Shots.Bless:
                EnemyEntity blessed = CoopEnemies.Find(other);
                if (blessed != null) { BellBlessing.GiveLook(blessed, value, Parts.Get<SpriteRenderer>("ringPrefab")); }
                break;
        }
    }
}
