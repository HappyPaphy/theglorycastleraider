using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A climbable ladder. The object's position is the bottom of the ladder, +Y is up, and its blue arrow (forward)
/// points to the side the player climbs from. Grab it: face it, move toward it and press Jump.
/// On it: forward / back climbs up and down (stop anywhere), Jump hops off backwards, reaching the top climbs
/// over onto Top Exit (if set), going down onto the ground lets go.
/// </summary>
public class Ladder : MonoBehaviour
{
    [Tooltip("Climbable height from this object's position (metres).")]
    public float height = 3f;
    [Tooltip("Where the player stands after climbing off the top (on the floor above). Empty = no climb-off at the top.")]
    public Transform topExit;
    [Tooltip("How far in front of the ladder the player can be to grab it (metres).")]
    public float grabDistance = 1.1f;
    [Tooltip("Distance kept between the player's centre and the ladder while climbing.")]
    public float standOff = 0.5f;

    private static readonly List<Ladder> all = new List<Ladder>();
    public static IReadOnlyList<Ladder> All => all;

    public Vector3 Bottom => transform.position;
    public Vector3 Top => transform.position + Vector3.up * height;
    /// <summary>The side the player climbs from (flat).</summary>
    public Vector3 Out { get { Vector3 f = transform.forward; f.y = 0f; return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward; } }

    /// <summary>Where the player's feet go at a given height on this ladder.</summary>
    public Vector3 ClimbPoint(float y) => new Vector3(Bottom.x, y, Bottom.z) + Out * standOff;

    private void OnEnable() { if (!all.Contains(this)) { all.Add(this); } }
    private void OnDisable() { all.Remove(this); }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.9f, 1f);
        Gizmos.DrawLine(Bottom, Top);
        Gizmos.DrawLine(Bottom + Out * standOff, Top + Out * standOff);
        Gizmos.DrawRay(Bottom + Vector3.up * height * 0.5f, Out * 0.6f);
        if (topExit != null) { Gizmos.DrawWireSphere(topExit.position, 0.25f); Gizmos.DrawLine(Top, topExit.position); }
    }
}
