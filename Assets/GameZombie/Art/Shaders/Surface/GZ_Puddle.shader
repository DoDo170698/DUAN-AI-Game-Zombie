// Rain that stands in the street. It has no colour of its own: the ground shows through, darker towards the middle, and on it lies
// what the water mirrors - StreetMirrorFeature where that is in the picture, the reflection probe with the sky elsewhere - and
// the gleam of the lamps. The rim only darkens the road: a film with a gleam of its own would draw a bright line around the water.
// The materials M_Env_Puddle and M_Env_PuddleFloor, from EnvSurfaces.cs.
Shader "GameZombie/Puddle"
{
    Properties
    {
        [MainTexture] _BaseMap("Four shapes in the alpha", 2D) = "white" {}
        [NoScaleOffset] _NoiseMap("Noise: G ragged", 2D) = "grey" {}
        [MainColor] _BaseColor("What the water lets through", Color) = (1, 1, 1, 1)
        _Clear("Ground seen through the middle, through the film", Vector) = (0.55, 0.75, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "GZ_SurfaceMirror.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _Clear;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
        }

        // x how much of a wet film is here, y how much standing water. The shapes have a sharp edge; a coarse level of them has not.
        half2 Water(float2 uv, float2 metres)
        {
            half body = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, max(CALCULATE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv), 4.6)).a;
            // Some shapes touch the border of their quarter of the picture.
            float2 part = frac(uv * 2), side = min(part, 1 - part);
            body *= smoothstep(0.0, 0.14, min(side.x, side.y));
            half ragged = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, metres / 1.9).g - 0.5;
            return half2(smoothstep(0.08, 0.62, body + 0.35 * ragged * (1 - body)), smoothstep(0.42, 0.78, body + 0.22 * ragged));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // The ground times the alpha, and light on top.
            Blend One SrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Weather/GZ_Lamps.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 at = input.positionWS;
                half2 water = Water(input.uv, at.xz);
                clip(water.x - 0.004);
                // Still water is never quite still.
                half2 slope = 0.010 * half2(sin(at.x * 7 + _Time.y * 0.9), sin(at.z * 6 - _Time.y * 0.7));
                if (_GzWeather.y > 0.01) slope += 0.35 * GzRipples(at.xz, distance(at, _WorldSpaceCameraPos));

                SurfaceData surface = (SurfaceData)0;
                surface.smoothness = 0.955;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                InputData data = (InputData)0;
                data.positionWS = at;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(half3(slope.x, 1, slope.y));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(at);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = 1;
                s_GzTilt = slope;
                half3 light = UniversalFragmentPBR(data, surface).rgb + GzLampShine(at, data.normalWS, data.viewDirectionWS, kDielectricSpec.rgb, surface.smoothness, GzUneven(data.normalWS));
                half open = lerp(1, lerp(_Clear.y, _Clear.x, water.y), water.x);
                // The haze before the water stays whole; only the ground behind it gets darker.
                half near = 1;
                if (IsFogEnabled()) near = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(at).z));
                return half4(light * (water.y * near) + unity_FogColor.rgb * ((1 - near) * (1 - open)), open);
            }
            ENDHLSL
        }

        // Long before that, into the normals: water is smooth and level, so that StreetMirrorFeature sends its rays accordingly.
        Pass
        {
            Name "Shine"
            Tags { "LightMode" = "GzShine" }
            BlendOp Add, Max
            Blend SrcAlpha OneMinusSrcAlpha, One One
            ZWrite Off ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // The water lies a few millimetres above the ground.
                float ground = LinearEyeDepth(LoadSceneDepth(uint2(input.positionCS.xy)), _ZBufferParams);
                if (input.positionCS.w > ground * 1.02 + 0.05) discard;
                return half4(0, 1, 0, 0.97 * Water(input.uv, input.positionWS.xz).y);
            }
            ENDHLSL
        }
    }
}
