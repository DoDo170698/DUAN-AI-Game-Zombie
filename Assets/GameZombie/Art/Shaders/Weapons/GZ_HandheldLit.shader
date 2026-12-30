// URP Lit for the arms and the weapons, with a shoulder of its own: the grade is made for the street, and skin half a metre
// from the eyes, in the light of the station, came out of it as a white patch. Everything below the knee stays untouched.
Shader "GameZombie/HandheldLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal scale", Float) = 1
        [NoScaleOffset] _MetallicGlossMap("Metallic R, smoothness A", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 1
        [NoScaleOffset] _OcclusionMap("Occlusion G", 2D) = "white" {}
        _OcclusionStrength("Occlusion", Range(0, 1)) = 1
        // The other passes come from URP Lit and expect these.
        [HideInInspector] _Cutoff("Cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        [HideInInspector] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _DetailAlbedoMapScale("Detail", Float) = 1
        [HideInInspector] _DetailNormalMapScale("Detail normal", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            // No beam shines on the gun as if it were nearer than a metre. That of the player starts half a metre behind the front
            // sight: as soon as somebody stood at arm's length and the beam grew wide, the sight was a white patch.
            Light GzLightOnGun(uint i, InputData data, half4 shadowMask, AmbientOcclusionFactor occlusion)
            {
                Light light = GetAdditionalLight(i, data, shadowMask, occlusion);
                #if USE_CLUSTER_LIGHT_LOOP
                    int at = i;
                #else
                    int at = GetPerObjectLightIndex(i);
                #endif
                #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                    float4 place = _AdditionalLightsBuffer[at].position;
                    half beam = _AdditionalLightsBuffer[at].attenuation.z;
                #else
                    float4 place = _AdditionalLightsPosition[at];
                    half beam = _AdditionalLightsAttenuation[at].z;
                #endif
                float3 way = place.xyz - data.positionWS * place.w;
                // Only a spot light has an angle to fall off with.
                if (beam > 0) light.distanceAttenuation *= min(dot(way, way), 1);
                return light;
            }
            Light GzLightOnGun(uint i, float3 positionWS) { return GetAdditionalLight(i, positionWS); }
            #define GetAdditionalLight GzLightOnGun
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #undef GetAdditionalLight
            #include "../Weather/GZ_Weather.hlsl"
            #include "../Weather/GZ_LampBody.hlsl"

            // Before exposure and grade. On screen the knee is about 155 of 255 and nothing gets over 222.
            #define KNEE 0.25h
            #define TOP 0.72h

            void Frag(Varyings input, out half4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                half wet = _GzWeather.z;
                [branch] if (wet > 0)
                {
                    // A film of water and drops standing on it, two sizes.
                    half3 drops = GzDrops(input.uv, 90) * _GzWeather.w, fine = GzDrops(input.uv + 0.37, 210) * _GzWeather.w;
                    half drop = saturate(drops.z + fine.z) * wet;
                    surface.albedo *= 1 - wet * (0.22 - 0.12 * drop);
                    surface.smoothness = lerp(surface.smoothness, 0.94, max(drop, wet * lerp(0.3, 0.45, surface.metallic)));
                    surface.normalTS = normalize(surface.normalTS + half3((drops.xy + fine.xy) * drop * 0.55, 0));
                }
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                half3 gleam = GzLampBody(data.positionWS, data.normalWS, data.viewDirectionWS, lerp(kDielectricSpec.rgb, surface.albedo, surface.metallic),
                    surface.smoothness, GzUneven(data.normalWS), 0, data.bakedGI);
                color = UniversalFragmentPBR(data, surface);
                color.rgb += gleam * surface.occlusion;
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = 1;
                #ifdef _WRITE_RENDERING_LAYERS
                    layers = EncodeMeshRenderingLayer();
                #endif
                // One factor for all channels keeps the colour of the skin. Half by the strongest channel, or warm light would still clip in red.
                half level = 0.5h * (Luminance(color.rgb) + Max3(color.r, color.g, color.b)), over = max(level - KNEE, 0.0h);
                color.rgb *= (min(level, KNEE) + over / (1.0h + over / (TOP - KNEE))) / max(level, 0.0001h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
