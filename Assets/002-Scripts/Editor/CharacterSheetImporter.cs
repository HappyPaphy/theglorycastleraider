using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Brings the character sheets made by Tools/PixelArt/v2 into the game, one set per health version.
/// All frames of a version are trimmed and packed into one texture; the pivot of every sprite stays at the centre of
/// its cell, so it lines up with the drawn sheets. Builds one clip per animation (lengths, speeds and loops come
/// from motions.json) and an override controller on top of the original animator.
/// The original sheets, clips and controllers are only read, never changed. Running it again updates its own files.
/// A character without original clips gets a plain controller with one state per animation.
/// </summary>
public static partial class CharacterSheetImporter
{
    private const int Gap = 2;        // empty pixels between packed frames
    private const int MaxSize = 4096; // twice this, or four times, only when a version does not fit
    private const string Art = "Assets/001-Sprite/001A-MyAsset/Character/";
    private const string Clips = "Assets/004-Animations/Enemies/";

    private class Version
    {
        public string render;    // name of the rendered sheets
        public string sprites;   // texture to write
        public string drawn;     // drawn sheet whose import settings are copied
        public string original;  // folder of the original clips and controller, null when there are none
        public string folder;    // folder for the new clips and controller
        public bool compress;    // a quarter of the memory, for characters with many large frames
        public string controller; // the controller the new one overrides; null: the one in the original folder
        public string replaces;   // the controller the prefab uses for this version; null: that same one
        public string made;       // the new override controller; null: in folder, named after the original
        public Func<string, string> rename; // the new clip's name from the original's; null: the same name
    }

    private class Character
    {
        public string name;      // folder in Tools/PixelArt/v2
        public Version[] versions;
        public (string anim, string clip)[] map; // animation in motions.json -> the original clip it replaces, null = only sprites
        public string prefab;    // optional: the enemy whose original controllers are swapped for the new ones
        public string Source => $"Tools/PixelArt/v2/{name}/";
    }

    private static Version Health(string enemy, string render, string sprites, string drawn, string health)
    {
        string original = $"{Clips}Enemy_{enemy}/Enemy_{enemy}_Front/Enemy_{enemy}_Front_{health}";
        return new Version { render = render, sprites = $"{Art}{enemy}/{sprites}_30fps.png", drawn = $"{Art}{enemy}/{drawn}.png", original = original, folder = original + "_30fps" };
    }

    [MenuItem("Tools/Enemies/Import Soldier Sheets (30 fps)")]
    public static void ImportSoldier() => Import(new Character
    {
        name = "Soldier",
        versions = new[]
        {
            Health("Soldier", "Soldier", "PixelArt-Soldier_100HP", "PixelArt-Soldier_100HP", "100%"),
            Health("Soldier", "Soldier_67HP", "PixelArt-Soldier_66HP", "PixelArt-Soldier_66HP", "67%"),
            Health("Soldier", "Soldier_34HP", "PixelArt-Soldier_33HP", "PixelArt-Soldier_33HP", "34%"),
        },
        map = new[]
        {
            ("idle", "001-Soldier_Idle"), ("walk", "002-Soldier_Run"),
            ("attack", "003-Soldier_Attack1"), ("attack2", "003-Soldier_Attack2"),
            ("block_left", "004-Soldier_BlockLeft"), ("block_right", "005-Soldier_BlockRight"),
            ("hit_left", "006-Soldier_DamageLeft"), ("hit_right", "007-Soldier_DamageRight"),
            ("kicked", "008-Soldier_Kicked"), ("parried", "009-Soldier_Parried"), ("stunned", "010-Soldier_Stunned"),
            ("executed", "011-Soldier_Executed"), ("death", "012-Soldier_Died"),
        },
    });

    [MenuItem("Tools/Enemies/Import Thief Sheets (30 fps)")]
    public static void ImportThief() => Import(new Character
    {
        name = "Thief",
        versions = new[]
        {
            Health("Thief", "Thief", "PixelArt-Thief_100HP", "PixelArt-TheifA", "100%"),
            Health("Thief", "Thief_67HP", "PixelArt-Thief_67HP", "PixelArt-Theif-67HP", "67%"),
            Health("Thief", "Thief_34HP", "PixelArt-Thief_34HP", "PixelArt-Theif-34HP", "34%"),
        },
        map = new[]
        {
            ("idle", "001-Thief_Idle"), ("walk", "002-Thief_Run"), ("attack", "003-Thief_Attack"),
            ("block_left", "004-Thief_BlockLeft"), ("block_right", "005-Thief_BlockRight"),
            ("hit_left", "006-Thief_DamageLeft"), ("hit_right", "007-Thief_DamageRight"),
            ("kicked", "008-Thief_Kicked"), ("parried", "009-Thief_Parried"), ("stunned", "010-Thief_Stunned"),
            ("executed", "011-Thief_Executed"), ("death", "012-Thief_Died"),
        },
    });

    // His blood is a transparent layer on top of him (the BloodStain children of the prefab). Both layers are cut from his own
    // sheets: the one that shows from 67% health down is drawn in Blood67 and has its clips in the folder "34%", the other one the reverse.
    [MenuItem("Tools/Enemies/Import Archer Sheets (30 fps)")]
    public static void ImportArcher() => Import(new Character
    {
        name = "Archer",
        versions = new[]
        {
            Health("Archer", "Archer", "PixelArt-Archer", "PixelArt-Archer", "100%"),
            Health("Archer", "Archer_67HP", "PixelArt-Archer-Blood67", "PixelArt-Archer-Blood67", "34%"),
            Health("Archer", "Archer_34HP", "PixelArt-Archer-Blood34", "PixelArt-Archer-Blood34", "67%"),
        },
        map = new[]
        {
            ("idle", "001-Archer_Idle"), ("walk", "002-Archer_Run"), ("attack", "003-Archer_Attack"),
            ("hit_left", "006-Archer_DamageLeft"), ("hit_right", "007-Archer_DamageRight"), ("kicked", "008-Archer_Kicked"),
            ("stunned", "010-Archer_Stunned"), ("executed", "011-Archer_Executed"), ("death", "012-Archer_Died"),
        },
        prefab = "Assets/003-Prefabs/Enemy/Enemy_Archer (1).prefab",
    });

    // One version only: the dog has no blood sheets. His folder is called "-Front", not "_Front".
    [MenuItem("Tools/Enemies/Import Stray Dog Sheets (30 fps)")]
    public static void ImportStrayDog()
    {
        string original = Clips + "Enemy_StrayDog/Enemy_StrayDog-Front/Enemy_StrayDog_Front_100%";
        Import(new Character
        {
            name = "StrayDog",
            versions = new[] { new Version { render = "StrayDog", sprites = Art + "StrayDog/PixelArt-StrayDog_30fps.png", drawn = Art + "StrayDog/PixelArt-StrayDog.png", original = original, folder = original + "_30fps" } },
            map = new[]
            {
                ("idle", "001-StrayDog_Idle"), ("walk", "001-StrayDog_Walk"), ("run", "002-StrayDog_Run"), ("attack", "003-StrayDog_Attack"),
                ("hit_left", "006-StrayDog_DamageLeft"), ("hit_right", "007-StrayDog_DamageRight"), ("kicked", "008-StrayDog_Kicked"),
                ("parried", "009-StrayDog_Parried"), ("stunned", "010-StrayDog_Stunned"), ("executed", "011-StrayDog_Executed"), ("death", "012-StrayDog_Died"),
            },
            prefab = "Assets/003-Prefabs/Enemy/Enemy_Stray Dog (1).prefab",
        });
    }

    // His blood looks are override controllers of his clean one (Enemy_Brute_0Blood), so every new version overrides that
    // controller's clips and replaces the one the prefab had in that health slot. The names keep "Damaged": EnemyThief reads his
    // hit length from the clip whose name contains it.
    [MenuItem("Tools/Enemies/Import Brute Sheets (30 fps)")]
    public static void ImportBrute()
    {
        string folder = Clips + "Enemy_Brute", clean = folder + "/Enemy_Brute_0Blood.controller";
        Version Blood(string render, string blood, string prefix, string replaces) => new Version
        {
            render = render, sprites = $"{Art}Brute/PixelArt-Brute_{blood}Blood_30fps.png", drawn = $"{Art}Brute/PixelArt-Brute_{blood}Blood_SetA.png",
            original = folder, folder = $"{folder}/{blood}Blood_30fps", controller = clean, replaces = replaces,
            made = $"{folder}/{blood}Blood_30fps/Enemy_Brute_{blood}Blood_30fps.overrideController", rename = clip => clip.Replace("Brute_", prefix + "_"),
        };
        Import(new Character
        {
            name = "Brute",
            versions = new[]
            {
                Blood("Brute", "0", "Brute", clean),
                Blood("Brute_33Blood", "33", "Brute33", folder + "/Enemy_Brute_33Blood.overrideController"),
                Blood("Brute_67Blood", "67", "Brute67", folder + "/Enemy_Brute_67Blood.overrideController"),
            },
            map = new[]
            {
                ("idle", "Brute_Idle"), ("run", "Brute_Run"), ("preattack", "Brute_PreAttack"), ("attack", "Brute_Attack"),
                ("kicked", "Brute_Kicked"), ("kicked_loop", "Brute_LoopKicked"), ("hit_left", "Brute_DamagedLeft"), ("hit_right", "Brute_DamagedRight"),
                ("block_kick", "Brute_BlockKicked"), ("block_left", "Brute_BlockSwordLeft"), ("block_right", "Brute_BlockSwordRight"),
                ("stunned", "Brute_Stunned"), ("stunned_loop", "Brute_LoopStunned"), ("death", "Brute_Died"), ("executed", "Brute_Executed"),
            },
            prefab = "Assets/003-Prefabs/Enemy/Enemy_Brute.prefab",
        });
    }

    // Only his armoured look: no prefab or script uses the unarmoured controller. The Castle Lord is a variant of this prefab,
    // so he gets the new clips too. "Parried" stays his own clip: EnemyBigKnight never enters that state.
    [MenuItem("Tools/Enemies/Import Big Knight Sheets (30 fps)")]
    public static void ImportBigKnight()
    {
        string original = Clips + "Enemy_BigKnight/Enemy_BigKnight_Front_BigKnight/Enemy_BigKnight_Front_Armor_100%";
        Import(new Character
        {
            name = "BigKnight",
            versions = new[] { new Version { render = "BigKnight", sprites = Art + "BigKnight/PixelArt-BigKnightWithArmor_30fps.png", drawn = Art + "BigKnight/PixelArt-BigKnightWithArmor.png", original = original, folder = original + "_30fps" } },
            map = new[]
            {
                ("idle", "001-Idle"), ("fall", "002-FallOpening"), ("flank", "002-Flank"), ("run", "002-Run"),
                ("attack1", "003-Attack 1"), ("attack2", "003-Attack 2"), ("attack3", "003-Attack 3"),
                ("block_left", "004-BlockLeft"), ("block_right", "005-BlockRight"), ("hit_left", "006-DamageLeft"), ("hit_right", "007-DamageRight"),
                ("death", "009-Died"), ("stunned", "010-Stunned"), ("executed", "011-Executed"), ("tired", "012-Tired"), ("kick", "013-Kick"),
            },
            prefab = "Assets/003-Prefabs/Enemy/Enemy_BigKnight (1).prefab",
        });
    }

    [MenuItem("Tools/Enemies/Import Megaphone Sheets (30 fps)")]
    public static void ImportMegaphone() => Import(new Character
    {
        name = "Megaphone",
        versions = new[] { new Version { render = "Megaphone", sprites = Art + "Megaphone/PixelArt-Megaphone_30fps.png", drawn = Art + "Soldier/PixelArt-Soldier_100HP.png", folder = Clips + "Enemy_Megaphone/Enemy_Megaphone_Front", compress = true } },
        // the clip names are the states of EnemyMegaphone.cs; "cup" is the head that flies off when he is executed
        map = new[] { "idle", "walk", "shout", "dance", "attack", "hit", "kicked", "parried", "stunned", "executed", "death" }
            .Select((a, i) => (a, $"{i + 1:000}-Megaphone_{char.ToUpper(a[0])}{a.Substring(1)}")).Append(("cup", null)).ToArray(),
    });

    [MenuItem("Tools/Enemies/Import Shield Guard Sheets (30 fps)")]
    public static void ImportShieldGuard()
    {
        Version Blood(string render, string health) => new Version
        {
            render = render, sprites = $"{Art}ShieldGuard/PixelArt-ShieldGuard_{health}HP_30fps.png", drawn = Art + "Soldier/PixelArt-Soldier_100HP.png",
            folder = $"{Clips}Enemy_ShieldGuard/Enemy_ShieldGuard_Front_{health}%", compress = true,
        };
        Import(new Character
        {
            name = "ShieldGuard",
            versions = new[] { Blood("ShieldGuard", "100"), Blood("ShieldGuard_67HP", "67"), Blood("ShieldGuard_34HP", "34") },
            // the clip names are the states of EnemyShieldGuard.cs; "head" flies off when he is executed
            map = new[] { "Idle", "Walk", "Guard", "Attack", "Block", "Kicked", "Opened", "Recover", "Parried", "HitLeft", "HitRight", "Stunned", "Executed", "Death" }
                .Select((state, i) => (Regex.Replace(state, "(?<=[a-z])(?=[A-Z])", "_").ToLowerInvariant(), $"{i + 1:000}-ShieldGuard_{state}")).Append(("head", null)).ToArray(),
        });
    }

    [MenuItem("Tools/Enemies/Import Plague Doctor Sheets (30 fps)")]
    public static void ImportPlagueDoctor()
    {
        Version Blood(string render, string health) => new Version
        {
            render = render, sprites = $"{Art}PlagueDoctor/PixelArt-PlagueDoctor_{health}HP_30fps.png", drawn = Art + "Soldier/PixelArt-Soldier_100HP.png",
            folder = $"{Clips}Enemy_PlagueDoctor/Enemy_PlagueDoctor_Front_{health}%", compress = true,
        };
        Import(new Character
        {
            name = "PlagueDoctor",
            versions = new[] { Blood("PlagueDoctor", "100"), Blood("PlagueDoctor_67HP", "67"), Blood("PlagueDoctor_34HP", "34") },
            // the clip names are the states of EnemyPlagueDoctor.cs; "head" flies off when he is executed
            map = new[] { "Idle", "Walk", "Ready", "Throw", "Kicked", "Parried", "HitLeft", "HitRight", "Stunned", "Executed", "Death" }
                .Select((state, i) => (Regex.Replace(state, "(?<=[a-z])(?=[A-Z])", "_").ToLowerInvariant(), $"{i + 1:000}-PlagueDoctor_{state}")).Append(("head", null)).ToArray(),
        });
    }

    // The Torch Peasant, the Bell Monk and the Crossbowman share their skeleton and EnemyWithStates.cs; the clip names are its states

    [MenuItem("Tools/Enemies/Import Torch Peasant Sheets (30 fps)")]
    public static void ImportTorchPeasant() => ImportWithStates("TorchPeasant", "Idle", "Walk", "Ready", "Run", "Pour", "Kicked", "HitLeft", "HitRight", "Stunned", "Executed", "Death");

    [MenuItem("Tools/Enemies/Import Bell Monk Sheets (30 fps)")]
    public static void ImportBellMonk() => ImportWithStates("BellMonk", "Idle", "Walk", "Ready", "Ring", "Strike", "Kicked", "Parried", "HitLeft", "HitRight", "Stunned", "Executed", "Death");

    [MenuItem("Tools/Enemies/Import Crossbowman Sheets (30 fps)")]
    public static void ImportCrossbowman() => ImportWithStates("Crossbowman", "Idle", "Walk", "Ready", "Shoot", "Reload", "Kicked", "Parried", "HitLeft", "HitRight", "Stunned", "Executed", "Death");

    private static void ImportWithStates(string name, params string[] states)
    {
        Version Blood(string render, string health) => new Version
        {
            render = render, sprites = $"{Art}{name}/PixelArt-{name}_{health}HP_30fps.png", drawn = Art + "Soldier/PixelArt-Soldier_100HP.png",
            folder = $"{Clips}Enemy_{name}/Enemy_{name}_Front_{health}%", compress = true,
        };
        Import(new Character
        {
            name = name,
            versions = new[] { Blood(name, "100"), Blood(name + "_67HP", "67"), Blood(name + "_34HP", "34") },
            map = states.Select((state, i) => (Regex.Replace(state, "(?<=[a-z])(?=[A-Z])", "_").ToLowerInvariant(), $"{i + 1:000}-{name}_{state}")).Append(("head", null)).ToArray(),
        });
    }

    private class Motion { public int frames, fps, repeatFrom, repeats = 1; public bool loop; }

    private class Frame { public string name; public RectInt box; public Color32[] pixels; public Vector2Int at; public Frame sameAs; }

    private static void Import(Character c)
    {
        Vector2Int cell = ReadCell(c);
        Dictionary<string, Motion> motions = ReadMotions(c);
        if (onlySides) { ImportSides(c, motions, cell); return; }
        if (onlyBlood) { ImportBlood(c, motions, cell); return; }
        var connect = new List<(string drawn, string made)>();
        foreach (Version v in c.versions)
        {
            Dictionary<string, Sprite> sprites = ImportSprites(c, v, motions, cell);
            CreateFolder(v.folder);
            var swaps = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            foreach (var (anim, clipName) in c.map.Where(x => x.clip != null))
            {
                Motion m = motions[anim];
                List<int> order = Enumerable.Range(0, m.frames).ToList();
                for (int i = 1; i < m.repeats; i++) { order.AddRange(Enumerable.Range(m.repeatFrom, m.frames - m.repeatFrom)); }
                string name = v.rename == null ? clipName : v.rename(clipName);
                AnimationClip clip = BuildClip($"{v.folder}/{name}_30fps.anim", order.Select(f => sprites[$"{v.render}_{anim}_{f}"]).ToArray(), m);
                swaps.Add(new KeyValuePair<AnimationClip, AnimationClip>(v.original == null ? null : Load<AnimationClip>($"{v.original}/{clipName}.anim"), clip));
            }
            if (v.original == null) { BuildPlainController($"{v.folder}/000-{c.name}_30fps.controller", swaps.Select(s => s.Value)); continue; }
            string controller = "000-" + Path.GetFileName(v.original);
            string drawn = v.controller ?? $"{v.original}/{controller}.controller", made = v.made ?? $"{v.folder}/{controller}_30fps.overrideController";
            BuildController(made, Load<RuntimeAnimatorController>(drawn), swaps);
            connect.Add((Reference(v.replaces ?? drawn), Reference(made)));
        }
        AssetDatabase.SaveAssets();
        if (c.prefab != null) { Connect(c.prefab, connect); }
        Debug.Log($"[CharacterSheetImporter] {c.name}: {c.versions.Length} versions with {c.map.Length} clips each are up to date");
    }

    /// <summary>How a prefab file refers to a controller: an override controller has another file id than a normal one.</summary>
    private static string Reference(string path)
    {
        string guid = AssetDatabase.AssetPathToGUID(path);
        if (string.IsNullOrEmpty(guid)) { throw new Exception("missing: " + path); }
        return $"{{fileID: {(path.EndsWith(".overrideController") ? 22100000 : 9100000)}, guid: {guid}, type: 2}}";
    }

    /// <summary>Swaps only the controller references in the prefab file, everything else in it stays as it is.</summary>
    private static void Connect(string prefab, List<(string drawn, string made)> controllers)
    {
        string before = File.ReadAllText(prefab), after = controllers.Aggregate(before, (text, c) => text.Replace(c.drawn, c.made));
        if (after == before) { return; } // already connected
        File.WriteAllText(prefab, after);
        AssetDatabase.ImportAsset(prefab);
        Debug.Log("[CharacterSheetImporter] connected: " + prefab);
    }

    private static void CreateFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        CreateFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset != null ? asset : throw new Exception("missing: " + path);
    }

    private static Vector2Int ReadCell(Character c)
    {
        Match m = Regex.Match(File.ReadAllText($"{c.Source}{c.name}.json"), "\"cell\": \\[(\\d+), (\\d+)\\]");
        if (!m.Success) { throw new Exception(c.name + ".json: \"cell\": [width, height] is missing"); }
        return new Vector2Int(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    private static Dictionary<string, Motion> ReadMotions(Character c)
    {
        string text = File.ReadAllText(c.Source + "motions.json");
        var motions = new Dictionary<string, Motion>();
        Match drawn = Regex.Match(File.ReadAllText($"{c.Source}{c.name}.json"), "\"pictures\": (\\d+)"); // pictures for every frame of motions.json: 2 makes 60 fps out of 30
        int more = drawn.Success ? int.Parse(drawn.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
        foreach (var (anim, _) in c.map)
        {
            Match m = Regex.Match(text, $"\"{anim}\": \\{{\"frames\": (\\d+), \"fps\": (\\d+)([^\\n]*)\"keys\"");
            if (!m.Success) { throw new Exception("not in motions.json: " + anim); }
            int Number(Group g) => int.Parse(g.Value, CultureInfo.InvariantCulture);
            var motion = new Motion { frames = Number(m.Groups[1]) * more, fps = Number(m.Groups[2]) * more, loop = !m.Groups[3].Value.Contains("\"loop\": false") };
            Match repeat = Regex.Match(m.Groups[3].Value, "\"repeat\": \\[(\\d+), (\\d+)\\]"); // an opening, then a part that repeats
            if (repeat.Success) { (motion.repeatFrom, motion.repeats) = (Number(repeat.Groups[1]) * more, Number(repeat.Groups[2])); }
            motions[anim] = motion;
        }
        return motions;
    }

    // ---------- sprites ----------

    private static Dictionary<string, Sprite> ImportSprites(Character c, Version v, Dictionary<string, Motion> motions, Vector2Int cell)
    {
        List<Frame> frames = c.map.SelectMany(m => ReadFrames($"{c.Source}{v.render}_{m.anim}.png", $"{v.render}_{m.anim}", motions[m.anim].frames, cell)).ToList();
        return ImportSprites(frames, v.sprites, v.drawn, v.compress || motions.Values.Any(m => m.fps > 40), cell);
    }

    private static Dictionary<string, Sprite> ImportSprites(List<Frame> frames, string path, string drawn, bool compress, Vector2Int cell, bool rectangles = false)
    {
        Vector2Int size = Pack(frames);

        var pixels = new Color32[size.x * size.y];
        foreach (Frame f in frames.Where(f => f.sameAs == null))
        {
            for (int y = 0; y < f.box.height; y++) { Array.Copy(f.pixels, y * f.box.width, pixels, (f.at.y + y) * size.x + f.at.x, f.box.width); }
        }
        var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        if (AssetImporter.GetAtPath(path) == null) { AssetDatabase.ImportAsset(path); } // a known texture is imported once, at the end

        // same texture settings as the drawn sheet: pixels per unit, filter, mesh type
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var settings = new TextureImporterSettings();
        ((TextureImporter)AssetImporter.GetAtPath(drawn)).ReadTextureSettings(settings);
        settings.spriteMode = (int)SpriteImportMode.Multiple;
        if (rectangles) { settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteGenerateFallbackPhysicsShape = false; } // outlines for thousands of sprites take Unity minutes
        importer.SetTextureSettings(settings);
        importer.textureType = TextureImporterType.Sprite;
        TextureImporterPlatformSettings platform = importer.GetDefaultPlatformTextureSettings();
        platform.maxTextureSize = Mathf.NextPowerOfTwo(Math.Max(MaxSize, Math.Max(size.x, size.y)));
        platform.textureCompression = compress ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        platform.compressionQuality = 0; // fast: these textures are so big that the normal setting takes minutes for each
        importer.SetPlatformTextureSettings(platform);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider data = factory.GetSpriteEditorDataProviderFromObject(importer);
        data.InitSpriteEditorDataProvider();
        Dictionary<string, GUID> ids = data.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID); // keep references on a re-import
        SpriteRect[] rects = frames.Select(f => new SpriteRect
        {
            name = f.name,
            spriteID = ids.TryGetValue(f.name, out GUID id) ? id : GUID.Generate(),
            rect = new Rect((f.sameAs ?? f).at, f.box.size),
            alignment = SpriteAlignment.Custom,
            pivot = new Vector2((cell.x / 2f - f.box.x) / f.box.width, (cell.y / 2f - f.box.y) / f.box.height),
        }).ToArray();
        data.SetSpriteRects(rects);
        data.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        data.Apply();
        importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
    }

    /// <summary>The frames of a rendered sheet (cells left to right, top to bottom), cut down to what is drawn.</summary>
    private static IEnumerable<Frame> ReadFrames(string path, string name, int count, Vector2Int cell, bool mayBeEmpty = false)
    {
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!sheet.LoadImage(File.ReadAllBytes(path))) { throw new Exception("not an image: " + path); }
        int width = sheet.width, height = sheet.height, columns = width / cell.x;
        Color32[] all = sheet.GetPixels32();
        UnityEngine.Object.DestroyImmediate(sheet);
        if (width % cell.x != 0 || height % cell.y != 0 || columns * (height / cell.y) < count) { throw new Exception($"{path}: unexpected size {width}x{height}"); }

        for (int i = 0; i < count; i++)
        {
            int left = i % columns * cell.x, bottom = height - (i / columns + 1) * cell.y;
            int x0 = cell.x, y0 = cell.y, x1 = -1, y1 = -1;
            for (int y = 0; y < cell.y; y++)
            {
                for (int x = 0; x < cell.x; x++)
                {
                    if (all[(bottom + y) * width + left + x].a == 0) { continue; }
                    (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
                }
            }
            if (x1 < 0 && mayBeEmpty) { (x0, x1, y0, y1) = (cell.x / 2, cell.x / 2 + 1, cell.y / 2, cell.y / 2 + 1); } // out of view: a tiny clear sprite
            if (x1 < 0) { throw new Exception($"{path}: frame {i} is empty"); }
            var box = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            var pixels = new Color32[box.width * box.height];
            for (int y = 0; y < box.height; y++) { Array.Copy(all, (bottom + box.y + y) * width + left + box.x, pixels, y * box.width, box.width); }
            yield return new Frame { name = $"{name}_{i}", box = box, pixels = pixels };
        }
    }

    /// <summary>Places the frames in rows, tallest first, in the smallest texture that holds them. Equal frames share a place.</summary>
    private static Vector2Int Pack(List<Frame> frames)
    {
        var seen = new Dictionary<Hash128, Frame>();
        foreach (Frame f in frames)
        {
            var hash = new Hash128();
            hash.Append(f.box.width);
            hash.Append(f.pixels);
            if (!seen.TryAdd(hash, f)) { f.sameAs = seen[hash]; }
        }
        List<Frame> order = seen.Values.OrderByDescending(f => f.box.height).ThenByDescending(f => f.box.width).ToList();

        int Place(int width) // returns the height used
        {
            int x = Gap, y = Gap, row = 0;
            foreach (Frame f in order)
            {
                if (x + f.box.width + Gap > width) { (x, y, row) = (Gap, y + row + Gap, 0); }
                f.at = new Vector2Int(x, y);
                x += f.box.width + Gap;
                row = Math.Max(row, f.box.height);
            }
            return (y + row + Gap + 3) / 4 * 4;
        }

        int Best(int limit) => Enumerable.Range(4, limit / 256 - 3).Select(i => i * 256).Where(w => Place(w) <= limit).OrderBy(w => (long)w * Place(w)).FirstOrDefault();

        int best = Best(MaxSize);
        if (best == 0) { best = Best(MaxSize * 2); }
        if (best == 0) { best = Best(MaxSize * 4); }
        if (best == 0) { throw new Exception("too many frames for one texture"); }
        return new Vector2Int(best, Place(best));
    }

    // ---------- animation ----------

    private static AnimationClip BuildClip(string path, Sprite[] sprites, Motion motion)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) { clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path) }; }
        clip.ClearCurves();
        clip.frameRate = motion.fps;
        ObjectReferenceKeyframe[] keys = sprites.Select((sprite, i) => new ObjectReferenceKeyframe { time = i / (float)motion.fps, value = sprite }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = motion.loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (isNew) { AssetDatabase.CreateAsset(clip, path); } else { EditorUtility.SetDirty(clip); }
        return clip;
    }

    private static void BuildController(string path, RuntimeAnimatorController original, List<KeyValuePair<AnimationClip, AnimationClip>> swaps)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        bool isNew = controller == null;
        if (isNew) { controller = new AnimatorOverrideController(); }
        controller.runtimeAnimatorController = original;
        controller.ApplyOverrides(swaps);
        if (isNew) { AssetDatabase.CreateAsset(controller, path); } else { EditorUtility.SetDirty(controller); }
    }

    private static void BuildPlainController(string path, IEnumerable<AnimationClip> clips)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) { controller = AnimatorController.CreateAnimatorControllerAtPath(path); }
        AnimatorStateMachine states = controller.layers[0].stateMachine;
        foreach (AnimationClip clip in clips)
        {
            string name = clip.name.Split('_')[1]; // 001-Megaphone_Idle_30fps -> Idle
            AnimatorState state = states.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            if (state == null) { state = states.AddState(name); }
            state.motion = clip;
        }
        EditorUtility.SetDirty(controller);
    }
}
