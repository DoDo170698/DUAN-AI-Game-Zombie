#ifndef GZ_LAMPS_INCLUDED
#define GZ_LAMPS_INCLUDED

// The lamps near the camera that shine only through the lightmaps, from StreetLamps.cs, nearest first.
#define GZ_MOST_LAMPS 24
#define GZ_LAMP_TILE 48
#define GZ_LAMP_ACROSS 16
#define GZ_LAMP_DOWN 8
// Place and range; light; direction; cosine of the edge, sharpness of the edge, place in the picture of the walls.
float4 _GzLampAt[GZ_MOST_LAMPS];
float4 _GzLampTint[GZ_MOST_LAMPS];
float4 _GzLampWay[GZ_MOST_LAMPS];
float4 _GzLampCone[GZ_MOST_LAMPS];
float _GzLamps;
// How far each lamp shines before a wall stops it, in every direction.
TEXTURE2D_FLOAT(_GzLampReach);

// 0 behind a wall. way from the lamp, not of length one.
half GzLampSees(float slot, float3 way, float far)
{
    float3 p = way / dot(abs(way), 1);
    float2 at = p.y > 0 ? (1 - abs(p.zx)) * (p.xz < 0 ? -1.0 : 1.0) : p.xz;
    float2 spot = clamp((at * 0.5 + 0.5) * GZ_LAMP_TILE, 0.5, GZ_LAMP_TILE - 0.5) - 0.5, first = floor(spot), part = spot - first;
    int2 corner = int2(first) + GZ_LAMP_TILE * int2(uint(slot) % GZ_LAMP_ACROSS, uint(slot) / GZ_LAMP_ACROSS);
    int2 next = min(int2(first) + 1, GZ_LAMP_TILE - 1) - int2(first);
    float4 reach = float4(LOAD_TEXTURE2D_LOD(_GzLampReach, corner, 0).r, LOAD_TEXTURE2D_LOD(_GzLampReach, corner + int2(next.x, 0), 0).r,
        LOAD_TEXTURE2D_LOD(_GzLampReach, corner + int2(0, next.y), 0).r, LOAD_TEXTURE2D_LOD(_GzLampReach, corner + next, 0).r);
    float4 free = saturate((reach - far) * 5 + 1);
    return lerp(lerp(free.x, free.y, part.x), lerp(free.z, free.w, part.x), part.y);
}

// How much of the light of a lamp arrives at a place; to the lamp, and how far that is.
half GzLampFalls(int lamp, float3 to, float square)
{
    float range = square / (_GzLampAt[lamp].w * _GzLampAt[lamp].w), soft = saturate(1 - range * range);
    half edge = saturate((dot(-to * rsqrt(square), _GzLampWay[lamp].xyz) - _GzLampCone[lamp].x) * _GzLampCone[lamp].y);
    return soft * soft * edge * edge;
}

// How much the surface tilts from one pixel to the next. A gleam narrower than that would glitter, and flicker with every step
// (Tokuyoshi and Kaplanyan 2019).
half GzUneven(half3 normal)
{
    float3 dx = ddx(normal), dy = ddy(normal);
    return min(0.5 * (dot(dx, dx) + dot(dy, dy)), 0.18);
}

// The gleam of the lamps on something smooth. A lightmap knows how bright a wall is, but not from where one looks at it.
// uneven comes from GzUneven, asked before any branch.
half3 GzLampShine(float3 at, half3 normal, half3 toEye, half3 specular, half smoothness, half uneven)
{
    half3 sum = 0;
    half rough = max(Sq(1 - smoothness), 0.012h);
    // Under a film of water the grain is still there and spreads the light; standing water and tiles have none.
    rough = sqrt(saturate(rough * rough + uneven + 0.006h * saturate((0.9h - smoothness) * 10)));
    int count = int(_GzLamps);
    [loop] for (int i = 0; i < count; i++)
    {
        float3 to = _GzLampAt[i].xyz - at;
        float square = dot(to, to);
        if (square > _GzLampAt[i].w * _GzLampAt[i].w) continue;
        float far = sqrt(square);
        half3 way = to / far;
        half lit = dot(normal, way);
        if (lit <= 0) continue;
        half strength = lit * GzLampFalls(i, to, square);
        if (strength <= 0.0001h) continue;
        strength *= GzLampSees(_GzLampCone[i].z, -to, far);
        // A lamp is no point: near ones have a broad gleam (Karis 2013).
        half wide = saturate(rough + 0.06 / far), wide2 = wide * wide;
        float3 middle = normalize(way + toEye);
        float up = saturate(dot(normal, middle)), along = saturate(dot(way, middle)), d = up * up * (wide2 - 1) + 1.00001;
        half shine = rough * rough / (d * d) / (max(0.1, along * along) * (wide * 4 + 2));
        sum += _GzLampTint[i].rgb * (min(shine * strength / square, 60));
    }
    return min(sum * specular, 12);
}
#endif
