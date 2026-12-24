using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // điểm vào của scene demo: nơi duy nhất có Start, khởi tạo các panel rồi chuyển qua lại bằng hàng tab
    public class DemoController : MonoBehaviour
    {
        [SerializeField] private DemoPanel[] _panels;
        [SerializeField] private Image[] _tabs;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private Text _txtTitle;
        [SerializeField] private Text _txtNote;
        [SerializeField] private Color _tabColor;
        [SerializeField] private Color _tabSelectedColor;

        private int _current;

        // khởi tạo mọi panel rồi mở panel đầu
        void Start()
        {
            DemoInput.CreateEventSystem();
            FitSafeArea();
            for (int i = 0; i < _panels.Length; ++i)
            {
                _panels[i].StartClass();
                _panels[i].Hide();
            }
            ShowPanel(0);
        }

        // đổi panel, gán vào onClick của từng tab
        public void OnClickTab(int index)
        {
            if (index == _current) return;
            _panels[_current].Hide();
            ShowPanel(index);
        }

        // mở panel và cập nhật tiêu đề
        private void ShowPanel(int index)
        {
            _current = index;
            _panels[index].Show();
            _txtTitle.text = _panels[index].Title;
            _txtNote.text = _panels[index].Note;
            for (int i = 0; i < _tabs.Length; ++i)
            {
                _tabs[i].color = i == index ? _tabSelectedColor : _tabColor;
            }
        }

        // chừa tai thỏ và thanh điều hướng
        private void FitSafeArea()
        {
            Rect safe = Screen.safeArea;
            _safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }
    }
}
