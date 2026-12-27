// Small life of the street: moths around the lamps, steam over pots and stoves, paper that the wind pushes along, sparks at the
// meter boxes. One mesh, one draw call. StreetLife gives each quad its place; everything that moves, moves here.
Shader "GameZombie/Street Life"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+3" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Street Life"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off
            // Premultiplied: alpha 0 glows, alpha 1 covers.
            Blend One OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "GZ_Weather.hlsl"
            #include "GZ_LightOnDrops.hlsl"

            // 0 without sparks, for whoever asked for fewer flashes.
            float _GzSparks;

            struct Attributes
            {
                float3 place : POSITION;
                // Corner -1..1, kind (0 moth, 1 steam, 2 paper, 3 spark), a number 0..1.
                float4 corner : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                nointerpolation half4 light : TEXCOORD2;
                nointerpolation half2 kind : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = float4(2, 2, 2, 1);
                output.corner = input.corner.xy;
                float kind = input.corner.z, luck = input.corner.w, time = _Time.y;
                output.kind = half2(kind, luck);
                float3 at = input.place, side, up, toEye = _WorldSpaceCameraPos - at;
                float far = length(toEye);
                if (far > 32) return output;
                float a = frac(luck * 17.13), b = frac(luck * 91.7), c = frac(luck * 311.3);
                half cover = 1, own = 0;

                if (kind < 0.5)
                {
                    // Circles that never close, with a jerk now and then. Rain keeps them away.
                    if (_GzWeather.y > a) return output;
                    float turn = time * lerp(1.6, 4.2, a) * (b < 0.5 ? -1 : 1) + luck * 40, wide = lerp(0.18, 0.75, c) * (0.75 + 0.35 * sin(time * 1.7 + luck * 60));
                    at += float3(cos(turn) * wide, -0.12 - 0.5 * b + 0.22 * sin(turn * 1.37 + time * 2.3), sin(turn * 0.93) * wide);
                    at += 0.05 * sin(float3(time * 13 + a * 9, time * 17 + b * 9, time * 11 + c * 9));
                    float3 view = normalize(_WorldSpaceCameraPos - at);
                    // Wings: the quad opens and folds.
                    side = normalize(cross(float3(0, 1, 0), view)) * max(0.017, far * 0.0011) * (0.35 + 0.65 * abs(sin(time * 34 + luck * 50)));
                    up = normalize(cross(view, side)) * max(0.013, far * 0.0009);
                    float near = distance(at, input.place);
                    own = 0.5 / (0.25 + near * near) * saturate((32 - far) / 8);
                    cover = 0.6;
                }
                else if (kind < 1.5)
                {
                    float age = frac(time * 0.3 + luck), grow = lerp(0.1, 0.42, age);
                    at += float3(0.22 * age * age + 0.07 * sin(time * 0.8 + luck * 30 + age * 4), 1.25 * age, 0.1 * age * sin(luck * 50));
                    float3 view = normalize(_WorldSpaceCameraPos - at), right = normalize(cross(float3(0, 1, 0), view)), high = cross(view, right);
                    float spin = luck * 6.28 + age * 1.3, sine = sin(spin), cosine = cos(spin);
                    side = (right * cosine + high * sine) * grow;
                    up = (high * cosine - right * sine) * grow;
                    // Nobody may hide in it, and nothing: a hand's breadth from the eye it is gone.
                    cover = 0.16 * smoothstep(0, 0.12, age) * (1 - age) * (1 - age) * saturate((far - 1) / 1.5) * saturate((32 - far) / 8);
                }
                else if (kind < 2.5)
                {
                    if (_GzWeather.x > 0.25) return output;
                    // Lies still, then a gust takes it a few metres on, and another one back.
                    float turn = time / lerp(11, 19, a) + b * 2, whole = floor(turn), moved = smoothstep(0, 0.22, turn - whole), gust = moved * (1 - moved) * 4;
                    float way = fmod(whole, 2) < 0.5 ? moved : 1 - moved, angle = c * 6.28;
                    at += float3(cos(angle), 0, sin(angle)) * ((way - 0.5) * lerp(1.5, 3, a));
                    at.y += 0.025 + gust * lerp(0.1, 0.45, b) * abs(sin(moved * 9 + a * 6)) + 0.012 * sin(time * 6 + luck * 80) * sin(time * 0.7 + a * 9);
                    float roll = angle + moved * 7 * (a - 0.5), tilt = 0.12 + gust * sin(moved * 21 + b * 5);
                    side = float3(cos(roll), 0, sin(roll)) * 0.052;
                    up = normalize(float3(-sin(roll) * cos(tilt), sin(tilt), cos(roll) * cos(tilt))) * 0.074;
                }
                else
                {
                    // All sparks of one box burst together; the box is the number behind the luck.
                    float box = GzHash(input.place.xz), beat = time / lerp(5, 10, box) + box * 9, age = frac(beat) * lerp(5, 10, box) - 0.09 * a;
                    if (_GzSparks <= 0 || age < 0 || age > 0.75 * (0.5 + 0.5 * b)) return output;
                    float round = GzHash(float2(floor(beat), luck * 77)), angle = (luck * 13 + round) * 6.28;
                    float3 speed = float3(cos(angle) * 1.1, 0.4 + 1.5 * frac(round * 7 + b), sin(angle) * 1.1) * (0.5 + c);
                    at += speed * age + float3(0, -4.4, 0) * age * age;
                    float3 now = speed + float3(0, -8.8, 0) * age;
                    up = now * 0.012;
                    side = normalize(cross(now, _WorldSpaceCameraPos - at)) * max(0.0025, far * 0.0007);
                    own = 7 * saturate(1 - age / 0.75);
                    cover = 0;
                }
                output.positionCS = TransformWorldToHClip(at);
                float3 light = kind < 0.5 || kind > 2.5 ? own * (kind < 0.5 ? float3(1, 0.72, 0.42) : float3(1, 0.74, 0.4))
                    : LightAt(at, ComputeNormalizedDeviceCoordinates(at, UNITY_MATRIX_VP)) * (kind < 1.5 ? 0.9 : 0.62);
                output.light = half4(light * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)), cover);
                at += side * input.corner.x + up * input.corner.y;
                output.positionCS = TransformWorldToHClip(at);
                output.eyeDepth = LinearEyeDepth(at, GetWorldToViewMatrix());
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 p = input.corner;
                half kind = input.kind.x;
                // Two wings.
                if (kind < 0.5) return half4(input.light.rgb, input.light.a) * smoothstep(1, 0.6, length(half2(abs(p.x) * 1.5 - 0.6, p.y)));
                if (kind < 1.5)
                {
                    half lumps = GzNoise(p * 2.1 + input.kind.y * 40) * 0.7 + GzNoise(p * 5 + input.kind.y * 90) * 0.3;
                    half scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    half shape = saturate(1 - dot(p, p)) * smoothstep(0.15, 0.75, lumps) * saturate((scene - input.eyeDepth) * 4) * input.light.a;
                    return half4(input.light.rgb * shape, shape);
                }
                // Old print on grey paper.
                if (kind < 2.5) return half4(input.light.rgb * (0.75 + 0.25 * step(0.35, frac(p.y * 6)) * step(abs(p.x), 0.8)), 1);
                return half4(input.light.rgb * (1 - p.x * p.x) * (1 - p.y * p.y), 0);
            }
            ENDHLSL
        }
    }
}
