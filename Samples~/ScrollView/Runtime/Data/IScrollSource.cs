using UnityEngine;

namespace Vtcong.Scroll
{
    // LoopScroll đọc dữ liệu qua đây, không cần biết kiểu dữ liệu.
    // view index là số thứ tự trong view: danh sách vòng có thể âm, đang chờ hiệu ứng xóa thì vẫn đếm item sắp mất
    internal interface IScrollSource
    {
        // số item view phải xếp
        int ViewCount { get; }

        bool IsEndless { get; }

        // đang chạy onShow hoặc OnItemShown, lúc này không được sửa danh sách
        bool IsDrawing { get; }

        // đang chờ hiệu ứng xóa chạy xong
        bool IsRemoving { get; }

        // đổi sang vị trí dữ liệu, item đang bị xóa thì -1
        int ToDataIndex(int viewIndex);

        // prefab của item, lỗi thì null
        GameObject GetPrefab(int viewIndex);

        // prefab dùng để ước lượng cỡ khi Inspector không khai prefab nào
        GameObject GetSamplePrefab();

        // đổ dữ liệu vào item, trả về lý do vẽ
        ScrollShowReason Draw(ScrollItem item, int viewIndex);

        // báo người dùng item vừa hiện
        void RaiseShown(ScrollItem item, ScrollShowReason reason);

        // view nhận bộ dữ liệu khác, bỏ mọi việc đang chờ
        void Detach();

        // hiệu ứng xóa xong thì xóa thật khỏi view
        void CheckRemoval();

        // xóa thật ngay, không chờ hiệu ứng
        void FinishRemoval();

        // vẽ lại các item đang hiện
        void Refresh();

        // việc cuối frame
        void Tick();
    }
}
