using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một món trong túi
    public class BagData
    {
        public int Id;
        public int Count;
    }

    // một ô trong túi đồ
    public class BagItem : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Text _txtCount;
        [SerializeField] private GameObject _selected;

        private BagData _data;
        private Action<BagData> _onClick;

        // hiển thị món đồ và viền chọn
        public void SetInfo(BagData data, bool isSelected, Action<BagData> onClick)
        {
            _data = data;
            _onClick = onClick;
            _icon.color = DemoData.GetColor(data.Id);
            _txtCount.text = $"x{data.Count}";
            _selected.SetActive(isSelected);
        }

        // báo ô được bấm, gán vào onClick trên prefab
        public void OnClickItem() => _onClick?.Invoke(_data);
    }
}
