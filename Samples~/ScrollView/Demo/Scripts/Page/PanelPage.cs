using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 6: lật trang ngang, mỗi lần vuốt đi đúng một trang
    public class PanelPage : DemoPanel
    {
        [SerializeField] private Image[] _dots;
        [SerializeField] private Color _dotColor;
        [SerializeField] private Color _dotSelectedColor;

        private int _page;

        // Snap và Paging bật trong tab Scroll, OnSnapChanged báo trang hiện tại
        public override void StartClass()
        {
            string[] heroes = { "Hỏa Long", "Băng Nữ", "Lôi Thần", "Mộc Tinh", "Thủy Quái", "Ám Ảnh" };
            var datas = new List<PageData>();
            for (int i = 0; i < _dots.Length; ++i)
            {
                datas.Add(new PageData { Title = heroes[i % heroes.Length], Note = $"Tướng thứ {i + 1}, mở khóa ở màn {i * 10 + 5}", Color = DemoData.GetColor(i * 2 + 5) });
            }
            _scroll.OnSnapChanged += ShowPage;
            _scroll.Bind<PageItem, PageData>(datas, (item, data, index) => item.SetInfo(data));
            ShowPage(0);
        }

        // sáng chấm của trang hiện tại
        private void ShowPage(int page)
        {
            _page = page;
            for (int i = 0; i < _dots.Length; ++i)
            {
                _dots[i].color = i == page ? _dotSelectedColor : _dotColor;
            }
        }

        // sang trang trước hoặc sau, gán vào onClick với step -1 hoặc 1
        public void OnClickMove(int step) => _scroll.SnapTo(Mathf.Clamp(_page + step, 0, _scroll.ItemCount - 1));
    }
}
