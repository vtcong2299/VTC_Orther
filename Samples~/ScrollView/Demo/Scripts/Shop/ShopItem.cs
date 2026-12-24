using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một món trong cửa hàng
    public class ShopData
    {
        public string Name;
        public int Price;
        public int Owned;
        public Color Color;
    }

    // item của cửa hàng, đặt ở gốc prefab
    public class ShopItem : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Text _txtName;
        [SerializeField] private Text _txtOwned;
        [SerializeField] private Text _txtPrice;

        private ShopData _data;
        private Action<ShopData> _onBuy;

        // hiển thị một món, được gọi lại nhiều lần khi cuộn
        public void SetInfo(ShopData data, Action<ShopData> onBuy)
        {
            _data = data;
            _onBuy = onBuy;
            _icon.color = data.Color;
            _txtName.text = data.Name;
            _txtOwned.text = data.Owned > 0 ? $"Đang có: {data.Owned}" : "Chưa sở hữu";
            _txtPrice.text = data.Price.ToString();
        }

        // báo người chơi bấm mua, gán vào onClick trên prefab
        public void OnClickBuy() => _onBuy?.Invoke(_data);
    }
}
