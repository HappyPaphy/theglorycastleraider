// PS1-style picture: soft composite-video blur, 15-bit colour with the console's 4x4 ordered dither.
// Used by PS1LookFeature (a URP renderer feature on PC_Renderer); settings live on that feature.
Shader "Hidden/PS1Look"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "PS1Look"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Blur;     // 0..1  composite smear (mostly horizontal, like a TV signal)
            float _Levels;   // colour steps per channel - 1 (31 = PS1 15-bit colour), 0 = off
            float _Dither;   // 0..1  ordered dither strength

            static const float Bayer4[16] =
            {
                 0.0,  8.0,  2.0, 10.0,
                12.0,  4.0, 14.0,  6.0,
                 3.0, 11.0,  1.0,  9.0,
                15.0,  7.0, 13.0,  5.0
            };

            half3 Tap(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 texel = abs(float2(ddx(uv.x), ddy(uv.y))); // one pixel of the (low-res) picture

                half3 c = Tap(uv);

                // Composite-video blur: neighbours bleed in, much more sideways than up / down
                if (_Blur > 0.0)
                {
                    half3 l = Tap(uv - float2(texel.x, 0.0));
                    half3 r = Tap(uv + float2(texel.x, 0.0));
                    half3 u = Tap(uv + float2(0.0, texel.y));
                    half3 d = Tap(uv - float2(0.0, texel.y));
                    c = c * (1.0 - _Blur * 0.75) + (l + r) * (_Blur * 0.3) + (u + d) * (_Blur * 0.075);
                }

                // 15-bit colour (in gamma space, like the console) with the 4x4 ordered dither
                if (_Levels > 0.0)
                {
                    c = saturate(c);
                    #if !UNITY_COLORSPACE_GAMMA
                    c = LinearToSRGB(c);
                    #endif
                    uint2 p = uint2(input.positionCS.xy) & 3;
                    float t = (Bayer4[p.y * 4 + p.x] + 0.5) / 16.0 - 0.5; // -0.5 .. 0.5
                    c = floor(c * _Levels + 0.5 + t * _Dither) / _Levels;
                    #if !UNITY_COLORSPACE_GAMMA
                    c = SRGBToLinear(c);
                    #endif
                }

                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
