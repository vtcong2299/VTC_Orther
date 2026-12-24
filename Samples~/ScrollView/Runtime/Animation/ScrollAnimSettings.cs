using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // đường cong chuyển động
    public enum ScrollEase { Linear = 0, InQuad, OutQuad, InOutQuad, InCubic, OutCubic, InOutCubic, OutQuint, OutBack, OutElastic, OutBounce, InBack }

    // kiểu xuất hiện hoặc biến mất của item
    public enum ItemEffect { None = 0, Fade, SlideUp, SlideDown, SlideLeft, SlideRight, Scale, Pop, FlipX, FlipY, Rotate, Drop, Zoom, SlideAlternate, Fold, Jelly }

    // thứ tự chạy khi mở danh sách
    public enum IntroOrder { AllTogether = 0, OneByOne, Reverse, FromCenter, Diagonal, Random, LineByLine }

    // hiệu ứng theo vị trí của item trong khung nhìn
    public enum PositionEffect { None = 0, CenterScale, EdgeFade, Carousel, Wheel, Curve, Parallax, EdgeScale, Wave }

    // một chuyển động: kiểu, thời lượng (giây), đường cong, quãng dịch (px)
    [Serializable]
    public class ItemMotion
    {
        public ItemEffect effect;
        [Min(0)] public float duration;
        public ScrollEase ease;
        [Min(0)] public float distance;

        // cần cho Unity serialize
        public ItemMotion()
        {
        }

        // tạo chuyển động với giá trị cho trước
        public ItemMotion(ItemEffect effect, float duration, ScrollEase ease, float distance)
        {
            this.effect = effect;
            this.duration = duration;
            this.ease = ease;
            this.distance = distance;
        }
    }

    // toàn bộ lựa chọn animation của một danh sách
    [Serializable]
    public class ScrollAnimSettings
    {
        public bool enabled = false;

        // mở danh sách
        public ItemMotion intro = new ItemMotion(ItemEffect.SlideUp, 0.22f, ScrollEase.OutCubic, 18f);
        public IntroOrder introOrder = IntroOrder.OneByOne;
        [Min(0)] public float introStagger = 0.035f;
        [Min(1)] public int introMaxSteps = 8;

        // item mới vào khung khi cuộn
        public ItemMotion enter = new ItemMotion(ItemEffect.None, 0.15f, ScrollEase.OutQuad, 12f);

        // chèn, xóa và khép chỗ
        public ItemMotion insert = new ItemMotion(ItemEffect.SlideUp, 0.22f, ScrollEase.OutCubic, 18f);
        public ItemMotion remove = new ItemMotion(ItemEffect.Fade, 0.16f, ScrollEase.InCubic, 18f);
        [Min(0)] public float moveDuration = 0.22f;
        public ScrollEase moveEase = ScrollEase.OutCubic;

        // theo vị trí trong khung nhìn
        public PositionEffect position = PositionEffect.None;
        [Range(0, 1)] public float positionScale = 0.76f;
        [Range(0, 1)] public float positionAlpha = 0.4f;
        public float positionOffset = 34f;

        // nhấn giữ item
        public bool pressFeedback = false;
        [Range(0.5f, 1f)] public float pressScale = 0.96f;
    }
}
