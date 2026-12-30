using System;
using UnityEngine;

namespace Vtcong.Extensions
{
    // Fill cho SpriteRenderer, cần material dùng shader VTC/Sprite Fill Horizontal hoặc Radial. Nhiều object dùng chung một material được
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    [AddComponentMenu("VTC/Sprite Fill")]
    public class SpriteFill : MonoBehaviour
    {
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int UvRectId = Shader.PropertyToID("_UvRect");

        [Range(0f, 1f)]
        [SerializeField] private float _fillAmount = 1f;
        [SerializeField, HideInInspector] private SpriteRenderer _renderer;

        [NonSerialized] private MaterialPropertyBlock _block;
        [NonSerialized] private Vector4 _uvRect = new Vector4(0f, 0f, 1f, 1f);

        public float FillAmount
        {
            get => _fillAmount;
            set
            {
                value = Mathf.Clamp01(value);
                if (value == _fillAmount) return;
                _fillAmount = value;
                Apply();
            }
        }

#if UNITY_EDITOR
        // gán ref, chỉnh Inspector thì vẽ lại
        void OnValidate()
        {
            if (!_renderer) TryGetComponent(out _renderer);
            if (isActiveAndEnabled) Refresh(_renderer);
        }
#endif

        // vẽ ngay khi bật và nghe lúc đổi sprite
        void OnEnable()
        {
            if (!_renderer) TryGetComponent(out _renderer);
            _renderer.RegisterSpriteChangeCallback(Refresh);
            Refresh(_renderer);
        }

        // ngừng nghe đổi sprite
        void OnDisable()
        {
            if (_renderer) _renderer.UnregisterSpriteChangeCallback(Refresh);
        }

        // lấy lại vùng uv của sprite rồi ghi vào shader
        private void Refresh(SpriteRenderer target)
        {
            if (!target || !target.sprite) return;
            var uvs = target.sprite.uv;
            if (uvs.Length == 0) return;

            var min = uvs[0];
            var max = uvs[0];
            for (var i = 1; i < uvs.Length; i++)
            {
                min = Vector2.Min(min, uvs[i]);
                max = Vector2.Max(max, uvs[i]);
            }

            _uvRect = new Vector4(min.x, min.y, max.x - min.x, max.y - min.y);
            Apply();
        }

        // ghi fill qua property block, không tách material
        private void Apply()
        {
            if (!_renderer) return;
            _block ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(FillId, _fillAmount);
            _block.SetVector(UvRectId, _uvRect);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
