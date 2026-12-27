// Falling rain, splashes where it lands and water that runs off the roofs. Nothing moves on the processor: every drop finds its
// own place from its number and the time, in a box that goes with the camera, and leaves out what is under a roof.
// Drops have no light of their own. They show the lamps behind them: baked ones through the light probes, live ones directly.
Shader "GameZombie/Rain"
{
    Properties
    {
        _Box("Box of rain around the eyes, metres", Vector) = (22, 13, 22, 0)
        _Fall("Metres per second, wind in x and z", Vector) = (0.9, 9.5, 0.5, 0)
        _Bright("Brightness of streaks, splashes, runs", Vector) = (0.5, 0.75, 0.9, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL

        Pass
        {
            Name "Rain"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GZ_Weather.hlsl"
            #include "GZ_LightOnDrops.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Box, _Fall, _Bright;
            CBUFFER_END

            struct Attributes
            {
                // Streaks and splashes: a number 0..1 in each axis. Runs: the edge of the roof they fall from, metres.
                float3 place : POSITION;
                // Corner -1..1, kind (0 streak, 1 splash, 2 run), another number 0..1.
                float4 corner : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                nointerpolation half3 light : TEXCOORD1;
                nointerpolation half3 kind : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = float4(2, 2, 2, 1);
                output.corner = input.corner.xy;
                float3 eye = _WorldSpaceCameraPos;
                float kind = input.corner.z, luck = input.corner.w;
                float rain = _GzWeather.y;
                // Fewer drops for light rain, in the same places. Roofs go on dripping when it is over.
                if (kind < 1.5 && (luck > rain || rain <= 0)) return output;

                float3 at, side, along;
                half strength;
                if (kind < 0.5)
                {
                    float3 fall = float3(_Fall.x, -_Fall.y * lerp(0.85, 1.15, luck), _Fall.z);
                    float3 free = input.place * _Box.xyz + fall * _Time.y, low = eye - _Box.xyz * float3(0.5, 0.42, 0.5);
                    // Whatever leaves the box on one side comes in on the other.
                    at = low + frac((free - low) / _Box.xyz) * _Box.xyz;
                    float far = distance(at, eye);
                    if (GzRoofHeight(at.xz) > at.y || far < 0.55) return output;
                    along = fall * 0.024;
                    side = normalize(cross(along, at - eye)) * max(0.0016, far * 0.0006);
                    strength = 1.25 * _Bright.x * smoothstep(0.7, 2.4, far) * saturate((_Box.x * 0.5 - length(at.xz - eye.xz)) / 3);
                }
                else if (kind < 1.5)
                {
                    // One life after the other, each somewhere else.
                    float turn = _Time.y * 3.1 + luck * 17, life = floor(turn), age = turn - life;
                    float2 spot = frac(input.place.xz + float2(GzHash(float2(life, luck * 91)), GzHash(float2(luck * 57, life)))) * 15 - 7.5;
                    // More of them where one looks closely.
                    spot *= 0.35 + 0.65 * length(spot) / 7.5;
                    at.xz = eye.xz + spot;
                    at.y = GzRoofHeight(at.xz);
                    if (at.y < eye.y - 6 || at.y > eye.y + 0.2) return output;
                    float grow = 0.35 + 0.65 * age;
                    side = normalize(cross(float3(0, 1, 0), at - eye)) * 0.035 * grow;
                    along = float3(0, 0.045 * grow, 0);
                    at.y += 0.04 * grow;
                    strength = _Bright.y * (1 - age) * saturate((7.5 - length(spot)) / 2);
                    output.kind.z = age;
                }
                else
                {
                    // A chain of drops from the edge down to whatever is below.
                    at = input.place;
                    float far = distance(at.xz, eye.xz);
                    if (far > 24) return output;
                    float ground = GzRoofHeight(at.xz), tall = clamp(at.y - ground, 0, 7);
                    // The edge itself stands in the map; one step out is the street.
                    if (tall < 0.4) return output;
                    at.y -= tall * 0.5;
                    // Thin, and next to nothing beside the eyes: there a run would stand in the picture like a pole.
                    side = normalize(cross(float3(0, 1, 0), at - eye)) * clamp(far * 0.0016, 0.0025, 0.009);
                    along = float3(0, tall * 0.5, 0);
                    strength = _Bright.z * saturate((24 - far) / 8) * smoothstep(0.6, 4, far) * _GzWeather.x;
                    output.kind.z = tall;
                }
                output.positionCS = TransformWorldToHClip(at);
                output.light = LightAt(at, output.positionCS.xy / max(output.positionCS.w, 0.01) * float2(0.5, 0.5 * _ProjectionParams.x) + 0.5)
                    * strength * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z));
                output.positionCS = TransformWorldToHClip(at + side * input.corner.x + along * input.corner.y);
                output.kind.xy = half2(kind, luck);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half x = input.corner.x, shape;
                if (input.kind.x < 0.5) shape = (1 - x * x) * (1 - input.corner.y * input.corner.y);
                else if (input.kind.x < 1.5)
                {
                    // A crown: a low ring and three beads above it.
                    half y = input.corner.y, age = input.kind.z;
                    half ring = saturate(1 - abs(length(half2(x, (y + 0.75) * 3.2)) - 0.75) * 5);
                    half beads = 0;
                    for (int i = -1; i <= 1; i++) beads += saturate(1 - length(half2(x - i * 0.55 * age, y + 0.6 - (1.6 - 0.35 * abs(i)) * 4 * age * (1 - age))) * 6);
                    shape = ring + beads;
                }
                else
                {
                    // Falls faster the lower it is, so the chain tears into drops.
                    float down = (1 - input.corner.y) * 0.5 * input.kind.z, seconds = sqrt(down * 0.204);
                    float bead = frac((seconds - _Time.y) * 5 + input.kind.y * 7);
                    half torn = saturate(down * 0.8);
                    shape = (1 - x * x) * lerp(0.35, smoothstep(0.55, 0, abs(bead - 0.5) * lerp(1.2, 3, torn)), saturate(down * 2)) * lerp(0.5, 1, input.kind.y);
                }
                return half4(input.light * shape, 0);
            }
            ENDHLSL
        }

        Pass
        {
            // Once per scene: turns the depth seen from above into metres. With a light mode that nobody draws: without one, URP would
            // draw this pass with the drops, over the whole picture and thirty times white.
            Name "Roofs"
            Tags { "LightMode" = "GzRoofs" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_GzDepthFromAbove);
            // Height at depth 0, height at depth 1.
            float4 _GzDepthRange;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(id);
                output.uv = GetFullScreenTriangleTexCoord(id);
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                return lerp(_GzDepthRange.x, _GzDepthRange.y, SAMPLE_TEXTURE2D_LOD(_GzDepthFromAbove, sampler_PointClamp, input.uv, 0).r);
            }
            ENDHLSL
        }
    }
}
