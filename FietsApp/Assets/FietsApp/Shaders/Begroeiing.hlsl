// Gedeeld door FietsApp/Boom en FietsApp/BoomVer: het licht op bladeren, het kleurverschil per boom en de overgang
// tussen model en plaatje. Beide moeten er op de overgang precies hetzelfde uitzien.
#ifndef FIETSAPP_BEGROEIING
#define FIETSAPP_BEGROEIING

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _BoomOvergang; // x: vanaf hier komt het plaatje, y: vanaf hier alleen nog het plaatje (m)

// 0 = alleen het model, 1 = alleen het plaatje.
float ImpostorShare(float3 foot)
{
    return saturate((distance(_WorldSpaceCameraPos.xz, foot.xz) - _BoomOvergang.x) / (_BoomOvergang.y - _BoomOvergang.x));
}

// Vast ruispatroon op het scherm: model en plaatje vullen precies elkaars gaten.
float FadeNoise(float4 positionCS)
{
    return InterleavedGradientNoise(positionCS.xy, 0);
}

// Elke boom een eigen tint: van diepgroen naar geelgroen, en lichter of donkerder.
half3 TreeTint(float3 foot)
{
    float2 h = frac(sin(float2(dot(foot.xz, float2(12.9898, 78.233)), dot(foot.xz, float2(39.346, 11.135)))) * 43758.5453);
    return lerp(half3(0.66, 0.86, 0.76), half3(0.98, 0.98, 0.68), h.x) * lerp(0.8, 1.15, h.y);
}

half3 LightLeaves(half3 albedo, float3 normalWS, half daylight, float3 positionWS)
{
    Light light = GetMainLight(TransformWorldToShadowCoord(positionWS));
    // Bladeren zijn dun: het licht loopt om de kruin heen, en tegen de zon in schijnen ze op.
    half wrapped = saturate(dot(normalWS, light.direction) * 0.65 + 0.35);
    float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
    half through = pow(saturate(dot(-view, light.direction)), 4.0) * 0.55;
    half3 sun = light.color * light.shadowAttenuation * (wrapped + through * half3(1.0, 1.05, 0.5)) * lerp(0.5, 1.0, daylight);
    return albedo * (sun + SampleSH(normalWS) * daylight);
}
#endif
