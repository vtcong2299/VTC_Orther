using UnityEngine;

namespace Vtcong.Scroll.Editor
{
    // chỗ duy nhất phụ thuộc vào ScrollAnimStyles và cách runtime dùng thông số
    internal static class ScrollAnimStyleAdapter
    {
        private static string[] _json;

        public static int Count => ScrollAnimStyles.All.Length;

        // tên hiện trên nút
        public static string Name(int index) => ScrollAnimStyles.All[index].name;

        // mô tả hiện ở tooltip
        public static string Description(int index) => ScrollAnimStyles.All[index].description;

        // cấu hình mới của một kiểu
        public static ScrollAnimSettings Create(int index) => ScrollAnimStyles.All[index].create();

        // cấu hình đang dùng có trùng khớp kiểu này không, nhớ sẵn chuỗi so sánh
        public static bool Matches(int index, string currentJson)
        {
            if (_json == null) _json = new string[Count];
            if (_json[index] == null) _json[index] = JsonUtility.ToJson(Create(index));
            return _json[index] == currentJson;
        }

        // có hiệu ứng nào biến đổi hình, tức cần node Fx hoặc Content
        public static bool NeedsEffectNodes(ScrollAnimSettings s)
        {
            if (!s.enabled) return false;
            if (s.pressFeedback) return true;
            if (s.position != PositionEffect.None && s.position != PositionEffect.EdgeFade) return true;
            return Transforms(s.intro) || Transforms(s.enter) || Transforms(s.insert) || Transforms(s.remove);
        }

        // hiệu ứng khác None và Fade
        private static bool Transforms(ItemMotion motion) => motion.effect != ItemEffect.None && motion.effect != ItemEffect.Fade;

        // hiệu ứng có dùng quãng dịch
        public static bool UsesDistance(ItemEffect effect)
        {
            switch (effect)
            {
                case ItemEffect.SlideUp:
                case ItemEffect.SlideDown:
                case ItemEffect.SlideLeft:
                case ItemEffect.SlideRight:
                case ItemEffect.SlideAlternate:
                case ItemEffect.Drop:
                    return true;
                default:
                    return false;
            }
        }

        // hiệu ứng vị trí có đổi độ lớn
        public static bool UsesScale(PositionEffect effect) => effect == PositionEffect.CenterScale || effect == PositionEffect.EdgeScale
            || effect == PositionEffect.Carousel || effect == PositionEffect.Wheel || effect == PositionEffect.Curve;

        // hiệu ứng vị trí có đổi độ mờ
        public static bool UsesAlpha(PositionEffect effect) => UsesScale(effect) || effect == PositionEffect.EdgeFade;

        // hiệu ứng vị trí có dùng độ lệch px
        public static bool UsesOffset(PositionEffect effect) => effect == PositionEffect.Carousel || effect == PositionEffect.Curve
            || effect == PositionEffect.Parallax || effect == PositionEffect.Wave;
    }
}
