// Walls and grounds: URP Lit with a coat that peels off what is below it, water stains, moss at the foot, and on the ground
// damp patches, filled trenches and oil. All of it follows the place in the world, not the mesh, so that the modules of the
// kit do not show. The depth pass also writes how smooth the thing is, which tells StreetMirrorFeature where to send rays.
// EnvSurfaces.cs makes the materials; surface_scans.py the pictures.
Shader "GameZombie/Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Coat: colour", 2D) = "white" {}
        [MainColor] _BaseColor("Coat: tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap("Coat: normal", 2D) = "bump" {}
        _BumpScale("Coat: normal scale", Float) = 1
        [NoScaleOffset] _MetallicGlossMap("Coat: metallic R, occlusion G, height B, smoothness A", 2D) = "white" {}
        _Smoothness("Coat: smoothness", Range(0, 2)) = 1
        _OcclusionStrength("Coat: occlusion", Range(0, 1)) = 1
        [NoScaleOffset] _UnderMap("Below: colour, A takes the paint", 2D) = "grey" {}
        [NoScaleOffset] _UnderNormal("Below: normal", 2D) = "bump" {}
        [NoScaleOffset] _UnderMask("Below: occlusion G, height B, smoothness A", 2D) = "white" {}
        _UnderColor("Below: paint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _MossMap("Moss: colour", 2D) = "grey" {}
        [NoScaleOffset] _MossNormal("Moss: normal", 2D) = "bump" {}
        [NoScaleOffset] _NoiseMap("Noise: broad, ragged, cracks, runs", 2D) = "grey" {}
        [NoScaleOffset] _GrainMap("Grain: normal RG, colour B, height A", 2D) = "grey" {}
        _Tiles("Metres of a picture: coat, below, moss, grain", Vector) = (4, 2, 1, 0.5)
        [Toggle] _World("Coat laid by the place in the world", Float) = 1
        [Toggle] _Shift("Coat without a pattern, may be shifted", Float) = 1
        _Fallen("Coat gone: share, more at the foot, ragged, metres thick", Vector) = (0.3, 0.1, 0.012, 0.004)
        _Stain("Stains: broad, runs, cracks", Vector) = (0.3, 0.5, 0.6, 0)
        _Foot("Damp foot: metres high, dark, moss", Vector) = (0.4, 0.6, 0.7, 0)
        _Damp("Damp ground: share, smoothness, darker, pools", Vector) = (0, 0.75, 0.35, 0)
        _Road("Road: oil, filled trenches, grain", Vector) = (0, 0, 0.5, 0)
        [HideInInspector] _Cutoff("Cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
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
            #define _NORMALMAP 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "GZ_SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "GZ_SurfaceLayers.hlsl"
            #include "../Weather/GZ_Lamps.hlsl"

            // Tilts the normal by the slope of a height in metres that no picture holds (Mikkelsen 2010), never so far that the edge turns black.
            half3 Raise(float3 at, half3 normal, half bump)
            {
                float3 dx = ddx(at), dy = ddy(at), a = cross(dy, normal), b = cross(normal, dx);
                float area = dot(dx, a);
                float3 slope = sign(area) * (ddx(bump) * a + ddy(bump) * b) / max(abs(area), 1e-9);
                return normalize(normal - slope * min(1, 0.55 / max(length(slope), 1e-4)));
            }

            void Frag(Varyings input, out half4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                SurfaceData surface;
                half bump;
                half3 facing = normalize(input.normalWS);
                Layers(input.uv, input.positionWS, facing, input.tangentWS, surface, bump);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                SETUP_DEBUG_TEXTURE_DATA(data, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
                if (abs(facing.y) < 0.5h) data.normalWS = Raise(input.positionWS, data.normalWS, bump);
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surface, data);
            #endif
                InitializeBakedGIData(input, data);
                s_GzTilt = data.normalWS.xz - facing.xz;
                color = UniversalFragmentPBR(data, surface);
                // Dry walls and dry tar show nothing of it, and every lamp near the camera has to be asked.
                half gleam = smoothstep(0.38h, 0.5h, surface.smoothness), uneven = GzUneven(data.normalWS);
                UNITY_BRANCH if (gleam > 0)
                    color.rgb += GzLampShine(data.positionWS, data.normalWS, data.viewDirectionWS, lerp(kDielectricSpec.rgb, surface.albedo, surface.metallic), surface.smoothness, uneven) * (surface.occlusion * gleam);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = 1;
            #ifdef _WRITE_RENDERING_LAYERS
                layers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "GZ_SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "GZ_SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #define GZ_PREPASS 1
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "GZ_SurfaceInput.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif
            #include "GZ_SurfaceLayers.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs place = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs way = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = place.positionCS;
                output.positionWS = place.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = way.normalWS;
                output.tangentWS = half4(way.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            void Frag(Varyings input, out half4 normal : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                SurfaceData surface;
                half bump;
                half3 facing = normalize(input.normalWS);
                Layers(input.uv, input.positionWS, facing, input.tangentWS, surface, bump);
                half3 side = input.tangentWS.w * cross(facing, input.tangentWS.xyz);
                normal = half4(normalize(surface.normalTS.x * input.tangentWS.xyz + surface.normalTS.y * side + surface.normalTS.z * facing), surface.smoothness);
            #ifdef _WRITE_RENDERING_LAYERS
                layers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "GZ_SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "GZ_SurfaceInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
