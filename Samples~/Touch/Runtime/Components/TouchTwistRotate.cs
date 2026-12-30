using UnityEngine;

namespace Vtcong.TouchInput
{
    // xoay vật bằng hai ngón; có TouchSelectable cùng object thì phải đang chọn vật
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Twist Rotate")]
    public class TouchTwistRotate : MonoBehaviour
    {
        private enum TwistAxis { Camera, X, Y, Z }

        [Tooltip("Để trống thì dùng Main Camera")]
        [SerializeField] private Camera _camera;
        [Tooltip("Trục xoay trong world. Camera là hướng nhìn, Y cho vật đặt trên mặt đất")]
        [SerializeField] private TwistAxis _axis = TwistAxis.Camera;
        [SerializeField] private FingerFilter _fingers = new FingerFilter();
        [SerializeField, HideInInspector] private TouchSelectable _selectable;

        // tự nối với TouchSelectable cùng object
        private void OnValidate() => TryGetComponent(out _selectable);

        // tìm camera khi chưa gán
        private void OnEnable()
        {
            if (!_camera) _camera = Camera.main;
        }

        // xoay vật theo góc của các ngón
        private void Update()
        {
            if (!_camera) return;
            if (_selectable && !_selectable.IsSelected) return;
            float angle = TouchGesture.GetTwist(_fingers.GetAll());
            if (angle != 0f) transform.Rotate(GetAxis(), angle, Space.World);
        }

        // trục luôn quay theo phía camera nhìn, để vật xoay cùng chiều với ngón
        private Vector3 GetAxis()
        {
            Vector3 forward = _camera.transform.forward;
            if (_axis == TwistAxis.Camera) return forward;
            Vector3 axis = _axis == TwistAxis.X ? Vector3.right : _axis == TwistAxis.Y ? Vector3.up : Vector3.forward;
            return Vector3.Dot(axis, forward) < 0f ? -axis : axis;
        }
    }
}
