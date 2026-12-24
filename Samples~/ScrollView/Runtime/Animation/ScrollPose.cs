using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // độ lệch so với trạng thái gốc của một node, các kênh hiệu ứng gộp vào nhau bằng Combine
    internal struct ScrollPose
    {
        public Vector2 offset;
        public Vector2 scale;
        public Vector3 euler;
        public float alpha;

        internal static ScrollPose Identity => new ScrollPose { scale = Vector2.one, alpha = 1f };

        internal bool IsStill => offset == Vector2.zero && scale == Vector2.one && euler == Vector3.zero;

        // gộp hai độ lệch: cộng vị trí và góc, nhân scale và alpha
        internal static ScrollPose Combine(in ScrollPose a, in ScrollPose b)
        {
            ScrollPose result;
            result.offset = a.offset + b.offset;
            result.scale = new Vector2(a.scale.x * b.scale.x, a.scale.y * b.scale.y);
            result.euler = a.euler + b.euler;
            result.alpha = a.alpha * b.alpha;
            return result;
        }

        // so sánh phần vị trí, scale, góc; phải bằng tuyệt đối mới coi là giống
        internal static bool SameTransform(in ScrollPose a, in ScrollPose b)
        {
            return a.offset.Equals(b.offset) && a.scale.Equals(b.scale) && a.euler.Equals(b.euler);
        }
    }

    // công thức của từng kiểu hiệu ứng, chỉ tính toán, không chạm vào object nào
    internal static class ScrollPoseMath
    {
        const float WheelRadian = 1.2f;

        // dáng của item khi hiện ra (leaving = false) hoặc biến mất, k là tiến độ thời gian 0..1
        internal static ScrollPose Item(ItemEffect effect, ScrollEase ease, float distance, float k, bool leaving, bool odd, bool vertical)
        {
            ScrollPose pose = ScrollPose.Identity;
            float e = ScrollEasing.Evaluate(ease, k);
            // away: 0 là đúng chỗ, 1 là lệch hết cỡ
            float away = leaving ? e : 1f - e;
            float slide = leaving ? distance * away : -distance * away;
            // mờ có nhịp riêng để đường cong vượt đà không làm nháy
            float soft = leaving ? 1f - k : ScrollEasing.Evaluate(ScrollEase.OutCubic, k);
            float quick = leaving ? 1f - k * k : Mathf.Clamp01(k / 0.5f);

            switch (effect)
            {
                case ItemEffect.None:
                    return pose;
                case ItemEffect.Fade:
                    pose.alpha = soft;
                    break;
                case ItemEffect.SlideUp:
                    pose.offset = new Vector2(0f, slide);
                    pose.alpha = soft;
                    break;
                case ItemEffect.SlideDown:
                    pose.offset = new Vector2(0f, -slide);
                    pose.alpha = soft;
                    break;
                case ItemEffect.SlideLeft:
                    pose.offset = new Vector2(-slide, 0f);
                    pose.alpha = soft;
                    break;
                case ItemEffect.SlideRight:
                    pose.offset = new Vector2(slide, 0f);
                    pose.alpha = soft;
                    break;
                case ItemEffect.SlideAlternate:
                    pose.offset = new Vector2(odd ? slide : -slide, 0f);
                    pose.alpha = soft;
                    break;
                case ItemEffect.Scale:
                    pose.scale = Vector2.one * (1f - 0.2f * away);
                    pose.alpha = soft;
                    break;
                case ItemEffect.Pop:
                    pose.scale = Vector2.one * (1f - (leaving ? 0.8f : 0.55f) * away);
                    pose.alpha = quick;
                    break;
                case ItemEffect.Zoom:
                    pose.scale = Vector2.one * (1f + 0.35f * away);
                    pose.alpha = soft;
                    break;
                case ItemEffect.FlipX:
                    pose.euler = new Vector3(90f * away, 0f, 0f);
                    pose.alpha = quick;
                    break;
                case ItemEffect.FlipY:
                    pose.euler = new Vector3(0f, 90f * away, 0f);
                    pose.alpha = quick;
                    break;
                case ItemEffect.Rotate:
                    pose.euler = new Vector3(0f, 0f, (leaving ? 15f : -15f) * away);
                    pose.scale = Vector2.one * (1f - 0.15f * away);
                    pose.alpha = soft;
                    break;
                case ItemEffect.Drop:
                    // vào: rơi từ trên xuống, to hơn một chút; ra: rơi tiếp và nghiêng đi
                    pose.offset = new Vector2(0f, leaving ? -distance * away : distance * away);
                    pose.scale = Vector2.one * (leaving ? 1f : 1f + 0.12f * away);
                    pose.euler = new Vector3(0f, 0f, leaving ? (odd ? -10f : 10f) * away : 0f);
                    pose.alpha = quick;
                    break;
                case ItemEffect.Fold:
                    float fold = 1f - 0.95f * away;
                    pose.scale = vertical ? new Vector2(1f, fold) : new Vector2(fold, 1f);
                    pose.alpha = quick;
                    break;
                case ItemEffect.Jelly:
                    pose.scale = new Vector2(1f + 0.35f * away, 1f - 0.5f * away);
                    pose.alpha = quick;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(effect), effect, null);
            }

            pose.alpha = Mathf.Clamp01(pose.alpha);
            return pose;
        }

        // dáng của item theo vị trí: center là tâm item so với tâm khung nhìn, đơn vị px
        internal static ScrollPose Position(PositionEffect effect, float minScale, float minAlpha, float shift, Vector2 center, Vector2 size, Vector2 view, bool vertical)
        {
            ScrollPose pose = ScrollPose.Identity;
            float half = (vertical ? view.y : view.x) * 0.5f;
            if (effect == PositionEffect.None || half <= 0f) return pose;

            float main = vertical ? center.y : center.x;
            float d = main / half;
            float near = Mathf.Clamp(d, -1f, 1f);
            float far = Mathf.Abs(near);
            // cho phép đi quá mép một đoạn để item ở mép vẫn trôi liền mạch
            float wide = Mathf.Clamp(d, -1.5f, 1.5f);
            Vector2 mainAxis = vertical ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            Vector2 crossAxis = vertical ? new Vector2(1f, 0f) : new Vector2(0f, -1f);

            switch (effect)
            {
                case PositionEffect.CenterScale:
                    pose.scale = Vector2.one * Mathf.Lerp(1f, minScale, far);
                    pose.alpha = Mathf.Lerp(1f, minAlpha, far * far);
                    break;
                case PositionEffect.EdgeFade:
                    pose.alpha = Mathf.Lerp(minAlpha, 1f, VisiblePart(main, vertical ? size.y : size.x, half));
                    break;
                case PositionEffect.EdgeScale:
                    float seen = VisiblePart(main, vertical ? size.y : size.x, half);
                    pose.scale = Vector2.one * Mathf.Lerp(minScale, 1f, seen);
                    pose.alpha = Mathf.Lerp(minAlpha, 1f, seen);
                    break;
                case PositionEffect.Carousel:
                    pose.scale = Vector2.one * Mathf.Lerp(1f, minScale, far);
                    pose.alpha = Mathf.Lerp(1f, minAlpha, far * far);
                    pose.offset = mainAxis * (-wide * shift);
                    pose.euler = vertical ? new Vector3(45f * near, 0f, 0f) : new Vector3(0f, 45f * near, 0f);
                    break;
                case PositionEffect.Wheel:
                    // cuộn thẳng thành cung tròn: item càng xa tâm càng dẹt và bị kéo vào trong
                    float angle = Mathf.Clamp(d * WheelRadian, -Mathf.PI * 0.5f, Mathf.PI * 0.5f);
                    float flat = Mathf.Max(0f, Mathf.Cos(angle));
                    float cross = Mathf.Lerp(minScale, 1f, flat);
                    pose.offset = mainAxis * (half / WheelRadian * Mathf.Sin(angle) - main);
                    pose.scale = vertical ? new Vector2(cross, flat) : new Vector2(flat, cross);
                    pose.alpha = Mathf.Lerp(minAlpha, 1f, flat);
                    break;
                case PositionEffect.Curve:
                    pose.scale = Vector2.one * Mathf.Lerp(1f, minScale, far);
                    pose.alpha = Mathf.Lerp(1f, minAlpha, far * far);
                    pose.offset = crossAxis * (shift * wide * wide);
                    break;
                case PositionEffect.Parallax:
                    pose.offset = mainAxis * (-wide * shift);
                    break;
                case PositionEffect.Wave:
                    pose.offset = crossAxis * (shift * Mathf.Sin(d * Mathf.PI));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(effect), effect, null);
            }

            pose.alpha = Mathf.Clamp01(pose.alpha);
            return pose;
        }

        // phần item nằm trong khung nhìn, 1 là thấy hết (item dài hơn khung thì tính theo khung)
        static float VisiblePart(float main, float size, float half)
        {
            float full = Mathf.Min(size, half * 2f);
            if (full <= 0f) return 1f;
            float inside = Mathf.Min(main + size * 0.5f, half) - Mathf.Max(main - size * 0.5f, -half);
            return Mathf.Clamp01(inside / full);
        }

        // bậc trễ của một item khi mở danh sách; k là thứ tự item, count là tổng số item đang thấy
        internal static int IntroStep(IntroOrder order, int k, int count, int line, int lane, int fromCenter, int maxSteps, ref uint seed)
        {
            int limit = Mathf.Max(1, maxSteps);
            int step;
            switch (order)
            {
                case IntroOrder.AllTogether:
                    step = 0;
                    break;
                case IntroOrder.OneByOne:
                    step = k;
                    break;
                case IntroOrder.Reverse:
                    step = count - 1 - k;
                    break;
                case IntroOrder.FromCenter:
                    step = fromCenter;
                    break;
                case IntroOrder.Diagonal:
                    step = line + lane;
                    break;
                case IntroOrder.LineByLine:
                    step = line;
                    break;
                case IntroOrder.Random:
                    // xorshift: đủ ngẫu nhiên và không cấp phát
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    step = (int)(seed % (uint)Mathf.Clamp(count, 1, limit));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(order), order, null);
            }
            return Mathf.Clamp(step, 0, limit);
        }
    }
}
