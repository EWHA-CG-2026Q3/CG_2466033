// [기말] 조명 셰이더: Blinn-Phong + Fresnel + 반사
Shader "Final/Water"
{
    Properties
    {
        [Normal] _NormalMap ("Water Normal", 2D) = "bump" {}
        _NormalTiling ("Normal Tiling (m)", Float) = 3
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.6
        _FlowSpeed ("Flow Speed", Float) = 0.35
        _ShallowColor ("Shallow Color", Color) = (0.35, 0.55, 0.45, 1)
        _DeepColor ("Deep Color", Color) = (0.03, 0.16, 0.16, 1)
        _Absorption ("Absorption", Range(0, 5)) = 1.4
        _Refraction ("Refraction Strength", Range(0, 0.2)) = 0.04
        _F0 ("Fresnel F0", Range(0, 1)) = 0.03
        _ReflectionStrength ("Reflection Strength", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _SpecColor ("Sun Specular Color", Color) = (1, 0.97, 0.9, 1)
        _Shininess ("Sun Shininess", Range(16, 2048)) = 700
        _FoamColor ("Foam Color", Color) = (0.9, 0.95, 0.95, 1)
        _ShoreFoamDepth ("Shore Foam Depth", Range(0, 1)) = 0.25
        _FoamTiling ("Foam Noise Tiling", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        ZWrite Off
        Cull Back

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Final_Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float _NormalTiling, _NormalStrength, _FlowSpeed, _Absorption, _Refraction, _F0;
                float _ReflectionStrength, _Smoothness, _Shininess, _ShoreFoamDepth, _FoamTiling;
                float4 _ShallowColor, _DeepColor, _SpecColor, _FoamColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 flow       : TEXCOORD1;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float2 flow       : TEXCOORD2;
                float4 color      : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS);
                p.y += sin(p.x * 1.3 + _Time.y * 1.7) * 0.012 + sin(p.z * 1.1 - _Time.y * 1.3) * 0.012;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.flow = v.flow;
                o.color = v.color;
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 FlowNormal(float2 uv, float2 flow, float tiling, float speed, float timeOffset)
            {
                float t = _Time.y * speed + timeOffset;
                float ph0 = frac(t);
                float ph1 = frac(t + 0.5);
                float w = abs(ph0 - 0.5) * 2.0;
                float2 uv0 = uv / tiling - flow * ph0 * 0.6;
                float2 uv1 = uv / tiling - flow * ph1 * 0.6 + 0.37;
                float3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv0), _NormalStrength);
                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1), _NormalStrength);
                return Final_Normalize(lerp(n0, n1, w));
            }

            float4 frag(Varyings i) : SV_Target
            {
                float flowLen = length(i.flow);
                float3 tn1 = FlowNormal(i.uv, i.flow, _NormalTiling, _FlowSpeed, 0.0);
                float3 tn2 = FlowNormal(i.uv * 2.7 + 13.1, i.flow * 1.3, _NormalTiling, _FlowSpeed * 1.4, 0.25);
                float3 tn = Final_Normalize(float3(tn1.xy + tn2.xy, tn1.z * tn2.z));
                float3 N = Final_Normalize(float3(tn.x, tn.z, tn.y));

                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                float sceneZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depth = max(0, sceneZ - surfZ);
                float2 refrUV = screenUV + N.xz * _Refraction * saturate(depth);
                float refrZ = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                if (refrZ < surfZ) refrUV = screenUV;
                else depth = max(0, refrZ - surfZ);
                float3 sceneCol = SampleSceneColor(refrUV);

                float trans = exp(-depth * _Absorption);
                float3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, exp(-depth * 0.8));

                Light mainLight = Final_GetMainLight(i.positionWS);
                float3 L = mainLight.direction;
                float shadow = mainLight.shadowAttenuation;
                float hl = dot(N, L) * 0.5 + 0.5;
                float3 ambient = SampleSH(N);
                float3 scatter = waterCol * (ambient + mainLight.color * hl * lerp(0.35, 1.0, shadow));
                float3 under = lerp(scatter, sceneCol, trans);

                float3 Nf = Final_Normalize(lerp(N, float3(0, 1, 0), 0.65));
                float NdotV = saturate(dot(Nf, V));
                float F = _F0 + (1.0 - _F0) * pow(1.0 - NdotV, 5.0);
                float3 R = reflect(-V, Final_Normalize(lerp(N, float3(0, 1, 0), 0.95)));
                R.y = abs(R.y);
                float3 refl = GlossyEnvironmentReflection(R, i.positionWS, 1.0 - _Smoothness, 1.0, screenUV) * _ReflectionStrength;

                float3 H = Final_Normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess) * shadow * 4.0;

                float3 color = lerp(under, refl, F) + _SpecColor.rgb * mainLight.color * spec;

                float2 fuv = i.uv * _FoamTiling - i.flow * _Time.y * _FlowSpeed * 0.8;
                float fn = Final_ValueNoise(float3(fuv, _Time.y * 0.3)) * 0.65 + Final_ValueNoise(float3(fuv * 3.1, _Time.y * 0.7)) * 0.35;
                float shore = 1.0 - saturate(depth / _ShoreFoamDepth);
                float foamMask = saturate(max(shore * 0.9, i.color.r) * 1.6 - (1.0 - fn) * 1.1);
                foamMask *= saturate(depth * 20.0);
                float3 foamLit = _FoamColor.rgb * (ambient + mainLight.color * hl * lerp(0.4, 1.0, shadow));
                color = lerp(color, foamLit, foamMask);

                color = MixFog(color, i.fogFactor);
                float edge = saturate(depth * 6.0);
                return float4(color, edge);
            }
            ENDHLSL
        }
    }
}
