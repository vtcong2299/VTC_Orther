using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // lưới ô đều nhau, cuộn được cả hai trục, chỉ dựng các ô quanh khung nhìn
    internal sealed class GridEngine : ScrollEngine
    {
        private const float DefaultCell = 100f;

        private readonly GridGeometry _geometry;
        private readonly bool _isResizeItem;
        private readonly float _keepDistance;
        private readonly float _createDistance;
        private List<ScrollItem> _shown = new List<ScrollItem>();
        private List<ScrollItem> _next = new List<ScrollItem>();
        // khoảng hàng (y) và cột (x) đang dựng
        private Vector2Int _min;
        private Vector2Int _max;
        private bool _isDirty = true;

        public override bool IsVertical => _geometry.IsVertical;

        public override List<ScrollItem> Shown => _shown;

        public override Vector2 Forward
        {
            get
            {
                if (IsVertical) return new Vector2(0f, _geometry.Pivot.y == 0f ? -1f : 1f);
                return new Vector2(_geometry.Pivot.x == 1f ? 1f : -1f, 0f);
            }
        }

        public override bool CanScroll
        {
            get
            {
                Vector2 extra = _geometry.ContentSize - Viewport.rect.size;
                return (Host.ScrollRect.horizontal && extra.x > 0.01f) || (Host.ScrollRect.vertical && extra.y > 0.01f);
            }
        }

        public override int FirstVisibleIndex
        {
            get
            {
                for (int i = 0; i < _shown.Count; ++i)
                {
                    if (IsVisible(_shown[i])) return _shown[i].Index;
                }
                return NoIndex;
            }
        }

        // cỡ ô (0, 0) thì lấy theo prefab đầu tiên
        public GridEngine(LoopScroll host) : base(host)
        {
            _createDistance = Mathf.Max(host.CreateDistance, 0f);
            _keepDistance = Mathf.Max(host.KeepDistance, _createDistance);
            Vector2 cell = host.CellSize;
            _isResizeItem = cell.x > 0f && cell.y > 0f;
            if (!_isResizeItem)
            {
                cell = host.FirstPrefab ? host.FirstPrefab.rect.size : new Vector2(DefaultCell, DefaultCell);
                if (cell.x < 1f || cell.y < 1f)
                {
                    // ô gần bằng 0 sẽ làm mọi item lọt vào khung nhìn
                    Debug.LogError($"{host.name}: không lấy được cỡ ô từ prefab '{host.FirstPrefab.name}' (gốc bị kéo giãn hoặc cỡ 0), tạm dùng {DefaultCell} px. Điền Cell Size trong tab Layout.", host);
                    cell = new Vector2(cell.x < 1f ? DefaultCell : cell.x, cell.y < 1f ? DefaultCell : cell.y);
                    _isResizeItem = true;
                }
            }
            _geometry = new GridGeometry(host, cell);
            Anchor(Content);
            Content.anchoredPosition3D = Vector3.zero;
        }

        #region Đổi dữ liệu

        // nhận số lượng mới, về đầu lưới
        protected override void Restart(int count)
        {
            Count = count;
            Content.anchoredPosition = Vector2.zero;
            UpdateGeometry();
        }

        // đổi số lượng, giữ vị trí cuộn
        protected override void ResetInPlace(int count)
        {
            Count = count;
            RecycleAll();
            UpdateGeometry();
            ClampContent();
            Layout();
        }

        // áp các lần sửa: ô chảy theo thứ tự mới, chỉ dời content khi người gọi muốn giữ chỗ
        protected override void OnEdits(List<ScrollEdit> edits, int newCount, bool isRedraw)
        {
            int lastShown = _shown.Count == 0 ? -1 : _shown[_shown.Count - 1].Index;
            int anchor = FirstVisibleIndex;
            bool isKeepView = false;
            for (int i = 0; i < edits.Count; ++i)
            {
                isRedraw |= edits[i].Index <= lastShown;
                isKeepView |= edits[i].IsKeepView;
            }

            Vector2 oldPosition = anchor == NoIndex ? Vector2.zero : _geometry.GetPosition(anchor);
            if (isRedraw)
            {
                ShiftShown(_shown, edits);
                RecycleAll();
            }
            Count = newCount;
            _isDirty = true;
            UpdateGeometry();
            if (isKeepView && anchor != NoIndex && newCount > 0)
            {
                for (int i = 0; i < edits.Count; ++i)
                {
                    anchor = edits[i].Shift(anchor);
                }
                Vector2 delta = oldPosition - _geometry.GetPosition(Mathf.Clamp(anchor, 0, newCount - 1));
                Host.ShiftContent(IsVertical ? new Vector2(0f, delta.y) : new Vector2(delta.x, 0f));
            }
            ClampContent();
            Layout();
        }

        // vẽ lại các ô đang hiện
        public override void RedrawAll()
        {
            RecycleAll();
            Layout();
        }

        // vẽ lại một ô đang hiện
        public override void RedrawAt(int index)
        {
            for (int i = 0; i < _shown.Count; ++i)
            {
                ScrollItem old = _shown[i];
                if (old.Index != index) continue;
                old.Pool.Recycle(old);
                ScrollItem item = Create(index);
                // lỗi prefab thì giữ nguyên ô cũ
                _shown[i] = item ?? old.Pool.Take(index);
                return;
            }
        }

        // thu hồi mọi ô đang hiện
        public override void RecycleAll()
        {
            for (int i = 0; i < _shown.Count; ++i)
            {
                _shown[i].Pool.Recycle(_shown[i]);
            }
            _shown.Clear();
            _isDirty = true;
        }

        #endregion

        #region Cuộn và xếp

        // so khoảng hàng cột cần hiện với khoảng đang hiện, khác nhau mới làm
        protected override void Layout()
        {
            if (Count == 0) return;
            Vector2 position = Content.anchoredPosition;
            _geometry.GetRange(position, _createDistance, out Vector2Int min, out Vector2Int max);
            if (_shown.Count > 0)
            {
                // ô đang có được giữ tới khi ra khỏi vùng giữ, kéo tay thì giữ hết
                Vector2Int keepMin = Vector2Int.zero;
                Vector2Int keepMax = new Vector2Int(_geometry.Columns - 1, _geometry.Rows - 1);
                if (!Host.IsDragging)
                {
                    _geometry.GetRange(position, _keepDistance, out keepMin, out keepMax);
                }
                KeepOverlap(_min.x, _max.x, keepMin.x, keepMax.x, ref min, ref max, 0);
                KeepOverlap(_min.y, _max.y, keepMin.y, keepMax.y, ref min, ref max, 1);
                if (!_isDirty && min == _min && max == _max) return;
            }
            _min = min;
            _max = max;
            _isDirty = false;
            ApplyRange();
        }

        // nhảy tới ô, ô nào còn trong khung thì không vẽ lại
        protected override void JumpTo(int index, ScrollAlign align)
        {
            Content.anchoredPosition = GetTargetPosition(index, align);
            Layout();
        }

        // mở từ ô 0 thì đứng tại góc bắt đầu, kể cả khi góc đó ở giữa lưới
        protected override void OpenAt(int index)
        {
            if (index > 0)
            {
                JumpTo(index, ScrollAlign.Start);
                return;
            }
            Layout();
        }

        // vị trí content khi ô nằm đúng chỗ căn
        protected override Vector2 GetTargetPosition(int index, ScrollAlign align)
        {
            Vector2 fraction = new Vector2(0.5f, 0.5f);
            if (align != ScrollAlign.Center)
            {
                // trục bắt đầu từ giữa thì Start là mép trái hoặc mép trên
                fraction.x = _geometry.Pivot.x == 1f ? 1f : 0f;
                fraction.y = _geometry.Pivot.y == 0f ? 0f : 1f;
                if (align == ScrollAlign.End)
                {
                    fraction = Vector2.one - fraction;
                }
            }
            return _geometry.GetScrollPosition(index, fraction, Content.anchoredPosition, Host.ScrollRect.horizontal, Host.ScrollRect.vertical);
        }

        // kẹp vị trí content trong giới hạn cuộn
        public override Vector2 ClampPosition(Vector2 position) => _geometry.Clamp(position);

        // khung nhìn đổi kích thước: khối ô có thể phải căn lại
        protected override void OnViewportResized()
        {
            UpdateGeometry();
            ClampContent();
        }

        // đặt neo cho ô mới
        public override void SetupItem(RectTransform rect) => Anchor(rect);

        // đặt cỡ ô trước khi đổ dữ liệu
        public override void PrepareItem(RectTransform rect)
        {
            if (!_isResizeItem || rect.rect.size == _geometry.CellSize) return;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _geometry.CellSize.x);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _geometry.CellSize.y);
        }

        // nới khoảng cần hiện ra phần đang hiện còn nằm trong vùng giữ
        private static void KeepOverlap(int oldMin, int oldMax, int keepMin, int keepMax, ref Vector2Int min, ref Vector2Int max, int axis)
        {
            // khoảng cũ và mới rời nhau thì bỏ hẳn khoảng cũ
            if (oldMin > max[axis] + 1 || oldMax < min[axis] - 1) return;
            min[axis] = Mathf.Clamp(oldMin, keepMin, min[axis]);
            max[axis] = Mathf.Clamp(oldMax, max[axis], keepMax);
        }

        // thu hồi ô ra ngoài khoảng, dựng ô còn thiếu, giữ thứ tự tăng dần
        private void ApplyRange()
        {
            int kept = 0;
            for (int i = 0; i < _shown.Count; ++i)
            {
                ScrollItem item = _shown[i];
                if (IsInRange(item.Index))
                {
                    _shown[kept] = item;
                    ++kept;
                    continue;
                }
                item.Pool.Recycle(item);
            }
            _shown.RemoveRange(kept, _shown.Count - kept);

            _next.Clear();
            int old = 0;
            int minMain = IsVertical ? _min.y : _min.x;
            int maxMain = IsVertical ? _max.y : _max.x;
            int minCross = IsVertical ? _min.x : _min.y;
            int maxCross = IsVertical ? _max.x : _max.y;
            for (int main = minMain; main <= maxMain; ++main)
            {
                for (int cross = minCross; cross <= maxCross; ++cross)
                {
                    int index = main * _geometry.LineCount + cross;
                    if (index >= Count) break;
                    if (old < _shown.Count && _shown[old].Index == index)
                    {
                        _next.Add(_shown[old]);
                        ++old;
                        continue;
                    }
                    ScrollItem item = Create(index);
                    if (item == null) continue;
                    _next.Add(item);
                }
            }

            List<ScrollItem> swap = _shown;
            _shown = _next;
            _next = swap;
            _next.Clear();
        }

        // ô có nằm trong khoảng cần hiện không
        private bool IsInRange(int index)
        {
            int main = index / _geometry.LineCount;
            int cross = index % _geometry.LineCount;
            int column = IsVertical ? cross : main;
            int row = IsVertical ? main : cross;
            return column >= _min.x && column <= _max.x && row >= _min.y && row <= _max.y;
        }

        // dựng ô, đổ dữ liệu và đặt vị trí
        private ScrollItem Create(int index)
        {
            ScrollItem item = Host.CreateItem(index);
            if (item == null) return null;
            Place(item);
            return item;
        }

        // đặt ô vào vị trí của nó
        private void Place(ScrollItem item)
        {
            if (!item.Rect) return;
            item.Rect.anchoredPosition3D = _geometry.GetPosition(item.Index);
        }

        // neo vào góc của ô đầu tiên
        private void Anchor(RectTransform rect)
        {
            rect.anchorMin = _geometry.Pivot;
            rect.anchorMax = _geometry.Pivot;
            rect.pivot = _geometry.Pivot;
        }

        // tính lại lưới, đặt lại content và các ô đang hiện
        private void UpdateGeometry()
        {
            _geometry.Resize(Count, Viewport.rect.size);
            Vector2 size = _geometry.ContentSize;
            if (Content.rect.size != size)
            {
                Content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                Content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            }
            for (int i = 0; i < _shown.Count; ++i)
            {
                Place(_shown[i]);
            }
        }

        // kéo content về giới hạn, đang kéo tay thì để ScrollRect tự lo
        private void ClampContent()
        {
            if (Host.IsDragging) return;
            Content.anchoredPosition = _geometry.Clamp(Content.anchoredPosition);
        }

        // ô có chạm khung nhìn không
        private bool IsVisible(ScrollItem item)
        {
            if (!item.Rect) return false;
            Vector2 view = Viewport.rect.size;
            Vector2 cell = _geometry.CellSize;
            Vector2 low = Vector2.Scale(view - cell, _geometry.Pivot) + Content.anchoredPosition + item.Rect.anchoredPosition;
            return low.x + cell.x > 0.5f && low.y + cell.y > 0.5f && low.x < view.x - 0.5f && low.y < view.y - 0.5f;
        }

        #endregion

        #region Snap

        // ô gần điểm snap nhất
        public override int FindNearestSnap() => Count == 0 ? NoIndex : _geometry.FindNearest(Content.anchoredPosition, Count, Host.SnapItemPivot, Host.SnapViewPivot);

        // quãng content phải đi, chỉ tính trục đang cho cuộn
        public override Vector2 GetSnapOffset(int index, out bool isExact)
        {
            isExact = true;
            Vector2 offset = _geometry.GetSnapOffset(Mathf.Clamp(index, 0, Count - 1), Content.anchoredPosition, Host.SnapItemPivot, Host.SnapViewPivot);
            if (!Host.ScrollRect.horizontal)
            {
                offset.x = 0f;
            }
            if (!Host.ScrollRect.vertical)
            {
                offset.y = 0f;
            }
            return offset;
        }

        // hàng kế tiếp khi lật trang
        public override int GetNextSnap(int index, int step) => Mathf.Clamp(index + step * _geometry.LineCount, 0, Count - 1);

        #endregion
    }
}
