using UnityEngine;

namespace Vtcong.TouchInput.Demo
{
    // vẽ vòng tròn dưới từng ngón, thấy được cả ngón giả lập
    public class TouchDemoMarkers : MonoBehaviour
    {
        [SerializeField] private RectTransform[] _markers;

        private bool _isReady;

        // ẩn hết vòng tròn lúc đầu
        public void StartClass()
        {
            _isReady = true;
            foreach (var marker in _markers) marker.gameObject.SetActive(false);
        }

        // đặt vòng tròn theo ngón, Canvas là Screen Space Overlay nên dùng thẳng vị trí màn hình
        private void Update()
        {
            if (!_isReady) return;
            var fingers = TouchManager.Fingers;
            for (int i = 0; i < _markers.Length; i++)
            {
                bool isUsed = i < fingers.Count && !fingers[i].IsUp;
                if (_markers[i].gameObject.activeSelf != isUsed) _markers[i].gameObject.SetActive(isUsed);
                if (isUsed) _markers[i].position = fingers[i].Position;
            }
        }
    }
}
