Shader "Hidden/ScrapSprawl/PixelatedShadowOverlay"
{
	SubShader
	{
		Tags { "RenderPipeline" = "UniversalPipeline" }

		Pass
		{
			ZWrite Off
			ZTest Always
			Cull Off

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile_fragment _ _SHADOWS_SOFT

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
			#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float _PixelSize;
				float _ShadowStrength;
				float _DitherAmount;
			CBUFFER_END

			half4 Frag(Varyings input) : SV_Target
			{
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

				float2 uv = input.texcoord;
				half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
				float rawDepth = SampleSceneDepth(uv);
				if (Linear01Depth(rawDepth, _ZBufferParams) >= 0.9999)
					return color;

				float pixelSize = max(round(_PixelSize), 1.0);
				float2 screenSize = _ScreenParams.xy;
				float2 cell = floor(uv * screenSize / pixelSize);
				float2 pixelCenter = cell * pixelSize + pixelSize * 0.5;
				float2 shadowUV = clamp(pixelCenter / screenSize, 0.5 / screenSize, 1.0 - 0.5 / screenSize);
				float shadowDepth = SampleSceneDepth(shadowUV);
				if (Linear01Depth(shadowDepth, _ZBufferParams) >= 0.9999)
					return color;

				float3 positionWS = ComputeWorldSpacePosition(shadowUV, shadowDepth, UNITY_MATRIX_I_VP);
				float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
				Light mainLight = GetMainLight(shadowCoord);
				float noise = frac(52.9829189 * frac(dot(cell, float2(0.06711056, 0.00583715))));
				float threshold = lerp(0.5, noise, saturate(_DitherAmount));
				float shadowCoverage = 1.0 - mainLight.shadowAttenuation;
				float ditheredShadow = step(threshold, shadowCoverage);
				float shadow = lerp(1.0, mainLight.shadowAttenuation, ditheredShadow * saturate(_ShadowStrength));

				return half4(color.rgb * shadow, color.a);
			}
			ENDHLSL
		}
	}
}
