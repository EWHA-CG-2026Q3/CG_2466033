// [기말] ⑤ 조명 1: 잎 투과광 셰이더
// 수업 S20 Blinn-Phong을 바탕으로 빛 계산을 바꾸고 더함
//  1) diffuse: max(0, N·L) → Wrap(Half-Lambert 계열) (N·L + w) / (1 + w)  : 잎 뒷면/그늘이 검게 죽지 않음
//  2) 새로 더함: 투과광(Translucency) — 빛을 등진 잎을 카메라가 볼 때 잎맥 사이로 빛이 비침
//               pow(saturate(dot(V, -(L + N*distortion))), power) * 두께
//  3) 그늘(밝은 면/어두운 면)에 다른 색: 그늘 쪽은 _ShadowTint(푸른 녹색), 빛 쪽은 원래 색
//  4) 잎맥·잎 가장자리 갈변·종별/개체별 색 변화(해시) — 중간 코멘트(C-870) 반영
//  5) Cull Off + 뒷면 normal 뒤집기, 그림자·추가 조명(등불)·SSAO·안개 받음, 바람에 흔들림
Shader "Final/Foliage"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.25, 0.5, 0.15, 1)
        _TipColor ("Tip / Young Color", Color) = (0.55, 0.7, 0.2, 1)
        _DryColor ("Dry Edge Color", Color) = (0.45, 0.36, 0.16, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.55, 0.75, 0.8, 1)
        _HueVariation ("Hue Variation (per plant)", Range(0, 0.15)) = 0.04
        _BrightVariation ("Brightness Variation", Range(0, 0.6)) = 0.25
        _DryAmount ("Dry Edge Amount", Range(0, 1)) = 0.35
        _VeinCount ("Side Vein Count", Range(0, 80)) = 28
        _VeinStrength ("Vein Strength", Range(0, 1)) = 0.25
        _VeinAngle ("Vein Angle", Range(0, 2)) = 0.6
        _Wrap ("Wrap (Half-Lambert)", Range(0, 1)) = 0.5
        _Translucency ("Translucency", Range(0, 3)) = 1.2
        _TransColor ("Translucent Color", Color) = (0.75, 0.95, 0.25, 1)
        _TransPower ("Translucency Power", Range(1, 16)) = 4
        _TransDistortion ("Translucency Distortion", Range(0, 1)) = 0.35
        _SpecColor ("Specular Color", Color) = (0.6, 0.65, 0.5, 1)
        _Shininess ("Shininess", Range(4, 256)) = 48
        _AmbientScale ("Ambient Scale", Range(0, 2)) = 1
        _WindStrength ("Wind Strength", Range(0, 1)) = 0.12
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.3
        _WindHeight ("Wind Reference Height", Float) = 4
        [Header(Leaf Photo Texture)]
        [Toggle] _UseLeafMap ("Use Leaf Map", Float) = 0
        _LeafMap ("Leaf Map (RGBA, x=across, y=base to tip)", 2D) = "white" {}
        _LeafTint ("Leaf Map Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Final_Common.hlsl"

        TEXTURE2D(_LeafMap); SAMPLER(sampler_LeafMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _LeafMap_ST, _LeafTint;
            float _UseLeafMap, _Cutoff;
            float4 _BaseColor, _TipColor, _DryColor, _ShadowTint, _TransColor, _SpecColor;
            float _HueVariation, _BrightVariation, _DryAmount, _VeinCount, _VeinStrength, _VeinAngle;
            float _Wrap, _Translucency, _TransPower, _TransDistortion, _Shininess, _AmbientScale;
            float _WindStrength, _WindSpeed, _WindHeight;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            float4 color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 RootWS() { return TransformObjectToWorld(float3(0, 0, 0)); }

        // 잎 사진: 가로 = 잎의 폭 방향(uv.y), 세로 = 잎자루→잎끝(uv.x)
        float4 SampleLeaf(float2 uv)
        {
            return SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, float2(uv.y, uv.x) * _LeafMap_ST.xy + _LeafMap_ST.zw);
        }
        void LeafClip(float2 uv)
        {
            if (_UseLeafMap > 0.5) clip(SampleLeaf(uv).a - _Cutoff);
        }

        float3 WindPositionWS(Attributes v)
        {
            float3 rootWS = RootWS();
            float3 posOS = v.positionOS + Final_Wind(v.positionOS, rootWS, v.uv.x, _WindStrength, _WindSpeed, _WindHeight);
            return TransformObjectToWorld(posOS);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                float  plantRand  : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = WindPositionWS(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                // 개체마다 다른 난수: 오브젝트 원점(=식물 뿌리)의 월드 위치로 계산
                float3 root = RootWS();
                o.plantRand = Final_Hash13(floor(root * 3.17) + 0.5);
                return o;
            }

            // 빛 하나에 대한 잎의 밝기 (diffuse + 투과 + specular)
            float3 ShadeLeaf(Light light, float3 N, float3 V, float3 albedo, float thickness)
            {
                float3 L = light.direction;
                float atten = light.distanceAttenuation * light.shadowAttenuation;

                // Wrap diffuse: 빛이 옆에서 와도 부드럽게 밝음 (S20의 max(0,N·L) 대신)
                float ndl = dot(N, L);
                float wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));

                // 투과광: 빛을 등진 쪽에서 볼 때(V가 -L을 향할 때) 잎이 빛남
                float3 H_t = L + N * _TransDistortion;
                float trans = pow(saturate(dot(V, -H_t)), _TransPower) * _Translucency * thickness;
                // 그림자 속에서는 투과광도 줄임 (단, 완전히 0이 되지 않게)
                float transAtten = light.distanceAttenuation * lerp(0.25, 1.0, light.shadowAttenuation);

                // Blinn-Phong 반사광 (잎 표면의 왁스 광택)
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess) * step(0.0, ndl);

                float3 lit = albedo * wrap * atten
                           + _TransColor.rgb * albedo * 2.0 * trans * transAtten
                           + _SpecColor.rgb * spec * atten * 0.35;
                return lit * light.color;
            }

            float4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                N = isFront ? N : -N;                         // 뒷면은 normal을 뒤집음 (양면 잎)
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // ── 잎 색 만들기 ─────────────────────────────
                float u = i.uv.x;                    // 잎자루(0) → 잎끝(1)
                float v = i.uv.y;                    // 한쪽 가장자리(0) → 반대쪽(1), 0.5가 주맥
                float side = abs(v - 0.5) * 2.0;     // 주맥에서 0, 가장자리에서 1

                float3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, saturate(u * u * 0.8 + side * 0.15));

                // 종 안에서도 개체마다 색조·밝기를 다르게 (C-870 반영)
                albedo = Final_HueShift(albedo, (i.plantRand - 0.5) * 2.0 * _HueVariation);
                albedo *= 1.0 + (frac(i.plantRand * 7.31) - 0.5) * _BrightVariation;

                // 주맥(밝은 줄)과 비스듬한 측맥
                float midrib = 1.0 - smoothstep(0.0, 0.035, abs(v - 0.5));
                float veinCoord = u * _VeinCount + side * _VeinAngle * _VeinCount * 0.08;
                float sideVein = pow(abs(sin(veinCoord * 3.14159)), 24.0) * (1.0 - midrib);
                albedo = lerp(albedo, albedo * 1.35 + 0.04, midrib * 0.7);
                albedo *= 1.0 - sideVein * _VeinStrength * 0.5;

                // 가장자리·잎끝 갈변 (노이즈로 들쭉날쭉하게)
                float n = Final_ValueNoise(float3(u * 9.0, v * 5.0, i.plantRand * 50.0));
                float dryMask = saturate((side - (1.0 - _DryAmount * 0.35)) * 6.0 + (u - 0.92) * 8.0 + (n - 0.5) * 1.2);
                dryMask *= _DryAmount * (0.4 + i.plantRand);
                albedo = lerp(albedo, _DryColor.rgb, saturate(dryMask));
                albedo *= i.color.a > 0.001 ? lerp(float3(1, 1, 1), i.color.rgb, 0.5) : 1.0;

                // 실제 잎 사진을 쓰는 재질: 사진 색에 개체별 색 변화만 얹고, 잎 모양은 알파로 잘라냄
                if (_UseLeafMap > 0.5)
                {
                    float4 leaf = SampleLeaf(i.uv);
                    clip(leaf.a - _Cutoff);
                    float3 photo = leaf.rgb * _LeafTint.rgb;
                    photo = Final_HueShift(photo, (i.plantRand - 0.5) * 2.0 * _HueVariation);
                    photo *= 1.0 + (frac(i.plantRand * 7.31) - 0.5) * _BrightVariation;
                    albedo = lerp(photo, _DryColor.rgb * dot(photo, float3(0.6, 0.6, 0.6)) * 2.0, saturate(dryMask) * 0.6);
                    midrib = 0;
                }

                // 잎 두께: 주맥은 두꺼워 빛이 덜 비침
                float thickness = (1.0 - midrib * 0.8) * (1.0 - dryMask * 0.7);

                // ── 조명 ────────────────────────────────────
                InputData inputData = Final_MakeInputData(i.positionWS, N, i.positionCS);
                half indirectAO, directAO;
                Final_GetAO(inputData.normalizedScreenSpaceUV, indirectAO, directAO);

                Light mainLight = Final_GetMainLight(i.positionWS);
                mainLight.shadowAttenuation *= directAO;

                // 앰비언트: 하늘 SH + 그늘 쪽 색(_ShadowTint)으로 어두운 면에 다른 색을 줌
                float3 sh = SampleSH(N);
                float shadowSide = 1.0 - saturate(dot(N, mainLight.direction) * 0.5 + 0.5) * mainLight.shadowAttenuation;
                float3 ambient = sh * lerp(float3(1, 1, 1), _ShadowTint.rgb, shadowSide) * _AmbientScale * indirectAO;

                float3 color = albedo * ambient;
                color += ShadeLeaf(mainLight, N, V, albedo, thickness);

            #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeLeaf(l, N, V, albedo, thickness);
                }
            #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeLeaf(l, N, V, albedo, thickness);
                LIGHT_LOOP_END
            #endif

                color = MixFog(color, i.fogFactor);
                return float4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            float3 _LightDirection;
            float3 _LightPosition;

            struct SV2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            SV2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SV2F o;
                o.uv = v.uv;
                float3 posWS = WindPositionWS(v);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag(SV2F i) : SV_Target { LeafClip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct DV2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            DV2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                DV2F o;
                o.positionCS = TransformWorldToHClip(WindPositionWS(v));
                o.uv = v.uv;
                return o;
            }
            half frag(DV2F i) : SV_Target { LeafClip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            V2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V2F o;
                o.positionCS = TransformWorldToHClip(WindPositionWS(v));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V2F i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                LeafClip(i.uv);
                float3 n = normalize(i.normalWS) * (isFront ? 1 : -1);
                return half4(n, 0);
            }
            ENDHLSL
        }
    }
}
