using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Vtcong.Scroll
{
    // kiểu sắp xếp item
    public enum ScrollLayout { List = 0, Grid = 1, Staggered = 2 }

    // hướng xếp item của List và Staggered
    public enum ScrollDirection { TopToBottom = 0, BottomToTop = 1, LeftToRight = 2, RightToLeft = 3 }

    // vị trí của ô đầu tiên trong Grid
    public enum GridStart { TopLeft = 0, TopCenter, TopRight, MiddleLeft, Center, MiddleRight, BottomLeft, BottomCenter, BottomRight }

    // Grid cố định số cột hay số hàng
    public enum GridFixed { Columns = 0, Rows = 1 }

    // căn khối ô khi Grid nhỏ hơn khung nhìn
    public enum GridAlign { FollowStart = 0, TopLeft, TopCenter, TopRight, MiddleLeft, Center, MiddleRight, BottomLeft, BottomCenter, BottomRight }

    // vị trí của item trong khung nhìn khi cuộn tới
    public enum ScrollAlign { Start = 0, Center = 1, End = 2 }

    // vì sao item được vẽ
    public enum ScrollShowReason { Open = 0, Scroll = 1, Insert = 2, Refresh = 3 }

    // một item vừa được đổ dữ liệu
    public readonly struct ScrollShowInfo
    {
        public readonly Component Item;
        public readonly RectTransform Root;
        public readonly int Index;
        public readonly ScrollShowReason Reason;

        // gom thông tin item vừa hiện
        public ScrollShowInfo(Component item, RectTransform root, int index, ScrollShowReason reason)
        {
            Item = item;
            Root = root;
            Index = index;
            Reason = reason;
        }
    }

    // phần lõi gọi vào đây để chạy hiệu ứng, chỉ số luôn là chỉ số dữ liệu
    internal interface IScrollEffects
    {
        // item đã đổ dữ liệu và đặt đúng vị trí
        void OnShown(RectTransform root, int index, ScrollShowReason reason);

        // item bị thu hồi, phải trả node con về trạng thái gốc ngay
        void OnReleased(RectTransform root);

        // sắp chèn hoặc xóa: nhớ vị trí item đang hiện để làm hiệu ứng khép chỗ
        void OnBeforeChange(int index, int removedCount, int insertedCount);

        // như trên nhưng nhận nhiều đoạn sửa rời nhau trong cùng một lượt vẽ
        void OnBeforeChange(List<ScrollEdit> edits);

        // đã xếp lại xong sau khi chèn hoặc xóa
        void OnAfterChange();

        // chạy hiệu ứng xóa cho các item đang hiện trong đoạn, xong mới gọi onDone; trả false nếu không có gì để chạy
        bool PlayRemove(int index, int count, Action onDone);

        // mỗi frame, sau khi lõi xếp xong; speed là tốc độ cuộn px/s trên trục chính
        void Tick(float unscaledDeltaTime, float speed);

        // chạy lại hiệu ứng mở cho các item đang hiện
        void PlayIntro();

        // kết thúc ngay mọi hiệu ứng, gọi cả onDone đang chờ
        void FinishAll();

        // ngón tay vừa chạm vào danh sách, gọi từ OnInitializePotentialDrag của LoopScroll
        void OnPressStart(PointerEventData eventData);
    }

    // phần hiệu ứng đọc các item đang hiện qua đây
    internal interface IScrollView
    {
        bool IsVertical { get; }
        RectTransform Viewport { get; }
        int ShownCount { get; }

        // lấy item đang hiện theo thứ tự, i từ 0 tới ShownCount - 1
        void GetShown(int i, out RectTransform root, out int index);
    }
}
