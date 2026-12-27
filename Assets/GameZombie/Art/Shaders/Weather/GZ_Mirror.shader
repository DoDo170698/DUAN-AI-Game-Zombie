// The street as a mirror, for rain and for puddles: sends a ray from every piece of flat ground up into the picture that the
// camera has just drawn. StreetMirrorFeature runs the passes: find, draw out sideways and up, lay over the wet street.
// Puddles of a dry stage show the result themselves, see GZ_PuddleMirror.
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

        TEXTURE2D(_GzPicture);
        // One over the size of the small picture; steps of the ray.
        float4 _GzMirrorSize;

        float2 ToPicture(float2 ndc)
        {
        #if UNITY_UV_STARTS_AT_TOP
            ndc.y = -ndc.y;
        #endif
            return ndc * 0.5 + 0.5;
        }

        bool IsSky(float depth)
        {
        #if UNITY_REVERSED_Z
            return depth <= 0;
        #else
            return depth >= 1;
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "Find"
            HLSLPROGRAM
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                float depth = SampleSceneDepth(input.uv);
                if (IsSky(depth)) return 0;
                half3 up = SampleSceneNormals(input.uv);
                // Ground only. The grain of the asphalt still counts as flat.
                if (up.y < 0.75) return 0;
                float3 at = ComputeWorldSpacePosition(input.uv, depth, UNITY_MATRIX_I_VP), toEye = _WorldSpaceCameraPos - at;
                float far = length(toEye);
                toEye /= far;
                // From straight above, water shows its bottom; far away the haze swallows the mirror.
                if (toEye.y > 0.92 || toEye.y < 0.004 || far > 60) return 0;
                float3 way = float3(-toEye.x, toEye.y, -toEye.z);

                const float reach = 45;
                float4 from = TransformWorldToHClip(at + float3(0, 0.02 + far * 0.002, 0)), to = TransformWorldToHClip(at + way * reach);
                float2 a = from.xy / from.w, b = to.xy / to.w, along = b - a;
                // Stops where the ray leaves the picture.
                float2 edge = (sign(along) - a) / (abs(along) > 1e-5 ? along : 1e-5);
                float most = saturate(min(edge.x, edge.y));
                float2 inverse = 1 / float2(from.w, to.w);
                float steps = _GzMirrorSize.z, step = most / steps;
                float noise = InterleavedGradientNoise(input.positionCS.xy, int(_Time.y * 60) & 63);
                float last = 0, found = -1;
                [loop] for (float i = 0; i < steps; i++)
                {
                    float t = (i + 0.2 + noise * 0.8) * step;
                    float2 uv = ToPicture(a + along * t);
                    float ray = 1 / lerp(inverse.x, inverse.y, t), before = 1 / lerp(inverse.x, inverse.y, last);
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), behind = ray - scene;
                    // Whatever is much nearer than the ray, like the gun in the hands, only hides what the mirror would show.
                    if (behind > 0 && behind < 0.35 + 1.5 * abs(ray - before)) { found = t; break; }
                    last = t;
                }
                if (found < 0) return 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float t = (last + found) * 0.5;
                    float2 uv = ToPicture(a + along * t);
                    if (1 / lerp(inverse.x, inverse.y, t) > LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams)) found = t; else last = t;
                }
                float2 ndc = a + along * found, hit = ToPicture(ndc);
                if (IsSky(SampleSceneDepth(hit))) return 0;
                // The glint of a lamp on still water can be infinite; times zero that is no number, and bloom makes the whole picture white of it.
                float3 seen = min(max(0, SAMPLE_TEXTURE2D_LOD(_GzPicture, sampler_LinearClamp, hit, 0).rgb), 1000);
                // A bare tube is a hundred times brighter than the wall beside it, and single rays to it would sparkle.
                float bright = max(seen.r, max(seen.g, seen.b));
                seen *= min(1, 5 / max(bright, 0.001));
                half2 rim = saturate((1 - abs(ndc)) * half2(6, 5));
                half sure = rim.x * rim.y * saturate((60 - far) / 20) * saturate((0.92 - toEye.y) * 6);
                return half4(seen * sure, sure);
            }
            ENDHLSL
        }

        Pass
        {
            // Wet grain throws lamps up and down much farther than sideways: the long streaks of a street at night.
            Name "Draw Out"
            HLSLPROGRAM
            #pragma fragment Frag
            // Way of the blur in pixels of the small picture.
            float4 _GzMirrorWay;

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sum = 0;
                half all = 0;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, int(_Time.y * 60) & 63) - 0.5;
                for (int i = -4; i <= 4; i++)
                {
                    float place = (i + jitter) / 4;
                    half weight = exp(-2.2 * place * place);
                    sum += SAMPLE_TEXTURE2D_LOD(_GzPicture, sampler_LinearClamp, input.uv + _GzMirrorWay.xy * _GzMirrorSize.xy * place, 0) * weight;
                    all += weight;
                }
                return sum / all;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay Over"
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                float depth = SampleSceneDepth(input.uv);
                if (IsSky(depth)) discard;
                half3 up = SampleSceneNormals(input.uv);
                if (up.y < 0.75) discard;
                float3 at = ComputeWorldSpacePosition(input.uv, depth, UNITY_MATRIX_I_VP);
                half open = GzOpenSky(at + up * 0.15), wet, pool;
                if (open <= 0) discard;
                GzWetness(at, up, open, wet, pool);
                float far = distance(at, _WorldSpaceCameraPos);
                half2 slope = far < 18 && _GzWeather.w > 0 ? GzRipples(at.xz, far) * 0.5 : 0;
                half4 seen = GzMirrored(input.uv, slope + up.xz * 0.1 * (1 - pool), (_WorldSpaceCameraPos - at) / far, half3(0, 1, 0), pool) * wet;
                seen.rgb *= ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(at).z));
                return seen;
            }
            ENDHLSL
        }
    }
}
