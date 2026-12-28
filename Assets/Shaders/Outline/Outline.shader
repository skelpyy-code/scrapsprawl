Shader "ScrapSprawl/Outline"
{
    Properties
    {
        _PixelHeight ("Virtual screen height", Range(96, 720)) = 240
        _ColorSteps ("Color steps", Range(4, 64)) = 24
        _DitherStrength ("Dither strength", Range(0, 1)) = 0.65
        _Vignette ("Vignette", Range(0, 0.5)) = 0.12
        _OutlineColor ("Outline color", Color) = (0, 0, 0, 1)
        _OutlineStrength ("Outline strength", Range(0, 1)) = 1
        _OutlineWidth ("Outline width in virtual pixels", Range(0.1, 3)) = 0.5
        _DepthThreshold ("Silhouette depth threshold", Range(0.01, 0.3)) = 0.07
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "Outline"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelHeight;
                float _ColorSteps;
                float _DitherStrength;
                float _Vignette;
                float4 _OutlineColor;
                float _OutlineStrength;
                float _OutlineWidth;
                float _DepthThreshold;
            CBUFFER_END

            float Bayer2(float2 p)
            {
                float2 q = fmod(floor(p), 2.0);
                return fmod(2.0 * q.x + 3.0 * q.y, 4.0);
            }

            float SilhouetteEdge(float2 uv, float2 pixel)
            {
                float2 left = saturate(uv - float2(pixel.x, 0));
                float2 right = saturate(uv + float2(pixel.x, 0));
                float2 down = saturate(uv - float2(0, pixel.y));
                float2 up = saturate(uv + float2(0, pixel.y));
                float centerDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float closestNeighborDepth = min(
                    min(LinearEyeDepth(SampleSceneDepth(left), _ZBufferParams),
                        LinearEyeDepth(SampleSceneDepth(right), _ZBufferParams)),
                    min(LinearEyeDepth(SampleSceneDepth(down), _ZBufferParams),
                        LinearEyeDepth(SampleSceneDepth(up), _ZBufferParams)));

                float relativeDepthDelta = (centerDepth - closestNeighborDepth) / max(centerDepth, 0.1);
                return step(_DepthThreshold, relativeDepthDelta);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float2 grid = max(float2(1.0, 1.0), round(float2(_PixelHeight * aspect, _PixelHeight)));
                float2 cell = clamp(floor(input.texcoord * grid), 0.0, grid - 1.0);
                float2 uv = (cell + 0.5) / grid;
                float4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
                float outline = 0.0;
                if (_OutlineStrength > 0.0)
                    outline = SilhouetteEdge(uv, _OutlineWidth / grid);
                float dither = (4.0 * Bayer2(floor(cell / 2.0)) + Bayer2(cell) + 0.5) / 16.0 - 0.5;
                float2 centered = uv * 2.0 - 1.0;
                float shade = 1.0 - _Vignette * saturate(dot(centered, centered) * 0.5);
                float3 rgb = saturate(color.rgb * shade);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    rgb = LinearToSRGB(rgb);
                #endif
                float steps = max(2.0, _ColorSteps - 1.0);
                rgb = saturate(floor(rgb * steps + 0.5 + dither * _DitherStrength) / steps);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    rgb = SRGBToLinear(rgb);
                #endif
                rgb = lerp(rgb, _OutlineColor.rgb, saturate(outline * _OutlineStrength * _OutlineColor.a));
                return float4(rgb, color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
