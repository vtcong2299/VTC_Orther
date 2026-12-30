// Sprite đầy theo vòng tròn, dùng với SpriteRenderer. Mặc định từ 12 giờ, theo chiều kim đồng hồ
// _UvRect (góc dưới trái, kích thước) là vùng của sprite trong texture, component SpriteFill tự ghi nên sprite trong atlas vẫn đúng
Shader "VTC/Sprite Fill Radial"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Fill ("Fill", Range(0, 1)) = 1
        _StartAngle ("Start Angle (0 = top, clockwise)", Range(0, 360)) = 0
        [Toggle] _Reverse ("Counter Clockwise", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest (Always = draw on top)", Float) = 4
        [HideInInspector] _UvRect ("UV Rect", Vector) = (0,0,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest [_ZTest]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Frag
            // SpriteVert lo màu và Flip của SpriteRenderer
            #include "UnitySprites.cginc"

            float _Fill;
            float _StartAngle;
            float _Reverse;
            float4 _UvRect;

            fixed4 Frag(v2f i) : SV_Target
            {
                float2 p = (i.texcoord - _UvRect.xy) / _UvRect.zw - 0.5;
                // 0..1 quanh tâm sprite, tính từ góc bắt đầu theo chiều kim đồng hồ
                float t = frac(atan2(p.x, p.y) / UNITY_TWO_PI - _StartAngle / 360);
                if (_Reverse > 0.5) t = 1 - t;
                // _Fill = 0 ẩn hẳn, _Fill = 1 không mất pixel ở mép
                if (_Fill < 1 && t >= _Fill) discard;
                return SpriteFrag(i);
            }
            ENDCG
        }
    }
}
