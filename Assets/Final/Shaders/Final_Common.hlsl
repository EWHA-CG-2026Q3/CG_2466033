#ifndef FINAL_COMMON_INCLUDED
#define FINAL_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float3 Final_Normalize(float3 v)
{
    float d = dot(v, v);
    return d > 1e-8 ? v * rsqrt(d) : float3(0.0, 1.0, 0.0);
}

float Final_Hash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float Final_ValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = Final_Hash13(i);
    float n100 = Final_Hash13(i + float3(1, 0, 0));
    float n010 = Final_Hash13(i + float3(0, 1, 0));
    float n110 = Final_Hash13(i + float3(1, 1, 0));
    float n001 = Final_Hash13(i + float3(0, 0, 1));
    float n101 = Final_Hash13(i + float3(1, 0, 1));
    float n011 = Final_Hash13(i + float3(0, 1, 1));
    float n111 = Final_Hash13(i + float3(1, 1, 1));
    float nx00 = lerp(n000, n100, f.x);
    float nx10 = lerp(n010, n110, f.x);
    float nx01 = lerp(n001, n101, f.x);
    float nx11 = lerp(n011, n111, f.x);
    return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
}

float3 Final_HueShift(float3 c, float h)
{
    float3 k = float3(0.57735, 0.57735, 0.57735);
    float a = h * 6.2831853;
    float ca = cos(a);
    return c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca);
}

float3 Final_Wind(float3 positionOS, float3 rootWS, float flutter, float strength, float speed, float refHeight)
{
    float t = _Time.y * speed;
    float phase = dot(rootWS.xz, float2(0.37, 0.21));
    float h = saturate(positionOS.y / max(refHeight, 0.01));
    float bend = h * h;
    float sway = sin(t + phase) * 0.65 + sin(t * 2.3 + phase * 1.7) * 0.25;
    float3 dir = normalize(float3(1.0, 0.0, 0.45));
    float3 offset = dir * sway * bend * strength;
    float flick = sin(t * 6.1 + phase * 3.0 + positionOS.x * 2.0 + positionOS.z * 2.0);
    offset.y += flick * flutter * strength * 0.12;
    return offset;
}

Light Final_GetMainLight(float3 positionWS)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    return GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
}

InputData Final_MakeInputData(float3 positionWS, float3 normalWS, float4 positionCS)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    return inputData;
}

void Final_GetAO(float2 screenUV, out half indirectAO, out half directAO)
{
    indirectAO = 1;
    directAO = 1;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
    indirectAO = ao.indirectAmbientOcclusion;
    directAO = ao.directAmbientOcclusion;
#endif
}

#endif
