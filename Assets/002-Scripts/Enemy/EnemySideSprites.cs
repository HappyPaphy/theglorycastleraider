using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The pictures of one look of an enemy (clean, or one level of blood) from his other sides. The animator only knows his front;
/// FaceToCamera looks up here what the frame it shows looks like from where the camera stands.
/// They need a lot of memory at 60 fps, so nothing refers to them: each look is loaded in the background when an enemy first
/// shows it, and let go again when a new floor starts without him. Made by Tools > Enemies > Import Eight Sides, in Resources/EnemySides
/// under the name of the texture with the front.
/// An enemy whose health versions are not drawn (Big Knight, Stray Dog, Megaphone) has two more of these, with only the blood that lies
/// over him: Tools > Enemies > Import Blood Layers. Those have the front as view 0, so the other views count from 1.
/// </summary>
public class EnemySideSprites : ScriptableObject
{
    public const string Folder = "EnemySides/";
    public const int Views = 4; // turned 45, 90, 135 and 180 degrees to the right in the picture; the other three are these mirrored

    /// <summary>One animation: every frame of the front, then the same frames for each of the views.</summary>
    [Serializable]
    public class Clip
    {
        public string name;
        public Sprite[] front;
        public Sprite[] sides;
    }

    public static string Blood(int level) => level > 1 ? "_Blood34" : "_Blood67"; // what the name of a blood layer ends with

    public Clip[] clips = Array.Empty<Clip>();

    private Dictionary<Sprite, (Clip clip, int frame)> lookup;

    /// <param name="view">0 = 45 degrees, 1 = 90, 2 = 135, 3 = 180</param>
    /// <returns>null when this frame only has a front</returns>
    public Sprite Find(Sprite front, int view)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<Sprite, (Clip, int)>();
            foreach (Clip c in clips) { for (int i = 0; i < c.front.Length; i++) { if (c.front[i] != null) { lookup[c.front[i]] = (c, i); } } }
        }
        return lookup.TryGetValue(front, out var at) ? at.clip.sides[view * at.clip.front.Length + at.frame] : null;
    }

    private void OnValidate() => lookup = null;

    // ---------- loading ----------

    private class Look { public ResourceRequest request; public int lastShown; }

    private static readonly Dictionary<(Texture, string), Look> looks = new Dictionary<(Texture, string), Look>(); // by the texture with the front, and which layer

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        looks.Clear();
        SceneManager.sceneUnloaded -= Forget;
        SceneManager.sceneUnloaded += Forget;
        RoguelikeManager.OnDungeonReady -= FreeUnused;
        RoguelikeManager.OnDungeonReady += FreeUnused;
    }

    private static void Forget(Scene _) => looks.Clear(); // Unity frees what nothing refers to when the next scene is there

    /// <summary>The other sides of the look this frame belongs to: null while they load, or when he only has a front.</summary>
    /// <param name="layer">nothing for the enemy himself, else Blood(level)</param>
    public static EnemySideSprites For(Sprite front, out bool loading, string layer = "")
    {
        loading = false;
        if (front == null) { return null; }
        Texture texture = front.texture;
        if (texture == null) { return null; }
        if (!looks.TryGetValue((texture, layer), out Look look))
        {
            looks[(texture, layer)] = look = new Look { request = Resources.LoadAsync<EnemySideSprites>(Folder + texture.name + layer) };
        }
        look.lastShown = Time.frameCount;
        loading = !look.request.isDone;
        return loading ? null : (EnemySideSprites)look.request.asset;
    }

    /// <summary>A new floor is ready: whoever is on it has shown himself in the last frames, the others are let go.</summary>
    private static void FreeUnused()
    {
        var unused = new List<(Texture, string)>();
        foreach (var look in looks) { if (look.Value.request.isDone && look.Value.lastShown < Time.frameCount - 30) { unused.Add(look.Key); } }
        if (unused.Count == 0) { return; }
        foreach (var look in unused) { looks.Remove(look); }
        Resources.UnloadUnusedAssets();
    }
}
