// A soft dark patch under everybody who stands on the ground: baked lamps throw no shadow of what moves. A flat quad per
// body, all of them in one instanced call.
Shader "GameZombie/Contact Shadow"
{
    SubShader
    {
        // After everything solid, before stains, smoke and sparks.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-200" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ContactShadow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -2, -2
            Blend Zero SrcColor, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; nointerpolation half strength : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS.xz * 2;
                // The quad is flat and only turns around the vertical, so its height is free to carry the strength.
                output.strength = UNITY_MATRIX_M._m11;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half inside = saturate(1 - dot(input.local, input.local));
                return half4((1 - input.strength * inside * inside * (3 - 2 * inside)).xxx, 1);
            }
            ENDHLSL
        }
    }
}
