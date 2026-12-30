// Damp air that catches light, for StreetAirFeature. Light: every cell of the space before the camera asks the lamps of the
// level and the lights of the moment, once, and is averaged with the cell that was there in the last frame. GZ_AirGather adds
// them up. Show lays the sum before each pixel over the picture.
Shader "Hidden/GameZombie/Air"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        // The renderer always works this way; it decides how the lights are stored.
        #define _CLUSTER_LIGHT_LOOP 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "GZ_Weather.hlsl"
        #include "GZ_Lamps.hlsl"
        #include "GZ_Air.hlsl"

        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(uint id : SV_VertexID)
        {
            Varyings output;
            output.positionCS = GetFullScreenTriangleVertexPosition(id);
            output.uv = GetFullScreenTriangleTexCoord(id);
            return output;
        }

        TEXTURE2D_FLOAT(_GzAirDepth);

        // The middle of a cell of one layer in the picture of all layers.
        half4 ReadLayer(TEXTURE2D(atlas), float2 cell, float layer)
        {
            return SAMPLE_TEXTURE2D_LOD(atlas, sampler_LinearClamp, (cell + GzAirCorner(layer)) * _GzAirAtlas.xy, 0);
        }
        ENDHLSL

        Pass
        {
            Name "Light"
            HLSLPROGRAM
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS

            TEXTURE2D(_GzAirBefore);
            float4x4 _GzAirPast;
            // Place in the list of URP, strength, metres from which on it shows.
            float4 _GzAirLive[8];
            float _GzAirLives;
            // Share of the light that a metre of air throws aside; 1 if the last frame is known.
            float4 _GzAirHaze;

            // Slow swirls about two metres wide, and a little more of it low over the wet ground.
            half Mist(float3 at)
            {
                float t = _Time.y;
                float3 p = at + float3(0.14, -0.05, 0.06) * t;
                half broad = sin(p.x * 1.1 + sin(p.z * 1.4 + t * 0.21) * 1.4) * sin(p.y * 1.5 + sin(p.x * 0.9 - t * 0.17) * 1.3);
                half fine = sin(p.z * 3.1 + sin(p.y * 2.7 + t * 0.33) * 1.6) * sin(p.x * 2.7 + p.y * 2.1 + sin(p.z * 1.9));
                return max(0.72 + 0.40 * broad + 0.24 * fine, 0.12) * (0.9 + 0.3 * exp(-max(at.y, 0) * 0.7));
            }

            // Drops throw most of it forward: a lamp that looks at the eye has the brighter glow. 1 on average.
            half Thrown(half along)
            {
                const half g = 0.45;
                half d = 1 + g * g - 2 * g * along;
                return lerp(1, (1 - g * g) / (d * sqrt(d)), 0.7);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 pixel = floor(input.positionCS.xy), tile = floor(pixel / _GzAirCells.xy), cell = pixel - tile * _GzAirCells.xy;
                float layer = tile.x + tile.y * _GzAirCells.w;
                if (layer >= _GzAirCells.z) return 0;
                // Nothing to see behind a wall. The next layer is still filled, for the smooth reading between them.
                float2 uv = (cell + 0.5) / _GzAirCells.xy, reach = 0.5 / _GzAirCells.xy;
                float4 depths = float4(SAMPLE_TEXTURE2D_LOD(_GzAirDepth, sampler_PointClamp, uv + reach * float2(-1, -1), 0).r, SAMPLE_TEXTURE2D_LOD(_GzAirDepth, sampler_PointClamp, uv + reach * float2(1, -1), 0).r,
                    SAMPLE_TEXTURE2D_LOD(_GzAirDepth, sampler_PointClamp, uv + reach * float2(-1, 1), 0).r, SAMPLE_TEXTURE2D_LOD(_GzAirDepth, sampler_PointClamp, uv + reach, 0).r);
                float open = LinearEyeDepth(min(min(depths.x, depths.y), min(depths.z, depths.w)), _ZBufferParams);
                if (GzAirDeep(max(layer - 1.5, 0)) > open) return 0;

                float turn = _GzAirAtlas.w;
                float3 luck = frac(float3(InterleavedGradientNoise(cell + 0.5, 0), InterleavedGradientNoise(cell.yx + 31.5, 0), InterleavedGradientNoise(cell + 71.5, 0)) + turn * float3(0.8191725, 0.6710436, 0.5497005));
                // Of one metre depth.
                float3 ahead = ComputeWorldSpacePosition((cell + luck.xy) / _GzAirCells.xy, 0.5, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                ahead /= dot(ahead, -UNITY_MATRIX_V[2].xyz);
                float stretch = length(ahead), deep = GzAirDeep(layer + luck.z);
                float3 at = _WorldSpaceCameraPos + ahead * deep, toEye = -ahead / stretch;

                half3 still = 0, moving = 0;
                int count = int(_GzLamps);
                [loop] for (int i = 0; i < count; i++)
                {
                    float3 to = _GzLampAt[i].xyz - at;
                    float square = dot(to, to);
                    if (square > _GzLampAt[i].w * _GzLampAt[i].w) continue;
                    half strength = GzLampFalls(i, to, square);
                    if (strength <= 0.0005h) continue;
                    float far = sqrt(square);
                    strength *= GzLampSees(_GzLampCone[i].z, -to, far) * Thrown(dot(to, toEye) / -far) / (square + 0.12);
                    still += _GzLampTint[i].rgb * strength;
                }
                [loop] for (int n = 0; n < int(_GzAirLives); n++)
                {
                    int index = int(_GzAirLive[n].x);
                    Light light = GetAdditionalPerObjectLight(index, at);
                    if (light.distanceAttenuation <= 0.00001) continue;
                    // URP divides by the square of the distance; in a cell right before the lamp that is no longer true.
                    float3 to = _AdditionalLightsPosition[index].xyz - at;
                    float square = dot(to, to);
                    half strength = light.distanceAttenuation * square / (square + 0.5) * _GzAirLive[n].y * smoothstep(0.3, 1, sqrt(square) / _GzAirLive[n].z) * Thrown(dot(light.direction, toEye) * -1);
                    strength *= AdditionalLightRealtimeShadow(index, at, light.direction);
                    moving += light.color * strength;
                }
                half haze = _GzAirHaze.x * (1 + 1.3h * _GzWeather.y) * Mist(at) * stretch / 12.57;
                // The fog of the scene swallows it on the way to the eye.
                float fog = unity_FogParams.x * deep;
                haze *= exp2(-fog * fog);
                // The glow belongs around the lamps. As thick at the height of the eyes it would hide whoever stands fifteen metres away.
                still *= lerp(0.35, 1, smoothstep(-0.4, 1.6, at.y - _WorldSpaceCameraPos.y));
                half4 now = half4(min((still + moving) * haze, 4), 1);

                if (_GzAirHaze.y > 0.5)
                {
                    float middle = GzAirDeep(layer + 0.5);
                    float3 home = ComputeWorldSpacePosition(uv, 0.5, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                    float4 clip = mul(_GzAirPast, float4(_WorldSpaceCameraPos + home * (middle / dot(home, -UNITY_MATRIX_V[2].xyz)), 1));
                    float2 then = clip.xy / clip.w;
                #if UNITY_UV_STARTS_AT_TOP
                    then.y = -then.y;
                #endif
                    then = then * 0.5 + 0.5;
                    if (clip.w > 0 && all(then == saturate(then)))
                    {
                        float place = clamp(GzAirLayer(clip.w) - 0.5, 0, _GzAirCells.z - 1), first = floor(place);
                        float2 there = clamp(then * _GzAirCells.xy, 0.5, _GzAirCells.xy - 0.5);
                        half4 before = lerp(ReadLayer(_GzAirBefore, there, first), ReadLayer(_GzAirBefore, there, min(first + 1, _GzAirCells.z - 1)), place - first);
                        // A cell that was behind something has no past.
                        half quick = Luminance(moving), slow = Luminance(still);
                        if (before.a > 0.5h) now = lerp(before, now, lerp(0.07h, 0.3h, quick / max(quick + slow, 1e-4h)));
                    }
                }
                return now;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Show"
            Blend One One
            HLSLPROGRAM
            #pragma fragment Frag
            TEXTURE2D(_GzAirSum);

            half4 Frag(Varyings input) : SV_Target
            {
                float deep = LinearEyeDepth(LOAD_TEXTURE2D_LOD(_GzAirDepth, int2(input.positionCS.xy), 0).r, _ZBufferParams);
                // The edges of the cells dissolve in grain that the upscaler averages away.
                float2 luck = frac(float2(InterleavedGradientNoise(input.positionCS.xy, 0), InterleavedGradientNoise(input.positionCS.yx + 17.5, 0)) + _GzAirAtlas.w * float2(0.7548777, 0.5698403)) - 0.5;
                float2 cell = clamp(input.uv * _GzAirCells.xy + luck * 0.8, 0.5, _GzAirCells.xy - 0.5);
                float place = GzAirLayer(deep) + luck.x * 0.6, first = floor(place);
                half3 here = ReadLayer(_GzAirSum, cell, clamp(first, 0, _GzAirCells.z - 1)).rgb, before = first >= 1 ? ReadLayer(_GzAirSum, cell, min(first - 1, _GzAirCells.z - 1)).rgb : 0;
                return half4(lerp(before, here, place - first), 0);
            }
            ENDHLSL
        }
    }
}
