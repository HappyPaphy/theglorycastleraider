using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// A way between a high spot (Start) and the floor below (End) for enemies.
///   Down (Start -> End): Jump = they leap off the edge, Ladder = they slide down the ladder.
///     Open while the player is lower than Start (by Min Height Difference) and not climbing.
///   Up (End -> Start, if Allow Up): Jump = they leap up onto the top, Ladder = they climb up the ladder.
///     Open while the player is up on the top level (feet within Up Level Tolerance of Start) and not climbing.
/// Otherwise enemies wait at the edge / the foot of the ladder.
/// At runtime it adds NavMeshLinks for every NavMesh agent type in the level (Humanoid, Large, ...).
/// Place Start a little behind the edge on the top and End on the floor below, clear of walls.
/// </summary>
public class EnemyDropLink : MonoBehaviour
{
    public enum DropKind { Jump, Ladder }

    public DropKind kind = DropKind.Jump;
    [Tooltip("Up-high end (on the walkable top, a little back from the edge).")]
    public Transform start;
    [Tooltip("Down-low end (on the floor below).")]
    public Transform end;
    [Tooltip("How wide the spot is (metres) - enemies can use any point along it.")]
    public float width = 1.2f;
    [Tooltip("Down: the player's feet must be at least this much lower than Start.")]
    public float minHeightDifference = 1.0f;
    [Tooltip("Can enemies also come UP this way (jump up / climb the ladder) when the player is on top?")]
    public bool allowUp = true;
    [Tooltip("Up: the player's feet must be no more than this below Start (i.e. standing on the top level).")]
    public float upLevelTolerance = 0.6f;
    [Tooltip("Ladder: the ladder itself (enemies slide down / climb up along it). Optional.")]
    public Ladder ladder;

    private static readonly List<EnemyDropLink> all = new List<EnemyDropLink>();
    public static IReadOnlyList<EnemyDropLink> All => all;

    private readonly List<NavMeshLink> downLinks = new List<NavMeshLink>();
    private readonly List<NavMeshLink> upLinks = new List<NavMeshLink>();
    private bool downOpen = true, upOpen = true;

    /// <summary>Can enemies come down right now?</summary>
    public bool IsOpen => downOpen;
    /// <summary>Can enemies go up right now?</summary>
    public bool IsUpOpen => upOpen && allowUp;

    private void OnEnable()
    {
        if (!all.Contains(this)) { all.Add(this); }
        if (RoguelikeManager.IsDungeonReady) { BuildLinks(); }
        RoguelikeManager.OnDungeonReady += BuildLinks;
    }

    private void OnDisable()
    {
        all.Remove(this);
        RoguelikeManager.OnDungeonReady -= BuildLinks;
    }

    private void BuildLinks()
    {
        if (start == null || end == null) { return; }
        var types = new HashSet<int>();
        foreach (NavMeshSurface s in NavMeshSurface.activeSurfaces) { if (s != null) { types.Add(s.agentTypeID); } }
        if (types.Count == 0) { types.Add(0); }

        foreach (int id in types)
        {
            // The NavMesh stops short of every edge by the agent's radius, so an end placed right at the edge
            // wouldn't connect: move each end onto the NavMesh (top: back from the edge, bottom: away from the wall)
            Vector3 hiW = SnapEnd(start.position, end.position, id), loW = SnapEnd(end.position, start.position, id);
            Vector3 hi = transform.InverseTransformPoint(hiW), lo = transform.InverseTransformPoint(loW);
            Setup(downLinks, id, hi, lo, downOpen);
            if (allowUp) { Setup(upLinks, id, lo, hi, upOpen); }
        }
    }

    /// <summary>
    /// The nearest point on agent type's NavMesh to this end, at the same level (not the floor below / a roof
    /// above), searching first straight around it and then further away from the other end (up to 1.5 m).
    /// </summary>
    public static Vector3 SnapEnd(Vector3 p, Vector3 other, int agentTypeID)
    {
        var filter = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = agentTypeID, areaMask = UnityEngine.AI.NavMesh.AllAreas };
        Vector3 away = p - other; away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.zero;
        for (float d = 0f; d <= 1.5f; d += 0.1f)
        {
            Vector3 q = p + away * d;
            if (UnityEngine.AI.NavMesh.SamplePosition(q, out UnityEngine.AI.NavMeshHit hit, 0.35f, filter) && Mathf.Abs(hit.position.y - p.y) < 0.6f)
            {
                return hit.position;
            }
        }
        return p;
    }

    private void Setup(List<NavMeshLink> list, int id, Vector3 from, Vector3 to, bool active)
    {
        NavMeshLink link = list.Find(l => l != null && l.agentTypeID == id);
        if (link == null)
        {
            link = gameObject.AddComponent<NavMeshLink>();
            list.Add(link);
        }
        link.agentTypeID = id;
        link.bidirectional = false;
        link.width = width;
        link.autoUpdate = false;
        link.startPoint = from;
        link.endPoint = to;
        link.activated = active;
        link.UpdateLink();
    }

    private void Update()
    {
        bool climbing, valid = PlayerFeet(out float feet, out climbing);
        bool down = valid && !climbing && feet < start.position.y - minHeightDifference;
        bool up = valid && !climbing && feet > start.position.y - upLevelTolerance;
        if (Coop.Online && start != null) // a way down or up for whoever they are after
        {
            foreach (Transform who in Players.Living)
            {
                Collider body = Players.IsLocal(who) ? null : Players.Body(who);
                if (body == null) { continue; }
                down |= body.bounds.min.y < start.position.y - minHeightDifference;
                up |= body.bounds.min.y > start.position.y - upLevelTolerance;
            }
        }
        if (down != downOpen) { downOpen = down; foreach (NavMeshLink l in downLinks) { if (l != null) { l.activated = down; } } }
        if (up != upOpen) { upOpen = up; foreach (NavMeshLink l in upLinks) { if (l != null) { l.activated = up; } } }
    }

    private bool PlayerFeet(out float feet, out bool climbing)
    {
        feet = 0f; climbing = false;
        PlayerController p = PlayerController.instance;
        if (p == null || start == null) { return false; }
        climbing = p.IsClimbing;
        CharacterController cc = p.GetComponent<CharacterController>();
        feet = cc != null && cc.enabled ? cc.bounds.min.y : p.transform.position.y - 1f;
        return true;
    }

    /// <summary>The link that owns this NavMesh link (null if it isn't one); up = it's the way up.</summary>
    public static EnemyDropLink FromOwner(Object owner, out bool up)
    {
        up = false;
        NavMeshLink nl = owner as NavMeshLink;
        if (nl == null) { return null; }
        EnemyDropLink d = nl.GetComponent<EnemyDropLink>();
        if (d != null) { up = d.upLinks.Contains(nl); }
        return d;
    }

    private void OnDrawGizmos()
    {
        if (start == null || end == null) { return; }
        Gizmos.color = kind == DropKind.Jump ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.6f, 0.2f);
        Vector3 a = start.position, b = end.position;
        Vector3 prev = a;
        for (int i = 1; i <= 12; i++)
        {
            float t = i / 12f;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.up * (kind == DropKind.Jump ? Mathf.Sin(t * Mathf.PI) * 0.6f : 0f);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
        Gizmos.DrawWireSphere(a, 0.15f);
        Gizmos.DrawSphere(b, 0.15f);
        if (allowUp) { Gizmos.DrawLine(b, b + Vector3.up * 0.5f); } // little post at the bottom = it goes up too
    }
}
