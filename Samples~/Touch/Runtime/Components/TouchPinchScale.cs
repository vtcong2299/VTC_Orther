using UnityEngine;

namespace Vtcong.TouchInput
{
    // phóng to, thu nhỏ vật bằng hai ngón hoặc lăn chuột; có TouchSelectable thì phải đang chọn vật
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Pinch Scale")]
    public class TouchPinchScale : MonoBehaviour
    {
        [Tooltip("So với scale lúc đầu")]
        [SerializeField, Min(0.01f)] private float _minScale = 0.5f;
        [Tooltip("So với scale lúc đầu")]
        [SerializeField, Min(0.01f)] private float _maxScale = 3f;
        [Tooltip("Mỗi nấc lăn chuột đổi bao nhiêu phần. 0 là không dùng con lăn")]
        [SerializeField, Range(0f, 0.5f)] private float _wheelStep = 0.1f;
        [SerializeField] private FingerFilter _fingers = new FingerFilter();
        [SerializeField, HideInInspector] private TouchSelectable _selectable;

        private Vector3 _baseScale;
        private float _scale = 1f;

        // tự nối với TouchSelectable cùng object
        private void OnValidate() => TryGetComponent(out _selectable);

        // lấy scale lúc đầu làm mốc, một lần duy nhất để tắt bật không làm lệch giới hạn
        private void Awake() => _baseScale = transform.localScale;

        // nhân scale theo tỉ lệ pinch
        private void Update()
        {
            if (_selectable && !_selectable.IsSelected) return;
            float ratio = TouchGesture.GetPinch(_fingers.GetAll()) * Mathf.Pow(1f + _wheelStep, TouchManager.Scroll);
            if (Mathf.Approximately(ratio, 1f)) return;

            _scale = Mathf.Clamp(_scale * ratio, _minScale, _maxScale);
            transform.localScale = _baseScale * _scale;
        }
    }
}
