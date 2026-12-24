using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor test: photographs a room prefab from inside and measures it (rays from a point to the walls, floor and
/// ceiling). The prefab is put far below the open scene for a moment, then removed.
/// Create Library/PrisonDecor/room_photo_request.txt, one line per photo:
///   prefab path | eye x,y,z | look x,y,z | output png      (eye / look in the room's local space)
///   prefab path | measure x,y,z                              (ray lengths from that local point)
/// Report: Library/PrisonDecor/room_photo.txt
/// </summary>
public static class RoomPhotoProbe
{
    private const string Request = "Library/PrisonDecor/room_photo_request.txt";
    private const string Report = "Library/PrisonDecor/room_photo.txt";
    private static readonly Vector3 Origin = new Vector3(0f, -500f, 0f);
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) { return; }
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
            string[] lines = File.ReadAllLines(Request);
            File.Delete(Request);
            var log = new StringBuilder();
            foreach (string raw in lines)
            {
                if (raw.Trim().Length == 0) { continue; }
                try { Run(raw.Split('|'), log); }
                catch (System.Exception e) { log.AppendLine("error: " + raw + " -> " + e.Message); }
            }
            File.WriteAllText(Report, log.ToString());
        };
    }

    private static Vector3 V(string s)
    {
        string[] p = s.Trim().Split(',');
        return new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
    }

    private static void Run(string[] parts, StringBuilder log)
    {
        string path = parts[0].Trim();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { log.AppendLine("missing " + path); return; }
        var room = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        room.transform.position = Origin;
        Physics.SyncTransforms();
        try
        {
            if (parts.Length >= 2 && parts[1].Trim().StartsWith("measure"))
            {
                Vector3 p = Origin + V(parts[1].Trim().Substring(7));
                log.AppendLine($"{Path.GetFileNameWithoutExtension(path)} from {p - Origin}:");
                foreach (var (name, dir) in new[] { ("+x", Vector3.right), ("-x", Vector3.left), ("+z", Vector3.forward), ("-z", Vector3.back), ("up", Vector3.up), ("down", Vector3.down) })
                {
                    log.AppendLine(Physics.Raycast(p, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                        ? $"  {name}: {hit.distance:0.00} m  ({hit.collider.name})"
                        : $"  {name}: nothing within 30 m");
                }
                return;
            }
            Vector3 eye = Origin + V(parts[1]);
            Vector3 look = Origin + V(parts[2]);
            Photo(eye, look, parts[3].Trim());
            log.AppendLine($"photo {parts[3].Trim()} of {Path.GetFileNameWithoutExtension(path)}");
        }
        finally { Object.DestroyImmediate(room); }
    }

    private static void Photo(Vector3 eye, Vector3 look, string file)
    {
        const int W = 800, H = 500;
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        float oldScale = urp != null ? urp.renderScale : 1f;
        if (urp != null) { urp.renderScale = 1f; }
        var camGo = new GameObject("Room Photo Camera");
        var lightGo = new GameObject("Room Photo Light");
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            camGo.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 14f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            lightGo.transform.position = eye + Vector3.up * 0.2f;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
        }
        finally
        {
            if (urp != null) { urp.renderScale = oldScale; }
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
