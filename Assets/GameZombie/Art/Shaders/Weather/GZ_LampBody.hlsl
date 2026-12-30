#ifndef GZ_LAMP_BODY_INCLUDED
#define GZ_LAMP_BODY_INCLUDED

#include "GZ_Lamps.hlsl"

// The lamps of the level on whoever walks, and on what he carries. The light probes hold their light, but with one band of
// harmonics they hardly know from where it comes: a body looked much the same from all sides. This takes that share out of
// them and puts the lamps themselves in its place, each from where it hangs. Returns the gleam, for the finished colour.
// uneven comes from GzUneven, asked before any branch; skin is 1 where the light goes under the surface.
half3 GzLampBody(float3 at, half3 normal, half3 toEye, half3 specular, half smoothness, half uneven, half skin, inout half3 baked)
{
    half3 known = 0, given = 0, sum = 0, shine = 0;
    half rough = max(Sq(1 - smoothness), 0.03h), glancing = saturate(smoothness + Max3(specular.r, specular.g, specular.b));
    rough = sqrt(saturate(rough * rough + uneven));
    int count = int(_GzLamps);
    [loop] for (int i = 0; i < count; i++)
    {
        float3 to = _GzLampAt[i].xyz - at;
        float square = dot(to, to);
        if (square > _GzLampAt[i].w * _GzLampAt[i].w) continue;
        half falls = GzLampFalls(i, to, square);
        if (falls <= 0.0002h) continue;
        float far = sqrt(square);
        half3 way = to / far, light = _GzLampTint[i].rgb * (falls * GzLampSees(_GzLampCone[i].z, -to, far) / max(square, 0.25));
        half along = dot(normal, way);
        // Below zero behind him: there the one band takes the light of the sky away too, and this gives it back.
        known += light * (0.25h + 0.5h * along);
        sum += light;
        // Cloth lets a little of it round the edge, and skin glows red there.
        given += light * (saturate((along + 0.12h) / 1.12h) + skin * saturate(1 - abs(along + 0.04h) * 3.2h) * half3(0.15, 0.035, 0.015));
        [branch] if (along > 0)
        {
            half wide = saturate(rough + 0.06 / far), wide2 = wide * wide;
            float3 middle = normalize(way + toEye);
            float up = saturate(dot(normal, middle)), against = saturate(dot(way, middle)), d = up * up * (wide2 - 1) + 1.00001;
            half edge = 1 - against, edge2 = edge * edge;
            // A lamp behind somebody draws his outline: at a glancing angle everything is a mirror.
            half3 mirror = lerp(specular, glancing, edge2 * edge2 * edge);
            shine += light * mirror * min(along * rough * rough / (d * d) / (max(0.1, against * against) * (wide * 4 + 2)), 24);
        }
    }
    // What is left keeps the colour the probes have: a lamp is warmer than its share in them, and the plain difference was blue.
    // The street throws some of the light back, so nobody is black in front of a lamp.
    half whole = Luminance(baked), share = Luminance(known);
    baked = max(baked * clamp(1 - share / max(whole, 0.0001h), 0.3h, 1.5h), sum * 0.1h) + given;
    return min(shine, 6);
}
#endif
