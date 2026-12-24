using UnityEngine;

/// <summary>
/// Every number of the stealth rules in one place: sight, hearing, patrols, searching, sneaking and the sneak attack.
/// Lives at Resources/Stealth/StealthSettings. How far an enemy sees is still its own Detection Radius (on its prefab).
/// </summary>
[CreateAssetMenu(fileName = "StealthSettings", menuName = "Stealth/Stealth Settings")]
public class StealthSettings : ScriptableObject
{
    public const string ResourcePath = "Stealth/StealthSettings";

    [Tooltip("Off = as before: every enemy stands still and notices you at once, from any side.")]
    public bool stealthEnabled = true;

    [Header("Sight")]
    [Tooltip("How wide enemies see, in degrees. A prefab whose own View Angle is below 360 keeps its own.")]
    [Range(30f, 360f)] public float viewAngle = 120f;
    [Tooltip("Seconds until an enemy is sure it saw you when you stand right in front of it.")]
    [Min(0.05f)] public float noticeTimeNear = 0.3f;
    [Tooltip("The same at the end of its sight.")]
    [Min(0.05f)] public float noticeTimeFar = 1.8f;
    [Tooltip("While you sneak: how far it sees you, as a part of its normal sight.")]
    [Range(0.1f, 1f)] public float sneakSightRange = 0.65f;
    [Tooltip("While you sneak: it needs this many times longer.")]
    [Min(1f)] public float sneakNoticeTime = 1.8f;
    [Tooltip("At the edge of its view it needs this many times longer.")]
    [Min(1f)] public float edgeNoticeTime = 2f;
    [Tooltip("How sure it must be (0 to 1) before it stops, turns to you and shows a question mark.")]
    [Range(0f, 1f)] public float suspiciousAt = 0.35f;
    [Tooltip("How fast it forgets again, per second.")]
    [Min(0f)] public float forgetPerSecond = 0.25f;

    [Header("Hearing (metres, walls make it about half)")]
    public float walkNoise = 2.2f;
    public float sprintNoise = 6.5f;
    [Tooltip("Landing after a jump or a fall, and sliding.")]
    public float landNoise = 5f;
    [Tooltip("Swords on flesh and metal, kicks, fire.")]
    public float fightNoise = 9f;
    [Tooltip("Doors and furniture that are hit or break.")]
    public float breakNoise = 11f;
    [Tooltip("Opening or closing a door.")]
    public float doorNoise = 3.5f;
    [Tooltip("An enemy that spots you warns the others this far around it. They turn and look, they don't attack at once.")]
    public float warnRadius = 8f;

    [Header("Before they notice you")]
    [Tooltip("Part of the enemies that walk between spots. The others stay in one place and look around.")]
    [Range(0f, 1f)] public float patrolShare = 0.5f;
    [Min(1f)] public float patrolRadius = 6f;
    [Tooltip("Slower than you sneak, so you can catch up from behind.")]
    [Min(0.1f)] public float patrolSpeed = 0.8f;
    [Tooltip("Speed of the walking animation on patrol.")]
    [Range(0.2f, 1.5f)] public float patrolAnimationSpeed = 0.65f;
    public Vector2 waitAtSpot = new Vector2(2f, 4.5f);
    public Vector2 guardLookEvery = new Vector2(3f, 6f);
    [Tooltip("Degrees per second while it calmly turns.")]
    [Min(10f)] public float turnSpeed = 120f;
    [Tooltip("Enemies further away than this don't move at all (saves computing time).")]
    [Min(10f)] public float activeDistance = 35f;

    [Header("Searching")]
    [Tooltip("Seconds without seeing you before a chasing enemy loses you.")]
    [Min(0.5f)] public float loseSightTime = 4f;
    [Tooltip("Extra seconds for an enemy that was called over and has not seen you yet.")]
    [Min(0f)] public float calledOverTime = 12f;
    [Min(0.1f)] public float searchSpeed = 1.5f;
    [Tooltip("Seconds it looks around at the place where it last saw you.")]
    [Min(0f)] public float searchLookTime = 5f;
    [Tooltip("Seconds it looks around after a noise.")]
    [Min(0f)] public float noiseLookTime = 3f;

    [Header("Sneaking")]
    [Tooltip("Part of the walking speed.")]
    [Range(0.2f, 1f)] public float sneakSpeed = 0.65f;
    [Tooltip("Your height while sneaking, as a part of the normal height.")]
    [Range(0.4f, 1f)] public float sneakHeight = 0.5f;

    [Header("Sneak attack")]
    [Tooltip("Elites and Brutes are not killed at once: they lose at least this part of their health...")]
    [Range(0f, 1f)] public float toughDamageShare = 0.5f;
    [Tooltip("...or this many times the weapon's damage, if that is more.")]
    [Min(1f)] public float toughWeaponMultiplier = 4f;
    [Tooltip("Seconds they are on their knees after it.")]
    [Min(0f)] public float toughStagger = 1.2f;

    [Header("Signs above the head")]
    public float signHeight = 0.42f;
    public float signSize = 5.5f;
    public Color suspiciousColor = new Color(1f, 0.85f, 0.35f, 1f);
    public Color spottedColor = new Color(1f, 0.2f, 0.12f, 1f);
    [Tooltip("How many times the short explanation is shown, over all games on this computer. 0 = never.")]
    [Min(0)] public int hintCount = 3;

    private static StealthSettings cached;
    public static StealthSettings Load()
    {
        if (cached == null) { cached = Resources.Load<StealthSettings>(ResourcePath); }
        if (cached == null) { cached = CreateInstance<StealthSettings>(); }
        return cached;
    }
}
