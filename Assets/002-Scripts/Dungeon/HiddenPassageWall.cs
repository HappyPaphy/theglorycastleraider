using UnityEngine;

/// <summary>
/// A cracked wall section sealing one end of a loop tunnel (built by LoopCorridors). The player breaks it like a
/// wooden door (Fracture); each hit thuds. Enemies don't break it (they only break doors), and until it's broken
/// it blocks the NavMesh (carving obstacle) and their sight.
/// </summary>
[RequireComponent(typeof(Fracture))]
public class HiddenPassageWall : MonoBehaviour
{
    public AudioClip breakSound;

    private Fracture fracture;
    private float lastHealth = -1f;
    private bool started, broken;

    /// <summary>True once it has been broken open.</summary>
    public bool IsBroken => broken;

    private void Awake() { fracture = GetComponent<Fracture>(); }

    private void Start() { started = true; }

    private void Update()
    {
        if (fracture == null) { return; }
        float h = fracture.currentHealth;
        if (lastHealth >= 0f && h < lastHealth - 0.01f && h > 0f && SoundManager.instance != null)
        {
            SoundManager.instance.DoorSound_Impact(transform.position);
        }
        lastHealth = h;
    }

    // Fracture switches the wall off when it breaks
    private void OnDisable()
    {
        if (!Application.isPlaying || !started || broken || fracture == null || fracture.currentHealth > 0f) { return; }
        broken = true;
        if (breakSound != null) { AudioSource.PlayClipAtPoint(breakSound, transform.position); }
        else if (SoundManager.instance != null) { SoundManager.instance.DoorSound_Impact(transform.position); }
        if (RumbleManager.instance != null) { RumbleManager.instance.RumblePulse(0.5f, 0.7f, 0.2f); }
    }
}
