using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // xếp item thành một hàng nối tiếp, mỗi item được dài ngắn khác nhau, có thể cuộn vòng
    internal sealed class ListEngine : LinearEngine
    {
        private readonly bool _isEndless;
        private readonly bool _hasSizes;
        private ItemLine _line;

        public override bool IsEndless => _isEndless;

        public override List<ScrollItem> Shown => _line.Shown;

        public override int FirstVisibleIndex
        {
            get
            {
                int visible = _line.FindFirstVisible();
                return visible < 0 ? NoIndex : _line.Shown[visible].Index;
            }
        }

        // danh sách vòng không có đầu cuối nên không nhớ được tổng chiều dài
        public ListEngine(LoopScroll host) : base(host)
        {
            _isEndless = host.IsEndless;
            _hasSizes = !_isEndless && host.IsUseScrollbar;
            CreateLine();
        }

        #region Đổi dữ liệu

        // bắt đầu lại với số lượng mới
        protected override void Restart(int count)
        {
            Count = count;
            CreateLine();
            _line.Sizes?.Resize(count);
            Scroll = 0f;
            UpdateContentSize();
        }

        // đổi số lượng, giữ item đang xem
        protected override void ResetInPlace(int count)
        {
            int anchor = GetAnchor(out float visualStart);
            int oldCount = Count;
            Count = count;
            _line.Sizes?.Resize(count);
            if (count == 0 || anchor == NoIndex)
            {
                RedrawFromStart();
                return;
            }
            if (_isEndless)
            {
                // số phần tử đổi thì số thứ tự vòng không còn trỏ đúng dữ liệu
                anchor = Modulo(anchor, oldCount);
            }
            RebuildAround(Mathf.Min(anchor, count - 1), visualStart);
        }

        // áp các lần sửa, sửa ngoài vùng đang hiện thì không vẽ lại
        protected override void OnEdits(List<ScrollEdit> edits, int newCount, bool isRedraw)
        {
            int anchor = GetAnchor(out float visualStart);
            if (_isEndless && anchor != NoIndex)
            {
                anchor = Modulo(anchor, Count);
                isRedraw = true;
            }

            int lastShown = Shown.Count == 0 ? -1 : Shown[Shown.Count - 1].Index;
            for (int i = 0; i < edits.Count; ++i)
            {
                ScrollEdit edit = edits[i];
                isRedraw |= edit.Index <= lastShown;
                if (anchor != NoIndex)
                {
                    anchor = edit.Shift(anchor);
                }
                if (!_hasSizes) continue;
                if (edit.Count > 0)
                {
                    _line.Sizes.Insert(edit.Index, edit.Count);
                }
                else
                {
                    _line.Sizes.Remove(edit.Index, -edit.Count);
                }
            }

            Count = newCount;
            _line.Unblock();
            if (newCount == 0 || anchor == NoIndex)
            {
                RedrawFromStart();
                return;
            }
            if (!isRedraw)
            {
                ClampAndLayout(true);
                return;
            }
            if (!_isEndless)
            {
                ShiftShown(Shown, edits);
            }
            RebuildAround(Mathf.Min(anchor, newCount - 1), visualStart);
        }

        // vẽ lại các item đang hiện, giữ chỗ
        public override void RedrawAll()
        {
            int anchor = GetAnchor(out float visualStart);
            if (anchor == NoIndex)
            {
                RedrawFromStart();
                return;
            }
            RebuildAround(anchor, visualStart);
        }

        // vẽ lại một item đang hiện
        public override void RedrawAt(int index)
        {
            for (int i = 0; i < Shown.Count; ++i)
            {
                if (Shown[i].Index != index) continue;
                _line.Redraw(i);
                ClampAndLayout(true);
                return;
            }
        }

        // thu hồi mọi item đang hiện
        public override void RecycleAll() => _line.RecycleAll();

        #endregion

        #region Cuộn và xếp

        // thu hồi, dựng thêm rồi cập nhật chiều dài content
        protected override void Layout()
        {
            _line.Remeasure();
            _line.Fill();
            if (!_hasSizes && Shown.Count > 0)
            {
                // content chỉ chứa phần đang hiện nên item đầu luôn về vị trí đầu
                bool isAtStart = !_isEndless && Shown[0].Index == 0;
                float delta = _line.MoveFirstTo(isAtStart ? Host.StartPadding : 0f);
                UpdateContentSize();
                if (delta != 0f)
                {
                    OnShifted(delta);
                }
                return;
            }
            UpdateContentSize();
        }

        // item bị đẩy đi: dời content theo để người xem không thấy nhảy
        public override void OnShifted(float delta) => Host.ShiftContent(Axis.Make(-Axis.Sign * delta, 0f));

        // nhảy tới item, vẽ một lượt
        protected override void JumpTo(int index, ScrollAlign align)
        {
            _line.RecycleAll();
            ScrollItem item = _line.CreateAt(index);
            UpdateContentSize();
            if (item != null)
            {
                Scroll = item.Position - GetAlignGap(index, item.Size, align);
            }
            ClampAndLayout(false);
        }

        // vị trí content khi item nằm đúng chỗ căn, item chưa dựng thì ước lượng
        protected override Vector2 GetTargetPosition(int index, ScrollAlign align)
        {
            ScrollItem item = FindShown(index);
            float position;
            float size;
            if (item != null)
            {
                position = item.Position;
                size = item.Size;
            }
            else if (_hasSizes)
            {
                position = _line.PositionOf(index);
                size = _line.Sizes.Get(index) - Host.FirstSpacing;
            }
            else
            {
                if (Shown.Count == 0) return Content.anchoredPosition;
                // ước lượng theo kích thước trung bình của các item đang hiện
                ScrollItem first = Shown[0];
                ScrollItem last = Shown[Shown.Count - 1];
                float average = (last.End + last.Pool.Spacing - first.Position) / Shown.Count;
                position = first.Position + average * (index - first.Index);
                return ToContent(position - GetAlignGap(index, average, align));
            }
            Vector2 target = ToContent(position - GetAlignGap(index, size, align));
            return ClampPosition(target);
        }

        // không biết trước chiều dài thì mỗi frame đi tối đa một khung nhìn để kịp dựng item
        protected override Vector2 LimitStep(Vector2 current, Vector2 next) => _hasSizes ? base.LimitStep(current, next) : current + Vector2.ClampMagnitude(next - current, ViewSize);

        // không biết trước chiều dài thì dựng item trên đường đi rồi mới kẹp, kẹp trước sẽ mất quãng khi game khựng
        public override void MoveContent(Vector2 delta)
        {
            if (_hasSizes)
            {
                base.MoveContent(delta);
                return;
            }
            Content.anchoredPosition += delta;
            ClampAndLayout(false);
        }

        // khung nhìn to ra khi đang ở cuối danh sách thì kéo về cho đầy
        protected override void OnViewportResized()
        {
            if (Count == 0) return;
            ClampAndLayout(true);
        }

        // tạo hàng mới, quên mọi kích thước cũ
        private void CreateLine() => _line = new ItemLine(this, _hasSizes ? new ItemSizeTable(GetEstimatedSize()) : null, null) { StartPadding = _hasSizes ? Host.StartPadding : 0f };

        // danh sách trống hoặc chưa có gì hiện: dựng lại từ chỗ đang cuộn
        private void RedrawFromStart()
        {
            _line.RecycleAll();
            if (Count == 0)
            {
                Scroll = 0f;
                UpdateContentSize();
                return;
            }
            ClampAndLayout(false);
        }

        // dựng lại quanh một item, item đó giữ nguyên chỗ trên màn hình
        private void RebuildAround(int index, float visualStart)
        {
            _line.RecycleAll();
            ScrollItem item = _line.CreateAt(index);
            UpdateContentSize();
            if (item != null)
            {
                Host.ShiftContent(ToContent(item.Position - visualStart) - Content.anchoredPosition);
            }
            ClampAndLayout(true);
        }

        // item làm mốc và khoảng cách từ mép khung nhìn tới nó
        private int GetAnchor(out float visualStart)
        {
            visualStart = 0f;
            int shown = _line.FindFirstVisible();
            if (shown < 0) return NoIndex;

            // đang bật snap thì mốc là item ở điểm snap
            if (Snap != null && _isEndless)
            {
                int nearest = FindNearestSnap();
                for (int i = 0; i < Shown.Count; ++i)
                {
                    if (Shown[i].Index != nearest) continue;
                    shown = i;
                    break;
                }
            }
            visualStart = Shown[shown].Position - Scroll;
            return Shown[shown].Index;
        }

        // chiều dài content theo bảng kích thước hoặc theo phần đang hiện
        private void UpdateContentSize()
        {
            if (Count == 0)
            {
                SetContentSize(0f);
                return;
            }
            if (_hasSizes)
            {
                SetContentSize(_line.End - _line.LastSpacing + Host.EndPadding);
                return;
            }
            if (Shown.Count == 0) return;
            ScrollItem last = Shown[Shown.Count - 1];
            bool isAtEnd = !_isEndless && last.Index == Count - 1;
            SetContentSize(last.End + (isAtEnd ? Host.EndPadding : 0f));
        }

        // số dư không âm
        private static int Modulo(int value, int count)
        {
            int result = value % count;
            return result < 0 ? result + count : result;
        }

        #endregion

        #region Snap

        // item có điểm snap gần điểm snap của khung nhìn nhất
        public override int FindNearestSnap()
        {
            int nearest = NoIndex;
            float best = float.MaxValue;
            float center = Scroll + ViewSize * Axis.FromStart(Host.SnapViewPivot);
            float itemPivot = Axis.FromStart(Host.SnapItemPivot);
            for (int i = 0; i < Shown.Count; ++i)
            {
                float distance = Mathf.Abs(Shown[i].Position + Shown[i].Size * itemPivot - center);
                if (distance >= best) continue;
                best = distance;
                nearest = Shown[i].Index;
            }
            return nearest;
        }

        // quãng content phải đi, item chưa dựng thì tính tới item gần nó nhất
        public override Vector2 GetSnapOffset(int index, out bool isExact)
        {
            ScrollItem item = FindShown(index);
            isExact = item != null;
            if (item == null)
            {
                if (Shown.Count == 0) return Vector2.zero;
                item = index < Shown[0].Index ? Shown[0] : Shown[Shown.Count - 1];
            }
            float itemPoint = item.Position + item.Size * Axis.FromStart(Host.SnapItemPivot);
            float viewPoint = Scroll + ViewSize * Axis.FromStart(Host.SnapViewPivot);
            return Axis.Make(-Axis.Sign * (itemPoint - viewPoint), 0f);
        }

        // trang kế tiếp
        public override int GetNextSnap(int index, int step) => _isEndless ? index + step : Mathf.Clamp(index + step, 0, Count - 1);

        #endregion
    }
}
