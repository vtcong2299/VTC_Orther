using System;
using System.Collections.Generic;

namespace Vtcong.Scroll
{
    // một lần sửa danh sách: Count dương là chèn, âm là xóa
    internal readonly struct ScrollEdit
    {
        public readonly int Index;
        public readonly int Count;
        public readonly bool IsKeepView;

        // tạo một lần sửa
        public ScrollEdit(int index, int count, bool isKeepView)
        {
            Index = index;
            Count = count;
            IsKeepView = isKeepView;
        }

        // gộp hai lần sửa liền nhau thành một, không gộp được thì trả về false
        public static bool TryMerge(ScrollEdit last, ScrollEdit next, out ScrollEdit merged)
        {
            merged = last;
            if (last.IsKeepView != next.IsKeepView) return false;
            if (last.Count > 0 && next.Count > 0 && next.Index >= last.Index && next.Index <= last.Index + last.Count)
            {
                merged = new ScrollEdit(last.Index, last.Count + next.Count, last.IsKeepView);
                return true;
            }

            // xóa: đoạn mới phải chạm chỗ vừa xóa
            if (last.Count < 0 && next.Count < 0 && next.Index <= last.Index && next.Index - next.Count >= last.Index)
            {
                merged = new ScrollEdit(next.Index, last.Count + next.Count, last.IsKeepView);
                return true;
            }
            return false;
        }

        // vị trí này sau mọi lần sửa có phải item vừa chèn không
        public static bool IsInserted(List<ScrollEdit> edits, int index)
        {
            for (int i = edits.Count - 1; i >= 0; --i)
            {
                ScrollEdit edit = edits[i];
                if (edit.Count > 0 && index >= edit.Index && index < edit.Index + edit.Count) return true;
                if (index >= edit.Index)
                {
                    index -= edit.Count;
                }
            }
            return false;
        }

        // vị trí trước khi sửa đổi sang sau khi sửa, item đã bị xóa thì -1
        public static int MapForward(List<ScrollEdit> edits, int index)
        {
            for (int i = 0; i < edits.Count; ++i)
            {
                ScrollEdit edit = edits[i];
                if (index < edit.Index) continue;
                if (index < edit.Index - edit.Count) return -1;
                index += edit.Count;
            }
            return index;
        }

        // vị trí sau khi sửa đổi về trước khi sửa, chỉ dùng cho item không phải mới chèn
        public static int MapBack(List<ScrollEdit> edits, int index)
        {
            for (int i = edits.Count - 1; i >= 0; --i)
            {
                if (index >= edits[i].Index)
                {
                    index -= edits[i].Count;
                }
            }
            return index;
        }

        // dời vị trí của item đang theo dõi, item bị xóa thì lấy item thế chỗ
        public int Shift(int index)
        {
            if (Count > 0)
            {
                bool isBefore = IsKeepView ? Index <= index : Index < index;
                return isBefore ? index + Count : index;
            }
            return Index < index ? Math.Max(index + Count, Index) : index;
        }
    }
}
