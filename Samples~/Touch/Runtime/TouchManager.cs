using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Vtcong.TouchInput
{
    // đọc cảm ứng mỗi frame, phân loại tap, hold, swipe và bắn event; tự tạo khi scene chưa có
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Manager")]
    public class TouchManager : MonoBehaviour
    {
        private const float DefaultDpi = 200f;

        [Header("Số ngón")]
        [Tooltip("Số ngón tối đa cho cả game, ngón chạm sau bị bỏ qua tới khi nhấc lên. 0 là không giới hạn")]
        [SerializeField, Min(0)] private int _maxFingers;

        [Header("Tap")]
        [Tooltip("Chạm rồi nhấc trong khoảng này (giây) thì tính là tap")]
        [SerializeField, Min(0.05f)] private float _tapTime = 0.3f;
        [Tooltip("Ngón đi xa hơn mức này thì không còn là tap hay hold. Pixel ở màn hình 200 DPI")]
        [SerializeField, Min(0f)] private float _tapMaxMove = 25f;
        [Tooltip("Tap lần nữa trong khoảng này (giây) thì tính là double tap")]
        [SerializeField, Min(0f)] private float _doubleTapTime = 0.3f;

        [Header("Hold")]
        [Tooltip("Giữ yên ngón tay lâu chừng này (giây) thì bắn OnFingerHold")]
        [SerializeField, Min(0.05f)] private float _holdTime = 0.5f;

        [Header("Swipe")]
        [Tooltip("Vuốt rồi nhấc trong khoảng này (giây) thì tính là swipe")]
        [SerializeField, Min(0.05f)] private float _swipeTime = 0.5f;
        [Tooltip("Quãng vuốt tối thiểu. Pixel ở màn hình 200 DPI")]
        [SerializeField, Min(1f)] private float _swipeDistance = 80f;

        [Header("Chuột")]
        [Tooltip("Coi chuột trái là một ngón tay")]
        [SerializeField] private bool _useMouse = true;
        [Tooltip("Giữ Ctrl + kéo chuột: pinch và xoay. Giữ Alt + kéo chuột: kéo hai ngón")]
        [SerializeField] private bool _simulateTwoFingers = true;

        // chạm xuống
        public static event Action<TouchFinger> OnFingerDown;
        // mỗi frame ngón còn chạm, gồm cả frame chạm xuống và frame nhấc lên
        public static event Action<TouchFinger> OnFingerUpdate;
        // nhấc lên, bắn trước OnFingerTap và OnFingerSwipe
        public static event Action<TouchFinger> OnFingerUp;
        // tap, xem TapCount để biết đơn hay đôi
        public static event Action<TouchFinger> OnFingerTap;
        // vuốt nhanh, xem Swipe để biết hướng
        public static event Action<TouchFinger> OnFingerSwipe;
        // giữ yên đủ lâu, bắn một lần cho mỗi lần chạm
        public static event Action<TouchFinger> OnFingerHold;
        // mỗi frame có ít nhất một ngón, dùng cùng TouchGesture để tính pinch, xoay
        public static event Action<IReadOnlyList<TouchFinger>> OnGesture;

        // chạy trước OnFingerDown để ngón đã biết mình giữ vật nào
        internal static event Action<TouchFinger> Picking;

        private static readonly List<TouchFinger> ActiveFingers = new List<TouchFinger>();
        // ngón vượt giới hạn, bỏ qua tới khi nhấc để không bị tính là chạm mới khi có chỗ trống
        private static readonly List<int> IgnoredIds = new List<int>();
        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();
        private static TouchManager _instance;
        private static PointerEventData _pointer;
        private static EventSystem _pointerSystem;
        private static int _pressedCount;
        // chờ nhấc hết tay sau khi khoá input, để ngón đang giữ không bị tính là chạm mới
        private static bool _waitRelease;
        private static float _lastTapTime;
        private static Vector2 _lastTapPosition;
        private static int _lastTapCount;

        // tắt khi mở popup, cutscene: mọi ngón bị ngắt, bật lại thì phải chạm mới
        public static bool InputEnabled { get; set; } = true;
        public static IReadOnlyList<TouchFinger> Fingers => ActiveFingers;
        // nhân với pixel để quy về màn hình 200 DPI
        public static float DpiScale => Screen.dpi > 0f ? DefaultDpi / Screen.dpi : 1f;
        // số nấc lăn chuột trong frame, bằng 0 khi con trỏ nằm trên UI
        public static float Scroll { get; private set; }
        public static Vector2 ScrollPosition { get; private set; }

        // xoá dữ liệu tĩnh của lần Play trước, phòng khi project tắt Domain Reload
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnFingerDown = null;
            OnFingerUpdate = null;
            OnFingerUp = null;
            OnFingerTap = null;
            OnFingerSwipe = null;
            OnFingerHold = null;
            OnGesture = null;
            Picking = null;
            ActiveFingers.Clear();
            IgnoredIds.Clear();
            _instance = null;
            _pointer = null;
            _pointerSystem = null;
            _waitRelease = false;
            _lastTapCount = 0;
            InputEnabled = true;
            Scroll = 0f;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // scene không đặt sẵn TouchManager thì tạo một cái dùng thông số mặc định
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_instance) return;
            DontDestroyOnLoad(new GameObject(nameof(TouchManager), typeof(TouchManager)));
        }

        // cái mới bật thay cái cũ, để scene có thông số riêng thì dùng thông số đó
        private void OnEnable()
        {
            if (_instance && _instance != this) Destroy(_instance);
            _instance = this;
        }

        // ngắt mọi ngón khi không còn ai đọc input
        private void OnDisable()
        {
            if (_instance != this) return;
            _instance = null;
            Scroll = 0f;
            for (int i = 0; i < ActiveFingers.Count; i++)
            {
                var finger = ActiveFingers[i];
                if (finger.IsUp) continue;
                finger.IsCanceled = true;
                finger.IsUp = true;
                OnFingerUp?.Invoke(finger);
            }
            ActiveFingers.Clear();
            _waitRelease = true;
        }

        // rời app thì ngắt mọi ngón, vì lúc quay lại không biết ngón nào đã nhấc
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) _waitRelease = true;
        }

        // đọc input rồi bắn event theo thứ tự chạm, giữ, nhấc
        private void Update()
        {
            if (_instance != this) return;
            for (int i = ActiveFingers.Count - 1; i >= 0; i--)
            {
                if (ActiveFingers[i].IsUp) ActiveFingers.RemoveAt(i);
                else ActiveFingers[i].NextFrame();
            }

            if (!InputEnabled) _waitRelease = true;
            _pressedCount = 0;
            TouchReader.Read(_useMouse, _simulateTwoFingers);
            ReadScroll();
            UpdateFingerStates();
            if (_pressedCount == 0)
            {
                IgnoredIds.Clear();
                if (InputEnabled) _waitRelease = false;
            }

            for (int i = 0; i < ActiveFingers.Count; i++) RaiseEvents(ActiveFingers[i]);
            if (ActiveFingers.Count > 0) OnGesture?.Invoke(ActiveFingers);
        }

        // nhận một con trỏ từ TouchReader
        internal static void Report(int id, Vector2 position, PointerState state)
        {
            if (state == PointerState.Pressed) _pressedCount++;
            if (_waitRelease) return;

            var finger = Find(id);
            if (finger != null)
            {
                finger.Position = position;
                finger.Seen = state == PointerState.Pressed;
                finger.IsCanceled = state == PointerState.Canceled;
                return;
            }

            if (IgnoredIds.Contains(id))
            {
                if (state != PointerState.Pressed) IgnoredIds.Remove(id);
                return;
            }
            if (IsFull())
            {
                if (state == PointerState.Pressed) IgnoredIds.Add(id);
                return;
            }

            // chạm và nhấc trong cùng một frame: frame này là chạm xuống, frame sau mới nhấc
            if (state != PointerState.Canceled) ActiveFingers.Add(new TouchFinger(id, position));
        }

        // đã đủ số ngón cho phép chưa
        private static bool IsFull() => _instance._maxFingers > 0 && ActiveFingers.Count >= _instance._maxFingers;

        // ngón này có đang được theo dõi không
        internal static bool IsTracking(int id) => Find(id) != null;

        // tìm ngón theo id
        private static TouchFinger Find(int id)
        {
            for (int i = 0; i < ActiveFingers.Count; i++)
            {
                if (ActiveFingers[i].Id == id) return ActiveFingers[i];
            }
            return null;
        }

        // con lăn trên UI để cho ScrollRect, không tính cho game
        private static void ReadScroll()
        {
            float scroll = TouchReader.ReadScroll(out var position);
            ScrollPosition = position;
            Scroll = InputEnabled && scroll != 0f && !IsOverUI(position) ? scroll : 0f;
        }

        // đánh dấu ngón vừa nhấc, đã di chuyển, chạm cùng ngón khác
        private void UpdateFingerStates()
        {
            bool isMulti = ActiveFingers.Count > 1;
            for (int i = 0; i < ActiveFingers.Count; i++)
            {
                var finger = ActiveFingers[i];
                if (_waitRelease) finger.IsCanceled = true;
                if (!finger.Seen || _waitRelease) finger.IsUp = true;
                if (isMulti) finger.WasMultiTouch = true;
                finger.CheckMoved(_tapMaxMove);
            }
        }

        // bắn event của một ngón trong frame này
        private void RaiseEvents(TouchFinger finger)
        {
            if (finger.IsDown)
            {
                Picking?.Invoke(finger);
                OnFingerDown?.Invoke(finger);
            }
            OnFingerUpdate?.Invoke(finger);

            if (!finger.IsUp)
            {
                if (finger.HasHeld || finger.HasMoved || finger.Age < _holdTime) return;
                finger.HasHeld = true;
                OnFingerHold?.Invoke(finger);
                return;
            }

            bool isTap = IsTap(finger);
            if (isTap) CountTap(finger);
            else if (IsSwipe(finger)) finger.Swipe = GetDirection(finger.TotalDelta);

            OnFingerUp?.Invoke(finger);
            if (isTap) OnFingerTap?.Invoke(finger);
            else if (finger.Swipe != SwipeDirection.None) OnFingerSwipe?.Invoke(finger);
        }

        // chạm ngắn, gần như không di chuyển
        private bool IsTap(TouchFinger finger) => !finger.IsCanceled && !finger.HasMoved && !finger.HasHeld && finger.Age <= _tapTime;

        // vuốt nhanh và đủ xa bằng một ngón
        private bool IsSwipe(TouchFinger finger)
        {
            if (finger.IsCanceled || finger.WasMultiTouch || finger.Age > _swipeTime) return false;
            return finger.TotalDelta.magnitude * DpiScale >= _swipeDistance;
        }

        // cộng dồn khi tap liên tiếp gần cùng một chỗ
        private void CountTap(TouchFinger finger)
        {
            bool isNear = (finger.Position - _lastTapPosition).magnitude * DpiScale <= _tapMaxMove * 3f;
            bool isChained = _lastTapCount > 0 && isNear && finger.StartTime - _lastTapTime <= _doubleTapTime;
            _lastTapCount = isChained ? _lastTapCount + 1 : 1;
            _lastTapTime = Time.unscaledTime;
            _lastTapPosition = finger.Position;
            finger.TapCount = _lastTapCount;
        }

        // quy hướng vuốt về 4 hướng
        private static SwipeDirection GetDirection(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y)) return delta.x > 0f ? SwipeDirection.Right : SwipeDirection.Left;
            return delta.y > 0f ? SwipeDirection.Up : SwipeDirection.Down;
        }

        // điểm trên màn hình có nằm trên UI nhận raycast không
        public static bool IsOverUI(Vector2 position)
        {
            var system = EventSystem.current;
            if (!system) return false;
            if (_pointer == null || _pointerSystem != system)
            {
                _pointerSystem = system;
                _pointer = new PointerEventData(system);
            }

            _pointer.position = position;
            system.RaycastAll(_pointer, UiHits);
            bool isOver = false;
            for (int i = 0; i < UiHits.Count && !isOver; i++)
            {
                // PhysicsRaycaster trả về vật 3D, không phải UI
                isOver = UiHits[i].module is GraphicRaycaster;
            }
            UiHits.Clear();
            return isOver;
        }
    }
}
