// The horde: instanced, skinned by the bone palette of CS_ZombiePalette, lit like URP Lit.
Shader "GameZombie/ZombieLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour, hair cutout in A", 2D) = "white" {}
        [NoScaleOffset] _Outfits("Colour of every outfit, instead of the one above", 2DArray) = "" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        [NoScaleOffset] _SurfaceMap("Metallic R, occlusion G, smoothness A", 2D) = "white" {}
        [NoScaleOffset] _IdMap("Skin R, cloth G, where blood comes first B", 2D) = "black" {}
        _BloodColor("Blood", Color) = (0.36, 0.045, 0.036, 1)
        _Cutoff("Cutoff", Range(0, 1)) = 0.4
        _BumpScale("Normal scale", Float) = 1
        _RimStrength("Rim light", Range(0, 3)) = 0.12
        _RimColor("Rim colour", Color) = (0.55, 0.72, 1, 1)
        [Header(Special zombies)]
        [Toggle(_SPECIAL)] _Special("Metal, lamps and cracks", Float) = 0
        [NoScaleOffset] _EmissionMap("Lamps by colour", 2D) = "black" {}
        _EmissionStrength("Strength of the lamps", Float) = 0
        _CrackScale("Shell opens in the order of ID alpha", Range(0, 1)) = 0
        [Toggle] _LampGroups("ID alpha says which lamps blink together", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "UniversalMaterialType" = "Lit" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            // Ordinary zombies must not pay for what eight of them need.
            #pragma shader_feature_local _ _SPECIAL

            #define _NORMALMAP 1
            #include "GZ_ZombieSkinning.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Weather/GZ_Weather.hlsl"
            #include "../Weather/GZ_LampBody.hlsl"

            TEXTURE2D(_EmissionMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half3 vertexSH : TEXCOORD4;
                half fogFactor : TEXCOORD5;
                nointerpolation half4 tint : TEXCOORD6;
                nointerpolation half3 state : TEXCOORD7;
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD8;
            #endif
            #ifdef _SPECIAL
                // Where it is on its part before that part moves, and the number of the part.
                float4 rest : TEXCOORD9;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                uint slot = ZombieSlot();
                float3x4 m;
                output.positionWS = ZombiePositionWS(input, slot, m);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normalize(mul((float3x3)m, input.normalOS));
                output.tangentWS = half4(normalize(mul((float3x3)m, input.tangentOS.xyz)), input.tangentOS.w);
                // The colour of a helmet, see ZombieHeadwears; zero for bodies. The atlas has no holes, so other passes need no offset.
                output.uv = input.uv + float2(UNITY_MATRIX_M._m01, 0);
                output.tint = _ZombieLooks[slot].tint;
                output.state = _ZombieLooks[slot].state.xyz;
            #ifdef _SPECIAL
                output.rest = float4(input.positionOS.xyz, input.bones.x);
            #endif
                OUTPUT_SH4(output.positionWS, output.normalWS, GetWorldSpaceNormalizeViewDir(output.positionWS), output.vertexSH, output.probeOcclusion);
            #if !defined(_FOG_FRAGMENT)
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
            #endif
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // The clothes of this one: the matrix carries their number, see ZombieRenderer.
                half4 color = ZombieColor(input.uv, UNITY_MATRIX_M._m11 - 1);
                ClipZombie(color.a, input.state.z, input.positionCS.xy);
                half4 maps = SAMPLE_TEXTURE2D(_SurfaceMap, sampler_SurfaceMap, input.uv);
                half4 id = SAMPLE_TEXTURE2D(_IdMap, sampler_IdMap, input.uv);

            #if !defined(_SPECIAL)
                // Painted blood that is still wet is a dark, full red; dried blood has turned brown. The outfits share one map of
                // the gloss, so the colour has to tell. Before the tint, and not for bright red cloth.
                half wet = saturate((color.r * rcp(max(color.g, color.b) + 0.004) - 5) * 0.4) * saturate((0.24 - color.r) * 8);
                color.rgb *= lerp(1, input.tint.rgb, id.g * (1 - wet)) * lerp(1, input.tint.a, id.r);
            #endif
                half blood = smoothstep(1 - input.state.x - 0.03, 1 - input.state.x + 0.05, id.b);
                // Hair and shoes soak up little, or they look lacquered. The wounds of the face stay.
                blood *= max(saturate(id.r + id.g), step(0.98, id.b)) * 0.75 + 0.25;
                // Thick blood is darker and wet, the edge has soaked into the cloth.
                color.rgb = lerp(color.rgb, _BloodColor.rgb * lerp(1.15, 0.55, saturate((id.b + input.state.x - 1) * 4)), blood * 0.88);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color.rgb;
                surface.metallic = 0;
                surface.occlusion = maps.g;
                surface.smoothness = lerp(maps.a, 0.62 - 0.2 * id.g, blood * 0.8);
            #if !defined(_SPECIAL)
                surface.smoothness = lerp(surface.smoothness, 0.75 - 0.35 * id.g, wet);
            #endif
                surface.alpha = 1;
            #if defined(_SPECIAL)
                surface.metallic = maps.r * (1 - blood);
                // The tint of an ordinary zombie is the state of a special one: how bright each colour of lamps is, or how far
                // the shell is open. Wet flesh shows in the cracks, darkest where they end.
                half open = input.tint.r * _CrackScale;
                half torn = open > 0 ? smoothstep(1 - open - 0.03, 1 - open + 0.03, id.a) : 0;
                surface.albedo = lerp(surface.albedo, lerp(half3(0.045, 0.002, 0.003), half3(0.19, 0.009, 0.008), saturate((id.a + open - 1) * 4)), torn);
                surface.metallic *= 1 - torn;
                surface.smoothness = lerp(surface.smoothness, 0.75, torn);
            #endif
                // Soaked: dark cloth with a shine, whether they stand under a roof right now or not.
                surface.albedo *= 1 - 0.35 * _GzWeather.x;
                surface.smoothness = lerp(surface.smoothness, 0.55, 0.6 * _GzWeather.x);
                surface.normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);

                half3 vertexNormal = input.normalWS * (front ? 1 : -1);
                half3 bitangent = input.tangentWS.w * cross(vertexNormal, input.tangentWS.xyz);
                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, vertexNormal);
                data.normalWS = normalize(TransformTangentToWorld(surface.normalTS, data.tangentToWorld));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
                data.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1), input.fogFactor);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = 1;
            #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                data.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(input.positionWS), data.normalWS, data.viewDirectionWS,
                    input.positionCS.xy, input.probeOcclusion, data.shadowMask);
            #else
                data.bakedGI = SampleSHPixel(input.vertexSH, data.normalWS);
            #endif

                // A thin edge of the light all round keeps the silhouette readable at night. The same cold one everywhere made black hair
                // and straw hats blue, even in a lit room. Whoever shines by himself has a colour of his own.
                half edge = pow(1 - saturate(dot(data.normalWS, data.viewDirectionWS)), 4) * saturate(0.6 + 0.4 * data.normalWS.y);
                half3 rim = max(data.bakedGI, 0) / max(Max3(data.bakedGI.r, data.bakedGI.g, data.bakedGI.b), 0.001);
                rim = lerp(rim, _RimColor.rgb, _RimStrength > 0.3 ? 1 : 0.3);
                surface.emission = edge * _RimStrength * rim * maps.g + input.state.y * half3(0.1, 0.006, 0.004) * (0.2 + color.rgb);
            #if defined(_SPECIAL)
                // Either by colour, or in two groups that blink (0.5 and 1) and one that does not (0).
                half3 lamps = _LampGroups > 0.5 ? (id.a > 0.75 ? input.tint.g : id.a > 0.25 ? input.tint.r : input.tint.b).xxx : input.tint.rgb;
                // Bulbs that run in three trains around the middle of the cart, see BossCart.
                if (_LampGroups * input.tint.a > 0 && input.tint.a <= 1 && id.a > 0.25)
                    lamps *= 0.45 + 1.5 * pow(frac(atan2(input.rest.x, input.rest.y - 1.9) * 0.4774648 + input.tint.a), 3);
                half3 lamp = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb;
                // At night the faint parts, the membranes and rims of the speakers, glow with the bulbs.
                if (_LampGroups * input.tint.a > 0) lamp *= rcp(sqrt(max(Max3(lamp.r, lamp.g, lamp.b), 0.004)));
                // Shorted: which of the three boxes is open has to be plain from every side, see BossCart.
                UNITY_BRANCH if (_LampGroups > 0.5 && input.tint.a > 2.5)
                {
                    // The boxes are parts 5 to 7, as in BossLayout: half their size, and they stand on their own zero.
                    float box = input.rest.w - 5;
                    half dark = box > -0.5 ? 0.22 : 0.6;
                    lamps = box > -0.5 ? 0 : input.tint.b;
                    if (abs(box - (input.tint.a - 3)) < 0.5)
                    {
                        float3 extent = box < 0.5 ? float3(0.49, 0.31, 0.32) : box < 1.5 ? float3(0.62, 0.39, 0.37) : float3(0.78, 0.475, 0.42);
                        float3 inside = extent - abs(input.rest.xyz - float3(0, extent.y, 0));
                        // On a side one of the three is nothing; the next one says how far the edge of the box is.
                        float toEdge = max(min(inside.x, inside.y), min(max(inside.x, inside.y), inside.z));
                        // Wider from afar, where a few centimetres are less than a pixel.
                        float wide = 0.045 + 0.003 * distance(input.positionWS, GetCameraPositionWS());
                        half hot = 1 - smoothstep(wide * 0.5, wide, toEdge);
                        surface.emission += half3(1, 0.42, 0.08) * (input.tint.r * (7 * hot + 0.35));
                        dark = 0.8;
                        lamps = input.tint.r;
                    }
                    surface.albedo *= dark;
                }
                surface.emission += lamp * lamps * _EmissionStrength;
            #endif

                half3 gleam = GzLampBody(data.positionWS, data.normalWS, data.viewDirectionWS, lerp(kDielectricSpec.rgb, surface.albedo, surface.metallic),
                    surface.smoothness, GzUneven(data.normalWS), id.r, data.bakedGI);
                half4 lit = UniversalFragmentPBR(data, surface);
                // LampLimit sets the lamp by how far the body stands. A hand that reaches past it gets ten times the light and
                // burned out to a white shape with a halo: above what a lit body gets the light rolls off and keeps its colour.
                half3 seen = max(lit.rgb - surface.emission, 0) + gleam * surface.occlusion;
                half top = Max3(seen.r, seen.g, seen.b);
                seen *= top > 0.7 ? (0.7 + 0.2 * log(1 + 5 * (top - 0.7))) / max(top, 0.7) : 1;
                return half4(MixFog(seen + surface.emission, data.fogCoord), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "GZ_ZombieSkinning.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float there : TEXCOORD1;
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                uint slot = ZombieSlot();
                float3x4 m;
                float3 positionWS = ZombiePositionWS(input, slot, m);
                float3 normalWS = normalize(mul((float3x3)m, input.normalOS));
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight)));
                output.uv = input.uv;
                output.there = _ZombieLooks[slot].state.z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                ClipZombie(ZombieColor(input.uv).a, input.there, input.positionCS.xy);
                return 0;
            }
            ENDHLSL
        }

        // Seen from a lamp of the level, see LampCasts. URP does not know it.
        Pass
        {
            Name "LampCast"
            Tags { "LightMode" = "LampCast" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "GZ_ZombieSkinning.hlsl"

            float4x4 _GzCastFrom;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float there : TEXCOORD1;
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                uint slot = ZombieSlot();
                float3x4 m;
                output.positionCS = mul(_GzCastFrom, float4(ZombiePositionWS(input, slot, m), 1));
                output.uv = input.uv;
                output.there = _ZombieLooks[slot].state.z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                ClipZombie(ZombieColor(input.uv).a, input.there, input.positionCS.xy);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "GZ_ZombieSkinning.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float there : TEXCOORD1;
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                uint slot = ZombieSlot();
                float3x4 m;
                output.positionCS = TransformWorldToHClip(ZombiePositionWS(input, slot, m));
                output.uv = input.uv;
                output.there = _ZombieLooks[slot].state.z;
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                ClipZombie(ZombieColor(input.uv).a, input.there, input.positionCS.xy);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "GZ_ZombieSkinning.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                nointerpolation float there : TEXCOORD2;
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                uint slot = ZombieSlot();
                float3x4 m;
                output.positionCS = TransformWorldToHClip(ZombiePositionWS(input, slot, m));
                output.normalWS = normalize(mul((float3x3)m, input.normalOS));
                output.uv = input.uv;
                output.there = _ZombieLooks[slot].state.z;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                ClipZombie(ZombieColor(input.uv).a, input.there, input.positionCS.xy);
                float3 normalWS = normalize(input.normalWS) * (front ? 1 : -1);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
                return half4(PackFloat2To888(oct), 0);
            #else
                return half4(normalWS, 0);
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_fragment _ _OUTFITS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "GZ_ZombieSkinning.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 now : TEXCOORD0;
                float4 before : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float there : TEXCOORD3;
            };

            Varyings Vert(ZombieAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                uint slot = ZombieSlot();
                float3x4 m;
                float3 positionWS = ZombiePositionWS(input, slot, m);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.now = mul(_NonJitteredViewProjMatrix, float4(positionWS, 1));
                output.before = mul(_PrevViewProjMatrix, float4(ZombiePreviousPositionWS(input, slot, positionWS), 1));
                output.uv = input.uv;
                output.there = _ZombieLooks[slot].state.z;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                ClipZombie(ZombieColor(input.uv).a, input.there, input.positionCS.xy);
                return float4(CalcNdcMotionVectorFromCsPositions(input.now, input.before), 0, 0);
            }
            ENDHLSL
        }
    }
}
