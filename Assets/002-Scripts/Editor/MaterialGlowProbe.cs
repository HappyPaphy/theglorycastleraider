using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Read-only check: renders a material on a quad far below the scene, with no light of its own, and reports the
/// brightest pixel (only emission shows up brightly). Also saves the picture.
/// Write a material's asset path into Library/PrisonDecor/mat_probe_request.txt; report: mat_probe.txt, mat_probe.png.
/// </summary>
public static class MaterialGlowProbe
{
    private const string Request = "Library/PrisonDecor/mat_probe_request.txt";
    private const string Report = "Library/PrisonDecor/mat_probe.txt";
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
        string[] parts = File.ReadAllText(Request).Trim().Split('|');
        File.Delete(Request);
        var log = new StringBuilder();
        try
        {
            if (parts.Length > 1 && parts[1] == "enable")
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(parts[0]);
                if (m != null) { m.EnableKeyword("_EMISSION"); log.AppendLine("(switched _EMISSION on in memory, not saved)"); }
            }
            if (parts.Length > 1 && parts[1] == "reimport")
            {
                AssetDatabase.ImportAsset(parts[0], ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                log.AppendLine("(reimported from disk)");
            }
            Run(parts[0], log);
        }
        catch (System.Exception e) { log.AppendLine("ERROR " + e); }
        File.WriteAllText(Report, log.ToString());
    }

    private static void Run(string path, StringBuilder log)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { log.AppendLine("no material at " + path); return; }
        log.AppendLine($"{mat.name}: shader {mat.shader.name}, keywords [{string.Join(", ", mat.shaderKeywords)}], " +
                       $"emission map {(mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap")?.name : "-")}, " +
                       $"emission colour {(mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor").ToString() : "-")}, GI {mat.globalIlluminationFlags}");
        Vector3 at = new Vector3(0f, -500f, 0f);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var camGo = new GameObject("Glow Probe Camera");
        var rt = new RenderTexture(160, 288, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(160, 288, TextureFormat.RGB24, false);
        try
        {
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.position = at;
            quad.transform.localScale = new Vector3(1f, 1.8f, 1f);
            quad.transform.rotation = Quaternion.LookRotation(Vector3.forward); // faces -z: seen from the camera behind
            quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = 0.95f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 5f;
            camGo.transform.SetPositionAndRotation(at - Vector3.forward * 2f, Quaternion.LookRotation(Vector3.forward));
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Color32 best = new Color32(0, 0, 0, 255);
            int warm = 0;
            foreach (Color32 c in tex.GetPixels32())
            {
                if (c.r + c.g + c.b > best.r + best.g + best.b) { best = c; }
                if (c.r > 120 && c.r > c.b + 60) { warm++; }
            }
            log.AppendLine($"brightest pixel {best.r},{best.g},{best.b}; warm (glowing) pixels {warm} of {rt.width * rt.height}");
            File.WriteAllBytes("Library/PrisonDecor/mat_probe.png", tex.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(quad);
            Object.DestroyImmediate(camGo);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
