// The shadows of whoever walks, thrown by the baked lamps of the level, for LampCasts.cs. Cast: people with bones of their own,
// seen from a lamp; the horde has such a pass in GZ_ZombieLit. Shade: finds behind whom a pixel stands, and takes the light of
// that lamp away from it. Walls, props and the walkers themselves all go through here, so none of their shaders knows of it.
Shader "Hidden/GameZombie/Lamp Cast"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Cast"
            Cull Off ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4x4 _GzCastFrom;

            float4 Vert(float3 at : POSITION) : SV_POSITION { return mul(_GzCastFrom, float4(TransformObjectToWorld(at), 1)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Shade"
            Cull Off ZWrite Off ZTest Always
            Blend Zero SrcColor, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            // The renderer always works this way; it decides how the lights are stored.
            #define _CLUSTER_LIGHT_LOOP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GZ_Lamps.hlsl"

            // These two stand in LampCasts.cs as well.
            #define GZ_MOST_CASTS 4
            #define GZ_CAST_NEAR 0.2
            // Metres: half a lamp across, how far a shadow lies behind whoever throws it, from where on nobody sees one.
            #define GZ_LAMP_HALF 0.17
            #define GZ_CAST_BIAS 0.025
            #define GZ_CAST_SEEN 34.0
            // What comes back from the walls around, as a share of what a lamp gives; and what the night gives without lamps.
            #define GZ_CAST_BOUNCE 0.22
            #define GZ_CAST_NIGHT half3(0.045, 0.055, 0.075)

            // From the world into the picture of a lamp, 0 to 1 across.
            float4x4 _GzCastTo[GZ_MOST_CASTS];
            // Row in the list of lamps or -1, strength, share of the picture that a metre takes in a metre's distance, range.
            float4 _GzCastInfo[GZ_MOST_CASTS];
            // Pictures side by side, one over their size, frame, lights of this moment.
            float4 _GzCastMap;
            float4 _GzCastLive[8];
            TEXTURE2D_FLOAT(_GzLampCasts);
            TEXTURE2D_FLOAT(_GzCastDepth);
            TEXTURE2D(_GzCastNormals);

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(id);
                output.uv = GetFullScreenTriangleTexCoord(id);
                return output;
            }

            // Metres from the lamp, along its axis, and the depth that stands for them.
            float Metres(float depth, float range)
            {
            #if !UNITY_REVERSED_Z
                depth = 1 - depth;
            #endif
                return GZ_CAST_NEAR * range / (depth * (range - GZ_CAST_NEAR) + GZ_CAST_NEAR);
            }

            float DepthOf(float metres, float range)
            {
                float depth = GZ_CAST_NEAR * (range / metres - 1) / (range - GZ_CAST_NEAR);
            #if !UNITY_REVERSED_Z
                depth = 1 - depth;
            #endif
                return depth;
            }

            float2 InMap(int slot, float2 at)
            {
                at = clamp(at, _GzCastMap.y * 1.5, 1 - _GzCastMap.y * 1.5);
                return float2((slot + at.x) / _GzCastMap.x, at.y);
            }

            // Evenly over a disk of radius 1.
            float2 OnDisk(int i, float count, float turn)
            {
                float2 way;
                sincos(i * 2.399963 + turn, way.y, way.x);
                return way * sqrt((i + 0.5) / count);
            }

            // How much of the four nearest points stands before the edge, smoothly between them.
            half Before(int slot, float2 at, float edge)
            {
                float2 uv = InMap(slot, at);
                float2 part = frac(uv / float2(_GzCastMap.y / _GzCastMap.x, _GzCastMap.y) - 0.5 + 0.002);
                float4 seen = GATHER_RED_TEXTURE2D(_GzLampCasts, sampler_PointClamp, uv);
            #if UNITY_REVERSED_Z
                half4 before = seen > edge;
            #else
                half4 before = seen < edge;
            #endif
                return lerp(lerp(before.w, before.z, part.x), lerp(before.x, before.y, part.x), part.y);
            }

            // How much of a lamp somebody hides. Sharp at his feet, and the farther behind him the wider the edge, as wide as the
            // lamp makes it (Fernando 2005).
            half Hidden(int slot, float2 at, float metres, float turn)
            {
                float range = _GzCastInfo[slot].w, scale = _GzCastInfo[slot].z / metres;
                float sum = 0, found = 0;
                [unroll] for (int i = 0; i < 6; i++)
                {
                    float there = Metres(SAMPLE_TEXTURE2D_LOD(_GzLampCasts, sampler_PointClamp, InMap(slot, at + OnDisk(i, 6, turn) * (0.11 * scale)), 0).r, range);
                    if (there < metres - GZ_CAST_BIAS)
                    {
                        sum += there;
                        found += 1;
                    }
                }
                if (found == 0) return 0;
                float who = sum / found, wide = clamp(GZ_LAMP_HALF * (metres - who) / who * scale, _GzCastMap.y * 0.6, 0.2 * scale), edge = DepthOf(metres - GZ_CAST_BIAS, range);
                half hidden = 0;
                [unroll] for (int n = 0; n < 8; n++) hidden += Before(slot, at + OnDisk(n, 8, turn + 1.7) * wide, edge);
                return hidden * 0.125h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int3 pixel = int3(input.positionCS.xy, 0);
                float depth = LOAD_TEXTURE2D_LOD(_GzCastDepth, pixel.xy, 0).r;
                if (depth == UNITY_RAW_FAR_CLIP_VALUE) return 1;
                float3 at = ComputeWorldSpacePosition(input.uv, depth, UNITY_MATRIX_I_VP);
                float away = distance(at, _WorldSpaceCameraPos);
                // What the player holds is not where his body has its hands.
                half shown = smoothstep(0.9, 1.3, away) * saturate((GZ_CAST_SEEN - away) * 0.12);
                if (shown <= 0) return 1;
                half3 normal = normalize(LOAD_TEXTURE2D_LOD(_GzCastNormals, pixel.xy, 0).xyz);

                float turn = InterleavedGradientNoise(input.positionCS.xy, int(_GzCastMap.z)) * TWO_PI;
                half3 lost = 0;
                [loop] for (int slot = 0; slot < int(_GzCastMap.x); slot++)
                {
                    int row = int(_GzCastInfo[slot].x);
                    if (row < 0) continue;
                    float3 to = _GzLampAt[row].xyz - at;
                    float square = dot(to, to);
                    if (square > _GzLampAt[row].w * _GzLampAt[row].w) continue;
                    float far = sqrt(square);
                    half lit = dot(normal, to / far);
                    if (lit <= 0.01h) continue;
                    half3 light = _GzLampTint[row].rgb * (lit * GzLampFalls(row, to, square) / square);
                    if (Max3(light.r, light.g, light.b) < 0.004h) continue;
                    // Off the surface, or a round shoulder would lie in its own shadow.
                    float4 there = mul(_GzCastTo[slot], float4(at + normal * (0.015 + 0.035 * (1 - lit)), 1));
                    if (there.w <= GZ_CAST_NEAR) continue;
                    float2 spot = there.xy / there.w;
                    if (any(spot != saturate(spot))) continue;
                    half hidden = Hidden(slot, spot, there.w, turn);
                    if (hidden <= 0) continue;
                    lost += light * (hidden * _GzCastInfo[slot].y * GzLampSees(_GzLampCone[row].z, -to, far));
                }
                [branch] if (Max3(lost.r, lost.g, lost.b) < 0.001h) return 1;

                // All the light that falls here: only the share of the hidden lamp goes.
                half3 all = GZ_CAST_NIGHT;
                [loop] for (int i = 0; i < int(_GzLamps); i++)
                {
                    float3 to = _GzLampAt[i].xyz - at;
                    float square = dot(to, to);
                    if (square > _GzLampAt[i].w * _GzLampAt[i].w) continue;
                    half falls = GzLampFalls(i, to, square);
                    if (falls <= 0.0001h) continue;
                    float far = sqrt(square);
                    all += _GzLampTint[i].rgb * (falls * GzLampSees(_GzLampCone[i].z, -to, far) / square * (max(dot(normal, to / far), 0) + GZ_CAST_BOUNCE));
                }
                [loop] for (int n = 0; n < int(_GzCastMap.w); n++)
                {
                    Light light = GetAdditionalPerObjectLight(int(_GzCastLive[n].x), at);
                    all += light.color * (light.distanceAttenuation * saturate(dot(normal, light.direction)));
                }
                return half4(1 - shown * min(lost / all, 0.9), 1);
            }
            ENDHLSL
        }
    }
}
