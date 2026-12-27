#ifndef GZ_LIGHT_ON_DROPS_INCLUDED
#define GZ_LIGHT_ON_DROPS_INCLUDED

// Light on something small in the air: baked lamps through the light probes, live ones directly. Needs Lighting.hlsl and its
// keywords. screen: its place in the picture, 0..1.
half3 LightAt(float3 at, float2 screen)
{
    half3 away = normalize(at - _WorldSpaceCameraPos);
    float3 light = 0;
#if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
    if (_EnableProbeVolumes) EvaluateAdaptiveProbeVolume(at, away, away, float2(0, 0), light);
    else light = EvaluateAmbientProbe(away);
#else
    light = SampleSH(away);
#endif
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = at;
    inputData.normalizedScreenSpaceUV = saturate(screen);
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light lamp = GetAdditionalLight(lightIndex, at);
        // Strongest against the light. The lamp of the player shines from behind, so his beam is only a shimmer.
        half against = saturate(dot(lamp.direction, away) * 0.5 + 0.5);
        light += lamp.color * lamp.distanceAttenuation * (0.06 + 0.5 * against * against * against);
    LIGHT_LOOP_END
#endif
    // Probes beside a lamp give less than nothing on the side away from it, and at -1.67 the line below divides by zero.
    light = max(light, 0);
    // A lamp right beside the eyes may not turn a drop into a tracer.
    return light / (1 + 0.6 * Luminance(light));
}
#endif
