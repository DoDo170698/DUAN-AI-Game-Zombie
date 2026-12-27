// Blood stains and bullet holes: a box around the mark that multiplies whatever surface the depth texture shows inside it.
// It follows uneven walls, needs no renderer feature, keeps the light the surface already has, and draws the whole pool in
// one instanced call.
Shader "GameZombie/Impact Decal"
{
    Properties
    {
        [NoScaleOffset] _Marks("Marks 4x4 (RGB multiplier, 0.5 = none; A mask)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "ImpactDecal"
            Tags { "LightMode" = "UniversalForward" }
            // The far side of the box, so that it still works with the camera inside.
            Cull Front ZTest GEqual ZWrite Off
            Blend DstColor SrcColor, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Marks); SAMPLER(sampler_Marks);
            UNITY_INSTANCING_BUFFER_START(Props)
                // x cell of the atlas, y opacity, z size reached so far (0..1), w world size of the box
                UNITY_DEFINE_INSTANCED_PROP(float4, _Mark)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 mark = UNITY_ACCESS_INSTANCED_PROP(Props, _Mark);
                float2 screen = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 position = ComputeWorldSpacePosition(screen, depth, UNITY_MATRIX_I_VP);
                float3 local = TransformWorldToObject(position);
                clip(0.5 - abs(local));
                float2 uv = local.xy / max(mark.z, 0.01) + 0.5;
                clip(uv.x * uv.y > 0 && uv.x < 1 && uv.y < 1 && uv.x > 0 ? 1 : -1);

                // Faces turned away from the mark stay clean.
                float3 normal = normalize(cross(ddy(position), ddx(position)));
                float3 axis = normalize(TransformObjectToWorldDir(float3(0, 0, 1), false));
                half facing = smoothstep(0.35, 0.7, abs(dot(normal, axis)));
                half depthFade = saturate((0.5 - abs(local.z)) * 6);

                // The atlas needs its own mip level: screen derivatives jump at the edge of the surface.
                float metresPerPixel = LinearEyeDepth(depth, _ZBufferParams) * 2 / (UNITY_MATRIX_P._m11 == 0 ? 1 : abs(UNITY_MATRIX_P._m11)) / _ScaledScreenParams.y;
                float level = clamp(log2(max(metresPerPixel * 512 / max(mark.w, 0.01), 1e-4)), 0, 6);
                float cell = floor(mark.x + 0.5);
                float2 atlas = (float2(fmod(cell, 4), 3 - floor(cell / 4)) + clamp(uv, 0.01, 0.99)) * 0.25;
                half4 stain = SAMPLE_TEXTURE2D_LOD(_Marks, sampler_Marks, atlas, level);
                return half4(lerp(half3(0.5, 0.5, 0.5), stain.rgb, stain.a * mark.y * facing * depthFade), 1);
            }
            ENDHLSL
        }
    }
}
