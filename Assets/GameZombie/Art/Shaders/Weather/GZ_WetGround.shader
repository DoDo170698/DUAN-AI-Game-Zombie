// Rain on everything URP Lit draws, without touching a material or the baked light: one triangle over the whole picture
// writes into the decal buffer, from which URP Lit takes colour, normal and smoothness before it adds the light.
// Up-turned faces under the open sky get wet, hollows of the street fill with water, water in the rain has rings.
Shader "GameZombie/Wet Ground"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "DBufferMesh"
            Tags { "LightMode" = "DBufferMesh" }
            Cull Off ZWrite Off ZTest Always
            Blend 0 SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            Blend 1 SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            Blend 2 SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "GZ_Weather.hlsl"

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return float4(positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
            }

            void Frag(float4 positionCS : SV_POSITION, out half4 colour : SV_Target0, out half4 normal : SV_Target1, out half4 surface : SV_Target2)
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (depth <= 0) discard;
            #else
                if (depth >= 1) discard;
            #endif
                float3 at = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                half3 up = SampleSceneNormals(uv);
                half open = GzOpenSky(at + up * 0.15);
                if (open <= 0) discard;
                float far = distance(at, _WorldSpaceCameraPos);

                half flat = saturate(up.y), wet, pool;
                GzWetness(at, up, open, wet, pool);

                half3 water = half3(0, 1, 0);
                half calm = 0;
                if (_GzWeather.y * _GzWeather.w > 0 && flat > 0.9 && far < 18)
                {
                    float2 slope = GzRipples(at.xz, far) * lerp(0.12, 0.3, pool);
                    water = normalize(half3(slope.x, 1, slope.y));
                    calm = saturate(dot(abs(slope), 6));
                }
                // Wet stone is darker, under water darker still.
                colour = half4(0, 0, 0, wet * lerp(0.4, 0.5, pool));
                // The film of water fills the grain: without that every pebble glitters by itself.
                normal = half4(lerp(up, water, max(pool, 0.7 * flat * flat)) * 0.5 + 0.5, max(pool * 0.94, wet * flat * flat * (0.55 + 0.2 * calm)));
                surface = half4(0, 1, lerp(0.8, 0.96, pool), wet * lerp(0.8, 1, pool));
            }
            ENDHLSL
        }
    }
}
