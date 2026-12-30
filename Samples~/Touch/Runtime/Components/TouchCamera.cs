using UnityEngine;

namespace Vtcong.TouchInput
{
    // kéo map bằng một ngón, zoom bằng hai ngón hoặc lăn chuột; đứng yên khi đang giữ một vật
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("VTC/Touch/Touch Camera")]
    public class TouchCamera : MonoBehaviour
    {
        [Tooltip("Tắt: map nằm trên mặt phẳng XY (game 2D). Bật: map là mặt đất XZ, camera nhìn xuống")]
        [SerializeField] private bool _groundXZ;
        [Tooltip("Độ cao của mặt đất, hoặc toạ độ Z của map 2D")]
        [SerializeField] private float _planeOffset;
        [Tooltip("Camera trôi thêm bao lâu (giây) sau khi thả tay. 0 là dừng ngay")]
        [SerializeField, Min(0f)] private float _inertia = 0.15f;

        [Header("Zoom")]
        [Tooltip("Orthographic Size nhỏ nhất, hoặc Field Of View với camera phối cảnh")]
        [SerializeField, Min(0.1f)] private float _minZoom = 2f;
        [Tooltip("Orthographic Size lớn nhất, hoặc Field Of View với camera phối cảnh")]
        [SerializeField, Min(0.1f)] private float _maxZoom = 60f;
        [Tooltip("Mỗi nấc lăn chuột đổi bao nhiêu phần. 0 là không dùng con lăn")]
        [SerializeField, Range(0f, 0.5f)] private float _wheelStep = 0.1f;

        [Header("Giới hạn vị trí camera")]
        [SerializeField] private bool _useBounds;
        [Tooltip("X và Y của game 2D, hoặc X và Z của mặt đất")]
        [SerializeField] private Vector2 _boundsMin = new Vector2(-10f, -10f);
        [SerializeField] private Vector2 _boundsMax = new Vector2(10f, 10f);

        [SerializeField] private FingerFilter _fingers = new FingerFilter();
        [SerializeField, HideInInspector] private Camera _camera;

        private Vector3 _velocity;

        // lấy camera cùng object
        private void OnValidate() => TryGetComponent(out _camera);

        // OnValidate không chạy khi thêm component lúc đang chơi
        private void OnEnable()
        {
            if (!_camera) TryGetComponent(out _camera);
            _velocity = Vector3.zero;
        }

        // giữ điểm trên map nằm đúng dưới ngón tay khi kéo và zoom
        private void Update()
        {
            var fingers = _fingers.GetWhenNothingHeld();
            float scroll = _wheelStep > 0f ? TouchManager.Scroll : 0f;
            bool isWheel = fingers.Count == 0 && scroll != 0f;
            if (fingers.Count == 0 && !isWheel)
            {
                Glide();
                return;
            }

            Vector2 from = isWheel ? TouchManager.ScrollPosition : TouchGesture.GetLastCenter(fingers);
            Vector2 to = isWheel ? from : TouchGesture.GetCenter(fingers);
            bool hasFrom = TryGetPoint(from, out var pointFrom);
            Zoom(isWheel ? Mathf.Pow(1f + _wheelStep, scroll) : TouchGesture.GetPinch(fingers));
            if (!hasFrom || !TryGetPoint(to, out var pointTo)) return;

            Vector3 move = pointFrom - pointTo;
            Move(move);
            float dt = Time.unscaledDeltaTime;
            if (isWheel) _velocity = Vector3.zero;
            else if (dt > 0f) _velocity = Vector3.Lerp(_velocity, move / dt, 1f - Mathf.Exp(-20f * dt));
        }

        // trôi chậm dần sau khi thả tay
        private void Glide()
        {
            if (_inertia <= 0f || _velocity.sqrMagnitude < 0.0001f)
            {
                _velocity = Vector3.zero;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            Move(_velocity * dt);
            _velocity *= Mathf.Exp(-dt / _inertia);
        }

        // ratio lớn hơn 1 là phóng to
        private void Zoom(float ratio)
        {
            if (Mathf.Approximately(ratio, 1f)) return;
            if (_camera.orthographic) _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize / ratio, _minZoom, _maxZoom);
            else _camera.fieldOfView = Mathf.Clamp(_camera.fieldOfView / ratio, _minZoom, _maxZoom);
        }

        // dời camera trong giới hạn
        private void Move(Vector3 move)
        {
            Vector3 position = transform.position + move;
            if (_useBounds)
            {
                position.x = Mathf.Clamp(position.x, _boundsMin.x, _boundsMax.x);
                if (_groundXZ) position.z = Mathf.Clamp(position.z, _boundsMin.y, _boundsMax.y);
                else position.y = Mathf.Clamp(position.y, _boundsMin.y, _boundsMax.y);
            }
            transform.position = position;
        }

        // điểm trên map dưới một vị trí màn hình
        private bool TryGetPoint(Vector2 screen, out Vector3 point)
        {
            Vector3 normal = _groundXZ ? Vector3.up : Vector3.forward;
            var plane = new Plane(normal, normal * _planeOffset);
            Ray ray = _camera.ScreenPointToRay(screen);
            bool isHit = plane.Raycast(ray, out float distance);
            point = isHit ? ray.GetPoint(distance) : default;
            return isHit;
        }
    }
}
