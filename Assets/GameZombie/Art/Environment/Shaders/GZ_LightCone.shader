// Light hanging in damp air. With _Volume on, the mesh is only the hull of a cone from the origin one metre down, and every
// ray through it gathers drifting haze on its way, up to whatever stands in the light. Without it the mesh itself glows: an
// additive shell that fades with depth, near the eye and at its silhouette, vertex colour alpha along it.
Shader "GameZombie/LightCone"
{
    Properties
    {
        [MainColor] _Color("Colour", Color) = (1, 0.65, 0.3, 1)
        _Strength("Strength", Range(0, 2)) = 0.1
        _Rim("Silhouette falloff", Range(0, 6)) = 1.6
        [Toggle] _Volume("Haze inside a cone, not a shell", Float) = 1
        _FadeNear("Fade near the eye, metres", Range(0.05, 6)) = 2.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            // What stands in the haze hides only the haze behind it, so the picture of depths decides, not the hull.
            ZTest Always
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/GameZombie/Art/Shaders/Weather/GZ_Weather.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
                half _Rim;
                half _FadeNear;
                half _Volume;
            CBUFFER_END

            // 1 while StreetAirFeature runs.
            float _GzAirOn;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half brightness : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
                nointerpolation float3 eyeOS : TEXCOORD5;
                nointerpolation half radius : TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.brightness = input.color.a;
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.positionOS = input.positionOS.xyz;
                output.eyeOS = TransformWorldToObject(_WorldSpaceCameraPos);
                output.radius = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                // StreetAirFeature lights the air of the whole street: no cone then.
                if (_Volume > 0.5 && _GzAirOn > 0.5) output.positionCS = float4(2, 2, 2, 1);
                return output;
            }

            // Slow swirls about a metre wide; mean 0.6.
            half Wisps(float3 p)
            {
                float t = _Time.y;
                p += float3(0.14, -0.05, 0.06) * t;
                half broad = sin(p.x * 1.3 + sin(p.z * 1.7 + t * 0.21) * 1.4) * sin(p.y * 1.6 + sin(p.x * 1.1 - t * 0.17) * 1.3);
                half fine = sin(p.z * 3.7 + sin(p.y * 2.9 + t * 0.33) * 1.6) * sin(p.x * 3.1 + p.y * 2.3 + sin(p.z * 2.2));
                return saturate(0.6 + 0.42 * broad + 0.28 * fine);
            }

            // Brightness gathered along the ray. s counts in distances from the eye to this fragment.
            half Gather(float3 o, float3 d, float distance, float behind, half radius, float2 pixel)
            {
                const float top = 0.05, spread = 0.95;
                float p = top - spread * o.y, q = -spread * d.y;
                float a = dot(d.xz, d.xz) - q * q, b = dot(o.xz, d.xz) - p * q, c = dot(o.xz, o.xz) - p * p, root = b * b - a * c;
                float2 slab = float2(-o.y, -1 - o.y) / (abs(d.y) > 1e-5 ? d.y : 1e-5);
                slab = float2(min(slab.x, slab.y), max(slab.x, slab.y));
                if (root <= 0 || abs(a) < 1e-7) return 0;
                root = sqrt(root);
                float2 wall = float2(-b - root, -b + root) / a;
                wall = float2(min(wall.x, wall.y), max(wall.x, wall.y));
                // Steeper than the wall of the cone: the ray meets it once here and once in its mirror image above the lamp.
                if (a < 0) wall = d.y < 0 ? float2(wall.y, 1e6) : float2(-1e6, wall.x);
                // The hull has no floor. Rays that leave through the wall count there, the others where they came in.
                bool leaves = wall.y < slab.y, atExit = abs(1 - wall.y) < abs(1 - wall.x);
                if (leaves && !atExit) return 0;
                float from = max(max(wall.x, slab.x), 0.3 / distance), to = min(min(wall.y, slab.y), behind);
                if (to <= from) return 0;

                const int steps = 8;
                float step = (to - from) / steps, s = from + step * InterleavedGradientNoise(pixel, int(_Time.y * 60) & 63);
                half sum = 0;
                [unroll] for (int i = 0; i < steps; i++, s += step)
                {
                    float3 at = o + d * s;
                    half down = saturate(-at.y), wide = top + spread * down;
                    half inside = saturate(1 - dot(at.xz, at.xz) / (wide * wide)), fading = 1 - down;
                    sum += inside * inside * fading * sqrt(fading) / (wide + 0.25) * saturate((s * distance - 0.4) / _FadeNear) * Wisps(TransformObjectToWorld(at));
                }
                return sum * (step * distance / radius) * (3.2 + 1.4 * _GzWeather.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float eye = LinearEyeDepth(input.positionWS, GetWorldToViewMatrix());
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                if (_Volume > 0.5)
                {
                    half haze = Gather(input.eyeOS, input.positionOS - input.eyeOS, distance(input.positionWS, _WorldSpaceCameraPos), scene / max(eye, 1e-4), input.radius, input.positionCS.xy);
                    return half4(_Color.rgb * (min(haze, 3) * _Strength * ComputeFogIntensity(input.fog)), 0);
                }
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = abs(dot(normalize(input.normalWS), view));
                half fade = saturate((scene - eye) * 1.2) * saturate((eye - 0.4) / _FadeNear) * (_Rim > 0 ? pow(facing, _Rim) : 1);
                half amount = fade * input.brightness * _Strength;
                amount *= ComputeFogIntensity(input.fog);
                return half4(_Color.rgb * amount, 0);
            }
            ENDHLSL
        }
    }
}
