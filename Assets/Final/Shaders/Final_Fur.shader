// [기말] 조명 셰이더: Wrap + Kajiya-Kay + 털 림
Shader "Final/Fur"
{
    Properties
    {
        _BaseColor ("Fur Color", Color) = (0.86, 0.78, 0.64, 1)
        _TipColor ("Fur Tip Color", Color) = (0.97, 0.93, 0.84, 1)
        _SkinColor ("Skin Color", Color) = (0.2, 0.15, 0.13, 1)
        _ScatterColor ("Scatter (terminator) Color", Color) = (0.9, 0.55, 0.35, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.62, 0.68, 0.8, 1)
        _Wrap ("Wrap", Range(0, 1)) = 0.5
        _StrandScale ("Strand Scale (around, along)", Vector) = (90, 260, 0, 0)
        _StrandStrength ("Strand Strength", Range(0, 1)) = 0.35
        _Spec1 ("Primary Highlight", Range(0, 1)) = 0.25
        _Spec1Exp ("Primary Exponent", Range(4, 256)) = 80
        _Spec2 ("Secondary Highlight", Range(0, 1)) = 0.2
        _Spec2Exp ("Secondary Exponent", Range(4, 256)) = 20
        _Shift ("Highlight Shift", Range(-1, 1)) = 0.15
        _RimColor ("Fur Rim Color", Color) = (1, 0.95, 0.85, 1)
        _RimPower ("Fur Rim Power", Range(0.5, 8)) = 2.5
        _RimStrength ("Fur Rim Strength", Range(0, 2)) = 0.6
        _SkinGloss ("Skin Gloss", Range(4, 256)) = 40
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back

        HLSLINCLUDE
        #include "Final_Common.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _TipColor, _SkinColor, _ScatterColor, _ShadowTint, _RimColor, _StrandScale;
            float _Wrap, _StrandStrength, _Spec1, _Spec1Exp, _Spec2, _Spec2Exp, _Shift;
            float _RimPower, _RimStrength, _SkinGloss;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            float4 color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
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
                float3 strandWS   : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float4 color      : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 t = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.strandWS = cross(o.normalWS, t) * v.tangentOS.w;
                o.uv = v.uv;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float StrandSpec(float3 T, float3 H, float e)
            {
                float th = dot(T, H);
                float s = sqrt(saturate(1.0 - th * th));
                return pow(s, e);
            }

            float3 ShadeFur(Light light, float3 N, float3 V, float3 T, float3 albedo, float fur, float strand)
            {
                float3 L = light.direction;
                float atten = light.distanceAttenuation * light.shadowAttenuation;
                float ndl = dot(N, L);

                float wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                float terminator = saturate(1.0 - abs(ndl) * 2.5) * fur;
                float3 diffuse = albedo * wrap + albedo * _ScatterColor.rgb * terminator * 0.25;

                float3 H = normalize(L + V);
                float3 spec;
                if (fur > 0.5)
                {
                    float3 T1 = normalize(T + N * (_Shift + strand * 0.3));
                    float3 T2 = normalize(T + N * (_Shift - 0.35 + strand * 0.3));
                    spec = _Spec1 * StrandSpec(T1, H, _Spec1Exp) * float3(1, 1, 1)
                         + _Spec2 * StrandSpec(T2, H, _Spec2Exp) * albedo * strand;
                    spec *= saturate(ndl + 0.2);
                }
                else
                {
                    spec = 0.12 * pow(saturate(dot(N, H)), _SkinGloss) * saturate(ndl) * float3(1, 0.95, 0.9);
                }

                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float back = saturate(dot(-V, L) * 0.5 + 0.5);
                float3 rimLight = _RimColor.rgb * rim * back * _RimStrength * fur;

                return (diffuse + spec + rimLight) * light.color * atten;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 T = normalize(i.strandWS + 1e-5);
                float fur = i.color.a;

                float strand = Final_ValueNoise(float3(i.uv.x * _StrandScale.x, i.uv.y * _StrandScale.y * 0.1, 3.7));
                strand = strand * 0.7 + 0.3 * Final_ValueNoise(float3(i.uv.x * _StrandScale.x * 2.3, i.uv.y * _StrandScale.y * 0.25, 9.1));

                float3 furCol = lerp(_BaseColor.rgb, _TipColor.rgb, strand) * i.color.rgb;
                furCol *= 1.0 - (1.0 - strand) * _StrandStrength;
                float3 skin = _SkinColor.rgb * i.color.rgb;
                float3 albedo = lerp(skin, furCol, fur);

                InputData inputData = Final_MakeInputData(i.positionWS, N, i.positionCS);
                half indirectAO, directAO;
                Final_GetAO(inputData.normalizedScreenSpaceUV, indirectAO, directAO);
                Light mainLight = Final_GetMainLight(i.positionWS);
                mainLight.shadowAttenuation *= directAO;

                float shadowSide = 1.0 - saturate(dot(N, mainLight.direction) * 0.5 + 0.5) * mainLight.shadowAttenuation;
                float3 ambient = SampleSH(N) * lerp(float3(1, 1, 1), _ShadowTint.rgb, shadowSide) * indirectAO;
                ambient *= lerp(1.0, 0.75 + 0.25 * strand, fur);
                float3 color = albedo * ambient + ShadeFur(mainLight, N, V, T, albedo, fur, strand);

                float rimAmb = pow(1.0 - saturate(dot(N, V)), _RimPower + 1.0);
                color += SampleSH(float3(0, 1, 0)) * rimAmb * 0.35 * fur * albedo;

            #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeFur(l, N, V, T, albedo, fur, strand);
                }
            #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    color += ShadeFur(l, N, V, T, albedo, fur, strand);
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
                float3 posWS = TransformObjectToWorld(v.positionOS);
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
            float4 vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS); }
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
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(V2F i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
