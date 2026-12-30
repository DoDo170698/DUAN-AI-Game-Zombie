#ifndef GZ_AIR_INCLUDED
#define GZ_AIR_INCLUDED

// The space before the camera in cells: across, down, deep; the layers lie side by side in one picture, so many in a row.
float4 _GzAirCells;
// One over the size of that picture; metres to the last layer; frame.
float4 _GzAirAtlas;

// Layers get thicker with the distance.
float GzAirDeep(float layer)
{
    float part = layer / _GzAirCells.z;
    return part * part * _GzAirAtlas.z;
}

float GzAirLayer(float deep)
{
    return _GzAirCells.z * sqrt(saturate(deep / _GzAirAtlas.z));
}

float2 GzAirCorner(float layer)
{
    return _GzAirCells.xy * float2(fmod(layer, _GzAirCells.w), floor(layer / _GzAirCells.w));
}
#endif
