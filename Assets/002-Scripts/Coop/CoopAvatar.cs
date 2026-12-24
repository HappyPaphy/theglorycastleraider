using TMPro;
using UnityEngine;

/// <summary>
/// Another player as this PC shows them: a body the enemies can see and hit, a picture with eight sides, and the name
/// above it. Their own PC decides everything; this only follows. The prefab is Resources/Coop/CoopAvatar.
/// </summary>
public class CoopAvatar : MonoBehaviour
{
    [SerializeField] private CapsuleCollider body;
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer picture;
    [SerializeField] private TextMeshPro nameTag;
    [Tooltip("Metres between the top of the head and the name.")]
    [SerializeField] private float nameHeight = 0.3f;

    public int Id { get; private set; }
    public bool IsDown { get; private set; }
    /// <summary>On this floor and seen at least once.</summary>
    public bool IsHere { get; private set; }
    public bool IsSneaking => (now.doing & CoopPlayers.Doing.Sneak) != 0;
    public bool IsHeld => (now.doing & CoopPlayers.Doing.Held) != 0;
    public bool IsExecuting => (now.doing & CoopPlayers.Doing.Execute) != 0;
    public bool IsGrounded => (now.doing & (CoopPlayers.Doing.Airborne | CoopPlayers.Doing.Climb)) == 0;
    public int Helping => IsHere ? now.helping : 255;
    public float Health => now.maxHealth > 0 && !IsDown ? Mathf.Clamp01((float)now.health / now.maxHealth) : 0f;
    public Collider Body => body;
    public Vector3 HeadPoint => transform.position + Vector3.up * (body.height * 0.5f - 0.12f);
    public float Pitch => now.pitch;

    private const float Delay = 0.1f;    // shown this much later, so there is always a next point to move to
    private const float SnapDistance = 3f;

    private struct Point { public float time; public Vector3 position; public float yaw; }
    private readonly Point[] points = new Point[16];
    private int count;

    private CoopPlayers.State now;
    private bool counted;
    private Vector3 lastShown;
    private float speed;
    private string playing = "";
    private float busyUntil;
    private Vector3 pictureScale, picturePlace;

    public static CoopAvatar Create(int id)
    {
        CoopAvatar prefab = Resources.Load<CoopAvatar>("Coop/CoopAvatar");
        CoopAvatar a = prefab != null ? Instantiate(prefab) : MakeBare();
        a.name = "Player " + (id + 1);
        a.Id = id;
        DontDestroyOnLoad(a.gameObject);
        Color c = CoopSettings.Load().ColorOf(id);
        if (a.picture != null) { a.picture.color = Color.Lerp(Color.white, c, 0.55f); }
        if (a.nameTag != null)
        {
            GameFontSettings.Apply(a.nameTag);
            a.nameTag.text = CoopSession.NameOf(id);
            a.nameTag.color = c;
            SharpWorldText.Attach(a.nameTag);
        }
        return a;
    }

    // The prefab is missing: enough to play with
    private static CoopAvatar MakeBare()
    {
        var go = new GameObject("Player") { layer = Coop.AvatarLayer };
        var a = go.AddComponent<CoopAvatar>();
        a.body = go.AddComponent<CapsuleCollider>();
        go.AddComponent<Rigidbody>().isKinematic = true;
        var tag = new GameObject("Name");
        tag.transform.SetParent(go.transform, false);
        a.nameTag = tag.AddComponent<TextMeshPro>();
        a.nameTag.fontSize = 2.2f;
        a.nameTag.alignment = TextAlignmentOptions.Center;
        return a;
    }

    private void Awake()
    {
        if (picture != null) { pictureScale = picture.transform.localScale; picturePlace = picture.transform.localPosition; }
    }

    public void Hide()
    {
        IsHere = false;
        IsDown = false;
        count = 0;
        counted = false;
        playing = "";
        busyUntil = 0f;
        gameObject.SetActive(false);
    }

    public void SetDown(bool down)
    {
        IsDown = down;
        busyUntil = 0f;
        if (nameTag != null) { nameTag.text = down ? "<color=#ff5a46>DOWN</color>\n" + CoopSession.NameOf(Id) : CoopSession.NameOf(Id); }
        if (body != null) { body.enabled = !down; }
    }

    public void Take(CoopPlayers.State s)
    {
        if (!IsHere)
        {
            IsHere = true;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0f, s.yaw, 0f));
            lastShown = s.position;
            gameObject.SetActive(true);
            if (nameTag != null) { nameTag.text = CoopSession.NameOf(Id); }
        }

        if (count > 0 && Vector3.Distance(points[count - 1].position, s.position) > SnapDistance) { count = 0; } // put somewhere else
        if (count == points.Length) { System.Array.Copy(points, 1, points, 0, --count); }
        points[count++] = new Point { time = Time.unscaledTime, position = s.position, yaw = s.yaw };

        if (counted)
        {
            if (s.hurts != now.hurts) { Act(Random.value < 0.5f ? "DamageLeft" : "DamageRight", 0.35f); }
            if (s.attacks != now.attacks) { Act("Attack" + Mathf.Clamp(s.attackKind, 1, 3), 0.45f); }
            if (s.kicks != now.kicks) { Act("Kick", 0.5f); }
        }
        counted = true;
        now = s;

        float height = Mathf.Max(0.4f, s.bodyHeight / 50f);
        if (body != null) { body.height = height; }
    }

    private void Act(string state, float seconds)
    {
        if (IsDown) { return; }
        Show(state, true);
        busyUntil = Time.unscaledTime + seconds;
    }

    private void Update()
    {
        if (count > 0) { Follow(); }
        ShowState();
        if (nameTag != null)
        {
            Camera cam = Camera.main;
            nameTag.transform.position = transform.position + Vector3.up * ((IsDown ? 0.1f : body.height * 0.5f) + nameHeight);
            if (cam != null) { nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - cam.transform.position); }
        }
    }

    private void Follow()
    {
        float at = Time.unscaledTime - Delay;
        while (count > 2 && points[1].time <= at) { System.Array.Copy(points, 1, points, 0, --count); }
        Point a = points[0], b = count > 1 ? points[1] : a;
        float t = b.time > a.time ? Mathf.Clamp01((at - a.time) / (b.time - a.time)) : 1f;
        Vector3 position = Vector3.Lerp(a.position, b.position, t);
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Mathf.LerpAngle(a.yaw, b.yaw, t), 0f));
        Vector3 moved = position - lastShown;
        moved.y = 0f;
        lastShown = position;
        if (Time.unscaledDeltaTime > 0f) { speed = Mathf.Lerp(speed, Mathf.Min(20f, moved.magnitude / Time.unscaledDeltaTime), 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)); }
    }

    // ---------- The picture ----------

    private void ShowState()
    {
        if (picture == null || animator == null) { return; }

        CoopPlayers.Doing d = now.doing;
        bool sneak = (d & CoopPlayers.Doing.Sneak) != 0, slide = (d & CoopPlayers.Doing.Slide) != 0;
        float squash = slide ? 0.62f : sneak ? 0.82f : 1f; // lower, the feet stay on the floor
        Transform pic = picture.transform;
        float feet = body.height * 0.5f; // below the middle of the body
        pic.localScale = new Vector3(pictureScale.x, pictureScale.y * squash, pictureScale.z);
        pic.localPosition = new Vector3(picturePlace.x, picturePlace.y * squash - feet, picturePlace.z);

        if (IsDown) { Show("Died", false); animator.speed = 1f; return; }
        if (Time.unscaledTime < busyUntil) { animator.speed = 1f; return; }

        if ((d & CoopPlayers.Doing.Held) != 0) { Show("Stunned", false); animator.speed = 1f; }
        else if ((d & CoopPlayers.Doing.Climb) != 0) { Show("LadderClimb", false); animator.speed = 1f; }
        else if ((d & CoopPlayers.Doing.Airborne) != 0) { Show("JumpUp", false); animator.speed = 1f; }
        else if ((d & (CoopPlayers.Doing.BlockLeft | CoopPlayers.Doing.BlockRight)) != 0) { Hold((d & CoopPlayers.Doing.BlockLeft) != 0 ? "BlockLeft" : "BlockRight", 0.4f); }
        else if ((d & CoopPlayers.Doing.Cast) != 0) { Hold("Attack1", 0.3f); }
        else if (speed > 0.4f && !slide) { Show("Run", false); animator.speed = Mathf.Clamp(speed / 5f, 0.5f, 1.7f); }
        else { Show("Idle", false); animator.speed = 1f; }
    }

    // One pose of a move, held
    private void Hold(string state, float at)
    {
        if (playing != state + "!") { playing = state + "!"; Bools(state); animator.Play(state, 0, at); }
        animator.speed = 0f;
    }

    private void Show(string state, bool again)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) { return; }
        if (playing == state && !again) { return; }
        playing = state;
        Bools(state);
        if (animator.HasState(0, Animator.StringToHash(state))) { animator.Play(state, 0, 0f); }
    }

    // The enemies' animators change state through one bool per state: keep them in step, or they would go back
    private void Bools(string state)
    {
        string on = "Is" + state;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Bool) { animator.SetBool(p.nameHash, p.name == on); }
        }
    }
}
