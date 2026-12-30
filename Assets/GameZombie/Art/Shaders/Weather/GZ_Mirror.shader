// Reflections of the picture in itself, for everything smooth: damp asphalt, tiles, puddles, the whole street in the rain.
// StreetMirrorFeature runs the passes. Find sends one ray per pixel of a half-size picture, scattered as far as the surface is
// rough, through the pyramid of nearest depths (GZ_MirrorDepth) into the picture of the last frame. Settle gathers the rays
// of neighbours and of the frames before. Keep stores the finished picture for the next frame.
// The smoothness comes from the alpha of the normals, which GZ_Surface and GZ_Puddle write; 0 is no mirror at all.
Shader "Hidden/GameZombie/Mirror"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        #include "GZ_Weather.hlsl"

        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(uint id : SV_VertexID)
        {
            Varyings output;
            output.positionCS = GetFullScreenTriangleVertexPosition(id);
            output.uv = GetFullScreenTriangleTexCoord(id);
            return output;
        }

        // Size of the small picture and one over it.
        float4 _GzMirrorSize;
        // Most steps of a ray; frame; 1 if the last frame is known; metres that a pixel of the small picture covers one metre away.
        float4 _GzMirrorRay;
        // From the world into the picture of the last frame.
        float4x4 _GzMirrorPast;

        // Below this the mirror is so blurred that the reflection probe looks the same.
        #define LEAST 0.3h
        #define MOST_FAR 70.0

        float2 ToPicture(float2 ndc)
        {
        #if UNITY_UV_STARTS_AT_TOP
            ndc.y = -ndc.y;
        #endif
            return ndc * 0.5 + 0.5;
        }

        float2 Past(float3 at)
        {
            float4 clip = mul(_GzMirrorPast, float4(at, 1));
            return clip.w > 0 ? ToPicture(clip.xy / clip.w) : -1;
        }

        struct Ground { float3 at, toEye; float far; half3 up; half smooth; };

        // The smooth thing behind one pixel of the small picture; false where there is none.
        bool Look(int2 spot, out Ground ground)
        {
            ground = (Ground)0;
            int2 pixel = spot * 2;
            float depth = LOAD_TEXTURE2D_X(_CameraDepthTexture, pixel).r;
            if (depth <= 0) return false;
            half4 surface = LOAD_TEXTURE2D_X(_CameraNormalsTexture, pixel);
            bool flat = surface.y > 0.75, rain = flat && _GzWeather.x > 0.01;
            if (surface.a < LEAST && !rain) return false;
            ground.at = ComputeWorldSpacePosition((pixel + 0.5) * (_GzMirrorSize.zw * 0.5), depth, UNITY_MATRIX_I_VP);
            ground.toEye = _WorldSpaceCameraPos - ground.at;
            ground.far = length(ground.toEye);
            if (ground.far > MOST_FAR) return false;
            ground.toEye /= ground.far;
            ground.smooth = surface.a;
            ground.up = surface.xyz;
            // The grain of the ground scatters light less than single pixels of it would: they are read again, whole, where the light is added up.
            if (flat) ground.up = normalize(lerp(ground.up, half3(0, 1, 0), 0.7));
            UNITY_BRANCH if (rain)
            {
                // Must say the same as GZ_WetGround, which makes the street wet.
                half open = GzOpenSky(ground.at + ground.up * 0.15), wet, pool;
                if (open > 0)
                {
                    GzWetness(ground.at, ground.up, open, wet, pool);
                    ground.smooth = lerp(ground.smooth, lerp(0.8, 0.96, pool), wet * lerp(0.8, 1, pool));
                    ground.up = normalize(lerp(ground.up, half3(0, 1, 0), pool * 0.94));
                }
            }
            return ground.smooth >= LEAST;
        }
        ENDHLSL

        Pass
        {
            Name "Find"
            HLSLPROGRAM
            #pragma fragment Frag

            // The last frame, half as large and ever softer; the nearest depth of ever larger squares.
            TEXTURE2D(_GzPicture);
            TEXTURE2D_FLOAT(_GzNear);
            #define COARSEST 6

            // One of the tiny mirrors that a rough surface is made of, as the eye sees them (Dupuy and Benyoub 2023).
            float3 Facet(float2 luck, float3 toEye, float3 up, float rough)
            {
                float3 side = normalize(abs(up.y) < 0.99 ? cross(float3(0, 1, 0), up) : float3(1, 0, 0)), front = cross(up, side);
                float3 v = normalize(float3(rough * dot(toEye, side), rough * dot(toEye, front), dot(toEye, up)));
                float turn = TWO_PI * luck.x, z = (1 - luck.y) * (1 + v.z) - v.z, wide = sqrt(saturate(1 - z * z));
                float3 h = float3(wide * cos(turn), wide * sin(turn), z) + v;
                h = normalize(float3(rough * h.xy, max(h.z, 1e-4)));
                return side * h.x + front * h.y + up * h.z;
            }

            // Pixel of the small picture and depth.
            float3 Cell(float3 at)
            {
                float4 clip = TransformWorldToHClip(at);
                return float3(ToPicture(clip.xy / clip.w) * _GzMirrorSize.xy, clip.z / clip.w);
            }

            void Frag(Varyings input, out half4 seen : SV_Target0, out float reach : SV_Target1)
            {
                seen = 0;
                reach = 0;
                int2 spot = int2(input.positionCS.xy);
                Ground ground;
                if (_GzMirrorRay.z < 0.5 || !Look(spot, ground)) return;

                half rough = 1 - ground.smooth;
                rough *= rough;
                float2 luck = float2(InterleavedGradientNoise(spot + 0.5, 0), InterleavedGradientNoise(spot.yx + 47.5, 0));
                luck = frac(luck + _GzMirrorRay.y * float2(0.7548776662, 0.5698402910));
                // Narrower than the surface really scatters: the softer pictures that a ray reads make up for the rest.
                float3 way = reflect(-ground.toEye, Facet(luck, ground.toEye, ground.up, max(rough * 0.75, 0.001)));
                float down = dot(way, ground.up);
                if (down < 0.01) way = normalize(way + ground.up * (0.02 - 2 * down));

                float3 start = ground.at + ground.up * (0.012 + ground.far * 0.003);
                float ahead = dot(way, -UNITY_MATRIX_V[2].xyz), eye = dot(start - _WorldSpaceCameraPos, -UNITY_MATRIX_V[2].xyz);
                // A straight line in the world stays one in the picture, so two of its points are enough. The second must not lie behind the eye.
                float3 from = Cell(start), along = Cell(start + way * (ahead < 0 ? min(1, -0.7 * eye / ahead) : 1)) - from;
                along.xy = float2(abs(along.x) < 1e-5 ? 1e-5 : along.x, abs(along.y) < 1e-5 ? 1e-5 : along.y);
                along.z = abs(along.z) < 1e-9 ? -1e-9 : along.z;
                float3 inverse = 1 / along;
                int2 next = int2(along.xy > 0);
                float2 edge = (next * (_GzMirrorSize.xy - 1) + 0.5 - from.xy) * inverse.xy, nudge = sign(along.xy) * 0.01;
                float end = min(edge.x, edge.y), t = min(abs(inverse.x), abs(inverse.y)) * 0.75, hit = -1;
                if (along.z < 0) end = min(end, (1e-6 - from.z) * inverse.z);
                int level = 0, steps = int(_GzMirrorRay.x);
                [loop] for (int i = 0; i < steps && t < end; i++)
                {
                    int2 cell = int2(from.xy + along.xy * t + nudge) >> level;
                    float top = LOAD_TEXTURE2D_LOD(_GzNear, cell, level).r, z = from.z + along.z * t, dive = (top - from.z) * inverse.z;
                    float2 walls = (((cell + next) << level) - from.xy) * inverse.xy;
                    float wall = max(min(walls.x, walls.y), t);
                    bool behind = z <= top, dips = !behind && along.z < 0 && dive < wall;
                    // Open air in the whole square: on to the next one, which may be larger.
                    if (!behind && !dips) { t = wall; level = min(level + 1, COARSEST); continue; }
                    if (level > 0) { t = behind ? t : max(dive, t); level--; continue; }
                    float there = behind ? t : max(dive, t), met = LinearEyeDepth(from.z + along.z * there, _ZBufferParams);
                    if (met - LinearEyeDepth(top, _ZBufferParams) < 0.25 + 0.03 * met) { hit = there; break; }
                    // Far behind something near, a zombie or a post: nobody knows what is there. Look again where it may end.
                    walls = ((((cell >> 2) + next) << 2) - from.xy) * inverse.xy;
                    t = max(min(walls.x, walls.y), t);
                }
                if (hit < 0) return;

                float3 found = from + along * hit;
                float3 thing = ComputeWorldSpacePosition(found.xy * _GzMirrorSize.zw, found.z, UNITY_MATRIX_I_VP);
                float2 then = Past(thing);
                float2 rim = saturate((0.5 - abs(then - 0.5)) * float2(14, 11));
                reach = distance(thing, ground.at);
                // One ray stands for its part of what the surface scatters. Across the view that is little, along it much: the long streaks of a street at night.
                float spread = rough * max(dot(ground.up, ground.toEye), 0.1) * reach, pixel = LinearEyeDepth(found.z, _ZBufferParams) * _GzMirrorRay.w;
                half3 light = SAMPLE_TEXTURE2D_LOD(_GzPicture, sampler_TrilinearClamp, then, clamp(log2(max(spread / pixel, 1)), 0, 5)).rgb;
                half sure = rim.x * rim.y * smoothstep(LEAST, LEAST + 0.14h, ground.smooth) * saturate((MOST_FAR - ground.far) / 20);
                seen = half4(light * sure, sure);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Settle"
            HLSLPROGRAM
            #pragma fragment Frag
            TEXTURE2D(_GzFound); TEXTURE2D_FLOAT(_GzReach); TEXTURE2D(_GzBefore);

            half4 Frag(Varyings input) : SV_Target
            {
                int2 spot = int2(input.positionCS.xy), last = int2(_GzMirrorSize.xy) - 1;
                Ground ground;
                if (!Look(spot, ground)) return 0;
                half rough = 1 - ground.smooth;
                // Rough ground draws lamps out up and down; what is still, is sharp.
                int tall = 1 + int(rough * 5.5h);
                half4 sum = 0, square = 0;
                half all = 0;
                float reach = 0, sure = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    if (abs(y) == 2 && x != 0) continue;
                    int2 tap = clamp(spot + int2(x, y * tall), 0, last);
                    float far = LinearEyeDepth(LOAD_TEXTURE2D_X(_CameraDepthTexture, tap * 2).r, _ZBufferParams), near = LinearEyeDepth(LOAD_TEXTURE2D_X(_CameraDepthTexture, spot * 2).r, _ZBufferParams);
                    half4 light = LOAD_TEXTURE2D(_GzFound, tap);
                    // Not across an edge. Single glaring rays count less, or they would crawl over the ground as sparks.
                    half weight = exp(-0.5h * (x * x + y * y)) * (abs(far - near) < 0.06 * near * tall + 0.03) / (1 + 0.12h * Max3(light.r, light.g, light.b));
                    sum += light * weight;
                    square += light * light * weight;
                    all += weight;
                    reach += LOAD_TEXTURE2D(_GzReach, tap).r * light.a * weight;
                    sure += light.a * weight;
                }
                half4 now = sum / max(all, 1e-4h);
                half4 swing = sqrt(max(square / max(all, 1e-4h) - now * now, 0));
                // The mirrored thing hangs as far behind the ground as it stands before it: that place, not the ground, stays put when the eye moves.
                float2 then = Past(ground.at - ground.toEye * (sure > 0.01 ? reach / sure : 0));
                if (_GzMirrorRay.z < 0.5 || any(then != saturate(then))) return now;
                half4 before = SAMPLE_TEXTURE2D_LOD(_GzBefore, sampler_LinearClamp, then, 0);
                before = clamp(before, now - swing * 1.5h - 0.02h, now + swing * 1.5h + 0.02h);
                return max(lerp(now, before, 0.93h), 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Keep"
            HLSLPROGRAM
            #pragma fragment Frag
            TEXTURE2D(_GzWhole);

            half4 Frag(Varyings input) : SV_Target
            {
                float2 pixel = _GzMirrorSize.zw * 0.5;
                float3 sum = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    // The glint of a lamp on still water can be infinite; times zero that is no number, and bloom makes the whole picture white of it.
                    float2 off = float2(i & 1, i >> 1) * 2 - 1;
                    sum += min(max(0, SAMPLE_TEXTURE2D_LOD(_GzWhole, sampler_LinearClamp, input.uv + off * pixel, 0).rgb), 40);
                }
                return half4(sum * 0.25, 1);
            }
            ENDHLSL
        }
    }
}
