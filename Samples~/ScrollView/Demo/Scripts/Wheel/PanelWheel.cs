using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 7: hai con lăn quay vòng vô tận để chọn giờ và phút
    public class PanelWheel : DemoPanel
    {
        [SerializeField] private LoopScroll _minuteScroll;
        [SerializeField] private Text _txtTime;

        private int _hour = 7;
        private int _minute = 30;

        // BindLoop thay cho Bind là danh sách nối đuôi nhau, Snap giữ số nằm giữa
        public override void StartClass()
        {
            ScrollData<int> hours = _scroll.BindLoop<WheelItem, int>(Enumerable.Range(0, 24), (item, value, index) => item.SetInfo(value));
            ScrollData<int> minutes = _minuteScroll.BindLoop<WheelItem, int>(Enumerable.Range(0, 60), (item, value, index) => item.SetInfo(value));
            hours.ScrollTo(_hour, ScrollAlign.Center);
            minutes.ScrollTo(_minute, ScrollAlign.Center);
            _scroll.OnSnapChanged += OnHourChanged;
            _minuteScroll.OnSnapChanged += OnMinuteChanged;
            ShowTime();
        }

        // số giờ nằm giữa vừa đổi
        private void OnHourChanged(int index)
        {
            _hour = index;
            ShowTime();
        }

        // số phút nằm giữa vừa đổi
        private void OnMinuteChanged(int index)
        {
            _minute = index;
            ShowTime();
        }

        // hiện giờ đang chọn
        private void ShowTime() => _txtTime.text = $"Hẹn giờ: {_hour:00}:{_minute:00}";
    }
}
