using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vtcong.Scroll
{
    // pool của một prefab; item vừa thu hồi còn bật tới cuối lượt để trả lại đúng chỗ cũ
    internal sealed class ItemPool
    {
        public const int NoIndex = int.MinValue;

        // item của dữ liệu đã xóa, được lấy ra dùng trước
        public const int RemovedIndex = int.MinValue + 1;

        private readonly GameObject _prefab;
        private readonly RectTransform _parent;
        private readonly Action<RectTransform> _setup;
        private readonly Action<ScrollItem> _onReleased;
        private readonly List<ScrollItem> _recycled = new List<ScrollItem>();
        private readonly List<ScrollItem> _free = new List<ScrollItem>();

        public readonly float Spacing;
        public readonly float CrossOffset;

        // đã báo lỗi thiếu script, không báo lại mỗi lần cuộn
        public bool IsErrorReported;

        // tạo pool theo cấu hình trong Inspector
        public ItemPool(ScrollItemPrefab config, RectTransform parent, Action<RectTransform> setup, Action<ScrollItem> onReleased)
        {
            _prefab = config.prefab;
            _parent = parent;
            _setup = setup;
            _onReleased = onReleased;
            Spacing = config.spacing;
            CrossOffset = config.crossOffset;
            // chỉ ẩn bản mẫu nằm trong scene, không sửa asset prefab
            if (_prefab.scene.IsValid())
            {
                _prefab.SetActive(false);
            }
            for (int i = 0; i < config.preload; ++i)
            {
                ScrollItem item = Create();
                item.GameObject.SetActive(false);
                _free.Add(item);
            }
        }

        // lấy item, ưu tiên item vừa thu hồi của đúng số thứ tự
        public ScrollItem Take(int index)
        {
            if (_recycled.Count > 0) return TakeRecycled(index);
            while (_free.Count > 0)
            {
                int last = _free.Count - 1;
                ScrollItem item = _free[last];
                _free.RemoveAt(last);
                // người dùng có thể đã tự hủy object của item
                if (!item.GameObject) continue;
                item.GameObject.SetActive(true);
                return item;
            }
            return Create();
        }

        // thu hồi tạm, cuối lượt mới tắt; object đã bị hủy thì bỏ luôn
        public void Recycle(ScrollItem item)
        {
            if (item.GameObject)
            {
                _recycled.Add(item);
                return;
            }
            _onReleased(item);
            item.Index = NoIndex;
        }

        // cuối lượt: tắt các item không ai dùng lại
        public void Flush()
        {
            for (int i = 0; i < _recycled.Count; ++i)
            {
                ScrollItem item = _recycled[i];
                _onReleased(item);
                item.Index = NoIndex;
                // người dùng có thể đã tự hủy object của item
                if (!item.GameObject) continue;
                item.GameObject.SetActive(false);
                _free.Add(item);
            }
            _recycled.Clear();
        }

        // hủy mọi item đang nằm trong pool
        public void DestroyAll()
        {
            Flush();
            for (int i = 0; i < _free.Count; ++i)
            {
                DestroyObject(_free[i].GameObject);
            }
            _free.Clear();
        }

        // không có đúng số thứ tự thì lấy item ở xa nhất, item gần còn có thể được dùng lại
        private ScrollItem TakeRecycled(int index)
        {
            int last = _recycled.Count - 1;
            int best = last;
            long bestDistance = -1;
            for (int i = last; i >= 0; --i)
            {
                long distance = Math.Abs((long)_recycled[i].Index - index);
                if (distance == 0)
                {
                    best = i;
                    bestDistance = 0;
                    break;
                }
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            ScrollItem item = _recycled[best];
            _recycled[best] = _recycled[last];
            _recycled.RemoveAt(last);
            if (bestDistance != 0)
            {
                _onReleased(item);
            }
            return item;
        }

        // nhân bản prefab và đặt neo, không đụng prefab gốc
        private ScrollItem Create()
        {
            GameObject copy = Object.Instantiate(_prefab, _parent, false);
            copy.SetActive(true);
            RectTransform rect = (RectTransform)copy.transform;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            _setup(rect);
            return new ScrollItem(copy, this);
        }

        // hủy object, dùng được cả khi không ở Play Mode
        private static void DestroyObject(GameObject target)
        {
            if (!target) return;
            if (Application.isPlaying)
            {
                Object.Destroy(target);
                return;
            }
            Object.DestroyImmediate(target);
        }
    }
}
