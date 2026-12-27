// Laid over the puddles that belong to the level, as a second material: what the street mirror found behind them.
// In the rain the water runs together, and the mirror covers the whole street already.
Shader "GameZombie/Puddle Mirror"
{
    Properties { _BaseMap("Shape of the puddle in the alpha", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-49" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "GZ_Weather.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            // 1 while the mirror runs.
            float _GzMirrorOn;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = _GzMirrorOn > 0 ? TransformWorldToHClip(output.positionWS) : float4(2, 2, 2, 1);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * (1 - _GzWeather.x);
                // Still water is never quite still.
                half2 slope = 0.05 * half2(sin(input.positionWS.x * 7 + _Time.y * 0.9), sin(input.positionWS.z * 6 - _Time.y * 0.7));
                half4 seen = GzMirrored(GetNormalizedScreenSpaceUV(input.positionCS), slope, GetWorldSpaceNormalizeViewDir(input.positionWS), half3(0, 1, 0), 0.85) * shape;
                seen.rgb *= ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
                return seen;
            }
            ENDHLSL
        }
    }
}
