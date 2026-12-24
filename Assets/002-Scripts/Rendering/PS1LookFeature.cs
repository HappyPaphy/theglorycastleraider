using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// PS1 look for the whole 3D picture (world, enemies, hands): soft composite-video blur and 15-bit colour with
/// the console's ordered dither. Runs once per frame on the last camera of the stack, at the low render
/// resolution, before the picture is upscaled to the screen (set the URP asset's Upscaling Filter to Bilinear
/// for the soft PS1 upscale, Automatic / Point for crisp pixels). Screen-space UI (HUD, menus) is not affected.
/// Lives on PC_Renderer (added by Tools > Rendering > Add PS1 Look); tune it there.
/// </summary>
public class PS1LookFeature : ScriptableRendererFeature
{
    [Serializable]
    public class Settings
    {
        [Tooltip("Turn the whole effect on / off.")]
        public bool enabled = true;
        [Tooltip("Soft TV-signal blur (mostly sideways). 0 = sharp.")]
        [Range(0f, 1f)] public float blur = 0.55f;
        [Tooltip("Colour depth per channel in bits. 5 = PS1 (15-bit colour). 8 = no banding.")]
        [Range(2, 8)] public int colorBits = 5;
        [Tooltip("Ordered dither strength (the PS1 checker pattern in gradients). 0 = flat banding.")]
        [Range(0f, 1f)] public float dither = 1f;
        [Tooltip("When in the frame it runs (after post-processing = on the finished picture).")]
        public RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingPostProcessing;
        [Tooltip("Also show it in the Scene view.")]
        public bool showInSceneView = false;
    }

    public Settings settings = new Settings();
    [Tooltip("Hidden/PS1Look (assigned automatically; keeps the shader in builds).")]
    public Shader shader;

    /// <summary>Game-side switch (e.g. a Settings option). The feature's own Enabled box must also be on.</summary>
    public static bool RuntimeEnabled = true;

    private Material material;
    private PS1Pass pass;

    private static readonly int BlurId = Shader.PropertyToID("_Blur");
    private static readonly int LevelsId = Shader.PropertyToID("_Levels");
    private static readonly int DitherId = Shader.PropertyToID("_Dither");

    public override void Create()
    {
        pass = new PS1Pass { renderPassEvent = settings.injectionPoint };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!settings.enabled || !RuntimeEnabled) { return; }

        CameraData cam = renderingData.cameraData;
        bool game = cam.cameraType == CameraType.Game;
        bool scene = cam.cameraType == CameraType.SceneView && settings.showInSceneView;
        if (!game && !scene) { return; }
        if (!cam.resolveFinalTarget) { return; }                       // once, on the last camera of the stack
        if (game && cam.camera.targetTexture != null) { return; }      // not minimap / render-texture cameras

        if (material == null)
        {
            Shader s = shader != null ? shader : Shader.Find("Hidden/PS1Look");
            if (s == null) { return; }
            material = CoreUtils.CreateEngineMaterial(s);
        }
        material.SetFloat(BlurId, settings.blur);
        material.SetFloat(LevelsId, settings.colorBits >= 8 ? 0f : (1 << settings.colorBits) - 1);
        material.SetFloat(DitherId, settings.dither);

        pass.renderPassEvent = settings.injectionPoint;
        pass.material = material;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
    }

    private class PS1Pass : ScriptableRenderPass
    {
        public Material material;

        public PS1Pass()
        {
            requiresIntermediateTexture = true; // needs to read the camera picture (not the back buffer)
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null) { return; }
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) { return; }

            TextureHandle source = resources.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_PS1Look";
            desc.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            var blit = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
            renderGraph.AddBlitPass(blit, "PS1 Look");
            resources.cameraColor = destination; // later passes (and the final upscale) use the PS1 picture
        }
    }
}
