using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates Resources/UI/UISkin.asset from your own UI art - the sprites and fonts the pause / main menus use:
///   panels  : UIPanel_Button_Rectangle_3 tinted dark (like the pause menu panels)
///   buttons : UIPanel_Button_Rectangle_Orange (grey tint, full colour when highlighted, like the pause buttons)
///   fonts   : Olondona (titles), ThaleahFat (text and buttons)
/// Code-built screens (Camp, Settings, Game Over, run results) use it. Never overwrites an existing skin.
/// </summary>
public static class UISkinBuilder
{
    private const string SkinPath = "Assets/Resources/UI/UISkin.asset";
    private const string UI = "Assets/001-Sprite/001A-MyAsset/UI/";

    [MenuItem("Tools/UI/Build UI Skin")]
    public static void BuildMenu()
    {
        UISkin skin = EnsureSkin();
        Selection.activeObject = skin;
    }

    public static UISkin EnsureSkin()
    {
        UISkin skin = AssetDatabase.LoadAssetAtPath<UISkin>(SkinPath);
        if (skin != null) { return skin; }

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) { AssetDatabase.CreateFolder("Assets", "Resources"); }
        if (!AssetDatabase.IsValidFolder("Assets/Resources/UI")) { AssetDatabase.CreateFolder("Assets/Resources", "UI"); }

        skin = ScriptableObject.CreateInstance<UISkin>();
        skin.panelSprite = SpriteNamed(UI + "UIPanel_Button_Rectangle.png", "UIPanel_Button_Rectangle_3");
        skin.buttonSprite = SpriteNamed(UI + "UIPanel_Button_Rectangle_Orange.png", null);
        skin.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/020-Others/Font/OldLondon/Olondona SDF.asset");
        skin.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/020-Others/Font/Thaleah/ThaleahFat_TTF SDF.asset");
        skin.buttonFont = skin.bodyFont;
        AssetDatabase.CreateAsset(skin, SkinPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[UISkin] created {SkinPath} (panel {Name(skin.panelSprite)}, button {Name(skin.buttonSprite)}, fonts {Name(skin.titleFont)} / {Name(skin.bodyFont)})");
        return skin;
    }

    private static Sprite SpriteNamed(string path, string name)
    {
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
        if (sprites.Length == 0) { return null; }
        return name == null ? sprites[0] : sprites.FirstOrDefault(s => s.name == name) ?? sprites[0];
    }

    private static string Name(Object o) => o != null ? o.name : "MISSING";
}
