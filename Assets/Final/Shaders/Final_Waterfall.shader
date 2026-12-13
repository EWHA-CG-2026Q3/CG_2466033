// [기말] 알파 블렌딩 + 조명(Half-Lambert, Blinn): 흘러내리는 물줄기 무늬
Shader "Final/Waterfall"
{
    Properties
    {
        _WaterColor ("Water Color", Color) = (0.55, 0.7, 0.72, 1)
        _FoamColor ("Foam Color", Color) = (0.95, 0.98, 1, 1)
        _StreakScale ("Streak Scale (across, along)", Vector) = (26, 5, 0, 0)
        _Speed ("Fall Speed", Float) = 2.4
        _MinAlpha ("Min Alpha", Range(0, 1)) = 0.35
        _MaxAlpha ("Max Alpha", Range(0, 1)) = 0.95
        _Shininess ("Shininess", Range(4, 256)) = 90
        _SpecStrength ("Specular", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Final_Common.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor, _FoamColor, _StreakScale;
                float _Speed, _MinAlpha, _MaxAlpha, _Shininess, _SpecStrength;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 N = Final_Normalize(i.normalWS) * (isFront ? 1.0 : -1.0);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

                float accel = i.uv.y * i.uv.y * 0.6 + i.uv.y;
                float flow = accel * _StreakScale.y - _Time.y * _Speed;
                float s1 = Final_ValueNoise(float3(i.uv.x * _StreakScale.x, flow, 1.7));
                float s2 = Final_ValueNoise(float3(i.uv.x * _StreakScale.x * 2.7, flow * 2.3, 5.1));
                float streak = saturate(s1 * 0.65 + s2 * 0.45);
                float foam = saturate(i.color.g + pow(streak, 3.0) * 0.8);

                float3 albedo = lerp(_WaterColor.rgb, _FoamColor.rgb, foam);

                Light mainLight = Final_GetMainLight(i.positionWS);
                float3 L = mainLight.direction;
                float atten = lerp(1.0, mainLight.shadowAttenuation, 0.35);
                float half_l = dot(N, L) * 0.5 + 0.5;
                float3 H = Final_Normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess) * _SpecStrength * (1.0 - foam);

                float3 color = albedo * (SampleSH(N) + half_l * half_l * mainLight.color * atten) + spec * mainLight.color * atten;
                color = MixFog(color, i.fogFactor);

                float alpha = lerp(_MinAlpha, _MaxAlpha, saturate(streak * 1.2 + foam)) * i.color.a;
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
