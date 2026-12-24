using UnityEngine;

namespace Vtcong.Scroll
{
    // quy bốn hướng xếp về một trục: vị trí luôn là khoảng cách tính từ đầu danh sách
    internal readonly struct ScrollAxis
    {
        public readonly bool IsVertical;

        // 1 khi danh sách đi theo chiều dương của trục, -1 khi đi ngược
        public readonly float Sign;

        // đọc trục và chiều từ hướng xếp
        public ScrollAxis(ScrollDirection direction)
        {
            IsVertical = direction == ScrollDirection.TopToBottom || direction == ScrollDirection.BottomToTop;
            Sign = direction == ScrollDirection.BottomToTop || direction == ScrollDirection.LeftToRight ? 1f : -1f;
        }

        // lấy thành phần trên trục cuộn
        public float Main(Vector2 value) => IsVertical ? value.y : value.x;

        // lấy thành phần trên trục ngang
        public float Cross(Vector2 value) => IsVertical ? value.x : value.y;

        // ghép hai thành phần thành Vector2
        public Vector2 Make(float main, float cross) => IsVertical ? new Vector2(cross, main) : new Vector2(main, cross);

        // chiều dài của object trên trục cuộn
        public float SizeOf(RectTransform rect) => Main(rect.rect.size);

        // đổi pivot sang tỉ lệ tính từ mép đầu danh sách
        public float FromStart(Vector2 pivot) => Sign > 0f ? Main(pivot) : 1f - Main(pivot);

        // neo object vào mép đầu danh sách, trục còn lại giữ nguyên
        public void AnchorMain(RectTransform rect)
        {
            float edge = Sign > 0f ? 0f : 1f;
            rect.anchorMin = Make(edge, Cross(rect.anchorMin));
            rect.anchorMax = Make(edge, Cross(rect.anchorMax));
            rect.pivot = Make(edge, Cross(rect.pivot));
        }

        // neo object vào mép trái hoặc mép trên của trục ngang
        public void AnchorCross(RectTransform rect)
        {
            float edge = IsVertical ? 0f : 1f;
            rect.anchorMin = Make(Main(rect.anchorMin), edge);
            rect.anchorMax = Make(Main(rect.anchorMax), edge);
            rect.pivot = Make(Main(rect.pivot), edge);
        }

        // đặt chiều dài trên trục cuộn
        public void SetMainSize(RectTransform rect, float size) => rect.SetSizeWithCurrentAnchors(IsVertical ? RectTransform.Axis.Vertical : RectTransform.Axis.Horizontal, size);

        // đặt bề ngang
        public void SetCrossSize(RectTransform rect, float size) => rect.SetSizeWithCurrentAnchors(IsVertical ? RectTransform.Axis.Horizontal : RectTransform.Axis.Vertical, size);
    }
}
