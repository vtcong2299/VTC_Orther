using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // các pool của một LoopScroll, tra theo chính prefab chứ không theo tên
    internal sealed class ItemPoolSet
    {
        private readonly Dictionary<GameObject, ItemPool> _byPrefab = new Dictionary<GameObject, ItemPool>();
        private readonly List<ItemPool> _pools = new List<ItemPool>();
        private readonly RectTransform _parent;
        private readonly Action<RectTransform> _setup;
        private readonly Action<ScrollItem> _onReleased;
        private readonly float _defaultSpacing;

        // đăng ký sẵn các prefab trong Inspector
        public ItemPoolSet(List<ScrollItemPrefab> items, RectTransform parent, Action<RectTransform> setup, Action<ScrollItem> onReleased)
        {
            _parent = parent;
            _setup = setup;
            _onReleased = onReleased;
            for (int i = 0; i < items.Count; ++i)
            {
                ScrollItemPrefab item = items[i];
                if (!item.prefab || _byPrefab.ContainsKey(item.prefab)) continue;
                if (_byPrefab.Count == 0)
                {
                    _defaultSpacing = item.spacing;
                }
                Register(item);
            }
        }

        // pool của prefab, chưa có thì tự đăng ký với khoảng cách của prefab đầu tiên
        public ItemPool Get(GameObject prefab)
        {
            if (_byPrefab.TryGetValue(prefab, out ItemPool pool)) return pool;
            return Register(new ScrollItemPrefab { prefab = prefab, spacing = _defaultSpacing });
        }

        // cuối lượt vẽ: tắt mọi item đã thu hồi
        public void Flush()
        {
            for (int i = 0; i < _pools.Count; ++i)
            {
                _pools[i].Flush();
            }
        }

        // hủy mọi item trong các pool
        public void DestroyAll()
        {
            for (int i = 0; i < _pools.Count; ++i)
            {
                _pools[i].DestroyAll();
            }
        }

        // tạo pool cho một prefab, prefab không phải UI thì để null để chỉ báo lỗi một lần
        private ItemPool Register(ScrollItemPrefab item)
        {
            ItemPool pool = null;
            if (item.prefab.transform is RectTransform)
            {
                pool = new ItemPool(item, _parent, _setup, _onReleased);
                _pools.Add(pool);
            }
            else
            {
                Debug.LogError($"Prefab '{item.prefab.name}' không có RectTransform nên không dùng được trong LoopScroll. Tạo lại prefab từ một object UI.", item.prefab);
            }
            _byPrefab.Add(item.prefab, pool);
            return pool;
        }
    }
}
