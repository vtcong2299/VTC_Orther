using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 8: xem lần lượt mọi kiểu animation làm sẵn trên danh sách và trên lưới
    public class PanelAnimation : DemoPanel
    {
        private const float ScrollDuration = 1f;

        [SerializeField] private LoopScroll _styleScroll;
        [SerializeField] private LoopScroll _gridScroll;
        [SerializeField] private Text _txtNote;

        // danh sách kiểu là nội bộ của package; trong game hãy chọn kiểu ở tab Animation của LoopScroll
        private ScrollData<ScrollAnimStyle> _styles;
        private ScrollData<int> _list;
        private ScrollData<int> _grid;
        private int _nextId = 60;
        private bool _isGrid;
        private bool _isAtEnd;

        private LoopScroll Current => _isGrid ? _gridScroll : _scroll;
        private ScrollData<int> Data => _isGrid ? _grid : _list;

        // hàng kiểu cuộn ngang phía trên, danh sách và lưới phía dưới
        public override void StartClass()
        {
            _styles = _styleScroll.Bind<StyleItem, ScrollAnimStyle>(ScrollAnimStyles.All, (item, style, index, isSelected) => item.SetInfo(index, style.name, isSelected, SelectStyle));
            _list = _scroll.Bind<AnimItem, int>(Enumerable.Range(0, _nextId), (item, id, index) => item.SetInfo(id));
            _grid = _gridScroll.Bind<AnimItem, int>(Enumerable.Range(0, _nextId), (item, id, index) => item.SetInfo(id));
            _gridScroll.gameObject.SetActive(false);
            SelectStyle(0);
        }

        // chép kiểu vào cấu hình đang dùng rồi chạy lại từ đầu
        public void SelectStyle(int index)
        {
            ScrollAnimStyle style = _styles[index];
            _styles.Select(index);
            _txtNote.text = style.description;

            string json = JsonUtility.ToJson(style.create());
            JsonUtility.FromJsonOverwrite(json, _scroll.Anim);
            JsonUtility.FromJsonOverwrite(json, _gridScroll.Anim);
            OnClickReplay();
        }

        // chạy lại hiệu ứng mở
        public void OnClickReplay()
        {
            _isAtEnd = false;
            Data.ScrollTo(0);
            Current.PlayIntro();
        }

        // chèn một item gần đầu
        public void OnClickInsert()
        {
            Data.ScrollTo(0);
            Data.InsertAt(Mathf.Min(1, Data.Count), _nextId);
            ++_nextId;
        }

        // xóa một item gần đầu
        public void OnClickRemove()
        {
            if (Data.Count < 2) return;
            Data.ScrollTo(0);
            Data.RemoveAt(1);
        }

        // cuộn mượt tới cuối, bấm lần nữa thì về đầu
        public void OnClickScroll()
        {
            _isAtEnd = !_isAtEnd;
            Data.ScrollTo(_isAtEnd ? Data.Count - 1 : 0, _isAtEnd ? ScrollAlign.End : ScrollAlign.Start, ScrollDuration, ScrollEase.InOutCubic);
        }

        // đổi giữa danh sách và lưới
        public void OnClickLayout()
        {
            _isGrid = !_isGrid;
            _scroll.gameObject.SetActive(!_isGrid);
            _gridScroll.gameObject.SetActive(_isGrid);
            OnClickReplay();
        }
    }
}
