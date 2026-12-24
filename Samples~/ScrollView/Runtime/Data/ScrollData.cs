using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // danh sách đang hiện, trả về từ LoopScroll.Bind; sửa ở đây thì view tự cập nhật
    public abstract partial class ScrollData<TData>
    {
        private readonly List<TData> _datas = new List<TData>();
        private readonly List<TData> _temp = new List<TData>();
        private readonly List<ScrollEdit> _edits = new List<ScrollEdit>();
        private int _batchDepth;
        private bool _isRedrawPending;
        private bool _isResetPending;
        private bool _isResetPosition;

        public int Count => _datas.Count;
        public TData this[int index] => _datas[index];
        public IReadOnlyList<TData> Datas => _datas;

        // item đang chọn, -1 là chưa chọn; tự dời khi chèn hoặc xóa
        public int SelectedIndex { get; private set; } = -1;

        #region Đọc

        // vị trí của dữ liệu, không có thì -1
        public int IndexOf(TData data) => _datas.IndexOf(data);

        // vị trí đầu tiên thỏa điều kiện, không có thì -1
        public int FindIndex(Predicate<TData> match) => _datas.FindIndex(match);

        #endregion

        #region Sửa

        // thay toàn bộ dữ liệu, resetPos false thì giữ chỗ đang cuộn
        public void SetData(IEnumerable<TData> datas, bool resetPos = true)
        {
            if (!BeginEdit()) return;
            bool hasSelected = !resetPos && SelectedIndex >= 0;
            TData selected = hasSelected ? _datas[SelectedIndex] : default;
            Fill(datas);
            SelectedIndex = hasSelected ? _datas.IndexOf(selected) : -1;
            if (resetPos)
            {
                ResetLoadMore();
            }

            _edits.Clear();
            _isResetPosition |= resetPos;
            _isResetPending = true;
            Flush();
        }

        // thay dữ liệu của một item
        public void SetAt(int index, TData data)
        {
            if (!BeginEdit() || !IsValid(index)) return;
            _datas[index] = data;
            RefreshAt(index);
        }

        // thêm vào cuối
        public void Add(TData data) => InsertAt(_datas.Count, data);

        // thêm nhiều phần tử vào cuối, vẽ tối đa một lượt
        public void AddRange(IEnumerable<TData> datas) => InsertRange(_datas.Count, datas);

        // chèn vào vị trí
        public void InsertAt(int index, TData data)
        {
            if (!BeginEdit()) return;
            index = Mathf.Clamp(index, 0, _datas.Count);
            _datas.Insert(index, data);
            Push(new ScrollEdit(index, 1, false));
        }

        // chèn nhiều phần tử, keepView true thì item đang xem đứng yên kể cả khi chèn ngay trước nó
        public void InsertRange(int index, IEnumerable<TData> datas, bool keepView = false)
        {
            if (datas == null || !BeginEdit()) return;
            index = Mathf.Clamp(index, 0, _datas.Count);
            // lần trước nguồn dữ liệu có thể đã lỗi giữa chừng
            _temp.Clear();
            _temp.AddRange(datas);
            int count = _temp.Count;
            _datas.InsertRange(index, _temp);
            _temp.Clear();
            if (count == 0) return;
            Push(new ScrollEdit(index, count, keepView));
        }

        // xóa tại vị trí
        public void RemoveAt(int index) => RemoveRange(index, 1);

        // xóa theo dữ liệu, không có thì trả về false
        public bool Remove(TData data)
        {
            int index = _datas.IndexOf(data);
            if (index < 0 || !BeginEdit()) return false;
            RemoveAt(index);
            return true;
        }

        // xóa một đoạn liền nhau, vẽ tối đa một lượt
        public void RemoveRange(int index, int count)
        {
            if (count <= 0 || !BeginEdit() || !IsValid(index)) return;
            count = Mathf.Min(count, _datas.Count - index);
            _datas.RemoveRange(index, count);
            Push(new ScrollEdit(index, -count, false));
        }

        // xóa mọi phần tử thỏa điều kiện, vẽ tối đa một lượt, trả về số đã xóa
        public int RemoveAll(Predicate<TData> match)
        {
            if (!BeginEdit()) return 0;
            int oldCount = _datas.Count;
            using (Batch())
            {
                for (int i = _datas.Count - 1; i >= 0; --i)
                {
                    if (!match(_datas[i])) continue;
                    RemoveAt(i);
                }
            }
            return oldCount - _datas.Count;
        }

        // xóa hết
        public void Clear() => SetData(null);

        // gom nhiều lần sửa thành một lượt vẽ: using (data.Batch()) { ... }
        public BatchScope Batch()
        {
            ++_batchDepth;
            return new BatchScope(this);
        }

        // kết thúc Batch khi ra khỏi using
        public readonly struct BatchScope : IDisposable
        {
            private readonly ScrollData<TData> _owner;

            // mở một lượt gom
            internal BatchScope(ScrollData<TData> owner) => _owner = owner;

            // đóng lượt gom và vẽ
            public void Dispose()
            {
                if (_owner == null || _owner._batchDepth == 0) return;
                --_owner._batchDepth;
                _owner.Flush();
            }
        }

        #endregion

        #region Hiển thị

        // vẽ lại các item đang hiện
        public void Refresh()
        {
            if (!BeginEdit()) return;
            _isRedrawPending = true;
            Flush();
        }

        // vẽ lại một item nếu đang hiện, đo lại cả kích thước
        public void RefreshAt(int index)
        {
            if (index < 0 || index >= _datas.Count || !BeginEdit()) return;
            if (_batchDepth > 0)
            {
                _isRedrawPending = true;
                return;
            }
            if (!CheckBound()) return;

            ScrollShowReason oldReason = _reason;
            _reason = ScrollShowReason.Refresh;
            Host.RedrawAt(index);
            _reason = oldReason;
        }

        // vẽ lại item đang giữ dữ liệu này
        public void RefreshItem(TData data) => RefreshAt(_datas.IndexOf(data));

        // chọn một item, -1 là bỏ chọn; chỉ vẽ lại item cũ và mới
        public void Select(int index)
        {
            if (index == SelectedIndex || !BeginEdit()) return;
            if (index != -1 && !IsValid(index)) return;
            int oldIndex = SelectedIndex;
            SelectedIndex = index;
            RefreshAt(oldIndex);
            RefreshAt(index);
        }

        // cuộn tới item, duration 0 là nhảy ngay
        public void ScrollTo(int index, ScrollAlign align = ScrollAlign.Start, float duration = 0f, ScrollEase ease = ScrollEase.OutCubic)
        {
            if (!BeginEdit() || !CheckBound()) return;
            FlushPending();
            if (_datas.Count == 0) return;
            Host.ScrollToData(Mathf.Clamp(index, 0, _datas.Count - 1), align, duration, ease);
        }

        // cuộn tới item cuối
        public void ScrollToEnd(float duration = 0f) => ScrollTo(_datas.Count - 1, ScrollAlign.End, duration);

        #endregion

        #region Gom và đẩy xuống view

        // chép dữ liệu, null coi như rỗng, an toàn khi nguồn đọc từ chính danh sách này
        internal void Fill(IEnumerable<TData> datas)
        {
            _temp.Clear();
            if (datas != null)
            {
                _temp.AddRange(datas);
            }
            _datas.Clear();
            _datas.AddRange(_temp);
            _temp.Clear();
        }

        // chặn sửa khi đang vẽ, xong hiệu ứng xóa còn dở trước khi sửa tiếp
        private bool BeginEdit()
        {
            if (_isDrawing)
            {
                Debug.LogError($"{ViewName}: không được sửa, vẽ lại hoặc cuộn danh sách bên trong onShow hay OnItemShown. Gọi từ nút bấm, sự kiện hoặc sau khi Bind xong.");
                return false;
            }
            FinishRemoval();
            return true;
        }

        // ghi một lần sửa, gộp với lần trước nếu liền nhau
        private void Push(ScrollEdit edit)
        {
            ShiftSelected(edit);
            if (!_isResetPending)
            {
                int last = _edits.Count - 1;
                if (last >= 0 && ScrollEdit.TryMerge(_edits[last], edit, out ScrollEdit merged))
                {
                    _edits[last] = merged;
                }
                else
                {
                    _edits.Add(edit);
                }
            }
            Flush();
        }

        // dời item đang chọn theo lần sửa, item bị xóa thì bỏ chọn
        private void ShiftSelected(ScrollEdit edit)
        {
            if (SelectedIndex < edit.Index) return;
            bool isRemoved = edit.Count < 0 && SelectedIndex < edit.Index - edit.Count;
            SelectedIndex = isRemoved ? -1 : SelectedIndex + edit.Count;
        }

        // vẽ ngay nếu không ở trong Batch
        private void Flush()
        {
            if (_batchDepth > 0) return;
            FlushPending();
        }

        // đẩy mọi thay đổi đang chờ xuống view trong một lượt
        private void FlushPending()
        {
            if (!_isResetPending && !_isRedrawPending && _edits.Count == 0) return;
            if (!CheckBound())
            {
                ClearPending();
                return;
            }
            if (!_isResetPending && !_isRedrawPending && TryPlayRemoval()) return;

            bool isOpen = _isResetPending && _isResetPosition;
            ScrollShowReason oldReason = _reason;
            _reason = isOpen ? ScrollShowReason.Open : ScrollShowReason.Refresh;
            try
            {
                if (_isResetPending)
                {
                    Host.ResetData(_datas.Count, _isResetPosition);
                }
                else if (_edits.Count > 0)
                {
                    Host.ApplyEdits(_edits, _datas.Count, _isRedrawPending);
                }
                else
                {
                    Host.RedrawAll();
                }
            }
            finally
            {
                ClearPending();
                // vừa mở danh sách: item dựng ở frame kế tiếp vẫn tính là Open
                _reason = isOpen ? ScrollShowReason.Open : oldReason;
            }
        }

        // quên các thay đổi đang chờ
        private void ClearPending()
        {
            _edits.Clear();
            _isRedrawPending = false;
            _isResetPending = false;
            _isResetPosition = false;
        }

        // danh sách này còn điều khiển view không
        private bool CheckBound()
        {
            if (Host && Host.IsShowing(this)) return true;
            Debug.LogWarning($"{ViewName}: ScrollData này không còn điều khiển view (view đã bị hủy, đã Bind lần khác, hoặc lần Bind này báo lỗi). Dùng ScrollData trả về từ lần Bind mới nhất.");
            return false;
        }

        // kiểm tra vị trí, sai thì cảnh báo
        private bool IsValid(int index)
        {
            if (index >= 0 && index < _datas.Count) return true;
            Debug.LogWarning($"{ViewName}: vị trí {index} nằm ngoài danh sách có {_datas.Count} phần tử, bỏ qua.");
            return false;
        }

        #endregion
    }
}
