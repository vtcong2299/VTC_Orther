// Sprite đầy theo chiều ngang, dùng với SpriteRenderer. Mặc định đầy từ trái qua phải
// _UvRect (góc dưới trái, kích thước) là vùng của sprite trong texture, component SpriteFill tự ghi nên sprite trong atlas vẫn đúng
Shader "VTC/Sprite Fill Horizontal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Fill ("Fill", Range(0, 1)) = 1
        [Toggle] _Reverse ("Right To Left", Float) = 0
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
            float _Reverse;
            float4 _UvRect;

            fixed4 Frag(v2f i) : SV_Target
            {
                float t = (i.texcoord.x - _UvRect.x) / _UvRect.z;
                if (_Reverse > 0.5) t = 1 - t;
                // _Fill = 0 ẩn hẳn, _Fill = 1 không mất pixel ở mép
                if (_Fill < 1 && t >= _Fill) discard;
                return SpriteFrag(i);
            }
            ENDCG
        }
    }
}
