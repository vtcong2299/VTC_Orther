using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // nhớ kích thước từng item (gồm khoảng cách sau nó) và tính nhanh vị trí của item bất kỳ
    internal sealed class ItemSizeTable
    {
        private const int BlockSize = 64;

        private readonly float _defaultSize;
        private float[] _sizes = new float[BlockSize];
        private float[] _blockSums = new float[1];
        // vị trí bắt đầu của từng khối, ô cuối là tổng
        private float[] _blockStarts = new float[2];
        private int _blockCount;
        private int _dirtyBlock;

        public int Count { get; private set; }

        // tổng chiều dài của mọi item
        public float Total
        {
            get
            {
                UpdateStarts();
                return _blockStarts[_blockCount];
            }
        }

        // item chưa đo được tính bằng kích thước mặc định
        public ItemSizeTable(float defaultSize) => _defaultSize = defaultSize;

        // đổi số lượng, item thêm mới nhận kích thước mặc định
        public void Resize(int count)
        {
            if (count == Count) return;
            int oldCount = Count;
            EnsureCapacity(count);
            if (count > oldCount)
            {
                Array.Fill(_sizes, _defaultSize, oldCount, count - oldCount);
            }
            Count = count;
            RebuildSums(Mathf.Min(oldCount, count));
        }

        // kích thước đang nhớ của item
        public float Get(int index) => _sizes[index];

        // ghi kích thước vừa đo
        public void Set(int index, float size)
        {
            if (_sizes[index] == size) return;
            _sizes[index] = size;
            int block = index / BlockSize;
            _blockSums[block] = SumBlock(block);
            _dirtyBlock = Mathf.Min(_dirtyBlock, block);
        }

        // chèn item chưa đo, dời các item phía sau
        public void Insert(int index, int count)
        {
            EnsureCapacity(Count + count);
            Array.Copy(_sizes, index, _sizes, index + count, Count - index);
            Array.Fill(_sizes, _defaultSize, index, count);
            Count += count;
            RebuildSums(index);
        }

        // bỏ item, dồn các item phía sau lên
        public void Remove(int index, int count)
        {
            Array.Copy(_sizes, index + count, _sizes, index, Count - index - count);
            Count -= count;
            RebuildSums(index);
        }

        // vị trí bắt đầu của item
        public float PositionOf(int index)
        {
            UpdateStarts();
            int block = index / BlockSize;
            float position = _blockStarts[block];
            for (int i = block * BlockSize; i < index; ++i)
            {
                position += _sizes[i];
            }
            return position;
        }

        // item nằm tại vị trí cho trước, ra ngoài thì lấy item đầu hoặc cuối
        public int IndexAt(float position)
        {
            UpdateStarts();
            int low = 0;
            int high = _blockCount - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (_blockStarts[middle] <= position)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            int last = Mathf.Min((low + 1) * BlockSize, Count) - 1;
            float end = _blockStarts[low];
            for (int i = low * BlockSize; i < last; ++i)
            {
                end += _sizes[i];
                if (position < end) return i;
            }
            return last;
        }

        // nới mảng khi thiếu chỗ
        private void EnsureCapacity(int count)
        {
            if (count > _sizes.Length)
            {
                Array.Resize(ref _sizes, Mathf.Max(count, _sizes.Length * 2));
            }

            int blocks = (count + BlockSize - 1) / BlockSize;
            if (blocks <= _blockSums.Length) return;
            Array.Resize(ref _blockSums, Mathf.Max(blocks, _blockSums.Length * 2));
            Array.Resize(ref _blockStarts, _blockSums.Length + 1);
        }

        // cộng lại các khối từ item cho trước
        private void RebuildSums(int fromIndex)
        {
            _blockCount = (Count + BlockSize - 1) / BlockSize;
            int first = Mathf.Min(fromIndex / BlockSize, _blockCount);
            for (int i = first; i < _blockCount; ++i)
            {
                _blockSums[i] = SumBlock(i);
            }
            _dirtyBlock = Mathf.Min(_dirtyBlock, first);
        }

        // tổng kích thước trong một khối
        private float SumBlock(int block)
        {
            int end = Mathf.Min((block + 1) * BlockSize, Count);
            float sum = 0f;
            for (int i = block * BlockSize; i < end; ++i)
            {
                sum += _sizes[i];
            }
            return sum;
        }

        // tính lại vị trí các khối từ chỗ vừa đổi
        private void UpdateStarts()
        {
            for (int i = _dirtyBlock; i < _blockCount; ++i)
            {
                _blockStarts[i + 1] = _blockStarts[i] + _blockSums[i];
            }
            _dirtyBlock = _blockCount;
        }
    }
}
