#ifndef GZ_SURFACE_INPUT_INCLUDED
#define GZ_SURFACE_INPUT_INCLUDED

// Stands in for LitInput.hlsl of URP, whose passes then run unchanged with the properties of this shader.
#define UNIVERSAL_LIT_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "GZ_SurfaceMirror.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"

// The same in every pass, or the SRP Batcher and the GPU Resident Drawer let go of the walls.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
float4 _Tiles;
half4 _BaseColor;
half4 _UnderColor;
half4 _Fallen;
half4 _Stain;
half4 _Foot;
half4 _Damp;
half4 _Road;
half _Smoothness;
half _BumpScale;
half _OcclusionStrength;
half _World;
half _Shift;
half _Cutoff;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_UnderMap); SAMPLER(sampler_UnderMap); TEXTURE2D(_UnderNormal); TEXTURE2D(_UnderMask);
TEXTURE2D(_MossMap); TEXTURE2D(_MossNormal);
TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap); TEXTURE2D(_GrainMap);

// For the lightmapper only: it wants the colour that a wall throws at its neighbours, not every stain.
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surface)
{
    surface = (SurfaceData)0;
    half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, uv);
    surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb * (1 - 0.25h * _Damp.x);
    surface.metallic = mask.r;
    surface.smoothness = mask.a * _Smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = 1;
    surface.alpha = 1;
}
#endif
