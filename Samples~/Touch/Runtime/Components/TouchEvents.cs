using System;
using UnityEngine;
using UnityEngine.Events;

namespace Vtcong.TouchInput
{
    // nối tap, hold, swipe vào UnityEvent trong Inspector, không cần viết code
    [AddComponentMenu("VTC/Touch/Touch Events")]
    public class TouchEvents : MonoBehaviour
    {
        // tham số là vị trí chạm trên màn hình, riêng swipe là vector vuốt
        [Serializable]
        public class ScreenEvent : UnityEvent<Vector2> { }

        [Tooltip("Bỏ qua ngón bắt đầu chạm trên UI")]
        [SerializeField] private bool _ignoreOverUI = true;
        [Tooltip("0 là tap nào cũng nhận, 1 là tap đầu, 2 là double tap")]
        [SerializeField, Min(0)] private int _tapCount;
        [Tooltip("None là hướng nào cũng nhận")]
        [SerializeField] private SwipeDirection _swipeDirection = SwipeDirection.None;

        [SerializeField] private ScreenEvent _onDown = new ScreenEvent();
        [SerializeField] private ScreenEvent _onUp = new ScreenEvent();
        [SerializeField] private ScreenEvent _onTap = new ScreenEvent();
        [SerializeField] private ScreenEvent _onHold = new ScreenEvent();
        [SerializeField] private ScreenEvent _onSwipe = new ScreenEvent();
        [SerializeField, HideInInspector] private TouchSelectable _selectable;

        public ScreenEvent OnDown => _onDown;
        public ScreenEvent OnUp => _onUp;
        public ScreenEvent OnTap => _onTap;
        public ScreenEvent OnHold => _onHold;
        public ScreenEvent OnSwipe => _onSwipe;

        // tự nối với TouchSelectable cùng object, khi đó chỉ nhận ngón chạm vào vật
        private void OnValidate() => TryGetComponent(out _selectable);

        // nghe event chạm
        private void OnEnable()
        {
            TouchManager.OnFingerDown += HandleDown;
            TouchManager.OnFingerUp += HandleUp;
            TouchManager.OnFingerTap += HandleTap;
            TouchManager.OnFingerHold += HandleHold;
            TouchManager.OnFingerSwipe += HandleSwipe;
        }

        // ngừng nghe
        private void OnDisable()
        {
            TouchManager.OnFingerDown -= HandleDown;
            TouchManager.OnFingerUp -= HandleUp;
            TouchManager.OnFingerTap -= HandleTap;
            TouchManager.OnFingerHold -= HandleHold;
            TouchManager.OnFingerSwipe -= HandleSwipe;
        }

        // ngón này có thuộc về component không
        private bool IsValid(TouchFinger finger)
        {
            if (_ignoreOverUI && finger.StartedOverUI) return false;
            return !_selectable || finger.Target == _selectable;
        }

        // chạm xuống
        private void HandleDown(TouchFinger finger)
        {
            if (IsValid(finger)) _onDown.Invoke(finger.Position);
        }

        // nhấc lên
        private void HandleUp(TouchFinger finger)
        {
            if (IsValid(finger)) _onUp.Invoke(finger.Position);
        }

        // tap đúng số lần yêu cầu
        private void HandleTap(TouchFinger finger)
        {
            if (_tapCount > 0 && _tapCount != finger.TapCount) return;
            if (IsValid(finger)) _onTap.Invoke(finger.Position);
        }

        // giữ yên đủ lâu
        private void HandleHold(TouchFinger finger)
        {
            if (IsValid(finger)) _onHold.Invoke(finger.Position);
        }

        // vuốt đúng hướng yêu cầu
        private void HandleSwipe(TouchFinger finger)
        {
            if (_swipeDirection != SwipeDirection.None && _swipeDirection != finger.Swipe) return;
            if (IsValid(finger)) _onSwipe.Invoke(finger.TotalDelta);
        }
    }
}
