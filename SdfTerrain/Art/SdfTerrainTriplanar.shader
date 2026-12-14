Shader "VTC/SDF Terrain Triplanar"
{
    Properties
    {
        _Layer0 ("Layer 0 (mặt đất mặc định)", 2D) = "white" {}
        _Layer1 ("Layer 1", 2D) = "white" {}
        _Layer2 ("Layer 2", 2D) = "white" {}
        _Layer3 ("Layer 3", 2D) = "white" {}
        _LayerScale ("Layer Scale (1/tile size)", Vector) = (0.25,0.25,0.25,0.25)
        _LayerOffset ("Layer Offset", Vector) = (0,0,0,0)
        _SplatOrigin ("Splat Origin (vị trí Unity Terrain)", Vector) = (0,0,0,0)
        _LayerSmooth ("Layer Smoothness", Vector) = (0,0,0,0)
        _LayerMetal ("Layer Metallic", Vector) = (0,0,0,0)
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Layer0); SAMPLER(sampler_Layer0);
            TEXTURE2D(_Layer1);
            TEXTURE2D(_Layer2);
            TEXTURE2D(_Layer3);
            TEXTURE2D(_SideTex); SAMPLER(sampler_SideTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Layer0_ST;
                float4 _Layer1_ST;
                float4 _Layer2_ST;
                float4 _Layer3_ST;
                float4 _SideTex_ST;
                float4 _LayerScale;
                float4 _LayerOffset;
                float4 _SplatOrigin;
                half4 _LayerSmooth;
                half4 _LayerMetal;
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
                half3 top = SAMPLE_TEXTURE2D(_Layer0, sampler_Layer0, xz * _LayerScale.x + _LayerOffset.x).rgb * i.splat.r;
                top += SAMPLE_TEXTURE2D(_Layer1, sampler_Layer0, xz * _LayerScale.y + _LayerOffset.y).rgb * i.splat.g;
                top += SAMPLE_TEXTURE2D(_Layer2, sampler_Layer0, xz * _LayerScale.z + _LayerOffset.z).rgb * i.splat.b;
                top += SAMPLE_TEXTURE2D(_Layer3, sampler_Layer0, xz * _LayerScale.w + _LayerOffset.w).rgb * i.splat.a;
                top *= _TopColor.rgb;

                half t = smoothstep(_TopThreshold - _TopBlend, _TopThreshold + _TopBlend, n.y);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(side, top, t);
                s.metallic = dot(i.splat, _LayerMetal) * t;
                s.smoothness = dot(i.splat, _LayerSmooth) * t;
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
    }
}
