using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The first box break and the first weapon pickup used to hitch: the fracture code, its fragment meshes /
/// materials, the pickup popup (canvas, font glyphs) and the weapon's hand animations all ran for the first time.
/// Once per game session, on the first floor, behind the black fade-in, this runs all of that once out of sight:
///  1. A hidden copy of a breakable box in front of the camera is broken (no loot, no sound, nothing left behind).
///  2. The item pickup popup is built with one invisible line.
///  3. The hand animator controllers of every weapon that can drop on this floor are loaded on a hidden hand.
/// Creates itself; no scene setup needed.
/// </summary>
public class FirstUseWarmup : MonoBehaviour
{
    private static bool done;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        RoguelikeManager.OnDungeonReady -= OnDungeonReady;
        RoguelikeManager.OnDungeonReady += OnDungeonReady;
    }

    private static void OnDungeonReady()
    {
        if (done || RoguelikeManager.instance == null) { return; }
        done = true;
        new GameObject("FirstUseWarmup").AddComponent<FirstUseWarmup>();
    }

    private IEnumerator Start()
    {
        float t0 = Time.realtimeSinceStartup;

        try { WarmPopupAndWeapons(); }
        catch (System.Exception e) { Debug.LogWarning("[Warmup] popup / weapons: " + e.Message); }

        yield return WarmFracture();

        Debug.Log($"[Warmup] First-use warm-up done in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
        Destroy(gameObject);
    }

    // ---------- Popup + weapon hand animations ----------

    private static void WarmPopupAndWeapons()
    {
        var weapons = new HashSet<Weapon>();
        foreach (DropItemOnDead d in FindObjectsByType<DropItemOnDead>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (GameObject p in d.LootPrefabs) { Weapon w = p.GetComponent<Weapon>(); if (w != null) { weapons.Add(w); } }
        }
        foreach (Weapon w in FindObjectsByType<Weapon>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { weapons.Add(w); }

        Sprite icon = weapons.Select(w => w.spr_Icon_NoFrame != null ? w.spr_Icon_NoFrame : w.spr_Icon_Frame).FirstOrDefault(s => s != null);
        ItemPickupPopup.Prewarm(icon);

        if (PlayerWeaponManager.instance != null)
        {
            var controllers = new HashSet<RuntimeAnimatorController>();
            foreach (Weapon w in weapons)
            {
                if (w.animController_OneHanded != null) { controllers.Add(w.animController_OneHanded); }
                if (w.animController_TwoHanded != null) { controllers.Add(w.animController_TwoHanded); }
            }
            PlayerWeaponManager.instance.WarmUpAnimators(controllers);
        }
    }

    // ---------- Box break ----------

    private IEnumerator WarmFracture()
    {
        // A breakable box on this floor (any breakable if there is no box)
        Fracture[] all = FindObjectsByType<Fracture>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Fracture source = all.FirstOrDefault(f => f.name.Contains("Box") && f.currentHealth > 0f) ?? all.FirstOrDefault(f => f.currentHealth > 0f);
        Camera cam = Camera.main;
        if (source == null || cam == null) { yield break; }

        // Copy it inside an inactive holder so none of its scripts start, then strip everything but the fracture itself
        var holder = new GameObject("Fracture Warmup");
        holder.SetActive(false);
        GameObject copy = Instantiate(source.gameObject, holder.transform);
        foreach (Behaviour b in copy.GetComponentsInChildren<Behaviour>(true))
        {
            if (b is Fracture) { continue; }
            string ns = b.GetType().Namespace ?? "";
            if (ns.StartsWith("UnityEngine.ProBuilder")) { continue; } // the mesh itself (ProBuilder furniture)
            if (b is MonoBehaviour || b is UnityEngine.AI.NavMeshObstacle || b is AudioSource) { DestroyImmediate(b); }
        }
        // Children that aren't part of the mesh (prompts, lights, loot markers)
        foreach (Transform child in copy.transform.Cast<Transform>().ToList()) { DestroyImmediate(child.gameObject); }

        Fracture f = copy.GetComponent<Fracture>();
        f.callbackOptions = new CallbackOptions();
        f.fractureOptions.asynchronous = false;
        f.refractureOptions.enableRefracturing = false;

        // In front of the camera (still hidden by the black fade), so the pieces render once too
        holder.transform.position = cam.transform.position + cam.transform.forward * 3f;
        copy.transform.localPosition = Vector3.zero;
        holder.SetActive(true);
        yield return null; // let Awake / Start run

        try { f.ComputeFracture(copy.transform.position); }
        catch (System.Exception e) { Debug.LogWarning("[Warmup] fracture: " + e.Message); }

        yield return null; // one frame on screen (behind the fade) for the fragment materials
        yield return null;

        if (ObjectPoolingManager.instance != null) { ObjectPoolingManager.instance.ReturnAllFragments(); }
        Destroy(holder);
    }
}
