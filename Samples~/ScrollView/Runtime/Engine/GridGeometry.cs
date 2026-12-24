using UnityEngine;

namespace Vtcong.Scroll
{
    // phép tính vị trí ô của Grid, không giữ object nào
    internal sealed class GridGeometry
    {
        private const float EdgeDistance = 1e7f;

        private readonly RectOffset _padding;
        private readonly GridAlign _align;
        private readonly Vector2 _spacing;
        private readonly Vector2 _step;
        private readonly int _lineCount;
        // góc trên trái của khối ô, tính từ góc trên trái content
        private Vector2 _blockStart;
        private Vector2 _viewSize;

        public readonly Vector2 CellSize;

        // cuộn dọc khi cố định số cột
        public readonly bool IsVertical;

        // góc của ô đầu tiên, (0, 1) là trên trái
        public readonly Vector2 Pivot;

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int LineCount => _lineCount;
        public Vector2 ContentSize { get; private set; }

        // đọc cấu hình
        public GridGeometry(LoopScroll host, Vector2 cellSize)
        {
            _padding = host.GridPadding;
            _align = host.GridAlign;
            _spacing = host.CellSpacing;
            _lineCount = host.LineCount;
            CellSize = Vector2.Max(cellSize, Vector2.one);
            _step = Vector2.Max(CellSize + _spacing, Vector2.one * 0.01f);
            IsVertical = host.GridFixed == GridFixed.Columns;
            int start = (int)host.GridStart;
            Pivot = new Vector2(start % 3 * 0.5f, 1f - start / 3 * 0.5f);
        }

        // tính lại số hàng cột và kích thước content
        public void Resize(int count, Vector2 viewSize)
        {
            _viewSize = viewSize;
            int cross = Mathf.Min(_lineCount, count);
            int main = (count + _lineCount - 1) / _lineCount;
            Columns = IsVertical ? cross : main;
            Rows = IsVertical ? main : cross;

            float width = Mathf.Max(Columns * _step.x - _spacing.x, 0f);
            float height = Mathf.Max(Rows * _step.y - _spacing.y, 0f);
            Vector2 size = new Vector2(_padding.left + width + _padding.right, _padding.top + height + _padding.bottom);
            _blockStart = new Vector2(_padding.left, _padding.top);
            if (_align != GridAlign.FollowStart)
            {
                // content phủ kín khung nhìn, phần dư chia theo hướng căn
                Vector2 extra = Vector2.Max(viewSize - size, Vector2.zero);
                int align = (int)_align - 1;
                size += extra;
                _blockStart.x += extra.x * (align % 3) * 0.5f;
                _blockStart.y += extra.y * (align / 3) * 0.5f;
            }
            ContentSize = size;
        }

        // anchoredPosition của ô
        public Vector2 GetPosition(int index)
        {
            GetCell(index, out int row, out int column);
            return GetPosition(row, column);
        }

        // kẹp vị trí content trong giới hạn cuộn
        public Vector2 Clamp(Vector2 position)
        {
            Vector2 range = Vector2.Max(ContentSize - _viewSize, Vector2.zero);
            position.x = Mathf.Clamp(position.x, -range.x * (1f - Pivot.x), range.x * Pivot.x);
            position.y = Mathf.Clamp(position.y, -range.y * (1f - Pivot.y), range.y * Pivot.y);
            return position;
        }

        // khoảng số thứ tự hàng (y) và cột (x) nằm trong khung nhìn nới thêm distance
        public void GetRange(Vector2 position, float distance, out Vector2Int min, out Vector2Int max)
        {
            position = Clamp(position);
            float left = (ContentSize.x - _viewSize.x) * Pivot.x - position.x - _blockStart.x;
            float top = (ContentSize.y - _viewSize.y) * (1f - Pivot.y) + position.y - _blockStart.y;
            GetAxisRange(left - distance, left + _viewSize.x + distance, _step.x, Columns, Pivot.x, out int minX, out int maxX);
            GetAxisRange(top - distance, top + _viewSize.y + distance, _step.y, Rows, 1f - Pivot.y, out int minY, out int maxY);
            min = new Vector2Int(minX, minY);
            max = new Vector2Int(maxX, maxY);
        }

        // vị trí content khi ô nằm ở tỉ lệ cho trước của khung nhìn
        public Vector2 GetScrollPosition(int index, Vector2 fraction, Vector2 current, bool isHorizontal, bool isVertical)
        {
            GetCell(index, out int row, out int column);
            Vector2 cell = GetPosition(row, column);
            if (isHorizontal)
            {
                current.x = GetAxisTarget(_viewSize.x - CellSize.x, cell.x, fraction.x, Pivot.x, column, Columns);
            }
            if (isVertical)
            {
                current.y = GetAxisTarget(_viewSize.y - CellSize.y, cell.y, fraction.y, Pivot.y, row, Rows);
            }
            return Clamp(current);
        }

        // quãng content phải đi để điểm snap của ô trùng điểm snap của khung nhìn
        public Vector2 GetSnapOffset(int index, Vector2 position, Vector2 itemPivot, Vector2 viewPivot)
        {
            Vector2 target = Vector2.Scale(_viewSize, viewPivot - Pivot) - Clamp(position);
            return target - GetPosition(index) - Vector2.Scale(CellSize, itemPivot - Pivot);
        }

        // ô có điểm snap gần nhất, chỉ xét các ô quanh điểm snap
        public int FindNearest(Vector2 position, int count, Vector2 itemPivot, Vector2 viewPivot)
        {
            Vector2 target = Vector2.Scale(_viewSize, viewPivot - Pivot) - Clamp(position);
            float left = ContentSize.x * Pivot.x + target.x - _blockStart.x;
            float top = ContentSize.y * (1f - Pivot.y) - target.y - _blockStart.y;
            int cellX = Mathf.Clamp(Mathf.FloorToInt(left / _step.x), 0, Columns - 1);
            int cellY = Mathf.Clamp(Mathf.FloorToInt(top / _step.y), 0, Rows - 1);
            int nearest = ItemPool.NoIndex;
            float best = float.MaxValue;
            for (int y = Mathf.Max(cellY - 1, 0); y <= Mathf.Min(cellY + 1, Rows - 1); ++y)
            {
                for (int x = Mathf.Max(cellX - 1, 0); x <= Mathf.Min(cellX + 1, Columns - 1); ++x)
                {
                    int row = CellToOrder(y, Rows, 1f - Pivot.y);
                    int column = CellToOrder(x, Columns, Pivot.x);
                    int index = IsVertical ? row * _lineCount + column : column * _lineCount + row;
                    // hàng cuối có thể thiếu ô
                    if (index >= count) continue;
                    float distance = GetSnapOffset(index, position, itemPivot, viewPivot).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = index;
                }
            }
            return nearest;
        }

        // hàng và cột của ô
        private void GetCell(int index, out int row, out int column)
        {
            int main = index / _lineCount;
            int cross = index % _lineCount;
            row = IsVertical ? main : cross;
            column = IsVertical ? cross : main;
        }

        // anchoredPosition của ô theo hàng và cột
        private Vector2 GetPosition(int row, int column)
        {
            float left = _blockStart.x + OrderToCell(column, Columns, Pivot.x) * _step.x;
            float top = _blockStart.y + OrderToCell(row, Rows, 1f - Pivot.y) * _step.y;
            float x = left - (ContentSize.x - CellSize.x) * Pivot.x;
            float y = (ContentSize.y - CellSize.y) * (1f - Pivot.y) - top;
            return new Vector2(x, y);
        }

        // vị trí đích trên một trục, ô ở mép thì cuộn hết cả padding
        private static float GetAxisTarget(float freeSpace, float cell, float fraction, float pivot, int order, int count)
        {
            if (pivot != 0.5f && order == 0 && fraction == pivot) return 0f;
            if (pivot != 0.5f && order == count - 1 && fraction == 1f - pivot) return (pivot - 0.5f) * EdgeDistance;
            return freeSpace * (fraction - pivot) - cell;
        }

        // đổi đoạn nhìn thấy trên một trục sang khoảng số thứ tự
        private static void GetAxisRange(float from, float to, float step, int count, float startSide, out int min, out int max)
        {
            int firstCell = Mathf.Clamp(Mathf.FloorToInt(from / step), 0, count - 1);
            int lastCell = Mathf.Clamp(Mathf.CeilToInt(to / step) - 1, firstCell, count - 1);
            int first = CellToOrder(firstCell, count, startSide);
            int last = CellToOrder(lastCell, count, startSide);
            min = Mathf.Min(first, last);
            max = Mathf.Max(first, last);
            // bắt đầu từ giữa: đoạn chứa ô giữa thì phải tính từ ô 0
            if (startSide == 0.5f && firstCell <= count / 2 && lastCell >= count / 2)
            {
                min = 0;
            }
        }

        // số thứ tự đổi sang ô thật, startSide 0 là đầu, 0.5 là giữa, 1 là cuối
        private static int OrderToCell(int order, int count, float startSide)
        {
            if (startSide == 0f) return order;
            if (startSide == 1f) return count - 1 - order;
            // từ giữa tỏa ra hai bên: 0, -1, 1, -2, 2
            int offset = (order + 1) / 2;
            return count / 2 + (order % 2 == 1 ? -offset : offset);
        }

        // ô thật đổi về số thứ tự
        private static int CellToOrder(int cell, int count, float startSide)
        {
            if (startSide == 0f) return cell;
            if (startSide == 1f) return count - 1 - cell;
            int offset = cell - count / 2;
            return offset < 0 ? -offset * 2 - 1 : offset * 2;
        }
    }
}
