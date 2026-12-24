using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // lưới so le: item mới luôn vào cột đang ngắn nhất
    internal sealed class StaggeredEngine : LinearEngine
    {
        private const float UnknownSize = -1f;

        private readonly ItemLine[] _lines;
        // cột và chỗ trong cột của từng item đã xếp
        private readonly List<int> _lineOf = new List<int>();
        private readonly List<int> _slotOf = new List<int>();
        // kích thước (gồm khoảng cách) và khoảng cách đã đo của từng item
        private ItemSizeTable _measured;
        private ItemSizeTable _spacings;
        private readonly List<ScrollItem> _shown = new List<ScrollItem>();
        private bool _isShownDirty;
        private bool _isBlocked;
        private float _crossSize;

        public override List<ScrollItem> Shown
        {
            get
            {
                if (_isShownDirty)
                {
                    CollectShown();
                }
                return _shown;
            }
        }

        public override int FirstVisibleIndex
        {
            get
            {
                ScrollItem item = FindAnchor();
                return item == null ? NoIndex : item.Index;
            }
        }

        // chia cột theo cấu hình
        public StaggeredEngine(LoopScroll host) : base(host)
        {
            _lines = new ItemLine[host.LineCount];
            StretchContent();
            UpdateLineSize();
            Restart(0);
        }

        #region Đổi dữ liệu

        // quên mọi kích thước, bắt đầu với số lượng mới
        protected override void Restart(int count)
        {
            Count = count;
            _isBlocked = false;
            _lineOf.Clear();
            _slotOf.Clear();
            _measured = new ItemSizeTable(UnknownSize);
            _spacings = new ItemSizeTable(0f);
            _measured.Resize(count);
            _spacings.Resize(count);
            for (int i = 0; i < _lines.Length; ++i)
            {
                _lines[i] = new ItemLine(this, new ItemSizeTable(GetEstimatedSize()), new List<int>()) { StartPadding = Host.StartPadding };
            }
            _isShownDirty = true;
            UpdateLinePositions();
            Scroll = 0f;
            UpdateContentSize();
        }

        // đổi số lượng, giữ chỗ đang xem; kích thước cũ dùng tạm làm ước lượng
        protected override void ResetInPlace(int count)
        {
            int anchor = GetAnchor(out float visualStart);
            RecycleAll();
            Truncate(Mathf.Min(count, Count));
            Count = count;
            _measured.Resize(count);
            _spacings.Resize(count);
            RebuildAround(anchor, visualStart);
        }

        // áp các lần sửa: item sau chỗ sửa được chia lại cột theo kích thước đã đo
        protected override void OnEdits(List<ScrollEdit> edits, int newCount, bool isRedraw)
        {
            int assigned = _lineOf.Count;
            int anchor = GetAnchor(out float visualStart);
            int first = int.MaxValue;
            for (int i = 0; i < edits.Count; ++i)
            {
                ScrollEdit edit = edits[i];
                first = Mathf.Min(first, edit.Index);
                if (anchor != NoIndex)
                {
                    anchor = edit.Shift(anchor);
                }
                if (edit.Count > 0)
                {
                    _measured.Insert(edit.Index, edit.Count);
                    _spacings.Insert(edit.Index, edit.Count);
                }
                else
                {
                    _measured.Remove(edit.Index, -edit.Count);
                    _spacings.Remove(edit.Index, -edit.Count);
                }
            }

            Count = newCount;
            _isBlocked = false;
            if (first >= assigned && !isRedraw)
            {
                // sửa ở phần chưa từng xếp, thứ đang hiện không đổi
                ClampAndLayout(true);
                return;
            }

            ShiftShown(Shown, edits);
            RecycleAll();
            Truncate(Mathf.Min(first, assigned));
            RebuildAround(anchor, visualStart);
        }

        // vẽ lại các item đang hiện, giữ chỗ
        public override void RedrawAll()
        {
            int anchor = GetAnchor(out float visualStart);
            RecycleAll();
            RebuildAround(anchor, visualStart);
        }

        // vẽ lại một item đang hiện
        public override void RedrawAt(int index)
        {
            if (index < 0 || index >= _lineOf.Count) return;
            ItemLine line = _lines[_lineOf[index]];
            for (int i = 0; i < line.Shown.Count; ++i)
            {
                if (line.Shown[i].Index != index) continue;
                line.Redraw(i);
                ClampAndLayout(true);
                return;
            }
        }

        // thu hồi mọi item đang hiện
        public override void RecycleAll()
        {
            for (int i = 0; i < _lines.Length; ++i)
            {
                _lines[i].RecycleAll();
            }
            _isBlocked = false;
            _isShownDirty = true;
        }

        #endregion

        #region Chia cột

        // nhớ kích thước vừa đo để chia lại cột mà không phải dựng item
        public override void OnMeasured(int index, float size, float spacing)
        {
            if (index < 0 || index >= Count) return;
            _measured.Set(index, size);
            _spacings.Set(index, spacing);
        }

        // cột có thay đổi, danh sách chung phải gom lại
        public override void OnShownChanged() => _isShownDirty = true;

        // cột ngắn nhất, bằng nhau thì lấy cột đứng trước
        private int FindShortest()
        {
            int best = 0;
            float bestEnd = _lines[0].End;
            for (int i = 1; i < _lines.Length; ++i)
            {
                float end = _lines[i].End;
                if (end >= bestEnd) continue;
                bestEnd = end;
                best = i;
            }
            return best;
        }

        // xếp item kế tiếp vào một cột, chưa biết kích thước thì phải dựng để đo
        private bool AssignNext(int lineIndex)
        {
            int index = _lineOf.Count;
            ItemLine line = _lines[lineIndex];
            float size = _measured.Get(index);
            if (size >= 0f)
            {
                line.AppendKnown(index, size, _spacings.Get(index));
            }
            else if (_isBlocked || !line.AppendNew(index))
            {
                _isBlocked = true;
                return false;
            }
            _lineOf.Add(lineIndex);
            _slotOf.Add(line.Count - 1);
            return true;
        }

        // xếp cho tới item cho trước, vì cột của item phụ thuộc mọi item đứng trước
        private void AssignTo(int index)
        {
            while (_lineOf.Count <= index && AssignNext(FindShortest()))
            {
            }
        }

        // xếp tiếp các item đã biết kích thước, không phải dựng gì
        private void AssignKnown()
        {
            while (_lineOf.Count < Count && _measured.Get(_lineOf.Count) >= 0f)
            {
                AssignNext(FindShortest());
            }
        }

        // bỏ cột của các item từ số thứ tự cho trước
        private void Truncate(int index)
        {
            if (index >= _lineOf.Count) return;
            _lineOf.RemoveRange(index, _lineOf.Count - index);
            _slotOf.RemoveRange(index, _slotOf.Count - index);
            for (int i = 0; i < _lines.Length; ++i)
            {
                _lines[i].Truncate(index);
            }
        }

        // gom item của các cột, xếp theo số thứ tự
        private void CollectShown()
        {
            _isShownDirty = false;
            _shown.Clear();
            for (int i = 0; i < _lines.Length; ++i)
            {
                List<ScrollItem> items = _lines[i].Shown;
                for (int j = 0; j < items.Count; ++j)
                {
                    ScrollItem item = items[j];
                    int slot = _shown.Count;
                    _shown.Add(item);
                    // chèn thẳng, danh sách ngắn nên không cần Sort
                    while (slot > 0 && _shown[slot - 1].Index > item.Index)
                    {
                        _shown[slot] = _shown[slot - 1];
                        --slot;
                    }
                    _shown[slot] = item;
                }
            }
        }

        #endregion

        #region Cuộn và xếp

        // dựng item đã có cột, rồi xếp thêm item mới tới khi đủ
        protected override void Layout()
        {
            for (int i = 0; i < _lines.Length; ++i)
            {
                _lines[i].Remeasure();
                _lines[i].Fill();
            }

            bool isAdded = false;
            while (_lineOf.Count < Count)
            {
                int shortest = FindShortest();
                if (_lines[shortest].End - Scroll - ViewSize >= CreateDistance || !AssignNext(shortest)) break;
                isAdded = true;
            }
            if (isAdded)
            {
                for (int i = 0; i < _lines.Length; ++i)
                {
                    _lines[i].Fill();
                }
            }
            UpdateContentSize();
        }

        // nhảy tới item
        protected override void JumpTo(int index, ScrollAlign align)
        {
            RecycleAll();
            AssignTo(index);
            UpdateContentSize();
            Scroll = GetTargetScroll(index, align);
            ClampAndLayout(false);
            // item quanh đích vừa đo xong có thể làm content dài thêm
            float target = Mathf.Clamp(GetTargetScroll(index, align), 0f, MaxScroll);
            if (Mathf.Abs(target - Scroll) < 0.5f) return;
            Scroll = target;
            Layout();
        }

        // phải xếp hết các item trước đích thì mới biết đích nằm đâu
        protected override void PrepareScroll(int index)
        {
            AssignTo(index);
            UpdateContentSize();
        }

        // vị trí content khi item nằm đúng chỗ căn
        protected override Vector2 GetTargetPosition(int index, ScrollAlign align)
        {
            if (index >= _lineOf.Count)
            {
                PrepareScroll(index);
            }
            return ClampPosition(ToContent(GetTargetScroll(index, align)));
        }

        // khung nhìn đổi bề ngang: chia lại chỗ cho các cột
        protected override void OnViewportResized()
        {
            UpdateLineSize();
            UpdateLinePositions();
            List<ScrollItem> shown = Shown;
            for (int i = 0; i < shown.Count; ++i)
            {
                PrepareItem(shown[i].Rect);
            }
        }

        // đặt neo cho item mới
        public override void SetupItem(RectTransform rect)
        {
            Axis.AnchorMain(rect);
            Axis.AnchorCross(rect);
        }

        // đặt bề ngang trước khi đổ dữ liệu để chữ xuống dòng đúng
        public override void PrepareItem(RectTransform rect)
        {
            if (Mathf.Approximately(Axis.Cross(rect.rect.size), _crossSize)) return;
            Axis.SetCrossSize(rect, _crossSize);
        }

        // quãng cuộn để item nằm đúng chỗ căn
        private float GetTargetScroll(int index, ScrollAlign align)
        {
            if (index >= _lineOf.Count) return Scroll;
            ItemLine line = _lines[_lineOf[index]];
            int slot = _slotOf[index];
            float size = line.Sizes.Get(slot) - _spacings.Get(index);
            float gap = GetAlignGap(index, size, align);
            return line.PositionOf(slot) - gap;
        }

        // item nhìn thấy có số thứ tự nhỏ nhất
        private ScrollItem FindAnchor()
        {
            ScrollItem best = null;
            float scroll = Scroll + 0.5f;
            List<ScrollItem> shown = Shown;
            for (int i = 0; i < shown.Count; ++i)
            {
                ScrollItem item = shown[i];
                if (item.End <= scroll) continue;
                best = item;
                break;
            }
            return best;
        }

        // item làm mốc và khoảng cách từ mép khung nhìn tới nó
        private int GetAnchor(out float visualStart)
        {
            ScrollItem item = FindAnchor();
            visualStart = item == null ? 0f : item.Position - Scroll;
            return item == null ? NoIndex : item.Index;
        }

        // xếp lại quanh một item, item đó giữ nguyên chỗ trên màn hình
        private void RebuildAround(int anchor, float visualStart)
        {
            if (Count == 0 || anchor == NoIndex)
            {
                if (Count == 0)
                {
                    Scroll = 0f;
                }
                AssignKnown();
                UpdateContentSize();
                ClampAndLayout(false);
                return;
            }

            anchor = Mathf.Min(anchor, Count - 1);
            AssignTo(anchor);
            AssignKnown();
            UpdateContentSize();
            KeepAnchor(anchor, visualStart);
            ClampAndLayout(true);
            // vẽ xong mới có kích thước thật của các item đứng trước trong cột
            if (Host.IsDragging || !KeepAnchor(anchor, visualStart)) return;
            ClampAndLayout(true);
        }

        // cuộn để item mốc đứng đúng chỗ cũ, đã đúng thì trả về false
        private bool KeepAnchor(int anchor, float visualStart)
        {
            if (anchor >= _lineOf.Count) return false;
            float target = _lines[_lineOf[anchor]].PositionOf(_slotOf[anchor]) - visualStart;
            if (Mathf.Abs(target - Scroll) < 0.01f) return false;
            Host.ShiftContent(ToContent(target) - Content.anchoredPosition);
            return true;
        }

        // content dài bằng cột dài nhất
        private void UpdateContentSize()
        {
            float size = 0f;
            for (int i = 0; i < _lines.Length; ++i)
            {
                if (_lines[i].Count == 0) continue;
                size = Mathf.Max(size, _lines[i].End - _lines[i].LastSpacing + Host.EndPadding);
            }
            SetContentSize(size);
        }

        #endregion

        #region Bề ngang

        // content rộng bằng khung nhìn để các cột tính từ mép trái hoặc mép trên
        private void StretchContent()
        {
            Content.anchorMin = Axis.Make(Axis.Main(Content.anchorMin), 0f);
            Content.anchorMax = Axis.Make(Axis.Main(Content.anchorMax), 1f);
            Content.sizeDelta = Axis.Make(Axis.Main(Content.sizeDelta), 0f);
            Content.anchoredPosition = Axis.Make(Axis.Main(Content.anchoredPosition), 0f);
        }

        // bề ngang item: theo cấu hình, theo prefab, hoặc chia đều khi prefab co giãn
        private void UpdateLineSize()
        {
            _crossSize = Host.CrossItemSize;
            if (_crossSize > 0f || !Host.FirstPrefab) return;

            RectTransform prefab = Host.FirstPrefab;
            bool isStretched = !Mathf.Approximately(Axis.Cross(prefab.anchorMin), Axis.Cross(prefab.anchorMax));
            float space = Axis.Cross(Viewport.rect.size) - Host.CrossPaddingStart - Host.CrossPaddingEnd;
            _crossSize = isStretched ? Mathf.Max(space / _lines.Length, 0f) : Axis.Cross(prefab.rect.size);
        }

        // chia đều phần thừa giữa các cột
        private void UpdateLinePositions()
        {
            float space = Axis.Cross(Viewport.rect.size) - Host.CrossPaddingStart - Host.CrossPaddingEnd - _crossSize * _lines.Length;
            float gap = _lines.Length > 1 ? space / (_lines.Length - 1) : 0f;
            for (int i = 0; i < _lines.Length; ++i)
            {
                float position = Host.CrossPaddingStart + (_crossSize + gap) * i;
                _lines[i].CrossPosition = IsVertical ? position : -position;
                _lines[i].PlaceAll();
            }
        }

        #endregion
    }
}
