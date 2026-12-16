Shader "VTC/SDF Terrain Triplanar"
{
    Properties
    {
        _Layer0 ("Layer 0 (mặt đất mặc định)", 2D) = "white" {}
        _Layer1 ("Layer 1", 2D) = "white" {}
        _Layer2 ("Layer 2", 2D) = "white" {}
        _Layer3 ("Layer 3", 2D) = "white" {}
        _Layer4 ("Layer 4", 2D) = "white" {}
        _Layer5 ("Layer 5", 2D) = "white" {}
        _Layer6 ("Layer 6", 2D) = "white" {}
        _Layer7 ("Layer 7", 2D) = "white" {}
        _LayerScale ("Layer Scale 0-3 (1/tile size)", Vector) = (0.25,0.25,0.25,0.25)
        _LayerScale2 ("Layer Scale 4-7", Vector) = (0.25,0.25,0.25,0.25)
        _LayerOffset ("Layer Offset 0-3", Vector) = (0,0,0,0)
        _LayerOffset2 ("Layer Offset 4-7", Vector) = (0,0,0,0)
        _SplatOrigin ("Splat Origin (vị trí Unity Terrain)", Vector) = (0,0,0,0)
        _SplatSize ("Splat Size (kích thước Unity Terrain)", Vector) = (1,1,1,0)
        [NoScaleOffset] _Splat0 ("Splat 0 (alphamap lớp 0-3)", 2D) = "red" {}
        [NoScaleOffset] _Splat1 ("Splat 1 (alphamap lớp 4-7)", 2D) = "black" {}
        [Toggle(_SPLAT_MAP)] _SplatMap ("Đọc alphamap của Unity Terrain", Float) = 0
        _LayerSmooth ("Layer Smoothness 0-3", Vector) = (0,0,0,0)
        _LayerSmooth2 ("Layer Smoothness 4-7", Vector) = (0,0,0,0)
        _LayerMetal ("Layer Metallic 0-3", Vector) = (0,0,0,0)
        _LayerMetal2 ("Layer Metallic 4-7", Vector) = (0,0,0,0)
        _TopColor ("Top Color", Color) = (1,1,1,1)
        _SideTex ("Side (vách, trong hầm)", 2D) = "white" {}
        _SideColor ("Side Color", Color) = (1,1,1,1)
        _Tiling ("Side Tiling (lần lặp / mét)", Float) = 0.25
        _TopThreshold ("Top Threshold", Range(0,1)) = 0.65
        _TopBlend ("Top Blend", Range(0.01,0.5)) = 0.12
        _Sharpness ("Triplanar Sharpness", Range(1,8)) = 4
        _AmbientMin ("Ambient tối thiểu", Color) = (0.35,0.33,0.32,1)
    }
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _SPLAT_MAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Layer0); SAMPLER(sampler_Layer0);
            TEXTURE2D(_Layer1);
            TEXTURE2D(_Layer2);
            TEXTURE2D(_Layer3);
            TEXTURE2D(_Layer4);
            TEXTURE2D(_Layer5);
            TEXTURE2D(_Layer6);
            TEXTURE2D(_Layer7);
            TEXTURE2D(_Splat0); SAMPLER(sampler_Splat0);
            TEXTURE2D(_Splat1);
            TEXTURE2D(_SideTex); SAMPLER(sampler_SideTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Layer0_ST;
                float4 _Layer1_ST;
                float4 _Layer2_ST;
                float4 _Layer3_ST;
                float4 _Layer4_ST;
                float4 _Layer5_ST;
                float4 _Layer6_ST;
                float4 _Layer7_ST;
                float4 _SideTex_ST;
                float4 _Splat0_TexelSize;
                float4 _LayerScale;
                float4 _LayerScale2;
                float4 _LayerOffset;
                float4 _LayerOffset2;
                float4 _SplatOrigin;
                float4 _SplatSize;
                half4 _LayerSmooth;
                half4 _LayerSmooth2;
                half4 _LayerMetal;
                half4 _LayerMetal2;
                float _SplatMap;
                half4 _TopColor;
                half4 _SideColor;
                half4 _AmbientMin;
                float _Tiling;
                float _TopThreshold;
                float _TopBlend;
                float _Sharpness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 splat : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                half sum = dot(v.color, 1);
                o.splat = sum > 0.001 ? v.color / sum : half4(1, 0, 0, 0);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 w = pow(abs(n), _Sharpness);
                w /= (w.x + w.y + w.z);
                float3 pos = i.positionWS * _Tiling;

                half3 side = (SAMPLE_TEXTURE2D(_SideTex, sampler_SideTex, pos.zy).rgb * w.x
                            + SAMPLE_TEXTURE2D(_SideTex, sampler_SideTex, pos.xz).rgb * w.y
                            + SAMPLE_TEXTURE2D(_SideTex, sampler_SideTex, pos.xy).rgb * w.z) * _SideColor.rgb;

                float2 xz = i.positionWS.xz - _SplatOrigin.xz;
            #if defined(_SPLAT_MAP)
                // đọc alphamap như TerrainLit: tâm texel đầu/cuối nằm đúng mép terrain
                float2 suv = xz / _SplatSize.xz;
                suv = (suv * (_Splat0_TexelSize.zw - 1.0) + 0.5) * _Splat0_TexelSize.xy;
                half4 s0 = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, suv);
                half4 s1 = SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, suv);
            #else
                half4 s0 = i.splat;
                half4 s1 = 0;
            #endif
                half sum = dot(s0, 1) + dot(s1, 1);
                s0 = sum > 0.001 ? s0 / sum : half4(1, 0, 0, 0);
                s1 = sum > 0.001 ? s1 / sum : 0;

                half3 top = SAMPLE_TEXTURE2D(_Layer0, sampler_Layer0, xz * _LayerScale.x + _LayerOffset.x).rgb * s0.r;
                top += SAMPLE_TEXTURE2D(_Layer1, sampler_Layer0, xz * _LayerScale.y + _LayerOffset.y).rgb * s0.g;
                top += SAMPLE_TEXTURE2D(_Layer2, sampler_Layer0, xz * _LayerScale.z + _LayerOffset.z).rgb * s0.b;
                top += SAMPLE_TEXTURE2D(_Layer3, sampler_Layer0, xz * _LayerScale.w + _LayerOffset.w).rgb * s0.a;
                UNITY_BRANCH if (dot(s1, 1) > 0.001)
                {
                    top += SAMPLE_TEXTURE2D(_Layer4, sampler_Layer0, xz * _LayerScale2.x + _LayerOffset2.x).rgb * s1.r;
                    top += SAMPLE_TEXTURE2D(_Layer5, sampler_Layer0, xz * _LayerScale2.y + _LayerOffset2.y).rgb * s1.g;
                    top += SAMPLE_TEXTURE2D(_Layer6, sampler_Layer0, xz * _LayerScale2.z + _LayerOffset2.z).rgb * s1.b;
                    top += SAMPLE_TEXTURE2D(_Layer7, sampler_Layer0, xz * _LayerScale2.w + _LayerOffset2.w).rgb * s1.a;
                }
                top *= _TopColor.rgb;

                half t = smoothstep(_TopThreshold - _TopBlend, _TopThreshold + _TopBlend, n.y);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(side, top, t);
                s.metallic = (dot(s0, _LayerMetal) + dot(s1, _LayerMetal2)) * t;
                s.smoothness = (dot(s0, _LayerSmooth) + dot(s1, _LayerSmooth2)) * t;
                s.normalTS = half3(0, 0, 1);
                s.occlusion = 1;
                s.alpha = 1;

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog;
                d.bakedGI = max(SampleSH(n), _AmbientMin.rgb);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 col = UniversalFragmentPBR(d, s);
                return half4(MixFog(col.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
