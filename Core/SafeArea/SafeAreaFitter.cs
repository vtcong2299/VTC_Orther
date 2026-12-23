using System;
using UnityEngine;
using UnityEngine.UI;
using Application = UnityEngine.Device.Application;
using Screen = UnityEngine.Device.Screen;

namespace Vtcong.Extensions
{
    [Flags]
    public enum SafeEdges
    {
        None = 0,
        Top = 1,
        Bottom = 2,
        Left = 4,
        Right = 8,
        All = Top | Bottom | Left | Right
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("VTC/Safe Area Fitter")]
    public class SafeAreaFitter : MonoBehaviour
    {
        // lúc đang xoay, safe area có thể còn là của hướng cũ: chặn lề dưới nửa màn hình để UI không bị lật ngược
        private const float MaxInset = 0.45f;

        [Tooltip("Các cạnh cần né khi màn hình dọc")]
        [SerializeField] private SafeEdges _portraitEdges = SafeEdges.All;
        [Tooltip("Các cạnh cần né khi màn hình ngang")]
        [SerializeField] private SafeEdges _landscapeEdges = SafeEdges.All;
        [Tooltip("Màn ngang: lề trái và phải bằng nhau (lấy bên lớn hơn), UI luôn ở giữa và không nhảy khi lật máy 180 độ")]
        [SerializeField] private bool _balanceLandscape;
        [SerializeField, HideInInspector] private RectTransform _rect;

        [NonSerialized] private Rect _lastSafe;
        [NonSerialized] private Vector2Int _lastScreen;
        [NonSerialized] private ScreenOrientation _lastOrientation;

#if UNITY_EDITOR
        // gán ref, chỉnh Inspector lúc Play thì tính lại
        void OnValidate()
        {
            if (!_rect) _rect = transform as RectTransform;
            _lastScreen = Vector2Int.zero;
        }

        // cảnh báo khi gắn sai chỗ, chỉ trong Editor
        void Start()
        {
            if (TryGetComponent(out ILayoutController _))
                Debug.LogWarning($"[SafeAreaFitter] {name}: không gắn chung với Layout Group, Content Size Fitter hay Aspect Ratio Fitter. Chuyển chúng sang object con.", this);

            var parent = transform.parent as RectTransform;
            var canvas = GetComponentInParent<Canvas>();
            if (!parent || !canvas) return;
            if (parent.TryGetComponent(out ILayoutGroup _))
                Debug.LogWarning($"[SafeAreaFitter] {name}: object cha {parent.name} có Layout Group nên sẽ ghi đè vị trí. Đặt ra ngoài Layout Group.", this);

            var full = ((RectTransform)canvas.rootCanvas.transform).rect.size;
            var size = parent.rect.size;
            if (Mathf.Abs(size.x - full.x) > 1f || Mathf.Abs(size.y - full.y) > 1f)
                Debug.LogWarning($"[SafeAreaFitter] {name}: object cha {parent.name} ({size.x:0} x {size.y:0}) không phủ kín Canvas ({full.x:0} x {full.y:0}) nên lề sẽ sai.", this);
        }
#endif

        // áp ngay khi bật, rồi theo dõi trước mỗi lần Canvas vẽ
        void OnEnable()
        {
            if (!_rect) _rect = (RectTransform)transform;
            _lastScreen = Vector2Int.zero;
            Canvas.preWillRenderCanvases += Refresh;
            Refresh();
        }

        // ngừng theo dõi
        void OnDisable() => Canvas.preWillRenderCanvases -= Refresh;

        // chỉ tính lại khi xoay, lật 180 độ hoặc đổi kích thước màn hình
        void Refresh()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            var orientation = Screen.orientation;
            if (screen == _lastScreen && safe == _lastSafe && orientation == _lastOrientation) return;
            if (screen.x <= 0 || screen.y <= 0 || safe.width <= 0f || safe.height <= 0f) return;
            _lastScreen = screen;
            _lastSafe = safe;
            _lastOrientation = orientation;

            var landscape = screen.x > screen.y;
            var edges = landscape ? _landscapeEdges : _portraitEdges;
            var left = Inset(edges, SafeEdges.Left, safe.xMin / screen.x);
            var right = Inset(edges, SafeEdges.Right, 1f - safe.xMax / screen.x);
            var bottom = Inset(edges, SafeEdges.Bottom, safe.yMin / screen.y);
            var top = Inset(edges, SafeEdges.Top, 1f - safe.yMax / screen.y);
            if (landscape && _balanceLandscape) left = right = Mathf.Max(left, right);
#if VTC_SAFEAREA_NOTCH_SIDE
            // iOS báo hai lề ngang bằng nhau dù tai thỏ chỉ ở một bên: bỏ lề bên không có tai thỏ
            else if (landscape && Application.platform == RuntimePlatform.IPhonePlayer)
            {
                if (orientation == ScreenOrientation.LandscapeLeft) right = 0f;
                else if (orientation == ScreenOrientation.LandscapeRight) left = 0f;
            }
#endif

            _rect.anchorMin = new Vector2(left, bottom);
            _rect.anchorMax = new Vector2(1f - right, 1f - top);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        // lề của một cạnh theo tỉ lệ màn hình, 0 nếu không cần né
        static float Inset(SafeEdges edges, SafeEdges edge, float value) => (edges & edge) != 0 ? Mathf.Clamp(value, 0f, MaxInset) : 0f;
    }
}
