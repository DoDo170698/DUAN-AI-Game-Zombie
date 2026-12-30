#ifndef GZ_SURFACE_MIRROR_INCLUDED
#define GZ_SURFACE_MIRROR_INCLUDED

// URP asks a function of this name for the reflection before it looks at the reflection probes, but answers only behind a
// define that Unity has not released. This one answers with what StreetMirrorFeature found; include it before Lighting.hlsl.
#define SAMPLE_SCREEN_SPACE_REFLECTION_INCLUDED
#include "../Weather/GZ_Weather.hlsl"

// 1 while the mirror runs.
float _GzMirrorOn;
// How far the grain of the surface tilts it here, in the world: breaks up the mirror, which knows only every second pixel.
static half2 s_GzTilt = 0;

half4 GetScreenSpaceReflection(float2 uv, float3 positionWS, float perceptualRoughness)
{
    if (_GzMirrorOn < 0.5 || perceptualRoughness > 0.7) return 0;
    half4 seen = SAMPLE_TEXTURE2D_LOD(_GzMirror, sampler_LinearClamp, uv + s_GzTilt * float2(0.02, 0.06), 0);
    return half4(seen.rgb / max(seen.a, 0.001), saturate(seen.a));
}
#endif
