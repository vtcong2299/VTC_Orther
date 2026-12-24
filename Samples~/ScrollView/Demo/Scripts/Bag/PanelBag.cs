using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 2: túi đồ dạng lưới, chọn ô rồi xóa
    public class PanelBag : DemoPanel
    {
        [SerializeField] private Text _txtInfo;

        private ScrollData<BagData> _bag;
        private int _nextId;

        // onShow có thêm isSelected thì item biết mình có đang được chọn không
        public override void StartClass()
        {
            var datas = new List<BagData>();
            for (int i = 0; i < 120; ++i)
            {
                datas.Add(CreateData());
            }
            _bag = _scroll.Bind<BagItem, BagData>(datas, (item, data, index, isSelected) => item.SetInfo(data, isSelected, OnSelect));
            ShowInfo();
        }

        // chọn ô vừa bấm, ô cũ tự bỏ chọn
        private void OnSelect(BagData data)
        {
            _bag.Select(_bag.IndexOf(data));
            ShowInfo();
        }

        // xóa ô đang chọn, các ô sau tự dồn lên
        public void OnClickRemove()
        {
            if (_bag.SelectedIndex < 0) return;
            _bag.RemoveAt(_bag.SelectedIndex);
            ShowInfo();
        }

        // thêm món mới vào đầu túi
        public void OnClickAdd()
        {
            _bag.ScrollTo(0);
            _bag.InsertAt(0, CreateData());
            ShowInfo();
        }

        // tạo món đồ giả
        private BagData CreateData()
        {
            ++_nextId;
            return new BagData { Id = _nextId, Count = 1 + _nextId * 7 % 20 };
        }

        // hiện số ô và món đang chọn
        private void ShowInfo()
        {
            string selected = _bag.SelectedIndex < 0 ? "chưa chọn ô nào" : $"đang chọn {DemoData.GetItemName(_bag[_bag.SelectedIndex].Id)}";
            _txtInfo.text = $"{_bag.Count} ô, {selected}";
        }
    }
}
