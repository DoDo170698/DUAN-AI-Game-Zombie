// URP Lit for the survivors, with the lamps of the level on them from where they hang (GZ_LampBody) and cloth that soaks in the
// rain, as the horde has it in GZ_ZombieLit. The maps are those of URP Lit, so a material can change from one to the other.
Shader "GameZombie/BodyLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour, holes in A", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal scale", Float) = 1
        [NoScaleOffset] _MetallicGlossMap("Metallic R, smoothness A", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 1
        [NoScaleOffset] _OcclusionMap("Occlusion G", 2D) = "white" {}
        _OcclusionStrength("Occlusion", Range(0, 1)) = 1
        _Cutoff("Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _AlphaClip("Alpha clip", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        // The other passes come from URP Lit and expect these.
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "../Weather/GZ_Weather.hlsl"
            #include "../Weather/GZ_LampBody.hlsl"

            void Frag(Varyings input, out half4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                // Soaked, whether they stand under a roof right now or not.
                surface.albedo *= 1 - 0.3 * _GzWeather.x;
                surface.smoothness = lerp(surface.smoothness, 0.55, 0.5 * _GzWeather.x);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                half3 gleam = GzLampBody(data.positionWS, data.normalWS, data.viewDirectionWS, lerp(kDielectricSpec.rgb, surface.albedo, surface.metallic),
                    surface.smoothness, GzUneven(data.normalWS), 0, data.bakedGI);
                color = UniversalFragmentPBR(data, surface);
                // Right under a lamp the light rolls off and keeps its colour, see GZ_ZombieLit.
                half3 seen = color.rgb + gleam * surface.occlusion;
                half top = Max3(seen.r, seen.g, seen.b);
                seen *= top > 0.7 ? (0.7 + 0.2 * log(1 + 5 * (top - 0.7))) / max(top, 0.7) : 1;
                color = half4(MixFog(seen, data.fogCoord), 1);
                #ifdef _WRITE_RENDERING_LAYERS
                    layers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
