#ifndef GZ_WEATHER_INCLUDED
#define GZ_WEATHER_INCLUDED

// Set by RainView for everything in the world; all zero while the street is dry, and in every scene without weather.
// How wet things are, how hard it rains, how wet what the player holds is, 1 for the small effects (ripples, drops).
float4 _GzWeather;
// Corner of the map of roofs in xz, one over its size in metres.
float4 _GzRoofArea;
// Height in metres of the highest thing under the open sky, from above.
TEXTURE2D(_GzRoofs); SAMPLER(sampler_GzRoofs);

float GzRoofHeight(float2 xz)
{
    float2 uv = (xz - _GzRoofArea.xy) * _GzRoofArea.zw;
    return any(uv != saturate(uv)) ? -100 : SAMPLE_TEXTURE2D_LOD(_GzRoofs, sampler_GzRoofs, uv, 0).r;
}

// 1 under the open sky, 0 under a roof, with a soft edge: rain does not fall quite straight.
half GzOpenSky(float3 positionWS)
{
    float low = positionWS.y + 0.25;
    float4 roofs = float4(GzRoofHeight(positionWS.xz + float2(0.11, 0.05)), GzRoofHeight(positionWS.xz + float2(-0.05, 0.11)),
        GzRoofHeight(positionWS.xz + float2(-0.11, -0.05)), GzRoofHeight(positionWS.xz + float2(0.05, -0.11)));
    return dot(step(roofs, low), 0.25);
}

float GzHash(float2 p)
{
    float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float GzNoise(float2 p)
{
    float2 cell = floor(p), f = p - cell;
    f = f * f * (3 - 2 * f);
    return lerp(lerp(GzHash(cell), GzHash(cell + float2(1, 0)), f.x), lerp(GzHash(cell + float2(0, 1)), GzHash(cell + 1), f.x), f.y);
}

// How wet the thing at this place is, and how much of it lies under water. Used by the light on the street and by the
// mirror in it, which must agree about every pool.
void GzWetness(float3 at, half3 up, half open, out half wet, out half pool)
{
    half flat = saturate(up.y);
    // Walls only catch what the wind brings, in streaks.
    wet = _GzWeather.x * open * lerp(0.35 * GzNoise(float2(dot(at.xz, float2(1.7, 1.3)), at.y * 0.35) * 2.5), 1, smoothstep(0.2, 0.75, flat));
    // Two sizes of hollows: along the gutter and in the asphalt. Only on the street itself.
    float hollow = GzNoise(at.xz * 0.37 + 11) * 0.65 + GzNoise(at.xz * 1.3) * 0.35;
    half street = smoothstep(0.985, 0.996, flat) * smoothstep(0.3, 0.12, at.y);
    pool = street * open * smoothstep(0.67, 0.53, hollow + (1 - _GzWeather.x) * 0.45) * _GzWeather.x;
}

// Rings of one drop per cell and moment, as the slope of the water.
float2 GzRings(float2 p, float time)
{
    float2 cell = floor(p);
    float luck = GzHash(cell), turn = time + luck, age = frac(turn);
    float2 to = p - cell - 0.5 - (float2(GzHash(cell + floor(turn) * 1.7), GzHash(cell + floor(turn) * 2.3 + 5)) - 0.5) * 0.4;
    float far = length(to), wave = (far - age * 0.5) * 32;
    // Gone before it reaches the edge of its cell, or the grid would show.
    return to / max(far, 0.001) * sin(wave) * smoothstep(6.3, 0, abs(wave)) * (1 - age) * (1 - age) * smoothstep(0.5, 0.35, far);
}

float2 GzRipples(float2 xz, float far)
{
    float2 slope = GzRings(xz * 3.1, _Time.y * 1.35) + GzRings(xz * 4.7 + 17.3, _Time.y * 1.6 + 0.4) * 0.8;
    return slope * (_GzWeather.y * saturate((18 - far) / 8));
}

// What stands mirrored in the ground at this place of the picture: x sharp, y drawn out by the grain of wet asphalt.
// Premultiplied; the alpha says how sure the mirror is.
TEXTURE2D(_GzMirror); TEXTURE2D(_GzMirrorSoft);

half4 GzMirrored(float2 uv, half2 slope, half3 toEye, half3 up, half sharp)
{
    uv += slope * float2(0.05, 0.12);
    half4 seen = lerp(SAMPLE_TEXTURE2D_LOD(_GzMirrorSoft, sampler_LinearClamp, uv, 0), SAMPLE_TEXTURE2D_LOD(_GzMirror, sampler_LinearClamp, uv, 0), sharp);
    half glancing = 1 - saturate(dot(up, toEye)), g2 = glancing * glancing;
    return seen * saturate(lerp(0.6, 1, sharp) * (0.03 + 1.15 * g2 * g2 * glancing));
}

// Drops on a small smooth thing: how far each pushes the normal, and in z how much of a drop is here.
half3 GzDrops(float2 uv, float scale)
{
    float2 p = uv * scale, cell = floor(p), f = p - cell - 0.5;
    float luck = GzHash(cell);
    f -= (float2(GzHash(cell + 7.1), GzHash(cell + 3.7)) - 0.5) * 0.5;
    float size = lerp(0.1, 0.26, luck), inside = saturate(1 - length(f) / size) * step(luck, 0.55);
    return half3(f / size * (inside > 0), smoothstep(0, 0.35, inside));
}
#endif
