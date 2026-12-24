using UnityEditor;
using UnityEngine;

namespace Vtcong.Scroll.Editor
{
    // giai đoạn đang xem thử
    internal enum ScrollDemoMode { Open, Scroll, Insert, Remove, Press }

    // danh sách dọc nhỏ trong Inspector, dùng đúng công thức hiệu ứng của runtime
    internal sealed class ScrollAnimDemo
    {
        private const float ViewWidth = 300f;
        private const float ViewHeight = 340f;
        private const float ItemHeight = 62f;
        private const float ItemWidth = 250f;
        private const float Gap = 8f;
        private const float ScrollSpeed = 220f;
        private const float ScrollTime = 1.8f;
        private const float PressTime = 0.6f;
        private const float Tail = 0.3f;
        private const int Changed = 2;

        private static readonly Vector3[] Corners = new Vector3[4];

        private ScrollDemoMode _mode;
        private double _start;
        private bool _playing;

        // phát từ đầu
        public void Play(ScrollDemoMode mode)
        {
            _mode = mode;
            _start = EditorApplication.timeSinceStartup;
            _playing = true;
        }

        // dừng và trở về hình đứng yên
        public void Stop() => _playing = false;

        // đã phát hết giai đoạn chưa
        public bool IsFinished(ScrollAnimSettings settings) => !_playing || Elapsed > Length(settings) + Tail;

        private float Elapsed => (float)(EditorApplication.timeSinceStartup - _start);

        // thời lượng của giai đoạn đang phát
        private float Length(ScrollAnimSettings s)
        {
            switch (_mode)
            {
                case ScrollDemoMode.Open: return s.introStagger * s.introMaxSteps + s.intro.duration;
                case ScrollDemoMode.Scroll: return ScrollTime + s.enter.duration;
                case ScrollDemoMode.Insert: return Mathf.Max(s.insert.duration, s.moveDuration);
                case ScrollDemoMode.Remove: return s.remove.duration + s.moveDuration;
                case ScrollDemoMode.Press: return PressTime;
                default: throw new System.ArgumentOutOfRangeException(nameof(_mode), _mode, null);
            }
        }

        // vẽ một khung hình
        public void Draw(Rect area, ScrollAnimSettings settings)
        {
            EditorGUI.DrawRect(area, new Color(0f, 0f, 0f, 0.15f));
            float scale = Mathf.Min(area.width / ViewWidth, area.height / ViewHeight);
            var view = new Rect(0f, 0f, ViewWidth * scale, ViewHeight * scale) { center = area.center };
            EditorGUI.DrawRect(view, new Color(0.12f, 0.12f, 0.12f, 1f));

            float time = _playing ? Elapsed : float.MaxValue;
            float scrolled = _playing && _mode == ScrollDemoMode.Scroll ? Mathf.Min(time, ScrollTime) * ScrollSpeed : 0f;
            int count = Mathf.CeilToInt((ViewHeight + ScrollSpeed * ScrollTime) / (ItemHeight + Gap)) + 1;
            uint seed = 12345u;

            GUI.BeginClip(view);
            for (int i = 0; i < count; i++)
            {
                float top = Gap + i * (ItemHeight + Gap) - scrolled;
                var pose = MotionPose(settings, i, time, ref seed, out float shift);
                top += shift;
                if (top > ViewHeight || top + ItemHeight < 0f) continue;

                // tâm item so với tâm khung, trục y hướng lên như anchoredPosition
                var center = new Vector2(0f, ViewHeight * 0.5f - (top + ItemHeight * 0.5f));
                var position = ScrollPoseMath.Position(settings.position, settings.positionScale, settings.positionAlpha, settings.positionOffset,
                    center, new Vector2(ItemWidth, ItemHeight), new Vector2(ViewWidth, ViewHeight), true);

                DrawItem(top, ScrollPose.Combine(pose, position), scale, i);
            }

            GUI.EndClip();
        }

        // độ lệch theo giai đoạn đang phát, shift là khoảng khép chỗ tính từ trên xuống
        private ScrollPose MotionPose(ScrollAnimSettings s, int i, float time, ref uint seed, out float shift)
        {
            shift = 0f;
            if (!_playing) return ScrollPose.Identity;
            const float step = ItemHeight + Gap;

            switch (_mode)
            {
                case ScrollDemoMode.Open:
                {
                    int visible = Mathf.CeilToInt(ViewHeight / step);
                    int fromCenter = Mathf.RoundToInt(Mathf.Abs(ViewHeight * 0.5f - (Gap + i * step + ItemHeight * 0.5f)) / ItemHeight);
                    int order = ScrollPoseMath.IntroStep(s.introOrder, i, visible, i, 0, fromCenter, s.introMaxSteps, ref seed);
                    return Motion(s.intro, time - order * s.introStagger, false, i);
                }
                case ScrollDemoMode.Scroll:
                {
                    // thời điểm item ló vào từ mép dưới
                    float appear = (Gap + i * step - ViewHeight) / ScrollSpeed;
                    return appear > 0f ? Motion(s.enter, time - appear, false, i) : ScrollPose.Identity;
                }
                case ScrollDemoMode.Insert:
                {
                    if (i > Changed) shift = -step * (1f - Move(s, time));
                    return i == Changed ? Motion(s.insert, time, false, i) : ScrollPose.Identity;
                }
                case ScrollDemoMode.Remove:
                {
                    float after = time - (s.remove.effect == ItemEffect.None ? 0f : s.remove.duration);
                    if (i == Changed)
                    {
                        if (after < 0f) return Motion(s.remove, time, true, i);
                        var hidden = ScrollPose.Identity;
                        hidden.alpha = 0f;
                        return hidden;
                    }

                    if (i > Changed && after > 0f) shift = -step * Move(s, after);
                    return ScrollPose.Identity;
                }
                case ScrollDemoMode.Press:
                {
                    var pose = ScrollPose.Identity;
                    if (i != Changed || !s.pressFeedback) return pose;
                    float down = ScrollEasing.Evaluate(ScrollEase.OutQuad, time / 0.08f);
                    float up = ScrollEasing.Evaluate(ScrollEase.OutBack, (time - 0.35f) / 0.14f);
                    pose.scale *= Mathf.LerpUnclamped(Mathf.Lerp(1f, s.pressScale, down), 1f, up);
                    return pose;
                }
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(_mode), _mode, null);
            }
        }

        // tiến độ khép chỗ 0..1
        private static float Move(ScrollAnimSettings s, float time) => s.moveDuration <= 0f ? 1f : ScrollEasing.Evaluate(s.moveEase, time / s.moveDuration);

        // dáng của một chuyển động tại thời điểm đã trôi qua
        private static ScrollPose Motion(ItemMotion motion, float time, bool leaving, int index)
        {
            float progress = motion.duration <= 0f ? (time >= 0f ? 1f : 0f) : Mathf.Clamp01(time / motion.duration);
            return ScrollPoseMath.Item(motion.effect, motion.ease, motion.distance, progress, leaving, (index & 1) != 0, true);
        }

        // vẽ một item đã biến đổi bằng đa giác 4 đỉnh
        private static void DrawItem(float top, in ScrollPose pose, float scale, int index)
        {
            if (pose.alpha <= 0.01f) return;

            var center = new Vector2(ViewWidth * 0.5f + pose.offset.x, top + ItemHeight * 0.5f - pose.offset.y) * scale;
            float width = ItemWidth * Mathf.Max(0f, pose.scale.x) * Mathf.Abs(Mathf.Cos(pose.euler.y * Mathf.Deg2Rad)) * scale;
            float height = ItemHeight * Mathf.Max(0f, pose.scale.y) * Mathf.Abs(Mathf.Cos(pose.euler.x * Mathf.Deg2Rad)) * scale;
            var turn = Quaternion.Euler(0f, 0f, -pose.euler.z);
            var half = new Vector2(width, height) * 0.5f;

            Corners[0] = (Vector3)center + turn * new Vector3(-half.x, -half.y);
            Corners[1] = (Vector3)center + turn * new Vector3(half.x, -half.y);
            Corners[2] = (Vector3)center + turn * new Vector3(half.x, half.y);
            Corners[3] = (Vector3)center + turn * new Vector3(-half.x, half.y);

            var color = index % 2 == 0 ? new Color(0.27f, 0.45f, 0.72f) : new Color(0.32f, 0.55f, 0.8f);
            color.a = pose.alpha;
            var old = Handles.color;
            Handles.color = color;
            Handles.DrawAAConvexPolygon(Corners);
            Handles.color = old;
        }
    }
}
