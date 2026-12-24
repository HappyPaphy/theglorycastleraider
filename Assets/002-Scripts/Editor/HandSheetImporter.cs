using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The player's own hands and kicking leg, made by Tools/PixelArt/v2/PlayerHand. One packed texture per weapon, clips for the
/// UI Image of the hand, and copies of the original hand controllers with the new clips in the same states. (Override controllers
/// would keep the original clips, and with them the original textures, in memory.) The originals are only read. It also puts the new controllers into the weapon prefabs and the player's foot.
/// </summary>
public static partial class CharacterSheetImporter
{
    private const string HandSource = "Tools/PixelArt/v2/PlayerHand/";
    private const string HandArt = "Assets/001-Sprite/001A-MyAsset/Hand/Smooth/";
    private const string HandClips = "Assets/004-Animations/Hands/";
    private const string HandDrawn = "Assets/001-Sprite/001A-MyAsset/Hand/HandSword-OneHanded/PixelArt_HandSword_OneHanded.png"; // its import settings are copied
    private const float RestSeconds = 60f; // the breathing after the weapon is raised

    private class Grip
    {
        public string set;                          // rendered set
        public string drawn;                        // original controller
        public string on;                           // controller with the states, when the original one is an override; null: drawn
        public (string state, string move)[] map;   // state -> rendered move ("set/move" for one of another set)
    }

    [MenuItem("Tools/Player/Import Smooth Hands")]
    public static void ImportHands()
    {
        const string oneHanded = HandClips + "HandSword-OneHanded/HandSword-OneHanded.controller", twoHanded = HandClips + "HandSword-TwoHanded/HandSword-TwoHanded.controller";
        (string, string)[] Combo(string third, string guard) => new[]
        {
            ("Idle", "raise"), ("Press1", "slash1"), ("Press2", "slash2"), ("Press3", third), ("Block", guard),
            ("Hold1", "slash1"), ("Hold2", "slash2"), ("Hold3", third), ("Execute", "slash1"), // these states are not used by the game
        };
        var shield = new[] { ("Idle", "raise"), ("Block", "guard") };
        var fire = new[] { ("Idle", "raise"), ("Press1", "slash1") };
        var textures = new (string name, Grip[] grips)[]
        {
            ("Sword", new[]
            {
                new Grip { set = "Sword1H", drawn = oneHanded, map = Combo("slash1", "guard") },
                new Grip { set = "Sword2H", drawn = twoHanded, map = Combo("slash1", "guard") },
            }),
            ("Dagger", new[] { new Grip { set = "Dagger", drawn = HandClips + "HandDagger-OneHanded/HandDagger-OneHanded.overrideController", on = oneHanded, map = Combo("slash1", "guard") } }),
            ("Spear", new[]
            {
                new Grip { set = "Spear1H", drawn = HandClips + "HandSpear-OneHanded/HandSpear-OneHanded.overrideController", on = oneHanded, map = Combo("slash3", "Sword1H/guard") },
                new Grip { set = "Spear2H", drawn = HandClips + "HandSpear-TwoHanded/HandSpear-TwoHanded.overrideController", on = twoHanded, map = Combo("slash3", "guard") },
            }),
            ("Shield", new[]
            {
                new Grip { set = "Shield1H", drawn = HandClips + "WoodenShield-OneHanded/WoodenShield-OneHanded.controller", map = shield },
                new Grip { set = "Shield2H", drawn = HandClips + "WoodenShield-TwoHanded/WoodenShield-TwoHanded.controller", map = shield },
            }),
            ("Fire", new[]
            {
                new Grip { set = "Fire1H", drawn = HandClips + "Dimmed-OneHanded/DimmedHand-OneHanded.controller", map = fire },
                new Grip { set = "Fire2H", drawn = HandClips + "Dimmed-TwoHanded/DimmedHand-TwoHanded.controller", map = fire },
            }),
            ("Kick", new[] { new Grip { set = "Kick", drawn = "Assets/004-Animations/Foot/FootAnimationController.controller", map = new[] { ("Kick", "kick") } } }),
        };

        var cell = new Vector2Int(722, 543);
        var clips = new Dictionary<string, AnimationClip>(); // "set/move"
        var connect = new List<(string, string)>();
        foreach (var (name, grips) in textures)
        {
            var moves = grips.ToDictionary(g => g, g => ReadMoves(g.set));
            List<Frame> frames = grips.SelectMany(g => moves[g].SelectMany(m => ReadFrames($"{HandSource}{g.set}_{m.Key}.png", $"{g.set}_{m.Key}", m.Value.frames, cell, true))).ToList();
            Dictionary<string, Sprite> sprites = ImportSprites(frames, $"{HandArt}PixelArt_Hands_{name}.png", HandDrawn, true, cell);
            foreach (Grip g in grips)
            {
                string folder = g.set == "Kick" ? "Assets/004-Animations/Foot/Smooth" : HandClips + "Smooth/" + g.set;
                CreateFolder(folder);
                Sprite[] Frames(string move) => Enumerable.Range(0, moves[g][move].frames).Select(i => sprites[$"{g.set}_{move}_{i}"]).ToArray();
                foreach (string move in moves[g].Keys.Where(m => m != "rest"))
                {
                    int fps = moves[g][move].fps;
                    var keys = Frames(move).Select((s, i) => new ObjectReferenceKeyframe { time = i / (float)fps, value = s }).ToList();
                    if (move == "raise") { keys.AddRange(Breathing(Frames("rest"), keys.Count / (float)fps, moves[g]["rest"].fps)); }
                    clips[$"{g.set}/{move}"] = BuildHandClip($"{folder}/{g.set}_{move}.anim", keys.ToArray(), fps);
                }

                string made = $"{folder}/{g.set}.controller";
                if (AssetDatabase.LoadAssetAtPath<AnimatorController>(made) == null && !AssetDatabase.CopyAsset(g.on ?? g.drawn, made)) { throw new Exception("Could not copy " + g.drawn); }
                var controller = Load<AnimatorController>(made);
                ChildAnimatorState[] states = controller.layers.SelectMany(l => l.stateMachine.states).ToArray();
                foreach (var (state, move) in g.map)
                {
                    AnimatorState found = states.FirstOrDefault(s => s.state.name == state).state;
                    if (found == null) { throw new Exception($"{g.set}: no state {state}"); }
                    found.motion = clips[move.Contains('/') ? move : $"{g.set}/{move}"];
                    EditorUtility.SetDirty(found);
                }
                connect.Add((Reference(g.drawn), Reference(made)));
            }
        }
        AssetDatabase.SaveAssets();
        foreach (string prefab in new[] { "ShortSword", "Dagger", "Spear", "WoodenShield" }.Select(w => $"Assets/003-Prefabs/Weapons/Weapon_{w}.prefab")
                     .Append("Assets/003-Prefabs/Weapons/Pyromancy_DimmedHand.prefab").Append("Assets/003-Prefabs/Player.prefab")) { Connect(prefab, connect); }
        Debug.Log($"[CharacterSheetImporter] the player's hands are up to date: {clips.Count} clips, {connect.Count} controllers");
    }

    private static Dictionary<string, Motion> ReadMoves(string set) =>
        Regex.Matches(File.ReadAllText($"{HandSource}{set}_motions.json"), "\"(\\w+)\":\\{\"frames\":(\\d+),\"fps\":(\\d+)").Cast<Match>().ToDictionary(m => m.Groups[1].Value,
            m => new Motion { frames = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), fps = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) });

    /// <summary>Half a breath, played up and down again and again; it ends on the resting pose.</summary>
    private static IEnumerable<ObjectReferenceKeyframe> Breathing(Sprite[] half, float start, int fps)
    {
        int breath = half.Length * 2 - 2, count = Mathf.RoundToInt(RestSeconds * fps / breath) * breath;
        for (int i = 0; i <= count; i++)
        {
            int step = i % breath;
            yield return new ObjectReferenceKeyframe { time = start + i / (float)fps, value = half[step < half.Length ? step : breath - step] };
        }
    }

    private static AnimationClip BuildHandClip(string path, ObjectReferenceKeyframe[] keys, int fps)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) { clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path) }; }
        clip.ClearCurves();
        clip.frameRate = fps;
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite"), keys);
        if (isNew) { AssetDatabase.CreateAsset(clip, path); } else { EditorUtility.SetDirty(clip); }
        return clip;
    }
}
