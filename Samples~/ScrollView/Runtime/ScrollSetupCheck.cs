using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll
{
    // tìm lỗi setup trong Inspector, dùng chung cho Bind và Editor
    internal static class ScrollSetupCheck
    {
        // trả về lỗi đầu tiên kèm cách sửa, không lỗi thì null
        internal static string FindError(LoopScroll scroll)
        {
            string name = scroll.name;
            ScrollRect rect = scroll.ScrollRect;
            if (!rect) return $"{name}: thiếu ScrollRect. Thêm component ScrollRect vào cùng object với LoopScroll.";

            RectTransform content = rect.content;
            if (!content) return $"{name}: ScrollRect chưa có Content. Kéo object Content vào ô Content của ScrollRect.";
            RectTransform viewport = scroll.Viewport;
            if (content.parent != viewport) return $"{name}: Content '{content.name}' phải là con trực tiếp của '{viewport.name}'. Kéo Content vào trong '{viewport.name}', hoặc gán lại ô Viewport của ScrollRect.";
            if (content.TryGetComponent(out LayoutGroup layoutGroup)) return $"{name}: Content '{content.name}' đang có {layoutGroup.GetType().Name}, nó sẽ giành quyền xếp item. Gỡ component này khỏi Content.";
            if (content.TryGetComponent(out ContentSizeFitter _)) return $"{name}: Content '{content.name}' đang có ContentSizeFitter, nó sẽ đổi chiều dài content. Gỡ component này khỏi Content.";

            string itemError = FindItemError(name, scroll.Items);
            if (itemError != null) return itemError;
            if (scroll.LineCount < 1) return $"{name}: số cột/hàng phải từ 1 trở lên. Sửa ô Line Count trong tab Layout.";
            return null;
        }

        // điều không chặn Bind nhưng nên sửa, không có thì null
        internal static string FindWarning(LoopScroll scroll)
        {
            ScrollRect rect = scroll.ScrollRect;
            if (scroll.KeepDistance < scroll.CreateDistance) return $"{scroll.name}: Keep Distance ({scroll.KeepDistance}) nhỏ hơn Create Distance ({scroll.CreateDistance}), đang tạm dùng {scroll.CreateDistance} cho cả hai. Đặt Keep Distance lớn hơn trong tab Advanced.";
            if (rect && IsExpandViewport(rect)) return $"{scroll.name}: Scrollbar đang để 'Auto Hide And Expand Viewport' làm khung nhìn đổi cỡ liên tục, đang tạm dùng 'Auto Hide'. Đổi Visibility của Scrollbar trong ScrollRect.";
            return null;
        }

        // thanh cuộn có tự đổi cỡ khung nhìn không
        internal static bool IsExpandViewport(ScrollRect rect)
        {
            const ScrollRect.ScrollbarVisibility Expand = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            bool isVertical = rect.verticalScrollbar && rect.verticalScrollbarVisibility == Expand;
            return isVertical || (rect.horizontalScrollbar && rect.horizontalScrollbarVisibility == Expand);
        }

        // kiểm tra từng prefab trong danh sách
        private static string FindItemError(string name, List<ScrollItemPrefab> items)
        {
            for (int i = 0; i < items.Count; ++i)
            {
                GameObject prefab = items[i].prefab;
                if (!prefab) return $"{name}: ô prefab thứ {i + 1} trong Items đang trống. Kéo prefab item vào, hoặc xóa dòng đó.";
                if (prefab.transform is RectTransform) continue;
                return $"{name}: prefab '{prefab.name}' trong Items không có RectTransform. Tạo lại prefab từ một object UI.";
            }
            return null;
        }
    }
}
