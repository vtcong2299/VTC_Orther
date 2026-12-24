using UnityEngine;

namespace Vtcong.Scroll
{
    // cuộn mượt tới đích, đích được phép dời trong lúc chạy
    internal sealed class ScrollTween
    {
        private const float MinLeft = 0.02f;

        private float _duration;
        private float _elapsed;
        private float _progress;
        private ScrollEase _ease;
        private Vector2 _span;

        public bool IsRunning { get; private set; }

        // item đích và cách căn
        public int Target;
        public ScrollAlign Align;

        // bắt đầu cuộn trong số giây cho trước
        public void Start(int target, ScrollAlign align, float duration, ScrollEase ease)
        {
            Target = target;
            Align = align;
            _duration = duration;
            _ease = ease;
            _elapsed = 0f;
            _progress = 0f;
            _span = Vector2.zero;
            IsRunning = true;
        }

        // dừng tại chỗ
        public void Stop() => IsRunning = false;

        // vị trí ở frame này, tính theo quãng còn lại nên không giật khi đích dời
        public Vector2 Step(Vector2 current, Vector2 target, float deltaTime)
        {
            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                IsRunning = false;
                return target;
            }

            // gần tới đích thì giữ quãng cũ, chia cho số quá nhỏ sẽ văng (kiểu nảy còn đi quá đích)
            float left = 1f - _progress;
            if (Mathf.Abs(left) > MinLeft)
            {
                _span = (target - current) / left;
            }
            _progress = ScrollEasing.Evaluate(_ease, _elapsed / _duration);
            return target - _span * (1f - _progress);
        }
    }
}
