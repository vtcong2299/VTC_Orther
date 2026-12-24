using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // ScrollData gắn với kiểu item cụ thể: chọn prefab, tìm script trên item, gọi onShow
    internal sealed class BoundScrollData<TItem, TData> : ScrollData<TData> where TItem : Component
    {
        private readonly Action<TItem, TData, int> _onShow;
        private readonly Action<TItem, TData, int, bool> _onShowSelect;
        private readonly Func<TData, int, Component> _getPrefab;

        // nhận các hàm người dùng truyền vào Bind
        public BoundScrollData(LoopScroll host, Action<TItem, TData, int> onShow, Action<TItem, TData, int, bool> onShowSelect, Func<TData, int, Component> getPrefab, bool isEndless) : base(host, isEndless)
        {
            _onShow = onShow;
            _onShowSelect = onShowSelect;
            _getPrefab = getPrefab;
        }

        // kiểm tra onShow và prefab mặc định
        internal override string FindError()
        {
            if (_onShow == null && _onShowSelect == null) return $"{Host.name}: onShow đang null, truyền (item, data, index) => item.SetInfo(data).";
            if (_getPrefab != null) return null;

            GameObject prefab = Host.GetFirstPrefab();
            if (!prefab) return $"{Host.name}: chưa có prefab. Kéo prefab item vào danh sách Items của LoopScroll, hoặc truyền getPrefab vào Bind.";
            return prefab.TryGetComponent(out TItem _) ? null : GetMissingMessage(prefab.name);
        }

        // prefab theo dữ liệu, không có getPrefab thì lấy prefab đầu tiên trong Inspector
        private protected override GameObject FindPrefab(int index)
        {
            if (_getPrefab == null) return Host.GetFirstPrefab();
            Component prefab = _getPrefab(this[index], index);
            if (prefab) return prefab.gameObject;
            Debug.LogError($"{Host.name}: getPrefab trả về null cho phần tử {index}. Kiểm tra prefab đã kéo vào Inspector và mọi nhánh của getPrefab.", Host);
            return null;
        }

        // đổ dữ liệu vào item
        private protected override void Show(ScrollItem item, TData data, int index)
        {
            TItem script = GetScript(item);
            if (!script) return;
            if (_onShowSelect != null)
            {
                _onShowSelect(script, data, index, index == SelectedIndex);
                return;
            }
            _onShow(script, data, index);
        }

        // lấy script trên gốc item, tìm một lần rồi nhớ
        private TItem GetScript(ScrollItem item)
        {
            if (item.Script is TItem cached) return cached;
            if (item.GameObject.TryGetComponent(out TItem script))
            {
                item.Script = script;
                return script;
            }
            item.Script = null;
            if (item.Pool.IsErrorReported) return null;
            item.Pool.IsErrorReported = true;
            Debug.LogError(GetMissingMessage(item.GameObject.name), item.GameObject);
            return null;
        }

        // câu báo thiếu script kèm cách sửa
        private string GetMissingMessage(string prefabName)
        {
            string itemName = typeof(TItem).Name;
            return $"{Host.name}: prefab '{prefabName}' thiếu script {itemName} ở object gốc. Thêm {itemName} vào gốc prefab, hoặc đổi kiểu trong Bind<{itemName}, {typeof(TData).Name}>.";
        }
    }
}
