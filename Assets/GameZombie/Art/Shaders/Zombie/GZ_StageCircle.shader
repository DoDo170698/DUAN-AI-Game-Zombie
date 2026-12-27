// A circle of stage lights on the ground. Each state is another shape, so a grey picture tells them apart:
// ready = a thin ring of bulbs, powered = a pool of light whose thick rim runs out, cooling = a dark disc whose thin rim fills up
// again, burnt = a black cross.
Shader "GameZombie/Stage Circle"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" "IgnoreProjector" = "True" }
        Pass
        {
            Name "StageCircle"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Offset -4, -4
            Blend One OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Metres from the middle, fog.
                float3 local : TEXCOORD0;
                // State, share of its time left, 1 when the team is sent here, radius.
                nointerpolation float4 state : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float4x4 m = UNITY_MATRIX_M;
                output.positionCS = TransformWorldToHClip(float3(m._m03 + input.positionOS.x * m._m00, m._m13, m._m23 + input.positionOS.z * m._m22));
                output.local = float3(input.positionOS.xz * m._m00, ComputeFogFactor(output.positionCS.z));
                output.state = float4(m._m01, m._m21, m._m11 - 1, m._m00 / 2.24);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float mode = round(input.state.x), radius = input.state.w, far = length(input.local.xy);
                float soft = fwidth(far) + 0.015, turn = atan2(input.local.x, input.local.y) / 6.2831853 + 0.5;
                float inside = radius - far;
                half disc = smoothstep(-soft, soft, inside);
                half3 color = 0;
                half dark = 0;
                if (mode < 0.5)
                {
                    // Bulbs around the edge.
                    float along = (frac(turn * 40) - 0.5) * radius * 6.2831853 / 40;
                    half bulb = smoothstep(0.13, 0.07, length(float2(along, inside - 0.12)));
                    half ring = 1 - smoothstep(0.015, 0.015 + soft, abs(inside - 0.12));
                    half call = input.state.z * (0.5 + 0.5 * cos(_Time.y * 6.2831853));
                    half waves = smoothstep(0.75, 0.95, frac(far * 0.8 + _Time.y * 1.5));
                    color = half3(1, 0.86, 0.6) * (bulb * (0.75 + 1.6 * call) + ring * 0.12 + input.state.z * disc * waves * 0.35);
                }
                else if (mode < 1.5)
                {
                    half rays = smoothstep(0.35, 0.65, abs(frac(turn * 12 + _Time.y * 0.08) - 0.5) * 2);
                    half left = step(turn, input.state.y);
                    half rim = 1 - smoothstep(0.16, 0.16 + soft, abs(inside - 0.17));
                    // Light only, brightest in the middle: the asphalt stays asphalt. The rim is the clock.
                    half middle = saturate(1 - far / radius);
                    color = half3(0.72, 0.9, 1) * (disc * (0.02 + middle * middle * 0.24 + 0.025 * rays) + rim * (left * 2 + 0.1));
                }
                else if (mode < 2.5)
                {
                    half back = step(turn, 1 - input.state.y);
                    half rim = 1 - smoothstep(0.035, 0.035 + soft, abs(inside - 0.12));
                    color = half3(0.5, 0.62, 0.75) * rim * (back * 0.55 + 0.04);
                    dark = 0.45 * disc;
                }
                else
                {
                    float2 cross = abs(float2(input.local.x + input.local.y, input.local.x - input.local.y)) * 0.7071;
                    half bars = smoothstep(0.42 + soft, 0.42, min(cross.x, cross.y)) * disc;
                    half rim = 1 - smoothstep(0.1, 0.1 + soft, abs(inside - 0.12));
                    dark = saturate(0.35 * disc + 0.6 * max(bars, rim));
                    // Glowing rests in the seams of the cross.
                    half seam = (1 - smoothstep(0.03, 0.09, abs(min(cross.x, cross.y) - 0.42))) * disc;
                    color = half3(1, 0.25, 0.06) * seam * (0.22 + 0.08 * sin(_Time.y * 2.1));
                }
                half fog = ComputeFogIntensity(input.local.z);
                return half4(color * fog, dark * fog);
            }
            ENDHLSL
        }
    }
}
