using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The enemies from their other sides (Tools/PixelArt/v2/sides). Needs the rendered sheets in Tools/PixelArt/v2/sides/out and the
/// normal import of the enemy. Every health version gets an EnemySideSprites in Resources/EnemySides, which links every front frame
/// to its sides, and as few textures as they fit in. Clips, controllers and prefabs are not touched: FaceToCamera finds them by name.
/// </summary>
public static partial class CharacterSheetImporter
{
    private const string SideSheets = "Tools/PixelArt/v2/sides/out/";
    private const string SideAssets = "Assets/Resources/" + EnemySideSprites.Folder;
    private const int SideRoom = 160; // the cells of the sides are this much wider: a sword that points forward needs it
    private const long SidePixels = 58_000_000; // what surely fits in one texture of 8192x8192
    private static readonly int[] SideAngles = { 45, 90, 135, 180 };
    private static bool onlySides;

    private static readonly Action[] WithSides =
    {
        ImportSoldier, ImportThief, ImportArcher, ImportBrute, ImportBigKnight, ImportShieldGuard,
        ImportPlagueDoctor, ImportBellMonk, ImportCrossbowman, ImportTorchPeasant, ImportMegaphone, ImportStrayDog,
    };

    [MenuItem("Tools/Enemies/Import Everyone, Front and Eight Sides")]
    public static void ImportEveryone()
    {
        foreach (Action import in WithSides) { import(); }
        ImportEightSides();
        ImportBloodLayers();
    }

    [MenuItem("Tools/Enemies/Import Eight Sides (all enemies)")]
    public static void ImportEightSides()
    {
        onlySides = true;
        try { foreach (Action import in WithSides) { import(); } }
        finally { onlySides = false; }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Enemies/Import Blood Layers (Big Knight, Stray Dog, Megaphone)")]
    public static void ImportBloodLayers()
    {
        onlyBlood = true;
        try { ImportBigKnight(); ImportStrayDog(); ImportMegaphone(); }
        finally { onlyBlood = false; }
        AssetDatabase.SaveAssets();
    }

    private static bool onlyBlood;

    /// <summary>Only the blood, for enemies without health versions of their own: front and sides together, one asset for each level.
    /// Every sprite has its place in the wide cell of the sides, so it lies exactly on the body.</summary>
    private static void ImportBlood(Character c, Dictionary<string, Motion> motions, Vector2Int cell)
    {
        Version clean = c.versions[0];
        var wide = new Vector2Int(cell.x + SideRoom, cell.y);
        string[] anims = c.map.Where(m => m.clip != null).Select(m => m.anim).ToArray();
        int[] angles = new[] { 0 }.Concat(SideAngles).ToArray();
        Dictionary<string, Sprite> front = AssetDatabase.LoadAllAssetsAtPath(clean.sprites).OfType<Sprite>().ToDictionary(s => s.name);
        CreateFolder(SideAssets.TrimEnd('/'));
        foreach (var (render, level) in new[] { (clean.render + "_67HP", 1), (clean.render + "_34HP", 2) })
        {
            string look = Path.GetFileNameWithoutExtension(clean.sprites) + EnemySideSprites.Blood(level), sheet = clean.sprites.Replace(".png", EnemySideSprites.Blood(level));
            var made = new Dictionary<string, Sprite>();
            var page = new List<Frame>();
            int pages = 0;
            void Finish()
            {
                if (page.Count == 0) { return; }
                foreach (var s in ImportSprites(page, $"{sheet}{(++pages > 1 ? "_" + pages : "")}.png", clean.sprites, true, wide, true)) { made[s.Key] = s.Value; }
                page.Clear();
            }
            foreach (int angle in angles)
            {
                var frames = new List<Frame>();
                foreach (string anim in anims)
                {
                    string name = angle == 0 ? $"{render}_{anim}" : $"{render}_{anim}@{angle}", folder = angle == 0 ? c.Source : $"{SideSheets}{c.name}/";
                    foreach (Frame f in ReadFrames($"{folder}{name}.png", name, motions[anim].frames, angle == 0 ? cell : wide, true))
                    {
                        if (angle == 0) { f.box.x += SideRoom / 2; }
                        frames.Add(f);
                    }
                }
                if (page.Concat(frames).Sum(f => (long)(f.box.width + Gap) * (f.box.height + Gap)) > SidePixels) { Finish(); }
                page.AddRange(frames);
            }
            Finish();

            string path = $"{SideAssets}{look}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EnemySideSprites>(path);
            bool isNew = asset == null;
            if (isNew) { asset = ScriptableObject.CreateInstance<EnemySideSprites>(); }
            asset.clips = anims.Select(anim => new EnemySideSprites.Clip
            {
                name = anim,
                front = Enumerable.Range(0, motions[anim].frames).Select(i => front[$"{clean.render}_{anim}_{i}"]).ToArray(),
                sides = angles.SelectMany(a => Enumerable.Range(0, motions[anim].frames).Select(i => made[a == 0 ? $"{render}_{anim}_{i}" : $"{render}_{anim}@{a}_{i}"])).ToArray(),
            }).ToArray();
            if (isNew) { AssetDatabase.CreateAsset(asset, path); } else { EditorUtility.SetDirty(asset); }
            AssetDatabase.SaveAssetIfDirty(asset);
            Debug.Log($"[CharacterSheetImporter] {look}: {anims.Length} animations have blood, {pages} textures");
        }
        EditorUtility.UnloadUnusedAssetsImmediate();
    }

    private static void ImportSides(Character c, Dictionary<string, Motion> motions, Vector2Int cell)
    {
        var wide = new Vector2Int(cell.x + SideRoom, cell.y);
        string[] anims = c.map.Where(m => m.clip != null).Select(m => m.anim).ToArray();
        CreateFolder(SideAssets.TrimEnd('/'));
        foreach (Version v in c.versions)
        {
            string look = Path.GetFileNameWithoutExtension(v.sprites), sheet = v.sprites.Replace(".png", "_sides");
            var made = new Dictionary<string, Sprite>();
            var page = new List<Frame>();
            int pages = 0;
            void Finish()
            {
                if (page.Count == 0) { return; }
                foreach (var s in ImportSprites(page, $"{sheet}{++pages}.png", v.sprites, true, wide, true)) { made[s.Key] = s.Value; }
                page.Clear();
            }
            foreach (int angle in SideAngles)
            {
                var frames = new List<Frame>();
                foreach (string anim in anims)
                {
                    string name = $"{v.render}_{anim}@{angle}";
                    frames.AddRange(ReadFrames($"{SideSheets}{c.name}/{name}.png", name, motions[anim].frames, wide, true)); // a blood layer can be out of view
                }
                if (page.Concat(frames).Sum(f => (long)(f.box.width + Gap) * (f.box.height + Gap)) > SidePixels) { Finish(); }
                page.AddRange(frames);
            }
            Finish();
            for (int old = pages + 1; AssetDatabase.DeleteAsset($"{sheet}{old}.png"); old++) { }

            Dictionary<string, Sprite> front = AssetDatabase.LoadAllAssetsAtPath(v.sprites).OfType<Sprite>().ToDictionary(s => s.name);
            string path = $"{SideAssets}{look}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EnemySideSprites>(path);
            bool isNew = asset == null;
            if (isNew) { asset = ScriptableObject.CreateInstance<EnemySideSprites>(); }
            asset.clips = anims.Select(anim => new EnemySideSprites.Clip
            {
                name = anim,
                front = Enumerable.Range(0, motions[anim].frames).Select(i => front[$"{v.render}_{anim}_{i}"]).ToArray(),
                sides = SideAngles.SelectMany(a => Enumerable.Range(0, motions[anim].frames).Select(i => made[$"{v.render}_{anim}@{a}_{i}"])).ToArray(),
            }).ToArray();
            if (isNew) { AssetDatabase.CreateAsset(asset, path); } else { EditorUtility.SetDirty(asset); }
            AssetDatabase.SaveAssetIfDirty(asset);
            Debug.Log($"[CharacterSheetImporter] {look}: {anims.Length} animations have eight sides, {pages} textures");
        }
        EditorUtility.UnloadUnusedAssetsImmediate();
    }
}
