using System;
using UnityEngine;

/// <summary>
/// Look settings for GraphicsExtras (Assets/Resources/Rendering/GraphicsExtras.asset). Every part has its own
/// on/off box; changes show at once in Play mode. Nothing here edits prefabs, scenes, materials or sprites.
/// (The sharp pixels are not here: they're Render Scale + Upscaling Filter on Assets/Settings/PC_RPAsset.)
/// </summary>
[CreateAssetMenu(menuName = "Rendering/Graphics Extras Settings")]
public class GraphicsExtrasSettings : ScriptableObject
{
    [Tooltip("Material for the glow, embers, dust and ground shadows (URP's Sprite-Unlit-Default).")]
    public Material spriteMaterial;

    [Header("Living torches")]
    public bool livingTorches = true;
    [Tooltip("The flame drawings of the front torch, in order (not the unlit one).")]
    public Sprite[] flameFrames;
    [Range(1f, 20f)] public float flameFps = 9f;
    [Tooltip("How much the torch light brightens and dims (0 = steady).")]
    [Range(0f, 0.5f)] public float flicker = 0.14f;
    [Range(0.5f, 12f)] public float flickerSpeed = 5f;
    [Tooltip("Pixel glow behind the flame. Alpha = strength.")]
    public Color glowColor = new Color(1f, 0.4f, 0.1f, 0.3f);
    [Tooltip("Glow size, in torch heights.")]
    [Range(0f, 4f)] public float glowSize = 1.6f;
    [Tooltip("Embers per second from each nearby torch (0 = none).")]
    [Range(0f, 10f)] public float embersPerSecond = 2.5f;
    public Color emberHot = new Color(1f, 0.75f, 0.3f);
    public Color emberCold = new Color(1f, 0.4f, 0.1f);

    [Header("Air and depth (dungeon floors only)")]
    public bool airAndDepth = true;
    [Tooltip("One entry per area: 0 = Prison, 1 = Maze Yard, 2 = Castle.")]
    public AreaAir[] areas = new AreaAir[0];
    [Range(0, 300)] public int dustCount = 140;

    [Header("Enemy ground shadows")]
    public bool enemyShadows = true;
    [Tooltip("What a shadow can land on.")]
    public LayerMask shadowGround = 1 | (1 << 8) | (1 << 10);
    [Range(0f, 1f)] public float shadowStrength = 0.95f;
    [Tooltip("Shadow width compared with the enemy's body width.")]
    [Range(0.5f, 4f)] public float shadowSize = 2.2f;

    [Serializable]
    public class AreaAir
    {
        public string name;
        [Tooltip("Colour far walls fade to.")] public Color hazeColor = Color.black;
        public float hazeStart = 2f;
        [Tooltip("Metres until only the haze colour is left (keep it long, so enemies and exits stay visible).")]
        public float hazeEnd = 30f;
        [Tooltip("Colour of the floating dust (alpha = how visible).")] public Color dustColor = new Color(1f, 0.85f, 0.65f, 0.35f);
        [Tooltip("Tint on this area's directional lights (white = unchanged).")] public Color moonTint = Color.white;
    }
}
