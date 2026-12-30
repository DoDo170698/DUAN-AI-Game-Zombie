#ifndef GZ_SURFACE_LAYERS_INCLUDED
#define GZ_SURFACE_LAYERS_INCLUDED

// Heights of the houses, the same as in LevelBuilder and EnvLevelArt.
#define GROUND_FLOOR 4.0
#define STOREY 3.2
// What stays of the light where dirt lies: at the torn edge of the coat, in the runs of rain, in the damp foot of a wall, under oil.
// The lightmap has its shade, the screen has its own: more than this and corners turn black.
#define GZ_RIM 0.20h
#define GZ_RUN 0.70h
#define GZ_FOOT 0.26h
#define GZ_OIL 0.40h

// One picture of a scan may be shifted differently from patch to patch, so that nobody sees it come again.
struct Laid { float2 a, b, dx, dy; half turn; };

Laid Lay(float2 uv, half stain)
{
    Laid laid;
    laid.dx = ddx(uv);
    laid.dy = ddy(uv);
    laid.a = laid.b = uv;
    laid.turn = 0;
    if (_Shift > 0.5)
    {
        float piece = stain * 7, first = floor(piece);
        laid.a += sin(float2(3, 7) * first);
        laid.b += sin(float2(3, 7) * (first + 1));
        // Where two of them meet the picture is read twice, so not too wide.
        laid.turn = smoothstep(0.38, 0.62, piece - first);
    }
    return laid;
}

half4 Read(TEXTURE2D(map), Laid laid)
{
    half4 seen = 0;
    UNITY_BRANCH if (laid.turn < 1) seen = SAMPLE_TEXTURE2D_GRAD(map, sampler_MetallicGlossMap, laid.a, laid.dx, laid.dy) * (1 - laid.turn);
    UNITY_BRANCH if (laid.turn > 0) seen += SAMPLE_TEXTURE2D_GRAD(map, sampler_MetallicGlossMap, laid.b, laid.dx, laid.dy) * laid.turn;
    return seen;
}

half3 Relief(half4 packed, half scale)
{
    return UnpackNormalScale(packed, scale);
}

// Metres along the surface and which way they run. Walls of one street go on where the last piece ends, whatever its mesh says.
float2 Metres(float3 at, half3 out_, inout half4 along)
{
    half3 size = abs(out_);
    half3 way;
    float2 metres;
    half hand = -1;
    if (size.y > 0.707h) { way = half3(1, 0, 0); metres = at.xz; hand = out_.y > 0 ? -1 : 1; }
    else if (size.x > size.z) { half s = out_.x > 0 ? 1 : -1; way = half3(0, 0, s); metres = float2(at.z * s, at.y); }
    else { half s = out_.z > 0 ? -1 : 1; way = half3(s, 0, 0); metres = float2(at.x * s, at.y); }
    if (_World > 0.5) along = half4(normalize(way - out_ * dot(way, out_)), hand);
    return metres;
}

// Trenches for pipes and holes that were filled with new tar: one rectangle in some of the squares of nine metres. x inside, y its seam, z luck.
half3 Patches(float2 at, half ragged)
{
    float2 cell = floor(at / 9), in_ = at - cell * 9;
    float luck = GzHash(cell + 3.1), other = GzHash(cell + 17.7);
    if (luck > _Road.y) return 0;
    float2 size = lerp(float2(0.55, 1.4), float2(1.5, 5.5), float2(other, GzHash(cell + 29.3)));
    if (GzHash(cell + 41.9) > 0.5) size = size.yx;
    float2 middle = lerp(size * 0.5 + 0.2, 8.8 - size * 0.5, float2(GzHash(cell + 5.3), GzHash(cell + 7.9)));
    float2 side = abs(in_ - middle) - size * 0.5;
    float over = max(side.x, side.y) + (ragged - 0.5) * 0.07;
    return half3(smoothstep(0.012, -0.012, over), smoothstep(0.045, 0.01, abs(over)), other);
}

// Everything a ray of light has to know about a wall or a ground. bump is how high the coat stands here, in metres.
void Layers(float2 uv, float3 at, half3 facing, inout half4 along, out SurfaceData surface, out half bump)
{
    surface = (SurfaceData)0;
    surface.alpha = 1;
    bump = 0;
    float2 metres = Metres(at, facing, along);
    half ground = facing.y > 0.707h, wall = abs(facing.y) < 0.5h;

    half4 broad = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, metres / 13.1 + 0.37), close = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, metres / 3.7);
    Laid coat = Lay(_World > 0.5 ? metres / _Tiles.x : uv, broad.r);
    half4 mask = Read(_MetallicGlossMap, coat);
    half high = mask.b, smooth = mask.a * _Smoothness;
    half3 normal = Relief(Read(_BumpMap, coat), _BumpScale);
    surface.metallic = mask.r;
    surface.occlusion = LerpWhiteTo(mask.g, _OcclusionStrength);

    half fallen = 0, damp = 0, pool = 0, moss = 0;
    half3 tar = 0;
    if (wall)
    {
        // Where the coat has let go: ragged sheets, more of them low down, where the wall drinks from the ground.
        half hold = 0.55h * broad.g + 0.30h * close.g + 0.15h * high, least = _Fallen.x + _Fallen.y * saturate(1 - at.y / 1.6);
        fallen = smoothstep(_Fallen.z, -_Fallen.z, hold - least);
        bump = _Fallen.w * smoothstep(-0.006h, 0.02h, hold - least);
        float up = at.y + (close.g - 0.5) * 0.5 + (broad.g - 0.5) * 0.3;
        damp = _Foot.y * smoothstep(_Foot.x + 0.35, _Foot.x - 0.15, up);
        moss = _Foot.z * smoothstep(_Foot.x + 0.1, _Foot.x - 0.3, up + 0.25 * (close.r - 0.5)) * step(-0.5, at.y);
    }
    else if (ground)
    {
        tar = _Road.y > 0 ? Patches(metres, close.g) : 0;
        high = lerp(high, 0.5h, 0.5h * tar.x);
        half sink = 0.62h * broad.r + 0.38h * close.r;
        damp = smoothstep(0.16h, -0.10h, sink - _Damp.x + 0.22h * (high - 0.5h));
        pool = _Damp.w * smoothstep(0.02h, -0.03h, sink - _Damp.x + 0.30h + 0.10h * (high - 0.5h));
    }

    half oil = ground * _Road.x * smoothstep(0.74h, 0.88h, close.r) * smoothstep(0.35h, 0.6h, broad.g);
#ifndef GZ_PREPASS
    half3 colour = Read(_BaseMap, coat).rgb * _BaseColor.rgb;
    // Broad stains, too large for any picture: a street has not one even colour.
    colour *= 1 + _Stain.x * (broad.r + 0.5h * close.g - 0.75h) * half3(0.9, 1, 1.12);
    UNITY_BRANCH if (fallen > 0.001h)
    {
        float2 below = metres / _Tiles.y, dx = ddx(metres) / _Tiles.y, dy = ddy(metres) / _Tiles.y;
        half4 bare = SAMPLE_TEXTURE2D_GRAD(_UnderMap, sampler_UnderMap, below, dx, dy), bareMask = SAMPLE_TEXTURE2D_GRAD(_UnderMask, sampler_UnderMap, below, dx, dy);
        half3 bareNormal = Relief(SAMPLE_TEXTURE2D_GRAD(_UnderNormal, sampler_UnderMap, below, dx, dy), 1);
        colour = lerp(colour, bare.rgb * lerp(1, _UnderColor.rgb, bare.a), fallen);
        normal = lerp(normal, bareNormal, fallen);
        smooth = lerp(smooth, bareMask.a, fallen);
        surface.occlusion = lerp(surface.occlusion, bareMask.g, fallen);
    }
    if (wall)
    {
        // Dirt gathers along the edge of the coat.
        half rim = saturate(1 - abs(fallen - 0.5h) * 2);
        colour *= 1 - GZ_RIM * rim * saturate(abs(_Fallen.w) * 250);
        half crack = close.b * _Stain.z * smoothstep(0.60h, 0.72h, broad.r) * (1 - fallen);
        colour *= 1 - 0.65h * crack;
        // Rain runs down from every ledge and dries on its way.
        float down = at.y < GROUND_FLOOR ? GROUND_FLOOR - at.y : STOREY - fmod(at.y - GROUND_FLOOR, STOREY);
        half run = _Stain.y * smoothstep(0.45h, 0.9h, close.a + 0.32h - 0.20h * down) * smoothstep(0.25h, 0.75h, broad.g);
        colour *= lerp(1, GZ_RUN, run);
        colour *= 1 - GZ_FOOT * damp;
        smooth = lerp(smooth, 0.42h, 0.6h * damp);
    }
    UNITY_BRANCH if (moss > 0.02h)
    {
        float2 on = metres / _Tiles.z, dx = ddx(metres) / _Tiles.z, dy = ddy(metres) / _Tiles.z;
        // It starts in the hollows.
        half here = saturate(moss * 1.7h - 0.5h * high - 0.25h);
        colour = lerp(colour, SAMPLE_TEXTURE2D_GRAD(_MossMap, sampler_UnderMap, on, dx, dy).rgb * (1 - 0.35h * damp), here);
        normal = lerp(normal, Relief(SAMPLE_TEXTURE2D_GRAD(_MossNormal, sampler_UnderMap, on, dx, dy), 1), here);
    }
#endif
    if (ground)
    {
        // Fresh tar is finer and darker than the old road; its seams are bare bitumen.
        smooth = lerp(lerp(smooth, 0.40h, tar.x * 0.7h), 0.62h, tar.y * 0.9h);
        normal.xy *= 1 - 0.45h * tar.x;
        smooth = lerp(smooth, 0.60h, oil);
        // A film of water fills the grain; stones still stand out of it, and in a pool nothing does.
        smooth = lerp(smooth, _Damp.y - 0.16h * high, damp);
        smooth = lerp(smooth, 0.955h, pool);
        // Any steeper and wet tar under a lamp looks like crumpled foil.
        normal.xy *= (1 - 0.8h * damp) * (1 - 0.96h * pool);
    }

#ifndef GZ_PREPASS
    float far = distance(at, _WorldSpaceCameraPos);
    half near = saturate(1.6 - far / 4.5) * _Road.z * (1 - pool);
    UNITY_BRANCH if (near > 0.01h)
    {
        half4 grain = SAMPLE_TEXTURE2D(_GrainMap, sampler_NoiseMap, metres / _Tiles.w);
        normal.xy += (grain.rg * 2 - 1) * near * (1 - 0.9h * damp) * (1 - 0.5h * tar.x);
        colour *= lerp(1, grain.b * 2, 0.75h * near);
        smooth *= lerp(1, 1.12h - 0.3h * grain.a, near);
    }
    if (ground)
    {
        colour *= lerp(1, tar.z > 0.5h ? 0.72h : 1.22h, tar.x * 0.85h) * (1 - 0.6h * tar.y);
        colour *= 1 - GZ_OIL * oil;
        colour *= 1 - _Damp.z * damp - 0.25h * pool;
        surface.occlusion = lerp(surface.occlusion, 1, pool);
    }
    surface.albedo = max(colour, 0.002h);
#endif
    surface.normalTS = normalize(normal);
    surface.smoothness = saturate(smooth);
}
#endif
