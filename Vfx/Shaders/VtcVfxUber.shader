// VTC/VFX/Uber: unlit particle and mesh shader for URP (Universal Renderer and 2D Renderer).
// Features are shader_feature_local toggles so unused ones cost nothing.
// Particle custom data: turn on Custom Data and put Custom1.xy in the vertex streams (TEXCOORD0.zw): x adds to Dissolve, y offsets base U.
// Without that stream TEXCOORD0.w reads 1, so the shader only reads it when _CUSTOMDATA is on (vtc-vfx action=streams sets both).
Shader "VTC/VFX/Uber"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base", 2D) = "white" {}
        [MainColor][HDR] _BaseColor ("Color", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1
        _BaseScroll ("Base Scroll (xy)", Vector) = (0,0,0,0)
        [Toggle(_POLAR)] _Polar ("Polar UV", Float) = 0
        [Toggle(_CUSTOMDATA)] _UseCustom ("Particle Custom1.xy (dissolve, U offset)", Float) = 0

        [Toggle(_RAMP)] _UseRamp ("Gradient Map", Float) = 0
        [NoScaleOffset] _RampMap ("Ramp", 2D) = "white" {}

        [Toggle(_MASK)] _UseMask ("Mask", Float) = 0
        _MaskMap ("Mask", 2D) = "white" {}

        _NoiseMap ("Noise (dissolve, distort)", 2D) = "gray" {}
        _NoiseScroll ("Noise Scroll (xy)", Vector) = (0,0,0,0)

        [Toggle(_DISTORT)] _UseDistort ("Distort", Float) = 0
        _DistortStrength ("Distort Strength", Range(0, 1)) = 0.1

        [Toggle(_DISSOLVE)] _UseDissolve ("Dissolve", Float) = 0
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _DissolveSoft ("Dissolve Soft", Range(0.001, 0.5)) = 0.05
        _EdgeWidth ("Edge Width", Range(0, 0.5)) = 0.05
        [HDR] _EdgeColor ("Edge Color", Color) = (2, 0.8, 0.2, 1)

        [Toggle(_FRESNEL)] _UseFresnel ("Fresnel (mesh only)", Float) = 0
        _FresnelPower ("Fresnel Power", Range(0.1, 8)) = 2

        [Toggle(_SOFTPARTICLES)] _UseSoft ("Soft Particles (needs depth texture)", Float) = 0
        _SoftDistance ("Soft Distance", Float) = 0.5

        [Toggle(_PIXEL)] _UsePixel ("Pixel", Float) = 0
        _PixelSize ("Pixel Grid (0 = texture size)", Float) = 0
        _AlphaSteps ("Alpha Steps (0 = smooth)", Float) = 0

        [KeywordEnum(Normal, Premul, Mul)] _Output ("Output", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            // no LightMode tag = SRPDefaultUnlit, drawn by both the Universal Renderer and the 2D Renderer
            Name "Unlit"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma shader_feature_local _POLAR
            #pragma shader_feature_local _RAMP
            #pragma shader_feature_local _MASK
            #pragma shader_feature_local _DISTORT
            #pragma shader_feature_local _DISSOLVE
            #pragma shader_feature_local _FRESNEL
            #pragma shader_feature_local _SOFTPARTICLES
            #pragma shader_feature_local _PIXEL
            #pragma shader_feature_local _CUSTOMDATA
            #pragma shader_feature_local _OUTPUT_NORMAL _OUTPUT_PREMUL _OUTPUT_MUL

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(_SOFTPARTICLES)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RampMap);  SAMPLER(sampler_RampMap);
            TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _BaseColor;
                float _Intensity;
                float4 _BaseScroll;
                float4 _MaskMap_ST;
                float4 _NoiseMap_ST;
                float4 _NoiseScroll;
                float _DistortStrength;
                float _Dissolve;
                float _DissolveSoft;
                float _EdgeWidth;
                float4 _EdgeColor;
                float _FresnelPower;
                float _SoftDistance;
                float _PixelSize;
                float _AlphaSteps;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            // procedural VFX textures are white with the value in alpha, imported ones are grey and opaque: r * a reads both
            float Value(float4 t) { return t.r * t.a; }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                o.color = v.color;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv.xy;
                #if defined(_CUSTOMDATA)
                float2 custom = i.uv.zw;
                #else
                float2 custom = float2(0, 0);
                #endif

                #if defined(_PIXEL)
                float2 grid = _PixelSize > 0 ? float2(_PixelSize, _PixelSize) : _BaseMap_TexelSize.zw;
                uv = (floor(uv * grid) + 0.5) / grid;
                #endif

                float2 baseUV = uv;
                #if defined(_POLAR)
                float2 c = baseUV - 0.5;
                baseUV = float2(atan2(c.y, c.x) / TWO_PI + 0.5, length(c) * 2.0);
                #endif
                baseUV = baseUV * _BaseMap_ST.xy + _BaseMap_ST.zw + _BaseScroll.xy * _Time.y + float2(custom.y, 0);

                float noise = 0.5;
                #if defined(_DISTORT) || defined(_DISSOLVE)
                float2 noiseUV = uv * _NoiseMap_ST.xy + _NoiseMap_ST.zw + _NoiseScroll.xy * _Time.y;
                noise = Value(SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV));
                #endif

                #if defined(_DISTORT)
                baseUV += (noise - 0.5) * _DistortStrength;
                #endif

                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV);
                float4 col;
                #if defined(_RAMP)
                float g = saturate(dot(tex.rgb, float3(0.299, 0.587, 0.114)) * tex.a * i.color.a);
                col = SAMPLE_TEXTURE2D(_RampMap, sampler_RampMap, float2(g, 0.5));
                col.a *= g;
                col.rgb *= i.color.rgb;
                #else
                col = tex * i.color;
                #endif
                col *= _BaseColor;
                col.rgb *= _Intensity;

                #if defined(_MASK)
                col.a *= Value(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv * _MaskMap_ST.xy + _MaskMap_ST.zw));
                #endif

                #if defined(_DISSOLVE)
                float amount = saturate(_Dissolve + custom.x);
                float thr = amount * (1.0 + _EdgeWidth + _DissolveSoft) - _DissolveSoft - _EdgeWidth;
                float keep = smoothstep(thr, thr + _DissolveSoft, noise);
                float edge = (1.0 - smoothstep(thr + _DissolveSoft, thr + _DissolveSoft + _EdgeWidth, noise)) * step(0.0001, _EdgeWidth) * step(0.0001, amount);
                col.rgb = lerp(col.rgb, _EdgeColor.rgb, edge);
                col.a *= keep;
                #endif

                #if defined(_FRESNEL)
                col.a *= pow(1.0 - saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS)))), _FresnelPower);
                #endif

                #if defined(_SOFTPARTICLES)
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                col.a *= saturate((sceneZ - i.screenPos.w) / max(_SoftDistance, 0.0001));
                #endif

                #if defined(_PIXEL)
                if (_AlphaSteps > 0) col.a = floor(col.a * _AlphaSteps + 0.5) / _AlphaSteps;
                #endif

                col.a = saturate(col.a);
                #if defined(_OUTPUT_PREMUL)
                col.rgb *= col.a;
                #elif defined(_OUTPUT_MUL)
                col.rgb = lerp(float3(1, 1, 1), col.rgb, col.a);
                #endif
                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
