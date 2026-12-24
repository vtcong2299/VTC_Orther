using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 1: danh sách dọc cơ bản, trong item có nút bấm
    public class PanelShop : DemoPanel
    {
        [SerializeField] private Text _txtGold;

        private ScrollData<ShopData> _shop;
        private int _gold = 5000;

        // đưa dữ liệu vào danh sách, mỗi item tự hiển thị phần của mình
        public override void StartClass()
        {
            var datas = new List<ShopData>();
            for (int i = 0; i < 60; ++i)
            {
                datas.Add(new ShopData { Name = $"{DemoData.GetItemName(i)} +{i / 10}", Price = 50 + i * 15, Color = DemoData.GetColor(i) });
            }
            _shop = _scroll.Bind<ShopItem, ShopData>(datas, (item, data, index) => item.SetInfo(data, OnBuy));
            ShowGold();
        }

        // mua xong chỉ vẽ lại đúng item đó
        private void OnBuy(ShopData data)
        {
            if (data.Price > _gold) return;
            _gold -= data.Price;
            ++data.Owned;
            _shop.RefreshItem(data);
            ShowGold();
        }

        // hiện số vàng còn lại
        private void ShowGold() => _txtGold.text = $"Vàng: {_gold}";
    }
}
