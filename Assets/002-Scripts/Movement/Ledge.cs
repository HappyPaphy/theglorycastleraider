using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A grabbable ledge. The object sits ON the edge: its position is the middle of the edge line, the edge runs along
/// its red arrow (right, Width long), and its blue arrow (forward) points OUT, to the side the player hangs on.
/// The walkable top is behind it (-forward). Grab: face the ledge, move toward it and press Jump (from the ground
/// below or mid-jump). Hanging: hold still, left / right shuffles along, Jump + forward climbs up, back drops.
/// </summary>
public class Ledge : MonoBehaviour
{
    public enum LedgeType
    {
        [Tooltip("Grab it and hang on: shuffle left / right, Jump + forward climbs up, back drops.")]
        Hold,
        [Tooltip("Can't be held: grabbing it climbs straight up onto the top.")]
        AutoClimb,
    }

    [Tooltip("Hold = hang on the edge.  Auto Climb = no hanging, the player climbs straight up.")]
    public LedgeType type = LedgeType.Hold;
    [Tooltip("Length of the grabbable edge (metres), centred on this object.")]
    public float width = 2f;
    [Tooltip("How far the player can be from the edge (sideways in front of it) to grab it.")]
    public float grabDistance = 1.0f;
    [Tooltip("Lowest / highest the edge can be above the player's feet to grab it (metres).")]
    public float minGrabHeight = 1.2f;
    public float maxGrabHeight = 3.2f;
    [Tooltip("How far onto the top the player stands after climbing up (metres behind the edge).")]
    public float climbOnDepth = 0.7f;

    private static readonly List<Ledge> all = new List<Ledge>();
    public static IReadOnlyList<Ledge> All => all;

    public Vector3 Out { get { Vector3 f = transform.forward; f.y = 0f; return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward; } }
    public Vector3 Along { get { Vector3 r = transform.right; r.y = 0f; return r.sqrMagnitude > 0.001f ? r.normalized : Vector3.right; } }
    public float EdgeY => transform.position.y;

    /// <summary>Closest point on the edge line (kept a little inside the ends).</summary>
    public Vector3 ClosestEdgePoint(Vector3 p)
    {
        float half = Mathf.Max(0f, width * 0.5f - 0.3f);
        float t = Mathf.Clamp(Vector3.Dot(p - transform.position, Along), -half, half);
        return transform.position + Along * t;
    }

    /// <summary>Where the player stands after climbing up.</summary>
    public Vector3 TopPoint(Vector3 edgePoint) => edgePoint - Out * climbOnDepth;

    private void OnEnable() { if (!all.Contains(this)) { all.Add(this); } }
    private void OnDisable() { all.Remove(this); }

    private void OnDrawGizmos()
    {
        Vector3 a = transform.position - Along * width * 0.5f, b = transform.position + Along * width * 0.5f;
        Color c = type == LedgeType.AutoClimb ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.7f, 0.2f); // cyan = auto climb, orange = hold
        Gizmos.color = c;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawRay(transform.position, Out * 0.6f);
        Gizmos.color = new Color(c.r, c.g, c.b, 0.4f);
        Gizmos.DrawLine(transform.position, TopPoint(transform.position));
    }
}
