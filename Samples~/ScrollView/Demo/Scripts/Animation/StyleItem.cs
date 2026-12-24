using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // nút chọn một kiểu animation
    public class StyleItem : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Text _txtName;
        [SerializeField] private Color _normalColor;
        [SerializeField] private Color _selectedColor;

        private int _index;
        private Action<int> _onClick;

        // hiện tên kiểu và trạng thái chọn
        public void SetInfo(int index, string styleName, bool isSelected, Action<int> onClick)
        {
            _index = index;
            _onClick = onClick;
            _txtName.text = styleName;
            _background.color = isSelected ? _selectedColor : _normalColor;
        }

        // báo kiểu được bấm, gán vào onClick trên prefab
        public void OnClickItem() => _onClick?.Invoke(_index);
    }
}
