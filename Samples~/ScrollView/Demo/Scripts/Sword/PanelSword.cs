using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ: hiện kiếm đang sở hữu, bán bớt trong lúc đang xem
    public class PanelSword : MonoBehaviour
    {
        private const int SellManyCount = 3;

        [SerializeField] private LoopScroll _scroll;
        [SerializeField] private Text _txtInfo;
        [SerializeField] private GameObject _txtEmpty;

        // danh sách gốc do bên ngoài đưa vào
        private List<OwnedSword> _owned;

        // bản mà scroll đang hiện
        private ScrollData<OwnedSword> _swords;
        private long _gold;

        // gọi một lần: khai báo mỗi dòng hiện bằng hàm ShowSword, chưa có dữ liệu
        public void StartClass()
        {
            _swords = _scroll.Bind<SwordItem, OwnedSword>(null, ShowSword);
        }

        // nhận danh sách kiếm, gọi lại mỗi khi danh sách đổi từ bên ngoài
        public void SetInfo(List<OwnedSword> owned)
        {
            _owned = owned;
            _swords.SetData(owned, resetPos: false);
            ShowInfo();
        }

        // LoopScroll tự gọi mỗi khi một dòng cần hiện, kể cả lúc cuộn
        private void ShowSword(SwordItem item, OwnedSword data, int index)
        {
            item.SetInfo(data, SellOne);
        }

        // bán một thanh: còn thì vẽ lại dòng đó, hết thì xóa dòng
        private void SellOne(OwnedSword data)
        {
            // dòng đang chạy hiệu ứng xóa vẫn bấm được
            if (data.Count <= 0) return;

            --data.Count;
            _gold += data.Sword.Price;
            if (data.Count > 0) _swords.RefreshItem(data);
            else RemoveSword(data);
            ShowInfo();
        }

        // bán sạch vài loại ngẫu nhiên, gán vào onClick của BtnSellMany
        public void OnClickSellMany()
        {
            // Batch gom nhiều lần xóa thành một lượt vẽ
            using (_swords.Batch())
            {
                for (int i = 0; i < SellManyCount && _owned.Count > 0; ++i)
                {
                    OwnedSword data = _owned[Random.Range(0, _owned.Count)];
                    _gold += (long)data.Sword.Price * data.Count;
                    data.Count = 0;
                    RemoveSword(data);
                }
            }
            ShowInfo();
        }

        // scroll giữ bản chép riêng nên phải xóa ở cả hai nơi
        private void RemoveSword(OwnedSword data)
        {
            _owned.Remove(data);
            _swords.Remove(data);
        }

        // hiện số loại kiếm, vàng bán được và câu báo khi hết kiếm
        private void ShowInfo()
        {
            _txtInfo.text = $"Đang có {_owned.Count} loại, vàng: {_gold:N0}";
            _txtEmpty.SetActive(_owned.Count == 0);
        }
    }
}
