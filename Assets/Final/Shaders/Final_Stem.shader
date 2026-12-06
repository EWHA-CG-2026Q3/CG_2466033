// 식물 줄기/대나무 셰이더 (중간 코멘트 C-196 "대나무가 페인트 칠한 듯함" 반영)
// Blinn-Phong에 Wrap diffuse + 림(rim)을 더하고, 높이(y)에 따라 마디 띠와 세로 결을 계산해
// 색과 normal을 함께 바꿈 → 마디가 볼록 튀어나와 보이고 표면에 결이 생김
Shader "Final/Stem"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.38, 0.55, 0.18, 1)
        _TopColor ("Top Color", Color) = (0.5, 0.65, 0.22, 1)
        _NodeColor ("Node Color", Color) = (0.62, 0.6, 0.32, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.6, 0.75, 0.8, 1)
        _NodeSpacing ("Node Spacing (m, 0 = off)", Float) = 0.45
        _NodeWidth ("Node Width", Range(0.005, 0.2)) = 0.04
        _NodeBump ("Node Bump", Range(0, 2)) = 0.8
        _StreakScale ("Fiber Streak Scale", Float) = 40
        _StreakStrength ("Fiber Streak Strength", Range(0, 1)) = 0.25
        _MottleStrength ("Mottle / Dirt Strength", Range(0, 1)) = 0.35
        _HueVariation ("Hue Variation", Range(0, 0.15)) = 0.03
        _Height ("Gradient Height", Float) = 6
        _Wrap ("Wrap", Range(0, 1)) = 0.35
        _SpecColor ("Specular Color", Color) = (0.7, 0.7, 0.6, 1)
        _Shininess ("Shininess", Range(4, 256)) = 64
        _RimColor ("Rim Color", Color) = (0.6, 0.7, 0.5, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _WindStrength ("Wind Strength", Range(0, 1)) = 0.12
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.3
        _WindHeight ("Wind Reference Height", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back

        HLSLINCLUDE
        #include "Final_Common.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _TopColor, _NodeColor, _ShadowTint, _SpecColor, _RimColor;
            float _NodeSpacing, _NodeWidth, _NodeBump, _StreakScale, _StreakStrength, _MottleStrength;
            float _HueVariation, _Height, _Wrap, _Shininess, _RimPower;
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
        float3 WindPositionWS(Attributes v)
        {
            float3 posOS = v.positionOS + Final_Wind(v.positionOS, RootWS(), 0, _WindStrength, _WindSpeed, _WindHeight);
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
                float3 positionOS : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                float  rand       : TEXCOORD4;
                float4 color      : TEXCOORD5;
                float2 uv         : TEXCOORD6;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = WindPositionWS(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.rand = Final_Hash13(floor(RootWS() * 3.17) + 0.5);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float3 ShadeStem(Light light, float3 N, float3 V, float3 albedo)
            {
                float3 L = light.direction;
                float atten = light.distanceAttenuation * light.shadowAttenuation;
                float wrap = saturate((dot(N, L) + _Wrap) / (1.0 + _Wrap));
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess);
                return (albedo * wrap + _SpecColor.rgb * spec * 0.5) * light.color * atten;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float y = i.positionOS.y;
                float ang = atan2(i.positionOS.z, i.positionOS.x);

                // 높이에 따른 색 변화 + 개체별 색조
                float3 albedo = lerp(_BaseColor.rgb, _TopColor.rgb, saturate(y / _Height));
                albedo = Final_HueShift(albedo, (i.rand - 0.5) * 2.0 * _HueVariation);
                // 정점 색이 있는 메시(바나나 송이 등)는 정점 색을 곱함
                if (i.color.a > 0.001) albedo *= i.color.rgb;

                // 세로 결: 각도와 높이로 만든 가는 줄무늬
                float streak = Final_ValueNoise(float3(ang * _StreakScale * 0.16, y * 1.5, i.rand * 20.0));
                albedo *= 1.0 - (streak - 0.5) * _StreakStrength;

                // 얼룩/흙: 아래쪽일수록 더러움
                float mottle = Final_ValueNoise(i.positionOS * 3.0 + i.rand * 13.0);
                albedo = lerp(albedo, albedo * float3(0.75, 0.68, 0.5), saturate((mottle - 0.45) * 2.0) * _MottleStrength * (1.0 - saturate(y / _Height) * 0.7));

                // 마디: 일정 간격(spacing)마다 띠. 마디 위아래로 normal을 기울여 볼록하게
                if (_NodeSpacing > 0.001)
                {
                    float s = y / _NodeSpacing + 0.5;
                    float d = (frac(s) - 0.5) * _NodeSpacing;     // 마디 중심에서의 거리(m)
                    float band = 1.0 - smoothstep(0.0, _NodeWidth, abs(d));
                    albedo = lerp(albedo, _NodeColor.rgb, band * 0.8);
                    // 마디 바로 위는 밝은 고리(흰 가루)
                    float ring = 1.0 - smoothstep(0.0, _NodeWidth * 0.6, abs(d - _NodeWidth * 1.4));
                    albedo += ring * 0.08;
                    float slope = sign(d) * band * _NodeBump;
                    float3 up = TransformObjectToWorldDir(float3(0, 1, 0));
                    N = normalize(N - up * slope * 0.6);
                }

                InputData inputData = Final_MakeInputData(i.positionWS, N, i.positionCS);
                half indirectAO, directAO;
                Final_GetAO(inputData.normalizedScreenSpaceUV, indirectAO, directAO);
                Light mainLight = Final_GetMainLight(i.positionWS);
                mainLight.shadowAttenuation *= directAO;

                float shadowSide = 1.0 - saturate(dot(N, mainLight.direction) * 0.5 + 0.5) * mainLight.shadowAttenuation;
                float3 ambient = SampleSH(N) * lerp(float3(1, 1, 1), _ShadowTint.rgb, shadowSide) * indirectAO;
                float3 color = albedo * ambient + ShadeStem(mainLight, N, V, albedo);

                // 림: 실루엣이 밝게 떠서 줄기가 배경에서 분리됨
                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                color += _RimColor.rgb * rim * 0.25 * (SampleSH(float3(0, 1, 0)));

            #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeStem(l, N, V, albedo);
                }
            #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeStem(l, N, V, albedo);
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
            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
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
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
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
            float4 vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(WindPositionWS(v)); }
            half frag() : SV_Target { return 0; }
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
            struct V2F { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V2F o;
                o.positionCS = TransformWorldToHClip(WindPositionWS(v));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(V2F i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
