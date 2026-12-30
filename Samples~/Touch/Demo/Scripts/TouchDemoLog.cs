using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.TouchInput.Demo
{
    // ghi lại các event tap, hold, swipe vừa nhận
    public class TouchDemoLog : MonoBehaviour
    {
        private const int MaxLines = 10;

        [SerializeField] private Text _txtLog;

        private readonly List<string> _lines = new List<string>();

        // nghe event tới hết đời scene
        public void StartClass()
        {
            TouchManager.OnFingerTap += OnTap;
            TouchManager.OnFingerHold += OnHold;
            TouchManager.OnFingerSwipe += OnSwipe;
        }

        // ngừng nghe
        private void OnDestroy()
        {
            TouchManager.OnFingerTap -= OnTap;
            TouchManager.OnFingerHold -= OnHold;
            TouchManager.OnFingerSwipe -= OnSwipe;
        }

        // tap đơn, đôi, ba
        private void OnTap(TouchFinger finger)
        {
            if (!finger.StartedOverUI) Add($"Tap x{finger.TapCount}");
        }

        // giữ yên
        private void OnHold(TouchFinger finger)
        {
            if (!finger.StartedOverUI) Add("Hold");
        }

        // vuốt
        private void OnSwipe(TouchFinger finger)
        {
            if (!finger.StartedOverUI) Add($"Swipe {finger.Swipe}");
        }

        // thêm dòng mới lên đầu
        private void Add(string line)
        {
            _lines.Insert(0, line);
            if (_lines.Count > MaxLines) _lines.RemoveAt(MaxLines);
            _txtLog.text = string.Join("\n", _lines);
        }
    }
}
