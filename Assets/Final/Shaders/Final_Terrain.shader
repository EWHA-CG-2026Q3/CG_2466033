// [기말] ⑤ 조명 2: 지형/절벽 셰이더 (경사 블렌딩 + 두 색 Half-Lambert + 젖음 반사)
// 수업 S20 Blinn-Phong을 바탕으로 빛 계산을 바꿈
//  1) diffuse: max(0, N·L) → Half-Lambert 제곱 (N·L*0.5+0.5)^2 : 절벽 그늘이 부드럽게 넘어감
//  2) 밝은 면과 어두운 면에 다른 색: 빛 받는 쪽은 _LightTint(따뜻한 햇빛), 그늘 쪽은 _ShadowColor(푸른 정글 그늘)
//     → 중간 코멘트 C-448(정글 밝기가 균일함) 반영
//  3) specular: 젖은 곳(강가·폭포 주변)만 Shininess와 세기가 커짐 → 물기 있는 바위가 반짝임
//  4) 표면: 경사(normal.y)로 풀/흙/바위/이끼를 섞고, 바위는 Triplanar(세 방향 투영)로 절벽에서 늘어나지 않게 함
//     정점 색 R=흙길, G=젖음(진흙), B=이끼 추가. DBuffer 데칼(발자국 등)을 받음
Shader "Final/Terrain"
{
    Properties
    {
        [Header(Grass)]
        _GrassMap ("Grass Base", 2D) = "white" {}
        [Normal] _GrassNormal ("Grass Normal", 2D) = "bump" {}
        _GrassTiling ("Grass Tiling (m)", Float) = 3
        _GrassTint ("Grass Tint", Color) = (1, 1, 1, 1)
        [Header(Dirt)]
        _DirtMap ("Dirt Base", 2D) = "white" {}
        [Normal] _DirtNormal ("Dirt Normal", 2D) = "bump" {}
        _DirtTiling ("Dirt Tiling (m)", Float) = 2.5
        [Header(Rock)]
        _RockMap ("Rock Base", 2D) = "white" {}
        [Normal] _RockNormal ("Rock Normal", 2D) = "bump" {}
        _RockAO ("Rock AO", 2D) = "white" {}
        _RockTiling ("Rock Tiling (m)", Float) = 4
        _RockTint ("Rock Tint", Color) = (1, 1, 1, 1)
        [Header(Moss)]
        _MossMap ("Moss Base", 2D) = "white" {}
        [Normal] _MossNormal ("Moss Normal", 2D) = "bump" {}
        _MossTiling ("Moss Tiling (m)", Float) = 3
        _MossAmount ("Moss on Rock", Range(0, 1)) = 0.5
        [Header(Blend)]
        _RockSlope ("Rock Slope Start (normal.y)", Range(0, 1)) = 0.72
        _RockSlopeSoft ("Rock Slope Softness", Range(0.01, 0.5)) = 0.15
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        [Header(Lighting)]
        _LightTint ("Lit Side Tint", Color) = (1.05, 1.0, 0.9, 1)
        _ShadowColor ("Shadow Side Color", Color) = (0.42, 0.55, 0.62, 1)
        _AmbientScale ("Ambient Scale", Range(0, 2)) = 1
        _SpecColor ("Wet Specular Color", Color) = (0.9, 0.95, 1, 1)
        _DryShininess ("Dry Shininess", Range(2, 64)) = 8
        _WetShininess ("Wet Shininess", Range(16, 512)) = 120
        _WetDarken ("Wet Darkening", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Final_Common.hlsl"

        TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
        TEXTURE2D(_GrassNormal); TEXTURE2D(_DirtMap); TEXTURE2D(_DirtNormal);
        TEXTURE2D(_RockMap); TEXTURE2D(_RockNormal); TEXTURE2D(_RockAO);
        TEXTURE2D(_MossMap); TEXTURE2D(_MossNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _GrassMap_ST, _GrassTint, _RockTint;
            float _GrassTiling, _DirtTiling, _RockTiling, _MossTiling, _MossAmount;
            float _RockSlope, _RockSlopeSoft, _NormalStrength;
            float4 _LightTint, _ShadowColor, _SpecColor;
            float _AmbientScale, _DryShininess, _WetShininess, _WetDarken;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS   : NORMAL;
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
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 TriWeights(float3 n)
            {
                float3 w = pow(abs(n), 4.0);
                return w / (w.x + w.y + w.z);
            }

            float4 SampleTri(TEXTURE2D_PARAM(tex, smp), float3 p, float3 w)
            {
                return SAMPLE_TEXTURE2D(tex, smp, p.zy) * w.x
                     + SAMPLE_TEXTURE2D(tex, smp, p.xz) * w.y
                     + SAMPLE_TEXTURE2D(tex, smp, p.xy) * w.z;
            }

            // UDN 방식 Triplanar normal (세 방향 normal map을 월드 normal에 얹음)
            float3 NormalTri(TEXTURE2D_PARAM(tex, smp), float3 p, float3 n, float3 w)
            {
                float3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.zy), _NormalStrength);
                float3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.xz), _NormalStrength);
                float3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.xy), _NormalStrength);
                float3 nx = float3(n.x, tx.y + n.y, tx.x + n.z);
                float3 ny = float3(ty.x + n.x, n.y, ty.y + n.z);
                float3 nz = float3(tz.x + n.x, tz.y + n.y, n.z);
                return normalize(nx * w.x + ny * w.y + nz * w.z);
            }

            // 위에서 내려 찍는(xz) normal map을 월드 normal에 얹음
            float3 NormalTop(TEXTURE2D_PARAM(tex, smp), float2 uv, float3 n)
            {
                float3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, uv), _NormalStrength);
                return normalize(float3(t.x + n.x, n.y, t.y + n.z));
            }

            float3 ShadeTerrain(Light light, float3 N, float3 V, float3 albedo, float wet)
            {
                float3 L = light.direction;
                float atten = light.distanceAttenuation * light.shadowAttenuation;
                // Half-Lambert 제곱
                float hl = dot(N, L) * 0.5 + 0.5;
                float diffuse = hl * hl;
                // 밝은 면(빛과 그림자 둘 다 고려)은 따뜻한 색
                float3 lit = albedo * diffuse * _LightTint.rgb;
                // Blinn-Phong: 젖을수록 날카롭고 강한 하이라이트
                float3 H = normalize(L + V);
                float shin = lerp(_DryShininess, _WetShininess, wet);
                float spec = pow(saturate(dot(N, H)), shin) * lerp(0.04, 0.9, wet) * step(0, dot(N, L));
                return (lit + _SpecColor.rgb * spec) * light.color * atten;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 Ng = normalize(i.normalWS);
                float3 p = i.positionWS;
                float3 w = TriWeights(Ng);

                // ── 섞는 비율 ─────────────────────────────
                float n1 = Final_ValueNoise(p * 0.35);
                float n2 = Final_ValueNoise(p * 1.7 + 11.0);
                float rock = smoothstep(_RockSlope, _RockSlope - _RockSlopeSoft, Ng.y + (n1 - 0.5) * 0.15);
                float dirt = saturate(i.color.r + (n2 - 0.5) * 0.35 * i.color.r);
                float wet = saturate(i.color.g);
                float moss = saturate(rock * smoothstep(0.15, 0.6, Ng.y + n1 * 0.4) * _MossAmount * 2.0 + i.color.b * (1.0 - dirt));

                // ── 텍스처 ────────────────────────────────
                float2 uvG = p.xz / _GrassTiling;
                float2 uvD = p.xz / _DirtTiling;
                float3 pR = p / _RockTiling;
                float2 uvM = p.xz / _MossTiling;

                float3 grassC = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvG).rgb * _GrassTint.rgb;
                // 같은 풀 텍스처를 다른 크기로 한 번 더 섞어 반복 무늬를 줄임
                grassC = lerp(grassC, SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvG * 0.23 + 0.37).rgb * _GrassTint.rgb, 0.35);
                float3 dirtC = SAMPLE_TEXTURE2D(_DirtMap, sampler_GrassMap, uvD).rgb;
                float3 rockC = SampleTri(TEXTURE2D_ARGS(_RockMap, sampler_GrassMap), pR, w).rgb * _RockTint.rgb;
                float rockAO = SampleTri(TEXTURE2D_ARGS(_RockAO, sampler_GrassMap), pR, w).r;
                float3 mossC = SAMPLE_TEXTURE2D(_MossMap, sampler_GrassMap, uvM).rgb;

                // 높이 기반 블렌딩 느낌: 흙은 풀 텍스처가 어두운 틈부터 드러남
                float grassLum = dot(grassC, float3(0.3, 0.6, 0.1));
                float dirtW = saturate((dirt - grassLum * 0.6) * 2.5);

                float3 groundC = lerp(grassC, dirtC, dirtW);
                float3 albedo = lerp(groundC, rockC * lerp(0.6, 1.0, rockAO), rock);
                albedo = lerp(albedo, mossC * float3(0.85, 0.95, 0.75), moss * 0.85);
                // 젖은 곳은 어둡게 (물을 머금은 흙/바위)
                albedo *= 1.0 - wet * _WetDarken;
                // 큰 얼룩으로 밝기 변화
                albedo *= lerp(0.85, 1.1, Final_ValueNoise(p * 0.08));

                // ── normal ───────────────────────────────
                float3 nGround = lerp(NormalTop(TEXTURE2D_ARGS(_GrassNormal, sampler_GrassMap), uvG, Ng),
                                      NormalTop(TEXTURE2D_ARGS(_DirtNormal, sampler_GrassMap), uvD, Ng), dirtW);
                float3 nRock = NormalTri(TEXTURE2D_ARGS(_RockNormal, sampler_GrassMap), pR, Ng, w);
                float3 N = normalize(lerp(nGround, nRock, rock));
                N = normalize(lerp(N, NormalTop(TEXTURE2D_ARGS(_MossNormal, sampler_GrassMap), uvM, Ng), moss * 0.6));
                N = normalize(lerp(N, Ng, wet * 0.5));       // 물에 젖은 곳은 표면이 매끈해짐

                // 데칼 (DBuffer)
                ApplyDecalToBaseColorAndNormal(i.positionCS, albedo, N);

                // ── 조명 ─────────────────────────────────
                float3 V = GetWorldSpaceNormalizeViewDir(p);
                InputData inputData = Final_MakeInputData(p, N, i.positionCS);
                half indirectAO, directAO;
                Final_GetAO(inputData.normalizedScreenSpaceUV, indirectAO, directAO);
                Light mainLight = Final_GetMainLight(p);
                mainLight.shadowAttenuation *= directAO;

                // 앰비언트: 하늘 SH에 그늘 색을 곱해 어두운 면은 푸른 기운
                float shadowSide = 1.0 - saturate(dot(N, mainLight.direction)) * mainLight.shadowAttenuation;
                float3 ambient = SampleSH(N) * lerp(float3(1, 1, 1), _ShadowColor.rgb * 1.4, shadowSide) * _AmbientScale;
                ambient *= indirectAO * lerp(1.0, rockAO, rock) * i.color.a;   // 정점 알파: 동굴 깊은 곳은 하늘빛이 닿지 않음

                float3 color = albedo * ambient + ShadeTerrain(mainLight, N, V, albedo, wet);

            #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, p, half4(1, 1, 1, 1));
                    color += ShadeTerrain(l, N, V, albedo, wet);
                }
            #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, p, half4(1, 1, 1, 1));
                    color += ShadeTerrain(l, N, V, albedo, wet);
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
            float3 _LightDirection;
            float3 _LightPosition;
            float4 vert(Attributes v) : SV_POSITION
            {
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
            float4 vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS); }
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
            struct V2F { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V2F vert(Attributes v)
            {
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
