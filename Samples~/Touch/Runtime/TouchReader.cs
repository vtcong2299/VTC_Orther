#if ENABLE_INPUT_SYSTEM && VTC_TOUCH_HAS_INPUT_SYSTEM
#define VTC_TOUCH_NEW_INPUT
#endif
using UnityEngine;
#if VTC_TOUCH_NEW_INPUT
using UnityEngine.InputSystem;
#endif

namespace Vtcong.TouchInput
{
    internal enum PointerState { Pressed, Ended, Canceled }

    // đọc cảm ứng và chuột từ Input System hoặc Input Manager cũ rồi báo cho TouchManager
    internal static class TouchReader
    {
        private const int MouseId = -1;
        private const int SimulatedId = -2;
        // khoảng cách ngón giả lập khi giữ Alt, tính theo cạnh ngắn màn hình
        private const float SimulatedGap = 0.15f;

        // đọc mọi con trỏ; đang có cảm ứng thì bỏ qua chuột, vì cảm ứng cũng sinh ra sự kiện chuột
        public static void Read(bool useMouse, bool simulate)
        {
            if (ReadTouches() || !useMouse) return;
            if (!TryReadMouse(out var position, out var state)) return;
            TouchManager.Report(MouseId, position, state);
            if (!simulate) return;

            ReadModifiers(out bool pinch, out bool drag);
            if (pinch) TouchManager.Report(SimulatedId, new Vector2(Screen.width, Screen.height) - position, state);
            else if (drag) TouchManager.Report(SimulatedId, position + Vector2.right * (Mathf.Min(Screen.width, Screen.height) * SimulatedGap), state);
        }

#if VTC_TOUCH_NEW_INPUT
        // id chạm gần nhất của từng ô, để không báo lại lần chạm đã kết thúc
        private static int[] _lastIds = new int[0];

        // báo mọi ngón đang chạm, trả về true nếu có
        private static bool ReadTouches()
        {
            var screen = Touchscreen.current;
            if (screen == null) return false;
            var touches = screen.touches;
            if (_lastIds.Length != touches.Count) _lastIds = new int[touches.Count];

            bool any = false;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                var phase = touch.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;

                int id = touch.touchId.ReadValue();
                bool isEnded = phase == UnityEngine.InputSystem.TouchPhase.Ended;
                bool isCanceled = phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                if ((isEnded || isCanceled) && id == _lastIds[i] && !TouchManager.IsTracking(id)) continue;

                _lastIds[i] = id;
                any = true;
                var state = isCanceled ? PointerState.Canceled : isEnded ? PointerState.Ended : PointerState.Pressed;
                TouchManager.Report(id, touch.position.ReadValue(), state);
            }
            return any;
        }

        // đọc chuột trái, trả về false khi không bấm
        private static bool TryReadMouse(out Vector2 position, out PointerState state)
        {
            position = default;
            state = PointerState.Pressed;
            var mouse = Mouse.current;
            if (mouse == null) return false;
            position = mouse.position.ReadValue();
            if (mouse.leftButton.isPressed) return true;
            state = PointerState.Ended;
            return mouse.leftButton.wasReleasedThisFrame;
        }

        // Ctrl giả lập pinch và xoay, Alt giả lập kéo hai ngón
        private static void ReadModifiers(out bool pinch, out bool drag)
        {
            var keyboard = Keyboard.current;
            pinch = keyboard != null && keyboard.ctrlKey.isPressed;
            drag = keyboard != null && keyboard.altKey.isPressed;
        }

        // số nấc lăn chuột và vị trí con trỏ
        public static float ReadScroll(out Vector2 position)
        {
            var mouse = Mouse.current;
            position = mouse != null ? mouse.position.ReadValue() : default;
            return mouse != null ? ToNotch(mouse.scroll.ReadValue().y) : 0f;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        // báo mọi ngón đang chạm, trả về true nếu có
        private static bool ReadTouches()
        {
            int count = Input.touchCount;
            for (int i = 0; i < count; i++)
            {
                Touch touch = Input.GetTouch(i);
                bool isEnded = touch.phase == TouchPhase.Ended;
                bool isCanceled = touch.phase == TouchPhase.Canceled;
                var state = isCanceled ? PointerState.Canceled : isEnded ? PointerState.Ended : PointerState.Pressed;
                TouchManager.Report(touch.fingerId, touch.position, state);
            }
            return count > 0;
        }

        // đọc chuột trái, trả về false khi không bấm
        private static bool TryReadMouse(out Vector2 position, out PointerState state)
        {
            position = Input.mousePosition;
            state = PointerState.Pressed;
            if (Input.GetMouseButton(0)) return true;
            state = PointerState.Ended;
            return Input.GetMouseButtonUp(0);
        }

        // Ctrl giả lập pinch và xoay, Alt giả lập kéo hai ngón
        private static void ReadModifiers(out bool pinch, out bool drag)
        {
            pinch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            drag = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        }

        // số nấc lăn chuột và vị trí con trỏ
        public static float ReadScroll(out Vector2 position)
        {
            position = Input.mousePosition;
            return ToNotch(Input.mouseScrollDelta.y);
        }
#else
        // project chỉ bật Input System nhưng chưa cài package thì không đọc được gì
        private static bool ReadTouches() => false;

        // không có nguồn chuột
        private static bool TryReadMouse(out Vector2 position, out PointerState state)
        {
            position = default;
            state = PointerState.Ended;
            return false;
        }

        // không có bàn phím
        private static void ReadModifiers(out bool pinch, out bool drag)
        {
            pinch = false;
            drag = false;
        }

        // không có con lăn
        public static float ReadScroll(out Vector2 position)
        {
            position = default;
            return 0f;
        }
#endif

        // mỗi phiên bản Unity trả độ lớn khác nhau (1 hoặc 120) nên chỉ lấy chiều lăn
        private static float ToNotch(float value) => Mathf.Approximately(value, 0f) ? 0f : Mathf.Sign(value);
    }
}
