using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // một hàng item nối đuôi nhau: List có một, Staggered có một cho mỗi cột
    internal sealed class ItemLine
    {
        private const float SizeTolerance = 0.01f;
        private const float VisibleTolerance = 0.5f;
        // item dài 0 sẽ không bao giờ lấp đầy khung nhìn, dừng lại và báo lỗi
        private const int MaxShown = 1000;

        private readonly LinearEngine _engine;
        // null khi danh sách vòng hoặc không dùng thanh cuộn, lúc đó content chỉ dài bằng phần đang hiện
        private readonly ItemSizeTable _sizes;
        // số thứ tự item của từng ô trong cột, null khi trùng nhau (List)
        private readonly List<int> _indexes;
        private bool _isNextBlocked;
        private bool _isPreviousBlocked;
        private int _lastSpacingSlot = -1;

        public readonly List<ScrollItem> Shown = new List<ScrollItem>();
        public float StartPadding;

        // toạ độ trên trục ngang, có dấu
        public float CrossPosition;

        // khoảng cách sau item cuối, không tính vào chiều dài content
        public float LastSpacing { get; private set; }

        public ItemSizeTable Sizes => _sizes;

        public int Count => _indexes == null ? _engine.Count : _indexes.Count;

        // mép cuối của item cuối, gồm cả khoảng cách sau nó
        public float End => StartPadding + _sizes.Total;

        // tạo hàng, indexes null khi số thứ tự trong hàng trùng số thứ tự item
        public ItemLine(LinearEngine engine, ItemSizeTable sizes, List<int> indexes)
        {
            _engine = engine;
            _sizes = sizes;
            _indexes = indexes;
        }

        #region Dựng và thu hồi

        // thu hồi item ra xa rồi dựng cho đủ khung nhìn
        public void Fill()
        {
            if (!_engine.IsHoldingItems)
            {
                RecycleFar();
            }
            if (Shown.Count == 0 && !CreateFirst()) return;
            while (IsNextNeeded() && CreateNext())
            {
            }
            while (IsPreviousNeeded() && CreatePrevious())
            {
            }
        }

        // dựng item khi hàng đang trống
        public ScrollItem CreateAt(int slot)
        {
            ScrollItem item = Create(slot);
            if (item == null) return null;
            Place(item, PositionOf(slot));
            Shown.Add(item);
            return item;
        }

        // thu hồi hết, lần dựng sau được thử lại các item đã lỗi
        public void RecycleAll()
        {
            for (int i = 0; i < Shown.Count; ++i)
            {
                Shown[i].Pool.Recycle(Shown[i]);
            }
            Shown.Clear();
            Unblock();
            _engine.OnShownChanged();
        }

        // vẽ lại một item tại chỗ, prefab được phép đổi
        public void Redraw(int shownIndex)
        {
            ScrollItem old = Shown[shownIndex];
            old.Pool.Recycle(old);
            ScrollItem item = Create(old.Slot);
            if (item == null)
            {
                // lỗi prefab: giữ nguyên item cũ
                old.Pool.Take(old.Index);
                return;
            }
            Shown[shownIndex] = item;
            Place(item, old.Position);
            Reposition(FindFirstVisible());
        }

        // thêm item vào cuối cột khi đã biết kích thước, chưa cần dựng
        public void AppendKnown(int index, float size, float spacing)
        {
            _indexes.Add(index);
            int slot = _indexes.Count - 1;
            _sizes.Resize(slot + 1);
            _sizes.Set(slot, size);
            NoteSpacing(slot, spacing);
        }

        // dựng item cuối cột để biết kích thước, ở ngoài khung nhìn thì trả ngay
        public bool AppendNew(int index)
        {
            _indexes.Add(index);
            int slot = _indexes.Count - 1;
            _sizes.Resize(slot + 1);
            ScrollItem item = Create(slot);
            if (item == null)
            {
                _indexes.RemoveAt(slot);
                _sizes.Resize(slot);
                return false;
            }

            Place(item, PositionOf(slot));
            bool isNext = Shown.Count == 0 || Shown[Shown.Count - 1].Slot == slot - 1;
            if (isNext && IsNear(item.Position, item.End))
            {
                Shown.Add(item);
                return true;
            }
            item.Pool.Recycle(item);
            return true;
        }

        // bỏ các item cuối cột từ số thứ tự cho trước
        public void Truncate(int index)
        {
            int count = _indexes.Count;
            while (count > 0 && _indexes[count - 1] >= index)
            {
                --count;
            }
            _indexes.RemoveRange(count, _indexes.Count - count);
            _sizes.Resize(count);
            _lastSpacingSlot = Mathf.Min(_lastSpacingSlot, count - 1);
        }

        // cho phép dựng lại sau khi dữ liệu đổi
        public void Unblock()
        {
            _isNextBlocked = false;
            _isPreviousBlocked = false;
        }

        #endregion

        #region Đo và đặt vị trí

        // phát hiện item tự đổi kích thước và xếp lại
        public bool Remeasure()
        {
            bool isChanged = false;
            for (int i = 0; i < Shown.Count; ++i)
            {
                ScrollItem item = Shown[i];
                if (!item.Rect) continue;
                if (Mathf.Abs(_engine.Axis.SizeOf(item.Rect) - item.Size) < SizeTolerance) continue;
                Measure(item, item.Slot);
                isChanged = true;
            }
            if (!isChanged) return false;
            Reposition(FindFirstVisible());
            return true;
        }

        // vị trí của ô theo kích thước đã nhớ
        public float PositionOf(int slot) => _sizes == null ? 0f : StartPadding + _sizes.PositionOf(slot);

        // vị trí trong Shown của item đầu tiên còn nhìn thấy, không có thì -1
        public int FindFirstVisible()
        {
            float scroll = _engine.Scroll + VisibleTolerance;
            for (int i = 0; i < Shown.Count; ++i)
            {
                if (Shown[i].End > scroll) return i;
            }
            return Shown.Count - 1;
        }

        // đặt lại mọi item đang hiện sau khi cột đổi chỗ
        public void PlaceAll()
        {
            for (int i = 0; i < Shown.Count; ++i)
            {
                Place(Shown[i], Shown[i].Position);
            }
        }

        // dời mọi item đang hiện để item đầu nằm tại vị trí cho trước, trả về quãng đã dời
        public float MoveFirstTo(float position)
        {
            float delta = position - Shown[0].Position;
            if (Mathf.Abs(delta) < SizeTolerance) return 0f;
            for (int i = 0; i < Shown.Count; ++i)
            {
                Place(Shown[i], Shown[i].Position + delta);
            }
            return delta;
        }

        // xếp lại các item đang hiện, item mốc đứng yên với người xem
        private void Reposition(int anchorIndex)
        {
            if (anchorIndex < 0) return;
            ScrollItem anchor = Shown[anchorIndex];
            if (_sizes != null)
            {
                float old = anchor.Position;
                for (int i = 0; i < Shown.Count; ++i)
                {
                    Place(Shown[i], PositionOf(Shown[i].Slot));
                }
                NotifyShifted(anchor.Position - old);
                return;
            }

            for (int i = anchorIndex + 1; i < Shown.Count; ++i)
            {
                Place(Shown[i], Shown[i - 1].End + Shown[i - 1].Pool.Spacing);
            }
            for (int i = anchorIndex - 1; i >= 0; --i)
            {
                Place(Shown[i], Shown[i + 1].Position - Shown[i].Pool.Spacing - Shown[i].Size);
            }
        }

        // ghi vị trí và đặt object
        private void Place(ScrollItem item, float position)
        {
            item.Position = position;
            if (!item.Rect) return;
            item.Rect.anchoredPosition3D = _engine.Axis.Make(_engine.Axis.Sign * position, CrossPosition + item.Pool.CrossOffset);
        }

        // đo item và ghi vào bảng kích thước
        private void Measure(ScrollItem item, int slot)
        {
            item.Size = _engine.Axis.SizeOf(item.Rect);
            float spacing = item.Pool.Spacing;
            _sizes?.Set(slot, item.Size + spacing);
            NoteSpacing(slot, spacing);
            _engine.OnMeasured(item.Index, item.Size + spacing, spacing);
        }

        // nhớ khoảng cách của item xa nhất từng đo
        private void NoteSpacing(int slot, float spacing)
        {
            if (slot < Mathf.Min(_lastSpacingSlot, Count - 1)) return;
            _lastSpacingSlot = slot;
            LastSpacing = spacing;
        }

        // báo engine khi item đang hiện bị đẩy đi
        private void NotifyShifted(float delta)
        {
            if (Mathf.Abs(delta) < SizeTolerance) return;
            _engine.OnShifted(delta);
        }

        #endregion

        #region Nội bộ

        // dựng item, đổ dữ liệu và đo
        private ScrollItem Create(int slot)
        {
            int index = _indexes == null ? slot : _indexes[slot];
            ScrollItem item = _engine.CreateItem(index);
            if (item == null) return null;
            item.Slot = slot;
            Measure(item, slot);
            _engine.OnShownChanged();
            return item;
        }

        // thu hồi các item nằm ngoài vùng giữ
        private void RecycleFar()
        {
            // không có bảng kích thước thì phải giữ lại một item làm mốc
            int minCount = _sizes == null ? 1 : 0;
            int first = 0;
            int last = Shown.Count - 1;
            float from = _engine.Scroll - _engine.KeepDistance;
            float to = _engine.Scroll + _engine.ViewSize + _engine.KeepDistance;
            while (last - first + 1 > minCount && Shown[first].End < from)
            {
                Shown[first].Pool.Recycle(Shown[first]);
                ++first;
            }
            while (last - first + 1 > minCount && Shown[last].Position > to)
            {
                Shown[last].Pool.Recycle(Shown[last]);
                --last;
            }

            int count = last - first + 1;
            if (count == Shown.Count) return;
            Shown.RemoveRange(last + 1, Shown.Count - last - 1);
            Shown.RemoveRange(0, first);
            if (count == 0)
            {
                Unblock();
            }
            _engine.OnShownChanged();
        }

        // hàng đang trống: dựng item nằm ở đầu khung nhìn
        private bool CreateFirst()
        {
            if (_isNextBlocked || Count == 0) return false;
            int slot = 0;
            if (_sizes != null)
            {
                slot = _sizes.IndexAt(_engine.Scroll - StartPadding);
                float position = PositionOf(slot);
                // cột này kết thúc trước khung nhìn
                if (!IsNear(position, position + _sizes.Get(slot))) return false;
            }
            if (CreateAt(slot) != null) return true;
            _isNextBlocked = true;
            return false;
        }

        // còn thiếu item ở cuối khung nhìn
        private bool IsNextNeeded()
        {
            ScrollItem last = Shown[Shown.Count - 1];
            if (_isNextBlocked || (!_engine.IsEndless && last.Slot >= Count - 1)) return false;
            return last.End - _engine.Scroll - _engine.ViewSize < _engine.CreateDistance;
        }

        // còn thiếu item ở đầu khung nhìn
        private bool IsPreviousNeeded()
        {
            ScrollItem first = Shown[0];
            if (_isPreviousBlocked || (!_engine.IsEndless && first.Slot <= 0)) return false;
            return _engine.Scroll - first.Position < _engine.CreateDistance;
        }

        // dựng item kế sau
        private bool CreateNext()
        {
            ScrollItem last = Shown[Shown.Count - 1];
            ScrollItem item = IsTooMany() ? null : Create(last.Slot + 1);
            if (item == null)
            {
                _isNextBlocked = true;
                return false;
            }
            Place(item, _sizes == null ? last.End + last.Pool.Spacing : PositionOf(item.Slot));
            Shown.Add(item);
            return true;
        }

        // dựng item kế trước, kích thước thật khác ước lượng thì các item sau bị đẩy đi
        private bool CreatePrevious()
        {
            ScrollItem first = Shown[0];
            ScrollItem item = IsTooMany() ? null : Create(first.Slot - 1);
            if (item == null)
            {
                _isPreviousBlocked = true;
                return false;
            }

            Shown.Insert(0, item);
            if (_sizes == null)
            {
                Place(item, first.Position - item.Pool.Spacing - item.Size);
                return true;
            }

            Place(item, PositionOf(item.Slot));
            float delta = PositionOf(first.Slot) - first.Position;
            if (Mathf.Abs(delta) < SizeTolerance) return true;
            for (int i = 1; i < Shown.Count; ++i)
            {
                Place(Shown[i], Shown[i].Position + delta);
            }
            NotifyShifted(delta);
            return true;
        }

        // đoạn này có chạm vùng giữ item không
        private bool IsNear(float start, float end)
        {
            float scroll = _engine.Scroll;
            return end >= scroll - _engine.KeepDistance && start <= scroll + _engine.ViewSize + _engine.KeepDistance;
        }

        // chặn vòng lặp vô tận khi item không có chiều dài
        private bool IsTooMany()
        {
            if (Shown.Count < MaxShown) return false;
            string prefabName = Shown[0].GameObject.name;
            Debug.LogError($"LoopScroll: đã dựng {MaxShown} item mà chưa đầy khung nhìn, có thể '{prefabName}' đang có chiều dài 0. Đặt Width/Height cho gốc prefab.", Shown[0].GameObject);
            return true;
        }

        #endregion
    }
}
