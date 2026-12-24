using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Draws the skybox only in the Maze Yard (biome 2, Floors 2-1 to 2-3). Everywhere else the camera clears to
/// a plain colour (the fog colour, black in this game) and skips the skybox, for performance; Prison and Castle
/// have ceilings anyway. Lighting is untouched (ambient is Flat, not taken from the sky).
/// Follows the current main camera, so it also covers cameras that replace it (e.g. the death camera).
/// Creates itself in any scene with a RoguelikeManager.
/// </summary>
public class BiomeSkybox : MonoBehaviour
{
    /// <summary>Biomes (0 = Prison, 1 = Maze Yard, 2 = Castle) that show the sky.</summary>
    private static readonly int[] SkyBiomes = { 1 };
    private const int FloorsPerBiome = 3;

    private static BiomeSkybox instance;
    private Camera lastCamera;
    private bool lastShowSky;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate();

    private static void TryCreate()
    {
        if (instance != null || RoguelikeManager.instance == null) { return; }
        instance = new GameObject("BiomeSkybox").AddComponent<BiomeSkybox>();
    }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; }
    }

    // Cheap: only touches the camera when the camera or the biome changes
    private void LateUpdate()
    {
        RoguelikeManager manager = RoguelikeManager.instance;
        Camera cam = Camera.main;
        if (manager == null || cam == null) { return; }

        int biome = Mathf.Max(0, manager.dungeonIndex) / FloorsPerBiome;
        bool showSky = System.Array.IndexOf(SkyBiomes, biome) >= 0;
        if (cam == lastCamera && showSky == lastShowSky) { return; }

        lastCamera = cam;
        lastShowSky = showSky;
        if (showSky)
        {
            cam.clearFlags = CameraClearFlags.Skybox;
        }
        else
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            Color bg = RenderSettings.fog ? RenderSettings.fogColor : Color.black;
            bg.a = 1f;
            cam.backgroundColor = bg;
        }
    }
}
