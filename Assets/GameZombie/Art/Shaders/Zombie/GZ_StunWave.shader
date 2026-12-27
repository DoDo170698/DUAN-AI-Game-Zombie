// The wave of a bursting speaker: one flat quad whose edge is the reach of the stun when it is full size.
Shader "GameZombie/Stun Wave"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "StunWave"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -4, -4
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; nointerpolation float2 size : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS.xz * 2;
                // Strength in the height of the flat quad, radius in metres.
                output.size = float2(UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m00 * 0.5);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Metres behind the front: a sharp edge outside, a tail of a metre and a half inside.
                float behind = (1 - length(input.local)) * input.size.y;
                half front = smoothstep(0, 0.12, behind) * exp(-3.2 * max(0, behind - 0.12));
                return half4(half3(1.0, 0.8, 0.52) * front * input.size.x, 1);
            }
            ENDHLSL
        }
    }
}
