using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.TouchInput
{
    // tìm vật TouchSelectable dưới ngón tay, mỗi scene cần một cái
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Selector")]
    public class TouchSelector : MonoBehaviour
    {
        // mọi layer trừ Ignore Raycast
        private const int DefaultLayers = ~(1 << 2);

        [Tooltip("Để trống thì dùng Main Camera")]
        [SerializeField] private Camera _camera;
        [SerializeField] private LayerMask _layers = DefaultLayers;
        [Tooltip("Tắt: nhấc tay là bỏ chọn. Bật: giữ chọn tới khi chọn vật khác hoặc tap ra ngoài")]
        [SerializeField] private bool _keepSelected;

        private readonly List<TouchSelectable> _selected = new List<TouchSelectable>();

        // nghe event chạm
        private void OnEnable()
        {
            if (!_camera) _camera = Camera.main;
            TouchManager.Picking += OnPicking;
            TouchManager.OnFingerUp += OnFingerUp;
            TouchManager.OnFingerTap += OnFingerTap;
        }

        // ngừng nghe và bỏ chọn hết
        private void OnDisable()
        {
            TouchManager.Picking -= OnPicking;
            TouchManager.OnFingerUp -= OnFingerUp;
            TouchManager.OnFingerTap -= OnFingerTap;
            DeselectAll(null);
        }

        // chọn vật ngay lúc chạm xuống
        private void OnPicking(TouchFinger finger)
        {
            if (finger.StartedOverUI) return;
            var target = FindTarget(finger.Position);
            if (!target) return;

            if (_keepSelected) DeselectAll(target);
            finger.Target = target;
            if (!_selected.Contains(target)) _selected.Add(target);
            target.Select();
        }

        // nhấc ngón cuối cùng khỏi vật thì bỏ chọn
        private void OnFingerUp(TouchFinger finger)
        {
            if (_keepSelected || !finger.Target || IsHeldByOther(finger)) return;
            if (_selected.Remove(finger.Target)) finger.Target.Deselect();
        }

        // tap ra chỗ trống thì bỏ chọn hết
        private void OnFingerTap(TouchFinger finger)
        {
            if (_keepSelected && !finger.Target && !finger.StartedOverUI) DeselectAll(null);
        }

        // còn ngón khác giữ cùng vật không
        private static bool IsHeldByOther(TouchFinger finger)
        {
            var fingers = TouchManager.Fingers;
            for (int i = 0; i < fingers.Count; i++)
            {
                if (fingers[i] != finger && !fingers[i].IsUp && fingers[i].Target == finger.Target) return true;
            }
            return false;
        }

        // bỏ chọn mọi vật trừ một vật
        private void DeselectAll(TouchSelectable except)
        {
            for (int i = _selected.Count - 1; i >= 0; i--)
            {
                var item = _selected[i];
                if (item && item == except) continue;
                _selected.RemoveAt(i);
                if (item) item.Deselect();
            }
        }

        // vật gần camera nhất dưới điểm chạm, tính cả collider 3D và 2D
        private TouchSelectable FindTarget(Vector2 position)
        {
            if (!_camera) return null;
            Ray ray = _camera.ScreenPointToRay(position);
            Component hit = null;
            float distance = float.PositiveInfinity;
#if VTC_TOUCH_HAS_PHYSICS
            if (Physics.Raycast(ray, out var hit3D, float.PositiveInfinity, _layers))
            {
                hit = hit3D.collider;
                distance = hit3D.distance;
            }
#endif
#if VTC_TOUCH_HAS_PHYSICS2D
            var hit2D = Physics2D.GetRayIntersection(ray, float.PositiveInfinity, _layers);
            if (hit2D.collider && hit2D.distance < distance) hit = hit2D.collider;
#endif
            return hit ? hit.GetComponentInParent<TouchSelectable>() : null;
        }
    }
}
