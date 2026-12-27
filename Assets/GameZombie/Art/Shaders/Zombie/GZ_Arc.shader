// Electricity: ribbons that ArcMesh turns to the eye. X of the texture coordinate runs across the ribbon, -1 to 1, Y is -1 and
// 1 at the ends of a spot of light and 0 along an arc. The colour may be brighter than white.
Shader "GameZombie/Arc"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+3" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Arc"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -4, -4
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half inside = saturate(1 - length(input.uv));
                // A wide faint light and a thin hot middle. Alpha: how white the middle is; a trail of dust has none.
                half core = smoothstep(0.78, 0.96, inside) * input.color.a;
                half most = max(max(input.color.r, max(input.color.g, input.color.b)), 0.0001);
                // The light around it is of a purer colour than the middle, or film turns both into white.
                half3 light = input.color.rgb * input.color.rgb * (inside * inside * inside * 0.7 / most);
                return half4(light + lerp(input.color.rgb, most.xxx, 0.5) * core * 1.2, 1);
            }
            ENDHLSL
        }
    }
}
