using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everybody on this floor, for the enemies: the player on this PC and the others (CoopAvatar).
/// Playing alone there is only PlayerController.instance, and everything works as it always did.
/// </summary>
public static class Players
{
    private static readonly List<Transform> living = new List<Transform>();
    private static int livingFrame = -1;

    public static bool IsLocal(Transform who) => who != null && PlayerController.instance != null && who == PlayerController.instance.transform;

    public static CoopAvatar Avatar(Transform who) => who != null && Coop.Online && who.TryGetComponent(out CoopAvatar a) ? a : null;

    /// <summary>Dead, down, or gone.</summary>
    public static bool IsDown(Transform who)
    {
        if (who == null) { return true; }
        CoopAvatar other = Avatar(who);
        if (other != null) { return other.IsDown; }
        PlayerController p = PlayerController.instance;
        return p == null || p.CharacterHealthComponent.CurrentHP <= 0f;
    }

    public static bool IsDown(int id)
    {
        if (id == CoopSession.MyId) { return PlayerController.instance == null || PlayerController.instance.CharacterHealthComponent.CurrentHP <= 0f; }
        CoopAvatar a = CoopPlayers.Avatar(id);
        return a == null || a.IsDown;
    }

    public static Vector3 PositionOf(int id)
    {
        Transform t = TransformOf(id);
        return t != null ? t.position : Vector3.zero;
    }

    public static Transform TransformOf(int id)
    {
        if (id == CoopSession.MyId) { return PlayerController.instance != null ? PlayerController.instance.transform : null; }
        CoopAvatar a = CoopPlayers.Avatar(id);
        return a != null ? a.transform : null;
    }

    public static int IdOf(Transform who)
    {
        CoopAvatar a = Avatar(who);
        return a != null ? a.Id : CoopSession.MyId;
    }

    /// <summary>Everybody who is on their feet. Don't keep the list.</summary>
    public static List<Transform> Living
    {
        get
        {
            if (livingFrame == Time.frameCount) { return living; }
            livingFrame = Time.frameCount;
            living.Clear();
            PlayerController p = PlayerController.instance;
            if (p != null && p.CharacterHealthComponent != null && p.CharacterHealthComponent.CurrentHP > 0f) { living.Add(p.transform); }
            if (Coop.Online) { foreach (CoopAvatar a in CoopPlayers.Avatars) { if (a != null && !a.IsDown && a.IsHere) { living.Add(a.transform); } } }
            return living;
        }
    }

    /// <summary>The nearest one on their feet (null = nobody).</summary>
    public static Transform Nearest(Vector3 to)
    {
        Transform best = null;
        float least = float.MaxValue;
        foreach (Transform t in Living)
        {
            float d = (t.position - to).sqrMagnitude;
            if (d < least) { least = d; best = t; }
        }
        return best;
    }

    public static Collider Body(Transform who)
    {
        CoopAvatar a = Avatar(who);
        if (a != null) { return a.Body; }
        return who != null ? who.GetComponent<CharacterController>() : null;
    }

    public static Vector3 HeadPoint(Transform who)
    {
        CoopAvatar a = Avatar(who);
        if (a != null) { return a.HeadPoint; }
        PlayerController p = PlayerController.instance;
        return p != null ? p.HeadPoint : who.position;
    }

    public static bool IsSneaking(Transform who)
    {
        CoopAvatar a = Avatar(who);
        if (a != null) { return a.IsSneaking; }
        return PlayerController.instance != null && PlayerController.instance.IsSneaking;
    }

    // ---------- Enemy hits (on the PC that runs the enemies) ----------

    /// <summary>An enemy's weapon reached this body. Another player's own PC decides whether it was blocked or parried.</summary>
    /// <returns>false when it isn't a player</returns>
    public static bool Strike(Component body, EnemyEntity enemy)
    {
        if (body == null) { return false; }
        CoopAvatar other = Coop.Online ? body.GetComponentInParent<CoopAvatar>() : null;
        if (other != null) { CoopEnemies.HitOther(other, enemy, CoopEnemies.Hit.Strike, 0f, enemy.transform.position); return true; }
        PlayerController p = body.GetComponentInParent<PlayerController>();
        if (p == null) { return false; }
        p.TakeSwordHit(enemy);
        return true;
    }

    /// <summary>The same for a swing that reached several bodies: it hits the one the enemy is after, else the first who is on their feet.</summary>
    public static bool Strike(Collider[] bodies, EnemyEntity enemy)
    {
        Collider first = null;
        foreach (Collider c in bodies)
        {
            if (c == null) { continue; }
            CoopAvatar other = Coop.Online ? c.GetComponentInParent<CoopAvatar>() : null;
            Transform who = other != null ? other.transform : c.GetComponentInParent<PlayerController>() is PlayerController p && p != null ? p.transform : null;
            if (who == null || Coop.Online && IsDown(who)) { continue; }
            if (who == enemy.Target) { first = c; break; }
            if (first == null) { first = c; }
        }
        return first != null && Strike(first, enemy);
    }

    /// <summary>Shoves a player away for a moment.</summary>
    public static void Shove(Transform who, EnemyEntity enemy, Vector3 push)
    {
        CoopAvatar other = Avatar(who);
        if (other != null) { CoopEnemies.HitOther(other, enemy, CoopEnemies.Hit.Shove, 0f, push); }
        else if (PlayerController.instance != null) { PlayerController.instance.Push(push); }
    }
}
