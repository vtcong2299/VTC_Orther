using UnityEngine;

namespace Vtcong.TouchInput
{
    // kéo vật theo ngón tay; có TouchSelectable cùng object thì phải chạm đúng vật mới kéo được
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Drag")]
    public class TouchDrag : MonoBehaviour
    {
        private enum DragPlane { Camera, XY, XZ }

        [Tooltip("Để trống thì dùng Main Camera")]
        [SerializeField] private Camera _camera;
        [Tooltip("Mặt phẳng vật di chuyển: Camera là song song màn hình, XY cho game 2D, XZ là mặt đất")]
        [SerializeField] private DragPlane _plane = DragPlane.Camera;
        [Tooltip("Độ trễ khi đi theo ngón tay (giây). 0 là dính sát ngón")]
        [SerializeField, Min(0f)] private float _smooth;
        [SerializeField] private FingerFilter _fingers = new FingerFilter();
        [SerializeField, HideInInspector] private TouchSelectable _selectable;

        // quãng còn phải đi khi có độ trễ
        private Vector3 _pending;

        // tự nối với TouchSelectable cùng object
        private void OnValidate() => TryGetComponent(out _selectable);

        // tìm camera khi chưa gán, bỏ quãng còn dở của lần trước
        private void OnEnable()
        {
            if (!_camera) _camera = Camera.main;
            _pending = Vector3.zero;
        }

        // dời vật theo độ dời của ngón tay trên mặt phẳng
        private void Update()
        {
            if (!_camera) return;
            var fingers = _selectable ? _fingers.GetHolding(_selectable) : _fingers.GetAll();
            if (fingers.Count > 0) _pending += GetMove(TouchGesture.GetLastCenter(fingers), TouchGesture.GetCenter(fingers));
            if (_pending == Vector3.zero) return;

            float rate = _smooth > 0f ? 1f - Mathf.Exp(-Time.unscaledDeltaTime / _smooth) : 1f;
            Vector3 step = _pending * rate;
            _pending -= step;
            transform.position += step;
        }

        // đổi độ dời trên màn hình sang độ dời trong world
        private Vector3 GetMove(Vector2 from, Vector2 to)
        {
            Vector3 normal = _plane == DragPlane.XY ? Vector3.forward : _plane == DragPlane.XZ ? Vector3.up : _camera.transform.forward;
            var plane = new Plane(normal, transform.position + _pending);
            Ray rayFrom = _camera.ScreenPointToRay(from);
            Ray rayTo = _camera.ScreenPointToRay(to);
            if (!plane.Raycast(rayFrom, out float distanceFrom) || !plane.Raycast(rayTo, out float distanceTo)) return Vector3.zero;
            return rayTo.GetPoint(distanceTo) - rayFrom.GetPoint(distanceFrom);
        }
    }
}
