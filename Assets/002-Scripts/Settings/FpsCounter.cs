using TMPro;
using UnityEngine;

/// <summary>
/// Small frames-per-second readout in the top-left corner (Settings > Display > Show FPS). Creates itself, survives
/// scene changes, uses the UI Skin's font.
/// </summary>
public class FpsCounter : MonoBehaviour
{
    private static FpsCounter instance;
    private TextMeshProUGUI label;
    private float timer, frames;

    public static void SetVisible(bool on)
    {
        if (on && instance == null)
        {
            Canvas canvas = MetaUI.NewCanvas("FPS Counter", 500);
            DontDestroyOnLoad(canvas.gameObject);
            instance = canvas.gameObject.AddComponent<FpsCounter>();
            RectTransform box = MetaUI.Box("FPS", canvas.transform, new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(220f, 36f));
            instance.label = MetaUI.Label(box, "", 24f, MetaUI.Text);
        }
        else if (!on && instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }
    }

    private void Update()
    {
        frames++;
        timer += Time.unscaledDeltaTime;
        if (timer < 0.5f) { return; }
        label.text = Mathf.RoundToInt(frames / timer) + " FPS";
        timer = 0f;
        frames = 0f;
    }

    private void OnDestroy() { if (instance == this) { instance = null; } }
}
