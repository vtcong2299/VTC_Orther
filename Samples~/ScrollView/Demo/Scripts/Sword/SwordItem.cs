using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một loại kiếm người chơi đang có
    public class OwnedSword
    {
        public RawSword Sword;
        public int Count;
    }

    // một dòng kiếm, đặt ở gốc prefab
    public class SwordItem : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Text _txtName;
        [SerializeField] private Text _txtInfo;
        [SerializeField] private Text _txtPrice;

        private OwnedSword _data;
        private Action<OwnedSword> _onSell;

        // hiển thị một dòng, LoopScroll gọi lại nhiều lần khi cuộn
        public void SetInfo(OwnedSword data, Action<OwnedSword> onSell)
        {
            _data = data;
            _onSell = onSell;
            _icon.color = DemoData.GetColor(data.Sword.RarityType);
            _txtName.text = $"{data.Sword.Name} x{data.Count}";
            _txtInfo.text = $"Bậc {data.Sword.RarityType}, sát thương {data.Sword.DamageBase:N0}";
            _txtPrice.text = $"Bán\n{data.Sword.Price:N0}";
        }

        // báo người chơi bấm bán, gán vào onClick trên prefab
        public void OnClickSell() => _onSell?.Invoke(_data);
    }
}
