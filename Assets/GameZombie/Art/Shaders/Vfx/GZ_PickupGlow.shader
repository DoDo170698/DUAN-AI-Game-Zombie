// Marks a thing that can be picked up: a thin rim and a slow band of light over the lit model, gone at a distance.
Shader "GameZombie/Pickup Glow"
{
    Properties
    {
        [MainColor] _Color("Colour", Color) = (0.49, 1, 0.61, 1)
        _Rim("Rim strength", Range(0, 2)) = 0.45
        _Band("Band strength", Range(0, 2)) = 0.4
        _Far("Invisible from, metres", Range(2, 40)) = 18
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Rim;
                half _Band;
                half _Far;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                // Position along the band's path, in metres.
                float path : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 fromCentre = output.positionWS - TransformObjectToWorld(float3(0, 0, 0));
                output.path = dot(fromCentre, float3(0.6, 0.5, 0.6));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float distance = length(toEye);
                half facing = saturate(dot(normalize(input.normalWS), toEye / distance));
                half rim = pow(1 - facing, 3) * _Rim;
                // One pass over the model every three seconds.
                half band = saturate(1 - abs(input.path - (frac(_Time.y / 3) * 3 - 0.6)) * 14) * _Band;
                half fade = saturate((_Far - distance) * 0.25) * saturate(distance * 1.5 - 0.6);
                return half4(_Color.rgb * _Color.rgb * (rim + band) * fade, 0);
            }
            ENDHLSL
        }
    }
}
