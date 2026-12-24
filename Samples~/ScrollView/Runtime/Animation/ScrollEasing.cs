using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // tính đường cong chuyển động, Back và Elastic có thể vượt ngoài đoạn 0 tới 1
    internal static class ScrollEasing
    {
        const float BackPower = 1.70158f;

        // đổi tiến độ thời gian 0..1 sang tiến độ chuyển động
        internal static float Evaluate(ScrollEase ease, float t)
        {
            // hai đầu luôn đúng tuyệt đối, kể cả khi t là NaN
            if (!(t > 0f)) return 0f;
            if (t >= 1f) return 1f;

            float r = 1f - t;
            switch (ease)
            {
                case ScrollEase.Linear: return t;
                case ScrollEase.InQuad: return t * t;
                case ScrollEase.OutQuad: return 1f - r * r;
                case ScrollEase.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - 2f * r * r;
                case ScrollEase.InCubic: return t * t * t;
                case ScrollEase.OutCubic: return 1f - r * r * r;
                case ScrollEase.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - 4f * r * r * r;
                case ScrollEase.OutQuint: return 1f - r * r * r * r * r;
                case ScrollEase.OutBack: return 1f - r * r * ((BackPower + 1f) * r - BackPower);
                case ScrollEase.InBack: return t * t * ((BackPower + 1f) * t - BackPower);
                case ScrollEase.OutElastic: return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
                case ScrollEase.OutBounce: return Bounce(t);
                default: throw new ArgumentOutOfRangeException(nameof(ease), ease, null);
            }
        }

        // rơi xuống rồi nảy ba lần, mỗi lần thấp hơn
        static float Bounce(float t)
        {
            const float n = 7.5625f;
            const float d = 2.75f;
            if (t < 1f / d) return n * t * t;
            if (t < 2f / d)
            {
                t -= 1.5f / d;
                return n * t * t + 0.75f;
            }
            if (t < 2.5f / d)
            {
                t -= 2.25f / d;
                return n * t * t + 0.9375f;
            }
            t -= 2.625f / d;
            return n * t * t + 0.984375f;
        }
    }
}
