// Final 장면 공용 함수: 그림자 좌표, 추가 조명 루프, 바람, 해시
// 각 셰이더의 빛 계산(diffuse/specular 식)은 셰이더 파일 안에 따로 씀
#ifndef FINAL_COMMON_INCLUDED
#define FINAL_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// 0~1 사이의 의사 난수 (위치 → 값). 개체마다 색을 다르게 줄 때 씀
float Final_Hash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

// 값 노이즈 (부드러운 난수장)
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

// RGB 색의 색조를 h(-0.5~0.5)만큼 돌림 (YIQ 회전)
float3 Final_HueShift(float3 c, float h)
{
    float3 k = float3(0.57735, 0.57735, 0.57735);
    float a = h * 6.2831853;
    float ca = cos(a);
    return c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca);
}

// 식물 공용 바람: 뿌리(오브젝트 원점)에서 멀고 높을수록 크게 흔들림
// flutter: 잎 끝(uv.x=1)일수록 빠르게 떨림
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

// 메인 라이트 (그림자 포함)
Light Final_GetMainLight(float3 positionWS)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    return GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
}

// InputData 최소 구성: Forward+ 조명 루프(LIGHT_LOOP_BEGIN)가 inputData라는 이름을 씀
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

// 화면 공간 AO (SSAO 기능이 켜졌을 때만 값이 있음)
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
