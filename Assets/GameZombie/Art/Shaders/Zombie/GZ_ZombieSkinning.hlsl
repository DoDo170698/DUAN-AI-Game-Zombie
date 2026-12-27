#ifndef GZ_ZOMBIE_SKINNING_INCLUDED
#define GZ_ZOMBIE_SKINNING_INCLUDED

// The one place that turns bones into positions: a different formula in another pass would open holes in the depth prepass.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BloodColor;
half4 _RimColor;
half _Cutoff;
half _BumpScale;
half _RimStrength;
half _EmissionStrength;
half _CrackScale;
half _LampGroups;
CBUFFER_END

struct ZombieLook
{
    // Cloth tint, skin brightness.
    float4 tint;
    // Blood level, hit flash, how much is still there (1 = whole), 1 when the last frame showed another body here.
    float4 state;
};

StructuredBuffer<float4> _ZombiePalette;
StructuredBuffer<float4> _ZombiePalettePrevious;
StructuredBuffer<ZombieLook> _ZombieLooks;
uint _ZombieBoneCount;

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_SurfaceMap); SAMPLER(sampler_SurfaceMap);
TEXTURE2D(_IdMap); SAMPLER(sampler_IdMap);
#if defined(_OUTFITS)
TEXTURE2D_ARRAY(_Outfits); SAMPLER(sampler_Outfits);
#endif

// Colour with the hair cutout in A. Every outfit has the same hair, so the passes that only cut may leave the number out.
half4 ZombieColor(float2 uv, float outfit = 0)
{
#if defined(_OUTFITS)
    return SAMPLE_TEXTURE2D_ARRAY(_Outfits, sampler_Outfits, uv, outfit);
#else
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
#endif
}

struct ZombieAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float4 bones : TEXCOORD2;
    float4 weights : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// The palette is in world space, so the matrix of the instance is free to carry the slot.
uint ZombieSlot()
{
    return (uint)(UNITY_MATRIX_M._m00 + 0.5) - 1;
}

float3x4 BoneMatrix(StructuredBuffer<float4> palette, uint slot, float4 bones, float4 weights)
{
    float3x4 m = 0;
    [unroll] for (uint i = 0; i < 4; i++)
    {
        [branch] if (weights[i] > 0)
        {
            uint o = (slot * _ZombieBoneCount + (uint)(bones[i] + 0.5)) * 3;
            m += weights[i] * float3x4(palette[o], palette[o + 1], palette[o + 2]);
        }
    }
    return m;
}

float3 ZombiePositionWS(ZombieAttributes input, uint slot, out float3x4 m)
{
    m = BoneMatrix(_ZombiePalette, slot, input.bones, input.weights);
    // A hat comes as it fits each body, with the number of the body beside its only bone. The others fold up under the ground.
    float body = UNITY_MATRIX_M._m02;
    if (body > 0.5 && abs(input.bones.y - body) > 0.5) return float3(0, -1000, 0);
    return mul(m, float4(input.positionOS.xyz, 1));
}

float3 ZombiePreviousPositionWS(ZombieAttributes input, uint slot, float3 current)
{
    if (_ZombieLooks[slot].state.w > 0.5) return current;
    return mul(BoneMatrix(_ZombiePalettePrevious, slot, input.bones, input.weights), float4(input.positionOS.xyz, 1));
}

void ClipZombie(half alpha, float there, float2 pixel)
{
    clip(alpha - _Cutoff);
    clip(there - 0.004 - 0.99 * InterleavedGradientNoise(pixel, 0));
}
#endif
