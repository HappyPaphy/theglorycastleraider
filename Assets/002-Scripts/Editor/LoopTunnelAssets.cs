using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes what the loop tunnels need and fills the empty slots of Resources/Dungeon/LoopCorridorSettings
/// (never replaces anything already set; never overwrites an existing asset):
/// - TunnelCracks.png / .mat: pixel cracks for the hidden entrances (2 variants side by side, alpha cut-out),
///   on a copy of the prison wall material so they're lit like the walls.
/// - Tunnel Stash.prefab: a small box like the secret cache (TunnelStash component).
/// - Break settings from the WoodenDoor, item boxes, the Bronze Key and the Stray Dog.
/// Tools > Dungeon > Build Loop Tunnel Assets, or create Library/PrisonDecor/loop_assets_request.txt.
/// </summary>
public static class LoopTunnelAssets
{
    private const string Request = "Library/PrisonDecor/loop_assets_request.txt";
    private const string Report = "Library/PrisonDecor/loop_assets.txt";
    private const string Folder = "Assets/003-Prefabs/Secrets";
    private const string TexPath = Folder + "/TunnelCracks.png";
    private const string MatPath = Folder + "/TunnelCracks.mat";
    private const string StashPath = Folder + "/Tunnel Stash.prefab";
    private const string CacheMatPath = Folder + "/SecretCache.mat";
    private const string WallMatPath = "Assets/006-Materials/Material_Wall_Prison.mat";
    private const string WoodenDoorGuid = "b7e0892d646e1724696ba25f8660d52f";
    private const string PotionBoxGuid = "bb2b17bacffdfd8468fa6807e2e7c957";
    private const string OrbBoxGuid = "c9739c8d7c2e72d4587af9bdbb932083";
    private const string StrayDogGuid = "0a2f55e16d16426478806f57ca857b9d";
    private const string BronzeKeyPath = "Assets/013-Datas/Shop/Items/Key_Bronze.asset";

    private const int VariantW = 32, VariantH = 56; // 32 px per metre on a 1 x 1.75 m opening

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Hook() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) { return; }
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) { return; }
        string mode = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        Build(mode == "redraw");
    }

    [MenuItem("Tools/Dungeon/Build Loop Tunnel Assets")]
    public static void BuildMenu() { Build(false); }

    // redraw: draw the bold crack textures again over the existing files (same GUIDs, so the material keeps them)
    public static void Build(bool redraw)
    {
        var log = new StringBuilder();
        try
        {
            Texture2D tex = CrackTexture(log);
            Material crack = CrackMaterial(tex, log);
            Material bold = BoldCrackMaterial(log, redraw);
            GameObject stash = StashPrefab(log);
            FillSettings(bold != null ? bold : crack, stash, log);
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e) { log.AppendLine("ERROR " + e); }
        Directory.CreateDirectory("Library/PrisonDecor");
        File.WriteAllText(Report, log.ToString());
        Debug.Log("[Loop tunnels] " + log);
    }

    // =========================================================
    // CRACKS
    // =========================================================

    private static Texture2D CrackTexture(StringBuilder log)
    {
        if (File.Exists(TexPath)) { log.AppendLine("cracks texture: kept existing " + TexPath); }
        else
        {
            var tex = new Texture2D(VariantW * 2, VariantH, TextureFormat.RGBA32, false);
            var px = new Color32[tex.width * tex.height];
            for (int v = 0; v < 2; v++) { DrawCracks(px, tex.width, v * VariantW, new System.Random(7 + v * 31)); }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(TexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceSynchronousImport);
            log.AppendLine("cracks texture: made " + TexPath);
        }
        var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (ti != null && (ti.filterMode != FilterMode.Point || ti.mipmapEnabled || !ti.alphaIsTransparency))
        {
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
    }

    // One variant: a few cracks spreading from a broken spot a bit below the middle, with chipped light edges
    private static void DrawCracks(Color32[] px, int stride, int x0, System.Random rnd)
    {
        var dark = new Color32(22, 19, 17, 255);
        var deep = new Color32(8, 7, 6, 255);
        var chip = new Color32(150, 140, 126, 255);
        int cx = x0 + VariantW / 2 + rnd.Next(-3, 4), cy = VariantH / 2 - 4 + rnd.Next(-3, 4);

        void Put(int x, int y, Color32 c, bool over = true)
        {
            if (x < x0 + 1 || x >= x0 + VariantW - 1 || y < 1 || y >= VariantH - 1) { return; }
            int i = y * stride + x;
            if (!over && px[i].a > 0) { return; }
            px[i] = c;
        }

        // The broken spot (stones knocked loose)
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dy) > 3) { continue; }
                Put(cx + dx, cy + dy, Mathf.Abs(dx) + Mathf.Abs(dy) <= 1 ? deep : dark);
            }
        }

        void Crack(float x, float y, float angle, int length, int depth)
        {
            for (int s = 0; s < length; s++)
            {
                angle += (float)(rnd.NextDouble() - 0.5) * 0.9f;
                x += Mathf.Cos(angle);
                y += Mathf.Sin(angle) * 1.2f; // the opening is tall: cracks run more up and down
                int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                Put(ix, iy, dark);
                if (s < length / 3 && depth == 0) { Put(ix + 1, iy, dark); } // wider near the broken spot
                if (rnd.NextDouble() < 0.45) { Put(ix - 1, iy + 1, chip, false); } // lit chipped edge
                if (depth < 2 && rnd.NextDouble() < 0.12) { Crack(x, y, angle + (rnd.NextDouble() < 0.5 ? 0.8f : -0.8f), length / 2, depth + 1); }
            }
        }

        int branches = 4 + rnd.Next(2);
        for (int b = 0; b < branches; b++)
        {
            float a = (b + (float)rnd.NextDouble() * 0.6f) / branches * Mathf.PI * 2f;
            Crack(cx, cy, a, 9 + rnd.Next(10), 0);
        }
        // Loose specks
        for (int k = 0; k < 6; k++) { Put(x0 + 3 + rnd.Next(VariantW - 6), 3 + rnd.Next(VariantH - 6), dark, false); }
    }

    // ---------- v2: bold cracks that read from across the room ----------
    // The outline of the filled-in doorway, a broken hole a bit below the middle and thick cracks running out to the
    // outline. A second texture is the emission: warm torchlight from the tunnel showing through the hole and the cracks.
    private const string BoldTexPath = Folder + "/HiddenEntrance_Cracks.png";
    private const string GlowTexPath = Folder + "/HiddenEntrance_Glow.png";
    private const string BoldMatPath = Folder + "/HiddenEntrance_Cracks.mat";
    private const int BoldW = 40, BoldH = 72; // about 40 px per metre on a 1 x 1.8 m opening

    private static Material BoldCrackMaterial(StringBuilder log, bool redraw)
    {
        if (redraw || !File.Exists(BoldTexPath) || !File.Exists(GlowTexPath))
        {
            var colour = new Color32[BoldW * 2 * BoldH];
            var glow = new Color32[BoldW * 2 * BoldH];
            for (int v = 0; v < 2; v++) { DrawBoldCracks(colour, glow, BoldW * 2, v * BoldW, new System.Random(11 + v * 53)); }
            if (redraw || !File.Exists(BoldTexPath)) { WritePng(BoldTexPath, colour, BoldW * 2, BoldH); log.AppendLine("bold cracks texture: drew " + BoldTexPath); }
            if (redraw || !File.Exists(GlowTexPath)) { WritePng(GlowTexPath, glow, BoldW * 2, BoldH); log.AppendLine("bold cracks glow: drew " + GlowTexPath); }
        }
        Texture2D tex = PixelImport(BoldTexPath, true), glowTex = PixelImport(GlowTexPath, false);
        if (tex == null) { log.AppendLine("bold cracks: texture missing"); return null; }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(BoldMatPath);
        if (mat != null)
        {
            log.AppendLine("bold cracks material: kept existing " + BoldMatPath);
            // The glow only shows with the emission keyword on (it can be dropped when the material is first saved)
            if (mat.GetTexture("_EmissionMap") != null && !mat.IsKeywordEnabled("_EMISSION"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(mat);
                log.AppendLine("bold cracks material: emission keyword switched on");
            }
            return mat;
        }

        var wall = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
        mat = wall != null ? new Material(wall) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = "HiddenEntrance_Cracks";
        foreach (string t in new[] { "_BumpMap", "_OcclusionMap", "_MetallicGlossMap", "_SpecGlossMap", "_ParallaxMap", "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap" })
        {
            if (mat.HasProperty(t)) { mat.SetTexture(t, null); }
        }
        mat.DisableKeyword("_NORMALMAP");
        if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero); }
        if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero); }
        if (mat.HasProperty("_BaseColor")) { mat.SetColor("_BaseColor", Color.white); }
        if (mat.HasProperty("_Color")) { mat.SetColor("_Color", Color.white); }
        if (mat.HasProperty("_Surface")) { mat.SetFloat("_Surface", 0f); }
        if (mat.HasProperty("_AlphaClip")) { mat.SetFloat("_AlphaClip", 1f); }
        if (mat.HasProperty("_Cutoff")) { mat.SetFloat("_Cutoff", 0.5f); }
        if (mat.HasProperty("_Smoothness")) { mat.SetFloat("_Smoothness", 0f); }
        mat.EnableKeyword("_ALPHATEST_ON");
        if (glowTex != null && mat.HasProperty("_EmissionMap"))
        {
            mat.SetTexture("_EmissionMap", glowTex);
            mat.SetColor("_EmissionColor", Color.white); // the glow texture holds the colour; raise this to make it brighter
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; // shows without any baked lighting
        }
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        AssetDatabase.CreateAsset(mat, BoldMatPath);
        if (glowTex != null && !mat.IsKeywordEnabled("_EMISSION")) { mat.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(mat); }
        log.AppendLine($"bold cracks material: made {BoldMatPath} ({mat.shader.name}, glow {(glowTex != null ? "on" : "off")})");
        return mat;
    }

    private static void WritePng(string path, Color32[] px, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    }

    private static Texture2D PixelImport(string path, bool cutout)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && (ti.filterMode != FilterMode.Point || ti.mipmapEnabled || ti.alphaIsTransparency != cutout
                           || ti.textureCompression != TextureImporterCompression.Uncompressed))
        {
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = cutout;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void DrawBoldCracks(Color32[] px, Color32[] glow, int stride, int x0, System.Random rnd)
    {
        var mortar = new Color32(16, 13, 11, 255);
        var dark = new Color32(20, 16, 13, 255);
        var deep = new Color32(5, 4, 3, 255);
        var chip = new Color32(170, 156, 138, 255);
        var hot = new Color32(255, 150, 60, 255);
        var warm = new Color32(170, 80, 28, 255);
        int W = BoldW, H = BoldH;

        bool Inside(int x, int y) => x >= x0 && x < x0 + W && y >= 0 && y < H;
        void Put(int x, int y, Color32 c, bool over = true)
        {
            if (!Inside(x, y)) { return; }
            int i = y * stride + x;
            if (!over && px[i].a > 0) { return; }
            px[i] = c;
        }
        void Glow(int x, int y, Color32 c)
        {
            if (!Inside(x, y)) { return; }
            int i = y * stride + x;
            if (glow[i].r < c.r) { glow[i] = c; }
        }
        for (int i = 0; i < px.Length; i++) { if (glow[i].a == 0) { glow[i] = new Color32(0, 0, 0, 255); } }

        // The outline of the filled-in doorway: a 2 px mortar seam, a chipped lit edge just inside it (light from above)
        for (int x = x0; x < x0 + W; x++)
        {
            for (int t = 0; t < 2; t++) { Put(x, t, mortar); Put(x, H - 1 - t, mortar); }
            if (rnd.NextDouble() < 0.3) { Put(x, H - 3, chip, false); }
        }
        for (int y = 0; y < H; y++)
        {
            for (int t = 0; t < 2; t++) { Put(x0 + t, y, mortar); Put(x0 + W - 1 - t, y, mortar); }
            if (rnd.NextDouble() < 0.1) { Put(x0 + 2, y, chip, false); }
        }

        // The broken hole, a bit below the middle: dark rim, a glowing core
        int cx = x0 + W / 2 + rnd.Next(-3, 4), cy = H * 2 / 5 + rnd.Next(-3, 4);
        float r = 5.5f + (float)rnd.NextDouble() * 1.5f;
        for (int dx = -9; dx <= 9; dx++)
        {
            for (int dy = -9; dy <= 9; dy++)
            {
                float a = Mathf.Atan2(dy, dx);
                float edge = r * (0.8f + 0.25f * Mathf.Sin(a * 3f + cx) + 0.12f * (float)rnd.NextDouble());
                float d = Mathf.Sqrt(dx * dx + dy * dy * 0.7f); // a little taller than wide
                if (d > edge) { continue; }
                Put(cx + dx, cy + dy, d < edge - 1.6f ? deep : dark);
                if (d < edge * 0.45f) { Glow(cx + dx, cy + dy, hot); }
                else if (d < edge - 1.2f) { Glow(cx + dx, cy + dy, warm); }
                if (dy > 0 && d > edge - 1f && rnd.NextDouble() < 0.4) { Put(cx + dx, cy + dy + 1, chip, false); } // lit top rim
            }
        }

        // Thick cracks from the hole out to the outline; the first stretch shows the light behind
        void Crack(float x, float y, float angle, int length, int depth, float width)
        {
            for (int s = 0; s < length; s++)
            {
                angle += (float)(rnd.NextDouble() - 0.5) * 0.7f;
                x += Mathf.Cos(angle);
                y += Mathf.Sin(angle) * 1.15f;
                int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                if (ix <= x0 + 1 || ix >= x0 + W - 2 || iy <= 1 || iy >= H - 2) { return; } // reached the outline
                bool wide = width > 1.5f && s < length * 0.6f;
                Put(ix, iy, s < 3 ? deep : dark);
                if (wide)
                {
                    // the second pixel across the crack's direction
                    if (Mathf.Abs(Mathf.Cos(angle)) > Mathf.Abs(Mathf.Sin(angle))) { Put(ix, iy + 1, dark); } else { Put(ix + 1, iy, dark); }
                }
                if (depth == 0 && s < length * 0.35f) { Glow(ix, iy, s < length * 0.15f ? warm : new Color32(110, 48, 16, 255)); }
                if (depth == 0 && rnd.NextDouble() < 0.18) { Put(ix - 1, iy + 1, chip, false); } // lit chipped edge, main cracks only
                if (depth < 2 && rnd.NextDouble() < 0.14)
                {
                    Crack(x, y, angle + (rnd.NextDouble() < 0.5 ? 0.9f : -0.9f), length / 2, depth + 1, 1f);
                }
            }
        }
        int branches = 6 + rnd.Next(3);
        for (int b = 0; b < branches; b++)
        {
            float a = (b + (float)rnd.NextDouble() * 0.5f) / branches * Mathf.PI * 2f;
            Crack(cx + Mathf.Cos(a) * (r - 1f), cy + Mathf.Sin(a) * (r - 1f), a, 30 + rnd.Next(20), 0, 2f);
        }
        // Loose stones knocked out here and there
        for (int k = 0; k < 5; k++)
        {
            int sx = x0 + 4 + rnd.Next(W - 8), sy = 4 + rnd.Next(H - 8);
            Put(sx, sy, dark, false);
            Put(sx + 1, sy, dark, false);
        }
    }

    private static Material CrackMaterial(Texture2D tex, StringBuilder log)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat != null) { log.AppendLine("cracks material: kept existing " + MatPath); return mat; }
        var wall = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
        mat = wall != null ? new Material(wall) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = "TunnelCracks";
        foreach (string t in new[] { "_BumpMap", "_OcclusionMap", "_MetallicGlossMap", "_SpecGlossMap", "_ParallaxMap", "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap" })
        {
            if (mat.HasProperty(t)) { mat.SetTexture(t, null); }
        }
        mat.DisableKeyword("_NORMALMAP");
        mat.DisableKeyword("_EMISSION");
        if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero); }
        if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero); }
        if (mat.HasProperty("_BaseColor")) { mat.SetColor("_BaseColor", Color.white); }
        if (mat.HasProperty("_Color")) { mat.SetColor("_Color", Color.white); }
        if (mat.HasProperty("_Surface")) { mat.SetFloat("_Surface", 0f); }
        if (mat.HasProperty("_AlphaClip")) { mat.SetFloat("_AlphaClip", 1f); }
        if (mat.HasProperty("_Cutoff")) { mat.SetFloat("_Cutoff", 0.5f); }
        if (mat.HasProperty("_Smoothness")) { mat.SetFloat("_Smoothness", 0f); }
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        AssetDatabase.CreateAsset(mat, MatPath);
        log.AppendLine($"cracks material: made {MatPath} ({mat.shader.name}, from {(wall != null ? wall.name : "URP Lit")})");
        return mat;
    }

    // =========================================================
    // STASH BOX
    // =========================================================

    private static GameObject StashPrefab(StringBuilder log)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StashPath);
        if (existing != null) { log.AppendLine("stash prefab: kept existing " + StashPath); return existing; }

        var gold = AssetDatabase.LoadAssetAtPath<Material>(CacheMatPath);
        var root = new GameObject("Tunnel Stash");
        GameObject box = Cube("Box", root.transform, new Vector3(0f, 0.17f, 0f), new Vector3(0.6f, 0.34f, 0.42f), gold, true);
        GameObject lid = Cube("Lid", root.transform, new Vector3(0f, 0.38f, 0f), new Vector3(0.64f, 0.08f, 0.46f), gold, false);
        TunnelStash ts = root.AddComponent<TunnelStash>();
        var so = new SerializedObject(ts);
        so.FindProperty("lid").objectReferenceValue = lid.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, StashPath);
        Object.DestroyImmediate(root);
        log.AppendLine($"stash prefab: made {StashPath} (material {(gold != null ? gold.name : "default")})");
        return prefab;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (mat != null) { go.GetComponent<Renderer>().sharedMaterial = mat; }
        if (!collider) { Object.DestroyImmediate(go.GetComponent<Collider>()); }
        return go;
    }

    // =========================================================
    // SETTINGS
    // =========================================================

    private static void FillSettings(Material crack, GameObject stash, StringBuilder log)
    {
        var settings = Resources.Load<LoopCorridorSettings>(LoopCorridorSettings.ResourcePath);
        if (settings == null) { log.AppendLine("settings: not found (Resources/" + LoopCorridorSettings.ResourcePath + ")"); return; }
        var so = new SerializedObject(settings);

        GameObject door = Load(WoodenDoorGuid);
        SetIfEmpty(so, "breakSettingsFrom", door != null ? door.GetComponentInChildren<Fracture>(true) : null, log);
        // The bold cracks replace the first, faint ones only if those are still the ones in use (a material you chose stays)
        SerializedProperty cm = so.FindProperty("crackMaterial");
        if (cm != null && crack != null && cm.objectReferenceValue != null && AssetDatabase.GetAssetPath(cm.objectReferenceValue) == MatPath
            && AssetDatabase.GetAssetPath(crack) != MatPath)
        {
            cm.objectReferenceValue = crack;
            log.AppendLine($"settings.crackMaterial: TunnelCracks (v1, faint) -> {crack.name}");
        }
        SetIfEmpty(so, "crackMaterial", crack, log);
        SetIfEmpty(so, "stashPrefab", stash, log);
        SetIfEmpty(so, "stashKey", AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(BronzeKeyPath), log);
        FillArray(so, "stashItemBoxes", new Object[] { Load(PotionBoxGuid), Load(OrbBoxGuid) }, log);
        FillArray(so, "ambushEnemies", new Object[] { Load(StrayDogGuid) }, log);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    private static GameObject Load(string guid) => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));

    private static void SetIfEmpty(SerializedObject so, string field, Object value, StringBuilder log)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { log.AppendLine($"settings.{field}: no such field"); return; }
        if (p.objectReferenceValue != null) { log.AppendLine($"settings.{field}: kept {p.objectReferenceValue.name}"); return; }
        if (value == null) { log.AppendLine($"settings.{field}: nothing to put in"); return; }
        p.objectReferenceValue = value;
        log.AppendLine($"settings.{field}: set to {value.name}");
    }

    private static void FillArray(SerializedObject so, string field, Object[] values, StringBuilder log)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { log.AppendLine($"settings.{field}: no such field"); return; }
        if (p.arraySize > 0) { log.AppendLine($"settings.{field}: kept ({p.arraySize})"); return; }
        var names = new StringBuilder();
        foreach (Object v in values)
        {
            if (v == null) { continue; }
            p.InsertArrayElementAtIndex(p.arraySize);
            p.GetArrayElementAtIndex(p.arraySize - 1).objectReferenceValue = v;
            names.Append(v.name).Append("; ");
        }
        log.AppendLine($"settings.{field}: set to {names}");
    }
}
